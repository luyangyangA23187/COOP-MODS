using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace LivingCharacters
{
    /// <summary>
    /// 「改外观」的联机那一半（客户端）：
    ///
    ///   - 有 Coop：把结果发 `AppearanceRequest` 给服务端，**客户端自己不写**——
    ///     Coop 的 hero 同步是服务端权威的，客户端写只会在 Coop 客户端日志里留一条
    ///     "Client updated managed ..." 然后不广播（队友看不到、读档还原）。
    ///   - 没 Coop（单机）：直接本地写，行为和第一版一致。
    ///
    /// 回包到达时（服务端已经写完并广播，Coop 的自动同步会把三个属性送到这台客户端），
    /// 再调当时的回调刷新界面（家族成员列表 / 头像）。
    /// </summary>
    internal static class AppearanceSync
    {
        private const int TimeoutMs = 20000;

        private static readonly object Gate = new object();
        private static readonly Dictionary<string, Action> Pending = new Dictionary<string, Action>(StringComparer.Ordinal);
        private static readonly Dictionary<string, int> PendingAt = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>提交一次外观修改。返回 true 表示已经交给服务端（或单机已经写完）。</summary>
        public static bool Submit(Hero hero, BodyProperties body, Action onApplied)
        {
            if (hero == null)
            {
                return false;
            }
            if (string.IsNullOrEmpty(hero.StringId))
            {
                return false;
            }

            if (!Env.IsCoopLoaded)
            {
                AppearanceEditor.ApplyLocal(hero, body);
                if (onApplied != null)
                {
                    onApplied();
                }
                return true;
            }

            ulong[] keys =
            {
                body.KeyPart1, body.KeyPart2, body.KeyPart3, body.KeyPart4,
                body.KeyPart5, body.KeyPart6, body.KeyPart7, body.KeyPart8
            };

            if (!IpcBridge.RequestAppearance(hero.StringId, keys, body.Weight, body.Build))
            {
                Log.Warn("[appearance] 外观请求发不出去（IPC 没就绪 / 还没连上服务端），这次没有改");
                AppearanceEditor.Notify("没连上服务端，外观没有改。");
                return false;
            }

            lock (Gate)
            {
                Pending[hero.StringId] = onApplied;
                PendingAt[hero.StringId] = Environment.TickCount;
            }
            Log.Info("[appearance] 已提交外观修改，等服务端确认：" + hero.StringId);
            AppearanceEditor.Notify("已提交，等服务端确认外观…");
            return true;
        }

        /// <summary>客户端每帧调用（游戏线程）。</summary>
        public static void Tick()
        {
            string[] applied = IpcBridge.DrainAppearanceApplied();
            for (int i = 0; i < applied.Length; i++)
            {
                Complete(applied[i], true, null);
            }

            string[] failures = IpcBridge.DrainAppearanceFailures();
            for (int i = 0; i < failures.Length; i++)
            {
                string item = failures[i] ?? string.Empty;
                int split = item.IndexOf('|');
                string heroId = split < 0 ? item : item.Substring(0, split);
                string reason = split < 0 ? string.Empty : item.Substring(split + 1);
                Complete(heroId, false, reason);
            }

            ExpireStale();
        }

        private static void Complete(string heroId, bool ok, string reason)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return;
            }

            Action callback = null;
            lock (Gate)
            {
                if (Pending.TryGetValue(heroId, out callback))
                {
                    Pending.Remove(heroId);
                }
                PendingAt.Remove(heroId);
            }

            if (ok)
            {
                Log.Info("[appearance] 服务端已应用外观：" + heroId);
                AppearanceEditor.Notify("外观已更新。");
                if (callback != null)
                {
                    try
                    {
                        callback();
                    }
                    catch (Exception e)
                    {
                        Log.Warn("[appearance] 应用后的刷新回调抛异常：" + e.Message);
                    }
                }
            }
            else
            {
                Log.Warn("[appearance] 服务端拒绝外观修改：" + heroId + " | " + reason);
                AppearanceEditor.Notify(string.IsNullOrEmpty(reason) ? "外观没有改成。" : "外观没有改成：" + reason);
            }
        }

        /// <summary>服务端一直没回（掉线/没处理）：别把回调永远挂在表里。</summary>
        private static void ExpireStale()
        {
            if (Pending.Count == 0)
            {
                return;
            }

            List<string> expired = null;
            int now = Environment.TickCount;
            lock (Gate)
            {
                foreach (KeyValuePair<string, int> pair in PendingAt)
                {
                    if (unchecked(now - pair.Value) >= TimeoutMs)
                    {
                        if (expired == null)
                        {
                            expired = new List<string>();
                        }
                        expired.Add(pair.Key);
                    }
                }
                if (expired == null)
                {
                    return;
                }
                for (int i = 0; i < expired.Count; i++)
                {
                    Pending.Remove(expired[i]);
                    PendingAt.Remove(expired[i]);
                }
            }

            for (int i = 0; i < expired.Count; i++)
            {
                Log.Warn("[appearance] 等不到服务端回包（" + (TimeoutMs / 1000) + " 秒）：" + expired[i]);
            }
            AppearanceEditor.Notify("服务端没有回应，外观可能没改成（看日志）。");
        }
    }
}
