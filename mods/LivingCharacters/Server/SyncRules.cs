using System;

namespace LivingCharacters
{
    /// <summary>
    /// 同步命令的 Kind 常量（新内核 CoopBridge.Sync 的 SyncEnvelope 里只有一个 Kind 字段，
    /// 所以"有哪几条命令"就由这些字符串决定，不要再自己加消息类型）。
    ///
    /// 命名规矩（见 docs\design\同步层重设计.md）：客户端改权威状态一律是 *.set 的 C 命令，
    /// 服务端校验归属 + 在游戏线程应用 + 回执 Ok/Reason。
    /// </summary>
    internal static class SyncCommands
    {
        /// <summary>客户端请求服务端把某个英雄的三套装备改成指定样子（整份 spec）。</summary>
        public const string EquipSet = "equip.set";

        /// <summary>客户端请求服务端改某个英雄的外观（8 段面部 key + weight/build）。</summary>
        public const string AppearanceSet = "appearance.set";
    }

    /// <summary>
    /// 装备的归属判定：**纯字符串逻辑，不碰任何游戏类型**，这样离线自检可以直接反射调用。
    ///
    /// 谁有资格改一个英雄的装备：
    ///   · 他自己（玩家改自己的三套装备）；
    ///   · 他所在部队的队长（队伍界面里给同伴换装，这就是本模组原本的功能）。
    /// 别的英雄（别的玩家的主角、别人队伍里的同伴、街上的 NPC）一律拒绝。
    /// </summary>
    internal static class EquipmentRules
    {
        public static bool CanEdit(string playerHeroId, string targetHeroId, string partyLeaderHeroId)
        {
            if (string.IsNullOrEmpty(playerHeroId) || string.IsNullOrEmpty(targetHeroId))
            {
                // 解析不出请求者一律当成"没有权限"，绝不放行。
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
    /// 外观的归属判定（同样是纯字符串/布尔逻辑，供离线自检反射调用）。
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
}
