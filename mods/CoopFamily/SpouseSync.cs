using System;
using System.Collections.Generic;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;

namespace CoopFamily
{
    /// <summary>
    /// 配偶文档（D 车道）：服务端把整张配偶图一次性广播，客户端只按字段写指针。
    ///
    /// 为什么整图单 key 而不是 doc spouse:&lt;heroId&gt;：见 SpouseGraph 的类头（内核的 Rev
    /// 记账是先记后应用，per-hero key 会让没预注册的英雄永久丢 rev）。
    ///
    /// 客户端写指针的唯一入口就是 ApplyEntries()：直接 Polygamy.SetSpouseRaw（裸写 _spouse），
    /// 不走 Hero.Spouse 的 setter——setter 会反向写对端、把旧配偶推进 _exSpouses，
    /// 一用就把服务端的正妻槽位冲掉（Hero.cs:827-850）。
    /// </summary>
    internal static class SpouseSync
    {
        /// <summary>文档 key。整张图一条文档，客户端启动时注册一次应用逻辑就再也不会漏。</summary>
        public const string DocKey = "spouse";

        private static bool _installed;
        private static List<SpouseGraph.Entry> _last;
        private static List<SpouseGraph.Entry> _pending;

        public static bool Installed
        {
            get { return _installed; }
        }

        /// <summary>OnSubModuleLoad 调一次：客户端注册应用入口，服务端什么都不注册（它只发布）。</summary>
        public static void Install()
        {
            if (_installed)
            {
                return;
            }
            _installed = true;
            try
            {
                Session.OnReset("CoopFamily.spouse", delegate
                {
                    _last = null;
                    _pending = null;
                });

                if (Env.IsServer)
                {
                    Log.Info("[sync] 服务端：配偶图只发布不应用（doc=" + DocKey + "）");
                    return;
                }

                SyncKernel.OnDoc(DocKey, ApplyDoc);
                Log.Info("[sync] 客户端：已注册配偶图应用入口 doc=" + DocKey);
            }
            catch (Exception e)
            {
                Log.Error("[sync] 配偶图注册失败", e);
            }
        }

        /// <summary>
        /// 服务端：任何改变配偶拓扑的地方（结婚/纳妾/抢婚/丧偶/Repair）之后立刻调一次。
        /// rev 由 SyncKernel.Publish 自己递增，这里只负责「整份快照」。
        /// </summary>
        public static void PublishAll(string stage)
        {
            try
            {
                if (!Env.IsServer || Campaign.Current == null)
                {
                    return;
                }

                List<SpouseGraph.Entry> entries = SpouseGraph.Snapshot();
                bool published = SyncKernel.Publish(DocKey, delegate (SyncWriter writer)
                {
                    SpouseGraph.Fill(writer, entries);
                });
                Log.Info("[sync] 配偶图发布(" + stage + ")：entries=" + entries.Count
                    + " published=" + published + " rev=" + SyncKernel.LastRev(DocKey));
            }
            catch (Exception e)
            {
                Log.Error("[sync] 配偶图发布失败(" + stage + ")", e);
            }
        }

        /// <summary>客户端每帧：战役还没就绪时暂存的那一份在这里补放。</summary>
        public static void Tick(float dt)
        {
            if (_pending == null || Campaign.Current == null)
            {
                return;
            }

            List<SpouseGraph.Entry> pending = _pending;
            _pending = null;
            ApplyEntries(pending, SyncKernel.LastRev(DocKey));
        }

        private static void ApplyDoc(SyncDoc doc)
        {
            try
            {
                List<SpouseGraph.Entry> entries = SpouseGraph.Read(doc.Body);
                if (entries == null)
                {
                    Log.Warn("[sync] 配偶图 rev=" + doc.Rev + " 解析失败，整份丢弃（等下一次发布）");
                    return;
                }

                if (Campaign.Current == null)
                {
                    _pending = entries;
                    Log.Info("[sync] 战役未就绪，配偶图 rev=" + doc.Rev + " 暂存，进战役后应用");
                    return;
                }

                ApplyEntries(entries, doc.Rev);
            }
            catch (Exception e)
            {
                Log.Error("[sync] 配偶图应用失败 rev=" + doc.Rev, e);
            }
        }

