using CoopBridge;
using TaleWorlds.CampaignSystem;

namespace MultipleFix
{
    /// <summary>
    /// 判断「这个家族是不是玩家家族」。判定本体在 CoopBridge.PlayerProbe（三态：
    /// Player / NotPlayer / Unknown），这里只做本模组需要的两件薄事：
    ///   · 保留 selftest 用的 TestPlayerClanOverride 钩子；
    ///   · 把 Unknown 当成「玩家」处理（详见 IsPlayerClan 里的注释）。
    ///
    /// 为什么不能直接用 Clan.PlayerClan：
    ///   · 专用服务器上没有「主英雄」，Coop 里 Clan.PlayerClan 会抛 NullReferenceException；
    ///   · 多人时每个玩家有自己的家族，Clan.PlayerClan 只指向其中一个。
    /// 所以判定走 PlayerProbe：它先反射 Coop 的 ClanExtensions.IsPlayerClan
    /// （内部查 IPlayerManager 的受控对象表），再退回 Clan.PlayerClan（包 try/catch）。
    ///
    /// 只调用 Coop 的公开方法，不引用 GameInterface.dll（Coop 不在时要能单机跑）。
    /// </summary>
    internal static class CoopPlayerClan
    {
        /// <summary>
        /// 自检专用：把某个家族强制当成「玩家家族」。正常运行期间**永远是 null**，
        /// 只有 tools\selftest-multiplefix.ps1 在验证「不捐兵 / 不被征召」逻辑时会临时设置，
        /// 用完立刻清空。不要在其他地方读它。
        /// </summary>
#pragma warning disable 0649 // 只由自检脚本用反射赋值，源码里永远「未赋值」
        internal static Clan TestPlayerClanOverride;
#pragma warning restore 0649

        private static bool _loggedUnknown;

        /// <summary>人类可读的判定来源，用于启动日志。</summary>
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

        /// <summary>
        /// 这个家族是不是玩家家族。
        ///
        /// 三态处理：Unknown（Clan.PlayerClan 抛异常，且 Coop 判定还没解析出来）时**不能**返回 false——
        /// 那等于在 Coop 就绪前把玩家家族当成 NPC：家族部队会被 NPC 军团拉走、会被捐进驻军。
        /// 这里保守地按玩家处理，等下一次 tick PlayerProbe 自己重试（CoopReflect 的未命中缓存 5 秒）。
        /// </summary>
        public static bool IsPlayerClan(Clan clan)
        {
            if (clan == null)
            {
                return false;
            }

            // 自检钩子：只有 selftest 会设置，运行期恒为 null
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

        /// <summary>
        /// 这支队伍是否属于「玩家家族」。
        /// 用 ActualClan（雇佣兵服役时会跟着变）优先，没有就退回队长英雄的家族；
        /// 两者都拿不到就当作不是玩家部队（宁可少拦，不要误伤 AI）。
        /// </summary>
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
