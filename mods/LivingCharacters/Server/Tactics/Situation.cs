using System;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace LivingCharacters
{
    /// <summary>
    /// 把原版对象读成 TacticalFacts。所有缓存都按「游戏小时」失效：
    /// 一次 AI 思考（通常是每 6 小时一轮）里同一支部队会被问很多次，
    /// 不缓存的话威胁扫描和地图距离会把服务器拖慢。
    ///
    /// 全部只读：本文件不写任何战役状态，也不产生任何同步消息。
    /// </summary>
    internal static class Situation
    {
        private static FieldInfo _speedField;
        private static bool _speedProbed;

        private static int _threatHour = int.MinValue;
        private static readonly Dictionary<Settlement, float> Threats = new Dictionary<Settlement, float>();

        private static readonly Dictionary<MobileParty, FortCache> Forts = new Dictionary<MobileParty, FortCache>();

        private struct FortCache
        {
            public int Hour;
            public float Distance;
        }

        public static void Reset()
        {
            Threats.Clear();
            Forts.Clear();
            _threatHour = int.MinValue;
        }

        /// <summary>读一个候选行为需要的事实；任何一项读不到都留默认值（规则会自动跳过）。</summary>
        public static TacticalFacts Build(PartyThinkParams thinkParams, AIBehaviorData data)
        {
            TacticalFacts facts = default(TacticalFacts);
            facts.Behavior = data.AiBehavior;

            MobileParty party = thinkParams == null ? null : thinkParams.MobilePartyOf;
            if (party == null)
            {
                return facts;
            }

            facts.OurStrength = StrengthOf(party);
            facts.OurSpeed = SpeedOf(party);

            Settlement settlement = data.Party as Settlement;
            if (settlement != null)
            {
                facts.TargetIsSettlement = true;
                facts.TargetIsOwnFaction = IsOwnFaction(party, settlement);
                facts.EnemyStrength = SettlementStrength(settlement);

                // 海上进攻巡逻也会以敌方港口为 PatrolAroundPoint 候选；那种候选不是守城，
                // 不能因为该港口正被我军攻击就再吃一次防守加成。
                if (data.AiBehavior == AiBehavior.PatrolAroundPoint && facts.TargetIsOwnFaction)
                {
                    facts.ThreatLevel = ThreatLevel(settlement);
                }
                else if (data.AiBehavior == AiBehavior.BesiegeSettlement)
                {
                    facts.AlreadyEngagedTarget = IsAlreadyEngaged(party, settlement);
                    facts.TargetDistance = DistanceTo(party, settlement);
                    facts.ClosestHostileFortDistance = ClosestHostileFort(party);
                }
            }
            else
            {
                MobileParty other = data.Party as MobileParty;
                if (other != null)
                {
                    facts.TargetIsParty = true;
                    facts.EnemyStrength = StrengthOf(other);
                    facts.TheirSpeed = SpeedOf(other);
                }
            }

            return facts;
        }

        /// <summary>
        /// 性格驱动准备追击某支部队时使用的同一份战术事实。
        /// 这里只提供参谋意见，不禁止驱动越权：复仇、忠诚等仍可让人做出非最优选择。
        /// </summary>
        public static TacticalFacts BuildEngagement(MobileParty party, MobileParty target)
        {
            TacticalFacts facts = default(TacticalFacts);
            facts.Behavior = AiBehavior.GoAroundParty;
            facts.TargetIsParty = target != null;
            facts.OurStrength = StrengthOf(party);
            facts.EnemyStrength = StrengthOf(target);
            facts.OurSpeed = SpeedOf(party);
            facts.TheirSpeed = SpeedOf(target);
            return facts;
        }

        private static bool IsOwnFaction(MobileParty party, Settlement settlement)
        {
            try
            {
                return party != null && settlement != null
                    && party.MapFaction != null && party.MapFaction == settlement.MapFaction;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>部队兵力：军团长取军团总和，其余取本部队。</summary>
        public static float StrengthOf(MobileParty party)
        {
            if (party == null)
            {
                return 0f;
            }

            try
            {
                if (party.Army != null && party.Army.LeaderParty == party)
                {
                    return party.Army.EstimatedStrength;
                }

                return party.Party.EstimatedStrength;
            }
            catch
            {
                return 0f;
            }
        }

        /// <summary>
        /// 聚落守备兵力：围城期间沿用原版交战模型认定的防守方（含参与防守的盟军）。
        /// 非围城时原版的 Town.GetDefenderParties 会访问空的 SiegeEvent，不能直接用；
        /// 此时明确退回聚落本体 + 本阵营驻守部队，既不能读成 0，也不能把攻城方混进来。
        /// </summary>
        public static float SettlementStrength(Settlement settlement)
        {
            if (settlement == null)
            {
                return 0f;
            }

            try
            {
                if (settlement.IsUnderSiege && settlement.SiegeEvent != null)
                {
                    float sum = 0f;
                    MapEvent.BattleTypes battleType = settlement.IsVillage
                        ? MapEvent.BattleTypes.Raid
                        : MapEvent.BattleTypes.Siege;
                    var parties = settlement.GetInvolvedPartiesForEventType(battleType);
                    if (parties != null)
                    {
                        foreach (PartyBase involved in parties)
                        {
                            if (involved != null)
                            {
                                sum += involved.EstimatedStrength;
                            }
                        }
                    }
                    return sum;
                }
            }
            catch
            {
                // 交战模型不可用时也走下面的保守兜退，不静默混入攻城方。
            }

            return OwnFactionDefenderStrength(settlement);
        }

        /// <summary>非交战/模型异常时的守军：聚落本体 + 本阵营有效驻守部队，按 PartyBase 去重。</summary>
        private static float OwnFactionDefenderStrength(Settlement settlement)
        {
            float sum = 0f;
            try
            {
                HashSet<PartyBase> counted = new HashSet<PartyBase>();
                PartyBase settlementParty = settlement.Party;
                if (settlementParty != null && counted.Add(settlementParty))
                {
                    sum += settlementParty.EstimatedStrength;
                }

                IFaction owner = settlement.MapFaction;
                var parties = settlement.Parties;
                if (owner == null || parties == null)
                {
                    return sum;
                }

                bool isVillage = settlement.IsVillage;
                for (int i = 0; i < parties.Count; i++)
                {
                    MobileParty party = parties[i];
                    if (party == null || !party.IsActive || party.MapFaction != owner
                        || party.IsCaravan || (party.IsVillager && !isVillage))
                    {
                        continue;
                    }

                    PartyBase defender = party.Party;
                    if (defender != null && counted.Add(defender))
                    {
                        sum += defender.EstimatedStrength;
                    }
                }
            }
            catch
            {
                // 读不到时返回已经确认的部分；EnemyStrength <= 1 的规则仍会跳过。
            }

            return sum;
        }

        /// <summary>
        /// 聚落被敌方盯上的程度（0~1）：有敌方部队/军团把这座城当作围城或劫掠目标，
        /// 程度随「敌方总兵力 vs 守备兵力」上升；已经打起来的直接算 1。
        /// </summary>
        public static float ThreatLevel(Settlement settlement)
        {
            if (settlement == null)
            {
                return 0f;
            }

            try
            {
                if (settlement.LastAttackerParty != null && settlement.LastAttackerParty.IsActive)
                {
                    return 1f;
                }
            }
            catch
            {
                // ignore
            }

            EnsureThreats();

            float threat;
            if (!Threats.TryGetValue(settlement, out threat) || threat <= 0f)
            {
                return 0f;
            }

            float defenders = SettlementStrength(settlement);
            float ratio = threat / (threat + defenders + 1f);
            float level = 0.5f + 0.5f * ratio;
            return level > 1f ? 1f : level;
        }

        /// <summary>到目标聚落的地图距离（走原版 MapDistanceModel，和 AI 用的是同一套）。</summary>
        public static float DistanceTo(MobileParty party, Settlement settlement)
        {
            try
            {
                float landRatio;
                return Campaign.Current.Models.MapDistanceModel.GetDistance(
                    party, settlement, false, party.NavigationCapability, out landRatio);
            }
            catch
            {
                return 0f;
            }
        }

        /// <summary>
        /// 到最近的敌方要塞的距离（0 = 没有可用的敌方要塞）。
        /// 按部队 + 游戏小时缓存：「围城目标」每条候选都要比一次，
        /// 不缓存就等于每轮思考把全图的敌对要塞导航距离算好几遍。
        /// </summary>
        public static float ClosestHostileFort(MobileParty party)
        {
            if (party == null)
            {
                return 0f;
            }

            int hour = Hour();
            FortCache cached;
            if (Forts.TryGetValue(party, out cached) && cached.Hour == hour)
            {
                return cached.Distance;
            }

            float best = 0f;
            try
            {
                IFaction faction = party.MapFaction;
                if (faction != null)
                {
                    var enemies = faction.FactionsAtWarWith;
                    for (int i = 0; i < enemies.Count; i++)
                    {
                        IFaction enemy = enemies[i];
                        if (enemy == null || enemy.Settlements == null)
                        {
                            continue;
                        }

                        for (int j = 0; j < enemy.Settlements.Count; j++)
                        {
                            Settlement candidate = enemy.Settlements[j];
                            if (candidate == null || !candidate.IsFortification)
                            {
                                continue;
                            }

                            float distance = DistanceTo(party, candidate);
                            if (distance <= 0f)
                            {
                                continue;
                            }

                            if (best <= 0f || distance < best)
                            {
                                best = distance;
                            }
                        }
                    }
                }
            }
            catch
            {
                best = 0f;
            }

            if (Forts.Count > 4096)
            {
                Forts.Clear();
            }

            Forts[party] = new FortCache { Hour = hour, Distance = best };
            return best;
        }

        /// <summary>这支部队是不是已经在围着/打着目标城（这种情况不做「不要绕过」的惩罚）。</summary>
        private static bool IsAlreadyEngaged(MobileParty party, Settlement settlement)
        {
            try
            {
                if (party.BesiegedSettlement == settlement)
                {
                    return true;
                }

                MapEvent mapEvent = party.MapEvent;
                return mapEvent != null && mapEvent.MapEventSettlement == settlement;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 每游戏小时扫一次：谁把哪座城当成围城/劫掠目标。
        /// 只看领主部队（民兵、驻军、商队、匪徒都没有跨图意图）。
        /// </summary>
        private static void EnsureThreats()
        {
            int hour = Hour();
            if (_threatHour == hour)
            {
                return;
            }

            _threatHour = hour;
            Threats.Clear();

            try
            {
                var all = MobileParty.All;
                if (all == null)
                {
                    return;
                }

                for (int i = 0; i < all.Count; i++)
                {
                    MobileParty party = all[i];
                    if (party == null || !party.IsActive || party.MapFaction == null)
                    {
                        continue;
                    }

                    if (party.IsGarrison || party.IsMilitia || party.IsCaravan || party.IsBandit)
                    {
                        continue;
                    }

                    Settlement target = TargetOf(party);
                    if (target == null || target.MapFaction == null || target.OwnerClan == null)
                    {
                        continue;
                    }

                    if (!party.MapFaction.IsAtWarWith(target.MapFaction))
                    {
                        continue;
                    }

                    float strength = StrengthOf(party);
                    if (strength <= 0f)
                    {
                        continue;
                    }

                    float previous;
                    Threats.TryGetValue(target, out previous);
                    Threats[target] = previous + strength;
                }
            }
            catch (Exception e)
            {
                Log.Error("[tac] 威胁扫描失败", e);
            }
        }

        /// <summary>这支部队想去打哪座城（只取围城/劫掠军团目标，散队取攻击行为的 TargetSettlement）。</summary>
        private static Settlement TargetOf(MobileParty party)
        {
            try
            {
                if (party.Army != null)
                {
                    if (party.Army.LeaderParty != party)
                    {
                        return null;
                    }

                    // AiBehaviorObject 对普通行军同样可能有聚落；只有围城/劫掠军团
                    // 才把该聚落计为攻击目标，Defender / Patrolling 不制造守城威胁。
                    if (party.Army.ArmyType != Army.ArmyTypes.Besieger
                        && party.Army.ArmyType != Army.ArmyTypes.Raider)
                    {
                        return null;
                    }

                    return party.Army.AiBehaviorObject as Settlement;
                }

                AiBehavior behavior = party.DefaultBehavior;
                if (behavior == AiBehavior.BesiegeSettlement || behavior == AiBehavior.RaidSettlement
                    || behavior == AiBehavior.AssaultSettlement)
                {
                    return party.TargetSettlement;
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        /// <summary>当前游戏小时（没有战役时返回 0，缓存会退化成不缓存）。</summary>
        private static int Hour()
        {
            try
            {
                if (Campaign.Current != null)
                {
                    return (int)CampaignTime.Now.ToHours;
                }
            }
            catch
            {
                // ignore
            }

            return 0;
        }

        /// <summary>
        /// 部队当前速度。读原版缓存的 _lastCalculatedSpeed（internal 字段，反射一次拿到后缓存 FieldInfo）；
        /// 读不到才退到 MobileParty.Speed（会重算一遍，只在异常路径上用）。
        /// </summary>
        public static float SpeedOf(MobileParty party)
        {
            if (party == null)
            {
                return 0f;
            }

            try
            {
                if (!_speedProbed)
                {
                    _speedProbed = true;
                    _speedField = CoopReflect.FieldInfoOf(typeof(MobileParty), "_lastCalculatedSpeed");
                }

                if (_speedField != null)
                {
                    object value = _speedField.GetValue(party);
                    if (value is float)
                    {
                        return (float)value;
                    }
                }

                return party.Speed;
            }
            catch
            {
                return 0f;
            }
        }
    }
}
