using System;
using System.Collections.Generic;

namespace LivingCharacters
{
    /// <summary>
    /// 自定义性格特质（对应 PersonalityMatters 的 28 个 `pm_*`）。
    ///
    /// **和 PM 的差别只有一个：分配方式。**
    /// - PM：随机抽完存进它自己的存档，一生命运固定，还能被事件增删；
    /// - 我们：旧档沿用 `Hero.StringId` 哈希；新档由服务端保存并下发一个世界种子，
    ///   再用 `世界种子 + StringId + 算法版本` 确定性抽取。只同步几个字段，不逐英雄传数据。
    ///
    /// 数值逐条照抄 PM 的 `TraitVectorSystem.CustomVectors`，一位没改。
    /// 一个人通常 2~4 个，单维最高 ±0.45 —— 这一层才是 PM 性格范围能到 ±0.8 的主因。
    /// </summary>
    internal static class PersonalityTraits
    {
        private struct Entry
        {
            public string Id;
            public string Name;
            public PersonalityVector Vector;
        }

        private static readonly Entry[] All =
        {
            E("pm_strategist", "战略家", new PersonalityVector
            { Combat = 0.4f, Defensiveness = 0.1f, Diplomacy = 0.1f, Economy = 0.05f }),
            E("pm_berserker", "莽夫", new PersonalityVector
            { Aggression = 0.4f, Combat = 0.2f, RiskTaking = 0.3f, Defensiveness = -0.2f, Economy = -0.1f, Mercy = -0.1f }),
            E("pm_defender", "防御大师", new PersonalityVector
            { Defensiveness = 0.4f, Loyalty = 0.15f, Aggression = -0.1f, Combat = 0.1f }),
            E("pm_diplomat", "外交家", new PersonalityVector
            { Diplomacy = 0.4f, Social = 0.2f, Aggression = -0.2f, Economy = 0.1f }),
            E("pm_conqueror", "征服者", new PersonalityVector
            { Aggression = 0.35f, RiskTaking = 0.2f, Loyalty = -0.2f, Economy = 0.1f, Combat = 0.1f }),
            E("pm_guardian", "守护者", new PersonalityVector
            { Defensiveness = 0.2f, Loyalty = 0.3f, Mercy = 0.2f, Aggression = -0.1f, Social = 0.1f }),
            E("pm_raider", "掠夺者", new PersonalityVector
            { Raiding = 0.4f, Aggression = 0.15f, Economy = 0.15f, Defensiveness = -0.1f, Mercy = -0.15f }),
            E("pm_tactician", "战术家", new PersonalityVector
            { Combat = 0.3f, RiskTaking = 0.15f, Diplomacy = 0.1f, Defensiveness = 0.05f }),
            E("pm_coward", "懦夫", new PersonalityVector
            { Defensiveness = 0.2f, RiskTaking = -0.4f, Aggression = -0.2f, Combat = -0.1f, Loyalty = -0.1f }),
            E("pm_legend", "传奇", new PersonalityVector
            { Aggression = 0.15f, Defensiveness = 0.15f, Diplomacy = 0.15f, Economy = 0.15f, Social = 0.15f, Combat = 0.25f, RiskTaking = 0.1f, Loyalty = 0.1f, Mercy = 0.1f, Raiding = 0.05f }),
            E("pm_schemer", "阴谋家", new PersonalityVector
            { Diplomacy = 0.3f, Loyalty = -0.3f, Raiding = 0.1f, Economy = 0.15f, RiskTaking = 0.1f }),
            E("pm_ironwill", "钢铁意志", new PersonalityVector
            { Combat = 0.2f, Loyalty = 0.2f, RiskTaking = 0.15f, Defensiveness = 0.1f }),
            E("pm_ruthless", "冷酷", new PersonalityVector
            { Raiding = 0.2f, Mercy = -0.3f, Aggression = 0.15f, Social = -0.15f, Combat = 0.05f }),
            E("pm_benevolent", "仁厚", new PersonalityVector
            { Mercy = 0.3f, Social = 0.3f, Economy = -0.1f, Loyalty = 0.1f, Diplomacy = 0.1f }),
            E("pm_ambitious", "野心家", new PersonalityVector
            { Aggression = 0.2f, RiskTaking = 0.2f, Loyalty = -0.2f, Economy = 0.1f, Diplomacy = 0.05f }),
            E("pm_loyalguard", "忠诚卫士", new PersonalityVector
            { Loyalty = 0.4f, Defensiveness = 0.15f, Mercy = 0.15f, Social = 0.1f, Aggression = -0.05f }),
            E("pm_miser", "守财奴", new PersonalityVector
            { Economy = 0.4f, Social = -0.2f, Aggression = -0.1f, Loyalty = -0.1f, Defensiveness = 0.1f }),
            E("pm_veteran", "老兵", new PersonalityVector
            { Combat = 0.2f, Defensiveness = 0.1f, Economy = 0.1f, Loyalty = 0.1f, RiskTaking = -0.05f }),
            E("pm_paranoid", "多疑", new PersonalityVector
            { Defensiveness = 0.25f, Diplomacy = -0.25f, Loyalty = -0.15f, Social = -0.15f, RiskTaking = -0.1f, Aggression = 0.05f }),
            E("pm_heroic", "豪爽", new PersonalityVector
            { Social = 0.3f, Aggression = 0.15f, RiskTaking = 0.15f, Loyalty = 0.1f, Economy = -0.15f, Mercy = 0.1f }),
            E("pm_hesitant", "犹豫", new PersonalityVector
            { Defensiveness = 0.25f, Aggression = -0.25f, RiskTaking = -0.3f, Combat = -0.1f, Diplomacy = 0.05f }),
            E("pm_devoted", "忠诚", new PersonalityVector
            { Loyalty = 0.45f, Defensiveness = 0.1f, Mercy = 0.1f, Social = 0.1f, Aggression = -0.05f, Raiding = -0.1f }),
            E("pm_just", "公正无私", new PersonalityVector
            { Mercy = 0.3f, Loyalty = 0.2f, Social = 0.2f, Diplomacy = 0.15f, Raiding = -0.35f, Aggression = -0.05f, Economy = -0.05f }),
            E("pm_chivalrous", "侠义", new PersonalityVector
            { Mercy = 0.2f, Social = 0.15f, Aggression = 0.15f, RiskTaking = 0.2f, Loyalty = 0.1f, Raiding = -0.15f, Combat = 0.1f }),
            E("pm_vengeful", "复仇者", new PersonalityVector
            { Aggression = 0.25f, RiskTaking = 0.15f, Mercy = -0.25f, Loyalty = -0.1f, Social = -0.1f, Combat = 0.1f }),
            E("pm_grateful", "报恩者", new PersonalityVector
            { Loyalty = 0.25f, Social = 0.2f, Mercy = 0.15f, Defensiveness = 0.1f, Aggression = -0.05f }),
            E("pm_traitor", "叛徒", new PersonalityVector
            { Loyalty = -0.45f, Diplomacy = 0.15f, Raiding = 0.1f, Aggression = 0.1f, Social = -0.15f, Mercy = -0.1f, RiskTaking = 0.15f }),
            E("pm_spymaster", "间谍大师", new PersonalityVector
            { Diplomacy = 0.25f, Economy = 0.15f, Social = 0.1f, Loyalty = -0.15f, Raiding = 0.05f, RiskTaking = 0.1f, Combat = 0.05f })
        };

