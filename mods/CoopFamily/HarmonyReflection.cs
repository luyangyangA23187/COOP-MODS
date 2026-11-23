using System;
using System.Reflection;

namespace CoopFamily
{
    /// <summary>
    /// 客户端（.NET Framework 4.7.2）没法在编译期引用 0Harmony，
    /// 这里用反射调它的公开 API：new Harmony(id) + Patch(original, prefix, postfix, transpiler, finalizer)。
    /// 只要签名对得上就能用，签名不对会在 Patch 时抛异常并被上层 catch 掉。
    /// </summary>
    internal static class HarmonyReflection
    {
        private static bool _ready;
        private static bool _failed;

        private static Type _harmonyType;
        private static Type _harmonyMethodType;
        private static ConstructorInfo _harmonyCtor;
        private static ConstructorInfo _harmonyMethodCtor;
        private static MethodInfo _patchMethod;

        public static bool Available
        {
            get { return EnsureReady(); }
        }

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
                Log.Error("[harmony-reflect] new Harmony failed", e);
                return null;
            }
        }

        public static bool Patch(object harmony, MethodInfo original, MethodInfo prefix, MethodInfo finalizer)
        {
            if (harmony == null || original == null || !EnsureReady())
            {
                return false;
            }

            try
            {
                object prefixMethod = prefix == null ? null : _harmonyMethodCtor.Invoke(new object[] { prefix });
                object finalizerMethod = finalizer == null ? null : _harmonyMethodCtor.Invoke(new object[] { finalizer });
                _patchMethod.Invoke(harmony, new object[] { original, prefixMethod, null, null, finalizerMethod });
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[harmony-reflect] Patch failed: " + original.DeclaringType + "." + original.Name, e);
                return false;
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

            try
            {
                HarmonyBridge.EnsureResolver();

                Assembly asm = HarmonyBridge.FindLoaded("0Harmony") ?? HarmonyBridge.ForceLoad("0Harmony");
                if (asm == null)
                {
                    _failed = true;
                    Log.Info("[harmony-reflect] 0Harmony 不可用");
                    return false;
                }

                _harmonyType = asm.GetType("HarmonyLib.Harmony", false);
                _harmonyMethodType = asm.GetType("HarmonyLib.HarmonyMethod", false);
                if (_harmonyType == null || _harmonyMethodType == null)
                {
                    _failed = true;
                    Log.Error("[harmony-reflect] HarmonyLib 类型未找到", null);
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
                    Log.Error("[harmony-reflect] 期望的 API 形状对不上（ctor="
                        + (_harmonyCtor != null) + " methodCtor=" + (_harmonyMethodCtor != null)
                        + " patch=" + (_patchMethod != null) + "）", null);
                    return false;
                }

                _ready = true;
                Log.Info("[harmony-reflect] 0Harmony " + asm.GetName().Version + " @ " + HarmonyBridge.SafeLocation(asm));
                return true;
            }
            catch (Exception e)
            {
                _failed = true;
                Log.Error("[harmony-reflect] 初始化失败", e);
                return false;
            }
        }
    }
}
