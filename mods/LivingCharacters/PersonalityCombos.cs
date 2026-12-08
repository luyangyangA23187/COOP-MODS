using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;

namespace LivingCharacters
{
    /// <summary>
    /// 「组合人格」= PM `PersonalityMatters.Traits.TraitCombinationSystem`（177 行纯表）。
    ///
    /// 这是性格系统在 10 维向量之外的**第二层**：从原版 5 个特质的**成对/三连组合**里认出 15 种
    /// 有名字的人格原型（有勇有谋 / 铁血屠夫 / 仁义之师 / …），然后聚合成两个乘数：
    ///
    ///   `CombatBonus`  —— 乘在「战斗指挥」与「攻势目标分」上（PM `GetCombatCommandModifier` /
    ///                     `GetOffensiveModifier` 里都是 `num *= GetCombatBonus(hero)`）
    ///   `DefenseBonus` —— 乘在「守备/守城」上（`GetDefensiveModifier`）
    ///
    /// 两个都是 `1 + Σ(命中项)` 再 clamp [0.5, 2]。**所有加项都 ≥ 0，只加不减**，
    /// 所以实际取值范围是 [1.0, 2.0]——它奖励「人格自洽」的人，不惩罚任何人。
    ///
    /// 三条与原版一致的关键点（别改）：
    ///   1) **全部命中项都要累加**，不是 if-else 取第一个（PM `DetectPersonalities` 是逐个 `if` + `Add`）；
    ///   2) 乘完**再** clamp（PM 是 `clamp(ToModifier(...) * bonus, …)`），顺序反了乘数会被提前吃掉；
    ///   3) 输入只有「原版特质等级 + pm_* 标签」这两样，都是 Coop 双端同步过的，
    ///      客户端从 PersonalityState 取得同一战役的世界种子后，算出来的数和服端一致，不需要逐英雄缓存。
    /// </summary>
    [Flags]
    internal enum PersonalityCombo : uint
    {
        None = 0u,
        BraveAndWise = 1u << 0,     // 有勇有谋   Valor≥1 & Calc≥1
        IronButcher = 1u << 1,      // 铁血屠夫   Valor≥1 & Mercy≤-1
        RighteousArmy = 1u << 2,    // 仁义之师   Mercy≥1 & Honor≥1
        Schemer = 1u << 3,          // 阴谋家     Calc≥1 & Honor≤-1
        Miser = 1u << 4,            // 守财奴     Generosity≤-1 & Calc≥1
        Hothead = 1u << 5,          // 热血莽夫   Valor≥1 & Calc≤-1
        LoyalGuardian = 1u << 6,    // 忠诚卫士   Honor≥1 & Generosity≥1
        AmbitiousTraitor = 1u << 7, // 野心叛徒   Valor≥1 & Honor≤-1
        Conqueror = 1u << 8,        // 征服者     Valor≥1 & Mercy≤-1 & pm_ambitious
        WiseRuler = 1u << 9,        // 明君       Calc≥1 & Honor≥1 & Generosity≥1
        Tyrant = 1u << 10,          // 暴君       Mercy≤-1 & Honor≤-1 & pm_ambitious
        Saint = 1u << 11,           // 圣人       Mercy≥2 & Honor≥1 & Generosity≥1
        WarGod = 1u << 12,          // 战神       Valor≥2 & pm_legend & pm_ironwill
        MasterTactician = 1u << 13, // 兵法大师   Calc≥1 & pm_tactician & pm_strategist
        NoneButLegend = 1u << 14    // 天选之人   pm_legend
    }

    internal static class PersonalityCombos
    {
        private const float Min = 0.5f;
        private const float Max = 2f;

        // ---- 检测 ----

