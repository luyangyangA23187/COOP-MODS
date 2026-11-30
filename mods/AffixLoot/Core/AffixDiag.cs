using System;
using System.Collections.Generic;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>
    /// 少量、带节流的信息级日志，专门回答「这条词缀到底生效了吗」。
    ///
    /// 战役模型（队伍上限/视野/战利品数量…）每帧、每支队伍都会被问很多次，
    /// 直接打日志会刷屏，所以同一个 tag 只打 times 次，之后静默；重置只在读档/新战役时做。
    /// </summary>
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
                // 诊断日志绝不能影响游戏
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
