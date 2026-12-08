using System;
using System.Collections.Generic;

namespace LivingCharacters.Ipc
{
    /// <summary>
    /// 主 DLL 通过反射调用的唯一入口（这个程序集只被动态加载，主 DLL 不静态引用它）。
    ///
    /// 服务端：<see cref="StartServer"/> 订阅请求，请求**先排队**，由主 DLL 在游戏线程里
    /// 用 `DrainRequests` 取走、用 MemoryStore 生成文本，再 `Respond` 回包
    /// （网络回调在 Coop 的 Poller 线程上，不能直接读游戏状态）。
    ///
    /// 客户端：<see cref="StartClient"/> 订阅应答，应答只写缓存 + 记脏；
    /// 主 DLL 在游戏线程里用 `DrainUpdatedHeroes` 取"哪些英雄的数据到了"，再 `TryGet` 拿内容。
    /// </summary>
    public static class EventsBridge
    {
        private const int RequestCooldownMs = 10000;
        private const int SeedRequestCooldownMs = 2000;
        private const int SeedProtocolVersion = 1;

        private static readonly object Gate = new object();
        private static Action<string> _info;

        // 服务端：待处理请求（peer + heroId）
        private static readonly List<object> PendingPeers = new List<object>();
        private static readonly List<string> PendingHeroIds = new List<string>();
        private static readonly List<object> PendingSeedPeers = new List<object>();
        private static bool _serverInstalled;

        // 客户端：缓存 + 脏列表
        private static readonly Dictionary<string, string[]> Cache =
            new Dictionary<string, string[]>(StringComparer.Ordinal);
        private static readonly Dictionary<string, int> RequestedAt =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly List<string> Dirty = new List<string>();
        private static PersonalitySeedResponse _seedCache;
        private static bool _seedDirty;
        private static int _seedRequestedAt;
        private static bool _clientInstalled;

        // 客户端：网络回调只缓存行为；主 DLL 下一帧 Drain 后在游戏线程查名字、拼文案、播消息。
        private static readonly List<CharacterActionBroadcast> PendingActions =
            new List<CharacterActionBroadcast>();

        // ---- 服务端 ----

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

        /// <summary>游戏线程：取走待处理的世界种子请求（按 peer 去重）。</summary>
        public static int DrainSeedRequests(out object[] peers)
        {
            lock (Gate)
            {
                peers = PendingSeedPeers.ToArray();
                PendingSeedPeers.Clear();
                return peers.Length;
            }
        }

        /// <summary>游戏线程：取走待处理的请求。返回条数。</summary>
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

        /// <summary>服务端游戏线程：向全服广播已经发生的行为；0 个客户端时由 Coop 安全丢弃。</summary>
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

        // ---- 客户端 ----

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
                // 网络回调只写纯数据；主 DLL 下一帧在游戏线程里应用并刷新 UI。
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

        /// <summary>
        /// 游戏线程：取走行为队列。主 DLL 不引用本程序集，所以用五行 string[] 传值而不是暴露消息类型。
        /// </summary>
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

        /// <summary>客户端每 2 秒可请求一次，直到主 DLL 接受快照；丢包不需要重启。</summary>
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

        /// <summary>游戏线程：取走最新种子快照。无效载荷也交给主状态机明确拒绝并继续重试。</summary>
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
                // 2026-11-27 评审修正（P1-3）：原来这里先判 `Cache.ContainsKey(heroId)` 并有缓存就
                // `return false`，于是每个英雄第一次打开百科拿到数据后，此后再也不发请求——
                // 之后发生的掠村 / 处决 / 第三方介入永远不会出现在这个英雄的「近期事件」里，
                // 直到重启客户端。README 写的「每英雄 10 秒一次」其实只对没缓存过的英雄生效。
                // 现在只按 RequestedAt 做冷却；旧数据由新应答覆盖（`OnResponse` 会置脏触发重绘）。
                int last;
                if (RequestedAt.TryGetValue(heroId, out last) && unchecked(now - last) < RequestCooldownMs)
                {
                    return false;
                }
                RequestedAt[heroId] = now;
            }
            return Transport.TrySendToServer(new HeroEventsRequest { HeroId = heroId });
        }

        /// <summary>游戏线程：取走"数据到了"的英雄 id（取完即清空）。</summary>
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

        /// <summary>
        /// 会话重建（换服 / 重连）时由主 DLL 调：卫星全体退订 → 清队列与缓存 → 允许重新订阅。
        /// 原来没有这个入口，旧订阅一直留在 broker 里，重连后同一条消息会被处理两次。
        /// </summary>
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

        /// <summary>只清本 Bridge 的状态（订阅标记 + 队列 + 缓存）。</summary>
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
