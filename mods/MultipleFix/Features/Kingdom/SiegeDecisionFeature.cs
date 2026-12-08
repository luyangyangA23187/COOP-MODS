using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Localization;

namespace MultipleFix
{
    /// <summary>原版 CampaignUIHelper.GetMapScreenActionIsEnabledWithReason 把围城列为禁用原因；只能给 OnInspect / HandleDecision 临时放行。
    /// 必须保留被俘、mission、地图战团、遭遇与劫掠等阻塞；该 gate 还保护谈心、部队调动、军团、退国与外交，不能全局改。</summary>
    internal sealed class SiegeDecisionFeature : ModFeature
    {
        internal const string UiAssemblyName = "TaleWorlds.CampaignSystem.ViewModelCollection";

        private const string HelperTypeName = UiAssemblyName + ".CampaignUIHelper";
        private const string NotificationTypeName =
            UiAssemblyName + ".Map.MapNotificationTypes.KingdomVoteNotificationItemVM";
        private const string DecisionsVmTypeName =
            UiAssemblyName + ".KingdomManagement.Decisions.KingdomDecisionsVM";

        private const string HelperMethodName = "GetMapScreenActionIsEnabledWithReason";
        private const string NotificationMethodName = "OnInspect";
        private const string DecisionsMethodName = "HandleDecision";

        private static bool _installed;
        private static bool _failed;
        private static int _missingAttempts;

        private static int _scope;

        private static int _bypassCount;
        private static int _lastBypassLogTick;

        public override string Id
        {
            get { return "kingdom_decision_during_siege"; }
        }

        public override bool WaitsForLateAssembly
        {
            get { return true; }
        }

        public override bool IsEnabled(Config cfg)
        {
            return cfg != null && cfg.KingdomDecisionDuringSiege;
        }

        public override bool TryEnable()
        {
            if (_installed)
            {
                return true;
            }
            if (_failed)
            {
                return false;
            }

            try
            {
                Assembly uiAssembly = FindUiAssembly();
                if (uiAssembly == null)
                {
                    _missingAttempts++;
                    if (_missingAttempts == 1)
                    {
                        Log.Info("[siege-decision] 还没加载 " + UiAssemblyName
                            + "，等游戏自己加载 UI 后再装（专用服务器上不会加载，等于跳过）");
                    }
                    else if (_missingAttempts == 1200)
                    {
                        Log.Info("[siege-decision] 等了约 10 分钟仍未加载 " + UiAssemblyName
                            + "，继续静默等待（专用服务器上属正常）");
                    }
                    return false;
                }

                Type helperType = uiAssembly.GetType(HelperTypeName, false);
                Type notificationType = uiAssembly.GetType(NotificationTypeName, false);
                Type decisionsVmType = uiAssembly.GetType(DecisionsVmTypeName, false);
                if (helperType == null || notificationType == null || decisionsVmType == null)
                {
                    _failed = true;
                    Log.Error("[siege-decision] 找不到目标类型（游戏版本变了？）helper="
                        + (helperType != null) + " notification=" + (notificationType != null)
                        + " decisionsVm=" + (decisionsVmType != null));
                    return false;
                }

                MethodInfo helperMethod = CoopReflect.Method(helperType, HelperMethodName, typeof(TextObject).MakeByRefType());
                MethodInfo notificationMethod = CoopReflect.Method(notificationType, NotificationMethodName);
                MethodInfo decisionsMethod = CoopReflect.Method(decisionsVmType, DecisionsMethodName);

                if (helperMethod == null || helperMethod.ReturnType != typeof(bool)
                    || notificationMethod == null
                    || decisionsMethod == null)
                {
                    _failed = true;
                    Log.Error("[siege-decision] 方法形状对不上（游戏版本变了？） helper="
                        + (helperMethod != null) + " onInspect=" + (notificationMethod != null)
                        + " handleDecision=" + (decisionsMethod != null));
                    return false;
                }

                HarmonyHandle handle = HarmonyHost.Create("MultipleFix.SiegeDecision");
                if (handle == null)
                {
                    _failed = true;
                    Log.Warn("[siege-decision] 0Harmony 不可用，跳过（联机时由 Coop 提供）");
                    return false;
                }

                MethodInfo helperPrefix = CoopReflect.Method(typeof(SiegeDecisionFeature), "HelperPrefix");
                MethodInfo scopePrefix = CoopReflect.Method(typeof(SiegeDecisionFeature), "ScopePrefix");
                MethodInfo scopeFinalizer = CoopReflect.Method(typeof(SiegeDecisionFeature), "ScopeFinalizer");

                if (helperPrefix == null || scopePrefix == null || scopeFinalizer == null)
                {
                    _failed = true;
                    Log.Error("[siege-decision] 找不到自己的补丁方法");
                    return false;
                }

                bool okHelper = handle.Patch(helperMethod, helperPrefix, null, null);
                bool okNotification = handle.Patch(notificationMethod, scopePrefix, null, scopeFinalizer);
                bool okDecisions = handle.Patch(decisionsMethod, scopePrefix, null, scopeFinalizer);

                if (!okHelper || !okNotification || !okDecisions)
                {
                    _failed = true;
                    Log.Error("[siege-decision] 补丁安装失败: helper=" + okHelper
                        + " onInspect=" + okNotification + " handleDecision=" + okDecisions);
                    return false;
                }

                _installed = true;

                Log.Info("[siege-decision] 补丁已安装: "
                    + HelperMethodName + " / " + NotificationMethodName + " / " + DecisionsMethodName);
                return true;
            }
            catch (Exception e)
            {
                _failed = true;
                Log.Error("[siege-decision] 启用失败: " + e);
                return false;
            }
        }

