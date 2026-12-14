using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace CoopFamily
{
    /// <summary>专用服务器的 Hero.MainHero 只代表一个玩家，必须查 Coop IPlayerManager；反射是为避免重复加载 GameInterface.dll。</summary>
    internal static class CoopPlayerBridge
    {
        private static object _playerManager;
        private static MethodInfo _tryGetPlayerForHero;
        private static PropertyInfo _playersProperty;
        private static FieldInfo _heroIdField;
        private static HashSet<string> _savePlayerHeroIds;
        private static DateTime _saveIdsStamp;

        private static List<Hero> _heroCache;
        private static string _heroCacheSignature;
        private static DateTime _heroCacheTime;
        private static DateTime _resolveBlockedUntil;
        private static bool _resolveFailLogged;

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

            if (_tryGetPlayerForHero != null)
            {
                try
                {
                    object[] args = new object[] { hero, null };
                    if ((bool)_tryGetPlayerForHero.Invoke(_playerManager, args))
                    {
                        // 玩家表有结论就采信，不往存档 json 兜底：过期的 json 会把非玩家英雄认成玩家。
                        isPlayer = args[1] != null;
                        return true;
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("[players] TryGetPlayer(Hero) failed: " + e.GetType().Name + ": " + e.Message);
                }
            }

            // 存档 HeroId 带 "Hero_" 前缀，Hero.StringId 不带。
            List<string> ids;
            if (TryGetPlayerHeroIds(out ids) && ids != null && ids.Count > 0)
            {
                string heroKey = NormalizeId(hero.StringId);
                isPlayer = ContainsId(ids, heroKey);
                return true;
            }

            return false;
        }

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

        private static HashSet<string> SavePlayerHeroIds()
        {
            try
            {
                string coopData = Paths.DataRoot;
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
            _resolveBlockedUntil = DateTime.MinValue;
            _resolveFailLogged = false;
        }

        private static bool EnsureResolved()
        {
            // 只有真的拿到 IPlayerManager 才算解析成功：GameInterface 未加载时就置成功，会让整个进程周期退回 MainHero 判定。
            if (_playerManager != null && _tryGetPlayerForHero != null)
            {
                return true;
            }

            if (DateTime.UtcNow < _resolveBlockedUntil)
            {
                return false;
            }

            _playerManager = null;
            _tryGetPlayerForHero = null;

            try
            {
                if (CoopReflect.FindAssembly("GameInterface") == null)
                {
                    return false;
                }

                Type containerType = CoopReflect.FindType("GameInterface.ContainerProvider", "GameInterface");
                Type ifaceType = CoopReflect.FindType("GameInterface.Services.Players.IPlayerManager", "GameInterface");
                if (containerType == null || ifaceType == null)
                {
                    return BlockResolve("ContainerProvider/IPlayerManager not found");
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
                    return BlockResolve("ContainerProvider.TryResolve<T> not found");
                }

                object[] resolveArgs = new object[] { null };
                bool ok = (bool)tryResolve.MakeGenericMethod(ifaceType).Invoke(null, resolveArgs);
                if (!ok || resolveArgs[0] == null)
                {
                    return BlockResolve("IPlayerManager not resolvable yet");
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

        // 解析失败后 10 秒内不再重试，避免每英雄每帧反射 + 刷日志。
        private static bool BlockResolve(string reason)
        {
            _resolveBlockedUntil = DateTime.UtcNow.AddSeconds(10);
            if (!_resolveFailLogged)
            {
                _resolveFailLogged = true;
                Log.Info("[players] " + reason + "（10 秒内不再重试，本条只记一次）");
            }

            return false;
        }
    }
}
