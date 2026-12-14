using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace LivingCharacters
{
    /// <summary>
    /// 后台交情账本（PM `SocialBondBehavior`）：同处一地的领主每天累积交情、每周衰减 3%，
    /// 供自然关系演化与界面读取。只在服务端记账，随存档写 `LC_SocialBonds`。
    /// </summary>
    internal static class SocialBonds
    {
        private sealed class Bond
        {
            public string A;
            public string B;
            public float Rapport;
        }

        private const int MaxPairs = 4000;
        private const int DailyCap = 120;
        private const int SavePairs = 900;
        private const int SaveBytes = 20000;

        private static readonly Dictionary<string, Bond> Bonds = new Dictionary<string, Bond>(StringComparer.Ordinal);
        private static readonly Dictionary<string, PersonalityVector> Vectors = new Dictionary<string, PersonalityVector>(StringComparer.Ordinal);
        private static int _lastDecayDay = -1;

        public static bool Ready
        {
            get { return Env.IsServer && Config.Current.Enable && Config.Current.AiEnable && Config.Current.AiSocialBonds; }
        }

        public static int Count
        {
            get { return Bonds.Count; }
        }

        /// <summary>两人当前交情 0~100；没有记录返回 0。</summary>
        public static float Rapport(Hero a, Hero b)
        {
            if (a == null || b == null) return 0f;
            string key = PairKey(a.StringId, b.StringId);
            if (key == null) return 0f;
            Bond bond;
            return Bonds.TryGetValue(key, out bond) ? bond.Rapport : 0f;
        }

        public static void OnDailyTick()
        {
            if (!Ready) return;
            try
            {
                Vectors.Clear();
                int cap = DailyCap;
                int updated = 0;
                Dictionary<string, List<Hero>> groups = new Dictionary<string, List<Hero>>(StringComparer.Ordinal);
                foreach (Hero hero in Hero.AllAliveHeroes)
                {
                    if (!Eligible(hero)) continue;
                    string at = Location(hero);
                    if (at == null) continue;
                    List<Hero> list;
                    if (!groups.TryGetValue(at, out list))
                    {
                        list = new List<Hero>();
                        groups.Add(at, list);
                    }
                    list.Add(hero);
                }

                List<List<Hero>> groupList = new List<List<Hero>>(groups.Values);
                int dayOffset = groupList.Count > 0 ? Math.Abs((int)CampaignTime.Now.ToDays) % groupList.Count : 0;
                for (int g = 0; g < groupList.Count && cap > 0; g++)
                {
                    List<Hero> list = groupList[(g + dayOffset) % groupList.Count];
                    if (list.Count < 2) continue;
                    list.Sort(ByStringId);
                    // 2 人同地只有 1 对，不能成环算两遍。
                    int pairs = list.Count == 2 ? 1 : list.Count;
                    for (int i = 0; i < pairs && cap > 0; i++)
                    {
                        Hero a = list[i];
                        Hero b = list[(i + 1) % list.Count];
                        if (a == b) continue;
                        if (Add(a, b)) updated++;
                        cap--;
                    }
                }

                if (updated > 0) Log.Debug("[bond] 交情累积 " + updated + " 次，共 " + Bonds.Count + " 对");
            }
            catch (Exception e)
            {
                Log.Error("[bond] daily failed", e);
            }

            DecayCheck();
        }

        private static bool Add(Hero a, Hero b)
        {
            string key = PairKey(a.StringId, b.StringId);
            if (key == null) return false;
            Bond bond;
            if (!Bonds.TryGetValue(key, out bond))
            {
                if (Bonds.Count >= MaxPairs) return false;
                bond = new Bond { A = a.StringId, B = b.StringId };
                Bonds.Add(key, bond);
            }

            float similarity = PersonalityModifiers.Similarity(VectorOf(a), VectorOf(b));
            float gain = Math.Max(0.25f, Math.Min(1.25f, 0.75f + similarity * 0.25f));
            bond.Rapport = Math.Min(100f, bond.Rapport + gain);
            return true;
        }

        private static void DecayCheck()
        {
            int day = (int)CampaignTime.Now.ToDays;
            if (day % 7 != 0 || day == _lastDecayDay) return;
            _lastDecayDay = day;
            foreach (Bond bond in Bonds.Values)
            {
                bond.Rapport = Math.Max(0f, bond.Rapport * 0.97f);
            }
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

        private static bool Eligible(Hero hero)
        {
            return hero != null && hero.IsAlive && !hero.IsChild && !hero.IsPrisoner
                && hero.IsLord && !string.IsNullOrEmpty(hero.StringId);
        }

        private static string Location(Hero hero)
        {
            if (hero.CurrentSettlement != null) return "s:" + hero.CurrentSettlement.StringId;
            MobileParty party = hero.PartyBelongedTo;
            if (party == null) return null;
            if (party.Army != null && party.Army.LeaderParty != null) return "a:" + party.Army.LeaderParty.StringId;
            return "p:" + party.StringId;
        }

        private static string PairKey(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return null;
            return string.CompareOrdinal(a, b) >= 0 ? b + "|" + a : a + "|" + b;
        }

        private static int ByStringId(Hero a, Hero b)
        {
            return string.CompareOrdinal(a.StringId, b.StringId);
        }

        public static string Serialize()
        {
            List<Bond> list = new List<Bond>();
            foreach (Bond bond in Bonds.Values)
            {
                if (bond.Rapport >= 5f) list.Add(bond);
            }
            list.Sort(delegate(Bond x, Bond y) { return y.Rapport.CompareTo(x.Rapport); });

            StringBuilder sb = new StringBuilder();
            int bytes = 0;
            int count = 0;
            foreach (Bond bond in list)
            {
                if (count >= SavePairs) break;
                string line = bond.A + "|" + bond.B + "|" + ((int)Math.Round(bond.Rapport)).ToString(CultureInfo.InvariantCulture) + "\n";
                int lineBytes = Encoding.UTF8.GetByteCount(line);
                if (bytes + lineBytes > SaveBytes) break;
                sb.Append(line);
                bytes += lineBytes;
                count++;
            }
            return sb.ToString();
        }

        public static void Load(string payload)
        {
            Bonds.Clear();
            Vectors.Clear();
            if (string.IsNullOrEmpty(payload)) return;
            string[] lines = payload.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                string[] parts = line.Split('|');
                if (parts.Length != 3) continue;
                float rapport;
                if (!float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out rapport)) continue;
                if (rapport < 1f) continue;
                string key = PairKey(parts[0], parts[1]);
                if (key == null || Bonds.ContainsKey(key)) continue;
                Bonds[key] = new Bond { A = parts[0], B = parts[1], Rapport = Math.Min(100f, rapport) };
            }
        }

        public static void Clear()
        {
            Bonds.Clear();
            Vectors.Clear();
            _lastDecayDay = -1;
        }
    }
}
