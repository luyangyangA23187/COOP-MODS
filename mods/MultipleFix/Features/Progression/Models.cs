using System;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;

namespace MultipleFix
{
    internal static class XpScale
    {
        public static bool IsPlayerSide(Hero hero)
        {
            if (hero == null)
            {
                return false;
            }

            try
            {
                if (PlayerProbe.Of(hero.Clan) == PlayerKind.Player)
                {
                    return true;
                }

                return hero.IsPlayerCompanion;
            }
            catch
            {
                return false;
            }
        }

        public static float SkillMultiplier(Hero hero)
        {
            float multiplier = MultipleFixSubModule.Cfg.SkillXpMultiplier;
            if (multiplier <= 0f || multiplier == 1f)
            {
                return 1f;
            }

            if (MultipleFixSubModule.Cfg.PlayerOnly && !IsPlayerSide(hero))
            {
                return 1f;
            }

            return multiplier;
        }

        public static float TroopMultiplier(PartyBase party)
        {
            float multiplier = MultipleFixSubModule.Cfg.TroopXpMultiplier;
            if (multiplier <= 0f || multiplier == 1f)
            {
                return 1f;
            }

            if (MultipleFixSubModule.Cfg.PlayerOnly)
            {
                Hero owner = party == null ? null : (party.LeaderHero ?? party.Owner);
                if (!IsPlayerSide(owner))
                {
                    return 1f;
                }
            }

            return multiplier;
        }

        public static float TroopMultiplier(MobileParty party)
        {
            float multiplier = MultipleFixSubModule.Cfg.TroopXpMultiplier;
            if (multiplier <= 0f || multiplier == 1f)
            {
                return 1f;
            }

            if (MultipleFixSubModule.Cfg.PlayerOnly)
            {
                Hero owner = party == null ? null : (party.LeaderHero ?? party.Owner);
                if (!IsPlayerSide(owner))
                {
                    return 1f;
                }
            }

            return multiplier;
        }

        public static int ScaleInt(int value, float multiplier)
        {
            if (value <= 0 || multiplier <= 0f || multiplier == 1f)
            {
                return value;
            }

            double scaled = value * (double)multiplier;
            if (scaled >= int.MaxValue)
            {
                return int.MaxValue;
            }

            return (int)Math.Round(scaled, MidpointRounding.AwayFromZero);
        }

        /// <summary>ExplainedNumber 只有 `BaseNumber * (1 + SumOfFactors)`，两个 setter 都私有；追加因子 (结果/基数)*(倍率-1) 才能让结果正好乘倍率。</summary>
        public static void ScaleExplained(ref ExplainedNumber number, float multiplier)
        {
            float result = number.ResultNumber;
            float baseNumber = number.BaseNumber;
            if (multiplier <= 0f || multiplier == 1f || result == 0f || baseNumber == 0f)
            {
                return;
            }

            number.AddFactor(result / baseNumber * (multiplier - 1f), null);
        }
    }

    /// <summary>`HeroDeveloper.AddSkillXp` 内部会乘 `GenericXpModel.GetXpMultiplier(hero)`，全游戏所有英雄技能经验都走这条路径。</summary>
    public class FixGenericXpModel : DefaultGenericXpModel
    {
        public override float GetXpMultiplier(Hero hero)
        {
            float baseline = base.GetXpMultiplier(hero);
            float multiplier = XpScale.SkillMultiplier(hero);

            if (multiplier == 1f)
            {
                return baseline;
            }

            return baseline * multiplier;
        }
    }

    /// <summary>`HeroDeveloper.CheckLevel` 用 `SkillsRequiredForLevel` 判断升级所需经验，按倍数下调即可加快升级；技能等级曲线不受影响。</summary>
    public class FixCharacterDevelopmentModel : DefaultCharacterDevelopmentModel
    {
        public override ExplainedNumber CalculateLearningRate(
            IReadOnlyPropertyOwner<CharacterAttribute> characterAttributes,
            int focusValue,
            int skillValue,
            SkillObject skill,
            bool includeDescriptions = false)
        {
            ExplainedNumber result = base.CalculateLearningRate(
                characterAttributes, focusValue, skillValue, skill, includeDescriptions);
            float minimum = MultipleFixSubModule.Cfg.MinimumLearningRate;
            if (minimum > 0f && result.ResultNumber < minimum)
            {
                result.LimitMin(minimum);
            }
            return result;
        }

        public override int SkillsRequiredForLevel(int level)
        {
            int required = base.SkillsRequiredForLevel(level);
            float multiplier = MultipleFixSubModule.Cfg.LevelSpeedMultiplier;

            if (multiplier <= 1f || level < 0)
            {
                return required;
            }

            // 原版在等级上限返回 `GetMaxSkillPoint()` 作哨兵，`CheckLevel` 靠 `==` 它停止升级；必须原样返回，否则无限升级。
            int maxSkillPoint = GetMaxSkillPoint();
            if (required >= maxSkillPoint)
            {
                return required;
            }

            int scaled = (int)Math.Round(required / (double)multiplier, MidpointRounding.AwayFromZero);
            return scaled < 1 ? 1 : scaled;
        }
    }

    /// <summary>Coop 的 MapEventParty.CommitXpGain 仍调用这些模型方法。</summary>
    public class FixPartyTrainingModel : DefaultPartyTrainingModel
    {
        public override ExplainedNumber CalculateXpGainFromBattles(
            FlattenedTroopRosterElement troopRosterElement,
            PartyBase party)
        {
            ExplainedNumber result = base.CalculateXpGainFromBattles(troopRosterElement, party);
            XpScale.ScaleExplained(ref result, XpScale.TroopMultiplier(party));
            return result;
        }

        public override ExplainedNumber GetEffectiveDailyExperience(
            MobileParty mobileParty,
            TroopRosterElement troop)
        {
            ExplainedNumber result = base.GetEffectiveDailyExperience(mobileParty, troop);
            XpScale.ScaleExplained(ref result, XpScale.TroopMultiplier(mobileParty));
            return result;
        }

        public override int GenerateSharedXp(CharacterObject troop, int xp, MobileParty mobileParty)
        {
            int value = base.GenerateSharedXp(troop, xp, mobileParty);
            return XpScale.ScaleInt(value, XpScale.TroopMultiplier(mobileParty));
        }
    }
}
