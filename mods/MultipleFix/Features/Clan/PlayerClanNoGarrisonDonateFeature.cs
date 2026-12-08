using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem.Party;

namespace MultipleFix
{
    /// <summary>原版 OnSettlementEntered → ManageGarrisonForParty/Army → LeaveTroopsToGarrison 会按驻军缺口抽走领主部队士兵。
    /// 只跳过 LeaveTroopsToGarrison，从驻军补兵不受影响；玩家手动捐兵走 PartyScreenHelper，不经过这里。</summary>
    internal sealed class PlayerClanNoGarrisonDonateFeature : ModFeature
    {
        private const string BehaviorTypeName =
            "TaleWorlds.CampaignSystem.CampaignBehaviors.GarrisonTroopsCampaignBehavior";

        private const string TargetMethodName = "LeaveTroopsToGarrison";

        private static bool _installed;

        public override string Id
        {
            get { return "player_clan_no_garrison_donate"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            return cfg != null && cfg.PlayerClanNoGarrisonDonate;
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
                    Log.Error("[no-garrison-donate] 找不到类型 " + BehaviorTypeName + "（游戏版本变了？）");
                    return false;
                }

                MethodInfo target = CoopReflect.Method(behaviorType, TargetMethodName);
                if (target == null)
                {
                    Log.Error("[no-garrison-donate] 找不到方法 " + TargetMethodName + "（游戏版本变了？）");
                    return false;
                }

                HarmonyHandle handle = HarmonyHost.Create("MultipleFix.NoGarrisonDonate");
                if (handle == null)
                {
                    Log.Warn("[no-garrison-donate] 0Harmony 不可用，跳过");
                    return false;
                }

                MethodInfo prefix = CoopReflect.Method(typeof(PlayerClanNoGarrisonDonateFeature), "Prefix");

                if (!handle.Patch(target, prefix, null))
                {
                    Log.Error("[no-garrison-donate] 补丁安装失败: " + behaviorType.FullName + "." + TargetMethodName);
                    return false;
                }

                _installed = true;
                Log.Info("[no-garrison-donate] 补丁已安装: " + behaviorType.Name + "." + TargetMethodName);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[no-garrison-donate] 启用失败: " + e);
                return false;
            }
        }

        /// <summary>`__args[0]` 是要捐兵的 MobileParty。</summary>
        private static bool Prefix(object[] __args)
        {
            try
            {
                if (__args == null || __args.Length < 1)
                {
                    return true;
                }

                MobileParty party = __args[0] as MobileParty;
                if (party == null || !CoopPlayerClan.IsPlayerClanParty(party))
                {
                    return true;
                }

                Log.Debug("[no-garrison-donate] 跳过玩家家族部队捐兵: " + DescribeParty(party));
                return false;
            }
            catch (Exception e)
            {
                Log.Error("[no-garrison-donate] prefix 异常: " + e);
                return true;
            }
        }

        private static string DescribeParty(MobileParty party)
        {
            try
            {
                if (party == null)
                {
                    return "<null>";
                }
                if (party.LeaderHero != null)
                {
                    return party.LeaderHero.Name.ToString();
                }
                return party.StringId;
            }
            catch
            {
                return "<err>";
            }
        }
    }
}
