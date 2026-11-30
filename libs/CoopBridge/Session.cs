using System;
using System.Collections.Generic;

namespace CoopBridge
{
    /// <summary>
    /// 会话生命周期。所有跨存档会残留的静态状态都必须在这里登记 Reset。
    ///
    /// 背景：审计里最大的一类 bug 都是"静态字段活过了存档/重连"（装备基准、
    /// 建模补丁标记、待处理队列、模型实例……），根因是没有统一的生命周期。
    /// 约定：模组在 SubModule 加载时 OnReset 登记，会话开始/结束/新游戏时统一跑一遍。
    /// </summary>
    internal static class Session
    {
        private static readonly object Gate = new object();
        private static readonly List<KeyValuePair<string, Action>> Resets =
            new List<KeyValuePair<string, Action>>();

        private static int _generation;

        /// <summary>每次 ResetAll 自增；缓存/反射结果可以拿它当失效依据。</summary>
        public static int Generation
        {
            get { return _generation; }
        }

        public static void OnReset(string name, Action reset)
        {
            if (reset == null)
            {
                return;
            }

            lock (Gate)
            {
                Resets.Add(new KeyValuePair<string, Action>(name ?? "?", reset));
            }
        }

        /// <summary>新战役 / 新会话开始前调用。</summary>
        public static void NotifyNewGame(string reason)
        {
            ResetAll("new-game:" + reason);
        }

        /// <summary>断线 / 回主菜单 / 退出前调用。</summary>
        public static void NotifyEnded(string reason)
        {
            ResetAll("session-end:" + reason);
        }

        public static int ResetAll(string reason)
        {
            KeyValuePair<string, Action>[] snapshot;
            lock (Gate)
            {
                _generation++;
                snapshot = Resets.ToArray();
            }

            CoopReflect.Invalidate();

            int ok = 0;
            for (int i = 0; i < snapshot.Length; i++)
            {
                try
                {
                    snapshot[i].Value();
                    ok++;
                }
                catch (Exception e)
                {
                    Log.Error("[session] reset 失败: " + snapshot[i].Key + " (" + reason + ")", e);
                }
            }

            Log.Info("[session] reset " + ok + "/" + snapshot.Length + " (" + reason + ") gen=" + _generation);
            return ok;
        }
    }
}
