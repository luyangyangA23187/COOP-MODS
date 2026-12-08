using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace MultipleFix
{
    /// <summary>
    /// 原版生成器的容量适配：服务器仍决定兵力，本地只保证士兵与坐骑不会超过原生槽位。
    /// 不替换 troop supplier、不改 AI、不删 Agent，也不要求读取 Coop 的受保护实现。
    /// </summary>
    internal static class BattleSpawnBudget
    {
        private sealed class Budget
        {
            internal readonly int Slots;

            internal Budget(int slots)
            {
                Slots = slots;
            }
        }

        private static readonly ConditionalWeakTable<DefaultBattleMissionAgentSpawnLogic, Budget> Budgets =
            new ConditionalWeakTable<DefaultBattleMissionAgentSpawnLogic, Budget>();

        private static FieldInfo _battleSize;
        private static FieldInfo _contexts;
        private static FieldInfo _contextLogic;
        private static FieldInfo _reservedTroops;
        private static MethodInfo _reserveTroops;
        private static bool _installed;
        private static bool _loggedSpawnFailure;

        internal static string LastError { get; private set; }
        internal static bool Installed { get { return _installed; } }

        internal static bool Install()
        {
            if (_installed)
            {
                return true;
            }
            if (BattleNative.Capacity < 2)
            {
                LastError = "原生 Agent 容量尚未就绪";
                return false;
            }

            HarmonyHandle harmony = HarmonyHost.Create("MultipleFix.BattleSpawnBudget");
            if (harmony == null)
            {
                LastError = "0Harmony 不可用";
                return false;
            }

            try
            {
                Type logicType = typeof(DefaultBattleMissionAgentSpawnLogic);
                Type contextType = typeof(MissionBattleSideSpawnContext);
                _battleSize = RequireField(logicType, "_battleSize", typeof(int));
                _contexts = RequireField(logicType, "_battleSideSpawnContexts", typeof(MissionBattleSideSpawnContext[]));
                _contextLogic = RequireField(contextType, "_spawnLogic", typeof(IBattleMissionAgentSpawnLogic));
                _reservedTroops = RequireField(contextType, "_reservedTroops", typeof(List<IAgentOriginBase>));

                MethodInfo init = CoopReflect.Method(logicType, "InitWithSinglePhase");
                MethodInfo quota = CoopReflect.Method(contextType, "GetReservedTroopQuota", typeof(int));
                MethodInfo spawn = CoopReflect.Method(contextType, "SpawnTroops", typeof(int), typeof(bool));
                _reserveTroops = CoopReflect.Method(contextType, "ReserveTroops", typeof(int));
                if (init == null || quota == null || spawn == null || _reserveTroops == null)
                {
                    throw new MissingMethodException("原版 InitWithSinglePhase/GetReservedTroopQuota/SpawnTroops/ReserveTroops 签名变化");
                }

                bool ok = harmony.Patch(init, CoopReflect.Method(typeof(BattleSpawnBudget), "InitPrefix"), null);
                ok = harmony.Patch(quota, null, CoopReflect.Method(typeof(BattleSpawnBudget), "QuotaPostfix")) && ok;
                ok = harmony.Patch(spawn, CoopReflect.Method(typeof(BattleSpawnBudget), "SpawnPrefix"), null) && ok;
                if (!ok)
                {
                    throw new InvalidOperationException("一条或多条 Harmony 补丁安装失败");
                }

                _installed = true;
                LastError = null;
                Log.Info("[battle-size] 原版生成预算已安装：容量=" + BattleNative.Capacity
                    + "，初始分配与增援均计入坐骑槽位");
                return true;
            }
            catch (Exception e)
            {
                LastError = e.GetBaseException().Message;
                harmony.UnpatchAll();
                Log.Error("[battle-size] 生成预算安装失败并回滚: " + e);
                return false;
            }
        }

        private static FieldInfo RequireField(Type type, string name, Type fieldType)
        {
            FieldInfo field = CoopReflect.FieldInfoOf(type, name);
            if (field == null || field.FieldType != fieldType)
            {
                throw new MissingFieldException(type.FullName, name);
            }
            return field;
        }

        private static DefaultBattleMissionAgentSpawnLogic GetLogic(MissionBattleSideSpawnContext context)
        {
            return context == null ? null : _contextLogic.GetValue(context) as DefaultBattleMissionAgentSpawnLogic;
        }

        private static bool HasBudget(DefaultBattleMissionAgentSpawnLogic logic, out Budget budget)
        {
            budget = null;
            return logic != null && Budgets.TryGetValue(logic, out budget);
        }

        private static int SlotCost(IAgentOriginBase origin, MissionBattleSideSpawnContext context)
        {
            BasicCharacterObject troop = origin == null ? null : origin.Troop;
            if (troop == null)
            {
                return 1;
            }
            if (!context.SpawnWithHorses && (!context.ForceSpawnPlayerMounted || !troop.IsPlayerCharacter))
            {
                return 1;
            }
            if (troop.HasMount())
            {
                return 2;
            }
            foreach (Equipment equipment in troop.BattleEquipments)
            {
                if (equipment[EquipmentIndex.Horse].Item != null)
                {
                    return 2;
                }
            }
            return 1;
        }

        private static int[] CompositionCosts(DefaultBattleMissionAgentSpawnLogic logic,
            MissionBattleSideSpawnContext context, BattleSideEnum side, int count)
        {
            int total = 0;
            int mounted = 0;
            foreach (IAgentOriginBase origin in logic.GetAllTroopsForSide(side))
            {
                total++;
                if (SlotCost(origin, context) == 2)
                {
                    mounted++;
                }
            }
            if (total < count)
            {
                // count 是整侧人数（Coop 按侧总兵力定尺寸），total 只是本机 Reserve 里的那一份；
                // 另一端的兵由 PuppetSpawner 复制过来，不经过这张表。必须按整侧人数建表，
                // 否则 FindBattleSize 会把“别的客户端的兵”当成越界/不可行，把 battleSize
                // 压到本机 reserve 大小（2026-12-06 01:24 的 1047→532 事故）。
                Log.Warn("[battle-size] " + side + " 本机可供兵数 " + total + " 小于计划数 " + count
                    + "，按本机带马比例外推成本表（差额为其它客户端的兵）");
            }
            return BattleSlotBudget.ScaledCompositionCosts(count, total, mounted);
        }

        private static void InitPrefix(DefaultBattleMissionAgentSpawnLogic __instance,
            int defenderTotalSpawn, int attackerTotalSpawn,
            ref int defenderInitialSpawn, ref int attackerInitialSpawn,
            in MissionSpawnSettings spawnSettings)
        {
            if (__instance == null || BattleNative.Capacity < 2)
            {
                return;
            }

            Budget budget = null;
            try
            {
                if (!Budgets.TryGetValue(__instance, out budget))
                {
                    budget = new Budget((int)Math.Min(int.MaxValue, BattleNative.Capacity));
                    Budgets.Add(__instance, budget);
                }

                MissionBattleSideSpawnContext[] contexts =
                    (MissionBattleSideSpawnContext[])_contexts.GetValue(__instance);
                int available = Math.Max(0, budget.Slots - __instance.NumberOfAgents);
                int defenderCount = spawnSettings.InitialTroopsSpawnMethod == MissionSpawnSettings.InitialSpawnMethod.BattleSizeAllocating
                    ? Math.Min(defenderTotalSpawn, available)
                    : Math.Min(defenderInitialSpawn, available);
                int attackerCount = spawnSettings.InitialTroopsSpawnMethod == MissionSpawnSettings.InitialSpawnMethod.BattleSizeAllocating
                    ? Math.Min(attackerTotalSpawn, available)
                    : Math.Min(attackerInitialSpawn, available);
                int[] defenderCosts = CompositionCosts(__instance, contexts[0], BattleSideEnum.Defender, defenderCount);
                int[] attackerCosts = CompositionCosts(__instance, contexts[1], BattleSideEnum.Attacker, attackerCount);

                int battleSize;
                if (spawnSettings.InitialTroopsSpawnMethod == MissionSpawnSettings.InitialSpawnMethod.BattleSizeAllocating)
                {
                    battleSize = BattleSlotBudget.FindBattleSize(available,
                        defenderTotalSpawn, attackerTotalSpawn, defenderInitialSpawn, attackerInitialSpawn,
                        spawnSettings.MaximumBattleSideRatio, spawnSettings.DefenderAdvantageFactor,
                        defenderCosts, attackerCosts);
                }
                else if (spawnSettings.InitialTroopsSpawnMethod == MissionSpawnSettings.InitialSpawnMethod.FreeAllocation)
                {
                    battleSize = BattleSlotBudget.FindBattleSize(available,
                        defenderInitialSpawn, attackerInitialSpawn, defenderInitialSpawn, attackerInitialSpawn,
                        1f, 1f, defenderCosts, attackerCosts);
                    if (defenderInitialSpawn != 0 || attackerInitialSpawn != 0)
                    {
                        BattleSlotBudget.Allocate(battleSize, defenderInitialSpawn, attackerInitialSpawn,
                            defenderInitialSpawn, attackerInitialSpawn, 1f, 1f,
                            out defenderInitialSpawn, out attackerInitialSpawn);
                    }
                }
                else
                {
                    Budgets.Remove(__instance);
                    return;
                }

                _battleSize.SetValue(__instance, battleSize);
                Log.Info("[battle-size] 生成预算: slots=" + budget.Slots + ", occupied=" + __instance.NumberOfAgents
                    + ", initialTroops=" + battleSize + "（含坐骑的槽位约束已生效）");
            }
            catch (Exception e)
            {
                if (budget != null)
                {
                    Budgets.Remove(__instance);
                }
                Log.Error("[battle-size] 初始预算计算失败，本次退回原版参数: " + e);
            }
        }

        private static void QuotaPostfix(MissionBattleSideSpawnContext __instance, int index, ref int __result)
        {
            try
            {
                DefaultBattleMissionAgentSpawnLogic logic = GetLogic(__instance);
                if (!HasBudget(logic, out Budget _))
                {
                    return;
                }
                List<IAgentOriginBase> reserved = (List<IAgentOriginBase>)_reservedTroops.GetValue(__instance);
                if (reserved != null && index >= 0 && index < reserved.Count)
                {
                    __result = SlotCost(reserved[index], __instance);
                }
            }
            catch (Exception e)
            {
                Log.Once(ref _loggedSpawnFailure, "WARN", "[battle-size] 坐骑配额读取失败，保留原值: " + e.Message);
            }
        }

        private static bool SpawnPrefix(MissionBattleSideSpawnContext __instance, ref int number,
            bool isReinforcement, ref int __result)
        {
            try
            {
                DefaultBattleMissionAgentSpawnLogic logic = GetLogic(__instance);
                List<IAgentOriginBase> reserved = (List<IAgentOriginBase>)_reservedTroops.GetValue(__instance);
                if (number <= 0 && !isReinforcement)
                {
                    // 现场探针：Coop 的 phase 初始数可能被扣成 0，先把上下文状态记下来再决定能不能补回。
                    Log.Info("[battle-size] 初始批次请求 0 人：reserved="
                        + (reserved == null ? "null" : reserved.Count.ToString())
                        + "，active=" + __instance.NumberOfActiveTroops
                        + "，logic=" + (logic == null ? "null" : "ok")
                        + "，agents=" + (logic == null ? -1 : logic.NumberOfAgents));
                }

                if (!HasBudget(logic, out Budget budget))
                {
                    if (number <= 0 && !isReinforcement)
                    {
                        Log.Warn("[battle-size] 初始批次请求 0 人，但生成预算未安装，无法补回");
                    }
                    return true;
                }
                if (number <= 0)
                {
                    // Coop 的 phase 初始数会被 ClampPhasesToOwnedShare 按「sideInitial 减去已 supply 指针」扣减；
                    // 玩家自有队伍的 supply 指针在进入 mission 时已经非 0 时，整侧初始数会被扣成 0，原生于是
                    // 只来要 0 个兵，一整侧一个人都不生成（2026-12-06 03:19 的 2000v2000 实测）。
                    // 原版 SpawnTroops 是懒加载：reserve 空时才向 troop supplier 要人，但 number<=0 会直接返回 0，
                    // 所以先主动 ReserveTroops 把该侧还没 supply 的兵拉进 reserve，再按 reserve 补回这一批。
                    // 英雄在部署时已经生成，NumberOfActiveTroops 至少是 1，因此条件放宽到「只有英雄一人」。
                    int active = __instance.NumberOfActiveTroops;
                    int available = budget.Slots - logic.NumberOfAgents;
                    if (!isReinforcement && (reserved == null || reserved.Count == 0) && available > 0 && _reserveTroops != null)
                    {
                        _reserveTroops.Invoke(__instance, new object[] { Math.Min(available, 10000) });
                        reserved = (List<IAgentOriginBase>)_reservedTroops.GetValue(__instance);
                        Log.Info("[battle-size] 初始批次请求 0 人：已向 troop supplier 补拉 reserve="
                            + (reserved == null ? "null" : reserved.Count.ToString())
                            + "，active=" + active + "，空闲槽位=" + available);
                    }
                    if (!isReinforcement && reserved != null && reserved.Count > 0 && active <= 1 && available > 0)
                    {
                        int rescued = Math.Min(reserved.Count, available);
                        if (rescued > 0)
                        {
                            number = rescued;
                            Log.Warn("[battle-size] 初始批次被算成 0：按 reserve 补回 " + rescued
                                + " 人（reserve=" + reserved.Count + "，空闲槽位=" + available + "，已有 agent=" + active + "）");
                        }
                    }
                    if (number <= 0)
                    {
                        return true;
                    }
                }

                if (reserved == null || number > reserved.Count)
                {
                    return true;
                }
                int cost = 0;
                for (int i = 0; i < number; i++)
                {
                    cost += SlotCost(reserved[i], __instance);
                }
                if (cost <= budget.Slots - logic.NumberOfAgents)
                {
                    return true;
                }

                if (isReinforcement)
                {
                    // 与原版容量不足时一样，本波暂缓，下一波再试；不生成半个 Agent。
                    __result = 0;
                    return false;
                }

                // 初始分配已经在 InitPrefix 计算过。若部署期间被其它模组改动，记录并保持原行为，
                // 不能让调用方把“一个都没生成”误记成整批已经生成。
                Log.Error("[battle-size] 初始批次在部署后超出槽位预算，保留原行为: cost=" + cost
                    + ", available=" + (budget.Slots - logic.NumberOfAgents));
                return true;
            }
            catch (Exception e)
            {
                Log.Once(ref _loggedSpawnFailure, "WARN", "[battle-size] 生成预算检查失败，保留原行为: " + e.Message);
                return true;
            }
        }
    }
}
