using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    /// <summary>
    /// 百科页展示性格用的文本格式。控件区块（<see cref="EncyclopediaSectionPatch"/>）和
    /// 纯文本兜底（<see cref="EncyclopediaPatch"/>）共用，避免两处各写一套标签翻译。
    /// </summary>
    internal static class PersonalityFormat
    {
        /// <summary>统一两位小数（文化无关，避免中文系统输出逗号小数点）。</summary>
        public static string Number(float value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        /// <summary>性情标签的英文 id → 中文。没登记过的原样返回，方便以后加标签。</summary>
        public static string TagsToChinese(List<string> tags)
        {
            if (tags == null || tags.Count == 0)
            {
                return string.Empty;
            }

            string result = string.Empty;
            for (int i = 0; i < tags.Count; i++)
            {
                if (i > 0)
                {
                    result += "、";
                }
                switch (tags[i])
                {
                    case "benevolent": result += "仁厚"; break;
                    case "ruthless": result += "冷酷"; break;
                    case "aggressive": result += "好战"; break;
                    case "cautious": result += "谨慎"; break;
                    case "vengeful": result += "记仇"; break;
                    case "generous": result += "慷慨"; break;
                    case "ambitious": result += "野心"; break;
                    case "loyal": result += "忠诚"; break;
                    default: result += tags[i]; break;
                }
            }
            return result;
        }

        /// <summary>标签串；一个都没有时给一句兜底文案（百科里不要留空括号）。</summary>
        public static string TagText(List<string> tags)
        {
            string text = TagsToChinese(tags);
            return string.IsNullOrEmpty(text) ? "无明显倾向" : text;
        }

        /// <summary>「性情：仁义之师（仁厚、忠诚）」。</summary>
        public static string Summary(Hero hero)
        {
            if (!PersonalityState.Ready)
            {
                return "性情：等待服务端同步…";
            }
            return "性情：" + PersonalityCalculator.GetCombined(hero)
                + "（" + TagText(PersonalityCalculator.GetTags(hero)) + "）";
        }

        /// <summary>
        /// 把一个决策乘数翻成「词（+8%）」这种一眼能懂的描述。
        /// 系数来自 <see cref="PersonalityModifiers"/>（PM 的公式），和**服务端真正用的**是同一份，
        /// 所以百科上写「激进 +80%」就是服务端实际乘的那个 1.80。
        ///
        /// PM 的档位比 ±15% 宽得多（劫掠能到 ×3），所以中立项的判定放宽到 ±10%。
        /// </summary>
        public static string Tendency(float factor, string high, string low)
        {
            if (float.IsNaN(factor) || float.IsInfinity(factor) || factor <= 0f)
            {
                return "—";
            }

            string word;
            if (factor >= 1.10f)
            {
                word = high;
            }
            else if (factor <= 0.90f)
            {
                word = low;
            }
            else
            {
                word = "中立";
            }

            int percent = (int)Math.Round((factor - 1f) * 100f);
            if (percent == 0)
            {
                return word;
            }
            return word + "（" + (percent > 0 ? "+" : string.Empty) + percent + "%）";
        }

        /// <summary>性格向量第一行：攻守掠交经。</summary>
        public static string StatsLineOne(PersonalityVector v)
        {
            return "攻 " + Number(v.Aggression) + " · 守 " + Number(v.Defensiveness)
                + " · 掠 " + Number(v.Raiding) + " · 交 " + Number(v.Diplomacy)
                + " · 经 " + Number(v.Economy);
        }

        /// <summary>性格向量第二行：社武险忠仁。</summary>
        public static string StatsLineTwo(PersonalityVector v)
        {
            return "社 " + Number(v.Social) + " · 武 " + Number(v.Combat)
                + " · 险 " + Number(v.RiskTaking) + " · 忠 " + Number(v.Loyalty)
                + " · 仁 " + Number(v.Mercy);
        }
    }
}
