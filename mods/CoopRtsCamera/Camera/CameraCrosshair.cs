using System;
using System.Reflection;
using CoopBridge;

namespace CoopRtsCamera
{
    // 原版战场准心是 Gauntlet 视图（MissionGauntletCrosshair），只存在于客户端的 GauntletUI 程序集里，
    // 所以按名字挂前缀：服务端找不到类型就跳过，不引编译期依赖。
    internal static class CameraCrosshair
    {
        private const string TypeName = "TaleWorlds.MountAndBlade.GauntletUI.Mission.MissionGauntletCrosshair";
        private const string AssemblyHint = "TaleWorlds.MountAndBlade.GauntletUI";

        private static bool _hidden;
        private static bool _installed;
        private static bool _warned;

        internal static void SetHidden(bool hidden)
        {
            _hidden = hidden;
        }

        internal static void Install()
        {
            if (_installed)
            {
                return;
            }

            try
            {
                Type type = CoopReflect.FindType(TypeName, AssemblyHint);
                MethodInfo target = type != null ? CoopReflect.Method(type, "GetShouldCrosshairBeVisible") : null;
                if (target == null)
                {
                    _installed = true;
                    Log.Once(ref _warned, "crosshair", "[camera] 找不到 MissionGauntletCrosshair.GetShouldCrosshairBeVisible，自由视角下准心不会隐藏");
                    return;
                }

                MethodInfo prefix = typeof(CameraCrosshair).GetMethod("Prefix_ShouldShow", BindingFlags.Static | BindingFlags.NonPublic);
                HarmonyHandle harmony = HarmonyHost.Create("CoopRtsCamera.crosshair");
                if (harmony == null)
                {
                    Log.Once(ref _warned, "crosshair", "[camera] 0Harmony 尚未就绪，稍后重试准心补丁");
                    return;
                }

                _installed = true;
                if (!harmony.Patch(target, prefix: prefix))
                {
                    Log.Once(ref _warned, "crosshair", "[camera] 准心补丁未挂上，自由视角下准心不会隐藏");
                }
            }
            catch (Exception ex)
            {
                Log.Once(ref _warned, "crosshair", "[camera] 准心补丁异常：" + ex.GetType().Name);
            }
        }

        private static bool Prefix_ShouldShow(ref bool __result)
        {
            if (!_hidden)
            {
                return true;
            }

            __result = false;
            return false;
        }
    }
}
