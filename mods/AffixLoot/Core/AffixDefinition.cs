using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Xml;
using TaleWorlds.CampaignSystem;

namespace AffixLoot
{
    /// <summary>
    /// 词缀带来的战役数值（B 层）。
    /// ItemModifier 里放不下这些字段，只能由本模组汇总后交给 GameModel 包装类。
    /// 全部用 float 存，包装类里再按各自口径取整/取百分比。
    /// </summary>
    internal sealed class CampaignBonus
    {
        public float PartySize;
        public float PrisonerSize;
        public float InventoryCapacity;
        public float Morale;
        public float MaxHealth;

        public float PartySpeed;
        public float WageReduction;
        public float HealingRate;
        public float FoodReduction;
        public float SpottingRange;
        public float LootQuantity;
        public float LootQuality;
        public float Renown;
        public float Influence;
        public float TroopXp;
        public float PrisonerRecruit;
        public float SiegeSpeed;
        public float TroopSurvival;
        public float RecruitmentCost;

        public bool IsZero
        {
            get
            {
                return PartySize == 0f && PrisonerSize == 0f && InventoryCapacity == 0f && Morale == 0f
                    && MaxHealth == 0f && PartySpeed == 0f && WageReduction == 0f && HealingRate == 0f
                    && FoodReduction == 0f && SpottingRange == 0f && LootQuantity == 0f && LootQuality == 0f
                    && Renown == 0f && Influence == 0f && TroopXp == 0f && PrisonerRecruit == 0f
                    && SiegeSpeed == 0f && TroopSurvival == 0f && RecruitmentCost == 0f;
            }
        }

        public void Add(CampaignBonus other)
        {
            AddScaled(other, 1f);
        }

        public void AddScaled(CampaignBonus source, float scale)
        {
            if (source == null || scale == 0f)
            {
                return;
            }

            PartySize += source.PartySize * scale;
            PrisonerSize += source.PrisonerSize * scale;
            InventoryCapacity += source.InventoryCapacity * scale;
            Morale += source.Morale * scale;
            MaxHealth += source.MaxHealth * scale;

            PartySpeed += source.PartySpeed * scale;
            WageReduction += source.WageReduction * scale;
            HealingRate += source.HealingRate * scale;
            FoodReduction += source.FoodReduction * scale;
            SpottingRange += source.SpottingRange * scale;
            LootQuantity += source.LootQuantity * scale;
            LootQuality += source.LootQuality * scale;
            Renown += source.Renown * scale;
            Influence += source.Influence * scale;
            TroopXp += source.TroopXp * scale;
            PrisonerRecruit += source.PrisonerRecruit * scale;
            SiegeSpeed += source.SiegeSpeed * scale;
            TroopSurvival += source.TroopSurvival * scale;
            RecruitmentCost += source.RecruitmentCost * scale;
        }

        /// <summary>
        /// 硬上限。词缀是"每件装备一条"，9 个装备位叠起来很容易失控，
        /// 这里给每个字段封顶，宁可少给也不能让工资/移速被叠成负的。
        ///
        /// 2026-11-29：练兵经验 / 战利品数量 / 战利品品质三项从 +100% 放宽到 **+200%**
        /// （12 个槽位叠甲 + 战旗，满配大约能堆到 +130%~+200%，旧上限会先撞顶）。
        /// 注意 +200% 就是原值的 3 倍（`ModelMath.Scale` 是 `result += result * percent`）。
        /// </summary>
        public CampaignBonus Capped()
        {
            CampaignBonus c = new CampaignBonus();
            c.PartySize = Clamp(PartySize, 0f, 250f);
            c.PrisonerSize = Clamp(PrisonerSize, 0f, 150f);
            c.InventoryCapacity = Clamp(InventoryCapacity, 0f, 400f);
            c.Morale = Clamp(Morale, 0f, 50f);
            c.MaxHealth = Clamp(MaxHealth, 0f, 120f);

            c.PartySpeed = Clamp(PartySpeed, 0f, 0.35f);
            c.WageReduction = Clamp(WageReduction, 0f, 0.50f);
            c.HealingRate = Clamp(HealingRate, 0f, 1.00f);
            c.FoodReduction = Clamp(FoodReduction, 0f, 0.60f);
            c.SpottingRange = Clamp(SpottingRange, 0f, 0.60f);
            c.LootQuantity = Clamp(LootQuantity, 0f, 2.00f);
            c.LootQuality = Clamp(LootQuality, 0f, 2.00f);
            c.Renown = Clamp(Renown, 0f, 0.50f);
            c.Influence = Clamp(Influence, 0f, 0.50f);
            c.TroopXp = Clamp(TroopXp, 0f, 2.00f);
            c.PrisonerRecruit = Clamp(PrisonerRecruit, 0f, 0.60f);
            c.SiegeSpeed = Clamp(SiegeSpeed, 0f, 1.00f);
            c.TroopSurvival = Clamp(TroopSurvival, 0f, 0.30f);
            c.RecruitmentCost = Clamp(RecruitmentCost, 0f, 0.50f);
            return c;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) { return min; }
            if (value > max) { return max; }
            return value;
        }

