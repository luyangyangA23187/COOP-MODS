using System;
using System.Collections.Generic;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;

namespace CoopQuest
{
    internal static class QuestConstants
    {
        public const string DocKey = "coopquest.state";
        public const int MaxProgress = 999;
    }

    /// <summary>任务中间层 API：游戏线程调用；状态只存在服务端，客户端只收显示文档。</summary>
    public static class QuestApi
    {
        private const string DefaultTag = "coopquest";

        private static readonly Dictionary<string, QuestDefinition> Definitions =
            new Dictionary<string, QuestDefinition>(StringComparer.Ordinal);
        private static readonly List<QuestRecord> Records = new List<QuestRecord>();

        private static string _tag = DefaultTag;
        private static string _campaignId;
        private static bool _loaded;
        private static bool _dirty;
        private static bool _resetRegistered;
        private static bool _docRegistered;
        private static bool _publishWarned;

        internal static Func<Hero> LocalHeroProvider;

        public static void SetLocalHeroProvider(Func<Hero> provider)
        {
            LocalHeroProvider = provider;
        }

        /// <summary>宿主在 OnGameStart 调用一次；每个战役都会再次调用。</summary>
        public static void Install(CampaignGameStarter starter, string tag = null)
        {
            try
            {
                if (!string.IsNullOrEmpty(tag))
                {
                    _tag = tag;
                }

                if (!_resetRegistered)
                {
                    _resetRegistered = true;
                    Session.OnReset("coopquest", ResetSession);
                }

                if (!_docRegistered)
                {
                    _docRegistered = true;
                    SyncKernel.OnDoc(QuestConstants.DocKey, QuestMirror.ApplyDocument);
                }

                SyncKernel.Init(_tag);
                if (starter != null)
                {
                    starter.AddBehavior(new QuestCampaignBehavior());
                }

                Log.Info("[quest] 已接入 tag=" + _tag + " server=" + (Env.IsServer ? "yes" : "no")
                    + " store=" + QuestStore.ResolveDir());
            }
            catch (Exception e)
            {
                Log.Error("[quest] Install 失败", e);
            }
        }

        /// <summary>宿主每帧调用（游戏线程）。</summary>
        public static void Tick()
        {
            if (!Env.IsServer)
            {
                return;
            }

            try
            {
                TryPublish();
            }
            catch (Exception e)
            {
                if (!_publishWarned)
                {
                    _publishWarned = true;
                    Log.Error("[quest] Tick 发布失败", e);
                }
            }
        }

        public static void Register(QuestDefinition definition)
        {
            if (definition == null)
            {
                return;
            }

            string id = QuestStore.CleanId(definition.Id);
            if (id.Length == 0)
            {
                Log.Warn("[quest] 注册失败，任务 Id 非法: " + (definition.Id ?? "<null>"));
                return;
            }

            string title = QuestStore.CleanText(definition.Title, QuestStore.MaxTitle);
            string body = QuestStore.CleanText(definition.Body, QuestStore.MaxText);
            string objective = QuestStore.CleanText(definition.Objective, QuestStore.MaxText);
            if (title.Length == 0 || objective.Length == 0)
            {
                Log.Warn("[quest] 注册失败，任务缺少标题或目标: " + id);
                return;
            }

            int max = definition.MaxProgress;
            if (max < 1)
            {
                max = 1;
            }
            if (max > QuestConstants.MaxProgress)
            {
                max = QuestConstants.MaxProgress;
            }

            Definitions[id] = new QuestDefinition(id, title, body, objective, max);
        }

        /// <summary>返回已注册任务的快照，调试命令和宿主查询使用。</summary>
        public static QuestDefinition[] GetDefinitions()
        {
            List<QuestDefinition> list = new List<QuestDefinition>(Definitions.Values);
            list.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            QuestDefinition[] result = new QuestDefinition[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                QuestDefinition d = list[i];
                result[i] = new QuestDefinition(d.Id, d.Title, d.Body, d.Objective, d.MaxProgress);
            }

            return result;
        }

        public static bool TryGetDefinition(string questId, out QuestDefinition definition)
        {
            definition = null;
            string id = QuestStore.CleanId(questId);
            QuestDefinition found;
            if (id.Length == 0 || !Definitions.TryGetValue(id, out found))
            {
                return false;
            }

            definition = new QuestDefinition(found.Id, found.Title, found.Body, found.Objective, found.MaxProgress);
            return true;
        }

