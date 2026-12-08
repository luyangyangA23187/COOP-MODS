using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;

namespace MultipleFix
{
    internal static class XpScale
    {
        /// <summary>玩家家族判定：主角、其家族成员与同伴都算。</summary>
        public static bool IsPlayerSide(Hero hero)
        {
            if (hero == null)
            {
                return false;
            }

            try
            {
                Clan playerClan = Clan.PlayerClan;
                if (playerClan != null && hero.Clan == playerClan)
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

        /// <summary>
        /// ExplainedNumber 的结果 = (基数 + 加法项) * (1 + 因子之和)。
        /// 往加法项里补 当前结果*(倍数-1)，结果就精确等于 原结果*倍数，且原有的说明行全部保留。
        /// </summary>
        public static void ScaleExplained(ref ExplainedNumber number, float multiplier)
        {
            if (multiplier <= 0f || multiplier == 1f)
            {
                return;
            }

            float current = number.ResultNumber;
            if (current == 0f)
            {
                return;
            }

            number.Add(current * (multiplier - 1f), null, null);
        }
    }

    /// <summary>
    /// 英雄技能经验倍率。
    /// HeroDeveloper.AddSkillXp 内部会乘上 GenericXpModel.GetXpMultiplier(hero)，
    /// 而全游戏所有英雄技能经验最终都走这条路径。
    /// </summary>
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

    /// <summary>
    /// 角色等级速度。
    /// HeroDeveloper.CheckLevel 用 CharacterDevelopmentModel.SkillsRequiredForLevel 判断升到下一级所需经验，
    /// 把它按倍数下调即可加快升级；技能本身的等级曲线不受影响，不会重复加成。
    /// </summary>
    public class FixCharacterDevelopmentModel : DefaultCharacterDevelopmentModel
    {
        /// <summary>
        /// 最低学习效率：默认 0.30，对所有英雄生效，包括 AI 领主。
        /// 这是独立保底，不受 player_only 限制；0 可恢复原版学习衰减。
        /// </summary>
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

            // 等级超过上限时原版返回 GetMaxSkillPoint() 作为“到此为止”的哨兵值，
            // CheckLevel 靠 == 它来停止升级。这里必须原样返回，否则会无限升级。
            int maxSkillPoint = GetMaxSkillPoint();
            if (required >= maxSkillPoint)
            {
                return required;
            }

            int scaled = (int)Math.Round(required / (double)multiplier, MidpointRounding.AwayFromZero);
            return scaled < 1 ? 1 : scaled;
        }
    }

    /// <summary>
    /// 兵种经验倍率：战斗结算、每日训练、队长共享经验。
    /// Coop 重写过的 MapEventParty.CommitXpGain 内部同样调用这几个模型方法，所以对 Coop 有效。
    /// </summary>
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
