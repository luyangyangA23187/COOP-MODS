#if NET6_0_OR_GREATER || NETSTANDARD2_0
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace CoopFamily
{
    /// <summary>
    /// 判断"这个英雄是不是某个玩家控制的角色"。
    ///
    /// 不能只看 Hero.MainHero：专用服务器上 MainHero 只会指向其中一个玩家
    /// （实测 伦敦战役 存档里 MainHero 是玩家 A，而千早爱音是玩家 B 的英雄）。
    /// 所以这里向 Coop 自己的 IPlayerManager 查询，只要英雄属于任一玩家就算玩家英雄。
    ///
    /// 全部走反射：本模组不引用 GameInterface.dll（避免程序集重复加载）。
    /// </summary>
    internal static class CoopPlayerBridge
    {
        private static object _playerManager;
        private static MethodInfo _tryGetPlayerForHero;
        private static PropertyInfo _playersProperty;
        private static FieldInfo _heroIdField;
        private static HashSet<string> _savePlayerHeroIds;
        private static DateTime _saveIdsStamp;

        // 「玩家英雄」列表缓存（IsPlayerClan / 怀孕概率会每天调用几百次）
        private static List<Hero> _heroCache;
        private static string _heroCacheSignature;
        private static DateTime _heroCacheTime;

        /// <summary>Coop 不在或还没加载时返回 false，调用方退回旧判定。</summary>
        public static bool TryIsPlayerHero(Hero hero, out bool isPlayer)
        {
            isPlayer = false;
            if (hero == null)
            {
                return false;
            }
            if (!EnsureResolved() || _playerManager == null)
            {
                return false;
            }

            // 1) Coop 的正式接口（依赖"在线玩家控制表"）
            if (_tryGetPlayerForHero != null)
            {
                try
                {
                    object[] args = new object[] { hero, null };
                    if ((bool)_tryGetPlayerForHero.Invoke(_playerManager, args))
                    {
                        // 玩家表给出了结论就采信，不再往存档 json 兜底——
                        // 否则一份过期的 json 会把根本不是玩家的英雄认成玩家。
                        isPlayer = args[1] != null;
                        return true;
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("[players] TryGetPlayer(Hero) failed: " + e.GetType().Name + ": " + e.Message);
                }
            }

            // 2) 直接比对玩家表里的 HeroId（存档里写 "Hero_Player2863"，Hero.StringId 是 "Player2863"）
            List<string> ids;
            if (TryGetPlayerHeroIds(out ids) && ids != null && ids.Count > 0)
            {
                string heroKey = NormalizeId(hero.StringId);
                isPlayer = ContainsId(ids, heroKey);
                return true;
            }

            return false;
        }

        /// <summary>
        /// 列出"当前属于玩家的英雄"。玩家表优先，离线时退回存档 json 里的 HeroId。
        /// 结果按 id 集合缓存 60 秒——它会被 IsPlayerClan / 怀孕概率这类每天跑几百次的地方调用。
        /// </summary>
        public static bool TryGetPlayerHeroes(out List<Hero> heroes)
        {
            heroes = null;

            List<string> ids;
            if (!TryGetPlayerHeroIds(out ids) || ids == null || ids.Count == 0)
            {
                return false;
            }

            string signature = string.Join("|", ids.ToArray());
            if (_heroCache != null && _heroCacheSignature == signature
                && (DateTime.UtcNow - _heroCacheTime).TotalSeconds < 60)
            {
                heroes = _heroCache;
                return true;
            }

            List<Hero> resolved = new List<Hero>();
            try
            {
                MBReadOnlyList<Hero> all = Hero.AllAliveHeroes;
                for (int i = 0; i < all.Count; i++)
                {
                    Hero hero = all[i];
                    if (hero == null || !hero.IsAlive)
                    {
                        continue;
                    }
                    if (ContainsId(ids, NormalizeId(hero.StringId)))
                    {
                        resolved.Add(hero);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("[players] player hero scan failed: " + e.GetType().Name + ": " + e.Message);
            }

            _heroCache = resolved;
            _heroCacheSignature = signature;
            _heroCacheTime = DateTime.UtcNow;
            heroes = resolved;
            return true;
        }

        /// <summary>
        /// 玩家英雄的 id 列表（已归一化）。
        /// 玩家表非空时**不再**退回存档 json：只要有人在线，玩家表就是权威的，
        /// 退回 json 会把上一份存档里的玩家当成"现在还是玩家"。
        /// </summary>
        private static bool TryGetPlayerHeroIds(out List<string> ids)
        {
            ids = null;

            if (!EnsureResolved() || _playerManager == null)
            {
                return false;
            }

            List<string> fromTable = null;
            if (_playersProperty != null)
            {
                try
                {
                    System.Collections.IEnumerable players = _playersProperty.GetValue(_playerManager, null) as System.Collections.IEnumerable;
                    if (players != null)
                    {
                        fromTable = new List<string>();
                        foreach (object player in players)
                        {
                            if (player == null)
                            {
                                continue;
                            }
                            if (_heroIdField == null)
                            {
                                _heroIdField = player.GetType().GetField("HeroId");
                            }
                            if (_heroIdField == null)
                            {
                                break;
                            }
                            string playerHeroId = _heroIdField.GetValue(player) as string;
                            if (!string.IsNullOrEmpty(playerHeroId))
                            {
                                fromTable.Add(NormalizeId(playerHeroId));
                            }
                        }
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("[players] player list scan failed: " + e.GetType().Name + ": " + e.Message);
                }
            }

            if (fromTable != null && fromTable.Count > 0)
            {
                ids = fromTable;
                return true;
            }

            // 3) 离线兜底：专用服务器没人连时玩家表是空的，
            //    存档目录里的 <saveName>.json 记录了每个玩家的 HeroId。
            HashSet<string> saveIds = SavePlayerHeroIds();
            if (saveIds != null && saveIds.Count > 0)
            {
                ids = new List<string>(saveIds);
                return true;
            }

            return false;
        }

        private static bool ContainsId(List<string> ids, string key)
        {
            if (ids == null || string.IsNullOrEmpty(key))
            {
                return false;
            }
            for (int i = 0; i < ids.Count; i++)
            {
                if (string.Equals(ids[i], key, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 离线兜底：专用服务器没人连时 Coop 的玩家表是空的（实测 players=0），
        /// 但存档目录里的 &lt;saveName&gt;.json 记录了每个玩家的 HeroId，
        /// 直接读它就能知道哪些英雄属于玩家。
        /// </summary>
        private static HashSet<string> SavePlayerHeroIds()
        {
            try
            {
                string coopData = CoopConfig.ResolveCoopDataDir();
                if (string.IsNullOrEmpty(coopData))
                {
                    return null;
                }

                string cfg = Path.Combine(coopData, "DedicatedServer", "server-config.json");
                if (!File.Exists(cfg))
                {
                    return null;
                }

                Match m = Regex.Match(File.ReadAllText(cfg), "\"saveName\"\\s*:\\s*\"([^\"]+)\"");
                if (!m.Success)
                {
                    return null;
                }

                string json = Path.Combine(coopData, "DedicatedServer", "Game Saves", m.Groups[1].Value + ".json");
                if (!File.Exists(json))
                {
                    return null;
                }

                DateTime stamp = File.GetLastWriteTimeUtc(json);
                if (_savePlayerHeroIds != null && stamp == _saveIdsStamp)
                {
                    return _savePlayerHeroIds;
                }

                HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Match hero in Regex.Matches(File.ReadAllText(json), "\"HeroId\"\\s*:\\s*\"([^\"]+)\""))
                {
                    ids.Add(NormalizeId(hero.Groups[1].Value));
                }

                _savePlayerHeroIds = ids;
                _saveIdsStamp = stamp;
                Log.Info("[players] offline fallback: " + ids.Count + " player hero ids from " + json);
                return ids;
            }
            catch (Exception e)
            {
                Log.Warn("[players] save json scan failed: " + e.GetType().Name + ": " + e.Message);
                return null;
            }
        }

        private static string NormalizeId(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return id;
            }
            return id.StartsWith("Hero_", StringComparison.OrdinalIgnoreCase) ? id.Substring(5) : id;
        }

        /// <summary>诊断用：玩家表里现在有哪些 HeroId。</summary>
        public static string Describe()
        {
            if (!EnsureResolved() || _playersProperty == null)
            {
                return "<unresolved>";
            }
            try
            {
                System.Collections.IEnumerable players = _playersProperty.GetValue(_playerManager, null) as System.Collections.IEnumerable;
                if (players == null)
                {
                    return "<null>";
                }
                System.Collections.Generic.List<string> ids = new System.Collections.Generic.List<string>();
                foreach (object player in players)
                {
                    if (player == null)
                    {
                        continue;
                    }
                    if (_heroIdField == null)
                    {
                        _heroIdField = player.GetType().GetField("HeroId");
                    }
                    ids.Add(_heroIdField == null ? "?" : (_heroIdField.GetValue(player) as string));
                }
                return ids.Count + " [" + string.Join(", ", ids.ToArray()) + "]";
            }
            catch (Exception e)
            {
                return "<err:" + e.GetType().Name + ">";
            }
        }

        public static void Reset()
        {
            _playerManager = null;
            _tryGetPlayerForHero = null;
            _heroCache = null;
            _heroCacheSignature = null;
        }

        private static bool EnsureResolved()
        {
            // 只有"真的拿到 IPlayerManager"才算解析成功。
            // 早先的写法在 GameInterface 还没加载时就把 _resolved 置 true，
            // 结果整个进程周期都退回旧判定（MainHero）——伦敦战役里就踩到了。
            if (_playerManager != null && _tryGetPlayerForHero != null)
            {
                return true;
            }

            _playerManager = null;
            _tryGetPlayerForHero = null;

            try
            {
                Assembly gameInterface = HarmonyBridge.FindLoaded("GameInterface");
                if (gameInterface == null)
                {
                    return false;
                }

                Type containerType = gameInterface.GetType("GameInterface.ContainerProvider", false);
                Type ifaceType = gameInterface.GetType("GameInterface.Services.Players.IPlayerManager", false);
                if (containerType == null || ifaceType == null)
                {
                    Log.Info("[players] ContainerProvider/IPlayerManager not found");
                    return false;
                }

                MethodInfo tryResolve = null;
                foreach (MethodInfo m in containerType.GetMethods(BindingFlags.Public | BindingFlags.Static))
                {
                    if (m.Name == "TryResolve" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)
                    {
                        tryResolve = m;
                        break;
                    }
                }

                if (tryResolve == null)
                {
                    Log.Info("[players] ContainerProvider.TryResolve<T> not found");
                    return false;
                }

                object[] resolveArgs = new object[] { null };
                bool ok = (bool)tryResolve.MakeGenericMethod(ifaceType).Invoke(null, resolveArgs);
                if (!ok || resolveArgs[0] == null)
                {
                    Log.Info("[players] IPlayerManager not resolvable yet");
                    return false;
                }

                _playerManager = resolveArgs[0];

                _playersProperty = ifaceType.GetProperty("Players");

                foreach (MethodInfo m in ifaceType.GetMethods())
                {
                    if (m.Name != "TryGetPlayer")
                    {
                        continue;
                    }
                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length == 2 && ps[0].ParameterType == typeof(Hero))
                    {
                        _tryGetPlayerForHero = m;
                        break;
                    }
                }

                Log.Info("[players] IPlayerManager resolved, TryGetPlayer(Hero)=" + (_tryGetPlayerForHero != null));
                return _playerManager != null;
            }
            catch (Exception e)
            {
                Log.Warn("[players] resolve failed: " + e.GetType().Name + ": " + e.Message);
                return false;
            }
        }
    }
}
#endif
