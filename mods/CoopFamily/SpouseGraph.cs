using System;
using System.Collections.Generic;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace CoopFamily
{
    /// <summary>SyncKernel.ReceiveDoc 即使无应用逻辑也会先记 rev 并丢弃后续低/同 rev，必须整图单 key；婚姻同时改多人及双侧 exSpouses，整图也保证原子应用。</summary>
    internal static class SpouseGraph
    {
        internal sealed class Entry
        {
            public string Hero;
            public string Primary;
            public List<string> Concubines = new List<string>();
            public List<string> ExSpouses = new List<string>();
        }

        private const int MaxEntries = 5000;

        /// <summary>不用 WivesOf（O(n²)）；单次扫描 _spouse 建整图。</summary>
        public static bool TrySnapshot(out List<Entry> entries)
        {
            entries = new List<Entry>();
            try
            {
                if (Campaign.Current == null)
                {
                    return true;
                }

                MBReadOnlyList<Hero> alive = Hero.AllAliveHeroes;
                if (alive == null || alive.Count == 0)
                {
                    return true;
                }

                Dictionary<string, List<string>> pointing = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                for (int i = 0; i < alive.Count; i++)
                {
                    Hero wife = alive[i];
                    if (wife == null)
                    {
                        continue;
                    }

                    Hero husband = Polygamy.GetSpouseRaw(wife);
                    string wifeId = SafeId(wife);
                    string husbandId = SafeId(husband);
                    if (wifeId == null || husbandId == null)
                    {
                        continue;
                    }

                    List<string> list;
                    if (!pointing.TryGetValue(husbandId, out list))
                    {
                        list = new List<string>();
                        pointing[husbandId] = list;
                    }
                    list.Add(wifeId);
                }

                for (int i = 0; i < alive.Count; i++)
                {
                    Hero hero = alive[i];
                    if (hero == null)
                    {
                        continue;
                    }

                    string heroId = SafeId(hero);
                    if (heroId == null)
                    {
                        continue;
                    }

                    string primary = SafeId(Polygamy.GetSpouseRaw(hero));
                    List<string> pointingHere;
                    pointing.TryGetValue(heroId, out pointingHere);
                    MBList<Hero> ex = Polygamy.ExSpousesOf(hero);

                    Entry entry = new Entry();
                    entry.Hero = heroId;
                    entry.Primary = primary ?? string.Empty;

                    if (pointingHere != null)
                    {
                        for (int j = 0; j < pointingHere.Count; j++)
                        {
                            if (!string.Equals(pointingHere[j], primary, StringComparison.Ordinal))
                            {
                                entry.Concubines.Add(pointingHere[j]);
                            }
                        }
                    }

                    if (ex != null)
                    {
                        for (int j = 0; j < ex.Count; j++)
                        {
                            string exId = SafeId(ex[j]);
                            if (exId != null && !entry.ExSpouses.Contains(exId))
                            {
                                entry.ExSpouses.Add(exId);
                            }
                        }
                    }

                    if (entry.Primary.Length == 0 && entry.Concubines.Count == 0 && entry.ExSpouses.Count == 0)
                    {
                        continue;
                    }

                    entries.Add(entry);
                }

                if (!IsSnapshotSizeValid(entries.Count))
                {
                    Log.Warn("[sync] 配偶图超过 " + MaxEntries + " 条，本次整份不发布");
                    entries = null;
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                entries = null;
                Log.Error("[sync] 配偶图快照失败，本次整份不发布", e);
                return false;
            }
        }

        internal static bool IsSnapshotSizeValid(int count)
        {
            return count >= 0 && count <= MaxEntries;
        }

        public static void Fill(SyncWriter writer, List<Entry> entries)
        {
            int count = entries == null ? 0 : entries.Count;
            writer.Add(count);
            for (int i = 0; i < count; i++)
            {
                Entry e = entries[i];
                writer.Add(e.Hero);
                writer.Add(e.Primary ?? string.Empty);
                writer.AddList(e.Concubines);
                writer.AddList(e.ExSpouses);
            }
        }

        public static string Encode(List<Entry> entries)
        {
            SyncWriter writer = new SyncWriter();
            Fill(writer, entries);
            return writer.Encode();
        }

        public static List<Entry> Decode(string payload)
        {
            if (string.IsNullOrEmpty(payload))
            {
                return null;
            }

            return Read(SyncReader.Parse(payload));
        }

        /// <summary>解析失败返回 null——调用方必须整份丢弃，不能拿半份图去写指针。</summary>
        public static List<Entry> Read(SyncReader reader)
        {
            int count = reader.Int(-1);
            if (!IsSnapshotSizeValid(count))
            {
                Log.Warn("[sync] 配偶图条数异常：" + count + "，整份丢弃");
                return null;
            }

            List<Entry> entries = new List<Entry>(count);
            for (int i = 0; i < count; i++)
            {
                Entry e = new Entry();
                e.Hero = reader.Str();
                e.Primary = reader.Str();
                e.Concubines = reader.StrList();
                e.ExSpouses = reader.StrList();
                if (reader.Malformed || string.IsNullOrEmpty(e.Hero))
                {
                    Log.Warn("[sync] 配偶图第 " + i + " 条损坏，整份丢弃");
                    return null;
                }
                entries.Add(e);
            }

            if (!reader.AtEnd)
            {
                Log.Warn("[sync] 配偶图尾部有多余字节，整份丢弃");
                return null;
            }

            return entries;
        }

        public static bool RoundTripCheck(
            string heroId, string primaryId, string[] concubines, string[] exSpouses, out string detail)
        {
            detail = "";
            try
            {
                Entry entry = new Entry();
                entry.Hero = heroId;
                entry.Primary = primaryId ?? string.Empty;
                if (concubines != null)
                {
                    entry.Concubines.AddRange(concubines);
                }
                if (exSpouses != null)
                {
                    entry.ExSpouses.AddRange(exSpouses);
                }

                string payload = Encode(new List<Entry> { entry });
                List<Entry> back = Decode(payload);
                if (back == null || back.Count != 1)
                {
                    detail = "往返条数=" + (back == null ? -1 : back.Count);
                    return false;
                }

                Entry r = back[0];
                bool ok = string.Equals(r.Hero, entry.Hero, StringComparison.Ordinal)
                    && string.Equals(r.Primary, entry.Primary, StringComparison.Ordinal)
                    && SameList(r.Concubines, entry.Concubines)
                    && SameList(r.ExSpouses, entry.ExSpouses);
                detail = "hero=" + r.Hero + " primary=" + r.Primary
                    + " concubines=" + r.Concubines.Count + " ex=" + r.ExSpouses.Count
                    + " payload=" + payload.Length + "B";
                return ok;
            }
            catch (Exception e)
            {
                detail = e.Message;
                return false;
            }
        }

        private static bool SameList(List<string> a, List<string> b)
        {
            if (a == null || b == null)
            {
                return a == b;
            }
            if (a.Count != b.Count)
            {
                return false;
            }
            for (int i = 0; i < a.Count; i++)
            {
                if (!string.Equals(a[i], b[i], StringComparison.Ordinal))
                {
                    return false;
                }
            }
            return true;
        }

        private static string SafeId(Hero hero)
        {
            try
            {
                return hero == null ? null : hero.StringId;
            }
            catch
            {
                return null;
            }
        }
    }
}
