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
    /// <summary>
    /// 围城中也能参与王国决策（原版直接禁止）。
    ///
    /// 原版把「打开地图界面」的动作统一交给 CampaignUIHelper.GetMapScreenActionIsEnabledWithReason：
    ///
    ///     Hero.MainHero.IsPrisoner                      -> false
    ///     MainParty.IsInRaftState                       -> false
    ///     CampaignMission.Current != null               -> false（在任务/战斗里）
    ///     PlayerEncounter.Current（普通遭遇/劫掠村庄）   -> false
    ///     EncounterSettlement.IsUnderSiege              -> false   ← 围城
    ///     PlayerSiege.PlayerSiegeEvent != null          -> false   ← 围城
    ///     MainParty.MapEvent != null                    -> false（地图战团里）
    ///
    /// 王国决策的两个入口都撞在这上面：
    ///   · 点地图上的「投票」通知 -> KingdomVoteNotificationItemVM.OnInspect 弹“你现在不能参与王国决策”
    ///   · 决策面板 -> KingdomDecisionsVM.HandleDecision 直接 return，界面根本不出来
    ///
    /// 围城往往要几十个游戏小时，而联机（Coop）的投票轮只有几十秒，所以围城中的人必然丢掉
    /// 每一次决策的投票权。
    ///
    /// 做法：只在「唯一挡住你的原因就是围城」时放行，而且只在这两个入口的执行期间放行：
    ///   · ScopePrefix/ScopeFinalizer 包住 OnInspect 和 HandleDecision，期间 _scope > 0；
    ///   · GetMapScreenActionIsEnabledWithReason 的 prefix 只有在 _scope > 0 且
    ///     OnlySiegeBlocks() 为真时才把结果改写成 true；
    ///   · 被俘、在 mission 里、在地图战团里、普通遭遇、劫掠村庄这些原因仍然照原版拦。
    ///
    /// 为什么不用 prefix 直接把整个 helper 改成「围城也放行」：同一条 gate 还护着
    /// 谈心、家族部队调动、军团管理、退国、提议停战/宣战…… 全局放行会把那些一起打开，
    /// 可能造出坏状态。这里只放开「王国决策」两个入口，其余保持原版。
    ///
    /// 只对客户端有意义：三个目标类型都在 TaleWorlds.CampaignSystem.ViewModelCollection，
    /// 专用服务器不加载这个程序集，TryEnable 会一直返回 false，SubModule 会在
    /// OnApplicationTick 里重试到 UI 加载为止——服务器上就是永远等不到，静默跳过。
    /// </summary>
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

        /// <summary>只在 OnInspect / HandleDecision 执行期间大于 0。</summary>
        private static int _scope;

        private static int _bypassCount;
        private static int _lastBypassLogTick;

        public override string Id
        {
            get { return "kingdom_decision_during_siege"; }
        }

        /// <summary>依赖的 UI 程序集比本模块晚加载，SubModule 会定时重试。</summary>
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

        /// <summary>
        /// 原版这条 gate 返回 false 的所有原因里，是不是「只剩围城」这一条。
        /// 只要还有别的阻塞原因（被俘、在海上、在任务、在地图战团、普通遭遇、劫掠村庄），就返回 false，
        /// 让原版照常拦。
        /// </summary>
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
                        // 普通遭遇：原版同样拦着，不属于「围城」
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

        /// <summary>
        /// 替换 CampaignUIHelper.GetMapScreenActionIsEnabledWithReason 的结果。
        /// 只有在我们自己两个入口的执行期间（_scope > 0）且唯一阻塞原因是围城时才放行；
        /// 其余情况返回 true，让原版方法照常跑。
        /// </summary>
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

        /// <summary>放行日志：每 5 秒最多一条，避免面板每帧刷新时刷屏。</summary>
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

            // 不主动 Assembly.Load / LoadFrom：那会把 UI 程序集加载进另一个上下文，
            // 拿到的是另一份 Type，补丁就挂到游戏不用的那一个上去了（而且专用服务器也不需要它）。
            // 游戏自己会加载这一份，我们只是等它出现。
            return null;
        }
    }
}
