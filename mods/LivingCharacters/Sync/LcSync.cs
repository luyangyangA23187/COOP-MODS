using System;
using System.Collections.Generic;
using CoopBridge.Sync;

namespace LivingCharacters
{
    /// <summary>
    /// LC 的跨端通道：百科事件与性格种子走 SyncKernel 的 C 车道（回执带负载），
    /// 行为播报走 D 车道（服务端整份广播、客户端按序号只应用新行）。
    /// 服务端在游戏线程处理请求；客户端的回执与文档也在游戏线程应用。
    /// </summary>
    internal static class LcSync
    {
        private const string Tag = "livingCharacters";
        private const string EventsKind = "lc.events.get";
        private const string SeedKind = "lc.seed.get";
        private const string ActionDoc = "lc.action";

        private const int MaxRows = 20;
        private const int MaxActions = 32;
        private const int RequestCooldownMs = 10000;
        private const int SeedCooldownMs = 2000;

        private static bool _serverInstalled;
        private static bool _clientInstalled;

        private static readonly Dictionary<string, string[]> Cache =
            new Dictionary<string, string[]>(StringComparer.Ordinal);

        private static readonly List<string> Dirty = new List<string>();
        private static readonly Dictionary<string, int> RequestedAt = new Dictionary<string, int>(StringComparer.Ordinal);

        private static bool _seedRequested;
        private static int _seedRequestAt;
        private static bool _seedChanged;

        private static readonly List<string[]> Actions = new List<string[]>();
        private static int _lastActionSeq = -1;

        /// <summary>服务端播报队列：文档是整份广播，带序号让客户端只应用新行。</summary>
        private static readonly List<string[]> Outbox = new List<string[]>();

        private static int _nextSeq;

        public static bool TryInstallServer()
        {
            if (!Env.IsServer)
            {
                return false;
            }
            try
            {
                SyncKernel.Init(Tag);
                if (!_serverInstalled)
                {
                    SyncKernel.On(EventsKind, OnEventsRequest);
                    SyncKernel.On(SeedKind, OnSeedRequest);
                    _serverInstalled = true;
                }
                return SyncKernel.Available;
            }
            catch (Exception e)
            {
                Log.Error("[sync] LC 服务端通道安装失败", e);
                return false;
            }
        }

        public static void TickServer()
        {
            TryInstallServer();
            SyncKernel.Tick();
        }

        public static bool TryInstallClient()
        {
            if (Env.IsServer)
            {
                return false;
            }
            try
            {
                SyncKernel.Init(Tag);
                if (!_clientInstalled)
                {
                    SyncKernel.OnDoc(ActionDoc, OnActionDoc);
                    _clientInstalled = true;
                }
                return SyncKernel.Available;
            }
            catch (Exception e)
            {
                Log.Error("[sync] LC 客户端通道安装失败", e);
                return false;
            }
        }

        /// <summary>返回值表示性格种子是否刚刚发生变化（SubModule 用它刷新百科分区）。</summary>
        public static bool TickClient()
        {
            if (!_clientInstalled)
            {
                TryInstallClient();
            }
            SyncKernel.Tick();

            bool changed = _seedChanged;
            _seedChanged = false;

            if (!PersonalityState.Ready)
            {
                RequestSeed();
            }

            DrainActions();
            return changed;
        }

        public static void Request(string heroId)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return;
            }

            int now = Environment.TickCount;
            int last;
            if (RequestedAt.TryGetValue(heroId, out last))
            {
                int age = unchecked(now - last);
                if (age >= 0 && age < RequestCooldownMs)
                {
                    return;
                }
            }