        /// <summary>tooltip 用：把非零项写成"统御 +2 / 疾行 +4%"这样的行。</summary>
        public void AppendLines(List<string> lines)
        {
            AddInt(lines, "队伍上限", PartySize);
            AddInt(lines, "俘虏上限", PrisonerSize);
            AddInt(lines, "负重", InventoryCapacity);
            AddInt(lines, "士气", Morale);
            AddInt(lines, "生命上限", MaxHealth);

            AddPercent(lines, "队伍移速", PartySpeed);
            AddPercent(lines, "工资降低", WageReduction);
            AddPercent(lines, "治疗速度", HealingRate);
            AddPercent(lines, "食物消耗降低", FoodReduction);
            AddPercent(lines, "视野", SpottingRange);
            AddPercent(lines, "战利品数量", LootQuantity);
            AddPercent(lines, "战利品品质", LootQuality);
            AddPercent(lines, "声望", Renown);
            AddPercent(lines, "影响力", Influence);
            AddPercent(lines, "练兵经验", TroopXp);
            AddPercent(lines, "俘虏招募", PrisonerRecruit);
            AddPercent(lines, "攻城器械", SiegeSpeed);
            AddPercent(lines, "兵员存活", TroopSurvival);
            AddPercent(lines, "招募费降低", RecruitmentCost);
        }

        private static void AddInt(List<string> lines, string name, float value)
        {
            int v = (int)Math.Round(value, MidpointRounding.AwayFromZero);
            if (v != 0)
            {
                lines.Add(name + " " + (v > 0 ? "+" : string.Empty) + v);
            }
        }

