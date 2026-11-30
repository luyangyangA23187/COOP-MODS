using System;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameComponents;

namespace CoopFamily
{
    /// <summary>
    /// 生育模型。继承官方 DefaultPregnancyModel，覆盖 6 个概率/时长属性 + 每日概率。
    /// 必须自己处理 hero.Spouse == null 的情况：官方公式会直接 NRE，而 Coop 原本
    /// 用一个同方法的 Prefix 兜住——我们替换了模型实例，那个 Prefix 不再生效。
    /// </summary>
    public class FamilyPregnancyModel : DefaultPregnancyModel
    {
        public override float PregnancyDurationInDays
        {
            get { return Config.Current.PregnancyDays; }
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

                // 同性组合不用特殊处理，这里保持原版语义：
                //   · 女女夫妻：两边都是"有配偶的女性"，照常掷骰、父亲取她的配偶 —— 会怀（预期）
                //   · 男男夫妻：没有任何一方是女性，原版根本不会进这个函数 —— 不会怀（预期）
                // 生育年龄窗口
                if (hero.Age < cfg.MinPregnancyAge || hero.Age > cfg.MaxPregnancyAge)
                {
                    return 0f;
                }

                // 家族子女硬上限（含成年子女 + 在孕预留）
                if (!FamilyRules.HasCapacityForPregnancy(hero, spouse))
                {
                    return 0f;
                }

                // 三档自定义概率
                if (cfg.EnableCustomPregnancy)
                {
                    float percent = FamilyRules.IsPlayerOrSpouse(hero)
                        ? cfg.ChanceMainHero
                        : FamilyRules.IsPlayerClanHero(hero)
                            ? cfg.ChancePlayerClan
                            : cfg.ChanceOthers;

                    // 原版「儿孙满堂」（DefaultPerks.Charm.Virile，+30%）是加在
                    // **最终概率**上的（ExplainedNumber.AddFactor），跟"基础概率从哪来"无关。
                    // 自定义档位直接 return percent/100 会把这个天赋整个吞掉——
                    // 孩子数量、家族规模那套原版公式是我们主动不用，但天赋是玩家的
                    // 实际收益，必须照原版叠上去；父母任一方有都算。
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

        /// <summary>官方公式（与原版逐项一致），只为避开 Spouse == null 的空引用。</summary>
        private static float VanillaChance(Hero hero, Hero spouse)
        {
            Clan clan = hero.Clan;
            if (clan == null)
            {
                // 原版这里会 NRE；之前写 0.1f（每天 10%）属于凭空生孩子，改成不生育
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

        /// <summary>
        /// 原版「儿孙满堂」（`DefaultPerks.Charm.Virile`）效果是 +30%（`PrimaryBonus`），
        /// 且**父母任一方有**都算（原版：`hero.GetPerkValue(Virile) || hero.Spouse.GetPerkValue(Virile)`）。
        /// 自定义概率档位也必须叠这个系数，否则开 `enableCustomPregnancy` 就等于把玩家的天赋收益吞掉。
        /// </summary>
        private static float ApplyVirilePerk(float chance, Hero hero, Hero spouse)
        {
            try
            {
                return chance * VirileMultiplier(HasVirile(hero), HasVirile(spouse));
            }
            catch
            {
                // 技能/特长系统尚未就绪时忽略加成
                return chance;
            }
        }

        /// <summary>
        /// 天赋倍率（纯函数，自检可以直接调）：父母任一方有「儿孙满堂」就 ×1.3。
        /// 加成值从 `DefaultPerks.Charm.Virile.PrimaryBonus` 读（不写死），读不到时退回 0.3。
        /// </summary>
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

        /// <summary>诊断用：这个英雄有没有「儿孙满堂」。</summary>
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