        /// <summary>服务端给指定英雄派发一个已注册任务。</summary>
        public static bool Assign(string heroId, string questId, string giverHeroId = null)
        {
            if (!Env.IsServer)
            {
                return false;
            }
            if (!EnsureLoaded())
            {
                return false;
            }

            heroId = QuestStore.CleanId(heroId);
            questId = QuestStore.CleanId(questId);
            giverHeroId = QuestStore.CleanId(giverHeroId);
            if (heroId.Length == 0 || questId.Length == 0)
            {
                return false;
            }

            QuestDefinition def;
            if (!Definitions.TryGetValue(questId, out def))
            {
                Log.Warn("[quest] Assign 失败，任务未注册: " + questId);
                return false;
            }
            if (Find(heroId, questId) != null)
            {
                return false;
            }

            int heroCount = 0;
            for (int i = 0; i < Records.Count; i++)
            {
                if (string.Equals(Records[i].HeroId, heroId, StringComparison.Ordinal))
                {
                    heroCount++;
                }
            }

            if (Records.Count >= QuestStore.MaxRecords || heroCount >= QuestStore.MaxPerHero)
            {
                Log.Warn("[quest] Assign 失败，任务数量达到上限 hero=" + heroId);
                return false;
            }

            Records.Add(new QuestRecord
            {
                HeroId = heroId,
                QuestId = questId,
                GiverHeroId = giverHeroId,
                Title = def.Title,
                Body = def.Body,
                Objective = def.Objective,
                Current = 0,
                Max = def.MaxProgress,
            });

            Log.Info("[quest] 委派 hero=" + heroId + " quest=" + questId);
            PersistAndPublish();
            return true;
        }

        /// <summary>服务端当前任务的快照；heroId 为空返回全部。</summary>
        internal static QuestRecord[] GetRecords(string heroId = null)
        {
            if (Env.IsServer)
            {
                EnsureLoaded();
            }

            string filter = null;
            if (!string.IsNullOrEmpty(heroId))
            {
                filter = QuestStore.CleanId(heroId);
                if (filter.Length == 0)
                {
                    return new QuestRecord[0];
                }
            }

            List<QuestRecord> result = new List<QuestRecord>();
            for (int i = 0; i < Records.Count; i++)
            {
                QuestRecord rec = Records[i];
                if (filter == null || string.Equals(rec.HeroId, filter, StringComparison.Ordinal))
                {
                    result.Add(new QuestRecord
                    {
                        HeroId = rec.HeroId,
                        QuestId = rec.QuestId,
                        GiverHeroId = rec.GiverHeroId,
                        Title = rec.Title,
                        Body = rec.Body,
                        Objective = rec.Objective,
                        Current = rec.Current,
                        Max = rec.Max,
                    });
                }
            }

            return result.ToArray();
        }

        public static string CurrentCampaignId
        {
            get { return _campaignId ?? string.Empty; }
        }

        /// <summary>服务端从磁盘重新读取当前战役的任务状态并重新发布。</summary>
        public static bool Reload()
        {
            if (!Env.IsServer || Campaign.Current == null)
            {
                return false;
            }

            if (!LoadCampaign(true))
            {
                return false;
            }

            TryPublish();
            return true;
        }

        public static bool SetProgress(string heroId, string questId, int current)
        {
            if (!Env.IsServer)
            {
                return false;
            }
            if (!EnsureLoaded())
            {
                return false;
            }

            QuestRecord rec = Find(QuestStore.CleanId(heroId), QuestStore.CleanId(questId));
            if (rec == null)
            {
                return false;
            }
            if (current < 0)
            {
                current = 0;
            }
            if (current > rec.Max)
            {
                current = rec.Max;
            }
            if (rec.Current == current)
            {
                return false;
            }

            rec.Current = current;
            PersistAndPublish();
            return true;
        }

        public static bool Complete(string heroId, string questId)
        {
            if (!Env.IsServer)
            {
                return false;
            }
            if (!EnsureLoaded())
            {
                return false;
            }

            QuestRecord rec = Find(QuestStore.CleanId(heroId), QuestStore.CleanId(questId));
            if (rec == null)
            {
                return false;
            }

            Records.Remove(rec);
            Log.Info("[quest] 完成 hero=" + rec.HeroId + " quest=" + rec.QuestId);
            PersistAndPublish();
            return true;
        }

