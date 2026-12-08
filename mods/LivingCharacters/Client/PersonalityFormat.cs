using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    internal static class PersonalityFormat
    {
        /// <summary>统一两位小数（文化无关，避免中文系统输出逗号小数点）。</summary>
        public static string Number(float value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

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

        public static string TagText(List<string> tags)
        {
            string text = TagsToChinese(tags);
            return string.IsNullOrEmpty(text) ? "无明显倾向" : text;
        }

        public static string Summary(Hero hero)
        {
            if (!PersonalityState.Ready)
            {
                return "性情：等待服务端同步…";
            }
            return "性情：" + PersonalityCalculator.GetCombined(hero)
                + "（" + TagText(PersonalityCalculator.GetTags(hero)) + "）";
        }

        /// <summary>系数与服务端共用 PersonalityModifiers（PM 公式）；PM 档位可远超 ±15%，故这里 ±10% 内才算中立。</summary>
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

        public static string StatsLineOne(PersonalityVector v)
        {
            return "攻 " + Number(v.Aggression) + " · 守 " + Number(v.Defensiveness)
                + " · 掠 " + Number(v.Raiding) + " · 交 " + Number(v.Diplomacy)
                + " · 经 " + Number(v.Economy);
        }

        public static string StatsLineTwo(PersonalityVector v)
        {
            return "社 " + Number(v.Social) + " · 武 " + Number(v.Combat)
                + " · 险 " + Number(v.RiskTaking) + " · 忠 " + Number(v.Loyalty)
                + " · 仁 " + Number(v.Mercy);
        }
    }
}
