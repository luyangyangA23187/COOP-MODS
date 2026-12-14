using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.MountAndBlade;

namespace CoopRtsCamera
{
    // 自由视角期间挡住原版 F 键「接管目标」：它直接改目标 agent.Controller，绕过本视图的英雄记账，
    // 退出时还原会写错人。`Mission.CanTakeControlOfAgent` 只有一个调用点（MissionScreen 的 F 键分支）。
    internal static class CameraTakeoverGuard
    {
        private const string TypeName = "TaleWorlds.MountAndBlade.Mission";
        private const string AssemblyHint = "TaleWorlds.MountAndBlade";

        private static bool _active;
        private static bool _installed;
        private static bool _warned;

        internal static void SetActive(bool active)
        {
            _active = active;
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
                MethodInfo target = type != null ? CoopReflect.Method(type, "CanTakeControlOfAgent") : null;
                if (target == null)
                {
                    _installed = true;
                    Log.Once(ref _warned, "takeover", "[camera] 找不到 Mission.CanTakeControlOfAgent，自由视角下 F 键仍会接管目标");
                    return;
                }

                MethodInfo prefix = typeof(CameraTakeoverGuard).GetMethod("Prefix_Blocked", BindingFlags.Static | BindingFlags.NonPublic);
                HarmonyHandle harmony = HarmonyHost.Create("CoopRtsCamera.takeover");
                if (harmony == null)
                {
                    Log.Once(ref _warned, "takeover", "[camera] 0Harmony 尚未就绪，稍后重试接管拦截补丁");
                    return;
                }

                _installed = true;
                if (!harmony.Patch(target, prefix: prefix))
                {
                    Log.Once(ref _warned, "takeover", "[camera] 接管拦截补丁未挂上，自由视角下 F 键仍会接管目标");
                }
            }
            catch (Exception ex)
            {
                Log.Once(ref _warned, "takeover", "[camera] 接管拦截补丁异常：" + ex.GetType().Name);
            }
        }

        private static bool Prefix_Blocked(ref bool __result)
        {
            if (!_active)
            {
                return true;
            }

            __result = false;
            return false;
        }
    }
}
