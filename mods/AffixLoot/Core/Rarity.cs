using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace AffixLoot
{
    /// <summary>一个稀有度档位（蓝色/稀有/紫色/…/神话）。</summary>
    internal sealed class RarityTier
    {
        public int Level;
        public string Key;
        public string Name;
        public string ColorHex;
        public float Scale;
        public float Price;
        public float Weight;
        public string Quality;
        /// <summary>这一档的组合词缀由几条词缀组成（1 = 就是单条词缀）。附魔台按它决定要选几条。</summary>
        public int Pick;

        private Color _color;
        private bool _colorParsed;

        public Color Color
        {
            get
            {
                if (!_colorParsed)
                {
                    _colorParsed = true;
                    _color = ParseColor(ColorHex);
                }
                return _color;
            }
        }

        public static Color ParseColor(string hex)
        {
            // #RRGGBB；解析失败退回白色，绝不抛异常（颜色只影响观感）
            try
            {
                if (!string.IsNullOrEmpty(hex) && hex.Length >= 7 && hex[0] == '#')
                {
                    int r = int.Parse(hex.Substring(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    int g = int.Parse(hex.Substring(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    int b = int.Parse(hex.Substring(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    return new Color(r / 255f, g / 255f, b / 255f, 1f);
                }
            }
            catch
            {
                // ignore
            }
            return new Color(1f, 1f, 1f, 1f);
        }
    }

    /// <summary>稀有度表：从 affix_defs.xml 的 &lt;Rarities&gt; 读，构建脚本写 XML 时用的是同一份。</summary>
    internal static class RarityTable
    {
        private static readonly List<RarityTier> Tiers = new List<RarityTier>();
        private static readonly Dictionary<int, RarityTier> ByLevel = new Dictionary<int, RarityTier>();
        private static float _totalWeight;

        public static int Count
        {
            get { return Tiers.Count; }
        }

        public static IList<RarityTier> All
        {
            get { return Tiers; }
        }

        public static void Load(XmlNode raritiesNode)
        {
            Tiers.Clear();
            ByLevel.Clear();
            _totalWeight = 0f;

            if (raritiesNode == null)
            {
                return;
            }

            foreach (XmlNode node in raritiesNode.ChildNodes)
            {
                if (node.NodeType != XmlNodeType.Element || node.Name != "Rarity")
                {
                    continue;
                }

                RarityTier tier = new RarityTier();
                tier.Level = XmlUtil.ReadInt(node, "level", 0);
                tier.Key = XmlUtil.ReadString(node, "key");
                tier.Name = XmlUtil.ReadString(node, "name");
                tier.ColorHex = XmlUtil.ReadString(node, "color");
                tier.Scale = XmlUtil.ReadFloat(node, "scale", 1f);
                tier.Price = XmlUtil.ReadFloat(node, "price", 1f);
                tier.Weight = Math.Max(0f, XmlUtil.ReadFloat(node, "weight", 0f));
                tier.Quality = XmlUtil.ReadString(node, "quality");
                tier.Pick = Math.Max(1, XmlUtil.ReadInt(node, "pick", 1));

                if (tier.Level <= 0 || string.IsNullOrEmpty(tier.Name))
                {
                    continue;
                }

                ByLevel[tier.Level] = tier;
                Tiers.Add(tier);
                _totalWeight += tier.Weight;
            }

            Tiers.Sort(delegate (RarityTier a, RarityTier b) { return a.Level.CompareTo(b.Level); });
        }

        public static RarityTier Get(int level)
        {
            RarityTier tier;
            return ByLevel.TryGetValue(level, out tier) ? tier : null;
        }

        /// <summary>按权重摇一个档位。luck（0~1）会把高档位的权重按档位序号放大。</summary>
        public static RarityTier Roll(float luck)
        {
            int count = Tiers.Count;
            if (count == 0)
            {
                return null;
            }

            float[] weights = new float[count];
            float total = 0f;
            float span = count > 1 ? count - 1 : 1;
            for (int i = 0; i < count; i++)
            {
                float weight = Tiers[i].Weight;
                if (weight < 0f)
                {
                    weight = 0f;
                }
                if (luck > 0f)
                {
                    weight *= 1f + luck * 3f * (i / span);
                }
                weights[i] = weight;
                total += weight;
            }

            if (total <= 0f)
            {
                return Tiers[0];
            }

            float roll = MBRandom.RandomFloat * total;
            float accumulator = 0f;
            for (int i = 0; i < count; i++)
            {
                accumulator += weights[i];
                if (roll < accumulator)
                {
                    return Tiers[i];
                }
            }

            return Tiers[count - 1];
        }
    }
}