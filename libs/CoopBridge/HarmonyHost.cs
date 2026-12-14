using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace CoopBridge
{
    internal sealed class PatchRecord
    {
        public string Installer;
        public string Target;
        public bool Ok;
        public string Error;
    }

    /// <summary>
    /// 客户端 .NET Framework 与服务端 .NET 6 各带一份 0Harmony，
    /// 编译期引用会和 Coop 的 MonoMod/Cecil 打架（ILGenerator.MarkSequencePoint 缺失，补丁静默失败），所以只用 Coop 已加载的那份。
    /// </summary>
    internal static class HarmonyHost
    {
        private static readonly object Gate = new object();
        private static readonly List<PatchRecord> Records = new List<PatchRecord>();

        private static bool _resolverInstalled;
        private static bool _ready;
        private static bool _failed;
        private static bool _missingWarned;

        private static Type _harmonyType;
        private static Type _harmonyMethodType;
        private static ConstructorInfo _harmonyCtor;
        private static ConstructorInfo _methodCtor;
        private static MethodInfo _patchMethod;
        private static Assembly _harmonyAssembly;

        public static bool Available
        {
            get { return Ensure(); }
        }

        public static bool Ensure()
        {
            if (_ready)
            {
                return true;
            }

            if (_failed)
            {
                return false;
            }

            lock (Gate)
            {
                if (_ready)
                {
                    return true;
                }

                if (_failed)
                {
                    return false;
                }

                InstallResolver();

                Assembly asm = CoopReflect.FindAssembly("0Harmony") ?? ForceLoad("0Harmony");
                if (asm == null)
                {
                    Log.Once(ref _missingWarned, "warn", "[harmony] 0Harmony 尚未加载，相关功能将继续重试");
                    return false;
                }

                try
                {
                    _harmonyType = asm.GetType("HarmonyLib.Harmony", false);
                    _harmonyMethodType = asm.GetType("HarmonyLib.HarmonyMethod", false);
                    if (_harmonyType == null || _harmonyMethodType == null)
                    {
                        _failed = true;
                        Log.Error("[harmony] 找不到 HarmonyLib 类型");
                        return false;
                    }

                    _harmonyCtor = _harmonyType.GetConstructor(new[] { typeof(string) });
                    _methodCtor = _harmonyMethodType.GetConstructor(new[] { typeof(MethodInfo) });
                    _patchMethod = _harmonyType.GetMethod("Patch", new[]
                    {
                        typeof(MethodBase),
                        _harmonyMethodType,
                        _harmonyMethodType,
                        _harmonyMethodType,
                        _harmonyMethodType,
                    });

                    if (_harmonyCtor == null || _methodCtor == null || _patchMethod == null || _patchMethod.IsStatic)
                    {
                        _failed = true;
                        Log.Error("[harmony] API 形状对不上（ctor=" + (_harmonyCtor != null)
                            + " methodCtor=" + (_methodCtor != null)
                            + " patch=" + (_patchMethod != null) + "）");
                        return false;
                    }
                }
                catch (Exception e)
                {
                    _failed = true;
                    Log.Error("[harmony] 初始化失败", e);
                    return false;
                }

                _harmonyAssembly = asm;
                _ready = true;
                Log.Info("[harmony] 0Harmony " + asm.GetName().Version + " @ " + SafeLocation(asm));
                return true;
            }
        }

        public static HarmonyHandle Create(string id)
        {
            if (!Ensure())
            {
                return null;
            }

            try
            {
                object instance = _harmonyCtor.Invoke(new object[] { id });
                return new HarmonyHandle(id ?? "unknown", instance);
            }
            catch (Exception e)
            {
                Log.Error("[harmony] new Harmony(" + id + ") 失败", e);
                return null;
            }
        }

        public static void Report()
        {
            int ok = 0;
            int fail = 0;
            lock (Gate)
            {
                for (int i = 0; i < Records.Count; i++)
                {
                    if (Records[i].Ok)
                    {
                        ok++;
                    }
                    else
                    {
                        fail++;
                        Log.Warn("[harmony] 补丁失败: " + Records[i].Installer + " -> " + Records[i].Target
                            + (string.IsNullOrEmpty(Records[i].Error) ? string.Empty : " :: " + Records[i].Error));
                    }
                }
            }

            Log.Info("[harmony] 补丁汇总: 成功 " + ok + "，失败 " + fail);
        }

        internal static void Record(string installer, string target, bool ok, string error)
        {
            lock (Gate)
            {
                Records.Add(new PatchRecord
                {
                    Installer = installer,
                    Target = target,
                    Ok = ok,
                    Error = error,
                });
            }
        }

        private const string ResolverSlotKey = "CoopBridge.HarmonyResolverInstalled";

        private static void InstallResolver()
        {
            if (_resolverInstalled)
            {
                return;
            }

            _resolverInstalled = true;
            try
            {
                // 多个模组各自编入 CoopBridge，整个进程只挂一次 AssemblyResolve，避免重复磁盘扫描。
                if (AppDomain.CurrentDomain.GetData(ResolverSlotKey) != null)
                {
                    return;
                }

                AppDomain.CurrentDomain.SetData(ResolverSlotKey, Boolean.TrueString);
                AppDomain.CurrentDomain.AssemblyResolve += OnResolve;
            }
            catch (Exception e)
            {
                Log.Warn("[harmony] 安装 assembly resolver 失败: " + e.Message);
            }
        }

        private static Assembly OnResolve(object sender, ResolveEventArgs args)
        {
            try
            {
                string simple = new AssemblyName(args.Name).Name;
                Assembly loaded = CoopReflect.FindAssembly(simple);
                if (loaded != null)
                {
                    return loaded;
                }

                return ForceLoad(simple);
            }
            catch
            {
                return null;
            }
        }

        private static Assembly ForceLoad(string simpleName)
        {
            string path = FindOnDisk(simpleName);
            if (path == null)
            {
                return null;
            }

            try
            {
                Log.Info("[harmony] load " + simpleName + " <- " + path);
                return Assembly.LoadFrom(path);
            }
            catch (Exception e)
            {
                Log.Error("[harmony] load 失败: " + simpleName, e);
                return null;
            }
        }

        private static string FindOnDisk(string simpleName)
        {
            List<string> dirs = new List<string>();
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                if (!string.IsNullOrEmpty(baseDir))
                {
                    dirs.Add(baseDir);
                    string up1 = Path.GetFullPath(Path.Combine(baseDir, ".."));
                    string up2 = Path.GetFullPath(Path.Combine(baseDir, "..", ".."));
                    string up3 = Path.GetFullPath(Path.Combine(baseDir, "..", "..", ".."));
                    dirs.Add(Path.Combine(baseDir, "Modules", "Coop", "bin", "Win64_Shipping_Client"));
                    dirs.Add(Path.Combine(up1, "Modules", "Coop", "bin", "Win64_Shipping_Server"));
                    dirs.Add(Path.Combine(up1, "Modules", "Coop", "bin", "Win64_Shipping_Client"));
                    dirs.Add(Path.Combine(up2, "Modules", "Coop", "bin", "Win64_Shipping_Server"));
                    dirs.Add(Path.Combine(up2, "Modules", "Coop", "bin", "Win64_Shipping_Client"));
                    dirs.Add(Path.Combine(up3, "Modules", "Coop", "bin", "Win64_Shipping_Client"));
                }
            }
            catch
            {
                // ignore
            }

            for (int i = 0; i < dirs.Count; i++)
            {
                try
                {
                    string candidate = Path.Combine(dirs[i], simpleName + ".dll");
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch
                {
                    // ignore
                }
            }

            return null;
        }

        private static string SafeLocation(Assembly a)
        {
            try
            {
                return a == null ? "<null>" : (string.IsNullOrEmpty(a.Location) ? "<no-location>" : a.Location);
            }
            catch
            {
                return "<error>";
            }
        }

        internal static object MakeHarmonyMethod(MethodInfo method)
        {
            if (method == null || _methodCtor == null)
            {
                return null;
            }

            return _methodCtor.Invoke(new object[] { method });
        }

        internal static MethodInfo PatchMethodInfo
        {
            get { return _patchMethod; }
        }

        /// <summary>Coop 已加载的 0Harmony；Transpiler 适配器要它里面的真 CodeInstruction 类型。</summary>
        internal static Assembly HarmonyAssembly
        {
            get
            {
                Ensure();
                return _harmonyAssembly;
            }
        }
    }

    internal sealed class HarmonyHandle
    {
        private readonly string _id;
        private readonly object _harmony;

        internal HarmonyHandle(string id, object harmony)
        {
            _id = id;
            _harmony = harmony;
        }

        public bool Patch(MethodBase original, MethodInfo prefix = null, MethodInfo postfix = null,
            MethodInfo finalizer = null, int? priority = null,
            MethodInfo transpiler = null, Type transpilerInstructionType = null)
        {
            if (_harmony == null || original == null)
            {
                return false;
            }

            if (prefix == null && postfix == null && finalizer == null && transpiler == null)
            {
                return false;
            }

            string target = original.DeclaringType == null
                ? original.Name
                : original.DeclaringType.FullName + "." + original.Name;

            try
            {
                MethodInfo transpilerMethod = null;
                if (transpiler != null)
                {
                    if (transpilerInstructionType == null)
                    {
                        HarmonyHost.Record(_id, target, false, "transpiler 未指定影子指令类型");
                        Log.Error("[harmony] 补丁失败（transpiler 未指定影子指令类型） " + target);
                        return false;
                    }

                    transpilerMethod = TranspilerAdapter.BuildAdapter(transpiler, transpilerInstructionType);
                    if (transpilerMethod == null)
                    {
                        HarmonyHost.Record(_id, target, false, "transpiler 适配器构造失败");
                        Log.Error("[harmony] 补丁失败（transpiler 适配器构造失败） " + target);
                        return false;
                    }
                }

                object prefixHm = HarmonyHost.MakeHarmonyMethod(prefix);
                object postfixHm = HarmonyHost.MakeHarmonyMethod(postfix);
                object finalizerHm = HarmonyHost.MakeHarmonyMethod(finalizer);
                object transpilerHm = HarmonyHost.MakeHarmonyMethod(transpilerMethod);
                if (priority.HasValue)
                {
                    SetPriority(prefixHm, priority.Value);
                    SetPriority(postfixHm, priority.Value);
                    SetPriority(finalizerHm, priority.Value);
                    SetPriority(transpilerHm, priority.Value);
                }
                object patched = HarmonyHost.PatchMethodInfo.Invoke(_harmony, new[]
                {
                    (object)original, prefixHm, postfixHm, transpilerHm, finalizerHm,
                });
                if (patched == null)
                {
                    // 真 Harmony 失败会抛；这里兜底反射调用"没抛但也没返回被替换方法"的情况。
                    HarmonyHost.Record(_id, target, false, "Patch 返回 null");
                    Log.Error("[harmony] 补丁失败（Patch 返回 null） " + target);
                    return false;
                }

                HarmonyHost.Record(_id, target, true, null);
                return true;
            }
            catch (Exception e)
            {
                Exception inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                HarmonyHost.Record(_id, target, false, inner.Message);
                Log.Error("[harmony] 补丁失败 " + target, inner);
                return false;
            }
        }

        /// <summary>只回滚本 HarmonyHandle 的 id，不影响 Coop 或其它模组。</summary>
        public bool UnpatchAll()
        {
            if (_harmony == null)
            {
                return false;
            }
            try
            {
                MethodInfo unpatchSelf = _harmony.GetType().GetMethod("UnpatchSelf", Type.EmptyTypes);
                if (unpatchSelf != null)
                {
                    unpatchSelf.Invoke(_harmony, null);
                    return true;
                }

                MethodInfo unpatch = _harmony.GetType().GetMethod("UnpatchAll", new[] { typeof(string) });
                if (unpatch == null)
                {
                    return false;
                }
                unpatch.Invoke(_harmony, new object[] { _id });
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[harmony] 回滚失败 " + _id, e);
                return false;
            }
        }

        private static void SetPriority(object harmonyMethod, int priority)
        {
            if (harmonyMethod == null)
            {
                return;
            }
            FieldInfo field = harmonyMethod.GetType().GetField("priority");
            if (field == null || field.FieldType != typeof(int))
            {
                throw new MissingFieldException(harmonyMethod.GetType().FullName, "priority");
            }
            field.SetValue(harmonyMethod, priority);
        }

        /// <summary>prefix/postfix/finalizer 必须是静态方法。</summary>
        public bool PatchByNames(Type originalType, string methodName, Type[] signature,
            Type patchType, string prefixName, string postfixName = null, string finalizerName = null)
        {
            MethodInfo original = CoopReflect.Method(originalType, methodName, signature);
            if (original == null)
            {
                HarmonyHost.Record(_id, (originalType == null ? "?" : originalType.Name) + "." + methodName,
                    false, "找不到目标方法");
                Log.Warn("[harmony] 目标方法不存在: "
                    + (originalType == null ? "?" : originalType.FullName) + "." + methodName);
                return false;
            }

            return Patch(original,
                FindPatch(patchType, prefixName),
                FindPatch(patchType, postfixName),
                FindPatch(patchType, finalizerName));
        }

        private static MethodInfo FindPatch(Type patchType, string name)
        {
            if (patchType == null || string.IsNullOrEmpty(name))
            {
                return null;
            }

            MethodInfo m = CoopReflect.Method(patchType, name);
            if (m == null)
            {
                Log.Warn("[harmony] 补丁方法不存在: " + patchType.FullName + "." + name);
            }

            return m;
        }
    }
}
