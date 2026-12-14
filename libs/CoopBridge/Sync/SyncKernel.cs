using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using TaleWorlds.CampaignSystem;

namespace CoopBridge.Sync
{
    /// <summary>游戏线程调用；必须通过 <see cref="SyncRequest.Reply"/> 回执。</summary>
    internal delegate void SyncCommandHandler(SyncRequest request);

    internal enum SyncDocResult
    {
        Applied,
        Deferred,
        Rejected,
    }

    /// <summary>Deferred 必须保留最新文档并限频重试；Rejected 是永久拒绝。</summary>
    internal delegate SyncDocResult SyncDocHandler(SyncDoc doc);

    internal delegate void SyncReplyHandler(bool ok, string reason);

    /// <summary>带回执负载的版本：body 已解析好，ok=false 或没有负载时为 null。</summary>
    internal delegate void SyncReplyHandlerEx(bool ok, string reason, SyncReader body);

    /// <summary>字段已在 Poller 线程拆好，业务侧只能在游戏线程只读访问。</summary>
    internal sealed class SyncRequest
    {
        public string Kind;
        public string RequestId;
        public int Epoch;

        /// <summary>服务端解析出的请求者英雄 id（客户端发的值只作提示，被服务端覆盖）。</summary>
        public string Actor;

        public string Target;
        public SyncReader Body;
        public object Peer;

        private Action<bool, string, Action<SyncWriter>> _reply;

        internal bool Replied { get; private set; }

        internal void Bind(Action<bool, string, Action<SyncWriter>> reply)
        {
            _reply = reply;
        }

        /// <summary>回执：ok=false 时 reason 会原样显示给玩家。</summary>
        public void Reply(bool ok, string reason = null, Action<SyncWriter> fill = null)
        {
            Replied = true;
            Action<bool, string, Action<SyncWriter>> reply = _reply;
            if (reply != null)
            {
                reply(ok, reason, fill);
            }
        }
    }

    internal sealed class SyncDoc
    {
        public string Key;
        public int Rev;
        public string Actor;
        public SyncReader Body;
        // 原始载荷用于 Deferred 重试时重建 Reader，避免沿用上一次的游标。
        public string Payload;
    }

    /// <summary>
    /// 业务回调只在游戏线程（Tick）执行，网络线程只拆包入队。
    /// 线上 Kind 以模组标签隔离，各模组的 hello / resync / doc / 命令与回执互不派发。
    /// </summary>
    internal static class SyncKernel
    {
        private const string HelloKind = "sync.hello";
        private const string ResyncKind = "sync.resync";
        private const string DocKind = "sync.doc";

        private const int ReplyTimeoutSeconds = 30;
        private const int DedupMinutes = 10;
        private static readonly TimeSpan DocRetryInterval = TimeSpan.FromSeconds(1);

        private static readonly object Gate = new object();

        private static string _tag = "sync";
        private static bool _inited;
        private static bool _registered;
        private static bool _subscribeWarned;
        private static bool _subscribed;

        private static Type _envelope;
        private static FieldInfo _fKind;
        private static FieldInfo _fRequestId;
        private static FieldInfo _fEpoch;
        private static FieldInfo _fActor;
        private static FieldInfo _fTarget;
        private static FieldInfo _fRev;
        private static FieldInfo _fDocKey;
        private static FieldInfo _fPayload;
        private static FieldInfo _fOk;
        private static FieldInfo _fReason;

        private static readonly Dictionary<string, SyncCommandHandler> Handlers =
            new Dictionary<string, SyncCommandHandler>(StringComparer.Ordinal);

        private static readonly Dictionary<string, SyncDocHandler> Docs =
            new Dictionary<string, SyncDocHandler>(StringComparer.Ordinal);

        private static readonly Dictionary<string, int> Revs = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> DocPayloads = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, int> Holds = new Dictionary<string, int>(StringComparer.Ordinal);
        // Hold 与 Deferred 共用的最新未终结文档；Revs 只记录 Applied/Rejected 的版本。
        private static readonly Dictionary<string, SyncDoc> Parked = new Dictionary<string, SyncDoc>(StringComparer.Ordinal);
        private static readonly Dictionary<string, DateTime> DeferredRetries =
            new Dictionary<string, DateTime>(StringComparer.Ordinal);

        private sealed class Pending
        {
            public string RequestId;
            public string Kind;
            public DateTime Deadline;
            public SyncReplyHandler Callback;
            public SyncReplyHandlerEx CallbackEx;
        }

        private sealed class CachedReply
        {
            public bool Ok;
            public string Reason;
            public string Payload;
            public string Kind;
            public DateTime At;
        }

        private sealed class Incoming
        {
            public string Kind;
            public string RequestId;
            public int Epoch;
            public string Actor;
            public string Target;
            public int Rev;
            public string DocKey;
            public string Payload;
            public bool Ok;
            public string Reason;
            public object Peer;
        }

        private static readonly List<Pending> Pendings = new List<Pending>();
        private static readonly List<Incoming> Inbox = new List<Incoming>();
        private static readonly Dictionary<string, CachedReply> Seen = new Dictionary<string, CachedReply>(StringComparer.Ordinal);

        private static int _epoch;
        private static bool _gotHello;
        private static bool _needsResync;
        private static DateTime _nextHeartbeat;
        private static DateTime _lastSubscribeTry;
        private static MethodInfo _tryGetSenderHero;
        private static bool _tryGetSenderHeroProbed;
        private static MethodInfo _tryGetPlayer;
        private static bool _tryGetPlayerProbed;
        private static bool _resolveWarned;
        private static bool _heroIdWarned;
        private static bool _peerMissWarned;

