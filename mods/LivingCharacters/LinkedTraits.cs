using System;

namespace LivingCharacters
{
    /// <summary>PM 1.0.4 `InternalLinkedTraitCatalog` 里可随机分配的 19 条联动特质（权重 5/4/3，合计 80）。
    /// 和 pm_* 一样是虚拟特质：65% 的英雄额外一条，单维最多 ±0.18。PM 用 `MBRandom`，这里按同一份世界种子派生，双端一致。</summary>
    internal static class LinkedTraits
    {
        private struct Entry
        {
            public string Name;
            public float Weight;
            public PersonalityVector Vector;
        }

        private static readonly Entry[] All =
        {
            E("风流", 5f, new PersonalityVector
            { Social = 0.12f, RiskTaking = 0.08f, Mercy = -0.04f }),
            E("贞洁", 5f, new PersonalityVector
            { Mercy = 0.08f, Loyalty = 0.10f, Social = -0.04f }),
            E("宽恕", 5f, new PersonalityVector
            { Mercy = 0.18f, Diplomacy = 0.08f, Aggression = -0.08f }),
            E("记仇", 4f, new PersonalityVector
            { Aggression = 0.14f, RiskTaking = 0.08f, Mercy = -0.14f }),
            E("忠诚", 5f, new PersonalityVector
            { Loyalty = 0.18f, Diplomacy = 0.06f, RiskTaking = -0.04f }),
            E("多疑", 4f, new PersonalityVector
            { Defensiveness = 0.12f, Diplomacy = -0.12f, Social = -0.08f }),
            E("知足", 5f, new PersonalityVector
            { Diplomacy = 0.08f, Defensiveness = 0.06f, Aggression = -0.08f }),
            E("野心", 4f, new PersonalityVector
            { Aggression = 0.10f, RiskTaking = 0.10f, Loyalty = -0.08f }),
            E("狂信", 3f, new PersonalityVector
            { Loyalty = 0.10f, Diplomacy = -0.10f, Aggression = 0.04f }),
            E("善变", 4f, new PersonalityVector
            { Social = 0.04f, Loyalty = -0.10f, RiskTaking = 0.04f }),
            E("不忠", 3f, new PersonalityVector
            { Loyalty = -0.18f, Diplomacy = -0.04f, RiskTaking = 0.08f }),
            E("善交际", 5f, new PersonalityVector
            { Social = 0.16f, Diplomacy = 0.06f }),
            E("腼腆", 5f, new PersonalityVector
            { Social = -0.08f, Diplomacy = -0.03f, Defensiveness = 0.04f }),
            E("贪食", 4f, new PersonalityVector
            { Social = 0.05f, Economy = -0.04f }),
            E("节制", 4f, new PersonalityVector
            { Economy = 0.05f, Defensiveness = 0.04f }),
            E("轻信", 5f, new PersonalityVector
            { Social = 0.10f, Diplomacy = 0.06f, Defensiveness = -0.06f }),
            E("固执", 4f, new PersonalityVector
            { Loyalty = 0.04f, Diplomacy = -0.06f, Defensiveness = 0.06f }),
            E("优雅", 3f, new PersonalityVector
            { Social = 0.08f, Diplomacy = 0.06f }),
            E("粗鲁", 3f, new PersonalityVector
            { Social = -0.08f, Diplomacy = -0.06f })
        };

        /// <summary>PM `RandomTraitAssigner` 的 0.65：非儿童、非主英雄的英雄再多一条。</summary>
        private const float Chance = 0.65f;

        private static Entry E(string name, float weight, PersonalityVector vector)
        {
            return new Entry { Name = name, Weight = weight, Vector = vector };
        }

        public static void AddTo(ref PersonalityVector v, string heroId)
        {
            int index = Pick(heroId);
            if (index >= 0)
            {
                v = v + All[index].Vector;
            }
        }

        /// <summary>百科里跟 pm_* 一起显示；没抽到返回空串。</summary>
        public static string NameOf(string heroId)
        {
            int index = Pick(heroId);
            return index < 0 ? string.Empty : All[index].Name;
        }

        public static int Count
        {
            get { return All.Length; }
        }

        private static int Pick(string heroId)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return -1;
            }
            string material = PersonalityState.Material(heroId);
            if (string.IsNullOrEmpty(material))
            {
                return -1;
            }

            int h = PersonalityTraits.Hash(material, 0x4C4B5452);
            if (h % 1000 >= (int)(Chance * 1000f))
            {
                return -1;
            }

            float total = 0f;
            for (int i = 0; i < All.Length; i++)
            {
                total += All[i].Weight;
            }

            uint bits = (uint)(h + 0x9E3779B1);
            bits ^= bits << 13;
            bits ^= bits >> 17;
            bits ^= bits << 5;
            float roll = (bits % 100000u) / 100000f * total;

            float cumulative = 0f;
            for (int i = 0; i < All.Length; i++)
            {
                cumulative += All[i].Weight;
                if (roll < cumulative)
                {
                    return i;
                }
            }
            return All.Length - 1;
        }
    }
}
