using CoopBridge;
using TaleWorlds.CampaignSystem;

namespace MultipleFix
{
    /// <summary>不能直接用 Clan.PlayerClan：专用服务器会抛 NRE，多人时也只指向一个玩家。
    /// 不引用 GameInterface.dll，Coop 不在时必须仍能单机运行。</summary>
    internal static class CoopPlayerClan
    {
#pragma warning disable 0649 // 只由自检脚本用反射赋值，源码里永远「未赋值」
        internal static Clan TestPlayerClanOverride;
#pragma warning restore 0649

        private static bool _loggedUnknown;

        public static string SourceDescription
        {
            get
            {
                if (TestPlayerClanOverride != null)
                {
                    return "自检钩子 TestPlayerClanOverride";
                }

                return "CoopBridge.PlayerProbe（Coop ClanExtensions.IsPlayerClan / HeroExtensions.IsPlayerHero，兜底 Clan.PlayerClan）"
                    + (string.IsNullOrEmpty(PlayerProbe.LastError) ? string.Empty : "；最近一次失败: " + PlayerProbe.LastError);
            }
        }

        /// <summary>战役开始时强制重新解析（这时 GameInterface 一定已经加载）。</summary>
        public static void Refresh()
        {
            PlayerProbe.Invalidate();
            _loggedUnknown = false;
        }

        /// <summary>Unknown 时不能返回 false：那等于在 Coop 就绪前把玩家家族当成 NPC，家族部队会被 NPC 军团拉走、会被捐进驻军。
        /// 这里保守按玩家处理，等下一次 tick PlayerProbe 重试（CoopReflect 未命中缓存 5 秒）。</summary>
        public static bool IsPlayerClan(Clan clan)
        {
            if (clan == null)
            {
                return false;
            }

            Clan forced = TestPlayerClanOverride;
            if (forced != null)
            {
                return ReferenceEquals(clan, forced);
            }

            PlayerKind kind = PlayerProbe.Of(clan);
            if (kind == PlayerKind.Unknown)
            {
                Log.Once(ref _loggedUnknown, "WARN",
                    "[clan-recruit] 玩家家族判定暂不可用（Clan.PlayerClan 抛异常且 Coop 未解析），"
                    + "这段期间保守按玩家家族处理: " + PlayerProbe.LastError);
                return true;
            }

            return kind == PlayerKind.Player;
        }

        /// <summary>用 ActualClan（雇佣兵服役时会跟着变）优先，退回队长英雄的家族；都拿不到就当作不是玩家部队（宁可少拦，不误伤 AI）。</summary>
        public static bool IsPlayerClanParty(TaleWorlds.CampaignSystem.Party.MobileParty party)
        {
            if (party == null)
            {
                return false;
            }

            Clan clan = party.ActualClan;
            if (clan == null)
            {
                Hero leader = party.LeaderHero;
                clan = leader == null ? null : leader.Clan;
            }

            return IsPlayerClan(clan);
        }
    }
}
