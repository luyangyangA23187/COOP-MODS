using System;
using System.Reflection;
using CoopBridge;

namespace MultipleFix
{
    /// <summary>
    /// 战场人数（Coop 的 Battle Size）覆盖。
    ///
    /// Coop 的规矩（Missions\Battles\BattleSizeProvider）：
    ///   · 值来自 mod-config.json 的 modOptions.battleSize；
    ///   · 硬编码 Math.Max(200, Math.Min(1000, value)) —— **上限锁死 1000**；
    ///   · 服务器调用它，把结果随 NetworkBattleTroopReserve 发给每个客户端，
    ///     客户端用它算「每边初始上场人数」（按两边兵力比例切 battleSize）。
    ///
    /// 所以我们只要在服务器上把这个方法的结果顶掉，全场生效，客户端不用改。
    ///
    /// 上限说明：Coop 自己认为引擎一次任务最多渲染 2000 个 agent（BR-110，
    /// BattleAgentBudget.MaxRenderedAgents，**坐骑也算一个 agent**），
    /// 超过的兵会被它的容量逻辑压成待补充/未补给。因此这里的上限取 2000，
    /// 且建议值 ≤1800（骑兵比例高时坐骑会吃掉余量）。
    ///
    /// 目标程序集 Missions.dll 由 Coop 在战役前加载，比本模块晚，所以走
    /// WaitsForLateAssembly 的定时重试。**只用已加载的那一份**，绝不 LoadFrom 第二份。
    /// </summary>
    internal sealed class BattleSizeFeature : ModFeature
    {
        /// <summary>Coop 自己的下限。</summary>
        internal const int Minimum = 200;

        /// <summary>Coop BR-110：引擎渲染上限 2000 个 agent（含坐骑）。</summary>
        internal const int Maximum = 2000;

        /// <summary>超过这个数建议提醒一下：骑兵坐骑要占两个渲染名额。</summary>
        internal const int ComfortableMaximum = 1800;

        private const string ProviderTypeName = "Missions.Battles.BattleSizeProvider";
        private const string TargetMethodName = "GetBattleSize";
        private const string MissionsAssemblyName = "Missions";

        private static bool _installed;
        private static bool _gaveUp;
        private static int _attempts;

        /// <summary>配置值（已经在 TryEnable 里钳过一遍；postfix 里还会再兜一遍）。</summary>
        private static int _overrideValue;

        private static int _loggedFrom = int.MinValue;
        private static int _loggedTo = int.MinValue;
        private static bool _loggedBadResult;
        private static bool _loggedBadConfig;

        public override string Id
        {
            get { return "battle_size_override"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            return cfg != null && cfg.BattleSizeOverride;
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
                int clamped = Clamp(requested);
                _overrideValue = clamped;

                if (clamped != requested)
                {
                    Log.Warn("[battle-size] battle_size=" + requested + " 超出范围 [" + Minimum + ", " + Maximum
                        + "]，按 " + clamped + " 处理");
                }
                if (clamped > ComfortableMaximum)
                {
                    Log.Warn("[battle-size] battle_size=" + clamped + " 偏高：引擎上限是 2000 个 agent（坐骑也算一个），"
                        + "骑兵多时多出来的兵会被压成待补充，建议 ≤" + ComfortableMaximum);
                }

                // Missions.dll 由 Coop 加载：只认已加载的那一份，避免出现两个 Missions 程序集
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
                if (providerType == null)
                {
                    _gaveUp = true;
                    Log.Error("[battle-size] 找不到类型 " + ProviderTypeName + "（Coop 版本变了？）");
                    return false;
                }

                MethodInfo target = CoopReflect.Method(providerType, TargetMethodName, Type.EmptyTypes);
                if (target == null || target.ReturnType != typeof(int))
                {
                    _gaveUp = true;
                    Log.Error("[battle-size] 找不到方法 " + ProviderTypeName + "." + TargetMethodName + "() : int");
                    return false;
                }

                HarmonyHandle handle = HarmonyHost.Create("MultipleFix.BattleSize");
                if (handle == null)
                {
                    Log.Warn("[battle-size] 0Harmony 不可用，跳过（联机时由 Coop 提供）");
                    return false;
                }

                bool patched = handle.PatchByNames(
                    providerType, TargetMethodName, Type.EmptyTypes,
                    typeof(BattleSizeFeature), null, "Postfix");
                if (!patched)
                {
                    Log.Error("[battle-size] 补丁安装失败: " + ProviderTypeName + "." + TargetMethodName);
                    return false;
                }

                _installed = true;
                Log.Info("[battle-size] 补丁已安装: " + ProviderTypeName + "." + TargetMethodName
                    + " -> 战场人数覆盖为 " + _overrideValue
                    + "（Coop 原上限 1000，引擎渲染上限 2000 个 agent 含坐骑）");
                return true;
            }
            catch (Exception e)
            {
                _gaveUp = true;
                Log.Error("[battle-size] 启用失败: " + e);
                return false;
            }
        }

        /// <summary>
        /// Harmony postfix：把 Coop 的结果顶成配置值。
        ///
        /// 两条都要 sanitize（这是曾经写错的地方）：
        ///   · **配置值**：配置可以在运行期被管理器改，未必经过 TryEnable 的钳制；
        ///   · **原返回值**：Coop 自己钳 200~1000，但别的模组可能把 __result 顶出界，
        ///     直接写回去会把它们的错值带进战场，所以先钳到 [200, 2000] 再比较/写回。
        ///
        /// 原返回值 <= 0 视为「目标方法没正常运行」，这次不覆盖（别把一个异常值抬成 200）。
        /// 只在服务器上真正有用（值由服务器发给所有客户端），客户端上装着也无副作用。
        /// </summary>
        private static void Postfix(ref int __result)
        {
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
                    Log.Once(ref _loggedBadResult, "WARN",
                        "[battle-size] 原返回值 " + coopValue + " 超出 [" + Minimum + ", " + Maximum
                        + "]，按 " + safeCoop + " 处理");
                }
                if (safeWanted != configured)
                {
                    Log.Once(ref _loggedBadConfig, "WARN",
                        "[battle-size] 配置值 " + configured + " 超出 [" + Minimum + ", " + Maximum
                        + "]，按 " + safeWanted + " 处理");
                }

                if (safeCoop == safeWanted)
                {
                    // 已经相等：写回去也无害，但不必刷日志。
                    __result = safeWanted;
                    return;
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
                // 顶不掉就让 Coop 原值生效
                Log.Error("[battle-size] postfix 异常: " + e);
            }
        }

        /// <summary>
        /// 钳到 Coop 允许的区间与引擎渲染上限之内。
        /// 配置解析（TryEnable）与 postfix 兜底共用这一份，别再各写一套。
        /// </summary>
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
    }
}
