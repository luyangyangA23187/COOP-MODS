using System;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace CoopBridge
{
    internal enum PlayerKind
    {
        /// <summary>还不能判断（Coop 没加载完 / 反射失败）。调用方必须把它当"不确定"，不要当 false。</summary>
        Unknown = 0,
        NotPlayer = 1,
        Player = 2,
    }

    /// <summary>
    /// "这是不是一个真人玩家"的唯一判定入口。
    ///
    /// 以前有三套实现（Clan.PlayerClan 比较、Coop 的 ClanExtensions、第三套只看
    /// MainHero），语义各不相同，联机下会互相打脸。这里统一走 Coop 的
    /// HeroExtensions.IsPlayerHero / ClanExtensions.IsPlayerClan（反射，不引用 Coop），
    /// 失败时返回 Unknown 而不是 false —— 让调用方能区分"不是玩家"和"不知道"。
    /// </summary>
    internal static class PlayerProbe
    {
        private static MethodInfo _heroMethod;
        private static MethodInfo _clanMethod;
        private static MethodInfo _partyMethod;
        private static bool _heroProbed;
        private static bool _clanProbed;
        private static bool _partyProbed;

        public static string LastError { get; private set; }

        public static void Invalidate()
        {
            _heroMethod = null;
            _clanMethod = null;
            _partyMethod = null;
            _heroProbed = false;
            _clanProbed = false;
            _partyProbed = false;
            LastError = null;
        }

        public static PlayerKind Of(Hero hero)
        {
            if (hero == null)
            {
                return PlayerKind.NotPlayer;
            }

            MethodInfo m = HeroMethod();
            if (m != null)
            {
                try
                {
                    object r = m.Invoke(null, new object[] { hero });
                    if (r is bool)
                    {
                        return (bool)r ? PlayerKind.Player : PlayerKind.NotPlayer;
                    }
                }
                catch (Exception e)
                {
                    LastError = "IsPlayerHero 调用失败: " + (e.InnerException ?? e).Message;
                }
            }

            // 兜底：单机语义。专用服务器上 Hero.MainHero 不可用，异常一律视为 Unknown。
            try
            {
                return ReferenceEquals(Hero.MainHero, hero) ? PlayerKind.Player : PlayerKind.Unknown;
            }
            catch
            {
                return PlayerKind.Unknown;
            }
        }

        public static PlayerKind Of(Clan clan)
        {
            if (clan == null)
            {
                return PlayerKind.NotPlayer;
            }

            MethodInfo m = ClanMethod();
            if (m != null)
            {
                try
                {
                    object r = m.Invoke(null, new object[] { clan });
                    if (r is bool)
                    {
                        return (bool)r ? PlayerKind.Player : PlayerKind.NotPlayer;
                    }
                }
                catch (Exception e)
                {
                    LastError = "IsPlayerClan 调用失败: " + (e.InnerException ?? e).Message;
                }
            }

            try
            {
                return ReferenceEquals(Clan.PlayerClan, clan) ? PlayerKind.Player : PlayerKind.Unknown;
            }
            catch
            {
                return PlayerKind.Unknown;
            }
        }

        /// <summary>
        /// 这支部队是不是真人玩家的。
        ///
        /// 专用服务器上 MainParty 不代表玩家，判定只能靠 Coop 的 IsPlayerParty；
        /// 解析不到就返回 Unknown —— 调用方按"不确定就别动"处理，绝不能当 false。
        ///
        /// 背景：LivingCharacters 的 AI 驱动以前只查 IsMainParty，于是在服务端给玩家队伍下
        /// 移动令；Coop 把这次 SetMoveGoToPoint 转成权威行为快照广播，客户端按快照里的
        /// 服务端坐标 ApplyForcedPosition，玩家就"出来事件瞬移"了。
        /// </summary>
        public static PlayerKind Of(MobileParty party)
        {
            if (party == null)
            {
                return PlayerKind.NotPlayer;
            }

            MethodInfo m = PartyMethod();
            if (m != null)
            {
                try
                {
                    object r = m.Invoke(null, new object[] { party });
                    if (r is bool)
                    {
                        return (bool)r ? PlayerKind.Player : PlayerKind.NotPlayer;
                    }
                }
                catch (Exception e)
                {
                    LastError = "IsPlayerParty 调用失败: " + (e.InnerException ?? e).Message;
                }
            }

            try
            {
                return ReferenceEquals(MobileParty.MainParty, party) ? PlayerKind.Player : PlayerKind.Unknown;
            }
            catch
            {
                return PlayerKind.Unknown;
            }
        }

        public static bool IsPlayer(Hero hero)
        {
            return Of(hero) == PlayerKind.Player;
        }

        public static bool IsPlayer(Clan clan)
        {
            return Of(clan) == PlayerKind.Player;
        }

        public static bool IsPlayer(MobileParty party)
        {
            return Of(party) == PlayerKind.Player;
        }

        private static MethodInfo PartyMethod()
        {
            if (_partyProbed)
            {
                return _partyMethod;
            }

            _partyProbed = true;
            Type t = CoopReflect.FindType(
                "GameInterface.Services.MobileParties.Extensions.MobilePartyExtensions", "GameInterface");
            if (t != null)
            {
                _partyMethod = CoopReflect.Method(t, "IsPlayerParty", typeof(MobileParty));
                if (_partyMethod != null)
                {
                    Log.Info("[player] 通过 Coop MobilePartyExtensions.IsPlayerParty 判定玩家部队");
                }
            }

            return _partyMethod;
        }

        private static MethodInfo HeroMethod()
        {
            if (_heroProbed)
            {
                return _heroMethod;
            }

            _heroProbed = true;
            Type t = CoopReflect.FindType("GameInterface.Services.Heroes.Extensions.HeroExtensions", "GameInterface");
            if (t != null)
            {
                _heroMethod = CoopReflect.Method(t, "IsPlayerHero", typeof(Hero));
                if (_heroMethod != null)
                {
                    Log.Info("[player] 通过 Coop HeroExtensions.IsPlayerHero 判定玩家");
                }
            }

            return _heroMethod;
        }

        private static MethodInfo ClanMethod()
        {
            if (_clanProbed)
            {
                return _clanMethod;
            }

            _clanProbed = true;
            Type t = CoopReflect.FindType("GameInterface.Services.Clans.Extensions.ClanExtensions", "GameInterface")
                ?? CoopReflect.FindType("GameInterface.Extensions.ClanExtensions", "GameInterface");
            if (t != null)
            {
                _clanMethod = CoopReflect.Method(t, "IsPlayerClan", typeof(Clan));
                if (_clanMethod != null)
                {
                    Log.Info("[player] 通过 Coop ClanExtensions.IsPlayerClan 判定玩家家族");
                }
            }

            return _clanMethod;
        }
    }
}
