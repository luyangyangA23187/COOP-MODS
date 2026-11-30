using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.Localization;

namespace MultipleFix
{
    /// <summary>
    /// 雇佣兵也能创建军团（原版这条被硬禁）。
    ///
    /// 原版 DefaultArmyManagementCalculationModel.CanPlayerCreateArmy 是一串提前返回：
    ///
    ///     if (Clan.PlayerClan.Kingdom == null)            -> 需要先加入王国
    ///     if (Clan.PlayerClan.IsUnderMercenaryService)    -> 雇佣兵不能创建/管理军团   ← 卡在这条
    ///     if (MainParty 已经在带军团)                      -> 先退出当前军团
    ///     if (在海上 / 被俘 / 木筏 / 任务中 / 遭遇中 / 围城中 / 战团中) ...
    ///
    /// 雇佣兵本来就是「属于某个王国、但 IsUnderMercenaryService = true」的状态，
    /// 所以永远只会卡第二条，后面那些真正该拦的情况根本轮不到。
    ///
    /// 做法：prefix 在真正的方法体跑之前，把玩家家族的 IsUnderMercenaryService 临时改成 false；
    /// finalizer 无论正常返回还是抛异常都会执行，把它改回 true。这样原版方法会把后面所有检查
    /// 老老实实跑一遍——在海上、被俘、已经在带军团、围城里…… 该拦的照样拦，我们只拿掉了
    /// 「雇佣兵」这一条。不复制、不重写任何原版判定。
    ///
    /// 安全约束（这是曾经写错的地方，别再改回去）：
    ///   · 改之前先读字段原值并记下来，只改「确实是 true」的家族；
    ///   · 还原是 try/finally 的语义（finalizer 必定执行，Prefix 内部失败也自己兜底还原）；
    ///   · 还原前先读当前值：已经等于原值就什么都不写，不盲写 true；
    ///   · 还原失败必须 Log.Error 并停用本功能 —— 否则家族会永久停在「非雇佣兵」，
    ///     影响力/工资/战力全变，比不修更糟；
    ///   · 还原失败绝不静默。
    ///
    /// 为什么不 prefix 直接返回 true：后面的检查会一起被跳过，雇佣兵在海上/围城/被俘时也会
    /// 看到能用的「创建军团」，点下去就是坏状态。
    /// 为什么不在 postfix 里把 false 翻成 true：out 参数没法可靠区分是哪一条返回的 false，
    /// 而且在海上这类原因会被一起放掉。
    ///
    /// 影响力：原版 CalculatePartyInfluenceCost 第一条就是「同一个家族 → 0」，
    /// 所以拉自己的家族部队不花影响力。雇佣兵影响力是 0，正好只够拉自己家族的部队；
    /// 想拉别家领主本来就会因为影响力不够被拦，这是原版行为。
    /// </summary>
    internal sealed class MercenaryArmyFeature : ModFeature
    {
        private const string HarmonyId = "MultipleFix.MercenaryArmy";

        private const string ModelTypeName =
            "TaleWorlds.CampaignSystem.GameComponents.DefaultArmyManagementCalculationModel";

        private const string TargetMethodName = "CanPlayerCreateArmy";

        /// <summary>
        /// IsUnderMercenaryService 是自动属性，真实字段名带尖括号。游戏版本换了字段名就找不到，
        /// 此时本功能直接放弃（写日志），不影响其它功能。
        /// </summary>
        private const string MercenaryFieldName = "<IsUnderMercenaryService>k__BackingField";

        private static bool _installed;

        /// <summary>还原失败过：永久停用（Prefix 直接返回），避免反复写坏状态。</summary>
        private static bool _disabled;

        private static FieldInfo _mercenaryField;

        /// <summary>临时改过的家族；finalizer 负责还原。正常路径下始终是 null。</summary>
        private static Clan _clearedClan;

        /// <summary>改动之前的字段原值（正常就是 true）。还原时按它写回，不盲写。</summary>
        private static bool _originalFlag;

        private static bool _loggedFirstAttempt;

