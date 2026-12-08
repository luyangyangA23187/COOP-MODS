using System;

namespace MultipleFix
{
    /// <summary>
    /// 本模组的同步命令 Kind 常量。跨端只有一个消息类型（libs\CoopSync 的 SyncEnvelope），
    /// "有哪几条命令"就由这些字符串决定，别再自己加消息类型。
    ///
    /// 规矩同 docs\design\同步层重设计.md：客户端改权威状态一律是 *.set 的 C 命令，
    /// 服务端校验归属 + 在游戏线程应用 + 回执 Ok/Reason；客户端零乐观写。
    ///
    /// 外观、洗点与装备三条命令统一归本模组；LivingCharacters 不再注册角色状态写命令。
    /// </summary>
    internal static class SyncCommands
    {
        /// <summary>客户端请求服务端改某个英雄的外观（8 段面部 key + weight/build）。</summary>
        public const string AppearanceSet = "appearance.set";

        /// <summary>
        /// 客户端请求服务端给某个英雄洗点（清专长、属性与专精归初始、按等级重建未分配池、技能归零，角色等级不变）。
        /// </summary>
        public const string PerkReset = "perk.reset";

        /// <summary>客户端请求服务端给某个英雄授予已达到条件的另一分支专长。</summary>
        public const string PerkMastery = "perk.mastery";

        /// <summary>客户端请求服务端把某个英雄的三套装备改成指定样子（整份 spec）。</summary>
        public const string EquipSet = "equip.set";
    }

    /// <summary>
    /// 装备归属：本人，或目标英雄所在部队的队长。请求者身份必须由服务端解析。
    /// 纯字符串逻辑便于离线自检，不依赖游戏对象。
    /// </summary>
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

    /// <summary>
    /// 外观的归属判定（纯字符串/布尔逻辑，供离线自检反射调用）。
    ///
    /// 允许改的对象：他自己，以及同家族的英雄（家族界面「成员详情」里的「改外观」就是给
    /// 家族成员用的，包括 NPC 成员）。不同家族一律拒绝——这条命令能改的是面部 key 与体型，
    /// 让路人随便改别人的脸没有正当用途。
    /// </summary>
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

    /// <summary>
    /// 洗点的归属判定（纯字符串/布尔逻辑，供离线自检反射调用）。
    ///
    /// 谁能给一个英雄洗点：
    ///   · 他自己；
    ///   · 同一个部队里的队友（队伍界面/家族界面里给同伴洗，和换装、改外观是同一批人）；
    ///   · 同家族的族长（家族界面里给家族成员洗）。
    /// 别的玩家的主角一律拒绝：Coop 自己也不允许跨玩家管理英雄（`CoopClanPermissions.CanManageHero`
    /// 里 `hero.IsPlayerHero() → false`），洗了别人的点还会让他原本的专长选择凭空消失。
    /// 判定的目标集合和 Coop 的 `CharacterDeveloperVM.GetApplicableHeroes` 过滤保持一致 ——
    /// 洗完必须有人能在原版角色界面里把点重新点回去，否则等于把人洗废了。
    /// </summary>
    internal static class PerkResetRules
    {
        public static bool CanReset(string playerHeroId, string targetHeroId, bool sameClan,
            bool requesterIsClanLeader, bool sameParty, bool targetIsOtherPlayerHero)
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

            return sameParty || requesterIsClanLeader;
        }
    }
}
