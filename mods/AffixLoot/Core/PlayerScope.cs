using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>
    /// "谁是这个玩家"的判定。
    ///
    /// 单机里 `Hero.MainHero` / `MobileParty.MainParty` 就是当前玩家；
    /// 专用服务器上这两个单例不是任何玩家（甚至是 null / 抛 NRE），
    /// 所以优先走 Coop 的 `HeroExtensions.IsPlayerHero`（它查 Coop 的玩家表），
    /// 拿不到再退回单机口径。
    ///
    /// 解析是懒重试的：本模块 OnSubModuleLoad 早于 Coop 加载 GameInterface.dll。
    /// </summary>
    internal static class PlayerScope
    {
        private static bool _resolved;
        private static MethodInfo _isPlayerHeroMethod;
        private static bool _resolveFailed;
        private static bool _invokeErrorLogged;

        private static readonly Dictionary<Hero, bool> HeroCache = new Dictionary<Hero, bool>();
        private static readonly Dictionary<Hero, int> HeroCacheExpiry = new Dictionary<Hero, int>();

        public static void Refresh()
        {
            HeroCache.Clear();
            HeroCacheExpiry.Clear();
            _resolved = false;
            _resolveFailed = false;
            _isPlayerHeroMethod = null;
        }

        /// <summary>
        /// 当前是不是跑在 Coop 下（能找到 Coop 的 HeroExtensions 就说明是）。
        /// 用来挡住"必须服务端权威"的功能：客户端直接改 ItemRoster 不会同步到服务端。
        /// </summary>
        public static bool CoopAvailable
        {
            get
            {
                try
                {
                    return GetIsPlayerHeroMethod() != null;
                }
                catch
                {
                    return false;
                }
            }
        }

        public static bool IsPlayerHero(Hero hero)
        {
            if (hero == null)
            {
                return false;
            }

            int now = Environment.TickCount;
            int expiry;
            if (HeroCacheExpiry.TryGetValue(hero, out expiry) && unchecked(now - expiry) < 0)
            {
                return HeroCache[hero];
            }

            bool result = Evaluate(hero);
            HeroCache[hero] = result;
            HeroCacheExpiry[hero] = unchecked(now + 500);
            return result;
        }

        private static bool Evaluate(Hero hero)
        {
            // 1) Coop 的玩家表（专用服务器上唯一可靠的口径）
            MethodInfo method = GetIsPlayerHeroMethod();
            if (method != null)
            {
                try
                {
                    object result = method.Invoke(null, new object[] { hero });
                    if (result is bool)
                    {
                        return (bool)result;
                    }
                }
                catch (Exception e)
                {
                    Exception inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                    if (!_invokeErrorLogged)
                    {
                        _invokeErrorLogged = true;
                        Log.Error("[player] Coop 的 IsPlayerHero 调用失败，退回单机口径（联机下会导致玩家队伍全被当成 AI）: " + inner);
                    }
                }
            }

            // 2) 单机：主角

            try
            {
                Hero main = Hero.MainHero;
                if (main != null && ReferenceEquals(main, hero))
                {
                    return true;
                }
            }
            catch
            {
                // 专用服务器上取 MainHero 可能抛 NRE
            }

            // 3) 单机兜底：玩家家族（只有主角家族才算）
            try
            {
                Clan playerClan = Clan.PlayerClan;
                if (playerClan != null && hero.Clan == playerClan)
                {
                    return true;
                }
            }
            catch
            {
                // 同上
            }

            return false;
        }

        public static bool IsPlayerParty(PartyBase party)
        {
            if (party == null)
            {
                return false;
            }

            Hero leader = null;
            try
            {
                leader = party.LeaderHero;
                if (leader == null)
                {
                    leader = party.Owner;
                }
            }
            catch
            {
                return false;
            }

            return IsPlayerHero(leader);
        }

        public static bool IsPlayerMobileParty(MobileParty party)
        {
            if (party == null)
            {
                return false;
            }
            return IsPlayerParty(party.Party);
        }

        private static MethodInfo GetIsPlayerHeroMethod()
        {
            if (_resolved)
            {
                return _isPlayerHeroMethod;
            }
            if (_resolveFailed)
            {
                return null;
            }

            try
            {
                Assembly asm = FindLoaded("GameInterface");
                if (asm == null)
                {
                    // Coop 还没加载完，下次再试
                    return null;
                }

                Type type = asm.GetType("GameInterface.Services.Heroes.Extensions.HeroExtensions", false);
                if (type == null)
                {
                    _resolveFailed = true;
                    Log.Warn("[player] 找不到 Coop 的 HeroExtensions（Coop 版本变了？），退回单机口径");
                    return null;
                }

                MethodInfo method = type.GetMethod("IsPlayerHero", BindingFlags.Public | BindingFlags.Static,
                    null, new[] { typeof(Hero) }, null);
                if (method == null)
                {
                    _resolveFailed = true;
                    Log.Warn("[player] HeroExtensions.IsPlayerHero(Hero) 签名对不上，退回单机口径");
                    return null;
                }

                _isPlayerHeroMethod = method;
                _resolved = true;
                Log.Info("[player] 已接上 Coop 的 HeroExtensions.IsPlayerHero");
                return method;
            }
            catch (Exception e)
            {
                _resolveFailed = true;
                Log.Warn("[player] 解析 Coop 玩家判定失败: " + e.Message);
                return null;
            }
        }

        private static Assembly FindLoaded(string simpleName)
        {
            try
            {
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length; i++)
                {
                    Assembly a = all[i];
                    if (a != null && string.Equals(a.GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase))
                    {
                        return a;
                    }
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }
    }
}
