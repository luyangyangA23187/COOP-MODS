using System;
using System.Collections.Generic;

namespace LivingCharacters.Ipc
{
    /// <summary>
    /// 「装备覆盖」消息通道（主 DLL 通过反射调用，和 <see cref="AppearanceBridge"/> 同一套路）。
    ///
    /// 服务端：<see cref="StartServer"/> 订阅请求 → 先排队（网络回调在 Coop 的 Poller 线程上，
    /// 不能直接碰游戏状态）→ 主 DLL 在游戏线程里用 <see cref="ApplyPending"/> 取走，逐个应用、
    /// 广播 <see cref="EquipmentApplied"/>、再回 <see cref="EquipmentResponse"/>。
    ///
    /// 客户端：<see cref="StartClient"/> 订阅广播与应答 → 只记结果，主 DLL 在游戏线程里 Drain。
    /// </summary>
    public static class EquipmentBridge
    {
        private sealed class Pending
        {
            public object Peer;
            public string HeroId;
            public string Spec;
        }

        private static readonly object Gate = new object();
        private static readonly List<Pending> Queue = new List<Pending>();
        private static readonly List<string> Applied = new List<string>();
        private static readonly List<string> Failures = new List<string>();
        private static bool _serverInstalled;
        private static bool _clientInstalled;
        private static Action<string> _info;

        // ---- 服务端 ----

        public static bool StartServer(Action<string> info, Action<string> error)
        {
            _info = info;
            Transport.Configure(info, error);
            if (_serverInstalled)
            {
                return true;
            }
            _serverInstalled = Transport.Subscribe<EquipmentRequest>(OnRequest, "equipment-server");
            if (_serverInstalled && info != null)
            {
                info("[equip] 服务端已订阅装备覆盖请求");
            }
            return _serverInstalled;
        }

        private static void OnRequest(object peer, EquipmentRequest request)
        {
            if (peer == null || request == null
                || string.IsNullOrEmpty(request.HeroId) || string.IsNullOrEmpty(request.Spec))
            {
                return;
            }
            Pending item = new Pending
            {
                Peer = peer,
                HeroId = request.HeroId,
                Spec = request.Spec
            };
            lock (Gate)
            {
                Queue.Add(item);
            }
        }

        /// <summary>
        /// 游戏线程：逐个应用并回包。`applier` 返回 null 表示成功，否则是给玩家看的失败原因。
        /// 返回处理的条数。
        /// </summary>
        public static int ApplyPending(Func<string, string, string> applier)
        {
            if (applier == null)
            {
                return 0;
            }

            Pending[] batch;
            lock (Gate)
            {
                if (Queue.Count == 0)
                {
                    return 0;
                }
                batch = Queue.ToArray();
                Queue.Clear();
            }

            for (int i = 0; i < batch.Length; i++)
            {
                Pending item = batch[i];
                string reason;
                try
                {
                    reason = applier(item.HeroId, item.Spec);
                }
                catch (Exception e)
                {
                    reason = e.GetType().Name + ": " + e.Message;
                }

                bool ok = string.IsNullOrEmpty(reason);

                // 广播由服务端 `EquipmentServer.Apply` 自己发（它发的是**实际落地的样子**，
                // 而不是这里的请求原文——请求里可能有服务端解析不到、被"保留槽"的 id，
                // 直接转给客户端会让对方把它当空槽写掉）。

                Transport.TrySendToPeer(item.Peer, new EquipmentResponse
                {
                    HeroId = item.HeroId,
                    Ok = ok,
                    Reason = ok ? string.Empty : reason
                });

                Action<string> info = _info;
                if (info != null)
                {
                    info("[equip] 处理装备覆盖 " + item.HeroId + " -> "
                        + (ok ? "ok" : ("失败：" + reason)));
                }
            }
            return batch.Length;
        }

        // ---- 客户端 ----

        private static bool _appliedSubscribed;
        private static bool _responseSubscribed;

        public static bool StartClient(Action<string> info, Action<string> error)
        {
            _info = info;
            Transport.Configure(info, error);

            // 两个订阅各自记标记。原来写成 `A && B`：B 失败时 A 其实已经订阅成功，
            // `_clientInstalled` 却还是 false，于是每帧重试、同一条广播被排队两份。
            if (!_appliedSubscribed)
            {
                _appliedSubscribed = Transport.Subscribe<EquipmentApplied>(OnApplied, "equipment-applied");
            }
            if (!_responseSubscribed)
            {
                _responseSubscribed = Transport.Subscribe<EquipmentResponse>(OnResponse, "equipment-client");
            }

            _clientInstalled = _appliedSubscribed && _responseSubscribed;
            if (_clientInstalled && info != null && !_clientAnnounced)
            {
                _clientAnnounced = true;
                info("[equip] 客户端已订阅装备覆盖广播");
            }
            return _clientInstalled;
        }

        private static bool _clientAnnounced;

        private static void OnApplied(object peer, EquipmentApplied applied)
        {
            if (applied == null || string.IsNullOrEmpty(applied.HeroId) || string.IsNullOrEmpty(applied.Spec))
            {
                return;
            }
            lock (Gate)
            {
                Applied.Add(applied.HeroId + "|" + applied.Spec);
            }
        }

        private static void OnResponse(object peer, EquipmentResponse response)
        {
            if (response == null || string.IsNullOrEmpty(response.HeroId))
            {
                return;
            }
            lock (Gate)
            {
                if (!response.Ok)
                {
                    Failures.Add(response.HeroId + "|" + (response.Reason ?? string.Empty));
                }
            }
        }

        /// <summary>游戏线程：取走「服务端已广播的装备覆盖」，格式 `heroId|spec`（取完即清空）。</summary>
        public static string[] DrainApplied()
        {
            lock (Gate)
            {
                if (Applied.Count == 0)
                {
                    return new string[0];
                }
                string[] result = Applied.ToArray();
                Applied.Clear();
                return result;
            }
        }

        /// <summary>游戏线程：取走失败项，格式 `heroId|原因`。</summary>
        public static string[] DrainFailures()
        {
            lock (Gate)
            {
                if (Failures.Count == 0)
                {
                    return new string[0];
                }
                string[] result = Failures.ToArray();
                Failures.Clear();
                return result;
            }
        }

        /// <summary>服务端：把"这份装备就是权威状态"广播给所有客户端（服务端审计还原后用）。</summary>
        public static bool Broadcast(string heroId, string spec)
        {
            if (string.IsNullOrEmpty(heroId) || string.IsNullOrEmpty(spec))
            {
                return false;
            }
            return Transport.TrySendToAll(new EquipmentApplied
            {
                HeroId = heroId,
                Spec = spec
            });
        }

        public static bool Request(string heroId, string spec)
        {
            if (string.IsNullOrEmpty(heroId) || string.IsNullOrEmpty(spec))
            {
                return false;
            }
            return Transport.TrySendToServer(new EquipmentRequest
            {
                HeroId = heroId,
                Spec = spec
            });
        }

        /// <summary>会话重建：清订阅标记与待处理队列。</summary>
        public static void Reset()
        {
            lock (Gate)
            {
                _serverInstalled = false;
                _clientInstalled = false;
                _appliedSubscribed = false;
                _responseSubscribed = false;
                _clientAnnounced = false;
                Queue.Clear();
                Applied.Clear();
                Failures.Clear();
            }
        }
    }
}
