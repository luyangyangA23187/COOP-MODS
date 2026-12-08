using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem.Party;

namespace MultipleFix
{
    /// <summary>
    /// 玩家家族部队不捐兵：玩家家族的 AI 部队进要塞时，不把士兵捐给驻军。
    ///
    /// 原版 `GarrisonTroopsCampaignBehavior` 在领主部队/军团进入同势力要塞时，会按
    /// 「驻军缺口 + 各部队理想人数」把士兵抽走捐给驻军（`OnSettlementEntered` →
    /// `ManageGarrisonForParty/Army` → `LeaveTroopsToGarrison`）。对 AI 领主无所谓，
    /// 但玩家家族的 AI 部队被抽几次就废了，尤其联机里刚征满、准备拉去打架的部队。
    ///
    /// 这里挂最底层的 `LeaveTroopsToGarrison`：玩家家族部队直接跳过捐兵
    /// （军团里混编的玩家部队同样跳过）；「从驻军补兵」那条路径不动。
    /// 玩家自己在城门口手动捐兵走的是 `PartyScreenHelper`，不经过这个方法，不受影响。
    /// </summary>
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

        /// <summary>
        /// Harmony prefix。参数用 __args 拿原方法实参（按名字绑定，游戏改参数名也不怕）：
        ///   __args[0] = MobileParty（要捐兵的队伍）
        /// 返回 false 表示跳过原方法（这次不捐）。
        /// </summary>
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
                // 拦不住也要让原版照跑，绝不能因为本功能把战役弄崩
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
