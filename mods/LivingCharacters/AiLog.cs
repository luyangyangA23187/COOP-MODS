using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    /// <summary>
    /// 调试日志闸门。
    ///
    /// 为什么需要：`GetTargetScoreForFaction` / `GetTotalWage` 这类方法每 tick 会被成百上千次调用，
    /// `debug_log = true` 时逐次打印会把日志刷到 100MB+（2026-11-26 冒烟实测：10 分钟 105MB/实例）。
    /// 这里按「域 + 对象」去重，同一个 key 每 N 游戏小时只打一行。
    /// </summary>
    internal static class AiLog
    {
        private static readonly Dictionary<string, float> Last =
            new Dictionary<string, float>(StringComparer.Ordinal);

        /// <summary>配了 debug_log 且这个 key 距上次打印超过 hours 才返回 true。</summary>
        public static bool Allow(string key, float hours = 6f)
        {
            if (!Config.Current.DebugLog)
            {
                return false;
            }
            if (string.IsNullOrEmpty(key))
            {
                return true;
            }

            float now;
            try
            {
                now = (float)CampaignTime.Now.ToHours;
            }
            catch
            {
                return true;
            }

            float last;
            if (Last.TryGetValue(key, out last) && now - last < hours)
            {
                return false;
            }

            // 键会随英雄数增长，超了就清空重来（只是日志节流，丢了不心疼）。
            if (Last.Count > 20000)
            {
                Last.Clear();
            }
            Last[key] = now;
            return true;
        }

        public static void Reset()
        {
            Last.Clear();
        }
    }
}
