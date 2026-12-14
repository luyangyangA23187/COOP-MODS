using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace LivingCharacters
{
    /// <summary>照抄 PM PersonalityWorldInitiativeBehavior：诸侯自建军团救援被围边地（每 6 游戏小时一轮）、久战家族主动请和（每天一轮）。
    /// 只搬判定与执行：PM 的 ResolveArmyActions（每日兜底解散军团 / 战况播报）、PMEventPush、SyncData 都不搬；
    /// 军团建起来后由原版行军逻辑接走，冷却只在服务端会话内存里，不落存档、不同步。</summary>
    internal static class WorldInitiative
    {
        // PM 值：扫描节奏与冷却
        private const int ArmyScanHourModulo = 6;
        private const float ArmyCooldownDays = 14f;
        private const float PeaceCooldownDays = 20f;
        private const float PeaceMinInfluence = 100f;
        private const float PeaceGraceDays = 5f;

        // PM 值：距离门槛
        private const float ThreatEnemyRadius = 18f;
        private const float MaxLordDistance = 55f;

        // PM 值：建军团概率
        private const float ArmyBaseChance = 0.38f;
        private const float ArmyDispositionWeight = 0.22f;
        private const float ArmyBesiegedBonus = 0.12f;
        private const float ArmyStrengthWeight = 0.1f;
        private const float ArmyStrengthClampMin = -0.15f;
        private const float ArmyStrengthClampMax = 0.15f;
        private const float ArmyAffinityWeight = 0.05f;
        private const float ArmyAffinityClampMin = -0.1f;
        private const float ArmyAffinityClampMax = 0.1f;
        private const float ArmyChanceMin = 0.08f;
        private const float ArmyChanceMax = 0.72f;

        // PM 值：请和概率
        private const float PeaceBaseChance = 0.06f;
        private const float PeaceDispositionWeight = 0.12f;
        private const float PeaceExhaustionWeight = 0.18f;
        private const float PeaceMarginCap = 0.12f;
        private const float PeaceMarginDivisor = 1500f;
        private const float PeaceChanceMin = 0.02f;
        private const float PeaceChanceMax = 0.42f;
        private const float PeaceAffinityWeight = 0.08f;
        private const float PeaceAffinityClamp = 0.12f;

        private static readonly Dictionary<string, float> _armyCooldowns =
            new Dictionary<string, float>(StringComparer.Ordinal);

        private static readonly Dictionary<string, float> _peaceClanCooldowns =
            new Dictionary<string, float>(StringComparer.Ordinal);

        private static readonly Dictionary<string, float> _peaceKingdomCooldowns =
            new Dictionary<string, float>(StringComparer.Ordinal);

        private static readonly List<string> _stale = new List<string>();

        /// <summary>PM OnHourlyTick 只做「每 6 小时一次」的建军团扫描；PM 自己的 ResolveArmyActions 不在移植范围内。</summary>
        public static void OnHourlyTick()
        {
            if (!Env.IsServer)
            {
                return;
            }

            try
            {
                if (!Config.Current.Enable || !Config.Current.AiEnable || !Config.Current.AiWorldInitiative
                    || Campaign.Current == null)
                {
                    return;
                }

                if ((int)CampaignTime.Now.ToHours % ArmyScanHourModulo != 0)
                {
                    return;
                }

                float day = (float)CampaignTime.Now.ToDays;
                ScanFrontierArmies(day);
            }
            catch (Exception e)
            {
                Log.Error("[wx] 军团扫描失败", e);
            }
        }

        /// <summary>PM StartFrontierArmy 外层：威胁按距离升序，命中第一个能建起来的军团就收工（每轮最多 1 个）。</summary>
        private static void ScanFrontierArmies(float day)
        {
            List<Threat> threats = CollectThreats();
            if (threats.Count == 0)
            {
                return;
            }

            threats.Sort(delegate (Threat a, Threat b) { return a.Distance.CompareTo(b.Distance); });
            for (int i = 0; i < threats.Count; i++)
            {
                try
                {
                    if (StartFrontierArmy(threats[i], day))
                    {
                        return;
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("[wx] 军团判定异常：" + e.GetType().Name + " " + e.Message);
                }
            }
        }

        /// <summary>PM StartFrontierArmy 的威胁收集：被围要地取围城方主队（距离记 0），否则取交战方领主队伍中离城门最近的一支（≤18f）。
        /// 敌国领主队伍先按势力分桶，避免「每个要地 × 全部队伍」的全量扫描。</summary>
        private static List<Threat> CollectThreats()
        {
            List<Threat> threats = new List<Threat>();

            Dictionary<IFaction, List<MobileParty>> byFaction = new Dictionary<IFaction, List<MobileParty>>();
            for (int i = 0; i < MobileParty.AllLordParties.Count; i++)
            {
                MobileParty party = MobileParty.AllLordParties[i];
                if (party == null || party.MapFaction == null || party.MapEvent != null || !party.IsLordParty)
                {
                    continue;
                }

                List<MobileParty> bucket;
                if (!byFaction.TryGetValue(party.MapFaction, out bucket))
                {
                    bucket = new List<MobileParty>();
                    byFaction.Add(party.MapFaction, bucket);
                }

                bucket.Add(party);
            }

            for (int i = 0; i < Settlement.All.Count; i++)
            {
                Settlement settlement = Settlement.All[i];
                if (settlement == null || !settlement.IsFortification)
                {
                    continue;
                }

                Clan owner = settlement.OwnerClan;
                Kingdom kingdom = owner != null ? owner.Kingdom : null;
                if (kingdom == null || kingdom.IsEliminated)
                {
                    continue;
                }

                MobileParty enemy = null;
                float distance = float.MaxValue;
                if (settlement.IsUnderSiege)
                {
                    SiegeEvent siege = settlement.SiegeEvent;
                    enemy = siege != null && siege.BesiegerCamp != null ? siege.BesiegerCamp.LeaderParty : null;
                    distance = 0f;
                }
                else
                {
                    for (int f = 0; f < kingdom.FactionsAtWarWith.Count; f++)
                    {
                        List<MobileParty> bucket;
                        if (!byFaction.TryGetValue(kingdom.FactionsAtWarWith[f], out bucket))
                        {
                            continue;
                        }

                        for (int p = 0; p < bucket.Count; p++)
                        {
                            float d = bucket[p].GetPosition2D.Distance(settlement.GatePosition.ToVec2());
                            if (d < distance && d <= ThreatEnemyRadius)
                            {
                                enemy = bucket[p];
                                distance = d;
                            }
                        }
                    }
                }

                if (enemy == null || enemy.MapFaction == null || !kingdom.IsAtWarWith(enemy.MapFaction))
                {
                    continue;
                }

                threats.Add(new Threat(settlement, enemy, distance));
            }

            return threats;
        }

        /// <summary>PM 的逐候选循环：族长按「建军团性格倾向」从高到低挨个掷骰，前面的人没掷中就轮到下一位；建成一个即返回。</summary>
        private static bool StartFrontierArmy(Threat threat, float day)
        {
            Clan owner = threat.Target.OwnerClan;
            Kingdom kingdom = owner != null ? owner.Kingdom : null;
            if (kingdom == null || kingdom.IsEliminated || kingdom.Armies.Count > 0)
            {
                return false;
            }

            List<Candidate> candidates = new List<Candidate>();
            for (int i = 0; i < MobileParty.AllLordParties.Count; i++)
            {
                MobileParty party = MobileParty.AllLordParties[i];
                if (!IsArmyCandidate(party, kingdom, threat.Target, day))
                {
                    continue;
                }

                candidates.Add(new Candidate(party, ArmyDisposition(party.LeaderHero)));
            }

            if (candidates.Count == 0)
            {
                return false;
            }

            candidates.Sort(delegate (Candidate a, Candidate b) { return b.Disposition.CompareTo(a.Disposition); });

            for (int i = 0; i < candidates.Count; i++)
            {
                MobileParty party = candidates[i].Party;
                try
                {
                    MBList<MobileParty> available;
                    if (!Campaign.Current.Models.ArmyManagementCalculationModel.CanLordCreateArmy(party, out available)
                        || available == null || available.Count == 0)
                    {
                        continue;
                    }

                    MBList<MobileParty> members = new MBList<MobileParty>();
                    for (int m = 0; m < available.Count; m++)
                    {
                        if (IsArmyMemberable(available[m]))
                        {
                            members.Add(available[m]);
                        }
                    }

                    if (members.Count == 0)
                    {
                        continue;
                    }

                    int ownStrength = party.MemberRoster.TotalManCount;
                    for (int m = 0; m < members.Count; m++)
                    {
                        ownStrength += members[m].MemberRoster.TotalManCount;
                    }

                    int enemyStrength = EnemyCount(threat.Enemy);
                    float ratio = (float)ownStrength / Math.Max(1f, (float)enemyStrength);
                    float chance = ArmyChance(candidates[i].Disposition, party.LeaderHero, threat, ratio);
                    if (MBRandom.RandomFloat > chance)
                    {
                        continue;
                    }

                    kingdom.CreateArmy(party.LeaderHero, threat.Target, Army.ArmyTypes.Defender, members);
                    if (party.Army == null || party.Army.LeaderParty != party)
                    {
                        continue;
                    }

                    SetCooldown(_armyCooldowns, party.LeaderHero.StringId, day);
                    Prune(_armyCooldowns, day, ArmyCooldownDays);
                    Log.Info("[wx] 诸侯集结 领主=" + party.LeaderHero.Name + " 王国=" + kingdom.Name
                        + " 目标=" + threat.Target.Name + " 敌=" + threat.Enemy.MapFaction.Name
                        + " 我方=" + ownStrength + " 敌方=" + enemyStrength
                        + " 距离=" + F(threat.Distance) + " p=" + F(chance));
                    return true;
                }
                catch (Exception e)
                {
                    Log.Warn("[wx] 军团候选处理失败：" + e.GetType().Name + " " + e.Message);
                }
            }

            return false;
        }

        /// <summary>PM 的候选领主条件。`DefaultBehavior` 在 1.5.7 里没有 `AiBehavior.Default`，PM 判的 `(int)==0` 就是 `Hold`。</summary>
        private static bool IsArmyCandidate(MobileParty party, Kingdom kingdom, Settlement target, float day)
        {
            if (party == null)
            {
                return false;
            }

            Hero leader = party.LeaderHero;
            if (leader == null || !leader.IsAlive || leader.IsPrisoner || leader.Clan == null || leader.Clan.Kingdom != kingdom)
            {
                return false;
            }

            // PM 判 `leader.Clan.Leader == leader`（只有家族族长能拉军团）。
            if (leader.Clan.Leader != leader)
            {
                return false;
            }

            // PM 用 `IsMainParty` + `!= Hero.MainHero` 排玩家；多人局按 Coop 的玩家身份判，Unknown 也当玩家排除。
            if (party.IsMainParty || PlayerProbe.Of(party) != PlayerKind.NotPlayer)
            {
                return false;
            }

            if (party.IsDisbanding || party.Army != null || party.MapEvent != null || party.SiegeEvent != null
                || party.CurrentSettlement != null)
            {
                return false;
            }

            if (party.Ai == null || party.Ai.DoNotMakeNewDecisions || party.DefaultBehavior != AiBehavior.Hold)
            {
                return false;
            }

            if (IsOnCooldown(_armyCooldowns, leader.StringId, day, ArmyCooldownDays))
            {
                return false;
            }

            return party.GetPosition2D.Distance(target.GatePosition.ToVec2()) < MaxLordDistance;
        }

        /// <summary>PM 对被集结队伍的过滤条件；玩家队伍额外排除（PM 只排 `IsMainParty`，多人局里那样会把玩家队伍拖进 AI 军团）。</summary>
        private static bool IsArmyMemberable(MobileParty party)
        {
            if (party == null)
            {
                return false;
            }

            if (party.IsMainParty || PlayerProbe.Of(party) != PlayerKind.NotPlayer)
            {
                return false;
            }

            if (party.IsDisbanding || party.Army != null || party.MapEvent != null || party.SiegeEvent != null
                || party.CurrentSettlement != null)
            {
                return false;
            }

            return party.Ai != null && !party.Ai.DoNotMakeNewDecisions && party.DefaultBehavior == AiBehavior.Hold;
        }

        private static float ArmyChance(float disposition, Hero leader, Threat threat, float ratio)
        {
            float affinity = 0f;
            if (leader != null && threat.Enemy.LeaderHero != null)
            {
                affinity = MemoryStore.Instance.GetImpression(leader, threat.Enemy.LeaderHero).Affinity;
            }

            float chance = ArmyBaseChance
                + disposition * ArmyDispositionWeight
                + (threat.Distance == 0f ? ArmyBesiegedBonus : 0f)
                + Clamp((ratio - 1f) * ArmyStrengthWeight, ArmyStrengthClampMin, ArmyStrengthClampMax)
                - Clamp(affinity * ArmyAffinityWeight, ArmyAffinityClampMin, ArmyAffinityClampMax);

            return Clamp(chance, ArmyChanceMin, ArmyChanceMax);
        }

        /// <summary>PM EnemyCount：有军团时算整个军团的兵力，否则算本队。</summary>
        private static int EnemyCount(MobileParty party)
        {
            if (party == null)
            {
                return 0;
            }

            if (party.Army == null)
            {
                return party.MemberRoster != null ? party.MemberRoster.TotalManCount : 0;
            }

            int total = 0;
            for (int i = 0; i < party.Army.Parties.Count; i++)
            {
                MobileParty member = party.Army.Parties[i];
                if (member != null && member.MemberRoster != null)
                {
                    total += member.MemberRoster.TotalManCount;
                }
            }

            return total;
        }

        /// <summary>PM OnDailyTickClan：逐家族判「久战请和」，家族与王国各 20 天冷却。</summary>
        public static void OnDailyTickClan(Clan clan)
        {
            if (!Env.IsServer)
            {
                return;
            }

            try
            {
                if (!Config.Current.Enable || !Config.Current.AiEnable || !Config.Current.AiWorldInitiative
                    || Campaign.Current == null)
                {
                    return;
                }

                if (clan == null || clan.IsEliminated || clan.IsUnderMercenaryService)
                {
                    return;
                }

                Kingdom kingdom = clan.Kingdom;
                Hero leader = clan.Leader;
                if (kingdom == null || leader == null || !leader.IsAlive)
                {
                    return;
                }

                if (clan.CurrentTotalStrength <= 0f || clan.Influence < PeaceMinInfluence)
                {
                    return;
                }

                // PM 排除玩家家族；`PlayerProbe` 认不出来时按普通家族处理（宁可多提一次议案，也不整局不谈和）。
                if (PlayerProbe.IsPlayer(clan))
                {
                    return;
                }

                if (CampaignElapsedDays() < PeaceGraceDays)
                {
                    return;
                }

                float day = (float)CampaignTime.Now.ToDays;
                if (HasPendingPeace(kingdom)
                    || IsOnCooldown(_peaceClanCooldowns, clan.StringId, day, PeaceCooldownDays)
                    || IsOnCooldown(_peaceKingdomCooldowns, kingdom.StringId, day, PeaceCooldownDays))
                {
                    return;
                }

                TryPeace(clan, kingdom, leader, day);
            }
            catch (Exception e)
            {
                Log.Error("[wx] 请和扫描失败", e);
            }
        }

        /// <summary>PM 的议和评估：每个交战国都要过「适合议和 / 分数 ≥ 阈值 / 赔款 ≥ 0 / 支持度 > 0 / 影响力够」，
        /// 取 `分数 + 性格×100` 最高的一案掷骰提交。</summary>
        private static void TryPeace(Clan clan, Kingdom kingdom, Hero leader, float day)
        {
            DiplomacyModel diplomacy = Campaign.Current.Models.DiplomacyModel;
            if (diplomacy == null)
            {
                return;
            }

            float disposition = PeaceDisposition(leader);
            float threshold = diplomacy.GetDecisionMakingThreshold(kingdom);

            MakePeaceKingdomDecision best = null;
            Kingdom bestEnemy = null;
            float bestScore = 0f;
            float bestPersonality = 0f;
            float bestKey = float.MinValue;

            for (int i = 0; i < kingdom.FactionsAtWarWith.Count; i++)
            {
                Kingdom enemy = kingdom.FactionsAtWarWith[i] as Kingdom;
                try
                {
                    if (enemy == null || enemy.IsEliminated || enemy.RulingClan == null)
                    {
                        continue;
                    }

                    if (!diplomacy.IsPeaceSuitable(kingdom, enemy))
                    {
                        continue;
                    }

                    float score = diplomacy.GetScoreOfDeclaringPeace(kingdom, enemy);
                    if (score < threshold)
                    {
                        continue;
                    }

                    int tributeDays;
                    int tribute = diplomacy.GetDailyTributeToPay(clan, enemy.RulingClan, out tributeDays);
                    if (tribute < 0)
                    {
                        continue;
                    }

                    MakePeaceKingdomDecision decision =
                        new MakePeaceKingdomDecision(clan, enemy, tribute, tributeDays, true, false);

                    MakePeaceKingdomDecision.MakePeaceDecisionOutcome outcome = FirstPeaceOutcome(decision);
                    if (outcome == null || !IsPeaceSupported(decision, clan, outcome))
                    {
                        continue;
                    }

                    if (clan.Influence <= (float)decision.GetInfluenceCost(clan))
                    {
                        continue;
                    }

                    float affinity = enemy.Leader != null
                        ? MemoryStore.Instance.GetImpression(leader, enemy.Leader).Affinity
                        : 0f;
                    float personality = disposition + Clamp(affinity * PeaceAffinityWeight, -PeaceAffinityClamp, PeaceAffinityClamp);

                    float key = score + personality * 100f;
                    if (key <= bestKey)
                    {
                        continue;
                    }

                    bestKey = key;
                    best = decision;
                    bestEnemy = enemy;
                    bestScore = score;
                    bestPersonality = personality;
                }
                catch (Exception e)
                {
                    Log.Warn("[wx] 请和评估失败 家族=" + clan.Name + "：" + e.GetType().Name + " " + e.Message);
                }
            }

            if (best == null)
            {
                return;
            }

            float exhaustion = Config.Current.AiWarExhaustion ? WarExhaustion.GetAverage(kingdom, bestEnemy) / 100f : 0f;
            float margin = Math.Max(0f, bestScore - threshold);
            float chance = Clamp(
                PeaceBaseChance
                + bestPersonality * PeaceDispositionWeight
                + exhaustion * PeaceExhaustionWeight
                + Math.Min(PeaceMarginCap, margin / PeaceMarginDivisor),
                PeaceChanceMin, PeaceChanceMax);

            if (MBRandom.RandomFloat > chance)
            {
                return;
            }

            float influenceBefore = clan.Influence;
            try
            {
                kingdom.AddDecision(best, false);
            }
            catch (Exception e)
            {
                Log.Warn("[wx] 议案提交失败 家族=" + clan.Name + " 敌国=" + bestEnemy.Name + "：" + e.GetType().Name);
                return;
            }

            SetCooldown(_peaceClanCooldowns, clan.StringId, day);
            SetCooldown(_peaceKingdomCooldowns, kingdom.StringId, day);
            Prune(_peaceClanCooldowns, day, PeaceCooldownDays);
            Prune(_peaceKingdomCooldowns, day, PeaceCooldownDays);

            int spent = Math.Max(0, (int)Math.Round(influenceBefore - clan.Influence));
            Log.Info("[wx] 诸侯请和 家族=" + clan.Name + " 领袖=" + leader.Name + " 敌国=" + bestEnemy.Name
                + " 分数=" + F(bestScore) + " 厌战=" + F(exhaustion * 100f) + " p=" + F(chance) + " 影响力=" + spent);
        }

        private static MakePeaceKingdomDecision.MakePeaceDecisionOutcome FirstPeaceOutcome(MakePeaceKingdomDecision decision)
        {
            foreach (DecisionOutcome candidate in decision.DetermineInitialCandidates())
            {
                MakePeaceKingdomDecision.MakePeaceDecisionOutcome outcome =
                    candidate as MakePeaceKingdomDecision.MakePeaceDecisionOutcome;
                if (outcome != null && outcome.ShouldPeaceBeDeclared)
                {
                    return outcome;
                }
            }

            return null;
        }

        /// <summary>1.5.7 的 `DetermineSupport` 在 `clan == RulingClan` 时会读 `Clan.PlayerClan`（专用服务器上抛 NRE），
        /// 算失败按「不支持」跳过，不让一个家族把整轮请和带崩。</summary>
        private static bool IsPeaceSupported(MakePeaceKingdomDecision decision, Clan clan, DecisionOutcome outcome)
        {
            try
            {
                return decision.DetermineSupport(clan, outcome) > 0f;
            }
            catch (Exception e)
            {
                Log.Warn("[wx] 和议支持度计算失败 家族=" + clan.Name + "：" + e.GetType().Name);
                return false;
            }
        }

        private static bool HasPendingPeace(Kingdom kingdom)
        {
            MBReadOnlyList<KingdomDecision> pending = kingdom.UnresolvedDecisions;
            for (int i = 0; i < pending.Count; i++)
            {
                if (pending[i] is MakePeaceKingdomDecision)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>PM 值：`Defensiveness*0.2 + Aggression*0.1 - Raiding*0.08 + Diplomacy*0.07 + Economy*0.08 + Social*0.08 + Combat*0.14 + RiskTaking*0.08 + Loyalty*0.1 + Mercy*0.08`（守土权重最大）。</summary>
        private static float ArmyDisposition(Hero leader)
        {
            PersonalityVector v = PersonalityCalculator.Compute(leader);
            return v.Defensiveness * 0.2f + v.Aggression * 0.1f + v.Raiding * -0.08f + v.Diplomacy * 0.07f
                + v.Economy * 0.08f + v.Social * 0.08f + v.Combat * 0.14f + v.RiskTaking * 0.08f
                + v.Loyalty * 0.1f + v.Mercy * 0.08f;
        }

        /// <summary>PM 值：`Diplomacy*0.24 + Economy*0.15 + Defensiveness*0.13 + Mercy*0.12 + Social*0.08 + Loyalty*0.08 - Aggression*0.1 - Raiding*0.05 - RiskTaking*0.03 - Combat*0.02`。</summary>
        private static float PeaceDisposition(Hero leader)
        {
            PersonalityVector v = PersonalityCalculator.Compute(leader);
            return v.Diplomacy * 0.24f + v.Economy * 0.15f + v.Defensiveness * 0.13f + v.Mercy * 0.12f
                + v.Social * 0.08f + v.Loyalty * 0.08f - v.Aggression * 0.1f - v.Raiding * 0.05f
                - v.RiskTaking * 0.03f - v.Combat * 0.02f;
        }

        // PM 在 t=0 用 `CampaignStartTime.ElapsedDaysUntilNow`；模型缺失时不拦（否则整局不请和）。
        private static float CampaignElapsedDays()
        {
            CampaignTimeModel model = Campaign.Current.Models.CampaignTimeModel;
            return model != null ? model.CampaignStartTime.ElapsedDaysUntilNow : float.MaxValue;
        }

        private static bool IsOnCooldown(Dictionary<string, float> cooldowns, string id, float day, float days)
        {
            float last;
            return cooldowns.TryGetValue(id, out last) && day - last < days;
        }

        private static void SetCooldown(Dictionary<string, float> cooldowns, string id, float day)
        {
            if (string.IsNullOrEmpty(id))
            {
                return;
            }

            cooldowns[id] = day;
        }

        // 冷却只在会话内有效，过期的键就地清掉，别让字典随存档活了十年。
        /// <summary>新战役开始清掉上一局的行动冷却。</summary>
        public static void Clear()
        {
            _armyCooldowns.Clear();
            _peaceClanCooldowns.Clear();
            _peaceKingdomCooldowns.Clear();
            _stale.Clear();
        }

        private static void Prune(Dictionary<string, float> cooldowns, float day, float days)
        {
            _stale.Clear();
            foreach (KeyValuePair<string, float> pair in cooldowns)
            {
                if (day - pair.Value >= days)
                {
                    _stale.Add(pair.Key);
                }
            }

            for (int i = 0; i < _stale.Count; i++)
            {
                cooldowns.Remove(_stale[i]);
            }
        }

        private static float Clamp(float value, float min, float max)
        {
            return Math.Max(min, Math.Min(max, value));
        }

        private static string F(float value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private struct Threat
        {
            public readonly Settlement Target;
            public readonly MobileParty Enemy;
            public readonly float Distance;

            public Threat(Settlement target, MobileParty enemy, float distance)
            {
                Target = target;
                Enemy = enemy;
                Distance = distance;
            }
        }

        private struct Candidate
        {
            public readonly MobileParty Party;
            public readonly float Disposition;

            public Candidate(MobileParty party, float disposition)
            {
                Party = party;
                Disposition = disposition;
            }
        }
    }
}
