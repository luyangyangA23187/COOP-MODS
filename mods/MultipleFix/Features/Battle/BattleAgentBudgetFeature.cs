using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.MountAndBlade;

namespace MultipleFix
{
    /// <summary>Coop BattleAgentBudget.MaxRenderedAgents 硬编码 2000，各生成路径都先检查它；它不知道原生池已扩到 6750，会把后落地一侧算成 0。
    /// MaxRenderedAgents / CountLiveAgents / RemainingCapacity / HasCapacityFor / ClampToCapacity 必须一起对齐；容量未知保持 Coop 原值，mission==null 不限。
    /// CountLiveAgents 另做尸体口径修正，见 CountLivePrefix。</summary>
    internal sealed class BattleAgentBudgetFeature : ModFeature
    {
        private const string AssemblyName = "GameInterface";
        private const string TypeName = "GameInterface.Services.MapEvents.BattleAgentBudget";
        private const int VanillaSlots = 2048;

        private static bool _installed;
        private static bool _gaveUp;
        private static int _attempts;
        private static int _limit;
        private static bool _loggedLimit;
        private static bool _loggedRetry;
        private static bool _loggedLiveShift;

        public override string Id
        {
            get { return "battle_agent_budget"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            // Coop 的预算类只在联机里存在；单机找不到类型就静默放弃，不影响其它功能。
            return true;
        }

        public override bool WaitsForLateAssembly
        {
            get { return true; }
        }

        public override bool TryEnable()
        {
            if (_installed)
            {
                return true;
            }
            if (_gaveUp)
            {
                return false;
            }

            try
            {
                Type budgetType = CoopReflect.FindType(TypeName, AssemblyName);
                if (budgetType == null)
                {
                    _attempts++;
                    if (!_loggedRetry)
                    {
                        _loggedRetry = true;
                        Log.Debug("[battle-budget] 还没看到 Coop 的 BattleAgentBudget，稍后重试");
                    }
                    if (_attempts >= 2400)
                    {
                        _gaveUp = true;
                        Log.Warn("[battle-budget] 等了很久也没看到 BattleAgentBudget，放弃本功能（不影响其它功能）");
                    }
                    return false;
                }

                MethodInfo getMax = CoopReflect.Method(budgetType, "get_MaxRenderedAgents", Type.EmptyTypes);
                MethodInfo countLive = CoopReflect.Method(budgetType, "CountLiveAgents", typeof(Mission));
                MethodInfo remaining = CoopReflect.Method(budgetType, "RemainingCapacity", typeof(int));
                MethodInfo hasCapacity = CoopReflect.Method(budgetType, "HasCapacityFor",
                    typeof(Mission), typeof(int));
                MethodInfo clamp = CoopReflect.Method(budgetType, "ClampToCapacity",
                    typeof(Mission), typeof(int));
                if (getMax == null || countLive == null || remaining == null || hasCapacity == null || clamp == null)
                {
                    _gaveUp = true;
                    Log.Error("[battle-budget] BattleAgentBudget 的容量成员签名变化，跳过本功能");
                    return false;
                }

                HarmonyHandle handle = HarmonyHost.Create("MultipleFix.BattleAgentBudget");
                if (handle == null)
                {
                    Log.Warn("[battle-budget] 0Harmony 不可用，跳过（联机时由 Coop 提供）");
                    return false;
                }

                bool patched = handle.Patch(getMax,
                        CoopReflect.Method(typeof(BattleAgentBudgetFeature), "MaxRenderedPrefix"));
                patched = handle.Patch(countLive,
                    CoopReflect.Method(typeof(BattleAgentBudgetFeature), "CountLivePrefix")) && patched;
                patched = handle.Patch(remaining,
                    CoopReflect.Method(typeof(BattleAgentBudgetFeature), "RemainingPrefix")) && patched;
                patched = handle.Patch(hasCapacity,
                    CoopReflect.Method(typeof(BattleAgentBudgetFeature), "HasCapacityPrefix")) && patched;
                patched = handle.Patch(clamp,
                    CoopReflect.Method(typeof(BattleAgentBudgetFeature), "ClampPrefix")) && patched;
                if (!patched)
                {
                    handle.UnpatchAll();
                    _gaveUp = true;
                    Log.Error("[battle-budget] 补丁安装失败，已回滚本功能补丁");
                    return false;
                }

                _installed = true;
                Log.Info("[battle-budget] 补丁已安装：Coop 写死的 2000 同屏上限改由本机原生容量决定"
                    + "（容量就绪后首次生成时打印实际上限）");
                return true;
            }
            catch (Exception e)
            {
                _gaveUp = true;
                Log.Error("[battle-budget] 启用失败: " + e);
                return false;
            }
        }

        /// <summary>原生容量可能晚于补丁安装（BattleNative 在 OnApplicationTick 里初始化），所以每次调用都重新解析一次；
        /// 拿不到容量就返回 0，让补丁放行、保持 Coop 原行为。</summary>
        private static int CurrentLimit()
        {
            int cached = _limit;
            if (cached > 0)
            {
                return cached;
            }

            uint capacity;
            try
            {
                capacity = BattleNative.Capacity;
            }
            catch
            {
                return 0;
            }
            if (capacity < 2 || capacity > int.MaxValue)
            {
                return 0;
            }

            int native = (int)capacity;
            Config cfg = MultipleFixSubModule.Cfg;
            int configured = cfg == null ? 0 : cfg.BattleMaxLiveAgents;
            int limit = configured > 0 ? Math.Min(configured, native) : native;
            if (limit < BattleSizeFeature.Minimum)
            {
                limit = BattleSizeFeature.Minimum;
            }
            if (!_loggedLimit && configured > native)
            {
                _loggedLimit = true;
                Log.Warn("[battle-budget] battle_max_live_agents=" + configured + " 超过本机原生容量 "
                    + native + "，按 " + native + " 处理");
            }
            _limit = limit;
            Log.Info("[battle-budget] Coop 同屏 Agent 上限 2000 -> " + limit + "（本机原生容量 " + native + "）");
            return limit;
        }

        private static bool MaxRenderedPrefix(ref int __result)
        {
            int limit = CurrentLimit();
            if (limit <= 0)
            {
                return true;
            }
            __result = limit;
            return false;
        }

        /// <summary>1.5.7 起 Coop 的 CountLiveAgents 仍返回 AllAgents（含已移除、待引擎删除的尸体）。
        /// 原生池扩容后尸体有单独的余量，预算该按活体算、并保证引擎槽位占满时归零：
        /// 取 max(活体数, 本机预算 - 引擎剩余槽位)。本机预算 == 原生容量（默认）时结果与 Coop 原值一致，
        /// 只有在 battle_max_live_agents 配得比原生容量小、给尸体留了余地时才生效。</summary>
        private static bool CountLivePrefix(Mission mission, ref int __result)
        {
            int limit = CurrentLimit();
            int slots = NativeSlots();
            if (limit <= 0 || slots <= VanillaSlots)
            {
                return true;
            }
            try
            {
                if (mission == null || mission.Agents == null || mission.AllAgents == null)
                {
                    return true;
                }
                int alive = mission.Agents.Count;
                int slotsLeft = slots - mission.AllAgents.Count;
                if (slotsLeft < 0)
                {
                    slotsLeft = 0;
                }
                int byBudget = limit - slotsLeft;
                __result = byBudget > alive ? byBudget : alive;
                if (!_loggedLiveShift && alive < mission.AllAgents.Count)
                {
                    _loggedLiveShift = true;
                    Log.Info("[battle-budget] 尸体口径生效：活体 " + alive + " / 全部 " + mission.AllAgents.Count
                        + " / 本机预算 " + limit);
                }
                return false;
            }
            catch
            {
                return true;
            }
        }

        private static int NativeSlots()
        {
            try
            {
                uint capacity = BattleNative.Capacity;
                if (capacity < 2 || capacity > int.MaxValue)
                {
                    return 0;
                }
                return (int)capacity;
            }
            catch
            {
                return 0;
            }
        }

        private static bool RemainingPrefix(int liveAgents, ref int __result)
        {
            int limit = CurrentLimit();
            if (limit <= 0)
            {
                return true;
            }
            int remaining = limit - liveAgents;
            __result = remaining > 0 ? remaining : 0;
            return false;
        }

        private static bool HasCapacityPrefix(Mission mission, int slotsNeeded, ref bool __result)
        {
            int limit = CurrentLimit();
            if (limit <= 0)
            {
                return true;
            }
            __result = mission == null || CountLive(mission) + slotsNeeded <= limit;
            return false;
        }

        private static bool ClampPrefix(Mission mission, int requested, ref int __result)
        {
            int limit = CurrentLimit();
            if (limit <= 0)
            {
                return true;
            }
            if (mission == null)
            {
                __result = requested;
                return false;
            }
            int remaining = limit - CountLive(mission);
            if (remaining < 0)
            {
                remaining = 0;
            }
            __result = requested < remaining ? requested : remaining;
            return false;
        }

        private static int CountLive(Mission mission)
        {
            try
            {
                return mission == null || mission.AllAgents == null ? 0 : mission.AllAgents.Count;
            }
            catch
            {
                return 0;
            }
        }
    }
}
