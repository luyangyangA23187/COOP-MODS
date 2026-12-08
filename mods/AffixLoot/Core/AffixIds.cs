using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace AffixLoot
{
    /// <summary>
    /// id 形状：单条 al_&lt;词缀id&gt;_r&lt;稀有度&gt;_&lt;物品组&gt;，组合 al_c_&lt;物品组&gt;_r&lt;稀有度&gt;_&lt;词缀…&gt;。
    /// 组合顺序按 affix_defs.xml，解析只能以第一个 "_r数字_" 为界（组名含下划线）；存档、双端与构建脚本必须算出相同 id。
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
