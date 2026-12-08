// 客户端 .NET Framework 不能编译期引用 0Harmony，只能反射调用 Coop 已加载的公开 API。
using System;
using System.Reflection;

namespace CoopUiExtender
{
    internal static class HarmonyHook
    {
        private static bool _ready;
        private static bool _failed;
        private static int _retryAtTick;
        private const int RetryBackoffMs = 5000;

        private static Type _harmonyType;
        private static Type _harmonyMethodType;
        private static ConstructorInfo _harmonyCtor;
        private static ConstructorInfo _harmonyMethodCtor;
        private static MethodInfo _patchMethod;

        public static string LastError = string.Empty;

        public static object Create(string id)
        {
            if (!EnsureReady())
            {
                return null;
            }
            try
            {
                return _harmonyCtor.Invoke(new object[] { id });
            }
            catch (Exception e)
            {
                LastError = "new Harmony 失败：" + e.Message;
                return null;
            }
        }

        public static bool Patch(object harmony, MethodBase original, MethodInfo postfix)
        {
            if (harmony == null || original == null || postfix == null || !EnsureReady())
            {
                return false;
            }
            try
            {
                object postfixMethod = _harmonyMethodCtor.Invoke(new object[] { postfix });
                _patchMethod.Invoke(harmony, new object[] { original, null, postfixMethod, null, null });
                return true;
            }
            catch (Exception e)
            {
                LastError = "Patch " + SafeName(original) + " 失败：" + e.Message;
                return false;
            }
        }

        /// <summary>0Harmony 2.x 用 UnpatchSelf()，老版本只有 UnpatchAll(string id)，两个入口都要试。</summary>
        public static bool Unpatch(object harmony, string id)
        {
            if (harmony == null || !EnsureReady())
            {
                return false;
            }
            try
            {
                MethodInfo self = _harmonyType.GetMethod("UnpatchSelf", Type.EmptyTypes);
                if (self != null)
                {
                    self.Invoke(harmony, null);
                    return true;
                }
                MethodInfo all = _harmonyType.GetMethod("UnpatchAll", new[] { typeof(string) });
                if (all != null && !string.IsNullOrEmpty(id))
                {
                    all.Invoke(harmony, new object[] { id });
                    return true;
                }
                LastError = "0Harmony 没有 UnpatchSelf/UnpatchAll";
                return false;
            }
            catch (Exception e)
            {
                LastError = "摘补丁失败：" + e.Message;
                return false;
            }
        }

        private static string SafeName(MethodBase method)
        {
            try
            {
                return method.DeclaringType == null
                    ? method.Name
                    : method.DeclaringType.Name + "." + method.Name;
            }
            catch
            {
                return "<method>";
            }
        }

        private static bool EnsureReady()
        {
            if (_ready)
            {
                return true;
            }
            if (_failed)
            {
                return false;
            }
            // 0Harmony 还没加载是瞬时状态，不能固化成永久失败：调用方本来就是按「还没准备好就下次再来」设计的。
            if (unchecked(Environment.TickCount - _retryAtTick) < 0)
            {
                return false;
            }

            try
            {
                Assembly assembly = FindHarmony();
                if (assembly == null)
                {
                    _retryAtTick = unchecked(Environment.TickCount + RetryBackoffMs);
                    LastError = "0Harmony 还没加载，稍后重试";
                    return false;
                }

                _harmonyType = assembly.GetType("HarmonyLib.Harmony", false);
                _harmonyMethodType = assembly.GetType("HarmonyLib.HarmonyMethod", false);
                if (_harmonyType == null || _harmonyMethodType == null)
                {
                    _failed = true;
                    LastError = "0Harmony 里没有 HarmonyLib.Harmony/HarmonyMethod";
                    return false;
                }

                _harmonyCtor = _harmonyType.GetConstructor(new[] { typeof(string) });
                _harmonyMethodCtor = _harmonyMethodType.GetConstructor(new[] { typeof(MethodInfo) });
                _patchMethod = _harmonyType.GetMethod(
                    "Patch",
                    new[]
                    {
                        typeof(MethodBase),
                        _harmonyMethodType,
                        _harmonyMethodType,
                        _harmonyMethodType,
                        _harmonyMethodType
                    });

                if (_harmonyCtor == null || _harmonyMethodCtor == null || _patchMethod == null)
                {
                    _failed = true;
                    LastError = "0Harmony 的 API 形状对不上（ctor=" + (_harmonyCtor != null)
                        + " methodCtor=" + (_harmonyMethodCtor != null)
                        + " patch=" + (_patchMethod != null) + "）";
                    return false;
                }

                _ready = true;
                LastError = string.Empty;
                return true;
            }
            catch (Exception e)
            {
                _retryAtTick = unchecked(Environment.TickCount + RetryBackoffMs);
                LastError = e.GetType().Name + ": " + e.Message;
                return false;
            }
        }

        /// <summary>只认已加载的那一份（不自己 LoadFrom，避免和 Coop 的 MonoMod 打架）。</summary>
        private static Assembly FindHarmony()
        {
            Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < loaded.Length; i++)
            {
                Assembly assembly = loaded[i];
                try
                {
                    if (assembly.IsDynamic)
                    {
                        continue;
                    }
                    if (string.Equals(assembly.GetName().Name, "0Harmony", StringComparison.OrdinalIgnoreCase))
                    {
                        return assembly;
                    }
                }
                catch
                {
                    // 个别程序集读元数据会抛，跳过。
                }
            }
            return null;
        }
    }
}