        private static void AddPercent(List<string> lines, string name, float value)
        {
            if (value == 0f)
            {
                return;
            }
            float percent = value * 100f;
            lines.Add(name + " " + (percent > 0f ? "+" : string.Empty)
                + percent.ToString("0.#", CultureInfo.InvariantCulture) + "%");
        }
    }

    /// <summary>
    /// 词缀带来的战场内编队光环（C 层，2026-12-06 新增）。
    /// 与 CampaignBonus 的区别：这些值只在 mission 里生效，作用于"旗手所在编队"。
    /// 原版参照是 DefaultBannerEffects 的 BannerEffect（同样是编队级、靠旗手武器上的 BannerComponent 生效）；
    /// 我们不改原版 BannerEffect，而是在 AgentStatCalculateModel / AgentApplyDamageModel 里叠加 ——
    /// 这样旗子上写什么词缀就生效什么，两端按同一份装备算，结果天然一致。
    /// </summary>
    internal sealed class FormationBonus
    {
        /// <summary>编队移动速度加成（0.06 = +6%，乘进 MaxSpeedMultiplier）。</summary>
        public float MoveSpeed;
        /// <summary>编队箭矢补量（开局给每把远程武器的弹药加这么多发）。</summary>
        public float ArrowAmount;
        /// <summary>编队弩矢补量。</summary>
        public float BoltAmount;
        /// <summary>编队投掷物补量。</summary>
        public float ThrowingAmount;
        /// <summary>编队远程伤害加成（0.04 = +4%）。</summary>
        public float RangedDamage;
        /// <summary>编队受到伤害减免（0.04 = 少受 4%）。</summary>
        public float DamageTaken;
        /// <summary>编队士兵生命上限加成（+4 点）。</summary>
        public float Health;
        /// <summary>编队弓箭熟练度加成（+6 点）。</summary>
        public float BowSkill;
        /// <summary>编队弩熟练度加成。</summary>
        public float CrossbowSkill;
        /// <summary>编队双手熟练度加成。</summary>
        public float TwoHandedSkill;
        /// <summary>编队单手熟练度加成。</summary>
        public float OneHandedSkill;
        /// <summary>编队长杆熟练度加成。</summary>
        public float PolearmSkill;
        /// <summary>编队投掷熟练度加成。</summary>
        public float ThrowingSkill;
        /// <summary>编队骑术熟练度加成。</summary>
        public float RidingSkill;

        public bool IsEmpty
        {
            get
            {
                return MoveSpeed == 0f && ArrowAmount == 0f && BoltAmount == 0f && ThrowingAmount == 0f
                    && RangedDamage == 0f && DamageTaken == 0f && Health == 0f
                    && BowSkill == 0f && CrossbowSkill == 0f
                    && TwoHandedSkill == 0f && OneHandedSkill == 0f && PolearmSkill == 0f
                    && ThrowingSkill == 0f && RidingSkill == 0f;
            }
        }

        public void Add(FormationBonus other)
        {
            AddScaled(other, 1f);
        }

        public void AddScaled(FormationBonus source, float scale)
        {
            if (source == null || scale == 0f)
            {
                return;
            }

            MoveSpeed += source.MoveSpeed * scale;
            ArrowAmount += source.ArrowAmount * scale;
            BoltAmount += source.BoltAmount * scale;
            ThrowingAmount += source.ThrowingAmount * scale;
            RangedDamage += source.RangedDamage * scale;
            DamageTaken += source.DamageTaken * scale;
            Health += source.Health * scale;
            BowSkill += source.BowSkill * scale;
            CrossbowSkill += source.CrossbowSkill * scale;
            TwoHandedSkill += source.TwoHandedSkill * scale;
            OneHandedSkill += source.OneHandedSkill * scale;
            PolearmSkill += source.PolearmSkill * scale;
            ThrowingSkill += source.ThrowingSkill * scale;
            RidingSkill += source.RidingSkill * scale;
        }

        /// <summary>
        /// 硬上限。一个编队里可能有多面附魔旗（理论上每个人都能带），
        /// 不封顶会被叠成"无敌 + 瞬移"，这里按"最极端也还能打"的口径收口。
        /// </summary>
        public FormationBonus Capped()
        {
            FormationBonus c = new FormationBonus();
            c.MoveSpeed = Clamp(MoveSpeed, 0f, 0.60f);
            c.ArrowAmount = Clamp(ArrowAmount, 0f, 300f);
            c.BoltAmount = Clamp(BoltAmount, 0f, 300f);
            c.ThrowingAmount = Clamp(ThrowingAmount, 0f, 100f);
            c.RangedDamage = Clamp(RangedDamage, 0f, 1.00f);
            c.DamageTaken = Clamp(DamageTaken, 0f, 0.60f);
            c.Health = Clamp(Health, 0f, 120f);
            c.BowSkill = Clamp(BowSkill, 0f, 60f);
            c.CrossbowSkill = Clamp(CrossbowSkill, 0f, 60f);
            c.TwoHandedSkill = Clamp(TwoHandedSkill, 0f, 60f);
            c.OneHandedSkill = Clamp(OneHandedSkill, 0f, 60f);
            c.PolearmSkill = Clamp(PolearmSkill, 0f, 60f);
            c.ThrowingSkill = Clamp(ThrowingSkill, 0f, 60f);
            c.RidingSkill = Clamp(RidingSkill, 0f, 60f);
            return c;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) { return min; }
            if (value > max) { return max; }
            return value;
        }

        /// <summary>tooltip 用：把非零项写成"编队移速 +6%"这样的行。</summary>
        public void AppendLines(List<string> lines)
        {
            AddPercent(lines, "编队移速", MoveSpeed);
            AddInt(lines, "编队箭矢", ArrowAmount);
            AddInt(lines, "编队弩矢", BoltAmount);
            AddInt(lines, "编队投掷物", ThrowingAmount);
            AddPercent(lines, "编队远程伤害", RangedDamage);
            AddPercent(lines, "编队减伤", DamageTaken);
            AddInt(lines, "编队士兵生命", Health);
            AddInt(lines, "编队弓箭熟练度", BowSkill);
            AddInt(lines, "编队弩熟练度", CrossbowSkill);
            AddInt(lines, "编队双手熟练度", TwoHandedSkill);
            AddInt(lines, "编队单手熟练度", OneHandedSkill);
            AddInt(lines, "编队长杆熟练度", PolearmSkill);
            AddInt(lines, "编队投掷熟练度", ThrowingSkill);
            AddInt(lines, "编队骑术熟练度", RidingSkill);
        }

        private static void AddInt(List<string> lines, string name, float value)
        {
            int v = (int)Math.Round(value, MidpointRounding.AwayFromZero);
            if (v != 0)
            {
                lines.Add(name + " " + (v > 0 ? "+" : string.Empty) + v);
            }
        }

        private static void AddPercent(List<string> lines, string name, float value)
        {
            if (value == 0f)
            {
                return;
            }
            float percent = value * 100f;
            lines.Add(name + " " + (percent > 0f ? "+" : string.Empty)
                + percent.ToString("0.#", CultureInfo.InvariantCulture) + "%");
        }

        // ---- 生效：全部走原版 ExplainedNumber，加成语义与 BannerHelper.AddBannerEffectToStat 一致 ----
        // 原版参考：SandboxAgentStatCalculateModel.cs:1590（IncreasedTroopMovementSpeed → MaxSpeedMultiplier.AddFactor）、
        // SandboxAgentApplyDamageModel.cs:417（IncreasedRangedDamage → AddFactor）、:547/:562（Decreased*AttackDamage → 负 AddFactor）、
        // SandboxAgentStatCalculateModel.cs:180-188（DeepQuivers/Fletcher → 弹药量 Add 后 SetAmountOfSlot）。

        /// <summary>编队移速加成（AddFactor，和原版 IncreasedTroopMovementSpeed 一个口径）。</summary>
        public void ApplyMoveSpeed(ref ExplainedNumber number)
        {
            if (MoveSpeed != 0f)
            {
                number.AddFactor(MoveSpeed, null);
            }
        }

        /// <summary>编队远程伤害加成（AddFactor）。</summary>
        public void ApplyRangedDamage(ref ExplainedNumber number)
        {
            if (RangedDamage != 0f)
            {
                number.AddFactor(RangedDamage, null);
            }
        }

        /// <summary>编队减伤（负 AddFactor，和原版 DecreasedMeleeAttackDamage / DecreasedRangedAttackDamage 同向）。</summary>
        public void ApplyDamageTaken(ref ExplainedNumber number)
        {
            if (DamageTaken != 0f)
            {
                number.AddFactor(-DamageTaken, null);
            }
        }

        /// <summary>编队箭矢补量（Add 到弹药数）。</summary>
        public void ApplyArrows(ref ExplainedNumber number)
        {
            if (ArrowAmount != 0f)
            {
                number.Add(ArrowAmount, null, null);
            }
        }

        /// <summary>编队弩矢补量（Add 到弹药数）。</summary>
        public void ApplyBolts(ref ExplainedNumber number)
        {
            if (BoltAmount != 0f)
            {
                number.Add(BoltAmount, null, null);
            }
        }

        /// <summary>编队投掷物补量（Add 到弹药数）。</summary>
        public void ApplyThrowing(ref ExplainedNumber number)
        {
            if (ThrowingAmount != 0f)
            {
                number.Add(ThrowingAmount, null, null);
            }
        }

        /// <summary>编队士兵生命上限加成（Add 到上限值）。</summary>
        public void ApplyHealth(ref ExplainedNumber number)
        {
            if (Health != 0f)
            {
                number.Add(Health, null, null);
            }
        }

        /// <summary>熟练度加成（Add 到技能值）。原版熟练度就是这么直接进 GetEffectiveSkill 的。</summary>
        public void ApplySkill(ref ExplainedNumber number, float amount)
        {
            if (amount != 0f)
            {
                number.Add(amount, null, null);
            }
        }
    }

    /// <summary>一条词缀的静态定义（来自 affix_defs.xml）。</summary>
    internal sealed class AffixDefinition
    {
        public string Id;
        public string Name;
        public string[] Groups;
        /// <summary>能不能进附魔台的组合池（affix_defs.xml 的 pool 属性；false = pool="0"）。</summary>
        public bool Enchantable = true;

        // A 层：物品自身数值（整数，直接加）
        public int Damage;
        public int Speed;
        public int MissileSpeed;
        public int Armor;
        public int HitPoints;
        public int StackCount;

        // 马的倍率：存"偏离 1 的部分"（0.04 表示 +4%）
        public float HorseSpeed;
        public float Maneuver;
        public float ChargeDamage;
        public float HorseHitPoints;

        // B 层：战役数值（基础值，按稀有度 scale 放大）
        public CampaignBonus Bonus = new CampaignBonus();

        // C 层：战场内编队光环（基础值，按稀有度 scale 放大）
        public FormationBonus Formation = new FormationBonus();

        /// <summary>
        /// 按档位写死的数值（例：`party_size="5,10,25,50"` = 稀有/史诗/传说/神话 各给多少）。
        /// null 表示"基础值 × 档位倍率"；写了就用表里的绝对值、不再乘倍率。
        /// 队伍上限需要它是因为 1.0/1.7/2.8/4.5 这条曲线算不出 5 → 50 这种阶梯。
        /// </summary>
        public float[] PartySizeTiers;

        /// <summary>这条词缀在某个档位下的实际数值（已含档位倍率 / 档位表）。</summary>
        public CampaignBonus BonusAt(RarityTier rarity)
        {
            float scale = rarity == null ? 1f : rarity.Scale;
            CampaignBonus result = new CampaignBonus();
            result.AddScaled(Bonus, scale);
            if (PartySizeTiers != null && PartySizeTiers.Length > 0)
            {
                result.PartySize = PartySizeAt(rarity);
            }
            return result;
        }

        /// <summary>这条词缀在某个档位下给的编队光环（基础值 × 档位倍率）。</summary>
        public FormationBonus FormationAt(RarityTier rarity)
        {
            float scale = rarity == null ? 1f : rarity.Scale;
            FormationBonus result = new FormationBonus();
            result.AddScaled(Formation, scale);
            return result;
        }

        /// <summary>队伍上限在这个档位下的值：有档位表用表，没有就 base × scale。</summary>
        public float PartySizeAt(RarityTier rarity)
        {
            if (PartySizeTiers == null || PartySizeTiers.Length == 0)
            {
                float baseScale = rarity == null ? 1f : rarity.Scale;
                return Bonus.PartySize * baseScale;
            }

            int level = rarity == null ? 1 : rarity.Level;
            int index = level - 1;
            if (index < 0)
            {
                index = 0;
            }
            if (index >= PartySizeTiers.Length)
            {
                index = PartySizeTiers.Length - 1;
            }
            return PartySizeTiers[index];
        }

        public bool AllowsGroup(string group)
        {
            if (string.IsNullOrEmpty(group) || Groups == null)
            {
                return false;
            }
            for (int i = 0; i < Groups.Length; i++)
            {
                if (string.Equals(Groups[i], group, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        public bool HasItemStats
        {
            get
            {
                return Damage != 0 || Speed != 0 || MissileSpeed != 0 || Armor != 0
                    || HitPoints != 0 || StackCount != 0
                    || HorseSpeed != 0f || Maneuver != 0f || ChargeDamage != 0f || HorseHitPoints != 0f;
            }
        }

        /// <summary>tooltip 用：把这条词缀在指定档位下的效果写成几行。</summary>
        public List<string> BuildTooltipLines(RarityTier rarity)
        {
            List<string> lines = new List<string>();
            if (rarity == null)
            {
                return lines;
            }

            float scale = rarity.Scale;
            if (Damage != 0) { lines.Add("伤害 +" + ScaleInt(Damage, scale)); }
            if (Speed != 0) { lines.Add("攻速 +" + ScaleInt(Speed, scale)); }
            if (MissileSpeed != 0) { lines.Add("弹速 +" + ScaleInt(MissileSpeed, scale)); }
            if (Armor != 0) { lines.Add("护甲 +" + ScaleInt(Armor, scale)); }
            if (HitPoints != 0) { lines.Add("耐久 +" + ScaleInt(HitPoints, scale)); }
            if (StackCount != 0) { lines.Add("弹药 +" + ScaleInt(StackCount, scale)); }
            if (HorseSpeed != 0f) { lines.Add("马速 +" + Percent(1f + HorseSpeed * scale)); }
            if (Maneuver != 0f) { lines.Add("操控 +" + Percent(1f + Maneuver * scale)); }
            if (ChargeDamage != 0f) { lines.Add("冲锋 +" + Percent(1f + ChargeDamage * scale)); }
            if (HorseHitPoints != 0f) { lines.Add("马匹生命 +" + Percent(1f + HorseHitPoints * scale)); }

            // B 层数值按档位放大（有档位表就用表）。以前这里直接写基础值，
            // 于是神话装备的提示框里显示「队伍上限 +1」、实际生效是 1 × 4.5。
            BonusAt(rarity).AppendLines(lines);
            FormationAt(rarity).AppendLines(lines);
            return lines;
        }

        private static int ScaleInt(int value, float scale)
        {
            return (int)Math.Round(value * scale, MidpointRounding.AwayFromZero);
        }

        private static string Percent(float factor)
        {
            return (factor * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }
    }
}
