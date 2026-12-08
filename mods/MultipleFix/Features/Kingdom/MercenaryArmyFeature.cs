using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.Localization;

namespace MultipleFix
{
    /// <summary>原版 CanPlayerCreateArmy 在 IsUnderMercenaryService 提前返回；不能直接改结果，否则会跳过海上、被俘、围城等后续检查。
    /// Prefix 临时改字段后 Finalizer 必须还原；原版 CalculatePartyInfluenceCost 对自己家族部队返回 0。</summary>
    internal sealed class MercenaryArmyFeature : ModFeature
    {
        private const string HarmonyId = "MultipleFix.MercenaryArmy";

        private const string ModelTypeName =
            "TaleWorlds.CampaignSystem.GameComponents.DefaultArmyManagementCalculationModel";

        private const string TargetMethodName = "CanPlayerCreateArmy";

        /// <summary>`IsUnderMercenaryService` 是自动属性，真实字段名带尖括号；字段名变了本功能直接放弃。</summary>
        private const string MercenaryFieldName = "<IsUnderMercenaryService>k__BackingField";

        private static bool _installed;

        /// <summary>还原失败后必须永久停用（Prefix 直接返回），避免反复写坏状态。</summary>
        private static bool _disabled;

        private static FieldInfo _mercenaryField;

        private static Clan _clearedClan;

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

                // 先登记「改哪个家族、原值是什么」再动手：SetValue 抛异常时 finally 才有信息还原。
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
                // Prefix 自己失败时当场还原，不依赖「prefix 抛异常仍走 finalizer」这条 Harmony 假设。
                RestorePending();
            }
        }

        /// <summary>Harmony finalizer 必定执行（正常返回、被后续检查拦下、原方法抛异常都走这里）。</summary>
        private static Exception Finalizer(Exception __exception)
        {
            RestorePending();
            return __exception;
        }

        /// <summary>还原顺序：先读当前值 → 已等于原值就跳过 → 否则写回原值；任何一步失败都 Log.Error 并停用本功能，
        /// 否则家族会永久停在「非雇佣兵」，影响力/工资/战力全变。</summary>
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
                    Log.Debug("[mercenary-army] 雇佣兵标记无需还原（家族=" + SafeClanName(clan) + "）");
                    return;
                }

                _mercenaryField.SetValue(clan, original);
                Log.Debug("[mercenary-army] 已还原雇佣兵标记: 家族=" + SafeClanName(clan)
                    + " 原值=" + original);
            }
            catch (Exception e)
            {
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

        /// <summary>Clan.PlayerClan 在专用服务器上会抛 NullReferenceException，必须统一兜底。</summary>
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