        public static string LastError { get; private set; }

        public static int Epoch
        {
            get { return _epoch; }
        }

        public static bool IsServer
        {
            get { return Env.IsServer; }
        }

        public static bool Available
        {
            get { return EnvelopeType() != null && Msg.Available; }
        }

        public static string LocalActor
        {
            get
            {
                if (Env.IsServer)
                {
                    return null;
                }

                try
                {
                    Hero hero = Hero.MainHero;
                    return hero == null ? null : hero.StringId;
                }
                catch
                {
                    return null;
                }
            }
        }

        /// <summary>订阅成功前 Available=false，业务必须等待；可在每个 Tick 重复调用。</summary>
        public static void Init(string tag)
        {
            if (!string.IsNullOrEmpty(tag))
            {
                _tag = tag;
            }

            if (_inited)
            {
                EnsureSubscribed();
                return;
            }

            _inited = true;
            if (!_registered)
            {
                _registered = true;
                Session.OnReset("sync", () => ResetSession("session-reset"));
            }

            if (Env.IsServer && _epoch == 0)
            {
                _epoch = NewEpoch();
                Log.Info("[sync] 服务端会话代际 epoch=" + _epoch + " (" + _tag + ")");
            }

            EnsureSubscribed();
        }

        public static void On(string kind, SyncCommandHandler handler)
        {
            if (string.IsNullOrEmpty(kind) || handler == null)
            {
                return;
            }

            if (Handlers.ContainsKey(kind))
            {
                Log.Warn("[sync] 命令 " + kind + " 重复注册，后者覆盖前者（" + _tag + "）");
            }

            Handlers[kind] = handler;
        }

        public static void OnDoc(string docKey, SyncDocHandler apply)
        {
            if (string.IsNullOrEmpty(docKey))
            {
                return;
            }

            Docs[docKey] = apply;
        }

        /// <summary>false 表示通道未就绪且不回调；reply 在游戏线程执行，超时也以 ok=false 回调。</summary>
        public static bool Send(string kind, string target, Action<SyncWriter> fill, SyncReplyHandler reply)
        {
            return SendCore(kind, target, fill, reply, null);
        }

        /// <summary>同 <see cref="Send"/>，但回执能带回负载：ok=false 或没有负载时 body 为 null。</summary>
        public static bool SendEx(string kind, string target, Action<SyncWriter> fill, SyncReplyHandlerEx reply)
        {
            return SendCore(kind, target, fill, null, reply);
        }

        private static bool SendCore(string kind, string target, Action<SyncWriter> fill,
            SyncReplyHandler reply, SyncReplyHandlerEx replyEx)
        {
            if (!Ready() || (!Env.IsServer && (_epoch == 0 || !_gotHello)))
            {
                return false;
            }

            SyncWriter writer = new SyncWriter();
            if (fill != null)
            {
                fill(writer);
            }

            string requestId = NewRequestId();
            object envelope = NewEnvelope(kind, requestId, LocalActor, target, 0, null, writer.Encode(), false, null);
            if (envelope == null)
            {
                return false;
            }

            lock (Gate)
            {
                Pendings.Add(new Pending
                {
                    RequestId = requestId,
                    Kind = kind,
                    Deadline = DateTime.UtcNow.AddSeconds(ReplyTimeoutSeconds),
                    Callback = reply,
                    CallbackEx = replyEx,
                });
            }

            if (!Msg.Send(envelope))
            {
                Pending pending = TakePending(requestId);
                if (pending != null)
                {
                    FireReply(pending.Callback, pending.CallbackEx, false,
                        "发送失败：" + (Msg.LastError ?? "未知"), null);
                }

                Log.Warn("[sync] kind=" + kind + " req=" + requestId + " 发送失败 (" + _tag + ")");
                return false;
            }

            Log.Debug("[sync] kind=" + kind + " req=" + requestId + " send target=" + (target ?? "-") + " (" + _tag + ")");
            return true;
        }

        /// <summary>Coop 在 0 个对端时静默丢弃，返回 true 不代表对端收到。</summary>
        public static bool Publish(string docKey, Action<SyncWriter> fill)
        {
            if (!Ready() || !Env.IsServer || string.IsNullOrEmpty(docKey))
            {
                return false;
            }

            SyncWriter writer = new SyncWriter();
            if (fill != null)
            {
                fill(writer);
            }

            string payload = writer.Encode();
            int rev;
            lock (Gate)
            {
                int cur;
                Revs.TryGetValue(docKey, out cur);
                rev = cur + 1;
                Revs[docKey] = rev;
                DocPayloads[docKey] = payload;
            }

            object envelope = NewEnvelope(DocKind, null, null, null, rev, docKey, payload, true, null);
            bool sent = Msg.Send(envelope);
            Log.Info("[sync] doc=" + docKey + " rev=" + rev + " broadcast=" + (sent ? "ok" : "fail") + " (" + _tag + ")");
            return sent;
        }

        public static void Hold(string docKey)
        {
            if (string.IsNullOrEmpty(docKey))
            {
                return;
            }

            lock (Gate)
            {
                int n;
                Holds.TryGetValue(docKey, out n);
                Holds[docKey] = n + 1;
                DeferredRetries.Remove(docKey);
            }
        }