            RequestedAt[heroId] = now;
            string id = heroId;
            bool sent = SyncKernel.SendEx(EventsKind, null,
                writer => writer.Add(id),
                (ok, reason, body) => OnEventsResponse(id, ok, body));
            if (!sent)
            {
                // 通道还没就绪：立刻允许下一次重试，别让 10 秒节流把首个百科页卡住。
                RequestedAt.Remove(heroId);
            }
        }

        public static bool TryGet(string heroId, out string[] lines)
        {
            lines = null;
            if (string.IsNullOrEmpty(heroId))
            {
                return false;
            }
            return Cache.TryGetValue(heroId, out lines) && lines != null && lines.Length > 0;
        }

        public static string[] DrainUpdatedHeroes()
        {
            if (Dirty.Count == 0)
            {
                return null;
            }
            string[] heroes = Dirty.ToArray();
            Dirty.Clear();
            return heroes;
        }

        /// <summary>服务端：把一次 AI 行为放进播报队列并整份广播（队列溢出丢最旧的，只影响表现层）。</summary>
        public static void BroadcastAction(string kind, string actorId, string targetId, string extraId, string placeId)
        {
            if (!Env.IsServer || string.IsNullOrEmpty(kind) || string.IsNullOrEmpty(actorId))
            {
                return;
            }
            try
            {
                Outbox.Add(new[]
                {
                    kind,
                    actorId ?? string.Empty,
                    targetId ?? string.Empty,
                    extraId ?? string.Empty,
                    placeId ?? string.Empty
                });
                if (Outbox.Count > MaxActions)
                {
                    Outbox.RemoveAt(0);
                }

                _nextSeq++;
                int start = _nextSeq - Outbox.Count;
                List<string[]> snapshot = new List<string[]>(Outbox);
                SyncKernel.Publish(ActionDoc, writer =>
                {
                    writer.Add(start);
                    writer.Add(snapshot.Count);
                    for (int i = 0; i < snapshot.Count; i++)
                    {
                        string[] row = snapshot[i];
                        for (int f = 0; f < row.Length; f++)
                        {
                            writer.Add(row[f]);
                        }
                    }
                });
            }
            catch (Exception e)
            {
                // 播报是表现层，通道问题不能打断已经发生的 AI 行为。
                Log.Warn("[actions] 播报 " + kind + " 失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        public static void ResetSession()
        {
            Cache.Clear();
            Dirty.Clear();
            RequestedAt.Clear();
            Actions.Clear();
            // 序号是跨会话静态量：服务端进程重启后 _nextSeq 从 0 起，客户端若还留着上局的大值，
            // 会把新播报全部过滤掉（seq <= _lastActionSeq）。
            _lastActionSeq = -1;
            _nextSeq = 0;
            Outbox.Clear();
            _seedRequested = false;
            _seedRequestAt = 0;
            _seedChanged = false;
        }

        private static void OnEventsRequest(SyncRequest request)
        {
            string heroId = request.Body == null ? null : request.Body.Str();
            if (string.IsNullOrEmpty(heroId))
            {
                request.Reply(false, "heroId 缺失");
                return;
            }

            int total;
            string[] lines;
            try
            {
                lines = HeroEventsLines.BuildLines(heroId, MaxRows, out total);
            }
            catch (Exception e)
            {
                request.Reply(false, "取事件失败：" + e.GetType().Name);
                Log.Warn("[sync] 取事件失败 " + heroId + "：" + e.Message);
                return;
            }

            if (lines == null)
            {
                lines = new string[0];
            }
            request.Reply(true, null, writer =>
            {
                writer.Add(total);
                writer.AddList(lines);
            });
        }

        private static void OnEventsResponse(string heroId, bool ok, SyncReader body)
        {
            if (!ok || body == null)
            {
                RequestedAt.Remove(heroId);
                return;
            }
            int total = body.Int();
            List<string> lines = body.StrList();
            if (lines == null)
            {
                return;
            }

            Cache[heroId] = lines.ToArray();
            if (!Dirty.Contains(heroId))
            {
                Dirty.Add(heroId);
            }
            if (Config.Current.DebugLog)
            {
                Log.Info("[sync] 事件到达 " + heroId + " total=" + total + " rows=" + lines.Count);
            }
        }

        private static void OnSeedRequest(SyncRequest request)
        {
            int mode;
            string seed;
            int version;
            if (!PersonalityState.Ready || !PersonalityState.TrySnapshot(out mode, out seed, out version))
            {
                request.Reply(false, "世界种子尚未就绪");
                return;
            }

            request.Reply(true, null, writer =>
            {
                writer.Add(mode);
                writer.Add(seed ?? string.Empty);
                writer.Add(version);
            });
        }

        private static void RequestSeed()
        {
            int now = Environment.TickCount;
            if (_seedRequested)
            {
                int age = unchecked(now - _seedRequestAt);
                if (age >= 0 && age < SeedCooldownMs)
                {
                    return;
                }
            }
            _seedRequested = true;
            _seedRequestAt = now;
            bool sent = SyncKernel.SendEx(SeedKind, null, null, OnSeedResponse);
            if (!sent)
            {
                _seedRequested = false;
            }
        }

        private static void OnSeedResponse(bool ok, string reason, SyncReader body)
        {
            if (!ok || body == null)
            {
                _seedRequested = false;
                return;
            }

            int mode = body.Int();
            string seed = body.Str();
            int version = body.Int();
            _seedChanged = PersonalityState.ApplyClient(mode, seed, version);
        }

        private static SyncDocResult OnActionDoc(SyncDoc doc)
        {
            try
            {
                SyncReader reader = doc.Body;
                if (reader == null)
                {
                    return SyncDocResult.Rejected;
                }

                int start = reader.Int();
                int count = reader.Int();
                if (count < 0 || count > MaxActions)
                {
                    return SyncDocResult.Rejected;
                }

                for (int i = 0; i < count; i++)
                {
                    string[] row =
                    {
                        reader.Str(), reader.Str(), reader.Str(), reader.Str(), reader.Str()
                    };
                    int seq = start + i;
                    if (seq <= _lastActionSeq)
                    {
                        continue;
                    }
                    _lastActionSeq = seq;
                    if (Actions.Count >= MaxActions)
                    {
                        Actions.RemoveAt(0);
                    }
                    Actions.Add(row);
                }
                return SyncDocResult.Applied;
            }
            catch (Exception e)
            {
                Log.Warn("[actions] 文档解析失败：" + e.GetType().Name + ": " + e.Message);
                return SyncDocResult.Deferred;
            }
        }

        private static void DrainActions()
        {
            if (Actions.Count == 0)
            {
                return;
            }
            string[][] rows = Actions.ToArray();
            Actions.Clear();
            for (int i = 0; i < rows.Length; i++)
            {
                string[] row = rows[i];
                if (row == null || row.Length != 5)
                {
                    continue;
                }
                try
                {
                    ClientNotifierBehavior.EnqueueServerAction(row[0], row[1], row[2], row[3], row[4]);
                }
                catch (Exception e)
                {
                    Log.Warn("[actions] 入队失败：" + e.GetType().Name + ": " + e.Message);
                }
            }
        }
    }
}
