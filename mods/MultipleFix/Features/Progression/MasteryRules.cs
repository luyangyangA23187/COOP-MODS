using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace MultipleFix
{
    /// <summary>
    /// 技能精通规则：已选二选一专长的一支后，达到更高技能等级可取得另一支。
    /// 只操作原版 PerkObject，不增加自定义 Perk 或存档字段。
    /// </summary>
    internal static class MasteryRules
    {
        private struct TierInfo
        {
            public int Top;
            public int PairedIndex;
        }

        private static readonly Dictionary<SkillObject, TierInfo> Tiers =
            new Dictionary<SkillObject, TierInfo>();

        public static bool IsPlayer(Hero hero)
        {
            return hero != null && PlayerProbe.IsPlayer(hero);
        }

        public static bool IsPlayerClan(Hero hero)
        {
            return hero != null && PlayerProbe.Of(hero.Clan) == PlayerKind.Player;
        }

        public static bool IsEnabledFor(Hero hero)
        {
            if (hero == null || !MultipleFixSubModule.Cfg.MasteryEnable)
            {
                return false;
            }
            if (IsPlayer(hero))
            {
                return true;
            }

            PlayerKind clanKind = PlayerProbe.Of(hero.Clan);
            if (clanKind == PlayerKind.Player)
            {
                return MultipleFixSubModule.Cfg.MasteryCompanions;
            }
            if (clanKind == PlayerKind.Unknown)
            {
                // 身份尚未解析时宁可晚一天，也不能把玩家同伴误当 AI 自动加点。
                return false;
            }
            return MultipleFixSubModule.Cfg.MasteryAiLords && hero.IsLord;
        }

        public static bool IsAutoAssign(Hero hero)
        {
            if (IsPlayer(hero))
            {
                return MultipleFixSubModule.Cfg.MasteryAutoPlayer;
            }
            if (IsPlayerClan(hero))
            {
                return MultipleFixSubModule.Cfg.MasteryAutoCompanions;
            }
            return IsEnabledFor(hero) && !IsPlayerClan(hero);
        }

        public static bool IsAutoMasteryHero(Hero hero)
        {
            return hero != null && hero.IsAlive && !hero.IsChild && hero.HeroDeveloper != null
                && IsEnabledFor(hero) && IsAutoAssign(hero);
        }

        public static bool IsCandidate(Hero hero, PerkObject perk)
        {
            return hero != null && perk != null && perk.AlternativePerk != null
                && !hero.GetPerkValue(perk) && hero.GetPerkValue(perk.AlternativePerk);
        }

        public static bool IsEligible(Hero hero, PerkObject perk)
        {
            return IsEnabledFor(hero) && IsCandidate(hero, perk)
                && hero.GetSkillValue(perk.Skill) >= RequiredLevel(hero, perk);
        }

        public static int RequiredLevel(Hero hero, PerkObject perk)
        {
            if (perk == null || perk.Skill == null)
            {
                return int.MaxValue;
            }

            TierInfo info = GetTiers(perk.Skill);
            int pairedIndex = info.PairedIndex < 1 ? 1 : info.PairedIndex;
            int tierIndex = (int)(perk.RequiredSkillValue / 25f);
            return RequiredLevel(
                info.Top,
                pairedIndex,
                tierIndex,
                MultipleFixSubModule.Cfg.MasteryStartOffset,
                MultipleFixSubModule.Cfg.MasteryLevelStep,
                MultipleFixSubModule.Cfg.MasteryDisableSafeguards);
        }

        /// <summary>
        /// 纯数值入口，供离线自检验证默认阈值与 330 保护。
        /// disableSafeguards 为 true 时不压缩跨度，门槛可以超过 330。
        /// </summary>
        public static int RequiredLevel(int topTier, int topPairedIndex, int tierIndex,
            int startingOffset, int levelStep, bool disableSafeguards = false)
        {
            int tiers = Math.Max(1, topPairedIndex);
            int start = topTier + startingOffset;
            int step = levelStep;
            if (!disableSafeguards)
            {
                int safeguard = (330 - start) / tiers;
                if (safeguard < 0)
                {
                    safeguard = 0;
                }
                if (step > safeguard)
                {
                    step = safeguard;
                }
            }
            return start + tierIndex * step;
        }

        public static PerkObject FindPerk(string perkId)
        {
            if (string.IsNullOrEmpty(perkId))
            {
                return null;
            }
            MBReadOnlyList<PerkObject> perks = PerkObject.All;
            for (int i = 0; i < perks.Count; i++)
            {
                if (string.Equals(perks[i].StringId, perkId, StringComparison.Ordinal))
                {
                    return perks[i];
                }
            }
            return null;
        }

        public static void ResetCache()
        {
            Tiers.Clear();
        }

        private static TierInfo GetTiers(SkillObject skill)
        {
            TierInfo cached;
            if (Tiers.TryGetValue(skill, out cached))
            {
                return cached;
            }

            float top = 0f;
            float topPaired = 0f;
            MBReadOnlyList<PerkObject> perks = PerkObject.All;
            for (int i = 0; i < perks.Count; i++)
            {
                PerkObject perk = perks[i];
                if (perk.Skill != skill)
                {
                    continue;
                }
                if (perk.RequiredSkillValue > top)
                {
                    top = perk.RequiredSkillValue;
                }
                if (perk.AlternativePerk != null && perk.RequiredSkillValue > topPaired)
                {
                    topPaired = perk.RequiredSkillValue;
                }
            }

            TierInfo result = new TierInfo
            {
                Top = (int)top,
                PairedIndex = (int)(topPaired / 25f)
            };
            Tiers[skill] = result;
            return result;
        }
    }
}
