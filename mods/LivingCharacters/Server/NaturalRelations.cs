using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;

namespace LivingCharacters
{
    /// <summary>
    /// 后台关系演化（PM `NaturalRelationsBehavior`）：每天按配置生成配额，每小时把成对领主的关系
    /// 朝「血缘 / 原版特质 / 文化 / 家族 / 交情 / 记忆」推出的目标值推进 1 点，交 Coop 的关系补丁同步到客户端。
    /// </summary>
    internal static class NaturalRelations
    {
        private static readonly List<Hero> PendingA = new List<Hero>();
        private static readonly List<Hero> PendingB = new List<Hero>();
        private static readonly Dictionary<string, PersonalityVector> Vectors = new Dictionary<string, PersonalityVector>(StringComparer.Ordinal);
        private static int _cursor;
        private static int _points;
        private static float _carry;

        public static bool Ready
        {
            get { return Env.IsServer && Config.Current.Enable && Config.Current.AiEnable && Config.Current.AiNaturalRelations; }
        }

        public static int Pending
        {
            get { return Math.Max(0, PendingA.Count - _cursor); }
        }

        public static void OnDailyTick()
        {
            if (!Ready) return;
            try
            {
                if (_cursor < PendingA.Count) return;
                _carry += Math.Max(0f, Config.Current.AiNaturalRelationPointsPerYear) / 84f;
                if (_carry < 1f) return;
                int points = Math.Min(10, (int)_carry);
                if (points <= 0) return;
                _carry -= points;
                _points = points;
                Vectors.Clear();
                BuildPairs();
            }
            catch (Exception e)
            {
                Log.Error("[natural] daily failed", e);
            }
        }

        private const int PairsPerHour = 100;

        public static void OnHourlyTick()
        {
            if (!Ready || _points <= 0) return;
            int budget = PairsPerHour;
            while (budget-- > 0)
            {
                if (_cursor >= PendingA.Count)
                {
                    PendingA.Clear();
                    PendingB.Clear();
                    _cursor = 0;
                    _points = 0;
                    return;
                }

                Hero a = PendingA[_cursor];
                Hero b = PendingB[_cursor];
                _cursor++;
                try
                {
                    Drift(a, b, _points);
                }
                catch (Exception e)
                {
                    Log.Error("[natural] drift failed", e);
                }
            }

            if (_cursor >= PendingA.Count)
            {
                PendingA.Clear();
                PendingB.Clear();
                _cursor = 0;
                _points = 0;
            }
        }

        private static void Drift(Hero a, Hero b, int step)
        {
            if (a == null || b == null || a == b || !a.IsAlive || !b.IsAlive || step <= 0) return;
            int current = a.GetRelation(b);
            int target = Target(a, b);
            if (current == target) return;
            int delta = Math.Min(step, Math.Abs(target - current));
            int next = current + (target > current ? delta : -delta);
            if (next > 100) next = 100;
            if (next < -100) next = -100;
            a.SetPersonalRelation(b, next);
        }

        /// <summary>PM `NaturalTarget`：父母 +20；五条原版特质同向按较小绝对值 ×10；同文化 +10、异文化 -10；
        /// 同王国 +5、异王国 -5 且交战再 -15；性格相似度 ×5；交情/20 上限 +5；双方记忆好感 ×2.5 截 ±5。</summary>
        internal static int Target(Hero a, Hero b)
        {
            if (a == null || b == null) return 0;
            int target = 0;
            if (a.Father == b || a.Mother == b || b.Father == a || b.Mother == a) target += 20;
            target += TraitFactor(a, b);
            bool sameCulture = a.Culture != null && a.Culture == b.Culture;
            target += sameCulture ? 10 : -10;

            Clan ca = a.Clan;
            Clan cb = b.Clan;
            if (ca != null && cb != null && ca != cb && ca.Kingdom != null && cb.Kingdom != null)
            {
                if (ca.Kingdom == cb.Kingdom)
                {
                    target += 5;
                }
                else
                {
                    target -= 5;
                    if (ca.Kingdom.IsAtWarWith(cb.Kingdom)) target -= 15;
                }
            }

            target += (int)Math.Round(PersonalityModifiers.Similarity(VectorOf(a), VectorOf(b)) * 5f);
            target += (int)Math.Round(Math.Min(5f, SocialBonds.Rapport(a, b) / 20f));
            float affinity = MemoryStore.Instance.GetImpression(a, b).Affinity
                + MemoryStore.Instance.GetImpression(b, a).Affinity;
            target += (int)Math.Round(Clamp(affinity * 2.5f, -5f, 5f));
            return (int)Clamp(target, -100f, 100f);
        }

        private static int TraitFactor(Hero a, Hero b)
        {
            return TraitOf(a.GetTraitLevel(DefaultTraits.Calculating), b.GetTraitLevel(DefaultTraits.Calculating))
                + TraitOf(a.GetTraitLevel(DefaultTraits.Generosity), b.GetTraitLevel(DefaultTraits.Generosity))
                + TraitOf(a.GetTraitLevel(DefaultTraits.Honor), b.GetTraitLevel(DefaultTraits.Honor))
                + TraitOf(a.GetTraitLevel(DefaultTraits.Mercy), b.GetTraitLevel(DefaultTraits.Mercy))
                + TraitOf(a.GetTraitLevel(DefaultTraits.Valor), b.GetTraitLevel(DefaultTraits.Valor));
        }

        private static int TraitOf(int x, int y)
        {
            if (x == 0 || y == 0) return 0;
            int sign = (x > 0) == (y > 0) ? 1 : -1;
            return sign * Math.Min(Math.Abs(x), Math.Abs(y)) * 10;
        }

        private static void BuildPairs()
        {
            PendingA.Clear();
            PendingB.Clear();
            _cursor = 0;

            List<Hero> leaders = new List<Hero>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (Clan clan in Clan.All)
            {
                if (clan == null || clan.IsEliminated || clan.IsBanditFaction) continue;
                Hero leader = clan.Leader;
                if (leader == null || !leader.IsAlive || leader.IsChild) continue;
                if (string.IsNullOrEmpty(leader.StringId) || !seen.Add(leader.StringId)) continue;
                leaders.Add(leader);
            }

            leaders.Sort(delegate(Hero x, Hero y) { return string.CompareOrdinal(x.StringId, y.StringId); });
            for (int i = 0; i < leaders.Count; i++)
            {
                for (int j = i + 1; j < leaders.Count; j++)
                {
                    PendingA.Add(leaders[i]);
                    PendingB.Add(leaders[j]);
                }
            }

            if (PendingA.Count == 0) _points = 0;
            Log.Debug("[natural] 配额 " + _points + " 点，待处理 " + PendingA.Count + " 对");
        }

        private static PersonalityVector VectorOf(Hero hero)
        {
            PersonalityVector vector;
            if (!Vectors.TryGetValue(hero.StringId, out vector))
            {
                vector = PersonalityCalculator.Compute(hero);
                Vectors.Add(hero.StringId, vector);
            }
            return vector;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static void Clear()
        {
            PendingA.Clear();
            PendingB.Clear();
            Vectors.Clear();
            _cursor = 0;
            _points = 0;
            _carry = 0f;
        }
    }
}
