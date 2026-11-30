using System;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using CoopBridge;

namespace AffixLoot.Models
{
    internal static class BonusTexts
    {
        public static readonly TextObject Equipment = new TextObject("{=al_equip_bonus}装备词缀", null);
    }

    internal static class ModelMath
    {
        /// <summary>把结果按 (1 + percent) 放大；percent 为负就是缩小。</summary>
        public static void Scale(ref ExplainedNumber number, float percent)
        {
            if (percent == 0f)
            {
                return;
            }
            float current = number.ResultNumber;
            if (current == 0f)
            {
                return;
            }
            number.Add(current * percent, BonusTexts.Equipment, null);
        }

        public static void AddFlat(ref ExplainedNumber number, int value)
        {
            if (value == 0)
            {
                return;
            }
            number.Add(value, BonusTexts.Equipment, null);
        }

        public static int Round(float value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        public static CampaignBonus Bonus(PartyBase party)
        {
            Config cfg = AffixLootSubModule.Cfg;
            if (cfg == null || !cfg.CampaignModelsEnabled)
            {
                return null;
            }
            CampaignBonus bonus = AffixTotals.ForParty(party);
            return bonus == null || bonus.IsZero ? null : bonus;
        }

        public static CampaignBonus Bonus(MobileParty party)
        {
            return party == null ? null : Bonus(party.Party);
        }

        public static CampaignBonus Bonus(Hero hero)
        {
            Config cfg = AffixLootSubModule.Cfg;
            if (cfg == null || !cfg.CampaignModelsEnabled || hero == null)
            {
                return null;
            }
            if (cfg.PlayerOnly && !PlayerScope.IsPlayerHero(hero))
            {
                return null;
            }
            CampaignBonus bonus = AffixTotals.ForHero(hero);
            return bonus == null || bonus.IsZero ? null : bonus;
        }
    }

    /// <summary>队伍人数上限 / 俘虏上限。</summary>
    public sealed class AffixPartySizeLimitModel : DefaultPartySizeLimitModel
    {
        public override ExplainedNumber GetPartyMemberSizeLimit(PartyBase party, bool includeDescriptions = false)
        {
            ExplainedNumber result = base.GetPartyMemberSizeLimit(party, includeDescriptions);
            try
            {
                CampaignBonus bonus = ModelMath.Bonus(party);
                if (bonus != null)
                {
                    ModelMath.AddFlat(ref result, ModelMath.Round(bonus.PartySize));
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] size limit: " + e.Message);
            }
            return result;
        }

        public override ExplainedNumber GetPartyPrisonerSizeLimit(PartyBase party, bool includeDescriptions = false)
        {
            ExplainedNumber result = base.GetPartyPrisonerSizeLimit(party, includeDescriptions);
            try
            {
                CampaignBonus bonus = ModelMath.Bonus(party);
                if (bonus != null)
                {
                    ModelMath.AddFlat(ref result, ModelMath.Round(bonus.PrisonerSize));
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] prisoner limit: " + e.Message);
            }
            return result;
        }
    }

    /// <summary>大地图队伍移速。</summary>
    public sealed class AffixPartySpeedModel : DefaultPartySpeedCalculatingModel
    {
        public override ExplainedNumber CalculateFinalSpeed(MobileParty mobileParty, ExplainedNumber finalSpeed)
        {
            ExplainedNumber result = base.CalculateFinalSpeed(mobileParty, finalSpeed);
            try
            {
                CampaignBonus bonus = ModelMath.Bonus(mobileParty);
                if (bonus != null)
                {
                    ModelMath.Scale(ref result, bonus.PartySpeed);
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] speed: " + e.Message);
            }
            return result;
        }
    }

    /// <summary>工资与招募费。</summary>
    public sealed class AffixPartyWageModel : DefaultPartyWageModel
    {
        public override ExplainedNumber GetTotalWage(MobileParty mobileParty, TroopRoster troopRoster, bool includeDescriptions = false)
        {
            ExplainedNumber result = base.GetTotalWage(mobileParty, troopRoster, includeDescriptions);
            try
            {
                CampaignBonus bonus = ModelMath.Bonus(mobileParty);
                if (bonus != null)
                {
                    ModelMath.Scale(ref result, -bonus.WageReduction);
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] wage: " + e.Message);
            }
            return result;
        }

