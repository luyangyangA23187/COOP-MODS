using System;
using System.Reflection;
using TaleWorlds.CampaignSystem;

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
        private static bool _heroProbed;
        private static bool _clanProbed;

        public static string LastError { get; private set; }

        public static void Invalidate()
        {
            _heroMethod = null;
            _clanMethod = null;
            _heroProbed = false;
            _clanProbed = false;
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

        public static bool IsPlayer(Hero hero)
        {
            return Of(hero) == PlayerKind.Player;
        }

        public static bool IsPlayer(Clan clan)
        {
            return Of(clan) == PlayerKind.Player;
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
