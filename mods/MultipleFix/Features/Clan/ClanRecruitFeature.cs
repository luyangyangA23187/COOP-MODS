using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace MultipleFix
{
    /// <summary>必须用 postfix 追加候选，保留原版招募人数、粮食、囚犯、守军与距离打分排序。
    /// Coop 客户端 PartiesThink 被 prefix 短路，只有权威侧会调用；单机在本机运行。</summary>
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

                // 第二个实参是私有嵌套 struct（SettlementNavigationData），没法在源码里写出类型数组，所以用已解析好的 MethodInfo 直接打补丁。
                bool patched = handle.Patch(target, null, postfix);
                if (!patched)
                {
                    Log.Error("[clan-recruit] 补丁安装失败: " + behaviorType.FullName + "." + TargetMethodName);
                    return false;
                }

                _installed = true;
                Log.Info("[clan-recruit] 补丁已安装: " + behaviorType.Name + "." + TargetMethodName);

                // GameInterface 可能尚未加载，必须等战役初始化后重试。
                Log.Debug("[clan-recruit] 模块加载时的玩家家族判定: " + CoopPlayerClan.SourceDescription);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[clan-recruit] 启用失败: " + e);
                return false;
            }
        }

        /// <summary>`__args[0]` = MobileParty，`__args[1]` = `List&lt;SettlementNavigationData&gt;`（私有嵌套类型，所以按 IList 用）。</summary>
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

        public override void OnGameInitializationFinished(Campaign campaign)
        {
            CoopPlayerClan.Refresh();
            Log.Info("[clan-recruit] 玩家家族判定来源: " + CoopPlayerClan.SourceDescription);
        }
    }
}
