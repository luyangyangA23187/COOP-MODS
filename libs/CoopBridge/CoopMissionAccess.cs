using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using TaleWorlds.MountAndBlade;

namespace CoopBridge
{
    /// <summary>
    /// Coop 战场控制器、战斗实例与 Agent GUID 注册表的只读入口。
    /// 模组不直接依赖 Missions.dll，也不在业务代码里重复遍历控制器和反射注册表。
    /// </summary>
    internal static class CoopMissionAccess
    {
        private const string ControllerTypeName = "Missions.Battles.CoopBattleController";

        private static readonly ConditionalWeakTable<Mission, object> Registries =
            new ConditionalWeakTable<Mission, object>();

        private static Type _registryType;
        private static MethodInfo _byAgent;
        private static MethodInfo _byId;

        public static string InstanceId(Mission mission)
        {
            object controller = Controller(mission);
            object session = CoopReflect.Invoke(controller, "get_Session");
            object id = CoopReflect.Invoke(session, "get_InstanceId");
            return id == null ? null : Convert.ToString(id);
        }

        public static bool TryGetAgentId(Mission mission, Agent agent, out Guid agentId)
        {
            agentId = Guid.Empty;
            object registry = Registry(mission);
            MethodInfo method = TryGetMethod(registry, true);
            if (registry == null || agent == null || method == null)
            {
                return false;
            }

            object[] args = new object[] { agent, null };
            object result = CoopReflect.InvokeMethod(method, registry, args);
            if (!(result is bool) || !(bool)result || args[1] == null)
            {
                return false;
            }

            object value = CoopReflect.Property(args[1], "AgentId");
            if (!(value is Guid))
            {
                return false;
            }

            agentId = (Guid)value;
            return agentId != Guid.Empty;
        }

        public static bool TryGetAgent(Mission mission, Guid agentId, out Agent agent)
        {
            agent = null;
            object registry = Registry(mission);
            MethodInfo method = TryGetMethod(registry, false);
            if (registry == null || agentId == Guid.Empty || method == null)
            {
                return false;
            }

            object[] args = new object[] { agentId, null };
            object result = CoopReflect.InvokeMethod(method, registry, args);
            if (!(result is bool) || !(bool)result || args[1] == null)
            {
                return false;
            }

            agent = CoopReflect.Property(args[1], "Agent") as Agent;
            return agent != null;
        }

        private static object Registry(Mission mission)
        {
            if (mission == null)
            {
                return null;
            }

            object cached;
            if (Registries.TryGetValue(mission, out cached))
            {
                return cached;
            }

            object controller = Controller(mission);
            object component = FieldFromHierarchy(controller, "coopMissionComponent");
            object registry = CoopReflect.Property(component, "AgentRegistry");
            if (registry != null)
            {
                Registries.Add(mission, registry);
            }
            return registry;
        }

        private static object Controller(Mission mission)
        {
            if (mission == null || mission.MissionBehaviors == null)
            {
                return null;
            }

            for (int i = 0; i < mission.MissionBehaviors.Count; i++)
            {
                MissionBehavior behavior = mission.MissionBehaviors[i];
                if (behavior != null && behavior.GetType().FullName == ControllerTypeName)
                {
                    return behavior;
                }
            }
            return null;
        }

        private static object FieldFromHierarchy(object instance, string name)
        {
            if (instance == null)
            {
                return null;
            }

            try
            {
                for (Type type = instance.GetType(); type != null; type = type.BaseType)
                {
                    FieldInfo field = CoopReflect.FieldInfoOf(type, name);
                    if (field != null)
                    {
                        return field.GetValue(field.IsStatic ? null : instance);
                    }
                }
            }
            catch
            {
                // Coop 未加载或战场控制器尚未初始化时按不可用处理。
            }
            return null;
        }

        private static MethodInfo TryGetMethod(object registry, bool byAgent)
        {
            if (registry == null)
            {
                return null;
            }

            Type type = registry.GetType();
            if (type == _registryType)
            {
                return byAgent ? _byAgent : _byId;
            }

            _registryType = type;
            _byAgent = null;
            _byId = null;
            try
            {
                MethodInfo[] methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo method = methods[i];
                    if (method.Name != "TryGetAgentInfo")
                    {
                        continue;
                    }

                    ParameterInfo[] parameters = method.GetParameters();
                    if (parameters.Length != 2 || !parameters[1].ParameterType.IsByRef)
                    {
                        continue;
                    }

                    if (parameters[0].ParameterType == typeof(Agent))
                    {
                        _byAgent = method;
                    }
                    else if (parameters[0].ParameterType == typeof(Guid))
                    {
                        _byId = method;
                    }
                }
            }
            catch
            {
                // 下一次调用会重试；不让注册表形状变化影响战斗本身。
            }
            return byAgent ? _byAgent : _byId;
        }
    }
}