        public override ExplainedNumber GetTroopRecruitmentCost(CharacterObject troop, Hero buyerHero, bool withoutItemCost = false)
        {
            ExplainedNumber result = base.GetTroopRecruitmentCost(troop, buyerHero, withoutItemCost);
            try
            {
                CampaignBonus bonus = ModelMath.Bonus(buyerHero);
                if (bonus != null)
                {
                    ModelMath.Scale(ref result, -bonus.RecruitmentCost);
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] recruit cost: " + e.Message);
            }
            return result;
        }
    }

    /// <summary>队伍士气。</summary>
    public sealed class AffixPartyMoraleModel : DefaultPartyMoraleModel
    {
        public override ExplainedNumber GetEffectivePartyMorale(MobileParty mobileParty, bool includeDescription = false)
        {
            ExplainedNumber result = base.GetEffectivePartyMorale(mobileParty, includeDescription);
            try
            {
                CampaignBonus bonus = ModelMath.Bonus(mobileParty);
                if (bonus != null)
                {
                    ModelMath.AddFlat(ref result, ModelMath.Round(bonus.Morale));
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] morale: " + e.Message);
            }
            return result;
        }
    }

    /// <summary>治疗速度与兵员存活。</summary>
    public sealed class AffixPartyHealingModel : DefaultPartyHealingModel
    {
        public override ExplainedNumber GetDailyHealingForRegulars(PartyBase party, bool isPrisoners, bool includeDescriptions = false)
        {
            ExplainedNumber result = base.GetDailyHealingForRegulars(party, isPrisoners, includeDescriptions);
            if (!isPrisoners)
            {
                try
                {
                    CampaignBonus bonus = ModelMath.Bonus(party);
                    if (bonus != null)
                    {
                        ModelMath.Scale(ref result, bonus.HealingRate);
                    }
                }
                catch (Exception e)
                {
                    Log.Debug("[model] healing regulars: " + e.Message);
                }
            }
            return result;
        }

        public override ExplainedNumber GetDailyHealingHpForHeroes(PartyBase party, bool isPrisoners, bool includeDescriptions = false)
        {
            ExplainedNumber result = base.GetDailyHealingHpForHeroes(party, isPrisoners, includeDescriptions);
            if (!isPrisoners)
            {
                try
                {
                    CampaignBonus bonus = ModelMath.Bonus(party);
                    if (bonus != null)
                    {
                        ModelMath.Scale(ref result, bonus.HealingRate);
                    }
                }
                catch (Exception e)
                {
                    Log.Debug("[model] healing heroes: " + e.Message);
                }
            }
            return result;
        }

        public override float GetSurvivalChance(PartyBase party, CharacterObject character, DamageTypes damageType,
            bool canDamageKillEvenIfBlunt, PartyBase enemyParty = null)
        {
            float result = base.GetSurvivalChance(party, character, damageType, canDamageKillEvenIfBlunt, enemyParty);
            try
            {
                CampaignBonus bonus = ModelMath.Bonus(party);
                if (bonus != null && bonus.TroopSurvival > 0f)
                {
                    result = result + (1f - result) * bonus.TroopSurvival;
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] survival: " + e.Message);
            }
            return result;
        }
    }

    /// <summary>食物消耗。</summary>
    public sealed class AffixFoodConsumptionModel : DefaultMobilePartyFoodConsumptionModel
    {
        public override ExplainedNumber CalculateDailyFoodConsumptionf(MobileParty party, ExplainedNumber baseConsumption)
        {
            ExplainedNumber result = base.CalculateDailyFoodConsumptionf(party, baseConsumption);
            try
            {
                CampaignBonus bonus = ModelMath.Bonus(party);
                if (bonus != null)
                {
                    ModelMath.Scale(ref result, -bonus.FoodReduction);
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] food: " + e.Message);
            }
            return result;
        }
    }

    /// <summary>负重。</summary>
    public sealed class AffixInventoryCapacityModel : DefaultInventoryCapacityModel
    {
        public override ExplainedNumber CalculateInventoryCapacity(MobileParty mobileParty, bool isCurrentlyAtSea,
            bool includeDescriptions = false, int additionalTroops = 0, int additionalSpareMounts = 0,
            int additionalPackAnimals = 0, bool includeFollowers = false)
        {
            ExplainedNumber result = base.CalculateInventoryCapacity(mobileParty, isCurrentlyAtSea, includeDescriptions,
                additionalTroops, additionalSpareMounts, additionalPackAnimals, includeFollowers);
            try
            {
                CampaignBonus bonus = ModelMath.Bonus(mobileParty);
                if (bonus != null)
                {
                    ModelMath.AddFlat(ref result, ModelMath.Round(bonus.InventoryCapacity));
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] inventory: " + e.Message);
            }
            return result;
        }
    }

