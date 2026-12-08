using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Xml;
using TaleWorlds.CampaignSystem;

namespace AffixLoot
{
    /// <summary>ItemModifier 无法表达这些战役数值，必须由 GameModel 包装类应用。</summary>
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
        /// 硬上限：装备位叠加后宁可少给，也不能让工资/移速被叠成负的。
        /// 百分比上限按原值倍数计算（`ModelMath.Scale` 是 `result += result * percent`）。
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

    internal sealed class FormationBonus
    {
        public float MoveSpeed;
        public float ArrowAmount;
        public float BoltAmount;
        public float ThrowingAmount;
        public float RangedDamage;
        public float DamageTaken;
        public float Health;
        public float BowSkill;
        public float CrossbowSkill;
        public float TwoHandedSkill;
        public float OneHandedSkill;
        public float PolearmSkill;
        public float ThrowingSkill;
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

        /// <summary>硬上限：一个编队可能有多面附魔旗，不封顶会被叠成"无敌 + 瞬移"。</summary>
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

        // 生效口径照抄原版 ExplainedNumber：移速/远程伤害/减伤走 AddFactor（减伤取负），弹药与生命走 Add，
        // 与 BannerHelper.AddBannerEffectToStat 语义一致。

        public void ApplyMoveSpeed(ref ExplainedNumber number)
        {
            if (MoveSpeed != 0f)
            {
                number.AddFactor(MoveSpeed, null);
            }
        }

        public void ApplyRangedDamage(ref ExplainedNumber number)
        {
            if (RangedDamage != 0f)
            {
                number.AddFactor(RangedDamage, null);
            }
        }

        public void ApplyDamageTaken(ref ExplainedNumber number)
        {
            if (DamageTaken != 0f)
            {
                number.AddFactor(-DamageTaken, null);
            }
        }

        public void ApplyArrows(ref ExplainedNumber number)
        {
            if (ArrowAmount != 0f)
            {
                number.Add(ArrowAmount, null, null);
            }
        }

        public void ApplyBolts(ref ExplainedNumber number)
        {
            if (BoltAmount != 0f)
            {
                number.Add(BoltAmount, null, null);
            }
        }

        public void ApplyThrowing(ref ExplainedNumber number)
        {
            if (ThrowingAmount != 0f)
            {
                number.Add(ThrowingAmount, null, null);
            }
        }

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

    internal sealed class AffixDefinition
    {
        public string Id;
        public string Name;
        public string[] Groups;
        public bool Enchantable = true;

        public int Damage;
        public int Speed;
        public int MissileSpeed;
        public int Armor;
        public int HitPoints;
        public int StackCount;

        // 马的倍率存“偏离 1 的部分”。
        public float HorseSpeed;
        public float Maneuver;
        public float ChargeDamage;
        public float HorseHitPoints;

        public CampaignBonus Bonus = new CampaignBonus();

        public FormationBonus Formation = new FormationBonus();

        /// <summary>party_size 的逗号数列是按档位绝对值；单值才乘档位倍率。</summary>
        public float[] PartySizeTiers;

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

        public FormationBonus FormationAt(RarityTier rarity)
        {
            float scale = rarity == null ? 1f : rarity.Scale;
            FormationBonus result = new FormationBonus();
            result.AddScaled(Formation, scale);
            return result;
        }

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
