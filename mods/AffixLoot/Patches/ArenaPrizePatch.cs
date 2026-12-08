using System;
using System.Collections;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.TournamentGames;
using TaleWorlds.Core;
using CoopBridge;

namespace AffixLoot
{
    internal static class ArenaPrizePatch
    {
        public static bool Prefix(TournamentGame tournament, Hero winner, bool isPlayerParticipated)
        {
            return !TryAward(tournament, winner, false);
        }

        internal static void CoopPrefix(object transaction, ref bool __state)
        {
            __state = HasCompletedPrize(transaction);
        }

        internal static void CoopPostfix(CharacterObject winner, object winnerData, TournamentGame game,
            object transaction, bool __state)
        {
            try
            {
                if (!Env.IsServer || winner == null || !winner.IsHero)
                {
                    return;
                }

                string controllerId = CoopReflect.Property(winnerData, "ControllerId") as string
                    ?? CoopReflect.Field(winnerData, "ControllerId") as string;
                bool completedNow = HasCompletedPrize(transaction);
                if (!ShouldApplyCoopPrize(__state, completedNow, !string.IsNullOrEmpty(controllerId)))
                {
                    return;
                }

                TryAward(game, winner.HeroObject, true);
            }
            catch (Exception e)
            {
                Log.Error("[arena] Coop 冠军奖品上词缀失败: " + e);
            }
        }

        internal static bool ShouldApplyCoopPrize(bool completedBefore, bool completedNow, bool controlledByPlayer)
        {
            return controlledByPlayer && !completedBefore && completedNow;
        }

        private static bool HasCompletedPrize(object transaction)
        {
            IEnumerable steps = CoopReflect.Field(transaction, "completedSteps") as IEnumerable;
            return ContainsStep(steps, "Prize");
        }

        internal static bool ContainsStep(IEnumerable steps, string expected)
        {
            if (steps == null)
            {
                return false;
            }
            foreach (object step in steps)
            {
                if (step != null && string.Equals(step.ToString(), expected, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool TryAward(TournamentGame tournament, Hero winner, bool replacePlain)
        {
            try
            {
                Config cfg = AffixLootSubModule.Cfg;
                if (cfg == null || !cfg.ArenaEnabled || !AffixCatalog.Loaded
                    || tournament == null || tournament.Prize == null || winner == null
                    || !PlayerScope.IsPlayerHero(winner))
                {
                    return false;
                }

                MobileParty party = winner.PartyBelongedTo;
                if (party == null || party.Party == null || party.Party.ItemRoster == null)
                {
                    return false;
                }

                EquipmentElement plain = new EquipmentElement(tournament.Prize);
                if (replacePlain && party.Party.ItemRoster.FindIndexOfElement(plain) < 0)
                {
                    return false;
                }

                EquipmentElement prize = plain;
                if (!AffixCatalog.TryAffix(ref prize, cfg, 1f, 0f))
                {
                    return false;
                }

                if (replacePlain)
                {
                    if (party.Party.ItemRoster.AddToCounts(plain, -1) == -1)
                    {
                        Log.Warn("[arena] Coop 白板奖品扣除失败，保留原奖品");
                        return false;
                    }
                    if (party.Party.ItemRoster.AddToCounts(prize, 1) == -1)
                    {
                        party.Party.ItemRoster.AddToCounts(plain, 1);
                        Log.Error("[arena] Coop 词缀奖品发放失败，已尝试恢复白板奖品");
                        return false;
                    }
                }
                else if (party.Party.ItemRoster.AddToCounts(prize, 1) == -1)
                {
                    return false;
                }

                AffixDefinition affix;
                RarityTier rarity;
                if (AffixCatalog.TryIdentify(prize.ItemModifier, out affix, out rarity) && affix != null)
                {
                    Log.Info("[arena] " + winner.Name + " 的冠军奖品: " + prize.GetModifiedItemName()
                        + "（" + affix.Name + "/" + (rarity == null ? "?" : rarity.Name) + "）");
                }
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[arena] 竞技场奖品上词缀失败: " + e);
                return false;
            }
        }
    }
}