    /// <summary>大地图视野。</summary>
    public sealed class AffixMapVisibilityModel : DefaultMapVisibilityModel
    {
        public override ExplainedNumber GetPartySpottingRange(MobileParty party, bool includeDescriptions = false)
        {
            ExplainedNumber result = base.GetPartySpottingRange(party, includeDescriptions);
            try
            {
                CampaignBonus bonus = ModelMath.Bonus(party);
                if (bonus != null)
                {
                    float before = result.ResultNumber;
                    ModelMath.Scale(ref result, bonus.SpottingRange);
                    if (bonus.SpottingRange != 0f && party != null)
                    {
                        AffixDiag.Sample("spot:" + party.StringId,
                            "[model] 视野 " + before.ToString("0.#", CultureInfo.InvariantCulture)
                            + " → " + result.ResultNumber.ToString("0.#", CultureInfo.InvariantCulture)
                            + "（词缀 " + (bonus.SpottingRange * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%）");
                    }
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] spotting: " + e.Message);
            }
            return result;
        }
    }

    /// <summary>英雄生命上限。</summary>
    public sealed class AffixCharacterStatsModel : DefaultCharacterStatsModel
    {
        public override ExplainedNumber MaxHitpoints(CharacterObject character, bool includeDescriptions = false)
        {
            ExplainedNumber result = base.MaxHitpoints(character, includeDescriptions);
            try
            {
                if (character != null && character.IsHero && character.HeroObject != null)
                {
                    CampaignBonus bonus = ModelMath.Bonus(character.HeroObject);
                    if (bonus != null)
                    {
                        ModelMath.AddFlat(ref result, ModelMath.Round(bonus.MaxHealth));
                    }
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] max hp: " + e.Message);
            }
            return result;
        }
    }

    /// <summary>战斗经验（练兵）。</summary>
    public sealed class AffixCombatXpModel : DefaultCombatXpModel
    {
        public override ExplainedNumber GetXpFromHit(CharacterObject attackerTroop, CharacterObject captain,
            CharacterObject attackedTroop, PartyBase attackerParty, int damage, bool isFatal,
            MissionTypeEnum missionType)
        {
            ExplainedNumber result = base.GetXpFromHit(attackerTroop, captain, attackedTroop, attackerParty,
                damage, isFatal, missionType);
            try
            {
                CampaignBonus bonus = ModelMath.Bonus(attackerParty);
                if (bonus != null)
                {
                    ModelMath.Scale(ref result, bonus.TroopXp);
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] combat xp: " + e.Message);
            }
            return result;
        }
    }

    /// <summary>俘虏招降速度。</summary>
    public sealed class AffixPrisonerRecruitmentModel : DefaultPrisonerRecruitmentCalculationModel
    {
        public override ExplainedNumber GetConformityChangePerHour(PartyBase party, CharacterObject troopToBoost)
        {
            ExplainedNumber result = base.GetConformityChangePerHour(party, troopToBoost);
            try
            {
                CampaignBonus bonus = ModelMath.Bonus(party);
                if (bonus != null)
                {
                    ModelMath.Scale(ref result, bonus.PrisonerRecruit);
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] prisoner recruit: " + e.Message);
            }
            return result;
        }
    }

    /// <summary>攻城器械建造速度。</summary>
    public sealed class AffixSiegeEventModel : DefaultSiegeEventModel
    {
        public override float GetConstructionProgressPerHour(SiegeEngineType type, SiegeEvent siegeEvent, ISiegeEventSide side)
        {
            float result = base.GetConstructionProgressPerHour(type, siegeEvent, side);
            try
            {
                CampaignBonus bonus = PlayerBonusOnSide(siegeEvent, side);
                if (bonus != null && bonus.SiegeSpeed > 0f)
                {
                    result *= 1f + bonus.SiegeSpeed;
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] siege: " + e.Message);
            }
            return result;
        }

        private static CampaignBonus PlayerBonusOnSide(SiegeEvent siegeEvent, ISiegeEventSide side)
        {
            if (side == null)
            {
                return null;
            }

            foreach (PartyBase party in side.GetInvolvedPartiesForEventType())
            {
                CampaignBonus bonus = ModelMath.Bonus(party);
                if (bonus != null)
                {
                    return bonus;
                }
            }
            return null;
        }
    }
}
