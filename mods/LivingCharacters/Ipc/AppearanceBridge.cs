using System;
using System.Collections.Generic;

namespace LivingCharacters.Ipc
{
    /// <summary>
    /// 「改外观」消息通道（主 DLL 通过反射调用，和 <see cref="EventsBridge"/> 同一套路）。
    ///
    /// 服务端：<see cref="StartServer"/> 订阅请求 → 请求**先排队**（网络回调在 Coop 的 Poller
    /// 线程上，不能直接碰游戏状态）→ 主 DLL 在游戏线程里用 <see cref="ApplyPending"/> 取走，
    /// 逐个应用并回 <see cref="AppearanceResponse"/>。
    ///
    /// 客户端：<see cref="StartClient"/> 订阅应答 → 只记「哪些英雄改成了 / 哪些失败了」，
    /// 主 DLL 在游戏线程里 Drain 出来刷界面。
    /// </summary>
    public static class AppearanceBridge
    {
        private sealed class Pending
        {
            public object Peer;
            public string HeroId;
            public ulong[] Keys;
            public float Weight;
            public float Build;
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
            _serverInstalled = Transport.Subscribe<AppearanceRequest>(OnRequest, "appearance-server");
            if (_serverInstalled && info != null)
            {
                info("[appearance] 服务端已订阅外观请求");
            }
            return _serverInstalled;
        }

        private static void OnRequest(object peer, AppearanceRequest request)
        {
            if (peer == null || request == null || string.IsNullOrEmpty(request.HeroId))
            {
                return;
            }
            Pending item = new Pending
            {
                Peer = peer,
                HeroId = request.HeroId,
                Keys = new[]
                {
                    request.Key1, request.Key2, request.Key3, request.Key4,
                    request.Key5, request.Key6, request.Key7, request.Key8
                },
                Weight = request.Weight,
                Build = request.Build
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
        public static int ApplyPending(Func<string, ulong[], float, float, string> applier)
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
                    reason = applier(item.HeroId, item.Keys, item.Weight, item.Build);
                }
                catch (Exception e)
                {
                    reason = e.GetType().Name + ": " + e.Message;
                }

                bool ok = string.IsNullOrEmpty(reason);
                Transport.TrySendToPeer(item.Peer, new AppearanceResponse
                {
                    HeroId = item.HeroId,
                    Ok = ok,
                    Reason = ok ? string.Empty : reason
                });

                Action<string> info = _info;
                if (info != null)
                {
                    info("[appearance] 处理外观请求 " + item.HeroId + " -> "
                        + (ok ? "ok" : ("失败：" + reason)));
                }
            }
            return batch.Length;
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
            _clientInstalled = Transport.Subscribe<AppearanceResponse>(OnResponse, "appearance-client");
            if (_clientInstalled && info != null)
            {
                info("[appearance] 客户端已订阅外观应答");
            }
            return _clientInstalled;
        }

        private static void OnResponse(object peer, AppearanceResponse response)
        {
            if (response == null || string.IsNullOrEmpty(response.HeroId))
            {
                return;
            }
            lock (Gate)
            {
                if (response.Ok)
                {
                    Applied.Add(response.HeroId);
                }
                else
                {
                    Failures.Add(response.HeroId + "|" + (response.Reason ?? string.Empty));
                }
            }
        }

        /// <summary>游戏线程：取走「服务端已应用」的英雄 id（取完即清空）。</summary>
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

        public static bool Request(string heroId, ulong[] keys, float weight, float build)
        {
            if (string.IsNullOrEmpty(heroId) || keys == null || keys.Length < 8)
            {
                return false;
            }
            return Transport.TrySendToServer(new AppearanceRequest
            {
                HeroId = heroId,
                Key1 = keys[0],
                Key2 = keys[1],
                Key3 = keys[2],
                Key4 = keys[3],
                Key5 = keys[4],
                Key6 = keys[5],
                Weight = weight,
                Build = build
            });
        }

        /// <summary>会话重建：清订阅标记与待处理队列（缓存的是英雄 id，换服后本来就无效）。</summary>
        public static void Reset()
        {
            lock (Gate)
            {
                _serverInstalled = false;
                _clientInstalled = false;
                Queue.Clear();
                Applied.Clear();
                Failures.Clear();
            }
        }
    }
}
