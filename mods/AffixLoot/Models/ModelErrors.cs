using System;
using System.Collections.Generic;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>
    /// 包装模型里的"额外加成"一旦抛异常，会让整帧的构造/更新中断，游戏直接 0xe0434352 退出。
    /// 这里统一兜住：原版算出来的值照常返回，只把这个位置的异常写一次日志。
    /// 用 try/catch 内联在调用点而不是 lambda 包装，是因为这些方法每帧每兵都会调，不能分配。
    /// </summary>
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