using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace MultipleFix
{
    /// <summary>
    /// 家族部队就近征兵：给原版 AiVisitSettlementBehavior 的候选聚落计算挂一个 postfix，
    /// 让玩家家族的 AI 部队在人数没满时也把「附近非交战势力的村镇」纳入考虑。
    ///
    /// 为什么用 postfix 而不是替换整个方法：原版候选生成之后还有一整套打分/排序逻辑
    /// （招募人数、粮食、囚犯、守军、距离权重……），追加候选就能完整复用，不容易和
    /// 游戏版本或 Coop 的改动打架。
    ///
    /// 只在「有权威的一侧」生效：Coop 里战役 AI 只在服务端跑（客户端 PartiesThink 被
    /// prefix 短路，这个方法根本不会被调用），单机则在本机跑，无需额外判定。
    /// </summary>
    internal sealed class ClanRecruitFeature : ModFeature
    {
        private const string BehaviorTypeName =
            "TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors.AiVisitSettlementBehavior";

        private const string TargetMethodName = "FillSettlementsToVisitWithDistancesAsDays";

        private static bool _installed;

        public override string Id
        {
            get { return "clan_party_local_recruit"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            return cfg != null && cfg.ClanPartyLocalRecruit;
        }

        public override bool TryEnable()
        {
            if (_installed)
            {
                return true;
            }

            try
            {
                Assembly gameAssembly = typeof(MobileParty).Assembly;
                Type behaviorType = gameAssembly.GetType(BehaviorTypeName, false);
                if (behaviorType == null)
                {
                    Log.Error("[clan-recruit] 找不到类型 " + BehaviorTypeName + "（游戏版本变了？）");
                    return false;
                }

                MethodInfo target = CoopReflect.Method(behaviorType, TargetMethodName);
                if (target == null)
                {
                    Log.Error("[clan-recruit] 找不到方法 " + TargetMethodName + "（游戏版本变了？）");
                    return false;
                }

                if (!ClanRecruitLogic.PrepareEntryType(behaviorType))
                {
                    return false;
                }

                HarmonyHandle handle = HarmonyHost.Create("MultipleFix.ClanRecruit");
                if (handle == null)
                {
                    Log.Warn("[clan-recruit] 0Harmony 不可用，跳过（单机也需要 Coop 提供的 Harmony）");
                    return false;
                }

                MethodInfo postfix = CoopReflect.Method(typeof(ClanRecruitFeature), "Postfix");

                // 目标的第二个实参是私有嵌套 struct（SettlementNavigationData），没法在源码里写出
                // 类型数组，所以用已解析好的 MethodInfo 直接打补丁，不再按名字查一次。
                bool patched = handle.Patch(target, null, postfix);
                if (!patched)
                {
                    Log.Error("[clan-recruit] 补丁安装失败: " + behaviorType.FullName + "." + TargetMethodName);
                    return false;
                }

                _installed = true;
                Log.Info("[clan-recruit] 补丁已安装: " + behaviorType.Name + "." + TargetMethodName);

                // 此时 Coop 的 GameInterface 可能还没加载，只能先记一句；
                // 战役初始化完成时会再解析一次并写最终来源。
                Log.Debug("[clan-recruit] 模块加载时的玩家家族判定: " + CoopPlayerClan.SourceDescription);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[clan-recruit] 启用失败: " + e);
                return false;
            }
        }

        /// <summary>
        /// Harmony postfix。参数用 __args 拿原方法的实参：
        ///   __args[0] = MobileParty
        ///   __args[1] = List&lt;SettlementNavigationData&gt;（私有嵌套类型，所以按 IList 用）
        /// </summary>
        private static void Postfix(object[] __args)
        {
            try
            {
                ClanRecruitLogic.Append(__args);
            }
            catch (Exception e)
            {
                Log.Error("[clan-recruit] postfix 异常: " + e);
            }
        }

        /// <summary>战役已初始化：这时 Coop 一定加载完了，重新解析玩家家族判定并记日志。</summary>
        public override void OnGameInitializationFinished(Campaign campaign)
        {
            CoopPlayerClan.Refresh();
            Log.Info("[clan-recruit] 玩家家族判定来源: " + CoopPlayerClan.SourceDescription);
        }
    }
}
