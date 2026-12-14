using System;

namespace MultipleFix
{
    /// <summary>跨端只有一个消息类型（libs\CoopSync 的 SyncEnvelope），"有哪几条命令"由这些字符串决定，不要自己加消息类型。
    /// 规矩同 docs\design\同步层重设计.md：客户端改权威状态一律是 *.set 的 C 命令，服务端校验归属 + 在游戏线程应用 + 回执 Ok/Reason；客户端零乐观写。</summary>
    internal static class SyncCommands
    {
        public const string AppearanceSet = "appearance.set";

        public const string PerkReset = "perk.reset";

        public const string PerkMastery = "perk.mastery";

        public const string EquipSet = "equip.set";

        /// <summary>派家族成员去代征兵；文档 multiplefix.companion_recruit 广播任务表。</summary>
        public const string CompanionRecruitStart = "companion.recruit.start";
    }

    /// <summary>装备归属：本人或目标英雄所在部队的队长；请求者身份必须由服务端解析。</summary>
    internal static class EquipmentRules
    {
        public static bool CanEdit(string playerHeroId, string targetHeroId, string partyLeaderHeroId)
        {
            if (string.IsNullOrEmpty(playerHeroId) || string.IsNullOrEmpty(targetHeroId))
            {
                return false;
            }

            if (string.Equals(playerHeroId, targetHeroId, StringComparison.Ordinal))
            {
                return true;
            }

            return !string.IsNullOrEmpty(partyLeaderHeroId)
                && string.Equals(playerHeroId, partyLeaderHeroId, StringComparison.Ordinal);
        }
    }

    internal static class AppearanceRules
    {
        public static bool CanEdit(string playerHeroId, string targetHeroId, bool sameClan)
        {
            if (string.IsNullOrEmpty(playerHeroId) || string.IsNullOrEmpty(targetHeroId))
            {
                return false;
            }

            if (string.Equals(playerHeroId, targetHeroId, StringComparison.Ordinal))
            {
                return true;
            }

            return sameClan;
        }
    }

    /// <summary>可洗目标必须与 Coop CharacterDeveloperVM.GetApplicableHeroes 一致，确保洗完能在原版界面重新分配。</summary>
    internal static class PerkResetRules
    {
        public static bool CanReset(string playerHeroId, string targetHeroId, bool sameClan,
            bool requesterIsClanLeader, bool sameParty, bool targetIsOtherPlayerHero,
            bool targetInOtherPlayerParty)
        {
            if (string.IsNullOrEmpty(playerHeroId) || string.IsNullOrEmpty(targetHeroId))
            {
                return false;
            }

            if (string.Equals(playerHeroId, targetHeroId, StringComparison.Ordinal))
            {
                return true;
            }

            if (!sameClan || targetIsOtherPlayerHero)
            {
                return false;
            }

            if (sameParty)
            {
                return true;
            }
            return requesterIsClanLeader && !targetInOtherPlayerParty;
        }
    }
}
