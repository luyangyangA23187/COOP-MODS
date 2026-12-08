using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    /// <summary>高频评分/工资查询会每 tick 反复调用；日志必须按键限频，避免刷爆。</summary>
    internal static class AiLog
    {
        private static readonly Dictionary<string, float> Last =
            new Dictionary<string, float>(StringComparer.Ordinal);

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
