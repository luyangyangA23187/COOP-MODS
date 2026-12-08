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
    /// <summary>服务端唯一战役行为：订阅事件、存档、进战役时自检。</summary>
    public sealed class LivingCharactersBehavior : CampaignBehaviorBase
    {
        /// <summary>性能计量的上一次输出时刻（实时秒），0 表示还没开始。</summary>
        private static long _lastPerfTicks;
        private static long _totalCalls;

        /// <summary>
        /// 最近一次成功写入外部存储的记忆库引用。
        /// 本次存档写失败时沿用它而不是写空串——否则存档里"记忆库"变成空引用，
        /// 读档时整份记忆被当成不存在（外部文件其实还在，只是没人指向它）。
        /// </summary>
        private static string _lastMemRef;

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

            // 战斗结束：按性格给双方统领设战场主动性（PM ApplyPersonalityBattleStance）。
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, PersonalityHooks.OnMapEventEndedStance);

            // 厌战：PM WarExhaustionBehavior 的 9 个事件源（公式层，纯累积状态，只在服务端）。
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, WarExhaustion.OnMapEventEnded);
            CampaignEvents.VillageLooted.AddNonSerializedListener(this, WarExhaustion.OnVillageLooted);
            CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, WarExhaustion.OnHeroKilled);
            CampaignEvents.HeroPrisonerTaken.AddNonSerializedListener(this, WarExhaustion.OnHeroPrisonerTaken);
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, WarExhaustion.OnSettlementOwnerChanged);
            CampaignEvents.MobilePartyDestroyed.AddNonSerializedListener(this, WarExhaustion.OnMobilePartyDestroyed);
            CampaignEvents.OnSiegeEventStartedEvent.AddNonSerializedListener(this, WarExhaustion.OnSiegeStarted);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, WarExhaustion.OnDailyTick);
            CampaignEvents.MakePeace.AddNonSerializedListener(this, WarExhaustion.OnPeace);

            // 第三方介入：战斗开场扫半径内的第三方部队，按性格让它们杀进来 / 背刺 / 趁火打劫。
            // **主触发是 `MapEvent.Initialize` 的 Harmony 后置**（`ThirdPartyIntervention.Install`），
            // 这里订阅的 `MapEventStarted` 是兜底口（两个口用 BattleId 去重）。
            if (ThirdPartyIntervention.Ready)
            {
                CampaignEvents.MapEventStarted.AddNonSerializedListener(this, ThirdPartyIntervention.OnMapEventStarted);
                CampaignEvents.MapEventEnded.AddNonSerializedListener(this, ThirdPartyIntervention.OnMapEventEnded);
                // Coop 里战斗期间时间照走：我们下的「去战场」令要几个游戏小时才到，
                // 这一段靠下面两个口盯着 —— 进场时打「应验」，每小时核一次订单（被换令就补）。
                CampaignEvents.OnPartyAddedToMapEventEvent.AddNonSerializedListener(this, ThirdPartyIntervention.OnPartyAddedToMapEvent);
                CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, ThirdPartyIntervention.OnHourlyTick);
                Log.Info("[tp] 战斗开场事件已订阅（兜底口；主口是 MapEvent.Initialize 后置）"
                    + " + 进场/核单口（在飞订单）");
            }
            else
            {
                Log.Info("[tp] 第三方介入已关闭（ai_third_party）");
            }

            // 人格驱动（`ai_drive`）的「驰援友军 / 回防老家」两档：2026-11-29 从 AI 决策后置搬到这里。
            // 那两档下的是 `GoToPoint` / `GoToSettlement`，走决策后置会被原版用「调模型前缓存的旧坐标」
            // 覆盖成原地不动（详见 `PersonalityDrivePatch.OnHourlyTick` 的注释）；放在小时事件里下 `SetMove*`
            // 才不会被覆盖。这里**不按 `Installed` 门控**：本行为注册与 `Install()` 的先后没保证，
            // `OnHourlyTick` 自己会检查。
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, PersonalityDrivePatch.OnHourlyTick);

            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.TickEvent.AddNonSerializedListener(this, OnTick);
            // 2026-11-27 评审修正（P1-4）：同一进程内的第二个战役会把上一档的记忆带进来。
            // `MemoryStore.Clear()` 原来只有 `Import()`（读档）会调，而「新开一局」既不读档
            // 也不清表 —— 旧档的 `lord_1_1` 记录会显示在新档里，服务端下次存档时还会
            // 把整份 `_records` 写进新档的 `LC_Memory`（指向新档里不存在的角色）。
            // 新战役是唯一需要清空的时刻，用原版事件精确判定，不去猜 SyncData 的调用顺序。
            CampaignEvents.OnNewGameCreatedEvent.AddNonSerializedListener(this, OnNewGameCreated);
        }

        /// <summary>
        /// 每分钟打一行 [perf]：性格计算（`PersonalityCalculator.Compute`）的调用频率与平均耗时。
        /// 2026-11-26 临时计量，用于评估「去掉性格缓存」的真实成本；结论定下来后可以删掉这个订阅。
        /// </summary>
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

        /// <summary>开局把所有活着的英雄算一遍，给出「一次全表重算」的绝对成本；顺便打一个全表指纹。</summary>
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

        public override void SyncData(IDataStore dataStore)
        {
            // 性格世界状态只有三个小字段，直接进原版存档。旧档缺少这些键时保留初始值
            // 0 / 空 / 0，LoadServer 因而精确沿用旧 StringId 算法；新档在 OnNewGameCreated 生成种子。
            try
            {
                int mode = PersonalityState.LegacyMode;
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
                    PersonalityState.LoadServer(mode, seed, version);
                }
            }
            catch (Exception e)
            {
                Log.Error("[personality] 世界状态存档同步失败", e);
            }

            // 记忆库不再进存档（2026-11-28）：原版存档格式的条目长度是 int16，单个条目
            // 超过 32767 字节就会把长度写成负数 → 整份存档读不开。整份记忆库当一个大字符串
            // 存的就是这种条目（689 条 = 64,532 字节）。
            // 现在存档里只写一个引用（rev + 摘要 + 条数），正文落在
            // `CoopData\LivingCharacters\store\`，见 Server\MemoryArchive.cs。
            try
            {
                string reference = string.Empty;
                string legacy = string.Empty;

                if (dataStore.IsSaving)
                {
                    string payload = MemoryStore.Instance.Export();
                    string saved = MemoryArchive.TrySave(Campaign.Current.UniqueGameId, payload, MemoryStore.Instance.Count);
                    if (!string.IsNullOrEmpty(saved))
                    {
                        reference = saved;
                        _lastMemRef = saved;
                    }
                    else if (!string.IsNullOrEmpty(_lastMemRef))
                    {
                        // 写失败时沿用上一次的引用：外部文件还在，只是这次没写新修订。
                        reference = _lastMemRef;
                        Log.Warn("[save] 记忆库本次没写成功，沿用上一次的引用 "
                            + MemoryArchive.Describe(_lastMemRef) + "（内存 " + MemoryStore.Instance.Count
                            + " 条可能比存档多几条，下个存档重试）");
                    }
                    dataStore.SyncData("LC_MemRef", ref reference);
                    // 不写 LC_Memory：新存档里不再有那个大字符串。
                    Log.Info("[save] 记忆库 " + MemoryStore.Instance.Count + " 条 / " + payload.Length
                        + " 字节 → 外部存储 " + MemoryArchive.Describe(reference)
                        + (string.IsNullOrEmpty(saved) ? "（写入失败，已沿用上一次引用）" : string.Empty));
                }
                else
                {
                    dataStore.SyncData("LC_MemRef", ref reference);
                    dataStore.SyncData("LC_Memory", ref legacy);

                    string payload;
                    string why;
                    if (MemoryArchive.TryLoad(reference, out payload, out why))
                    {
                        MemoryStore.Instance.Import(payload);
                        _lastMemRef = reference;
                        Log.Info("[save] 记忆库 ← 外部存储 " + MemoryArchive.Describe(reference)
                            + " → " + MemoryStore.Instance.Count + " 条");
                    }
                    else if (!string.IsNullOrEmpty(legacy))
                    {
                        // 旧存档（或外部存储刚丢）的兜底：把存档里那串迁出来，下次存档写成引用。
                        MemoryStore.Instance.Import(legacy);
                        Log.Warn("[save] 外部存储不可用（" + why + "），改用存档内旧 LC_Memory："
                            + MemoryStore.Instance.Count + " 条 / " + legacy.Length + " 字节；下次存档迁到外部存储");
                    }
                    else
                    {
                        // 2026-11-29 评审 P1：这里原来是 Clear() + 一行 WARN —— 外部存储
                        // 一时读不到（文件被占用/盘符没挂上）就把整份记忆清空，用户看到
                        // "人格、恩怨全忘"。现在**不清**：读不到就保留内存现状（新战役本来就是空的），
                        // 并把失败原因和"下次存档会重试"写清楚。
                        Log.Warn("[save] 记忆库没读到：外部存储不可用（" + why
                            + "），存档里也没有旧 LC_Memory；保留内存现有 " + MemoryStore.Instance.Count
                            + " 条，下次存档会重试");
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[save] sync failed", e);
            }

            try
            {
                string exh = WarExhaustion.Export();
                dataStore.SyncData("LC_WarExhaustion", ref exh);
                if (dataStore.IsLoading)
                {
                    WarExhaustion.Import(exh);
                    Log.Info("[save] loaded war-exhaustion buckets=" + WarExhaustion.Count);
                }
                else if (!string.IsNullOrEmpty(exh))
                {
                    // Export 已经按 Config.MaxWarExhaustionBuckets / MaxWarExhaustionBytes 裁剪过；
                    // 这里再量一次 UTF-8 字节数，逼近 int16 上限（32767）就必须报警。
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
        }

        /// <summary>
        /// 新战役开始：清掉上一个战役残留的记忆与厌战分桶。
        /// 只在「新开一局」时清——读档走 `Import()`，那本来就会先 `Clear()`。
        /// </summary>
        private static void OnNewGameCreated(CampaignGameStarter starter)
        {
            try
            {
                // 只有原版的新战役事件能到这里；读档在 SyncData 中恢复，绝不重抽。
                PersonalityState.BeginNewCampaign();

                int before = MemoryStore.Instance.Count;
                int buckets = WarExhaustion.Count;
                if (before > 0 || buckets > 0)
                {
                    MemoryStore.Instance.Clear();
                    WarExhaustion.Clear();
                    Log.Info("[save] 新战役：清掉上一局残留（records=" + before
                        + " war-exhaustion=" + buckets + "）");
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

            // 物品账本：进入战役就导出一份（丢东西以后要拿它和更早的存档做差）。
            ItemLedger.DumpOnSessionStart();

            BenchmarkAll();
            // 全表重算只是测量，不要把它算进运行期的 [perf] 统计里。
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