        internal static bool OnlySiegeBlocks()
        {
            try
            {
                if (Campaign.Current == null)
                {
                    return false;
                }
                if (Hero.MainHero == null)
                {
                    return false;
                }
                if (Hero.MainHero.IsPrisoner)
                {
                    return false;
                }

                MobileParty main = MobileParty.MainParty;
                if (main == null)
                {
                    return false;
                }
                if (main.IsInRaftState)
                {
                    return false;
                }
                if (CampaignMission.Current != null)
                {
                    return false;
                }
                if (main.MapEvent != null)
                {
                    return false;
                }

                PlayerEncounter encounter = PlayerEncounter.Current;
                bool encounterUnderSiege = false;
                if (encounter != null)
                {
                    Settlement settlement = PlayerEncounter.EncounterSettlement;
                    if (settlement == null)
                    {
                        return false;
                    }

                    Village village = settlement.Village;
                    if (village != null && village.VillageState == Village.VillageStates.BeingRaided)
                    {
                        return false;
                    }

                    encounterUnderSiege = settlement.IsUnderSiege;
                }

                return encounterUnderSiege || PlayerSiege.PlayerSiegeEvent != null;
            }
            catch
            {
                return false;
            }
        }

        private static bool HelperPrefix(ref bool __result, ref TextObject disabledReason)
        {
            try
            {
                if (_scope <= 0)
                {
                    return true;
                }
                if (!OnlySiegeBlocks())
                {
                    return true;
                }

                __result = true;
                disabledReason = TextObject.GetEmpty();
                LogBypass();
                return false;
            }
            catch (Exception e)
            {
                Log.Error("[siege-decision] prefix 异常: " + e.Message);
                return true;
            }
        }

        private static void ScopePrefix()
        {
            _scope++;
        }

        private static Exception ScopeFinalizer(Exception __exception)
        {
            if (_scope > 0)
            {
                _scope--;
            }
            return __exception;
        }

        private static void LogBypass()
        {
            int now = Environment.TickCount;
            if (_bypassCount > 0 && unchecked(now - _lastBypassLogTick) < 5000)
            {
                return;
            }

            _bypassCount++;
            _lastBypassLogTick = now;
            Log.Info("[siege-decision] 围城中放行王国决策界面（第 " + _bypassCount + " 次）: "
                + DescribeSiege());
        }

        private static string DescribeSiege()
        {
            try
            {
                Settlement besieged = PlayerSiege.BesiegedSettlement;
                string settlement = besieged == null ? "?" : besieged.Name.ToString();
                return "目标=" + settlement + ", 阵营=" + PlayerSiege.PlayerSide;
            }
            catch
            {
                return "目标=?";
            }
        }

        private static Assembly FindUiAssembly()
        {
            try
            {
                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (assembly == null)
                    {
                        continue;
                    }
                    if (string.Equals(assembly.GetName().Name, UiAssemblyName, StringComparison.Ordinal))
                    {
                        return assembly;
                    }
                }
            }
            catch
            {
                // ignore
            }

            // 不能主动 Assembly.Load：那会拿到另一份 Type，补丁挂到游戏不用的那一个上。
            return null;
        }
    }
}
