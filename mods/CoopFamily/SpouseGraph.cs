using System;
using System.Collections.Generic;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace CoopFamily
{
    /// <summary>
    /// 配偶图（D 车道：服务端 → 全体客户端的整份文档）。
    ///
    /// 为什么是「整图单 key」而不是每英雄一个 key（doc spouse:&lt;heroId&gt;）：
    ///   1) SyncKernel.ReceiveDoc 对**没有注册应用逻辑的 key 也照样先记 rev**，
    ///      之后同 key 的低 rev / 同 rev 会被永久丢弃。per-hero key 要求客户端在文档到达前
    ///      就把全战役每一名英雄（含还没生成、还没同步到客户端的）都注册一遍，做不到；
    ///      整图只有一个 key，客户端启动时注册一次就永远不会漏。
    ///   2) 一次婚姻会同时改 锚点/新妻/前妻/被抢前夫/双侧 exSpouses，整图天然原子，
    ///      不需要在多条文档之间保证顺序。
    ///   3) 体积只和「有配偶关系的英雄数」有关（通常几百条），单条信封完全装得下。
    ///
    /// 内容：每条记录 = 英雄 id + 正妻/正夫槽位 id（空串=无）+ 单向指向他的妻子 id 列表
    ///       + 已故/前任配偶 id 列表。只发**活着且有关系**的英雄，没关系的英雄不出现在图里，
    ///      客户端会按上一份图把消失的边清掉。
    /// </summary>
    internal static class SpouseGraph
    {
        /// <summary>一条记录：一名英雄的配偶关系（全部是 Hero.StringId）。</summary>
        internal sealed class Entry
        {
            public string Hero;
            public string Primary;
            public List<string> Concubines = new List<string>();
            public List<string> ExSpouses = new List<string>();
        }

        /// <summary>整图上限：正常战役远小于这个数，超了就是坏了，直接拒绝而不是拉到内存里。</summary>
        private const int MaxEntries = 5000;

        // ── 服务端：从活着的战役状态拍一张快照 ──────────────────────

        /// <summary>
        /// 单次遍历 Hero.AllAliveHeroes：每人的 _spouse 就是他的 Primary，
        /// 谁指着他、而他没指向谁，谁就是妾室。不调 WivesOf（那是 O(n²)）。
        /// </summary>
        public static List<Entry> Snapshot()
        {
            List<Entry> entries = new List<Entry>();
            try
            {
                if (Campaign.Current == null)
                {
                    return entries;
                }

                MBReadOnlyList<Hero> alive = Hero.AllAliveHeroes;
                if (alive == null || alive.Count == 0)
                {
                    return entries;
                }

                // 谁的单向指针指着谁：husbandId -> 妻子 id 列表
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

                    // 没关系就不占地方（客户端按上一份图清边）
                    if (entry.Primary.Length == 0 && entry.Concubines.Count == 0 && entry.ExSpouses.Count == 0)
                    {
                        continue;
                    }

                    entries.Add(entry);
                }
            }
            catch (Exception e)
            {
                Log.Error("[sync] 配偶图快照失败", e);
            }

            return entries;
        }

        // ── 编解码（纯逻辑，不碰战役；离线自检直接反射 RoundTripCheck）────

        /// <summary>把整张图写进 SyncKernel 给的信封 writer（Publish 的 fill 回调直接用）。</summary>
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

        /// <summary>只给离线自检用（自检拿不到 SyncReader）。</summary>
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

        /// <summary>
        /// 从文档正文读一份图（客户端 OnDoc 里用，正文已经是 SyncReader）。
        /// 解析失败返回 null——调用方必须整份丢弃，不能拿半份图去写指针。
        /// </summary>
        public static List<Entry> Read(SyncReader reader)
        {
            int count = reader.Int(-1);
            if (count < 0 || count > MaxEntries)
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

        /// <summary>
        /// 纯逻辑自检入口：一条记录编码→解码→逐字段比对。
        /// 不依赖任何 TaleWorlds 对象，selftest 反射直接调。
        /// </summary>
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
