using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace CoopBattleImmersion
{
    /// <summary>
    /// 旗手原生崩溃的一次性全链路诊断。只在本模组生成旗手的同一线程上启用，
    /// 不拦截、不改写 SpawnAgent 或 Coop 的同步结果。Log.Info 每行直接写盘，
    /// 即使随后发生无法由 CLR 捕获的访问冲突，也能保留最后一个已到达的边界。
    /// </summary>
    internal static class BannerSpawnDiagnostics
    {
        [ThreadStatic] private static bool _active;
        [ThreadStatic] private static int _id;

        private static int _nextId;
        private static bool _installed;
        private static readonly List<int> ObserveNextTick = new List<int>();

        internal static void Install()
        {
            if (_installed)
            {
                return;
            }
            _installed = true;

            HarmonyHandle harmony = HarmonyHost.Create("coop.battleimmersion.banner-trace");
            if (harmony == null)
            {
                Log.Error("[banner-trace] Harmony 不可用，无法安装全链路诊断");
                return;
            }

            Patch(harmony, typeof(Mission), "SpawnAgent",
                new[] { typeof(AgentBuildData), typeof(bool) },
                nameof(NativeEnter), nameof(SpawnAgentExit));
            Patch(harmony, typeof(Mission), "BuildAgent",
                new[] { typeof(Agent), typeof(AgentBuildData) },
                nameof(NativeEnter), nameof(NativeExit));
            Patch(harmony, typeof(Agent), "InitializeSpawnEquipment",
                new[] { typeof(Equipment) },
                nameof(AgentEquipmentEnter), nameof(NativeExit));
            Patch(harmony, typeof(Agent), "InitializeMissionEquipment",
                new[] { typeof(MissionEquipment), typeof(Banner) },
                nameof(NativeEnter), nameof(NativeExit));
            Patch(harmony, typeof(Agent), "Build",
                new[] { typeof(AgentBuildData) },
                nameof(NativeEnter), nameof(NativeExit));
            Patch(harmony, typeof(Agent), "EquipItemsFromSpawnEquipment",
                new[] { typeof(bool), typeof(bool), typeof(bool), typeof(int) },
                nameof(NativeEnter), nameof(NativeExit));
            Patch(harmony, typeof(Agent), "InitializeComponents", Type.EmptyTypes,
                nameof(NativeEnter), nameof(NativeExit));
            Patch(harmony, typeof(Agent), "PreloadForRendering", Type.EmptyTypes,
                nameof(NativeEnter), nameof(NativeExit));

            Type capture = CoopReflect.FindType(
                "GameInterface.Services.MapEvents.Patches.BattleAgentSpawnedPatch", "GameInterface");
            Patch(harmony, capture, "Postfix", new[] { typeof(Agent) },
                nameof(CoopCaptureEnter), nameof(CoopCaptureExit));

            Type replicator = CoopReflect.FindType("Missions.Battles.OwnedAgentReplicator", "Missions");
            Patch(harmony, replicator, "Handle_AgentSpawnedInBattle", null,
                nameof(CoopRegistryEnter), nameof(CoopRegistryExit));

            Log.Info("[banner-trace] 全链路诊断安装完成：Clone -> native Build -> Coop capture/registry -> post-tick");
        }

        internal static void Begin(Agent source, ItemObject banner, bool isLarge, PartyBase party)
        {
            _id = ++_nextId;
            _active = true;
            Safe(delegate
            {
                CharacterObject troop = source == null ? null : source.Character as CharacterObject;
                Log.Info("[banner-trace] #" + _id + " BEGIN kind=" + (isLarge ? "large" : "small")
                    + ", source=" + Index(source)
                    + ", troop=" + Id(troop)
                    + ", sourceOrigin=" + TypeName(source == null ? null : source.Origin)
                    + ", party=" + (party == null ? "<null>" : party.ToString())
                    + ", team=" + (source == null || source.Team == null ? "<null>" : source.Team.Side.ToString())
                    + ", formation=" + (source == null || source.Formation == null
                        ? "<null>" : source.Formation.FormationIndex.ToString())
                    + ", active=" + (source != null && source.IsActive())
                    + ", missionAgents=" + (Mission.Current == null ? -1 : Mission.Current.Agents.Count)
                    + ", position=" + (source == null ? "<null>" : source.Position.ToString()));
                DumpItem(banner);
                if (source != null)
                {
                    DumpSpawnEquipment("source", source.SpawnEquipment);
                    DumpMissionEquipment("source", source.Equipment);
                }
            });
        }

        internal static void Step(string stage)
        {
            if (_active)
            {
                Log.Info("[banner-trace] #" + _id + " " + stage);
            }
        }

        internal static void End()
        {
            Step("END");
            _active = false;
        }

        internal static void Track(Agent clone)
        {
            if (clone != null)
            {
                ObserveNextTick.Add(clone.Index);
            }
        }

        internal static void AfterTick(Mission mission)
        {
            if (mission == null || ObserveNextTick.Count == 0)
            {
                return;
            }

            int[] indices = ObserveNextTick.ToArray();
            ObserveNextTick.Clear();
            foreach (int index in indices)
            {
                Agent agent = null;
                for (int i = 0; i < mission.Agents.Count; i++)
                {
                    if (mission.Agents[i] != null && mission.Agents[i].Index == index)
                    {
                        agent = mission.Agents[i];
                        break;
                    }
                }

                Safe(delegate
                {
                    Log.Info("[banner-trace] POST-TICK agent=" + index
                        + ", found=" + (agent != null)
                        + ", active=" + (agent != null && agent.IsActive())
                        + ", origin=" + TypeName(agent == null ? null : agent.Origin)
                        + ", team=" + (agent == null || agent.Team == null ? "<null>" : agent.Team.Side.ToString())
                        + ", formation=" + (agent == null || agent.Formation == null
                            ? "<null>" : agent.Formation.FormationIndex.ToString()));
                    if (agent != null)
                    {
                        DumpSpawnEquipment("post-tick#" + index, agent.SpawnEquipment);
                        DumpMissionEquipment("post-tick#" + index, agent.Equipment);
                    }
                });
            }
        }

        internal static void DumpBuildData(AgentBuildData data)
        {
            Safe(delegate
            {
                if (data == null)
                {
                    Log.Info("[banner-trace] #" + _id + " buildData=<null>");
                    return;
                }
                Log.Info("[banner-trace] #" + _id + " BUILD-DATA character=" + Id(data.AgentCharacter)
                    + ", origin=" + TypeName(data.AgentOrigin)
                    + ", team=" + (data.AgentTeam == null ? "<null>" : data.AgentTeam.Side.ToString())
                    + ", formation=" + (data.AgentFormation == null
                        ? "<null>" : data.AgentFormation.FormationIndex.ToString())
                    + ", equipmentRef=" + Ref(data.AgentOverridenSpawnEquipment)
                    + ", banner=" + (data.AgentBanner == null ? "<null>" : "present")
                    + ", bannerItem=" + Id(data.AgentBannerItem)
                    + ", noHorses=" + data.AgentNoHorses
                    + ", initialPosition=" + data.AgentInitialPosition);
            });
        }

        internal static void DumpSpawnEquipment(string label, Equipment equipment)
        {
            Safe(delegate
            {
                if (equipment == null)
                {
                    Log.Info("[banner-trace] #" + _id + " EQUIPMENT " + label + " = <null>");
                    return;
                }
                StringBuilder text = new StringBuilder();
                for (int i = 0; i <= (int)EquipmentIndex.HorseHarness; i++)
                {
                    EquipmentElement element = equipment[(EquipmentIndex)i];
                    text.Append(((EquipmentIndex)i).ToString()).Append('=')
                        .Append(element.IsEmpty ? "<empty>" : Id(element.Item)).Append("; ");
                }
                Log.Info("[banner-trace] #" + _id + " EQUIPMENT " + label
                    + " ref=" + Ref(equipment) + " " + text);
            });
        }

        internal static void DumpMissionEquipment(string label, MissionEquipment equipment)
        {
            Safe(delegate
            {
                if (equipment == null)
                {
                    Log.Info("[banner-trace] #" + _id + " MISSION-EQUIPMENT " + label + " = <null>");
                    return;
                }
                StringBuilder text = new StringBuilder();
                for (int i = 0; i <= (int)EquipmentIndex.ExtraWeaponSlot; i++)
                {
                    MissionWeapon weapon = equipment[(EquipmentIndex)i];
                    text.Append(((EquipmentIndex)i).ToString()).Append('=')
                        .Append(weapon.IsEmpty ? "<empty>" : Id(weapon.Item)).Append("; ");
                }
                Log.Info("[banner-trace] #" + _id + " MISSION-EQUIPMENT " + label + " " + text);
            });
        }

        private static void Patch(HarmonyHandle harmony, Type type, string method, Type[] signature,
            string prefix, string postfix)
        {
            MethodInfo original = signature == null
                ? CoopReflect.Method(type, method)
                : CoopReflect.Method(type, method, signature);
            bool ok = harmony.Patch(original, PatchMethod(prefix), PatchMethod(postfix),
                PatchMethod(nameof(ManagedException)), 0);
            Log.Info("[banner-trace] patch " + (type == null ? "<null-type>" : type.FullName)
                + "." + method + " => " + (ok ? "ok" : "FAILED"));
        }

        private static MethodInfo PatchMethod(string name)
        {
            return typeof(BannerSpawnDiagnostics).GetMethod(name,
                BindingFlags.Static | BindingFlags.NonPublic);
        }

        private static void NativeEnter(MethodBase __originalMethod, object[] __args)
        {
            if (_active)
            {
                Log.Info("[banner-trace] #" + _id + " ENTER " + __originalMethod.DeclaringType.FullName
                    + "." + __originalMethod.Name + " args=" + DescribeArgs(__args));
            }
        }

        private static void NativeExit(MethodBase __originalMethod)
        {
            if (_active)
            {
                Log.Info("[banner-trace] #" + _id + " EXIT " + __originalMethod.DeclaringType.FullName
                    + "." + __originalMethod.Name);
            }
        }

        private static void AgentEquipmentEnter(Agent __instance, Equipment spawnEquipment)
        {
            if (_active)
            {
                Log.Info("[banner-trace] #" + _id + " ENTER Agent.InitializeSpawnEquipment agent="
                    + Index(__instance));
                DumpSpawnEquipment("native-input#" + Index(__instance), spawnEquipment);
            }
        }

        private static void SpawnAgentExit(Agent __result)
        {
            if (_active)
            {
                Log.Info("[banner-trace] #" + _id + " EXIT Mission.SpawnAgent (含 Coop postfix) result="
                    + Index(__result));
            }
        }

        private static void CoopCaptureEnter(object[] __args)
        {
            if (_active)
            {
                Agent agent = __args != null && __args.Length > 0 ? __args[0] as Agent : null;
                Log.Info("[banner-trace] #" + _id + " ENTER Coop.BattleAgentSpawnedPatch result="
                    + Index(agent));
            }
        }

        private static void CoopCaptureExit(object[] __args)
        {
            if (_active)
            {
                Agent agent = __args != null && __args.Length > 0 ? __args[0] as Agent : null;
                Log.Info("[banner-trace] #" + _id + " EXIT Coop.BattleAgentSpawnedPatch result="
                    + Index(agent));
            }
        }

        private static void CoopRegistryEnter(object[] __args)
        {
            if (!_active)
            {
                return;
            }
            Agent agent = PayloadAgent(__args);
            Log.Info("[banner-trace] #" + _id + " ENTER Coop.OwnedAgentReplicator agent=" + Index(agent));
        }

        private static void CoopRegistryExit(object[] __args)
        {
            if (_active)
            {
                Log.Info("[banner-trace] #" + _id + " EXIT Coop.OwnedAgentReplicator agent="
                    + Index(PayloadAgent(__args)));
            }
        }

        private static void ManagedException(MethodBase __originalMethod, Exception __exception)
        {
            if (_active && __exception != null)
            {
                Log.Error("[banner-trace] #" + _id + " MANAGED-EXCEPTION "
                    + __originalMethod.DeclaringType.FullName + "." + __originalMethod.Name
                    + " :: " + __exception);
            }
        }

        private static Agent PayloadAgent(object[] args)
        {
            if (args == null || args.Length == 0 || args[0] == null)
            {
                return null;
            }
            object what = CoopReflect.Property(args[0], "What");
            return CoopReflect.Property(what, "Agent") as Agent;
        }

        private static string DescribeArgs(object[] args)
        {
            if (args == null)
            {
                return "<null>";
            }
            List<string> parts = new List<string>();
            foreach (object arg in args)
            {
                Agent agent = arg as Agent;
                if (agent != null) parts.Add("agent=" + Index(agent));
                else if (arg is AgentBuildData) parts.Add("buildData=" + Id(((AgentBuildData)arg).AgentCharacter));
                else parts.Add(arg == null ? "<null>" : arg.GetType().Name + ":" + arg);
            }
            return string.Join(", ", parts.ToArray());
        }

        private static void DumpItem(ItemObject item)
        {
            if (item == null)
            {
                Log.Info("[banner-trace] #" + _id + " ITEM <null>");
                return;
            }
            BannerComponent component = item.BannerComponent;
            Log.Info("[banner-trace] #" + _id + " ITEM id=" + item.StringId
                + ", type=" + item.ItemType
                + ", isBanner=" + item.IsBannerItem
                + ", bannerComponent=" + (component != null)
                + ", effect=" + (component == null || component.BannerEffect == null
                    ? "<null>" : component.BannerEffect.StringId));
        }

        private static string Index(Agent agent)
        {
            return agent == null ? "<null>" : agent.Index.ToString();
        }

        private static string Id(MBObjectBase value)
        {
            return value == null ? "<null>" : value.StringId;
        }

        private static string TypeName(object value)
        {
            return value == null ? "<null>" : value.GetType().FullName;
        }

        private static string Ref(object value)
        {
            return value == null ? "<null>" : RuntimeHelpers.GetHashCode(value).ToString();
        }

        private static void Safe(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Log.Error("[banner-trace] 诊断读取失败（不改变原流程）: " + e);
            }
        }
    }
}