        public static bool Has(string heroId, string questId)
        {
            return Find(QuestStore.CleanId(heroId), QuestStore.CleanId(questId)) != null;
        }

        public static int Progress(string heroId, string questId)
        {
            QuestRecord rec = Find(QuestStore.CleanId(heroId), QuestStore.CleanId(questId));
            return rec == null ? -1 : rec.Current;
        }

        internal static Hero ResolveLocalHero()
        {
            try
            {
                Func<Hero> provider = LocalHeroProvider;
                if (provider != null)
                {
                    Hero hero = provider();
                    if (hero != null)
                    {
                        return hero;
                    }
                }
            }
            catch
            {
                // ignore
            }

            try
            {
                return Hero.MainHero;
            }
            catch
            {
                return null;
            }
        }

        internal static void OnSessionLaunched()
        {
            if (!Env.IsServer)
            {
                return;
            }

            LoadCampaign(true);
            TryPublish();
        }

        private static bool EnsureLoaded()
        {
            if (Campaign.Current == null)
            {
                return false;
            }

            string id = null;
            try
            {
                id = Campaign.Current.UniqueGameId;
            }
            catch
            {
                // ignore
            }

            if (_loaded && string.Equals(_campaignId, id, StringComparison.Ordinal))
            {
                return true;
            }

            return LoadCampaign(false);
        }

        private static bool LoadCampaign(bool force)
        {
            if (!Env.IsServer || Campaign.Current == null)
            {
                return false;
            }

            string id;
            try
            {
                id = Campaign.Current.UniqueGameId;
            }
            catch
            {
                return false;
            }

            if (string.IsNullOrEmpty(id))
            {
                return false;
            }
            if (!force && _loaded && string.Equals(_campaignId, id, StringComparison.Ordinal))
            {
                return true;
            }

            Records.Clear();
            string path;
            bool found;
            Records.AddRange(QuestStore.Load(id, out path, out found));
            _campaignId = id;
            _loaded = true;
            _dirty = true;
            _publishWarned = false;
            Log.Info("[quest] 载入 campaign=" + id + " 条数=" + Records.Count
                + " 文件=" + (path ?? "?") + (found ? "" : "（不存在，空状态）"));
            return true;
        }

        private static QuestRecord Find(string heroId, string questId)
        {
            if (heroId.Length == 0 || questId.Length == 0)
            {
                return null;
            }

            for (int i = 0; i < Records.Count; i++)
            {
                QuestRecord rec = Records[i];
                if (string.Equals(rec.HeroId, heroId, StringComparison.Ordinal)
                    && string.Equals(rec.QuestId, questId, StringComparison.Ordinal))
                {
                    return rec;
                }
            }

            return null;
        }

        private static void PersistAndPublish()
        {
            if (string.IsNullOrEmpty(_campaignId))
            {
                return;
            }

            string path;
            if (!QuestStore.Save(_campaignId, Records, out path))
            {
                Log.Warn("[quest] 保存任务状态失败: " + (path ?? "?"));
            }

            _dirty = true;
            TryPublish();
        }

        private static void TryPublish()
        {
            if (!Env.IsServer || !_loaded || !_dirty || !SyncKernel.Available)
            {
                return;
            }

            int before = SyncKernel.LastRev(QuestConstants.DocKey);
            bool sent = SyncKernel.Publish(QuestConstants.DocKey, FillDocument);
            int after = SyncKernel.LastRev(QuestConstants.DocKey);
            if (sent || after > before)
            {
                _dirty = false;
                _publishWarned = false;
            }
        }

        private static void FillDocument(SyncWriter writer)
        {
            writer.Add(Records.Count);
            for (int i = 0; i < Records.Count; i++)
            {
                QuestRecord rec = Records[i];
                writer.Add(rec.HeroId);
                writer.Add(rec.QuestId);
                writer.Add(rec.GiverHeroId ?? string.Empty);
                writer.Add(rec.Current);
                writer.Add(rec.Max);
                writer.Add(rec.Title ?? string.Empty);
                writer.Add(rec.Body ?? string.Empty);
                writer.Add(rec.Objective ?? string.Empty);
            }
        }

        private static void ResetSession()
        {
            Records.Clear();
            _campaignId = null;
            _loaded = false;
            _dirty = false;
            _publishWarned = false;
            try
            {
                QuestMirror.ClearDisplays();
            }
            catch (Exception e)
            {
                Log.Warn("[quest] 清理任务显示失败: " + e.Message);
            }
        }
    }
}
