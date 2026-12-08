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
    /// 0Harmony 的唯一入口（纯反射，客户端与服务端同一份代码）。
    ///
    /// 为什么不用编译期引用：客户端是 .NET Framework，服务端是 .NET 6，两边都自带
    /// 0Harmony 会和 Coop 的 MonoMod/Cecil 版本打架（症状：ILGenerator.MarkSequencePoint
    /// 缺失，所有补丁静默失败）。所以统一用 Coop 已经加载的那一份。
    ///
    /// 另外每装一条补丁都会记进 Records，SubModule 启动完调用 Report() 就能在日志里
    /// 看到"装了 N 条、失败 M 条"——再也不会出现"补丁没装上但没人知道"。
    /// </summary>
    internal static class HarmonyHost
    {
        private static readonly object Gate = new object();
        private static readonly List<PatchRecord> Records = new List<PatchRecord>();

        private static bool _resolverInstalled;
        private static bool _ready;
        private static bool _failed;

        private static Type _harmonyType;
        private static Type _harmonyMethodType;
        private static ConstructorInfo _harmonyCtor;
        private static ConstructorInfo _methodCtor;
        private static MethodInfo _patchMethod;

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
                    _failed = true;
                    Log.Warn("[harmony] 0Harmony 不可用（没装 Coop？），相关功能将被跳过");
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

        /// <summary>启动收尾时调用：把补丁安装结果打一行汇总。</summary>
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

        private static void InstallResolver()
        {
            if (_resolverInstalled)
            {
                return;
            }

            _resolverInstalled = true;
            try
            {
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
    }

    /// <summary>一个 Harmony 实例的包装：装补丁 + 记录结果。</summary>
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
            MethodInfo finalizer = null, int? priority = null)
        {
            if (_harmony == null || original == null)
            {
                return false;
            }

            if (prefix == null && postfix == null && finalizer == null)
            {
                return false;
            }

            string target = original.DeclaringType == null
                ? original.Name
                : original.DeclaringType.FullName + "." + original.Name;

            try
            {
                object prefixHm = HarmonyHost.MakeHarmonyMethod(prefix);
                object postfixHm = HarmonyHost.MakeHarmonyMethod(postfix);
                object finalizerHm = HarmonyHost.MakeHarmonyMethod(finalizer);
                if (priority.HasValue)
                {
                    SetPriority(prefixHm, priority.Value);
                    SetPriority(postfixHm, priority.Value);
                    SetPriority(finalizerHm, priority.Value);
                }
                HarmonyHost.PatchMethodInfo.Invoke(_harmony, new[]
                {
                    (object)original, prefixHm, postfixHm, null, finalizerHm,
                });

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

        /// <summary>按名字装补丁：patchType 里的 prefix/postfix/finalizer 都是静态方法。</summary>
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