        public override string Id
        {
            get { return "mercenary_can_create_army"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            return cfg != null && cfg.MercenaryCanCreateArmy;
        }

        public override bool TryEnable()
        {
            if (_installed)
            {
                return true;
            }

            try
            {
                Assembly gameAssembly = typeof(Clan).Assembly;
                Type modelType = gameAssembly.GetType(ModelTypeName, false);
                if (modelType == null)
                {
                    Log.Error("[mercenary-army] 找不到类型 " + ModelTypeName + "（游戏版本变了？）");
                    return false;
                }

                Type[] signature = new[] { typeof(TextObject).MakeByRefType() };
                MethodInfo target = CoopReflect.Method(modelType, TargetMethodName, signature);
                if (target == null || target.ReturnType != typeof(bool))
                {
                    Log.Error("[mercenary-army] 找不到方法 " + TargetMethodName
                        + "(out TextObject) : bool（游戏版本变了？）");
                    return false;
                }

                _mercenaryField = typeof(Clan).GetField(
                    MercenaryFieldName,
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (_mercenaryField == null || _mercenaryField.FieldType != typeof(bool))
                {
                    Log.Error("[mercenary-army] 找不到 Clan." + MercenaryFieldName
                        + "（游戏版本变了？）——本功能跳过");
                    return false;
                }

                HarmonyHandle handle = HarmonyHost.Create(HarmonyId);
                if (handle == null)
                {
                    Log.Warn("[mercenary-army] 0Harmony 不可用，跳过（联机时由 Coop 提供）");
                    return false;
                }

                bool patched = handle.PatchByNames(
                    modelType, TargetMethodName, signature,
                    typeof(MercenaryArmyFeature), "Prefix", null, "Finalizer");
                if (!patched)
                {
                    Log.Error("[mercenary-army] 补丁安装失败: " + modelType.FullName + "." + TargetMethodName);
                    return false;
                }

                _installed = true;
                Log.Info("[mercenary-army] 补丁已安装: " + modelType.Name + "." + TargetMethodName
                    + "（prefix 临时改标记 + finalizer 还原）");
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[mercenary-army] 启用失败: " + e);
                return false;
            }
        }

        /// <summary>
        /// 只对「玩家家族 + 在雇佣兵服务中 + 属于某个王国」生效。
        /// 其余情况原样交给原版方法（比如单机没做雇佣兵、或者专用服务器上根本没有玩家家族）。
        /// </summary>
        internal static bool IsMercenaryClan(Clan clan)
        {
            return clan != null && clan.Kingdom != null && clan.IsUnderMercenaryService;
        }

        private static void Prefix()
        {
            if (_disabled)
            {
                return;
            }

            if (_clearedClan != null || _mercenaryField == null)
            {
                return;
            }

            Clan clan = null;
            bool original = false;
            try
            {
                clan = SafePlayerClan();
                if (!IsMercenaryClan(clan))
                {
                    return;
                }

                object raw = _mercenaryField.GetValue(clan);
                if (!(raw is bool) || !(bool)raw)
                {
                    // 原值不是 true（已经被别人改过 / 字段形状对不上）：不碰它，也就没有还原义务。
                    Log.Once(ref _loggedFirstAttempt, "WARN",
                        "[mercenary-army] 家族 " + SafeClanName(clan) + " 的雇佣兵标记读出来不是 true（当前="
                        + (raw == null ? "null" : raw.ToString()) + "），本次不改写");
                    return;
                }

                original = true;

                // 先登记「改哪个家族、原值是什么」，再动手；这样一来即使 SetValue 抛异常，
                // finally 里也有足够信息还原（而不是把家族丢在改了一半的状态）。
                _clearedClan = clan;
                _originalFlag = original;
                _mercenaryField.SetValue(clan, false);

                if (!_loggedFirstAttempt)
                {
                    _loggedFirstAttempt = true;
                    Log.Info("[mercenary-army] 雇佣兵创建军团：已按「非雇佣兵」评估（家族="
                        + SafeClanName(clan) + "）");
                }
            }
            catch (Exception e)
            {
                Log.Error("[mercenary-army] prefix 异常（本次不改写）: " + e.Message);
                // Prefix 自己失败时当场还原，不等 finalizer（Harmony 语义里 prefix 抛异常仍会走
                // finalizer，但这里不依赖那条假设）。
                RestorePending();
            }
        }

        /// <summary>
        /// 正常返回、被后续检查拦下、或者原方法抛异常，都会走到这里。
        /// 把临时改掉的雇佣兵标记还回去（Harmony finalizer 一定会执行）。
        /// </summary>
        private static Exception Finalizer(Exception __exception)
        {
            RestorePending();
            return __exception;
        }

        /// <summary>
        /// 把临时状态还原（幂等）。战役开始时 / 会话重置时也调一次，防止极端情况下残留。
        ///
        /// 还原顺序：先读当前值 → 已经等于原值就跳过 → 否则写回原值。
        /// 任何一步失败：Log.Error（带上家族名、原值、当前值）并把本功能停用。
        /// </summary>
        internal static void RestorePending()
        {
            Clan clan = _clearedClan;
            if (clan == null)
            {
                return;
            }

            bool original = _originalFlag;
            _clearedClan = null;
            try
            {
                if (_mercenaryField == null)
                {
                    throw new InvalidOperationException("字段 " + MercenaryFieldName + " 未解析");
                }

                object current = _mercenaryField.GetValue(clan);
                if (!(current is bool))
                {
                    throw new InvalidOperationException("字段当前值不是 bool: "
                        + (current == null ? "null" : current.ToString()) + ")");
                }

                if ((bool)current == original)
                {
                    // 已经是原值：原方法内部自己写回了，或者 SetValue 根本没生效。不要盲写。
                    Log.Debug("[mercenary-army] 雇佣兵标记无需还原（家族=" + SafeClanName(clan) + "）");
                    return;
                }

                _mercenaryField.SetValue(clan, original);
                Log.Debug("[mercenary-army] 已还原雇佣兵标记: 家族=" + SafeClanName(clan)
                    + " 原值=" + original);
            }
            catch (Exception e)
            {
                // 还原失败 = 家族会永久停在「非雇佣兵」：必须显眼，并立刻停用本功能。
                _disabled = true;
                Log.Error("[mercenary-army] 还原雇佣兵状态失败，已停用本功能（家族=" + SafeClanName(clan)
                    + "，原值=" + original + "，当前值=" + ReadFlag(clan) + "）: " + e.Message);
            }
        }

        private static string ReadFlag(Clan clan)
        {
            try
            {
                object value = _mercenaryField == null ? null : _mercenaryField.GetValue(clan);
                return value == null ? "null" : value.ToString();
            }
            catch
            {
                return "?";
            }
        }

        public override void OnGameInitializationFinished(Campaign campaign)
        {
            try
            {
                RestorePending();

                if (_disabled)
                {
                    Log.Warn("[mercenary-army] 本功能已因还原失败停用；如需恢复请重启游戏/服务器");
                }

                if (campaign == null || campaign.Models == null)
                {
                    return;
                }

                ArmyManagementCalculationModel model = campaign.Models.ArmyManagementCalculationModel;
                if (model != null && model.GetType() != typeof(DefaultArmyManagementCalculationModel))
                {
                    Log.Warn("[mercenary-army] 当前军团模型是 " + model.GetType().FullName
                        + "，不是 DefaultArmyManagementCalculationModel；本补丁只作用在原版模型上");
                }
            }
            catch (Exception e)
            {
                Log.Warn("[mercenary-army] OnGameInitializationFinished 异常: " + e.Message);
            }
        }

        /// <summary>Clan.PlayerClan 在专用服务器上会抛 NullReferenceException（实测），统一包一层。</summary>
        private static Clan SafePlayerClan()
        {
            try
            {
                return Clan.PlayerClan;
            }
            catch
            {
                return null;
            }
        }

        private static string SafeClanName(Clan clan)
        {
            try
            {
                return clan == null || clan.Name == null ? "?" : clan.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }
    }
}
