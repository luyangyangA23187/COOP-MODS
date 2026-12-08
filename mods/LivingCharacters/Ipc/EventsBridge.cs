using System;
using System.Collections.Generic;

namespace LivingCharacters.Ipc
{
    /// <summary>Coop 网络回调在 Poller 线程，不能读游戏状态或 UI；请求与应答都必须排队，由主 DLL 游戏线程 Drain。</summary>
    public static class EventsBridge
    {
        private const int RequestCooldownMs = 10000;
        private const int SeedRequestCooldownMs = 2000;
        private const int SeedProtocolVersion = 1;

        private static readonly object Gate = new object();
        private static Action<string> _info;

        private static readonly List<object> PendingPeers = new List<object>();
        private static readonly List<string> PendingHeroIds = new List<string>();
        private static readonly List<object> PendingSeedPeers = new List<object>();
        private static bool _serverInstalled;

        private static readonly Dictionary<string, string[]> Cache =
            new Dictionary<string, string[]>(StringComparer.Ordinal);
        private static readonly Dictionary<string, int> RequestedAt =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly List<string> Dirty = new List<string>();
        private static PersonalitySeedResponse _seedCache;
        private static bool _seedDirty;
        private static int _seedRequestedAt;
        private static bool _clientInstalled;

        private static readonly List<CharacterActionBroadcast> PendingActions =
            new List<CharacterActionBroadcast>();


        public static bool StartServer(Action<string> info, Action<string> error)
        {
            _info = info;
            Transport.Configure(info, error);
            if (_serverInstalled)
            {
                return true;
            }
            bool events = Transport.Subscribe<HeroEventsRequest>(OnRequest, "server");
            bool seeds = Transport.Subscribe<PersonalitySeedRequest>(OnSeedRequest, "server");
            _serverInstalled = events && seeds;
            if (_serverInstalled && info != null)
            {
                info("[events] 服务端已订阅事件请求");
                info("[personality] 服务端已订阅世界种子请求");
            }
            return _serverInstalled;
        }

        private static void OnRequest(object peer, HeroEventsRequest request)
        {
            if (peer == null || request == null || string.IsNullOrEmpty(request.HeroId))
            {
                return;
            }
            lock (Gate)
            {
                PendingPeers.Add(peer);
                PendingHeroIds.Add(request.HeroId);
            }
        }

        private static void OnSeedRequest(object peer, PersonalitySeedRequest request)
        {
            if (peer == null || request == null || request.Protocol != SeedProtocolVersion)
            {
                return;
            }
            lock (Gate)
            {
                if (!PendingSeedPeers.Contains(peer))
                {
                    PendingSeedPeers.Add(peer);
                }
            }
        }

        public static int DrainSeedRequests(out object[] peers)
        {
            lock (Gate)
            {
                peers = PendingSeedPeers.ToArray();
                PendingSeedPeers.Clear();
                return peers.Length;
            }
        }

        public static int DrainRequests(out object[] peers, out string[] heroIds)
        {
            lock (Gate)
            {
                int count = PendingHeroIds.Count;
                peers = PendingPeers.ToArray();
                heroIds = PendingHeroIds.ToArray();
                PendingPeers.Clear();
                PendingHeroIds.Clear();
                return count;
            }
        }

        public static bool Respond(object peer, string heroId, string[] lines, int total)
        {
            return Transport.TrySendToPeer(peer, new HeroEventsResponse
            {
                HeroId = heroId,
                Lines = lines ?? new string[0],
                Total = total
            });
        }

        public static bool RespondSeed(object peer, int mode, string seed, int version)
        {
            return Transport.TrySendToPeer(peer, new PersonalitySeedResponse
            {
                Mode = mode,
                Seed = seed ?? string.Empty,
                Version = version
            });
        }

        public static bool BroadcastAction(string kind, string actorId, string targetId,
            string extraId, string placeId)
        {
            if (string.IsNullOrEmpty(kind))
            {
                return false;
            }
            return Transport.TrySendToAll(new CharacterActionBroadcast
            {
                Kind = kind,
                ActorId = actorId ?? string.Empty,
                TargetId = targetId ?? string.Empty,
                ExtraId = extraId ?? string.Empty,
                PlaceId = placeId ?? string.Empty
            });
        }


        public static bool StartClient(Action<string> info, Action<string> error)
        {
            _info = info;
            Transport.Configure(info, error);
            if (_clientInstalled)
            {
                return true;
            }
            bool events = Transport.Subscribe<HeroEventsResponse>(OnResponse, "client");
            bool seeds = Transport.Subscribe<PersonalitySeedResponse>(OnSeedResponse, "client");
            bool actions = Transport.Subscribe<CharacterActionBroadcast>(OnAction, "client");
            _clientInstalled = events && seeds && actions;
            if (_clientInstalled && info != null)
            {
                info("[events] 客户端已订阅事件应答");
                info("[personality] 客户端已订阅世界种子应答");
                info("[actions] 客户端已订阅性格行为播报");
            }
            return _clientInstalled;
        }

