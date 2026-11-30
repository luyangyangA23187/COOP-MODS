using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.TournamentGames;
using TaleWorlds.Core;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>
    /// 竞技场奖品：玩家夺冠时把奖品换成带词缀的同款。
    ///
    /// 用 Prefix 而不是 Postfix：原版 GivePrizeToWinner 会把奖品塞进赢家队伍，
    /// 我们直接替它做完（返回 false 跳过原方法），避免拿到两件。
    /// </summary>
    internal static class ArenaPrizePatch
    {
        public static bool Prefix(TournamentGame tournament, Hero winner, bool isPlayerParticipated)
        {
            try
            {
                Config cfg = AffixLootSubModule.Cfg;
                if (cfg == null || !cfg.ArenaEnabled || !AffixCatalog.Loaded)
                {
                    return true;
                }
                if (tournament == null || tournament.Prize == null || winner == null)
                {
                    return true;
                }

                // 只给玩家发的奖；NPC 赢的照原版走
                if (!PlayerScope.IsPlayerHero(winner))
                {
                    return true;
                }

                MobileParty party = winner.PartyBelongedTo;
                if (party == null || party.Party == null || party.Party.ItemRoster == null)
                {
                    return true;
                }

                EquipmentElement prize = new EquipmentElement(tournament.Prize);
                if (!AffixCatalog.TryAffix(ref prize, cfg, 1f, 0f))
                {
                    return true;
                }

                party.Party.ItemRoster.AddToCounts(prize, 1);

                AffixDefinition affix;
                RarityTier rarity;
                if (AffixCatalog.TryIdentify(prize.ItemModifier, out affix, out rarity) && affix != null)
                {
                    Log.Info("[arena] " + winner.Name + " 的冠军奖品: " + prize.GetModifiedItemName()
                        + "（" + affix.Name + "/" + (rarity == null ? "?" : rarity.Name) + "）");
                }
                return false;
            }
            catch (Exception e)
            {
                Log.Error("[arena] 竞技场奖品上词缀失败: " + e);
                return true;
            }
        }
    }
}
