using System;
using System.Collections.Generic;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;

namespace CoopFamily
{
    /// <summary>客户端必须 SetSpouseRaw 裸写 _spouse；Hero.Spouse setter 会反向写并改 _exSpouses，冲掉服务端正妻槽。</summary>
    internal static class SpouseSync
    {
        public const string DocKey = "spouse";

        private static bool _installed;
        private static List<SpouseGraph.Entry> _last;

        public static bool Installed
        {
            get { return _installed; }
        }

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

        /// <summary>SyncKernel.Publish 自动递增 rev；每次配偶拓扑变化后立即调用。</summary>
        public static void PublishAll(string stage)
        {
            try
            {
                if (!Env.IsServer || Campaign.Current == null)
                {
                    return;
                }

                List<SpouseGraph.Entry> entries;
                if (!SpouseGraph.TrySnapshot(out entries))
                {
                    Log.Warn("[sync] 配偶图发布取消(" + stage + ")：快照不完整或超过上限");
                    return;
                }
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

        private static SyncDocResult ApplyDoc(SyncDoc doc)
        {
            try
            {
                List<SpouseGraph.Entry> entries = SpouseGraph.Read(doc.Body);
                if (entries == null)
                {
                    Log.Warn("[sync] 配偶图 rev=" + doc.Rev + " 解析失败，永久拒绝整份文档");
                    return SyncDocResult.Rejected;
                }

                if (Campaign.Current == null)
                {
                    Log.Info("[sync] 战役未就绪，配偶图 rev=" + doc.Rev + " 暂缓应用");
                    return SyncDocResult.Deferred;
                }

                return ApplyEntries(entries, doc.Rev);
            }
            catch (Exception e)
            {
                Log.Error("[sync] 配偶图应用失败 rev=" + doc.Rev, e);
                return SyncDocResult.Deferred;
            }
        }

        private static SyncDocResult ApplyEntries(List<SpouseGraph.Entry> entries, int rev)
        {
            Dictionary<string, string> wanted = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, HashSet<string>> exWanted = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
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
                HashSet<string> exIds = new HashSet<string>(StringComparer.Ordinal);
                for (int j = 0; j < e.ExSpouses.Count; j++)
                {
                    if (!string.IsNullOrEmpty(e.ExSpouses[j]))
                    {
                        exIds.Add(e.ExSpouses[j]);
                    }
                }
                exWanted[e.Hero] = exIds;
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
                        // 对端还没同步到（新生成英雄常见）：保留本份文档并限频重试。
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

            int exAdded = 0;
            int exRemoved = 0;
            // 按本地实际列表对账而不是只比较 `_last`：第一次收文档也要清掉旧存档的多余项；死者自己的历史不在这一步擅动。
            var alive = Hero.AllAliveHeroes;
            if (alive != null)
            {
                for (int i = 0; i < alive.Count; i++)
                {
                    Hero hero = alive[i];
                    string heroId = HeroId(hero);
                    if (string.IsNullOrEmpty(heroId))
                    {
                        if (hero != null)
                        {
                            missing++;
                        }
                        continue;
                    }
                    HashSet<string> current;
                    exWanted.TryGetValue(heroId, out current);
                    var actual = Polygamy.ExSpousesOf(hero);
                    if (actual == null)
                    {
                        continue;
                    }
                    for (int j = actual.Count - 1; j >= 0; j--)
                    {
                        Hero exHero = actual[j];
                        if (exHero == null)
                        {
                            actual.RemoveAt(j);
                            exRemoved++;
                            continue;
                        }
                        string exId = HeroId(exHero);
                        if (exId == null)
                        {
                            missing++;
                            continue;
                        }
                        if (current == null || !current.Contains(exId))
                        {
                            if (Polygamy.RemoveExSpouse(hero, exHero))
                            {
                                exRemoved++;
                            }
                        }
                    }
                }
            }
            else
            {
                missing++;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                SpouseGraph.Entry e = entries[i];
                Hero hero = FindHero(e.Hero);
                if (hero == null)
                {
                    missing++;
                    continue;
                }
                for (int j = 0; j < e.ExSpouses.Count; j++)
                {
                    Hero exHero = FindHero(e.ExSpouses[j]);
                    if (exHero == null)
                    {
                        missing++;
                        continue;
                    }
                    Polygamy.AddExSpouse(hero, exHero);
                    exAdded++;
                }
            }

            _last = entries;
            ClientEncyclopediaPatch.RefreshOpenPage();
            Log.Info("[sync] 配偶图应用 rev=" + rev + " entries=" + entries.Count
                + " touched=" + touched.Count + " wrote=" + wrote + " cleared=" + cleared
                + " exAdded=" + exAdded + " exRemoved=" + exRemoved + " missing=" + missing
                + " result=" + (missing == 0 ? "applied" : "deferred"));
            return missing == 0 ? SyncDocResult.Applied : SyncDocResult.Deferred;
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

        private static string HeroId(Hero hero)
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

        /// <summary>必须含已故英雄，否则前任配偶无法进入百科。</summary>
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
