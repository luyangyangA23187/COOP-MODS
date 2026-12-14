using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace LivingCharacters
{
    public sealed class LivingCharactersBehavior : CampaignBehaviorBase
    {
        private static long _lastPerfTicks;
        private static long _totalCalls;

        /// <summary>存档写失败必须沿用最后成功引用；写空串会让读档忽略仍存在的外部记忆。</summary>
        private static string _lastMemRef;
        private static string _lastMemRefCampaignId;
        private static string _memoryCampaignId;

        internal static bool IsSameCampaign(string left, string right)
        {
            return !string.IsNullOrEmpty(left) && !string.IsNullOrEmpty(right)
                && string.Equals(left, right, StringComparison.Ordinal);
        }

        public override void RegisterEvents()
        {
            if (!Env.IsServer)
            {
                return;
            }

            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, EventCollector.OnMapEventEnded);
            CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, EventCollector.OnHeroKilled);
            CampaignEvents.HeroPrisonerReleased.AddNonSerializedListener(this, EventCollector.OnPrisonerReleased);
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, EventCollector.OnSettlementOwnerChanged);
            // 原版只在适配通过且配偶指针写入后派发；不要给 Apply 挂会误报拒绝调用的 postfix。
            CampaignEvents.BeforeHeroesMarried.AddNonSerializedListener(this, OnBeforeHeroesMarried);

            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, PersonalityHooks.OnMapEventEndedStance);

            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, WarExhaustion.OnMapEventEnded);
            CampaignEvents.VillageLooted.AddNonSerializedListener(this, WarExhaustion.OnVillageLooted);
            CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, WarExhaustion.OnHeroKilled);
            CampaignEvents.HeroPrisonerTaken.AddNonSerializedListener(this, WarExhaustion.OnHeroPrisonerTaken);
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, WarExhaustion.OnSettlementOwnerChanged);
            CampaignEvents.MobilePartyDestroyed.AddNonSerializedListener(this, WarExhaustion.OnMobilePartyDestroyed);
            CampaignEvents.OnSiegeEventStartedEvent.AddNonSerializedListener(this, WarExhaustion.OnSiegeStarted);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, WarExhaustion.OnDailyTick);
            CampaignEvents.MakePeace.AddNonSerializedListener(this, WarExhaustion.OnPeace);
            // 诸侯自建军团（每 6 小时）+ 久战请和（每天）。
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, WorldInitiative.OnHourlyTick);
            CampaignEvents.DailyTickClanEvent.AddNonSerializedListener(this, WorldInitiative.OnDailyTickClan);
            // 封地月度施政：21 天一月，只在服务端结算。
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, SettlementGovernance.OnDailyTick);

            if (ThirdPartyIntervention.Ready)
            {
                CampaignEvents.MapEventStarted.AddNonSerializedListener(this, ThirdPartyIntervention.OnMapEventStarted);
                CampaignEvents.MapEventEnded.AddNonSerializedListener(this, ThirdPartyIntervention.OnMapEventEnded);
                CampaignEvents.OnPartyAddedToMapEventEvent.AddNonSerializedListener(this, ThirdPartyIntervention.OnPartyAddedToMapEvent);
                CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, ThirdPartyIntervention.OnHourlyTick);
                Log.Info("[tp] 战斗开场事件已订阅（兜底口；主口是 MapEvent.Initialize 后置）"
                    + " + 进场/核单口（在飞订单）");
            }
            else
            {
                Log.Info("[tp] 第三方介入已关闭（ai_third_party）");
            }

            // GoToPoint/GoToSettlement 必须在 HourlyTick 下令；GetBestInitiativeBehavior 后置会被旧 bestTargetPoint 覆盖。
            // 本行为注册与 Install 顺序不固定，不能用 Installed 门控；OnHourlyTick 自行检查。
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, PersonalityDrivePatch.OnHourlyTick);
            // 行军指令记账：只记内存，每小时核对一次（结论落 [track] 日志）。
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, MapActionTracking.OnHourlyTick);
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, MapActionTracking.OnSessionLaunched);

            // 恩情记账 + 报恩救援（PM HonorDebtBehavior）：与 EventCollector 各自订阅同一释放事件。
            CampaignEvents.HeroPrisonerTaken.AddNonSerializedListener(this, HonorDebt.OnPrisonerTaken);
            CampaignEvents.HeroPrisonerReleased.AddNonSerializedListener(this, HonorDebt.OnPrisonerReleased);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, HonorDebt.OnHourlyTick);
            CampaignEvents.OnGameLoadFinishedEvent.AddNonSerializedListener(this, HonorDebt.RefreshHeld);

            // 交情账本（日累积 / 周衰减）、后台关系演化（日配额 + 每小时推进）、声望分（战果 / 阵斩 / 竞技场）。
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, SocialBonds.OnDailyTick);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, NaturalRelations.OnDailyTick);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, NaturalRelations.OnHourlyTick);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, Admiration.OnDailyTick);
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, Admiration.OnMapEventEnded);
            CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, Admiration.OnHeroKilled);
            // 慷慨赠金（PM GenerosityGiftBehavior）：每天一次，金币与关系都由 Coop 的补丁广播。
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, GenerosityGift.OnDailyTick);

            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.TickEvent.AddNonSerializedListener(this, OnTick);
            // 同进程新战役不会走 Import/Clear；若不在 OnNewGameCreated 清空，上一档记忆会混入并写入新档。
            // 只能用原版新战役事件判定；读档由 Import 自己清空。
            CampaignEvents.OnNewGameCreatedEvent.AddNonSerializedListener(this, OnNewGameCreated);
        }

        private static void OnTick(float dt)
        {
            long now = Stopwatch.GetTimestamp();
            if (_lastPerfTicks == 0)
            {
                _lastPerfTicks = now;
                return;
            }
            if (now - _lastPerfTicks < Stopwatch.Frequency * 60L)
            {
                return;
            }
            _lastPerfTicks = now;

            long calls;
            double avgMicros;
            PersonalityCalculator.TakeStats(out calls, out avgMicros);
            if (calls <= 0)
            {
                return;
            }
            _totalCalls += calls;
            Log.Info("[perf] 性格计算 " + calls + " 次/分钟"
                + " 平均 " + F(avgMicros) + " µs"
                + " 合计 " + F(calls * avgMicros / 1000d) + " ms/分钟"
                + " 累计 " + _totalCalls + " 次");
        }

        private static void BenchmarkAll()
        {
            try
            {
                List<Hero> heroes = new List<Hero>();
                foreach (Hero hero in Hero.AllAliveHeroes)
                {
                    if (hero != null)
                    {
                        heroes.Add(hero);
                    }
                }

                // 指纹必须与遍历顺序无关：按 StringId 排序后再折。
                heroes.Sort(delegate(Hero a, Hero b)
                {
                    return string.CompareOrdinal(a.StringId ?? string.Empty, b.StringId ?? string.Empty);
                });

                long t0 = Stopwatch.GetTimestamp();
                ulong digest = 14695981039346656037UL;
                for (int i = 0; i < heroes.Count; i++)
                {
                    string id = heroes[i].StringId ?? string.Empty;
                    digest = HashString(digest, id);
                    PersonalityVector v = PersonalityCalculator.Compute(heroes[i]);
                    digest = HashFloat(digest, v.Aggression);
                    digest = HashFloat(digest, v.Defensiveness);
                    digest = HashFloat(digest, v.Raiding);
                    digest = HashFloat(digest, v.Diplomacy);
                    digest = HashFloat(digest, v.Economy);
                    digest = HashFloat(digest, v.Social);
                    digest = HashFloat(digest, v.Combat);
                    digest = HashFloat(digest, v.RiskTaking);
                    digest = HashFloat(digest, v.Loyalty);
                    digest = HashFloat(digest, v.Mercy);
                }
                double ms = (Stopwatch.GetTimestamp() - t0) * 1000d / Stopwatch.Frequency;
                Log.Info("[perf] 全表重算 heroes=" + heroes.Count
                    + " 合计 " + F(ms) + " ms"
                    + " 平均 " + F(heroes.Count == 0 ? 0d : ms * 1000d / heroes.Count) + " µs/人"
                    + " digest=0x" + digest.ToString("X16")
                    + " days=" + F(CampaignTime.Now.ToDays));
            }
            catch (Exception e)
            {
                Log.Error("[perf] 全表重算失败", e);
            }
        }

        // FNV-1a 64：只做整数运算，跨进程 / 跨运行时都应该得到同一个值。
        private static ulong HashString(ulong h, string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                h = HashByte(h, (byte)(text[i] & 0xFF));
                h = HashByte(h, (byte)((text[i] >> 8) & 0xFF));
            }
            return h;
        }

        private static ulong HashFloat(ulong h, float value)
        {
            uint bits = (uint)BitConverter.ToInt32(BitConverter.GetBytes(value), 0);
            for (int i = 0; i < 4; i++)
            {
                h = HashByte(h, (byte)(bits & 0xFF));
                bits >>= 8;
            }
            return h;
        }

        private static ulong HashByte(ulong h, byte b)
        {
            h ^= b;
            h *= 1099511628211UL;
            return h;
        }

        private static void OnBeforeHeroesMarried(Hero first, Hero second, bool showNotification)
        {
            EventCollector.OnMarriage(first, second);
        }

        public override void SyncData(IDataStore dataStore)
        {
            // 读档初值用 MissingMode（-2）区分「存档不含 LC 键（单人导入 / 首次挂 LC）」与「显式存了 LegacyMode=0」。
            try
            {
                int mode = dataStore.IsLoading ? PersonalityState.MissingMode : PersonalityState.LegacyMode;
                string seed = string.Empty;
                int version = PersonalityState.LegacyAlgorithmVersion;
                if (dataStore.IsSaving && !PersonalityState.TrySnapshot(out mode, out seed, out version))
                {
                    // 不写成一个貌似合法的 Legacy 存档：那会在下次读档时悄悄改全套性格。
                    mode = -1;
                    version = -1;
                    Log.Error("[personality] 世界状态尚未就绪，本次存档写入无效标记；不会冒充旧档", null);
                }
                dataStore.SyncData("LC_PersonalityMode", ref mode);
                dataStore.SyncData("LC_PersonalitySeed", ref seed);
                dataStore.SyncData("LC_PersonalityVersion", ref version);
                if (dataStore.IsLoading)
                {
                    if (mode == PersonalityState.MissingMode)
                    {
                        Log.Info("[personality] 存档不含 LC 世界种子（单人导入或首次启用），按新战役生成随机种子");
                        PersonalityState.BeginNewCampaign();
                    }
                    else
                    {
                        PersonalityState.LoadServer(mode, seed, version);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[personality] 世界状态存档同步失败", e);
            }

            // 原版存档条目长度是 int16，超过 32767 会把长度写成负数并导致整档不可读。
            // 存档只存外部存储的修订引用；正文由 MemoryArchive 写到外部存储。
            try
            {
                string reference = string.Empty;
                string campaignId = Campaign.Current == null ? null : Campaign.Current.UniqueGameId;

                if (dataStore.IsSaving)
                {
                    string payload = MemoryStore.Instance.Export();
                    string saved = MemoryArchive.TrySave(campaignId, payload, MemoryStore.Instance.Count);
                    if (!string.IsNullOrEmpty(saved))
                    {
                        reference = saved;
                        _lastMemRef = saved;
                        _lastMemRefCampaignId = campaignId;
                        _memoryCampaignId = campaignId;
                    }
                    else if (!string.IsNullOrEmpty(_lastMemRef)
                        && IsSameCampaign(_lastMemRefCampaignId, campaignId))
                    {
                        // 只有同战役才能沿用上一次的引用，不能把另一时间线写进当前存档。
                        reference = _lastMemRef;
                        Log.Warn("[save] 记忆库本次没写成功，沿用上一次的引用 "
                            + MemoryArchive.Describe(_lastMemRef) + "（内存 " + MemoryStore.Instance.Count
                            + " 条可能比存档多几条，下个存档重试）");
                    }
                    else if (!string.IsNullOrEmpty(_lastMemRef))
                    {
                        Log.Warn("[save] 上次记忆引用属于另一战役或缺少 campaignId，本次不沿用该引用");
                    }
                    dataStore.SyncData("LC_MemRef", ref reference);
                    Log.Info("[save] 记忆库 " + MemoryStore.Instance.Count + " 条 / " + payload.Length
                        + " 字节 → 外部存储 " + MemoryArchive.Describe(reference)
                        + (string.IsNullOrEmpty(saved)
                            ? (string.IsNullOrEmpty(reference)
                                ? "（写入失败，本次无可用引用）"
                                : "（写入失败，已沿用同战役上一次引用）")
                            : string.Empty));
                }
                else
                {
                    dataStore.SyncData("LC_MemRef", ref reference);

                    string payload;
                    string why;
                    if (MemoryArchive.TryLoad(reference, out payload, out why))
                    {
                        MemoryStore.Instance.Import(payload);
                        _lastMemRef = reference;
                        _lastMemRefCampaignId = campaignId;
                        _memoryCampaignId = campaignId;
                        Log.Info("[save] 记忆库 ← 外部存储 " + MemoryArchive.Describe(reference)
                            + " → " + MemoryStore.Instance.Count + " 条");
                    }
                    else if (IsSameCampaign(_memoryCampaignId, campaignId))
                    {
                        // 同战役的暂时 I/O 失败可以保留内存，下次存档再重试。
                        Log.Warn("[save] 记忆库没读到：外部存储不可用（" + why
                            + "）；保留当前战役内存 "
                            + MemoryStore.Instance.Count + " 条，下次存档会重试");
                    }
                    else
                    {
                        int stale = MemoryStore.Instance.Count;
                        MemoryStore.Instance.Clear();
                        _memoryCampaignId = campaignId;
                        _lastMemRef = null;
                        _lastMemRefCampaignId = null;
                        Log.Warn("[save] 当前存档的记忆不可用，且内存属于另一战役或来源未知；已丢弃跨档残留 "
                            + stale + " 条（" + why + "）");
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[save] sync failed", e);
            }

            try
            {
                string exh = dataStore.IsSaving ? WarExhaustion.Export() : string.Empty;
                dataStore.SyncData("LC_WarExhaustion", ref exh);
                if (dataStore.IsLoading)
                {
                    WarExhaustion.Import(exh);
                    Log.Info("[save] loaded war-exhaustion buckets=" + WarExhaustion.Count);
                }
                else if (!string.IsNullOrEmpty(exh))
                {
                    int exhBytes = Encoding.UTF8.GetByteCount(exh);
                    if (exhBytes > 24000)
                    {
                        Log.Warn("[save] 厌战分桶字符串 " + exhBytes + " 字节，接近存档单条目上限（32767），"
                            + "请调低 livingCharacters.max_war_exhaustion_buckets / _bytes");
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[save] war-exhaustion sync failed", e);
            }

            try
            {
                string debts = dataStore.IsSaving ? HonorDebt.Serialize() : string.Empty;
                dataStore.SyncData("LC_HonorDebt", ref debts);
                if (dataStore.IsLoading)
                {
                    HonorDebt.Load(debts);
                    Log.Info("[save] loaded honor-debts=" + HonorDebt.Count);
                }
            }
            catch (Exception e)
            {
                Log.Error("[save] honor-debt sync failed", e);
            }

            try
            {
                string bonds = dataStore.IsSaving ? SocialBonds.Serialize() : string.Empty;
                dataStore.SyncData("LC_SocialBonds", ref bonds);
                if (dataStore.IsLoading)
                {
                    SocialBonds.Load(bonds);
                    Log.Info("[save] loaded social-bonds=" + SocialBonds.Count);
                }
            }
            catch (Exception e)
            {
                Log.Error("[save] social-bond sync failed", e);
            }

            try
            {
                string merits = dataStore.IsSaving ? Admiration.Serialize() : string.Empty;
                dataStore.SyncData("LC_Admiration", ref merits);
                if (dataStore.IsLoading)
                {
                    Admiration.Load(merits);
                    Log.Info("[save] loaded admiration=" + Admiration.Count);
                }
            }
            catch (Exception e)
            {
                Log.Error("[save] admiration sync failed", e);
            }

            try
            {
                string gifts = dataStore.IsSaving ? GenerosityGift.Serialize() : string.Empty;
                string giftGlobal = dataStore.IsSaving ? GenerosityGift.GlobalSerialize() : string.Empty;
                dataStore.SyncData("LC_GiftCooldown", ref gifts);
                dataStore.SyncData("LC_GiftGlobal", ref giftGlobal);
                if (dataStore.IsLoading)
                {
                    GenerosityGift.Load(gifts);
                    GenerosityGift.GlobalLoad(giftGlobal);
                    Log.Info("[save] loaded gift-cooldowns=" + GenerosityGift.Count);
                }
            }
            catch (Exception e)
            {
                Log.Error("[save] gift-cooldown sync failed", e);
            }

            try
            {
                string offers = dataStore.IsSaving ? GiftService.Serialize() : string.Empty;
                dataStore.SyncData("LC_GiftOffers", ref offers);
                if (dataStore.IsLoading)
                {
                    GiftService.Load(offers);
                    Log.Info("[save] loaded gift-offers=" + GiftService.Count);
                }
            }
            catch (Exception e)
            {
                Log.Error("[save] gift-offer sync failed", e);
            }
        }

        private static void OnNewGameCreated(CampaignGameStarter starter)
        {
            try
            {
                PersonalityState.BeginNewCampaign();

                _lastMemRef = null;
                _lastMemRefCampaignId = null;
                _memoryCampaignId = Campaign.Current == null ? null : Campaign.Current.UniqueGameId;

                int before = MemoryStore.Instance.Count;
                int buckets = WarExhaustion.Count;
                int debts = HonorDebt.Count;
                int bonds = SocialBonds.Count;
                int merits = Admiration.Count;
                int gifts = GenerosityGift.Count;
                int offers = GiftService.Count;
                MemoryStore.Instance.Clear();
                WarExhaustion.Clear();
                HonorDebt.Clear();
                SocialBonds.Clear();
                Admiration.Clear();
                NaturalRelations.Clear();
                WorldInitiative.Clear();
                SettlementGovernance.Clear();
                GenerosityGift.Clear();
                GiftService.Clear();
                if (before > 0 || buckets > 0 || debts > 0 || bonds > 0 || merits > 0 || gifts > 0 || offers > 0)
                {
                    Log.Info("[save] 新战役：清掉上一局残留（records=" + before
                        + " war-exhaustion=" + buckets + " honor-debts=" + debts
                        + " social-bonds=" + bonds + " admiration=" + merits
                        + " gifts=" + gifts + " offers=" + offers + "）");
                }

            }
            catch (Exception e)
            {
                Log.Error("[save] 新战役清理失败", e);
            }
        }

        private static void OnSessionLaunched(CampaignGameStarter starter)
        {
            Log.Info("[session] launched; records=" + MemoryStore.Instance.Count
                + " personality=" + PersonalityState.Describe());

            ItemLedger.DumpOnSessionStart();

            BenchmarkAll();
            // 全表重算只是启动测量，不能计入运行期 perf 统计。
            long discard;
            double discardAvg;
            PersonalityCalculator.TakeStats(out discard, out discardAvg);
            _lastPerfTicks = 0;
            SelfTest.MaybeRun();
        }

        private static string F(double v)
        {
            return v.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }
}
