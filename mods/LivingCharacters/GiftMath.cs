using System;

namespace LivingCharacters
{
    /// <summary>玩家送礼的四档金额与基准好感。PM 没有玩家向领主送礼的渠道，这里是本地设计：
    /// 越贵单价越不划算，好感上限由 PersonalityModifiers.GiftRelation 压到 20。</summary>
    internal static class GiftMath
    {
        /// <summary>三天冷却（游戏小时）。双端一致，客户端只用它置灰选项。</summary>
        public const int CooldownHours = 72;

        /// <summary>四档金额（第纳尔）；客户端只提供这四档，服务端也只认这四档。</summary>
        public static readonly int[] Tiers = { 10000, 50000, 100000, 200000 };

        /// <summary>四档的基准好感：2 / 5 / 8 / 12。</summary>
        public static readonly int[] Bases = { 2, 5, 8, 12 };

        public static bool TryIndex(int amount, out int index)
        {
            index = -1;
            for (int i = 0; i < Tiers.Length; i++)
            {
                if (Tiers[i] == amount)
                {
                    index = i;
                    return true;
                }
            }
            return false;
        }

        public static int BasePoints(int index)
        {
            if (index < 0)
            {
                return 0;
            }
            return index < Bases.Length ? Bases[index] : Bases[Bases.Length - 1];
        }

        /// <summary>金额文案（带千分位），对话与回执共用。</summary>
        public static string Label(int amount)
        {
            return amount.ToString("N0");
        }

        /// <summary>对话选项文案；档位固定所以是静态串。</summary>
        public static string OptionText(int index)
        {
            return "这些钱你拿去用吧。（" + Label(Tiers[index]) + " 第纳尔）";
        }
    }
}
