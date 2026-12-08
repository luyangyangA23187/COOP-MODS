using System;
using System.Collections.Generic;

namespace CoopBridge
{
    /// <summary>跨存档静态状态必须登记 OnReset，并在会话开始、结束和新游戏时统一清理。</summary>
    internal static class Session
    {
        private static readonly object Gate = new object();
        private static readonly List<KeyValuePair<string, Action>> Resets =
            new List<KeyValuePair<string, Action>>();

        private static int _generation;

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

        public static void NotifyNewGame(string reason)
        {
            ResetAll("new-game:" + reason);
        }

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