        /// <summary>
        /// 纯函数核心：输入 5 个原版特质等级 + 一个「有没有这个 pm_* 标签」的查询。
        /// `hasTag` 传 null 等于「没有任何 pm_* 标签」（单测 / 离线自检用这条）。
        /// </summary>
        public static PersonalityCombo Detect(int valor, int mercy, int honor, int generosity,
            int calc, Func<string, bool> hasTag)
        {
            PersonalityCombo flags = PersonalityCombo.None;
            bool ambitious = Tag(hasTag, "pm_ambitious");
            bool legend = Tag(hasTag, "pm_legend");

            if (valor >= 1 && calc >= 1) { flags |= PersonalityCombo.BraveAndWise; }
            if (valor >= 1 && mercy <= -1) { flags |= PersonalityCombo.IronButcher; }
            if (mercy >= 1 && honor >= 1) { flags |= PersonalityCombo.RighteousArmy; }
            if (calc >= 1 && honor <= -1) { flags |= PersonalityCombo.Schemer; }
            if (generosity <= -1 && calc >= 1) { flags |= PersonalityCombo.Miser; }
            if (valor >= 1 && calc <= -1) { flags |= PersonalityCombo.Hothead; }
            if (honor >= 1 && generosity >= 1) { flags |= PersonalityCombo.LoyalGuardian; }
            if (valor >= 1 && honor <= -1) { flags |= PersonalityCombo.AmbitiousTraitor; }
            if (valor >= 1 && mercy <= -1 && ambitious) { flags |= PersonalityCombo.Conqueror; }
            if (calc >= 1 && honor >= 1 && generosity >= 1) { flags |= PersonalityCombo.WiseRuler; }
            if (mercy <= -1 && honor <= -1 && ambitious) { flags |= PersonalityCombo.Tyrant; }
            if (mercy >= 2 && honor >= 1 && generosity >= 1) { flags |= PersonalityCombo.Saint; }
            if (valor >= 2 && legend && Tag(hasTag, "pm_ironwill")) { flags |= PersonalityCombo.WarGod; }
            if (calc >= 1 && Tag(hasTag, "pm_tactician") && Tag(hasTag, "pm_strategist"))
            {
                flags |= PersonalityCombo.MasterTactician;
            }
            if (legend) { flags |= PersonalityCombo.NoneButLegend; }
            return flags;
        }

        /// <summary>活对象的版本：特质等级 + 该英雄确定性的 pm_* 标签。</summary>
        public static PersonalityCombo Detect(Hero hero)
        {
            if (hero == null)
            {
                return PersonalityCombo.None;
            }
            try
            {
                string id = hero.StringId;
                return Detect(
                    hero.GetTraitLevel(DefaultTraits.Valor),
                    hero.GetTraitLevel(DefaultTraits.Mercy),
                    hero.GetTraitLevel(DefaultTraits.Honor),
                    hero.GetTraitLevel(DefaultTraits.Generosity),
                    hero.GetTraitLevel(DefaultTraits.Calculating),
                    delegate (string tag) { return PersonalityTraits.HasTag(id, tag); });
            }
            catch
            {
                return PersonalityCombo.None;
            }
        }

        // ---- 两个聚合乘数 ----

        /// <summary>
        /// PM `GetCombatBonus`（`:129-154`）：有勇有谋 +0.20 / 战神 +0.40 / 兵法大师 +0.30 /
        /// 铁血屠夫 +0.15 / 热血莽夫 +0.10 / 仁义之师 +0.10 / 忠诚卫士 +0.08 / 天选之人 +0.25。
        /// </summary>
        public static float CombatBonus(PersonalityCombo flags)
        {
            float sum = 1f;
            if (Has(flags, PersonalityCombo.BraveAndWise)) { sum += 0.20f; }
            if (Has(flags, PersonalityCombo.WarGod)) { sum += 0.40f; }
            if (Has(flags, PersonalityCombo.MasterTactician)) { sum += 0.30f; }
            if (Has(flags, PersonalityCombo.IronButcher)) { sum += 0.15f; }
            if (Has(flags, PersonalityCombo.Hothead)) { sum += 0.10f; }
            if (Has(flags, PersonalityCombo.RighteousArmy)) { sum += 0.10f; }
            if (Has(flags, PersonalityCombo.LoyalGuardian)) { sum += 0.08f; }
            if (Has(flags, PersonalityCombo.NoneButLegend)) { sum += 0.25f; }
            return Clamp(sum);
        }

        /// <summary>
        /// PM `GetDefenseBonus`（`:156-182`）：`pm_defender` 单独 +0.30，再加
        /// 有勇有谋 +0.15 / 兵法大师 +0.20 / 仁义之师 +0.12 / 忠诚卫士 +0.15 / 明君 +0.10。
        /// </summary>
        public static float DefenseBonus(PersonalityCombo flags, bool hasDefenderTag)
        {
            float sum = 1f;
            if (hasDefenderTag) { sum += 0.30f; }
            if (Has(flags, PersonalityCombo.BraveAndWise)) { sum += 0.15f; }
            if (Has(flags, PersonalityCombo.MasterTactician)) { sum += 0.20f; }
            if (Has(flags, PersonalityCombo.RighteousArmy)) { sum += 0.12f; }
            if (Has(flags, PersonalityCombo.LoyalGuardian)) { sum += 0.15f; }
            if (Has(flags, PersonalityCombo.WiseRuler)) { sum += 0.10f; }
            return Clamp(sum);
        }