        /// <summary>释放挂起；计数归零时把期间收到的最新文档补放一次。</summary>
        public static void Release(string docKey)
        {
            if (string.IsNullOrEmpty(docKey))
            {
                return;
            }

            SyncDoc parked = null;
            lock (Gate)
            {
                int n;
                if (!Holds.TryGetValue(docKey, out n) || n <= 0)
                {
                    return;
                }

                if (n > 1)
                {
                    Holds[docKey] = n - 1;
                    return;
                }

                Holds.Remove(docKey);
                DeferredRetries.Remove(docKey);
                if (Parked.TryGetValue(docKey, out parked))
                {
                    Parked.Remove(docKey);
                }
            }

            if (parked != null)
            {
                ApplyDoc(parked);
            }
        }

        public static int LastRev(string docKey)
        {
            lock (Gate)
            {
                int rev;
                return Revs.TryGetValue(docKey, out rev) ? rev : 0;
            }
        }

        /// <summary>每个 Tick（游戏线程）必须调用。</summary>
        public static void Tick()
        {
            // 单机/没装 Coop 时 Common 根本没加载：直接空转，免得每 3 秒刷一条发送失败。
            if (!Ready() || !Msg.Available)
            {
                return;
            }

            List<Incoming> batch = null;
            lock (Gate)
            {
                if (Inbox.Count > 0)
                {
                    batch = new List<Incoming>(Inbox);
                    Inbox.Clear();
                }
            }

            if (batch != null)
            {
                for (int i = 0; i < batch.Count; i++)
                {
                    try
                    {
                        Dispatch(batch[i]);
                    }
                    catch (Exception e)
                    {
                        Log.Error("[sync] 处理 " + batch[i].Kind + " 失败", e);
                    }
                }
            }

            RetryDeferredDocs();
            ExpirePending();
            ExpireSeen();
            Heartbeat();
        }

        /// <summary>会话重置后由下次 Tick 重新订阅。</summary>
        public static void ResetSession(string reason)
        {
            Msg.Reset();
            int pendings;
            lock (Gate)
            {
                _subscribed = false;
                _subscribeWarned = false;
                _lastSubscribeTry = DateTime.MinValue;
                _tryGetSenderHero = null;
                _tryGetSenderHeroProbed = false;
                _tryGetPlayer = null;
                _tryGetPlayerProbed = false;
                pendings = Pendings.Count;
                Pendings.Clear();
                Inbox.Clear();
                Seen.Clear();
                Parked.Clear();
                DeferredRetries.Clear();
                Holds.Clear();
                Revs.Clear();
                DocPayloads.Clear();
                if (Env.IsServer)
                {
                    _epoch = NewEpoch();
                }
                else
                {
                    _epoch = 0;
                    _gotHello = false;
                }
                _needsResync = !Env.IsServer;
            }

            _nextHeartbeat = DateTime.MinValue;
            Log.Info("[sync] reset (" + (reason ?? "?") + ") pending=" + pendings + " epoch=" + _epoch + " (" + _tag + ")");
        }


        private static bool Ready()
        {
            if (!_inited)
            {
                Init(_tag);
            }

            EnsureSubscribed();
            return EnvelopeType() != null;
        }

        private static void EnsureSubscribed()
        {
            if (EnvelopeType() == null || _fKind == null)
            {
                return;
            }

            if (DateTime.UtcNow < _lastSubscribeTry)
            {
                return;
            }

            _lastSubscribeTry = DateTime.UtcNow.AddSeconds(2);
            if (_subscribed || Msg.Subscribe(_envelope, OnEnvelope, _tag + ":sync"))
            {
                if (!_subscribed)
                {
                    _subscribed = true;
                    Log.Info("[sync] 已订阅 SyncEnvelope (" + _tag + ")");
                }

                return;
            }

            if (Msg.Available)
            {
                return;
            }

            if (!_subscribeWarned)
            {
                _subscribeWarned = true;
                Log.Warn("[sync] 消息通道还没就绪，稍后重试 (" + _tag + ") :: " + (Msg.LastError ?? "?"));
            }
        }

        /// <summary>Poller 线程：只拆包入队，不碰游戏状态。</summary>
        private static void OnEnvelope(object peer, object message)
        {
            try
            {
                // 所有模组共用 SyncEnvelope：先在 Poller 线程按模组标签过滤，别人的消息不许进本实例的队列。
                string kind;
                if (!TryUnwireKind(AsString(_fKind, message), out kind))
                {
                    return;
                }

                Incoming item = new Incoming
                {
                    Kind = kind,
                    RequestId = AsString(_fRequestId, message),
                    Epoch = AsInt(_fEpoch, message),
                    Actor = AsString(_fActor, message),
                    Target = AsString(_fTarget, message),
                    Rev = AsInt(_fRev, message),
                    DocKey = AsString(_fDocKey, message),
                    Payload = AsString(_fPayload, message),
                    Ok = AsBool(_fOk, message),
                    Reason = AsString(_fReason, message),
                    Peer = peer,
                };

                lock (Gate)
                {
                    Inbox.Add(item);
                }
            }
            catch (Exception e)
            {
                Log.Error("[sync] 拆包失败 (" + _tag + ")", e);
            }
        }

