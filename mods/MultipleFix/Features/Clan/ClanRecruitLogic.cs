using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace MultipleFix
{
    /// <summary>原版 FillSettlementsToVisitWithDistancesAsDays 对王国部队只给本国聚落。
    /// 追加候选后仍必须沿用原版打分、排序与 CheckRecruiting。</summary>
    internal static class ClanRecruitLogic
    {
        private const int MaxAddedCandidates = 32;

        /// <summary>Village.VillageStates.Normal 的整数值（该枚举在游戏程序集里是 internal）。</summary>
        private const int NormalVillageState = 0;

        /// <summary>候选条目类型（AiVisitSettlementBehavior+SettlementNavigationData，私有嵌套结构体）。</summary>
        private static int _postfixCalls;

        private static Type _entryType;
        private static ConstructorInfo _entryCtor;
        private static FieldInfo _entrySettlementField;

        public static bool PrepareEntryType(Type behaviorType)
        {
            if (_entryType != null && _entryCtor != null && _entrySettlementField != null)
            {
                return true;
            }

            Type nested = behaviorType == null
                ? null
                : behaviorType.GetNestedType("SettlementNavigationData", BindingFlags.Public | BindingFlags.NonPublic);
            if (nested == null)
            {
                Log.Error("[clan-recruit] 找不到 SettlementNavigationData 类型，无法注入候选聚落");
                return false;
            }

            ConstructorInfo ctor = nested.GetConstructor(new[]
            {
                typeof(float),
                typeof(int),
                typeof(Settlement),
                typeof(MobileParty.NavigationType),
                typeof(bool),
                typeof(bool)
            });
            FieldInfo settlementField = nested.GetField(
                "Settlement",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

            if (ctor == null || settlementField == null)
            {
                Log.Error("[clan-recruit] SettlementNavigationData 的构造器/字段形状对不上（ctor="
                    + (ctor != null) + " field=" + (settlementField != null) + "）");
                return false;
            }

            _entryType = nested;
            _entryCtor = ctor;
            _entrySettlementField = settlementField;
            Log.Debug("[clan-recruit] 候选条目类型已就绪: " + nested.FullName);
            return true;
        }

        public static void Append(object[] args)
        {
            if (args == null || args.Length < 2)
            {
                return;
            }

            MobileParty party = args[0] as MobileParty;
            IList list = args[1] as IList;
            if (party == null || list == null)
            {
                return;
            }

            if (_postfixCalls < 3)
            {
                _postfixCalls++;
                Log.Debug("[clan-recruit] postfix 被调用: " + party.Name
                    + ", clan=" + (party.ActualClan == null ? "null" : party.ActualClan.Name.ToString())
                    + ", 人数=" + party.MemberRoster.TotalManCount + "/" + party.Party.PartySizeLimit
                    + ", 已列出=" + list.Count);
            }

            Config cfg = MultipleFixSubModule.Cfg;
            if (cfg == null)
            {
                return;
            }

            Append(party, list, cfg);
        }

        public static void Append(MobileParty party, IList list, Config cfg)
        {
            if (party == null || list == null || cfg == null || !cfg.ClanPartyLocalRecruit)
            {
                return;
            }

            Campaign campaign = Campaign.Current;
            if (campaign == null)
            {
                return;
            }

            if (party == MobileParty.MainParty)
            {
                return;
            }

            Clan partyClan = party.ActualClan;
            if (partyClan == null || !CoopPlayerClan.IsPlayerClan(partyClan))
            {
                return;
            }

            if (party.Party == null || party.LeaderHero == null || !party.LeaderHero.IsAlive)
            {
                return;
            }

            if (party.IsCaravan || party.IsVillager || party.IsMilitia || party.IsGarrison)
            {
                return;
            }

            if (party.MapEvent != null || party.SiegeEvent != null)
            {
                return;
            }

            if (party.PartySizeRatio >= cfg.ClanRecruitMaxFill)
            {
                if (cfg.ClanRecruitVerbose)
                {
                    Log.Debug("[clan-recruit] " + party.Name + " 已满/接近满（"
                        + party.PartySizeRatio.ToString("0.00") + " >= " + cfg.ClanRecruitMaxFill.ToString("0.00") + "），跳过");
                }
                return;
            }

            GameModels models = campaign.Models;
            if (models == null || models.CampaignTimeModel == null)
            {
                return;
            }

            float hoursInDay = Math.Max(1f, models.CampaignTimeModel.HoursInDay);
            float averageSpeed = campaign.EstimatedAverageLordPartySpeed;
            if (averageSpeed <= 0.01f)
            {
                return;
            }

            float radiusDays = cfg.ClanRecruitRadiusDays;
            if (radiusDays <= 0f)
            {
                return;
            }

            if (_entryCtor == null)
            {
                Log.Debug("[clan-recruit] 候选条目构造器未就绪，跳过");
                return;
            }

            HashSet<Settlement> alreadyListed = CollectAlreadyListed(list);
            float radius = radiusDays * averageSpeed * hoursInDay;

            if (cfg.ClanRecruitVerbose)
            {
                Log.Debug("[clan-recruit] " + party.Name + " 人数 "
                    + party.MemberRoster.TotalManCount + "/" + party.Party.PartySizeLimit
                    + "（" + party.PartySizeRatio.ToString("0.00") + "），开始就近征兵扫描，半径 "
                    + radiusDays.ToString("0.0") + " 天");
            }

            LocatableSearchData<Settlement> search = Settlement.StartFindingLocatablesAroundPosition(
                party.Position.ToVec2(), radius);

            int added = 0;
            for (Settlement settlement = Settlement.FindNextLocatable(ref search);
                 settlement != null;
                 settlement = Settlement.FindNextLocatable(ref search))
            {
                if (added >= MaxAddedCandidates)
                {
                    break;
                }

                if (!IsRecruitCandidate(party, settlement, alreadyListed))
                {
                    continue;
                }

                MobileParty.NavigationType navigationType;
                bool isFromPort;
                bool isTargetingPortBetter;
                float distanceDays;
                if (!TryGetNavigationData(
                        party, settlement, averageSpeed, hoursInDay,
                        out navigationType, out distanceDays, out isFromPort, out isTargetingPortBetter))
                {
                    continue;
                }

                if (distanceDays > radiusDays * 1.6f + 0.5f)
                {
                    continue;
                }

                if (!TryAppendEntry(list, settlement, distanceDays, navigationType, isFromPort, isTargetingPortBetter))
                {
                    continue;
                }

                alreadyListed.Add(settlement);
                added++;
                if (cfg.ClanRecruitVerbose)
                {
                    Log.Debug("[clan-recruit] " + party.Name + " 追加候选: " + settlement.Name
                        + " (" + distanceDays.ToString("0.00") + " 天, " + navigationType + ")");
                }
            }

            if (added > 0)
            {
                Log.Debug("[clan-recruit] " + party.Name + " 人数 " + party.MemberRoster.TotalManCount
                    + "/" + party.Party.PartySizeLimit + "，共追加 " + added + " 个可就近征兵的聚落"
                    + "，当前目标=" + DescribeTarget(party));
            }
        }

        private static string DescribeTarget(MobileParty party)
        {
            try
            {
                Settlement target = party.TargetSettlement;
                if (target == null)
                {
                    return "-（行为：" + party.DefaultBehavior + "）";
                }

                string faction = target.MapFaction == null ? "null" : target.MapFaction.Name.ToString();
                string own = target.MapFaction == party.MapFaction ? "own" : "FOREIGN";
                return target.Name + "[" + faction + "," + own + "]，行为=" + party.DefaultBehavior;
            }
            catch
            {
                return "?";
            }
        }
        private static HashSet<Settlement> CollectAlreadyListed(IList list)
        {
            HashSet<Settlement> set = new HashSet<Settlement>();
            if (_entrySettlementField == null)
            {
                return set;
            }

            for (int i = 0; i < list.Count; i++)
            {
                object entry = list[i];
                if (entry == null)
                {
                    continue;
                }

                try
                {
                    Settlement settlement = _entrySettlementField.GetValue(entry) as Settlement;
                    if (settlement != null)
                    {
                        set.Add(settlement);
                    }
                }
                catch
                {
                    // ignore
                }
            }

            return set;
        }

        private static bool IsRecruitCandidate(MobileParty party, Settlement settlement, HashSet<Settlement> alreadyListed)
        {
            if (settlement == null || alreadyListed.Contains(settlement))
            {
                return false;
            }

            // 城堡没有志愿兵，藏身处/据点也不在考虑范围。
            if (!settlement.IsVillage && !settlement.IsTown)
            {
                return false;
            }

            if (settlement.Party == null || settlement.Party.MapEvent != null || settlement.Party.SiegeEvent != null)
            {
                return false;
            }

            if (settlement.IsTown && settlement.IsUnderSiege)
            {
                return false;
            }

            if (settlement.IsVillage)
            {
                if (settlement.IsRaided || settlement.IsUnderRaid)
                {
                    return false;
                }

                Village village = settlement.Village;
                if (village == null || Convert.ToInt32(village.VillageState) != NormalVillageState)
                {
                    return false;
                }
            }

            IFaction settlementFaction = settlement.MapFaction;
            IFaction partyFaction = party.MapFaction;
            if (settlementFaction == null || partyFaction == null)
            {
                return false;
            }

            // 交战中进不去城，也征不到兵。
            if (settlementFaction.IsAtWarWith(partyFaction))
            {
                return false;
            }

            return true;
        }

        /// <summary>复刻原版 `AiVisitSettlementBehavior.GetBestNavigationDataForVisitingSettlement`：陆路必算，有船且目标是港口要塞时再算一次走港口的路线，取更近的。</summary>
        private static bool TryGetNavigationData(
            MobileParty party,
            Settlement settlement,
            float averageSpeed,
            float hoursInDay,
            out MobileParty.NavigationType navigationType,
            out float distanceDays,
            out bool isFromPort,
            out bool isTargetingPortBetter)
        {
            navigationType = MobileParty.NavigationType.None;
            distanceDays = float.MaxValue;
            isFromPort = false;
            isTargetingPortBetter = false;
            float bestDistance = float.MaxValue;

            try
            {
                bool canUsePort = party.HasNavalNavigationCapability
                    && settlement.HasPort
                    && settlement.IsFortification
                    && (settlement.SiegeEvent == null || !settlement.SiegeEvent.IsBlockadeActive);

                if (!canUsePort)
                {
                    MobileParty.NavigationType landType;
                    float landDistance;
                    bool landFromPort;
                    AiHelper.GetBestNavigationTypeAndAdjustedDistanceOfSettlementForMobileParty(
                        party, settlement, false, out landType, out landDistance, out landFromPort);
                    navigationType = landType;
                    bestDistance = landDistance;
                    isFromPort = landFromPort;
                }
                else
                {
                    MobileParty.NavigationType landType;
                    float landDistance;
                    bool landFromPort;
                    AiHelper.GetBestNavigationTypeAndAdjustedDistanceOfSettlementForMobileParty(
                        party, settlement, false, out landType, out landDistance, out landFromPort);
                    navigationType = landType;
                    bestDistance = landDistance;
                    isFromPort = landFromPort;

                    MobileParty.NavigationType portType;
                    float portDistance;
                    bool portFromPort;
                    AiHelper.GetBestNavigationTypeAndAdjustedDistanceOfSettlementForMobileParty(
                        party, settlement, true, out portType, out portDistance, out portFromPort);
                    if (portDistance < bestDistance)
                    {
                        navigationType = portType;
                        bestDistance = portDistance;
                        isFromPort = portFromPort;
                        isTargetingPortBetter = true;
                    }
                }

                if (navigationType == MobileParty.NavigationType.None)
                {
                    return false;
                }

                distanceDays = bestDistance / (averageSpeed * hoursInDay);
                return true;
            }
            catch (Exception e)
            {
                Log.Debug("[clan-recruit] 计算 " + settlement.Name + " 的导航失败: " + e.Message);
                return false;
            }
        }

        private static bool TryAppendEntry(
            IList list,
            Settlement settlement,
            float distanceDays,
            MobileParty.NavigationType navigationType,
            bool isFromPort,
            bool isTargetingPortBetter)
        {
            try
            {
                object entry = _entryCtor.Invoke(new object[]
                {
                    distanceDays,
                    settlement.GetHashCode(),
                    settlement,
                    navigationType,
                    isFromPort,
                    isTargetingPortBetter
                });

                list.Add(entry);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[clan-recruit] 追加候选失败: " + e.Message);
                return false;
            }
        }
    }
}
