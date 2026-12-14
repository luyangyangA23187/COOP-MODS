using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;

namespace AffixLoot
{
    /// <summary>
    /// 1.5.7 战场遗迹（BattleWreckageCampaignBehavior）会从阵亡/伤兵抽装备写入 _lootedItems，
    /// 不走 OnCollectLootsItemsEvent。在 AddLootedItem 前置复用 BattleLootBehavior.ApplyToRoster 上词缀；
    /// Coop 服务端已在 BattleWreckageEncounterScope 里将 MainParty 切到探索玩家队伍，并通过
    /// NetworkShowWreckageInvestigationResults 把带 ItemModifier 的 ItemRosterElement[] 发给客户端。
    /// </summary>
    internal static class BattleWreckageLootPatch
    {
        internal const string SourceWreckage = "战场遗迹";
        private const string BehaviorTypeName = "TaleWorlds.CampaignSystem.CampaignBehaviors.BattleWreckageCampaignBehavior";

        internal static void Install(HarmonyHandle harmony)
        {
            if (harmony == null)
            {
                return;
            }

            try
            {
                Type type = CoopReflect.FindType(BehaviorTypeName, "TaleWorlds.CampaignSystem");
                if (type == null)
                {
                    Log.Info("[patch] 当前版本没有 BattleWreckageCampaignBehavior，跳过战场遗迹词缀兼容");
                    return;
                }

                MethodInfo target = CoopReflect.Method(type, "AddLootedItem", typeof(ItemRoster));
                MethodInfo prefix = typeof(BattleWreckageLootPatch).GetMethod("Prefix", BindingFlags.Static | BindingFlags.Public);
                if (target != null && prefix != null && harmony.Patch(target, prefix: prefix))
                {
                    Log.Info("[patch] 战场遗迹战利品词缀已挂上（复用 battle_* 配置）");
                }
                else
                {
                    Log.Warn("[patch] 战场遗迹战利品词缀挂载失败（AddLootedItem 签名不匹配？）");
                }
            }
            catch (Exception e)
            {
                Log.Error("[patch] 战场遗迹补丁失败: " + e.Message);
            }
        }

        public static void Prefix(ItemRoster lootedItems)
        {
            try
            {
                if (lootedItems == null || lootedItems.Count <= 0)
                {
                    return;
                }

                // 联机下只在权威服务端掷点；客户端结果由服务端同步过来。
                if (Env.IsCoopLoaded && !Env.IsServer)
                {
                    return;
                }

                Config cfg = AffixLootSubModule.Cfg;
                if (cfg == null || !cfg.BattleEnabled)
                {
                    return;
                }

                PartyBase party = SafeMainParty();
                if (party != null && !PlayerScope.IsPlayerParty(party))
                {
                    return;
                }

                BattleLootBehavior.ApplyToRoster(lootedItems, party, SourceWreckage);
            }
            catch (Exception e)
            {
                Log.Error("[loot] 战场遗迹战利品上词缀失败: " + e);
            }
        }

        private static PartyBase SafeMainParty()
        {
            try
            {
                return PartyBase.MainParty;
            }
            catch
            {
                return null;
            }
        }
    }
}