        private static void Dispatch(Incoming item)
        {
            string kind = item.Kind ?? string.Empty;

            if (kind == DocKind)
            {
                if (Env.IsServer || item.Epoch == 0)
                {
                    return;
                }

                AdoptEpoch(item.Epoch, "doc");
                SyncDoc doc = new SyncDoc
                {
                    Key = item.DocKey,
                    Rev = item.Rev,
                    Actor = item.Actor,
                    Body = SyncReader.Parse(item.Payload),
                    Payload = item.Payload ?? string.Empty,
                };
                ReceiveDoc(doc);
                return;
            }

            if (kind == HelloKind)
            {
                if (!Env.IsServer && item.Epoch != 0)
                {
                    _gotHello = true;
                    AdoptEpoch(item.Epoch, "hello");
                }
                return;
            }

            if (kind == ResyncKind)
            {
                if (Env.IsServer && (item.Epoch == 0 || item.Epoch == _epoch))
                {
                    AnswerResync(item);
                }

                return;
            }

            // 回执与命令必须属于当前会话；sync.resync 是唯一允许 epoch=0 的入口。
            if (item.Epoch == 0 || item.Epoch != _epoch)
            {
                // 新会话的回执可能先于 hello 到达：只结束匹配的本地请求，不采用其业务结果。
                if (!Env.IsServer && item.Epoch != 0 && HasPending(item.RequestId, kind))
                {
                    AdoptEpoch(item.Epoch, "reply");
                    return;
                }

                Log.Warn("[sync] 丢弃过期会话消息 kind=" + kind + " req=" + (item.RequestId ?? "-")
                    + " epoch=" + item.Epoch + " current=" + _epoch + " (" + _tag + ")");
                if (Env.IsServer && !string.IsNullOrEmpty(item.RequestId))
                {
                    SendReply(item, false, "游戏会话已经切换，请重新操作。", null);
                }
                return;
            }

            Pending pending = null;
            if (!string.IsNullOrEmpty(item.RequestId))
            {
                lock (Gate)
                {
                    for (int i = 0; i < Pendings.Count; i++)
                    {
                        if (Pendings[i].RequestId == item.RequestId)
                        {
                            pending = Pendings[i];
                            Pendings.RemoveAt(i);
                            break;
                        }
                    }
                }
            }

            if (pending != null)
            {
                Log.Info("[sync] kind=" + kind + " req=" + item.RequestId + " reply ok=" + item.Ok
                    + " reason=" + (string.IsNullOrEmpty(item.Reason) ? "-" : item.Reason) + " (" + _tag + ")");
                if (pending.Callback != null || pending.CallbackEx != null)
                {
                    FireReply(pending.Callback, pending.CallbackEx, item.Ok, item.Reason, item.Payload);
                }

                return;
            }

            SyncCommandHandler handler;
            lock (Gate)
            {
                Handlers.TryGetValue(kind, out handler);
            }

            if (handler == null && !Env.IsServer)
            {
                Log.Warn("[sync] 收到未注册的命令 kind=" + kind + " req=" + (item.RequestId ?? "-") + " (" + _tag + ")");
                return;
            }

            HandleCommand(item, handler);
        }

        private static void HandleCommand(Incoming item, SyncCommandHandler handler)
        {
            // 归属：服务端只信对端反查出的玩家英雄，解析失败必须拒绝。
            string actor = item.Actor;
            if (Env.IsServer)
            {
                actor = ResolveHeroId(item.Peer);
                if (string.IsNullOrEmpty(actor))
                {
                    Log.Warn("[sync] 拒绝无法验证请求者身份的命令 kind=" + item.Kind
                        + " req=" + (item.RequestId ?? "-") + " (" + _tag + ")");
                    SendReply(item, false, "服务端无法验证你的玩家身份，请重新进入游戏后再试。", null);
                    return;
                }
            }

            string dedupKey = actor + "|" + (item.RequestId ?? "");
            CachedReply cached = null;
            lock (Gate)
            {
                if (!string.IsNullOrEmpty(item.RequestId))
                {
                    Seen.TryGetValue(dedupKey, out cached);
                }
            }

            if (cached != null)
            {
                Log.Info("[sync] kind=" + item.Kind + " req=" + item.RequestId + " 重发（去重命中）");
                SendReply(item, cached.Ok, cached.Reason, cached.Payload);
                return;
            }

            SyncRequest request = new SyncRequest
            {
                Kind = item.Kind,
                RequestId = item.RequestId,
                Epoch = item.Epoch,
                Actor = actor,
                Target = item.Target,
                Body = SyncReader.Parse(item.Payload),
                Peer = item.Peer,
            };

            request.Bind((ok, reason, fill) =>
            {
                SyncWriter writer = new SyncWriter();
                if (fill != null)
                {
                    fill(writer);
                }

                string payload = writer.Encode();
                if (!string.IsNullOrEmpty(item.RequestId))
                {
                    lock (Gate)
                    {
                        Seen[dedupKey] = new CachedReply
                        {
                            Ok = ok,
                            Reason = reason,
                            Payload = payload,
                            Kind = item.Kind,
                            At = DateTime.UtcNow,
                        };
                    }
                }

                SendReply(item, ok, reason, payload);
            });

            Log.Info("[sync] kind=" + item.Kind + " req=" + (item.RequestId ?? "-") + " epoch=" + _epoch
                + " actor=" + (actor ?? "-") + " target=" + (item.Target ?? "-") + " (" + _tag + ")");

            if (handler == null)
            {
                Log.Warn("[sync] 收到未注册的命令 kind=" + item.Kind + " req=" + (item.RequestId ?? "-") + " (" + _tag + ")");
                request.Reply(false, "服务端没有注册这个命令，请确认两端模组版本一致。");
                return;
            }

            try
            {
                handler(request);
            }
            catch (Exception e)
            {
                Log.Error("[sync] 命令 " + item.Kind + " 处理失败 req=" + (item.RequestId ?? "-"), e);
                if (!request.Replied)
                {
                    request.Reply(false, "服务端处理命令时出错，详见服务器日志。");
                }
            }
        }