        private static Entry E(string id, string name, PersonalityVector vector)
        {
            return new Entry { Id = id, Name = name, Vector = vector };
        }

        /// <summary>
        /// 稀有度权重，照抄 PM `CustomTraits` 里的 `Rarity`（`pm_legend` 只有 0.01、叛徒/谍王 0.05）。
        /// PM 用的是「累加后和随机数比」，总和超过 1 时尾部永远抽不到；
        /// 我们改成**归一化加权抽样**（同一个意图，但分布不会失真）。
        /// </summary>
        private static readonly Dictionary<string, float> Rarity =
            new Dictionary<string, float>(StringComparer.Ordinal)
            {
                { "pm_strategist", 0.08f }, { "pm_berserker", 0.12f }, { "pm_defender", 0.10f },
                { "pm_diplomat", 0.08f }, { "pm_conqueror", 0.06f }, { "pm_guardian", 0.10f },
                { "pm_raider", 0.12f }, { "pm_tactician", 0.08f }, { "pm_coward", 0.10f },
                { "pm_legend", 0.01f }, { "pm_schemer", 0.07f }, { "pm_ironwill", 0.09f },
                { "pm_ruthless", 0.10f }, { "pm_benevolent", 0.08f }, { "pm_ambitious", 0.09f },
                { "pm_loyalguard", 0.08f }, { "pm_miser", 0.10f }, { "pm_veteran", 0.07f },
                { "pm_paranoid", 0.10f }, { "pm_heroic", 0.10f }, { "pm_hesitant", 0.10f },
                { "pm_devoted", 0.08f }, { "pm_just", 0.06f }, { "pm_chivalrous", 0.07f },
                { "pm_vengeful", 0.09f }, { "pm_grateful", 0.08f }, { "pm_traitor", 0.05f },
                { "pm_spymaster", 0.05f }
            };

        private static float WeightOf(string id)
        {
            float weight;
            return Rarity.TryGetValue(id, out weight) ? weight : 0.08f;
        }

        public static int Count
        {
            get { return All.Length; }
        }

        /// <summary>这一组标签对该英雄性格向量的合计偏移。</summary>
        public static void AddTo(ref PersonalityVector v, string heroId)
        {
            List<string> ids = GetIds(heroId);
            for (int i = 0; i < ids.Count; i++)
            {
                PersonalityVector delta;
                if (TryGetVector(ids[i], out delta))
                {
                    v = v + delta;
                }
            }
        }

