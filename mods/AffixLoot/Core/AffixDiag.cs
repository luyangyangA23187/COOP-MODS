using System;
using System.Collections.Generic;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>战役模型会每帧按队伍调用，同 tag 日志必须限次。</summary>
    internal static class AffixDiag
    {
        private static readonly Dictionary<string, int> Budget =
            new Dictionary<string, int>(StringComparer.Ordinal);

        private static readonly object Sync = new object();

        public static void Sample(string tag, string message, int times = 2)
        {
            if (string.IsNullOrEmpty(tag))
            {
                return;
            }

            try
            {
                lock (Sync)
                {
                    int left;
                    if (!Budget.TryGetValue(tag, out left))
                    {
                        left = times;
                    }
                    if (left <= 0)
                    {
                        return;
                    }
                    Budget[tag] = left - 1;
                }

                Log.Info(message);
            }
            catch
            {
                // ignore
            }
        }

        public static void Reset()
        {
            lock (Sync)
            {
                Budget.Clear();
            }
        }
    }
}
