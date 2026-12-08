using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.MountAndBlade;

namespace MultipleFix
{
    /// <summary>
    /// 服务端覆盖 Coop 的战场人数；双端把原版容量 getter 对齐到已验证的原生容量。
    /// 实际生成预算由 BattleSpawnBudget 负责，不能再用“GetBattleSize 返回变大”代替实战生效。
    /// </summary>
    internal sealed class BattleSizeFeature : ModFeature
    {
        internal const int Minimum = 200;
        internal const int Maximum = BattleNative.AgentCapacity;

        private const string ProviderTypeName = "Missions.Battles.BattleSizeProvider";
        private const string TargetMethodName = "GetBattleSize";
        private const string MissionsAssemblyName = "Missions";

        private static bool _installed;
        private static bool _gaveUp;
        private static int _attempts;
        private static int _overrideValue;
        private static int _loggedFrom = int.MinValue;
        private static int _loggedTo = int.MinValue;
        private static bool _loggedBadResult;
        private static bool _loggedBadConfig;
        private static bool _loggedNativeFailure;

        public override string Id
        {
            get { return "battle_size_override"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            // 客户端即使读不到服务器配置，也必须安装容量对齐；人数覆盖本身只在服务端写返回值。
            return Env.IsClient || (cfg != null && cfg.BattleSizeOverride);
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
                Config cfg = MultipleFixSubModule.Cfg;
                int requested = cfg == null ? 1000 : cfg.BattleSize;
                _overrideValue = Clamp(requested);
                if (ClampNeeded(requested))
                {
                    Log.Warn("[battle-size] battle_size=" + requested + " 超出范围 [" + Minimum + ", "
                        + Maximum + "]，按 " + _overrideValue + " 处理");
                }
                if (Env.IsClient && BattleNative.Capacity == 0)
                {
                    Log.Once(ref _loggedNativeFailure, "WARN",
                        "[battle-size] 本机原生扩容未就绪；请检查启动阶段的 [battle-native] 错误，超过原生容量的兵力不会可靠生成");
                }

                // 只认 Coop 已加载的 Missions.dll，绝不 LoadFrom 第二份。
                Assembly missions = CoopReflect.FindAssembly(MissionsAssemblyName);
                if (missions == null)
                {
                    _attempts++;
                    if (_attempts == 1 || _attempts % 120 == 0)
                    {
                        Log.Debug("[battle-size] Missions.dll 还没加载（第 " + _attempts + " 次尝试），稍后重试");
                    }
                    if (_attempts >= 2400)
                    {
                        _gaveUp = true;
                        Log.Warn("[battle-size] 等了很久也没看到 Missions.dll，放弃本功能（不影响其它功能）");
                    }
                    return false;
                }

                Type providerType = missions.GetType(ProviderTypeName, false);
                MethodInfo provider = CoopReflect.Method(providerType, TargetMethodName, Type.EmptyTypes);
                MethodInfo capacity = CoopReflect.Method(typeof(DefaultBattleMissionAgentSpawnLogic),
                    "get_MaxNumberOfAgentsForMission", Type.EmptyTypes);
                if (provider == null || provider.ReturnType != typeof(int) || capacity == null)
                {
                    _gaveUp = true;
                    Log.Error("[battle-size] 找不到 BattleSizeProvider.GetBattleSize 或原版 Agent 容量 getter");
                    return false;
                }

                HarmonyHandle handle = HarmonyHost.Create("MultipleFix.BattleSize");
                if (handle == null)
                {
                    Log.Warn("[battle-size] 0Harmony 不可用，跳过（联机时由 Coop 提供）");
                    return false;
                }

                bool patched = handle.Patch(provider, null,
                    CoopReflect.Method(typeof(BattleSizeFeature), "Postfix"));
                // Coop 也可能调整同一 getter；Priority.Last 保证已验证的原生容量最后写回。
                patched = handle.Patch(capacity, null,
                    CoopReflect.Method(typeof(BattleSizeFeature), "CapacityPostfix"), null, 0) && patched;
                if (!patched)
                {
                    handle.UnpatchAll();
                    _gaveUp = true;
                    Log.Error("[battle-size] 人数或容量补丁安装失败，已回滚本功能补丁");
                    return false;
                }

                _installed = true;
                string capacityDescription = Env.IsServer
                    ? "服务端不渲染，客户端各自校验 6750 槽位"
                    : "本机 Agent 容量=" + (BattleNative.Capacity == 0 ? "原生默认" : BattleNative.Capacity.ToString());
                Log.Info("[battle-size] 补丁已安装: 服务端战场人数=" + _overrideValue
                    + "；" + capacityDescription
                    + "；生成预算=" + (BattleSpawnBudget.Installed ? "已安装" : "未安装/服务端无需安装"));
                return true;
            }
            catch (Exception e)
            {
                _gaveUp = true;
                Log.Error("[battle-size] 启用失败: " + e);
                return false;
            }
        }

        private static void Postfix(ref int __result)
        {
            if (!Env.IsServer)
            {
                return;
            }
            try
            {
                int configured = _overrideValue;
                if (configured <= 0)
                {
                    return;
                }
                int coopValue = __result;
                if (coopValue <= 0)
                {
                    Log.Once(ref _loggedBadResult, "WARN",
                        "[battle-size] 目标方法返回 " + coopValue + "（<=0，视为未初始化），本次不覆盖");
                    return;
                }

                int safeCoop = Clamp(coopValue);
                int safeWanted = Clamp(configured);
                if (safeCoop != coopValue)
                {
                    Log.Once(ref _loggedBadResult, "WARN", "[battle-size] 原返回值 " + coopValue
                        + " 超出 [" + Minimum + ", " + Maximum + "]，按 " + safeCoop + " 处理");
                }
                if (safeWanted != configured)
                {
                    Log.Once(ref _loggedBadConfig, "WARN", "[battle-size] 配置值 " + configured
                        + " 超出 [" + Minimum + ", " + Maximum + "]，按 " + safeWanted + " 处理");
                }

                if (_loggedFrom != safeCoop || _loggedTo != safeWanted)
                {
                    _loggedFrom = safeCoop;
                    _loggedTo = safeWanted;
                    Log.Info("[battle-size] 战场人数覆盖: Coop 算出 " + safeCoop + " -> " + safeWanted);
                }
                __result = safeWanted;
            }
            catch (Exception e)
            {
                Log.Error("[battle-size] postfix 异常: " + e);
            }
        }

        private static void CapacityPostfix(ref int __result)
        {
            uint capacity = BattleNative.Capacity;
            if (capacity >= 2 && capacity <= int.MaxValue)
            {
                __result = (int)capacity;
            }
        }

        internal static int Clamp(int value)
        {
            if (value < Minimum)
            {
                return Minimum;
            }
            if (value > Maximum)
            {
                return Maximum;
            }
            return value;
        }

        private static bool ClampNeeded(int value)
        {
            return value < Minimum || value > Maximum;
        }
    }
}
