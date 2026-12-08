using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>GameModel 会每帧按队伍查询，因此汇总结果必须缓存 400ms。</summary>
    internal static class AffixTotals
    {
        private sealed class Entry
        {
            public CampaignBonus Bonus;
            public int Expiry;
        }

        private static readonly Dictionary<Hero, Entry> Cache = new Dictionary<Hero, Entry>();
        private static readonly CampaignBonus Empty = new CampaignBonus();

        public static void Invalidate()
        {
            Cache.Clear();
        }

        public static CampaignBonus ForHero(Hero hero)
        {
            if (hero == null || !AffixCatalog.Loaded)
            {
                return Empty;
            }

            int now = Environment.TickCount;
            Entry entry;
            if (Cache.TryGetValue(hero, out entry) && unchecked(now - entry.Expiry) < 0)
            {
                return entry.Bonus;
            }

            CampaignBonus bonus;
            try
            {
                bonus = Compute(hero);
            }
            catch (Exception e)
            {
                Log.Debug("[totals] 汇总失败 " + hero.Name + ": " + e.Message);
                bonus = Empty;
            }

            Cache[hero] = new Entry { Bonus = bonus, Expiry = unchecked(now + 400) };
            return bonus;
        }

        public static CampaignBonus ForParty(PartyBase party)
        {
            if (party == null)
            {
                return Empty;
            }

            Hero leader = null;
            try
            {
                leader = party.LeaderHero ?? party.Owner;
            }
            catch
            {
                return Empty;
            }

            return ForLeader(leader);
        }

        public static CampaignBonus ForMobileParty(MobileParty party)
        {
            return party == null ? Empty : ForParty(party.Party);
        }

        private static CampaignBonus ForLeader(Hero leader)
        {
            if (leader == null)
            {
                return Empty;
            }

            Config cfg = AffixLootSubModule.Cfg;
            if (cfg != null && cfg.PlayerOnly && !PlayerScope.IsPlayerHero(leader))
            {
                AffixDiag.Sample("skip", "[totals] 跳过（被判成非玩家队伍，战役数值不生效）: " + SafeName(leader), 3);
                return Empty;
            }

            return ForHero(leader);
        }

        private static string SafeName(Hero hero)
        {
            try
            {
                return hero == null ? "?" : hero.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }

        private static CampaignBonus Compute(Hero hero)
        {
            Equipment equipment = hero.BattleEquipment;
            if (equipment == null)
            {
                return Empty;
            }

            CampaignBonus total = new CampaignBonus();
            List<string> applied = null;
            for (int i = 0; i < 12; i++)
            {
                EquipmentElement element = equipment.GetEquipmentFromSlot((EquipmentIndex)i);
                if (element.Item == null)
                {
                    continue;
                }

                List<AffixDefinition> affixes;
                RarityTier rarity;
                if (!AffixCatalog.TryIdentifyAll(element.ItemModifier, out affixes, out rarity) || affixes == null)
                {
                    continue;
                }

                for (int a = 0; a < affixes.Count; a++)
                {
                    total.Add(affixes[a].BonusAt(rarity));
                    if (applied == null) { applied = new List<string>(); }
                    if (applied.Count < 4) { applied.Add(affixes[a].Name); }
                }
            }

            CampaignBonus capped = total.Capped();

            if (!capped.IsZero && applied != null)
            {
                List<string> lines = new List<string>();
                capped.AppendLines(lines);
                AffixDiag.Sample("totals:" + hero.StringId,
                    "[totals] " + SafeName(hero) + " 装备词缀生效: " + string.Join("、", applied.ToArray())
                    + " → " + string.Join(" / ", lines.ToArray()));
            }

            return capped;
        }
    }
}
