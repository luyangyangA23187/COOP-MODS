using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion
{
    /// <summary>Coop host 是服务器选中的玩家客户端，必须读 CoopBattleController.Session.IsLocalHost；探测失败按非 host。</summary>
    internal static class BattleHostProbe
    {
        private const string ControllerTypeName = "Missions.Battles.CoopBattleController";
        private const string ControllerAssemblyHint = "Missions";
        private const int CacheMs = 1000;

        public static bool ForceHost;

        private static readonly object Gate = new object();

        private static Type _controllerType;
        private static string _controllerAssembly;
        private static bool _loggedResolved;

        private static bool _cachedValue;
        private static int _cacheUntil;
        private static bool _hasCached;
        private static bool _hasLoggedValue;
        private static bool _lastLoggedValue;

        private static bool _loggedNoType;
        private static bool _loggedNoBehavior;
        private static bool _loggedNoSessionGetter;
        private static bool _loggedNoSession;
        private static bool _loggedNoHostGetter;
        private static bool _loggedNoHostValue;
        private static bool _loggedNotHost;
        private static bool _loggedForce;
        private static bool _loggedException;

        public static bool IsLocalHost
        {
            get
            {
                if (ForceHost)
                {
                    Log.Once(ref _loggedForce, "WARN ",
                        "[host-probe] force_host=true：强制按 host 处理（仅测试用，正式联机请改回 false）");
                    return true;
                }

                lock (Gate)
                {
                    int now = Environment.TickCount;
                    if (_hasCached && unchecked(now - _cacheUntil) < 0)
                    {
                        return _cachedValue;
                    }

                    bool value = Probe();
                    _cachedValue = value;
                    _cacheUntil = unchecked(now + CacheMs);
                    _hasCached = true;

                    if (!_hasLoggedValue || _lastLoggedValue != value)
                    {
                        _hasLoggedValue = true;
                        _lastLoggedValue = value;
                        Log.Info("[host-probe] 本机 host 判定 = " + (value ? "true" : "false")
                            + " | " + DescribeUnlocked());
                    }

                    return value;
                }
            }
        }

        public static void Reset()
        {
            lock (Gate)
            {
                _hasCached = false;
                _hasLoggedValue = false;
                _loggedNoType = false;
                _loggedNoBehavior = false;
                _loggedNoSessionGetter = false;
                _loggedNoSession = false;
                _loggedNoHostGetter = false;
                _loggedNoHostValue = false;
                _loggedNotHost = false;
                _loggedException = false;
            }
        }

        public static string Describe()
        {
            lock (Gate)
            {
                return DescribeUnlocked();
            }
        }

        private static string DescribeUnlocked()
        {
            if (ForceHost)
            {
                return "coop-battle-controller=forced | host=forced(force_host)";
            }

            string host = _hasCached ? (_cachedValue ? "true" : "false") : "?";
            if (_controllerType == null)
            {
                return "coop-battle-controller=未解析 | host=" + host;
            }

            return "coop-battle-controller=" + (_controllerAssembly ?? "?")
                + " | host=" + host;
        }

        private static bool Probe()
        {
            try
            {
                Mission mission = Mission.Current;
                if (mission == null)
                {
                    return false;
                }

                Type controllerType = ResolveControllerType();
                if (controllerType == null)
                {
                    Unavailable(ref _loggedNoType,
                        "找不到 " + ControllerTypeName + "（单机 / Coop 未加载 / 类型改名）");
                    return false;
                }

                object controller = FindBehavior(mission, controllerType);
                if (controller == null)
                {
                    Unavailable(ref _loggedNoBehavior,
                        "mission.MissionBehaviors 里没有 " + ControllerTypeName + "（本场不是 Coop 战场，或控制器还没挂上）");
                    LogBehaviorList(mission);
                    return false;
                }

                MethodInfo sessionGetter = CoopReflect.Method(controllerType, "get_Session");
                if (sessionGetter == null)
                {
                    Unavailable(ref _loggedNoSessionGetter,
                        ControllerTypeName + " 上找不到 Session 属性的 getter（成员改名？）");
                    return false;
                }

                object session = CoopReflect.Invoke(controller, "get_Session");
                if (session == null)
                {
                    Unavailable(ref _loggedNoSession, "CoopBattleController.Session 为 null（战斗会话还没建立）");
                    return false;
                }

                MethodInfo hostGetter = HostGetter(session);
                if (hostGetter == null)
                {
                    Unavailable(ref _loggedNoHostGetter,
                        "Session 类型 " + session.GetType().FullName + " 上找不到 bool IsLocalHost（成员改名？）");
                    return false;
                }

                object raw = CoopReflect.Invoke(session, "get_IsLocalHost");
                bool host;
                if (raw is bool)
                {
                    host = (bool)raw;
                }
                else
                {
                    // getter 抛异常时 CoopReflect.Invoke 会吞掉并返回 null。
                    Unavailable(ref _loggedNoHostValue,
                        "Session.IsLocalHost 取值失败（getter 抛异常 / 属性类型不是 bool）");
                    return false;
                }

                Log.Debug("[host-probe] 解析成功: controller=" + controller.GetType().FullName
                    + " | session=" + session.GetType().FullName
                    + " | IsLocalHost=" + (host ? "true" : "false"));

                if (!host)
                {
                    object instanceId = CoopReflect.Invoke(session, "get_InstanceId");
                    Log.Once(ref _loggedNotHost, "INFO ",
                        "[host-probe] 已找到 Coop 战斗控制器，但 IsLocalHost=false（instanceId="
                        + (instanceId == null ? "null" : Convert.ToString(instanceId))
                        + "）：本机不是这场战斗选中的 host，或战斗实例还没开始；host-only 功能按非 host 处理");
                }

                return host;
            }
            catch (Exception e)
            {
                Unavailable(ref _loggedException, "探测抛异常: " + e.Message);
                return false;
            }
        }

        /// <summary>同一 Coop 可能加载成两份程序集，类型匹配须在 IsInstanceOfType 失败时按全名/短名兜底。</summary>
        private static object FindBehavior(Mission mission, Type controllerType)
        {
            try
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

                for (int i = 0; i < behaviors.Count; i++)
                {
                    MissionBehavior behavior = behaviors[i];
                    if (behavior == null)
                    {
                        continue;
                    }

                    Type t = behavior.GetType();
                    if (string.Equals(t.FullName, ControllerTypeName, StringComparison.Ordinal)
                        || string.Equals(t.Name, "CoopBattleController", StringComparison.Ordinal))
                    {
                        return behavior;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Debug("[host-probe] 读取 MissionBehaviors 失败: " + e.Message);
            }

            return null;
        }

        private static void LogBehaviorList(Mission mission)
        {
            try
            {
                var behaviors = mission.MissionBehaviors;
                if (behaviors == null)
                {
                    return;
                }

                string list = string.Empty;
                for (int i = 0; i < behaviors.Count; i++)
                {
                    if (behaviors[i] == null)
                    {
                        continue;
                    }

                    list += (list.Length == 0 ? string.Empty : ", ") + behaviors[i].GetType().Name;
                }

                Log.Debug("[host-probe] 本场 behaviors(" + behaviors.Count + "): " + list);
            }
            catch
            {
                // ignore
            }
        }

        private static MethodInfo HostGetter(object session)
        {
            Type type = session.GetType();
            MethodInfo getter = CoopReflect.Method(type, "get_IsLocalHost");
            if (getter != null && getter.ReturnType == typeof(bool))
            {
                return getter;
            }

            // 会话对象可能是代理类型：属性只在接口（IBattleSession）上。
            Type[] interfaces;
            try
            {
                interfaces = type.GetInterfaces();
            }
            catch
            {
                return null;
            }

            for (int i = 0; i < interfaces.Length; i++)
            {
                MethodInfo fromInterface = CoopReflect.Method(interfaces[i], "get_IsLocalHost");
                if (fromInterface != null && fromInterface.ReturnType == typeof(bool))
                {
                    return fromInterface;
                }
            }

            return null;
        }

        private static Type ResolveControllerType()
        {
            if (_controllerType != null)
            {
                return _controllerType;
            }

            Type type = CoopReflect.FindType(ControllerTypeName, ControllerAssemblyHint);
            if (type == null)
            {
                return null;
            }

            _controllerType = type;
            try
            {
                _controllerAssembly = type.Assembly.GetName().Name;
            }
            catch
            {
                _controllerAssembly = "?";
            }

            if (!_loggedResolved)
            {
                _loggedResolved = true;
                Log.Info("[host-probe] 已解析 " + ControllerTypeName + " @ " + _controllerAssembly);
            }

            return type;
        }

        private static void Unavailable(ref bool flag, string reason)
        {
            Log.Once(ref flag, "WARN ",
                "[host-probe] host 判定不可用（" + reason + "），按非 host 处理：敌方号角 / 自动卸马等 host-only 功能静音");
        }
    }
}