        /// <summary>
        /// 唯一写路径：先把整份图折成「谁应该指向谁」，再和当前指针逐条比对，只写不一样的那些。
        /// 上一份图里有、这一份图里没有的边会被清掉（离婚/丧偶/文档收缩都靠这个）。
        /// 全部走 SetSpouseRaw，不触发任何原版级联。
        /// </summary>
        private static void ApplyEntries(List<SpouseGraph.Entry> entries, int rev)
        {
            Dictionary<string, string> wanted = new Dictionary<string, string>(StringComparer.Ordinal);
            HashSet<string> touched = new HashSet<string>(StringComparer.Ordinal);
            if (_last != null)
            {
                CollectIds(_last, touched);
            }
            CollectIds(entries, touched);

            for (int i = 0; i < entries.Count; i++)
            {
                SpouseGraph.Entry e = entries[i];
                wanted[e.Hero] = e.Primary ?? string.Empty;
                for (int j = 0; j < e.Concubines.Count; j++)
                {
                    wanted[e.Concubines[j]] = e.Hero;
                }
            }

            int wrote = 0;
            int cleared = 0;
            int missing = 0;
            foreach (string id in touched)
            {
                Hero hero = FindHero(id);
                if (hero == null)
                {
                    missing++;
                    continue;
                }

                string wantId;
                if (!wanted.TryGetValue(id, out wantId))
                {
                    wantId = string.Empty;
                }

                Hero want = null;
                if (!string.IsNullOrEmpty(wantId))
                {
                    want = FindHero(wantId);
                    if (want == null)
                    {
                        // 对端还没同步到（新生成英雄常见）：这一条本份图先跳过，下次发布再写
                        missing++;
                        continue;
                    }
                }

                if (ReferenceEquals(Polygamy.GetSpouseRaw(hero), want))
                {
                    continue;
                }

                if (Polygamy.SetSpouseRaw(hero, want))
                {
                    wrote++;
                    if (want == null)
                    {
                        cleared++;
                    }
                }
            }

            // 已故/前任配偶列表：Coop 不建模，只能靠文档补（存档字段里有，属性同步里没有）
            int ex = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                SpouseGraph.Entry e = entries[i];
                if (e.ExSpouses.Count == 0)
                {
                    continue;
                }
                Hero hero = FindHero(e.Hero);
                if (hero == null)
                {
                    continue;
                }
                for (int j = 0; j < e.ExSpouses.Count; j++)
                {
                    Hero exHero = FindHero(e.ExSpouses[j]);
                    if (exHero != null)
                    {
                        Polygamy.AddExSpouse(hero, exHero);
                        ex++;
                    }
                }
            }

            _last = entries;
            ClientEncyclopediaPatch.RefreshOpenPage();
            Log.Info("[sync] 配偶图应用 rev=" + rev + " entries=" + entries.Count
                + " touched=" + touched.Count + " wrote=" + wrote + " cleared=" + cleared
                + " ex=" + ex + " missing=" + missing);
        }

        private static void CollectIds(List<SpouseGraph.Entry> entries, HashSet<string> into)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                SpouseGraph.Entry e = entries[i];
                if (!string.IsNullOrEmpty(e.Hero))
                {
                    into.Add(e.Hero);
                }
                if (!string.IsNullOrEmpty(e.Primary))
                {
                    into.Add(e.Primary);
                }
                for (int j = 0; j < e.Concubines.Count; j++)
                {
                    into.Add(e.Concubines[j]);
                }
            }
        }

        /// <summary>按 StringId 找英雄（含已故：前任配偶要在百科里显示）。</summary>
        public static Hero FindHero(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }
            try
            {
                if (Campaign.Current == null || Campaign.Current.CampaignObjectManager == null)
                {
                    return null;
                }
                return Campaign.Current.CampaignObjectManager.Find<Hero>(id);
            }
            catch (Exception e)
            {
                Log.Error("[sync] 按 id 找英雄失败 id=" + id, e);
                return null;
            }
        }
    }
}
