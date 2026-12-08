using System;
using System.Collections.Generic;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>额外加成异常必须退回原版值且只记一次；这些方法每帧每兵调用，try/catch 必须内联以避免辅助方法分配。</summary>
    internal static class ModelErrors
    {
        private static readonly HashSet<string> Reported = new HashSet<string>();
        private static readonly object Gate = new object();

        public static void Report(string where, Exception e)
        {
            bool first;
            lock (Gate)
            {
                first = Reported.Add(where);
            }
            if (!first)
            {
                return;
            }

            Log.Error("[model] " + where + " 编队光环加成失败（本项按无加成处理，原版数值照常）: " + e);
        }
    }
}