        private static void SendReply(Incoming item, bool ok, string reason, string payload)
        {
            object reply = NewEnvelope(item.Kind, item.RequestId, null, item.Target, 0, null, payload, ok, reason);
            if (reply == null)
            {
                return;
            }

            bool sent = item.Peer != null ? Msg.Send(item.Peer, reply) : Msg.Send(reply);
            Log.Info("[sync] kind=" + item.Kind + " req=" + (item.RequestId ?? "-") + " result=" + (ok ? "ok" : "fail")
                + " reason=" + (string.IsNullOrEmpty(reason) ? "-" : reason) + " unicast=" + (sent ? "ok" : "fail") + " (" + _tag + ")");
        }

        private static void ReceiveDoc(SyncDoc doc)
        {
            if (doc == null || string.IsNullOrEmpty(doc.Key))
            {
                return;
            }

            bool held;
            lock (Gate)
            {
                int known;
                bool has = Revs.TryGetValue(doc.Key, out known);
                if (has && doc.Rev <= known)
                {
                    Log.Debug("[sync] doc=" + doc.Key + " rev=" + doc.Rev + " 已终结（本地 " + known + "），忽略");
                    return;
                }

                SyncDoc latest;
                if (Parked.TryGetValue(doc.Key, out latest) && latest.Rev >= doc.Rev)
                {
                    Log.Debug("[sync] doc=" + doc.Key + " rev=" + doc.Rev + " 已有更新或未更旧的待应用文档，忽略");
                    return;
                }

                int n;
                held = Holds.TryGetValue(doc.Key, out n) && n > 0;
                if (held)
                {
                    Parked[doc.Key] = doc;
                    DeferredRetries.Remove(doc.Key);
                }
            }

            if (held)
            {
                Log.Info("[sync] doc=" + doc.Key + " rev=" + doc.Rev + " 挂起（界面开着），等释放");
                return;
            }

            ApplyDoc(doc);
        }

        private static void ApplyDoc(SyncDoc doc)
        {
            if (doc == null)
            {
                return;
            }

            SyncDocHandler handler;
            lock (Gate)
            {
                Docs.TryGetValue(doc.Key, out handler);
            }

            if (doc.Payload != null)
            {
                doc.Body = SyncReader.Parse(doc.Payload);
            }

            if (handler == null)
            {
                Log.Debug("[sync] doc=" + doc.Key + " rev=" + doc.Rev + " 没有应用逻辑，永久拒绝");
                SettleDoc(doc);
                return;
            }

            SyncDocResult result;
            try
            {
                result = handler(doc);
            }
            catch (Exception e)
            {
                Log.Error("[sync] doc=" + doc.Key + " rev=" + doc.Rev + " 应用异常，稍后重试 (" + _tag + ")", e);
                DeferDoc(doc);
                return;
            }

            if (result == SyncDocResult.Deferred)
            {
                DeferDoc(doc);
                return;
            }

            SettleDoc(doc);
            if (result == SyncDocResult.Applied)
            {
                Log.Info("[sync] doc=" + doc.Key + " rev=" + doc.Rev + " applied (" + _tag + ")");
            }
            else
            {
                Log.Warn("[sync] doc=" + doc.Key + " rev=" + doc.Rev + " 永久拒绝，不再重试 (" + _tag + ")");
            }
        }

        private static void SettleDoc(SyncDoc doc)
        {
            lock (Gate)
            {
                int known;
                if (!Revs.TryGetValue(doc.Key, out known) || doc.Rev > known)
                {
                    Revs[doc.Key] = doc.Rev;
                }

                SyncDoc latest;
                if (Parked.TryGetValue(doc.Key, out latest) && latest.Rev > doc.Rev)
                {
                    return;
                }
                Parked.Remove(doc.Key);
                DeferredRetries.Remove(doc.Key);
            }
        }

        private static void DeferDoc(SyncDoc doc)
        {
            bool first;
            lock (Gate)
            {
                SyncDoc latest;
                if (Parked.TryGetValue(doc.Key, out latest) && latest.Rev > doc.Rev)
                {
                    return;
                }

                first = !Parked.ContainsKey(doc.Key);
                Parked[doc.Key] = doc;
                int n;
                if (Holds.TryGetValue(doc.Key, out n) && n > 0)
                {
                    DeferredRetries.Remove(doc.Key);
                }
                else
                {
                    DeferredRetries[doc.Key] = DateTime.UtcNow.Add(DocRetryInterval);
                }
            }

            string message = "[sync] doc=" + doc.Key + " rev=" + doc.Rev + " 暂缓应用，保留最新文档并限频重试 (" + _tag + ")";
            if (first)
            {
                Log.Info(message);
            }
            else
            {
                Log.Debug(message);
            }
        }

        private static void RetryDeferredDocs()
        {
            List<SyncDoc> due = null;
            List<string> stale = null;
            DateTime now = DateTime.UtcNow;
            lock (Gate)
            {
                foreach (KeyValuePair<string, DateTime> pair in DeferredRetries)
                {
                    if (pair.Value > now)
                    {
                        continue;
                    }

                    SyncDoc doc;
                    int n;
                    if (!Parked.TryGetValue(pair.Key, out doc)
                        || (Holds.TryGetValue(pair.Key, out n) && n > 0))
                    {
                        if (stale == null)
                        {
                            stale = new List<string>();
                        }
                        stale.Add(pair.Key);
                        continue;
                    }
                    if (due == null)
                    {
                        due = new List<SyncDoc>();
                    }
                    due.Add(doc);
                }

                if (due != null)
                {
                    for (int i = 0; i < due.Count; i++)
                    {
                        DeferredRetries.Remove(due[i].Key);
                    }
                }
                if (stale != null)
                {
                    for (int i = 0; i < stale.Count; i++)
                    {
                        DeferredRetries.Remove(stale[i]);
                    }
                }
            }

            if (due == null)
            {
                return;
            }
            for (int i = 0; i < due.Count; i++)
            {
                ApplyDoc(due[i]);
            }
        }