        private static void OnResponse(object peer, HeroEventsResponse response)
        {
            if (response == null || string.IsNullOrEmpty(response.HeroId))
            {
                return;
            }
            string[] lines = response.Lines ?? new string[0];
            lock (Gate)
            {
                Cache[response.HeroId] = lines;
                if (!Dirty.Contains(response.HeroId))
                {
                    Dirty.Add(response.HeroId);
                }
            }
            Action<string> info = _info;
            if (info != null)
            {
                info("[events] 收到 " + response.HeroId + " 的事件：" + lines.Length
                    + " 条（服务端共 " + response.Total + " 条）");
            }
        }

        private static void OnSeedResponse(object peer, PersonalitySeedResponse response)
        {
            if (response == null)
            {
                return;
            }
            lock (Gate)
            {
                _seedCache = new PersonalitySeedResponse
                {
                    Mode = response.Mode,
                    Seed = response.Seed ?? string.Empty,
                    Version = response.Version
                };
                _seedDirty = true;
            }
        }

        private static void OnAction(object peer, CharacterActionBroadcast action)
        {
            if (action == null || string.IsNullOrEmpty(action.Kind))
            {
                return;
            }
            lock (Gate)
            {
                // 复制纯数据，避免网络层复用消息实例；这里绝不查 Hero / Settlement 或碰 UI。
                PendingActions.Add(new CharacterActionBroadcast
                {
                    Kind = action.Kind,
                    ActorId = action.ActorId ?? string.Empty,
                    TargetId = action.TargetId ?? string.Empty,
                    ExtraId = action.ExtraId ?? string.Empty,
                    PlaceId = action.PlaceId ?? string.Empty
                });
            }
        }

        public static string[][] DrainActions()
        {
            lock (Gate)
            {
                string[][] rows = new string[PendingActions.Count][];
                for (int i = 0; i < PendingActions.Count; i++)
                {
                    CharacterActionBroadcast action = PendingActions[i];
                    rows[i] = new[]
                    {
                        action.Kind ?? string.Empty,
                        action.ActorId ?? string.Empty,
                        action.TargetId ?? string.Empty,
                        action.ExtraId ?? string.Empty,
                        action.PlaceId ?? string.Empty
                    };
                }
                PendingActions.Clear();
                return rows;
            }
        }

        public static bool RequestSeed()
        {
            int now = Environment.TickCount;
            lock (Gate)
            {
                if (unchecked(now - _seedRequestedAt) < SeedRequestCooldownMs)
                {
                    return false;
                }
                _seedRequestedAt = now;
            }
            return Transport.TrySendToServer(new PersonalitySeedRequest
            {
                Protocol = SeedProtocolVersion
            });
        }

        public static bool TryTakeSeed(out int mode, out string seed, out int version)
        {
            lock (Gate)
            {
                if (!_seedDirty || _seedCache == null)
                {
                    mode = 0;
                    seed = string.Empty;
                    version = 0;
                    return false;
                }
                mode = _seedCache.Mode;
                seed = _seedCache.Seed ?? string.Empty;
                version = _seedCache.Version;
                _seedDirty = false;
                return true;
            }
        }

        public static bool TryGet(string heroId, out string[] lines)
        {
            lines = null;
            if (string.IsNullOrEmpty(heroId))
            {
                return false;
            }
            lock (Gate)
            {
                return Cache.TryGetValue(heroId, out lines) && lines != null;
            }
        }

        public static bool Request(string heroId)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return false;
            }
            int now = Environment.TickCount;
            lock (Gate)
            {
                // 请求冷却只能看 RequestedAt，不能因有缓存而停发；否则首次应答后，后续新事件永不刷新。
                int last;
                if (RequestedAt.TryGetValue(heroId, out last) && unchecked(now - last) < RequestCooldownMs)
                {
                    return false;
                }
                RequestedAt[heroId] = now;
            }
            return Transport.TrySendToServer(new HeroEventsRequest { HeroId = heroId });
        }

        public static string[] DrainUpdatedHeroes()
        {
            lock (Gate)
            {
                if (Dirty.Count == 0)
                {
                    return new string[0];
                }
                string[] result = Dirty.ToArray();
                Dirty.Clear();
                return result;
            }
        }

        /// <summary>换服/重连必须退订并清队列；否则 broker 旧订阅会让同一消息处理两次。</summary>
        public static void ResetAll()
        {
            Transport.Reset();
            Reset();

            Action<string> info = _info;
            if (info != null)
            {
                info("[ipc] 会话重建：已退订全部消息，等待重新订阅");
            }
        }

        public static void Reset()
        {
            lock (Gate)
            {
                _serverInstalled = false;
                _clientInstalled = false;
                PendingPeers.Clear();
                PendingHeroIds.Clear();
                PendingSeedPeers.Clear();
                Cache.Clear();
                RequestedAt.Clear();
                Dirty.Clear();
                _seedCache = null;
                _seedDirty = false;
                _seedRequestedAt = 0;
                PendingActions.Clear();
            }
        }
    }
}