        /// <summary>百科上显示的「特质」行文本（中文名，顿号分隔）。</summary>
        public static string Describe(string heroId)
        {
            List<string> ids = GetIds(heroId);
            if (ids.Count == 0)
            {
                return string.Empty;
            }

            string result = string.Empty;
            for (int i = 0; i < ids.Count; i++)
            {
                if (i > 0)
                {
                    result += "、";
                }
                result += NameOf(ids[i]);
            }
            return result;
        }

        /// <summary>
        /// 确定性抽取：同一战役内结果固定。Legacy 只用 StringId；Seeded 混入服务端世界种子。
        /// 数量照 PM 的思路：基准 2 个，再按哈希掷两次，最终 2~4 个。
        /// </summary>
        /// <summary>最多抽 4 个标签（PM 是 2~4）。</summary>
        private const int MaxPicks = 4;

        public static List<string> GetIds(string heroId)
        {
            List<string> result = new List<string>();
            string[] buffer = new string[MaxPicks];
            int count = FillIds(heroId, buffer);
            for (int i = 0; i < count; i++)
            {
                result.Add(buffer[i]);
            }
            return result;
        }

        /// <summary>
        /// 这个英雄有没有某个标签。给公式表用（决策后置每 tick 都会问几次），
        /// 所以走定长缓冲，不建 List；结果和 <see cref="GetIds"/> 完全一致。
        /// </summary>
        public static bool HasTag(string heroId, string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }
            string[] buffer = new string[MaxPicks];
            int count = FillIds(heroId, buffer);
            for (int i = 0; i < count; i++)
            {
                if (string.Equals(buffer[i], id, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>确定性抽签的实现：填进 buffer，返回个数（buffer 长度须 ≥ MaxPicks）。</summary>
        private static int FillIds(string heroId, string[] buffer)
        {
            if (string.IsNullOrEmpty(heroId) || All.Length == 0 || buffer == null)
            {
                return 0;
            }

            string material = PersonalityState.Material(heroId);
            if (string.IsNullOrEmpty(material))
            {
                return 0;
            }
            int h = Hash(material, 0x5BF03635);

            int count = 2;
            if (((h >> 8) & 0xFF) < 90)
            {
                count++;
            }
            if (((h >> 16) & 0xFF) < 45)
            {
                count++;
            }
            if (count > MaxPicks)
            {
                count = MaxPicks;
            }

            int filled = 0;
            for (int i = 0; i < count; i++)
            {
                string pick = PickWeighted(h, i, buffer, filled);
                if (!string.IsNullOrEmpty(pick))
                {
                    buffer[filled++] = pick;
                }
            }
            return filled;
        }

        private static bool Used(string[] buffer, int count, string id)
        {
            for (int i = 0; i < count; i++)
            {
                if (string.Equals(buffer[i], id, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>按稀有度归一化抽一个没抽过的标签（确定性：同一个 h/i 永远同一个结果）。</summary>
        private static string PickWeighted(int h, int round, string[] used, int usedCount)
        {
            float total = 0f;
            for (int i = 0; i < All.Length; i++)
            {
                if (!Used(used, usedCount, All[i].Id))
                {
                    total += WeightOf(All[i].Id);
                }
            }
            if (total <= 0f)
            {
                return null;
            }

            // 用哈希派生一个 [0,1) 的确定性随机数
            uint bits = (uint)(h + round * 0x9E3779B1);
            bits ^= bits << 13;
            bits ^= bits >> 17;
            bits ^= bits << 5;
            float roll = (bits % 100000u) / 100000f * total;

            float cumulative = 0f;
            for (int i = 0; i < All.Length; i++)
            {
                string id = All[i].Id;
                if (Used(used, usedCount, id))
                {
                    continue;
                }
                cumulative += WeightOf(id);
                if (roll < cumulative)
                {
                    return id;
                }
            }
            return null;
        }

        public static bool TryGetVector(string id, out PersonalityVector vector)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (string.Equals(All[i].Id, id, StringComparison.Ordinal))
                {
                    vector = All[i].Vector;
                    return true;
                }
            }
            vector = new PersonalityVector();
            return false;
        }

        public static string NameOf(string id)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (string.Equals(All[i].Id, id, StringComparison.Ordinal))
                {
                    return All[i].Name;
                }
            }
            return id ?? string.Empty;
        }

        /// <summary>FNV-1a，和抖动用的是同一套哈希（避免依赖 string.GetHashCode，跨进程会变）。</summary>
        private static int Hash(string text, int seed)
        {
            unchecked
            {
                uint hash = 2166136261u ^ (uint)seed;
                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash *= 16777619u;
                }
                return (int)(hash & 0x7FFFFFFF);
            }
        }
    }
}
