using System;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameComponents;

namespace CoopFamily
{
    /// <summary>官方公式在 hero.Spouse == null 时会 NRE；替换模型后 Coop 的同方法 Prefix 不执行，必须自行判空。</summary>
    public class FamilyPregnancyModel : DefaultPregnancyModel
    {
        public override float PregnancyDurationInDays
        {
            get
            {
                Config cfg = Config.Current;
                return SelectPregnancyDuration(
                    cfg.EnableCustomPregnancy, cfg.PregnancyDays, base.PregnancyDurationInDays);
            }
        }

        internal static float SelectPregnancyDuration(bool custom, float configuredDays, float baseDays)
        {
            return custom ? configuredDays : baseDays;
        }

        public override float MaternalMortalityProbabilityInLabor
        {
            get { return Config.Current.MaternalMortality / 100f; }
        }

        public override float StillbirthProbability
        {
            get { return Config.Current.Stillbirth / 100f; }
        }

        public override float DeliveringFemaleOffspringProbability
        {
            get { return Config.Current.FemaleOffspring / 100f; }
        }

        public override float DeliveringTwinsProbability
        {
            get { return Config.Current.Twins / 100f; }
        }

        public override float GetDailyChanceOfPregnancyForHero(Hero hero)
        {
            try
            {
                if (hero == null || !hero.IsAlive || !hero.IsFemale || hero.IsPregnant)
                {
                    return 0f;
                }

                Hero spouse = hero.Spouse;
                if (spouse == null || !spouse.IsAlive)
                {
                    return 0f;
                }

                Config cfg = Config.Current;

                // 同性组合保持原版语义：女女夫妻两边都掷骰（父亲取她的配偶）会怀；男男夫妻没有女性，原版不进这个函数。
                if (hero.Age < cfg.MinPregnancyAge || hero.Age > cfg.MaxPregnancyAge)
                {
                    return 0f;
                }

                if (!FamilyRules.HasCapacityForPregnancy(hero, spouse))
                {
                    return 0f;
                }

                if (cfg.EnableCustomPregnancy)
                {
                    float percent = FamilyRules.IsPlayerOrSpouse(hero)
                        ? cfg.ChanceMainHero
                        : FamilyRules.IsPlayerClanHero(hero)
                            ? cfg.ChancePlayerClan
                            : cfg.ChanceOthers;

                    // 「儿孙满堂」（`DefaultPerks.Charm.Virile`）在原版是加在最终概率上的（ExplainedNumber.AddFactor），与基础概率无关；
                    // 自定义档位必须照原版叠上这个系数，否则开 enableCustomPregnancy 就吞掉了玩家的天赋收益。
                    return ApplyVirilePerk(Math.Max(0f, Math.Min(100f, percent)) / 100f, hero, spouse);
                }

                return VanillaChance(hero, spouse);
            }
            catch (Exception e)
            {
                Log.Error("GetDailyChanceOfPregnancyForHero failed", e);
                return 0f;
            }
        }

        private static float VanillaChance(Hero hero, Hero spouse)
        {
            Clan clan = hero.Clan;
            if (clan == null)
            {
                // 原版此处会 NRE；clan 为空必须按不生育。
                return 0f;
            }

            int children = hero.Children == null ? 0 : hero.Children.Count;
            int divisor = children + 1;

            float clanScale = 4f + 4f * clan.Tier;
            float aliveLords = clan.AliveLords == null ? 0 : clan.AliveLords.Count;

            bool isPlayerPair = FamilyRules.IsPlayerOrSpouse(hero)
                || FamilyRules.IsPlayerOrSpouse(spouse);

            float clanFactor = isPlayerPair
                ? 1f
                : Math.Min(1f, (2f * clanScale - aliveLords) / clanScale);

            float chance = (1.2f - (hero.Age - 18f) * 0.04f)
                / (divisor * divisor)
                * 0.12f
                * clanFactor;

            if (chance <= 0f)
            {
                return 0f;
            }

            return ApplyVirilePerk(chance, hero, spouse);
        }

        /// <summary>父母任一方有「儿孙满堂」都算（原版 `hero.GetPerkValue(Virile) || hero.Spouse.GetPerkValue(Virile)`）。</summary>
        private static float ApplyVirilePerk(float chance, Hero hero, Hero spouse)
        {
            try
            {
                return chance * VirileMultiplier(HasVirile(hero), HasVirile(spouse));
            }
            catch
            {
                return chance;
            }
        }

        /// <summary>加成读 DefaultPerks.Charm.Virile.PrimaryBonus；反射失败时退回 0.3。</summary>
        internal static float VirileMultiplier(bool motherHasPerk, bool fatherHasPerk)
        {
            if (!motherHasPerk && !fatherHasPerk)
            {
                return 1f;
            }

            try
            {
                return 1f + DefaultPerks.Charm.Virile.PrimaryBonus;
            }
            catch
            {
                return 1.3f;
            }
        }

        public static bool HasVirile(Hero hero)
        {
            try
            {
                return hero != null && hero.GetPerkValue(DefaultPerks.Charm.Virile);
            }
            catch
            {
                return false;
            }
        }
    }
}