        private static void AnswerResync(Incoming item)
        {
            SyncReader body = SyncReader.Parse(item.Payload);
            Dictionary<string, int> known = new Dictionary<string, int>(StringComparer.Ordinal);
            int count = body.Int(0);
            for (int i = 0; i < count && i < 500; i++)
            {
                string key = body.Str();
                int rev = body.Int(0);
                if (!string.IsNullOrEmpty(key))
                {
                    known[key] = rev;
                }
            }

            int sent = 0;
            List<KeyValuePair<string, int>> snapshot;
            lock (Gate)
            {
                snapshot = new List<KeyValuePair<string, int>>(Revs);
            }

            for (int i = 0; i < snapshot.Count; i++)
            {
                string key = snapshot[i].Key;
                int rev = snapshot[i].Value;
                int mine;
                if (known.TryGetValue(key, out mine) && mine >= rev)
                {
                    continue;
                }

                string payload;
                lock (Gate)
                {
                    DocPayloads.TryGetValue(key, out payload);
                }

                object envelope = NewEnvelope(DocKind, null, null, null, rev, key, payload, true, null);
                if (item.Peer != null ? Msg.Send(item.Peer, envelope) : Msg.Send(envelope))
                {
                    sent++;
                }
            }

            Log.Info("[sync] resync 来自 " + DescribePeer(item.Peer) + "：补发 " + sent + "/" + snapshot.Count + " 份文档 (" + _tag + ")");
        }

        private static void Heartbeat()
        {
            DateTime now = DateTime.UtcNow;
            if (now < _nextHeartbeat)
            {
                return;
            }

            _nextHeartbeat = now.AddSeconds(3);
            if (Env.IsServer)
            {
                object hello = NewEnvelope(HelloKind, null, null, null, 0, null, null, true, null);
                if (hello != null)
                {
                    Msg.Send(hello);
                }

                return;
            }

            // 客户端：首次握手和每次采用新 epoch 都独立报到，服务端用 resync 补发文档。
            if (_needsResync || _epoch == 0 || !_gotHello)
            {
                SendResync();
            }
        }

        private static void SendResync()
        {
            SyncWriter writer = new SyncWriter();
            List<KeyValuePair<string, int>> snapshot;
            lock (Gate)
            {
                snapshot = new List<KeyValuePair<string, int>>(Revs);
            }

            writer.Add(snapshot.Count);
            for (int i = 0; i < snapshot.Count; i++)
            {
                writer.Add(snapshot[i].Key);
                writer.Add(snapshot[i].Value);
            }

            object envelope = NewEnvelope(ResyncKind, null, LocalActor, null, 0, null, writer.Encode(), true, null);
            bool sent = Msg.Send(envelope);
            if (sent)
            {
                _needsResync = false;
            }
            Log.Info("[sync] resync 报到 epoch=" + _epoch + " known=" + snapshot.Count + " send=" + (sent ? "ok" : "fail") + " (" + _tag + ")");
        }

        private static void AdoptEpoch(int epoch, string source)
        {
            if (epoch == 0)
            {
                return;
            }

            int old;
            List<Pending> abandoned;
            lock (Gate)
            {
                old = _epoch;
                if (old == epoch)
                {
                    return;
                }

                _epoch = epoch;
                if (old != 0)
                {
                    // 换了服务器/重开了档：旧 rev 一律作废，等 resync 补发。
                    Revs.Clear();
                    Parked.Clear();
                    DeferredRetries.Clear();
                    Holds.Clear();
                }
                abandoned = new List<Pending>(Pendings);
                Pendings.Clear();
                _needsResync = true;
                _gotHello = true;
                _nextHeartbeat = DateTime.MinValue;
            }

            Log.Info("[sync] 采用会话代际 epoch=" + epoch + "（原 " + old + "，来自 " + source
                + "），结束旧 pending=" + abandoned.Count + " (" + _tag + ")");
            for (int i = 0; i < abandoned.Count; i++)
            {
                Pending pending = abandoned[i];
                FireReply(pending.Callback, pending.CallbackEx, false, "游戏会话已经切换，请重新操作。", null);
            }
        }

        /// <summary>两种回执委托只会用一个。早先几处只判 Callback，SendEx 的失败/超时路径就被静默吞掉了。</summary>
        private static void FireReply(SyncReplyHandler callback, SyncReplyHandlerEx callbackEx,
            bool ok, string reason, string payload)
        {
            try
            {
                if (callback != null)
                {
                    callback(ok, reason);
                    return;
                }

                if (callbackEx != null)
                {
                    SyncReader body = ok && !string.IsNullOrEmpty(payload) ? SyncReader.Parse(payload) : null;
                    callbackEx(ok, reason, body);
                }
            }
            catch (Exception e)
            {
                Log.Error("[sync] 回执处理异常", e);
            }
        }

        private static void ExpirePending()
        {
            List<Pending> expired = null;
            DateTime now = DateTime.UtcNow;
            lock (Gate)
            {
                for (int i = Pendings.Count - 1; i >= 0; i--)
                {
                    if (Pendings[i].Deadline <= now)
                    {
                        if (expired == null)
                        {
                            expired = new List<Pending>();
                        }

                        expired.Add(Pendings[i]);
                        Pendings.RemoveAt(i);
                    }
                }
            }

            if (expired == null)
            {
                return;
            }

            for (int i = 0; i < expired.Count; i++)
            {
                Pending p = expired[i];
                Log.Warn("[sync] kind=" + p.Kind + " req=" + p.RequestId + " 超时没有回执 (" + _tag + ")");
                FireReply(p.Callback, p.CallbackEx, false, "服务端没有回执（可能没连上服务器）。", null);
            }
        }

