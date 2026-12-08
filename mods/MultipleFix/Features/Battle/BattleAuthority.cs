using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.MountAndBlade;

namespace MultipleFix
{
    /// <summary>
    /// 只读解析本场 Coop 战斗的 host。host 可能迁移，因此每次低频扫描重新读取，不长期缓存布尔值。
    /// 专用服务器不是玩家 mission 的 host；探测失败时一律按非 host 处理。
    /// </summary>
    internal static class BattleAuthority
    {
        private const string ControllerTypeName = "Missions.Battles.CoopBattleController";
        private const string ControllerAssemblyHint = "Missions";

        private static Type _controllerType;
        private static Mission _loggedMission;
        private static bool _loggedHost;
        private static bool _loggedUnavailable;
        private static bool _loggedFailure;

        // 高频查询只在 Mission 时间片变化时重新读取 Coop host；不在每次空间查询里跑反射。
        private static Mission _tickMission;
        private static float _tickTime = float.NaN;
        private static bool _tickHost;

        internal static bool IsLocalHostForTick(Mission mission)
        {
            if (mission == null || Env.IsServer)
            {
                return false;
            }

            try
            {
                float time = mission.CurrentTime;
                if (ReferenceEquals(_tickMission, mission) && _tickTime == time)
                {
                    return _tickHost;
                }

                _tickHost = IsLocalHost(mission);
                _tickMission = mission;
                _tickTime = time;
                return _tickHost;
            }
            catch
            {
                return false;
            }
        }

        internal static bool IsLocalHost(Mission mission)
        {
            if (mission == null || Env.IsServer)
            {
                return false;
            }

            try
            {
                Type controllerType = _controllerType;
                if (controllerType == null)
                {
                    controllerType = CoopReflect.FindType(ControllerTypeName, ControllerAssemblyHint);
                    _controllerType = controllerType;
                }
                if (controllerType == null)
                {
                    LogUnavailable("找不到 CoopBattleController；本场不执行会改 Agent 状态的清理");
                    return false;
                }

                object controller = FindController(mission, controllerType);
                if (controller == null)
                {
                    LogUnavailable("本场没有 CoopBattleController；按非 Coop 战场处理");
                    return false;
                }

                object session = CoopReflect.Invoke(controller, "get_Session");
                if (session == null)
                {
                    LogUnavailable("Coop 战斗 Session 尚未建立");
                    return false;
                }

                MethodInfo getter = HostGetter(session.GetType());
                if (getter == null)
                {
                    LogUnavailable("Coop 战斗 Session 缺少 bool IsLocalHost");
                    return false;
                }

                object raw = getter.Invoke(session, null);
                if (!(raw is bool))
                {
                    LogUnavailable("IsLocalHost 返回值无效");
                    return false;
                }

                bool host = (bool)raw;
                if (!ReferenceEquals(_loggedMission, mission) || _loggedHost != host)
                {
                    _loggedMission = mission;
                    _loggedHost = host;
                    Log.Info("[battle-authority] 本机 host 判定=" + host + "；host 战斗功能随判定启停");
                }
                return host;
            }
            catch (Exception e)
            {
                Log.Once(ref _loggedFailure, "WARN",
                    "[battle-horses] host 判定失败，按非 host 处理: " + e.GetBaseException().Message);
                return false;
            }
        }

        private static object FindController(Mission mission, Type controllerType)
        {
            var behaviors = mission.MissionBehaviors;
            if (behaviors == null)
            {
                return null;
            }
            for (int i = 0; i < behaviors.Count; i++)
            {
                MissionBehavior behavior = behaviors[i];
                if (behavior != null && controllerType.IsInstanceOfType(behavior))
                {
                    return behavior;
                }
            }
            return null;
        }

        private static MethodInfo HostGetter(Type sessionType)
        {
            MethodInfo getter = CoopReflect.Method(sessionType, "get_IsLocalHost");
            if (getter != null && getter.ReturnType == typeof(bool))
            {
                return getter;
            }

            Type[] interfaces = sessionType.GetInterfaces();
            for (int i = 0; i < interfaces.Length; i++)
            {
                getter = CoopReflect.Method(interfaces[i], "get_IsLocalHost");
                if (getter != null && getter.ReturnType == typeof(bool))
                {
                    return getter;
                }
            }
            return null;
        }

        private static void LogUnavailable(string reason)
        {
            Log.Once(ref _loggedUnavailable, "WARN", "[battle-horses] " + reason);
        }
    }
}
