using System;
using System.Collections.Generic;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;

namespace CoopQuest
{
    /// <summary>客户端把服务端任务文档镜像成原版任务日志里的只读任务对象。</summary>
    internal static class QuestMirror
    {
        private static readonly Dictionary<string, CoopQuestDisplay> Displays =
            new Dictionary<string, CoopQuestDisplay>(StringComparer.Ordinal);

        private static string _localHeroId;
        private static bool _applyWarned;

        public static SyncDocResult ApplyDocument(SyncDoc doc)
        {
            if (doc == null)
            {
                return SyncDocResult.Rejected;
            }

            SyncReader body = doc.Body ?? SyncReader.Parse(doc.Payload);
            int count = body.Int(-1);
            if (count < 0 || count > QuestStore.MaxRecords)
            {
                Log.Warn("[quest] 文档数量非法 count=" + count + " (" + doc.Key + ")");
                return SyncDocResult.Rejected;
            }

            List<QuestRecord> records = new List<QuestRecord>(count);
            for (int i = 0; i < count; i++)
            {
                QuestRecord rec = new QuestRecord();
                rec.HeroId = body.Str().Trim();
                rec.QuestId = body.Str().Trim();
                rec.GiverHeroId = body.Str().Trim();
                rec.Current = body.Int(0);
                rec.Max = body.Int(1);
                rec.Title = body.Str();
                rec.Body = body.Str();
                rec.Objective = body.Str();
                if (body.Malformed)
                {
                    Log.Warn("[quest] 任务文档载荷残缺 (" + doc.Key + ")");
                    return SyncDocResult.Rejected;
                }

                if (!QuestStore.IsValidId(rec.HeroId) || !QuestStore.IsValidId(rec.QuestId))
                {
                    continue;
                }

                rec.Title = QuestStore.CleanText(rec.Title, QuestStore.MaxTitle);
                rec.Body = QuestStore.CleanText(rec.Body, QuestStore.MaxText);
                rec.Objective = QuestStore.CleanText(rec.Objective, QuestStore.MaxText);
                if (rec.Title.Length == 0 || rec.Objective.Length == 0)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(rec.GiverHeroId))
                {
                    rec.GiverHeroId = QuestStore.CleanId(rec.GiverHeroId);
                }

                if (rec.Max < 1)
                {
                    rec.Max = 1;
                }
                if (rec.Max > 999)
                {
                    rec.Max = 999;
                }
                if (rec.Current < 0)
                {
                    rec.Current = 0;
                }
                if (rec.Current > rec.Max)
                {
                    rec.Current = rec.Max;
                }

                if (records.Count < QuestStore.MaxRecords)
                {
                    records.Add(rec);
                }
            }

            if (records.Count == 0)
            {
                ClearDisplays();
                return SyncDocResult.Applied;
            }

            if (Campaign.Current == null || Campaign.Current.QuestManager == null)
            {
                return SyncDocResult.Deferred;
            }

            Hero localHero = QuestApi.ResolveLocalHero();
            if (localHero == null)
            {
                return SyncDocResult.Deferred;
            }

            try
            {
                ApplyRecords(records, localHero);
                _applyWarned = false;
                return SyncDocResult.Applied;
            }
            catch (Exception e)
            {
                if (!_applyWarned)
                {
                    _applyWarned = true;
                    Log.Error("[quest] 应用任务文档失败", e);
                }

                return SyncDocResult.Deferred;
            }
        }

        public static void ClearDisplays()
        {
            List<string> keys = new List<string>(Displays.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                RemoveDisplay(keys[i]);
            }

            Displays.Clear();
            _localHeroId = null;
        }

        private static void ApplyRecords(List<QuestRecord> records, Hero localHero)
        {
            string heroId = localHero.StringId;
            if (!string.Equals(_localHeroId, heroId, StringComparison.Ordinal))
            {
                ClearDisplays();
                _localHeroId = heroId;
            }

            Dictionary<string, QuestRecord> desired = new Dictionary<string, QuestRecord>(StringComparer.Ordinal);
            for (int i = 0; i < records.Count; i++)
            {
                QuestRecord rec = records[i];
                if (!string.Equals(rec.HeroId, heroId, StringComparison.Ordinal) || desired.ContainsKey(rec.QuestId))
                {
                    continue;
                }

                desired[rec.QuestId] = rec;
            }

            List<string> remove = new List<string>();
            foreach (KeyValuePair<string, CoopQuestDisplay> pair in Displays)
            {
                QuestRecord want;
                if (!desired.TryGetValue(pair.Key, out want) || !pair.Value.Record.SameContent(want))
                {
                    remove.Add(pair.Key);
                }
            }

            for (int i = 0; i < remove.Count; i++)
            {
                RemoveDisplay(remove[i]);
            }

            QuestManager questManager = Campaign.Current.QuestManager;
            foreach (KeyValuePair<string, QuestRecord> pair in desired)
            {
                if (Displays.ContainsKey(pair.Key))
                {
                    continue;
                }

                CoopQuestDisplay quest = new CoopQuestDisplay(MakeQuestId(pair.Value.QuestId), FindGiver(pair.Value), pair.Value);
                questManager.OnQuestStarted(quest);
                Displays[pair.Key] = quest;
            }

            if (Displays.Count != desired.Count)
            {
                Log.Warn("[quest] 客户端任务镜像数量不一致 desired=" + desired.Count + " actual=" + Displays.Count);
            }
            else
            {
                Log.Debug("[quest] 客户端任务镜像 hero=" + heroId + " 数量=" + Displays.Count);
            }
        }

        private static void RemoveDisplay(string key)
        {
            CoopQuestDisplay quest;
            if (!Displays.TryGetValue(key, out quest))
            {
                return;
            }

            Displays.Remove(key);
            try
            {
                if (Campaign.Current != null && Campaign.Current.QuestManager != null)
                {
                    Campaign.Current.QuestManager.OnQuestFinalized(quest);
                }
            }
            catch (Exception e)
            {
                Log.Debug("[quest] 移除显示任务失败: " + e.Message);
            }
        }

        private static Hero FindGiver(QuestRecord rec)
        {
            if (string.IsNullOrEmpty(rec.GiverHeroId))
            {
                return null;
            }

            try
            {
                return HeroLookup.Find(rec.GiverHeroId);
            }
            catch
            {
                return null;
            }
        }

        private static string MakeQuestId(string questId)
        {
            string suffix = questId ?? string.Empty;
            if (suffix.Length > 110)
            {
                suffix = suffix.Substring(0, 110);
            }

            return "coopquest_" + suffix;
        }
    }

}
