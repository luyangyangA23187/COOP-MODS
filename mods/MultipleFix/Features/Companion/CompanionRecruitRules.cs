using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace MultipleFix
{
    /// <summary>一个国家（文化）能派的两个兵种，加上算距离用的固定城镇；城镇按文化取 Settlement.All 里第一个，灭国也不变。</summary>
    internal sealed class CompanionRecruitChoice
    {
        public CultureObject Culture;

        public CharacterObject Common;

        public CharacterObject Noble;

        public Settlement Town;
    }

    /// <summary>一条代征兵任务；字段同步到客户端，所以只有 id 与数字。</summary>
    internal sealed class CompanionRecruitMission
    {
        private const char Separator = '|';

        public string HeroId;

        public string HeroName;

        public string PartyId;

        public string CultureId;

        public string TroopId;

        public int Count;

        public int Cost;

        public int ReturnDay;

        public string Export()
        {
            return HeroId + Separator + Clean(HeroName) + Separator + PartyId + Separator + CultureId + Separator
                + TroopId + Separator + Count + Separator + Cost + Separator + ReturnDay;
        }

        public static CompanionRecruitMission Import(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return null;
            }

            string[] parts = value.Split(Separator);
            if (parts.Length != 8)
            {
                return null;
            }

            int count;
            int cost;
            int returnDay;
            if (!int.TryParse(parts[5], out count) || !int.TryParse(parts[6], out cost)
                || !int.TryParse(parts[7], out returnDay))
            {
                return null;
            }

            if (string.IsNullOrEmpty(parts[0]) || string.IsNullOrEmpty(parts[3]) || string.IsNullOrEmpty(parts[4]))
            {
                return null;
            }

            return new CompanionRecruitMission
            {
                HeroId = parts[0],
                HeroName = parts[1],
                PartyId = parts[2],
                CultureId = parts[3],
                TroopId = parts[4],
                Count = count,
                Cost = cost,
                ReturnDay = returnDay
            };
        }

        private static string Clean(string value)
        {
            return string.IsNullOrEmpty(value) ? string.Empty : value.Replace(Separator, ' ');
        }
    }

    /// <summary>任务表：服务端权威（存档里也存这份），客户端只镜像服务端文档；单机两端同进程。</summary>
    internal static class CompanionRecruitState
    {
        private static readonly object Gate = new object();

        private static readonly Dictionary<string, CompanionRecruitMission> Missions =
            new Dictionary<string, CompanionRecruitMission>(StringComparer.Ordinal);

        public static void Reset()
        {
            lock (Gate)
            {
                Missions.Clear();
            }
        }

        public static void Replace(IEnumerable<string> records)
        {
            List<CompanionRecruitMission> missions = new List<CompanionRecruitMission>();
            if (records != null)
            {
                foreach (string record in records)
                {
                    CompanionRecruitMission mission = CompanionRecruitMission.Import(record);
                    if (mission != null)
                    {
                        missions.Add(mission);
                    }
                }
            }

            ReplaceMissions(missions);
        }

        /// <summary>客户端拿到服务端文档后直接换整份（字段不是从字符串还原的，别走 Import）。</summary>
        public static void ReplaceMissions(IEnumerable<CompanionRecruitMission> missions)
        {
            Dictionary<string, CompanionRecruitMission> next =
                new Dictionary<string, CompanionRecruitMission>(StringComparer.Ordinal);
            if (missions != null)
            {
                foreach (CompanionRecruitMission mission in missions)
                {
                    if (mission != null && !string.IsNullOrEmpty(mission.HeroId) && !next.ContainsKey(mission.HeroId))
                    {
                        next[mission.HeroId] = mission;
                    }
                }
            }

            lock (Gate)
            {
                Missions.Clear();
                foreach (KeyValuePair<string, CompanionRecruitMission> pair in next)
                {
                    Missions[pair.Key] = pair.Value;
                }
            }
        }

        public static bool TryAdd(CompanionRecruitMission mission, out string reason)
        {
            reason = null;
            if (mission == null)
            {
                reason = "任务为空";
                return false;
            }

            lock (Gate)
            {
                if (Missions.ContainsKey(mission.HeroId))
                {
                    reason = "这个人已经在代招了";
                    return false;
                }

                CompanionRecruitMission other = BusyLocked(mission.PartyId, mission.HeroId);
                if (other != null)
                {
                    reason = other.HeroName + " 正在代招，等他回来再派人";
                    return false;
                }

                Missions[mission.HeroId] = mission;
            }

            return true;
        }

        public static bool Remove(string heroId)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return false;
            }

            lock (Gate)
            {
                return Missions.Remove(heroId);
            }
        }

        public static CompanionRecruitMission Get(string heroId)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return null;
            }

            lock (Gate)
            {
                CompanionRecruitMission mission;
                return Missions.TryGetValue(heroId, out mission) ? mission : null;
            }
        }

        public static CompanionRecruitMission Busy(string partyId, string excludeHeroId)
        {
            lock (Gate)
            {
                return BusyLocked(partyId, excludeHeroId);
            }
        }

        public static List<CompanionRecruitMission> Snapshot()
        {
            lock (Gate)
            {
                return new List<CompanionRecruitMission>(Missions.Values);
            }
        }

        public static List<string> Export()
        {
            List<CompanionRecruitMission> snapshot = Snapshot();
            List<string> records = new List<string>(snapshot.Count);
            for (int i = 0; i < snapshot.Count; i++)
            {
                records.Add(snapshot[i].Export());
            }
            return records;
        }

        private static CompanionRecruitMission BusyLocked(string partyId, string excludeHeroId)
        {
            if (string.IsNullOrEmpty(partyId))
            {
                return null;
            }

            foreach (KeyValuePair<string, CompanionRecruitMission> pair in Missions)
            {
                CompanionRecruitMission mission = pair.Value;
                if (mission == null || !string.Equals(mission.PartyId, partyId, StringComparison.Ordinal))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(excludeHeroId)
                    && string.Equals(mission.HeroId, excludeHeroId, StringComparison.Ordinal))
                {
                    continue;
                }

                return mission;
            }

            return null;
        }
    }

    internal static class CompanionRecruitRules
    {
        /// <summary>可派档位；魅力 1 点解锁 1 人，300 点解锁 300 这个档。</summary>
        public static readonly int[] Amounts = { 10, 20, 50, 100, 200, 300 };

        public const int MaxAmount = 300;

        private static readonly object Gate = new object();

        private static List<CompanionRecruitChoice> _choices;

        /// <summary>按距离折算天数用的固定速度（游戏单位/小时）；原版没有对应公式。</summary>
        public static float Speed
        {
            get
            {
                float value = MultipleFixSubModule.Cfg == null ? 0f : MultipleFixSubModule.Cfg.CompanionRecruitSpeed;
                return value > 0.1f ? value : 4f;
            }
        }

        /// <summary>到达后的就地征兵天数。</summary>
        public static int ExtraDays
        {
            get
            {
                int value = MultipleFixSubModule.Cfg == null ? 1 : MultipleFixSubModule.Cfg.CompanionRecruitDays;
                return value < 0 ? 0 : value;
            }
        }

        public static void ResetCache()
        {
            lock (Gate)
            {
                _choices = null;
            }
        }

        public static List<CompanionRecruitChoice> Choices()
        {
            lock (Gate)
            {
                if (_choices == null)
                {
                    _choices = BuildChoices();
                }
                return _choices;
            }
        }

        public static CompanionRecruitChoice Find(string cultureId)
        {
            if (string.IsNullOrEmpty(cultureId))
            {
                return null;
            }

            List<CompanionRecruitChoice> choices = Choices();
            for (int i = 0; i < choices.Count; i++)
            {
                if (string.Equals(choices[i].Culture.StringId, cultureId, StringComparison.Ordinal))
                {
                    return choices[i];
                }
            }
            return null;
        }

        public static int NowDay()
        {
            try
            {
                return (int)CampaignTime.Now.ToDays;
            }
            catch
            {
                return 0;
            }
        }

        public static int Charm(Hero hero)
        {
            if (hero == null)
            {
                return 0;
            }
            try
            {
                return hero.GetSkillValue(DefaultSkills.Charm);
            }
            catch
            {
                return 0;
            }
        }

        public static bool IsAmountVisible(int amount)
        {
            return amount > 0 && amount <= MaxAmount;
        }

        public static int UnlockedAmount(Hero hero)
        {
            int charm = Charm(hero);
            int best = 0;
            for (int i = 0; i < Amounts.Length; i++)
            {
                if (Amounts[i] <= charm && Amounts[i] > best)
                {
                    best = Amounts[i];
                }
            }
            return best;
        }

        /// <summary>单兵原版征兵价；买家专长影响价格，所以按发起者算。</summary>
        public static int UnitCost(CharacterObject troop, Hero buyer)
        {
            if (troop == null)
            {
                return 0;
            }

            try
            {
                if (Campaign.Current == null)
                {
                    return 0;
                }
                return Math.Max(0, Campaign.Current.Models.PartyWageModel.GetTroopRecruitmentCost(troop, buyer).RoundedResultNumber);
            }
            catch (Exception e)
            {
                Log.Warn("[companion] 算兵价失败: " + troop.StringId + " | " + e.GetType().Name + ": " + e.Message);
                return 0;
            }
        }

        public static int TotalCost(CharacterObject troop, int count, Hero buyer)
        {
            return UnitCost(troop, buyer) * Math.Max(0, count);
        }

        /// <summary>往返天数 = 2 × 单程 + 就地征兵天数；单程按固定速度折算。</summary>
        public static int RoundTripDays(MobileParty party, CompanionRecruitChoice choice)
        {
            Settlement town = choice == null ? null : choice.Town;
            if (party == null || town == null)
            {
                return ExtraDays + 2;
            }

            float distance = party.Position.Distance(town.Position);
            int oneWay = (int)Math.Ceiling(distance / Speed / 24f);
            if (oneWay < 1)
            {
                oneWay = 1;
            }
            return oneWay * 2 + ExtraDays;
        }

        /// <summary>同部队 + 同家族（Hero.Clan 含 CompanionOf，因此家族成员与酒馆招募的同伴均可派）。</summary>
        public static bool IsPartyFamily(Hero me, Hero npc)
        {
            if (me == null || npc == null || ReferenceEquals(me, npc) || npc.IsDead)
            {
                return false;
            }

            if (me.Clan == null || !ReferenceEquals(me.Clan, npc.Clan))
            {
                return false;
            }

            MobileParty party = me.PartyBelongedTo;
            return party != null && ReferenceEquals(party, npc.PartyBelongedTo);
        }

        public static MobileParty FindParty(string partyId)
        {
            if (string.IsNullOrEmpty(partyId) || Campaign.Current == null)
            {
                return null;
            }

            try
            {
                foreach (MobileParty party in Campaign.Current.MobileParties)
                {
                    if (party != null && string.Equals(party.StringId, partyId, StringComparison.Ordinal))
                    {
                        return party;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("[companion] 查部队失败: " + partyId + " | " + e.Message);
            }
            return null;
        }

        /// <summary>给界面用的「有人在代招」提示；没有任务返回 null。</summary>
        public static string BusyReason(string partyId, string excludeHeroId)
        {
            CompanionRecruitMission busy = CompanionRecruitState.Busy(partyId, excludeHeroId);
            if (busy == null)
            {
                return null;
            }

            int left = busy.ReturnDay - NowDay();
            return busy.HeroName + " 正在代招（" + (left > 0 ? "还要 " + left + " 天回来" : "就快回来了") + "），等他回来再派人。";
        }

        public static bool IsAllowedTroop(CompanionRecruitChoice choice, CharacterObject troop)
        {
            return choice != null && troop != null
                && (ReferenceEquals(troop, choice.Common) || ReferenceEquals(troop, choice.Noble));
        }

        /// <summary>过滤可派去招兵的正式国家文化：排除盗匪文化与既非主文化又无城镇的占位文化（如 vakken / darshi / neutral_culture）。</summary>
        internal static bool IsEligibleCulture(CultureObject culture, Settlement anchorTown)
        {
            if (culture == null || string.IsNullOrEmpty(culture.StringId) || culture.BasicTroop == null)
            {
                return false;
            }

            if (culture.IsBandit)
            {
                return false;
            }

            return culture.IsMainCulture || anchorTown != null;
        }

        private static List<CompanionRecruitChoice> BuildChoices()
        {
            List<CompanionRecruitChoice> result = new List<CompanionRecruitChoice>();
            try
            {
                MBObjectManager manager = MBObjectManager.Instance;
                if (manager == null)
                {
                    return result;
                }

                Dictionary<string, Settlement> anchors = AnchorTowns();
                foreach (CultureObject culture in manager.GetObjectTypeList<CultureObject>())
                {
                    if (culture == null || string.IsNullOrEmpty(culture.StringId))
                    {
                        continue;
                    }

                    Settlement town;
                    anchors.TryGetValue(culture.StringId, out town);
                    if (!IsEligibleCulture(culture, town))
                    {
                        continue;
                    }

                    result.Add(new CompanionRecruitChoice
                    {
                        Culture = culture,
                        Common = culture.BasicTroop,
                        Noble = culture.EliteBasicTroop,
                        Town = town
                    });
                }
            }
            catch (Exception e)
            {
                Log.Error("[companion] 枚举可派国家失败", e);
            }

            result.Sort(delegate (CompanionRecruitChoice a, CompanionRecruitChoice b)
            {
                return string.CompareOrdinal(a.Culture.StringId, b.Culture.StringId);
            });
            return result;
        }

        /// <summary>每个文化取 Settlement.All 里的第一个城镇，与政治归属无关，灭国后照样能用。</summary>
        private static Dictionary<string, Settlement> AnchorTowns()
        {
            Dictionary<string, Settlement> anchors = new Dictionary<string, Settlement>(StringComparer.Ordinal);
            try
            {
                if (Campaign.Current == null)
                {
                    return anchors;
                }

                foreach (Settlement settlement in Settlement.All)
                {
                    if (settlement == null || !settlement.IsTown || settlement.Culture == null)
                    {
                        continue;
                    }

                    string id = settlement.Culture.StringId;
                    if (!anchors.ContainsKey(id))
                    {
                        anchors[id] = settlement;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("[companion] 定位国家城镇失败: " + e.Message);
            }
            return anchors;
        }
    }
}
