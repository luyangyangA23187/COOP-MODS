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
    /// <summary>缓存必须按游戏小时失效；一次 AI 思考会重复询问同一部队，全量威胁与导航扫描不能逐候选重算。</summary>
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

        /// <summary>任何事实读取失败都保留默认值，让规则跳过，不能中止整轮 AI。</summary>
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

                // 海上进攻巡逻也会以敌方港口为 PatrolAroundPoint 候选；那种候选不是守城，不能因为该港口正被我军攻击就再吃一次防守加成。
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

        /// <summary>聚落守备兵力：围城期间沿用原版交战模型认定的防守方（含参与防守的盟军）。非围城时原版的 `Town.GetDefenderParties` 会访问空的 SiegeEvent，不能直接用；
        /// 此时明确退回聚落本体 + 本阵营驻守部队，既不能读成 0，也不能把攻城方混进来。</summary>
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
                // ignore
            }

            return OwnFactionDefenderStrength(settlement);
        }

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
                // ignore
            }

            return sum;
        }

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

        /// <summary>距离必须走原版 MapDistanceModel，与 AI 导航口径一致。</summary>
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

                    // `AiBehaviorObject` 对普通行军同样可能有聚落；只有围城/劫掠军团才把该聚落计为攻击目标，Defender / Patrolling 不制造守城威胁。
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

        /// <summary>部队当前速度。读原版缓存的 `_lastCalculatedSpeed`（internal 字段，反射一次拿到后缓存 FieldInfo）；读不到才退到 `MobileParty.Speed`（会重算一遍，只在异常路径上用）。</summary>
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
