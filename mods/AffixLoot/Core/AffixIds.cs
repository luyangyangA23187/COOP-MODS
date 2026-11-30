using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace AffixLoot
{
    /// <summary>
    /// 词缀 ItemModifier 的 id 约定。两种形态：
    ///
    ///   单条  al_&lt;词缀id&gt;_r&lt;稀有度&gt;_&lt;物品组&gt;
    ///         例：al_sharp_r3_sword、al_command_r8_cloth_unarmoured
    ///   组合  al_c_&lt;物品组&gt;_r&lt;稀有度&gt;_&lt;词缀1&gt;_&lt;词缀2&gt;…
    ///         例：al_c_sword_r5_balanced_fine_sharp = 橙色的平衡·精良·锋锐
    ///         词缀的顺序固定按 affix_defs.xml 里出现的先后，不按玩家的点击顺序，
    ///         否则同一个组合会有多个 id，调池子顺序时还会让老存档的词缀变白板。
    ///
    /// 为什么不用随机 id：存档里只存这个字符串，双端也靠它对齐；id 必须是纯函数，
    /// 构建脚本和运行时算出来要一模一样。
    ///
    /// 解析时物品组名里有下划线（cloth_unarmoured / cheap_weapon / spear_dart_throwing），
    /// 从右往左切会切错，从左往右遇到第一个 "_r数字_" 才是边界。
    /// </summary>
    internal static class AffixIds
    {
        public const string Prefix = "al_";

        private const string ComboPrefix = "al_c_";

        private static readonly Regex SinglePattern = new Regex(
            @"^al_(?!c_)(?<affix>.+?)_r(?<rarity>\d+)_(?<group>.+)$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex ComboPattern = new Regex(
            @"^al_c_(?<group>[a-z_]+?)_r(?<rarity>\d+)_(?<parts>[a-z0-9]+(?:_[a-z0-9]+)*)$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static string Build(string affixId, int rarityLevel, string group)
        {
            return Prefix + affixId + "_r" + rarityLevel + "_" + group;
        }

        public static string BuildCombo(string group, int rarityLevel, IList<string> affixIds)
        {
            if (string.IsNullOrEmpty(group) || affixIds == null || affixIds.Count == 0)
            {
                return null;
            }

            return ComboPrefix + group + "_r" + rarityLevel + "_" + string.Join("_", ToArray(affixIds));
        }

        public static bool IsCombo(string modifierId)
        {
            return !string.IsNullOrEmpty(modifierId)
                && modifierId.StartsWith(ComboPrefix, StringComparison.Ordinal);
        }

        /// <summary>解析单条 id（组合 id 一律返回 false，交给 TryParseCombo）。</summary>
        public static bool TryParse(string modifierId, out string affixId, out int rarityLevel, out string group)
        {
            affixId = null;
            rarityLevel = 0;
            group = null;

            if (string.IsNullOrEmpty(modifierId) || !modifierId.StartsWith(Prefix, StringComparison.Ordinal))
            {
                return false;
            }

            Match m = SinglePattern.Match(modifierId);
            if (!m.Success)
            {
                return false;
            }

            if (!int.TryParse(m.Groups["rarity"].Value, out rarityLevel) || rarityLevel <= 0)
            {
                return false;
            }

            affixId = m.Groups["affix"].Value;
            group = m.Groups["group"].Value;
            return !string.IsNullOrEmpty(affixId) && !string.IsNullOrEmpty(group);
        }

        /// <summary>解析组合 id → 参与组合的词缀 id 列表 + 档位 + 物品组。</summary>
        public static bool TryParseCombo(string modifierId, out string[] affixIds, out int rarityLevel, out string group)
        {
            affixIds = null;
            rarityLevel = 0;
            group = null;

            if (!IsCombo(modifierId))
            {
                return false;
            }

            Match m = ComboPattern.Match(modifierId);
            if (!m.Success)
            {
                return false;
            }

            if (!int.TryParse(m.Groups["rarity"].Value, out rarityLevel) || rarityLevel <= 0)
            {
                return false;
            }

            group = m.Groups["group"].Value;
            affixIds = m.Groups["parts"].Value.Split('_');
            return affixIds.Length > 0 && !string.IsNullOrEmpty(group);
        }

        public static bool LooksLikeOurs(string modifierId)
        {
            return !string.IsNullOrEmpty(modifierId) && modifierId.StartsWith(Prefix, StringComparison.Ordinal);
        }

        private static string[] ToArray(IList<string> list)
        {
            string[] arr = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                arr[i] = list[i];
            }
            return arr;
        }
    }
}