        public static float CombatBonus(Hero hero)
        {
            return CombatBonus(Detect(hero));
        }

        public static float DefenseBonus(Hero hero)
        {
            if (hero == null)
            {
                return 1f;
            }
            bool defender;
            try
            {
                defender = PersonalityTraits.HasTag(hero.StringId, "pm_defender");
            }
            catch
            {
                defender = false;
            }
            return DefenseBonus(Detect(hero), defender);
        }

        // ---- 显示 ----

        /// <summary>命中的原型名（按 PM `GetPersonalityName` 的中文名）。没命中返回「凡人」。</summary>
        public static string Describe(PersonalityCombo flags)
        {
            if (flags == PersonalityCombo.None)
            {
                return "凡人";
            }
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < Order.Length; i++)
            {
                PersonalityCombo one = Order[i];
                if (!Has(flags, one))
                {
                    continue;
                }
                if (sb.Length > 0)
                {
                    sb.Append('、');
                }
                sb.Append(Name(one));
            }
            return sb.ToString();
        }

        /// <summary>百科用：「有勇有谋、铁血屠夫（战斗 ×1.35 · 守备 ×1.15）」。乘数正好是 1 时不写。</summary>
        public static string DescribeWithNumbers(Hero hero)
        {
            PersonalityCombo flags = Detect(hero);
            string names = Describe(flags);
            float combat = CombatBonus(hero);
            float defense = DefenseBonus(hero);
            bool showCombat = Math.Abs(combat - 1f) >= 0.005f;
            bool showDefense = Math.Abs(defense - 1f) >= 0.005f;
            if (!showCombat && !showDefense)
            {
                return names;
            }
            StringBuilder sb = new StringBuilder(names);
            sb.Append("（");
            if (showCombat)
            {
                sb.Append("战斗 ×").Append(combat.ToString("0.00", CultureInfo.InvariantCulture));
            }
            if (showDefense)
            {
                if (showCombat)
                {
                    sb.Append(" · ");
                }
                sb.Append("守备 ×").Append(defense.ToString("0.00", CultureInfo.InvariantCulture));
            }
            sb.Append('）');
            return sb.ToString();
        }

        public static string Name(PersonalityCombo one)
        {
            switch (one)
            {
                case PersonalityCombo.BraveAndWise: return "有勇有谋";
                case PersonalityCombo.IronButcher: return "铁血屠夫";
                case PersonalityCombo.RighteousArmy: return "仁义之师";
                case PersonalityCombo.Schemer: return "阴谋家";
                case PersonalityCombo.Miser: return "守财奴";
                case PersonalityCombo.Hothead: return "热血莽夫";
                case PersonalityCombo.LoyalGuardian: return "忠诚卫士";
                case PersonalityCombo.AmbitiousTraitor: return "野心叛徒";
                case PersonalityCombo.Conqueror: return "征服者";
                case PersonalityCombo.WiseRuler: return "明君";
                case PersonalityCombo.Tyrant: return "暴君";
                case PersonalityCombo.Saint: return "圣人";
                case PersonalityCombo.WarGod: return "战神";
                case PersonalityCombo.MasterTactician: return "兵法大师";
                case PersonalityCombo.NoneButLegend: return "天选之人";
                default: return "凡人";
            }
        }

        /// <summary>显示顺序（与 PM 的枚举顺序一致，读起来也顺）。</summary>
        private static readonly PersonalityCombo[] Order =
        {
            PersonalityCombo.BraveAndWise, PersonalityCombo.WarGod, PersonalityCombo.MasterTactician,
            PersonalityCombo.IronButcher, PersonalityCombo.Hothead, PersonalityCombo.RighteousArmy,
            PersonalityCombo.LoyalGuardian, PersonalityCombo.NoneButLegend, PersonalityCombo.Schemer,
            PersonalityCombo.Miser, PersonalityCombo.Conqueror, PersonalityCombo.WiseRuler,
            PersonalityCombo.Tyrant, PersonalityCombo.Saint, PersonalityCombo.AmbitiousTraitor
        };

        private static bool Has(PersonalityCombo flags, PersonalityCombo one)
        {
            return (flags & one) == one;
        }

        private static bool Tag(Func<string, bool> hasTag, string tag)
        {
            if (hasTag == null)
            {
                return false;
            }
            try
            {
                return hasTag(tag);
            }
            catch
            {
                return false;
            }
        }

        private static float Clamp(float v)
        {
            if (v < Min) { return Min; }
            if (v > Max) { return Max; }
            return v;
        }
    }
}