        private static void ExpireSeen()
        {
            DateTime cut = DateTime.UtcNow.AddMinutes(-DedupMinutes);
            lock (Gate)
            {
                List<string> dead = null;
                foreach (KeyValuePair<string, CachedReply> kv in Seen)
                {
                    if (kv.Value.At < cut)
                    {
                        if (dead == null)
                        {
                            dead = new List<string>();
                        }

                        dead.Add(kv.Key);
                    }
                }

                if (dead != null)
                {
                    for (int i = 0; i < dead.Count; i++)
                    {
                        Seen.Remove(dead[i]);
                    }
                }
            }
        }

        private static bool HasPending(string requestId, string kind)
        {
            if (string.IsNullOrEmpty(requestId))
            {
                return false;
            }

            lock (Gate)
            {
                for (int i = 0; i < Pendings.Count; i++)
                {
                    if (Pendings[i].RequestId == requestId
                        && string.Equals(Pendings[i].Kind, kind, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static Pending TakePending(string requestId)
        {
            lock (Gate)
            {
                for (int i = 0; i < Pendings.Count; i++)
                {
                    if (Pendings[i].RequestId == requestId)
                    {
                        Pending p = Pendings[i];
                        Pendings.RemoveAt(i);
                        return p;
                    }
                }
            }

            return null;
        }

        /// <summary>对端 → Coop 玩家 → 英雄 id。服务端唯一的身份来源；失败返回 null（调用方必须拒绝，不要猜）。</summary>
        public static string ResolveHeroId(object peer)
        {
            if (peer == null || !Env.IsServer)
            {
                return null;
            }

            try
            {
                object manager = CoopNet.Resolve("GameInterface.Services.Players.IPlayerManager");
                if (manager == null)
                {
                    Log.Once(ref _resolveWarned, "warn", "[sync] 取不到 IPlayerManager，没法认请求者（" + _tag + "）");
                    return null;
                }

                // 优先走 IPlayerManager.TryGetSenderHero(peer, out Hero)，直接经 ObjectManager 反查准确 Hero.StringId。
                if (!_tryGetSenderHeroProbed)
                {
                    _tryGetSenderHeroProbed = true;
                    MethodInfo[] methods = manager.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    for (int i = 0; i < methods.Length; i++)
                    {
                        MethodInfo m = methods[i];
                        if (m.Name != "TryGetSenderHero" && !m.Name.EndsWith(".TryGetSenderHero", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length != 2
                            || !ps[1].ParameterType.IsByRef
                            || ps[1].ParameterType.GetElementType() != typeof(Hero)
                            || !ps[0].ParameterType.IsInstanceOfType(peer))
                        {
                            continue;
                        }

                        _tryGetSenderHero = m;
                        break;
                    }
                }

                if (_tryGetSenderHero != null)
                {
                    object[] senderArgs = new object[] { peer, null };
                    object senderOk = CoopReflect.InvokeMethod(_tryGetSenderHero, manager, senderArgs);
                    Hero senderHero = senderArgs[1] as Hero;
                    if (senderOk is bool && (bool)senderOk && senderHero != null && !string.IsNullOrEmpty(senderHero.StringId))
                    {
                        return senderHero.StringId;
                    }

                    Log.Once(ref _peerMissWarned, "warn",
                        "[sync] TryGetSenderHero 认不出对端 " + DescribePeer(peer) + "（" + _tag + "）");
                    return null;
                }

                // 兼容不含 TryGetSenderHero 的旧版 Coop：回退到 TryGetPlayer + 剥离 Hero_ 前缀。
                if (!_tryGetPlayerProbed)
                {
                    _tryGetPlayerProbed = true;
                    MethodInfo[] methods = manager.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    for (int i = 0; i < methods.Length; i++)
                    {
                        MethodInfo m = methods[i];
                        if (m.Name != "TryGetPlayer" && !m.Name.EndsWith(".TryGetPlayer", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length != 2 || !ps[1].ParameterType.IsByRef || !ps[0].ParameterType.IsInstanceOfType(peer))
                        {
                            continue;
                        }

                        _tryGetPlayer = m;
                        break;
                    }

                    if (_tryGetPlayer == null)
                    {
                        Log.Warn("[sync] IPlayerManager 上没有 TryGetPlayer(NetPeer, out Player)（" + _tag + "）");
                    }
                }

                if (_tryGetPlayer == null)
                {
                    return null;
                }

                object[] args = new object[] { peer, null };
                object ok = CoopReflect.InvokeMethod(_tryGetPlayer, manager, args);
                if (!(ok is bool) || !(bool)ok || args[1] == null)
                {
                    // 对端连"已注册的玩家"都不是：不是身份读取的问题，是 peer 对不上。
                    Log.Once(ref _peerMissWarned, "warn",
                        "[sync] TryGetPlayer 认不出对端 " + DescribePeer(peer) + "（" + _tag + "）");
                    return null;
                }

                // Coop 的 Player.HeroId 是 public readonly 字段不是属性，只按属性读会永远拿到 null。
                object player = args[1];
                string heroId = CoopReflect.Property(player, "HeroId") as string;
                if (string.IsNullOrEmpty(heroId))
                {
                    heroId = CoopReflect.Field(player, "HeroId") as string;
                }

                if (string.IsNullOrEmpty(heroId))
                {
                    Log.Once(ref _heroIdWarned, "warn",
                        "[sync] Player 上读不到 HeroId（属性/字段都没找到，Coop 改了字段名？）（" + _tag + "）");
                    return null;
                }

                // 玩家表里存 "Hero_Player2863"，Hero.StringId 是 "Player2863"，不归一化后续 Hero.Find 必然找不到。
                return heroId.StartsWith("Hero_", StringComparison.OrdinalIgnoreCase)
                    ? heroId.Substring(5)
                    : heroId;
            }
            catch (Exception e)
            {
                Log.Warn("[sync] 解析请求者身份失败：" + e.Message + "（" + _tag + "）");
                return null;
            }
        }

        private static string DescribePeer(object peer)
        {
            if (peer == null)
            {
                return "-";
            }

            try
            {
                object id = CoopReflect.Property(peer, "Id");
                return id == null ? peer.GetType().Name : peer.GetType().Name + "#" + id;
            }
            catch
            {
                return peer.GetType().Name;
            }
        }

        private static int NewEpoch()
        {
            byte[] bytes = Guid.NewGuid().ToByteArray();
            int v = BitConverter.ToInt32(bytes, 0) & 0x7FFFFFFF;
            return v == 0 ? 1 : v;
        }

        private static string NewRequestId()
        {
            return Guid.NewGuid().ToString("N").Substring(0, 16);
        }

        private static Type EnvelopeType()
        {
            if (_envelope != null)
            {
                return _envelope;
            }

            Type found = null;
            Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < asms.Length; i++)
            {
                if (asms[i].GetName().Name != "CoopSync")
                {
                    continue;
                }

                found = asms[i].GetType("CoopSync.SyncEnvelope", false);
                break;
            }

            if (found == null)
            {
                try
                {
                    string dir = Path.GetDirectoryName(typeof(SyncKernel).Assembly.Location);
                    string path = Path.Combine(dir ?? ".", "CoopSync.dll");
                    if (File.Exists(path))
                    {
                        Assembly asm = Assembly.LoadFrom(path);
                        found = asm.GetType("CoopSync.SyncEnvelope", false);
                    }
                }
                catch (Exception e)
                {
                    LastError = "加载 CoopSync.dll 失败：" + e.Message;
                    Log.Warn("[sync] " + LastError);
                }
            }

            if (found == null)
            {
                return null;
            }

            _fKind = Field(found, "Kind", typeof(string));
            _fRequestId = Field(found, "RequestId", typeof(string));
            _fEpoch = Field(found, "Epoch", typeof(int));
            _fActor = Field(found, "Actor", typeof(string));
            _fTarget = Field(found, "Target", typeof(string));
            _fRev = Field(found, "Rev", typeof(int));
            _fDocKey = Field(found, "DocKey", typeof(string));
            _fPayload = Field(found, "Payload", typeof(string));
            _fOk = Field(found, "Ok", typeof(bool));
            _fReason = Field(found, "Reason", typeof(string));

            if (_fKind == null || _fRequestId == null || _fEpoch == null || _fActor == null
                || _fTarget == null || _fRev == null || _fDocKey == null || _fPayload == null
                || _fOk == null || _fReason == null)
            {
                Log.Error("[sync] CoopSync.SyncEnvelope 字段形状不对，通道停用");
                return null;
            }

            _envelope = found;
            return _envelope;
        }

        private static FieldInfo Field(Type type, string name, Type valueType)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            return field != null && field.FieldType == valueType ? field : null;
        }

        /// <summary>线上 Kind 带模组命名空间；SyncEnvelope 字段结构不变。</summary>
        internal static string WireKind(string kind)
        {
            return _tag + "|" + (kind ?? string.Empty);
        }

        internal static bool TryUnwireKind(string wireKind, out string kind)
        {
            kind = null;
            string prefix = _tag + "|";
            if (string.IsNullOrEmpty(wireKind)
                || !wireKind.StartsWith(prefix, StringComparison.Ordinal)
                || wireKind.Length == prefix.Length)
            {
                return false;
            }

            kind = wireKind.Substring(prefix.Length);
            return true;
        }

        private static object NewEnvelope(string kind, string requestId, string actor, string target, int rev,
            string docKey, string payload, bool ok, string reason)
        {
            Type type = EnvelopeType();
            if (type == null)
            {
                return null;
            }

            object envelope = Activator.CreateInstance(type);
            _fKind.SetValue(envelope, WireKind(kind));
            _fRequestId.SetValue(envelope, requestId ?? string.Empty);
            _fEpoch.SetValue(envelope, _epoch);
            _fActor.SetValue(envelope, actor ?? string.Empty);
            _fTarget.SetValue(envelope, target ?? string.Empty);
            _fRev.SetValue(envelope, rev);
            _fDocKey.SetValue(envelope, docKey ?? string.Empty);
            _fPayload.SetValue(envelope, payload ?? string.Empty);
            _fOk.SetValue(envelope, ok);
            _fReason.SetValue(envelope, reason ?? string.Empty);
            return envelope;
        }

        private static string AsString(FieldInfo field, object instance)
        {
            return field == null ? null : field.GetValue(instance) as string;
        }

        private static int AsInt(FieldInfo field, object instance)
        {
            if (field == null)
            {
                return 0;
            }

            object v = field.GetValue(instance);
            return v is int ? (int)v : 0;
        }

        private static bool AsBool(FieldInfo field, object instance)
        {
            if (field == null)
            {
                return false;
            }

            object v = field.GetValue(instance);
            return v is bool && (bool)v;
        }
    }
}