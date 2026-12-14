using System;
using System.Collections.Generic;
using System.Text;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CoopFamily
{
    internal static class Diagnostics
    {
        public static void DumpClanChildStats()
        {
            try
            {
                if (Campaign.Current == null)
                {
                    return;
                }

                var counts = new List<int>();
                var named = new List<string>();
                int overLimit = 0;
                int nearLimit = 0;
                int playerClanChildren = -1;
                var playerClans = new List<string>();

                Clan playerClan = FamilyRules.PlayerClan;

                foreach (Clan clan in Clan.All)
                {
                    if (clan == null || clan.IsBanditFaction || clan.IsRebelClan)
                    {
                        continue;
                    }

                    int children = FamilyRules.GetLivingChildCount(clan);
                    counts.Add(children);

                    if (clan == playerClan)
                    {
                        playerClanChildren = children;
                    }

                    if (FamilyRules.IsPlayerClan(clan))
                    {
                        playerClans.Add(clan.Name + "=" + children);
                    }

                    int limit = FamilyRules.GetChildLimit(clan);
                    if (limit > 0)
                    {
                        if (children >= limit)
                        {
                            overLimit++;
                            if (named.Count < 5)
                            {
                                named.Add(clan.Name + "=" + children);
                            }
                        }
                        else if (children >= limit - 2)
                        {
                            nearLimit++;
                        }
                    }
                }

                if (counts.Count == 0)
                {
                    return;
                }

                counts.Sort();
                int max = counts[counts.Count - 1];
                int median = counts[counts.Count / 2];

                int totalHeroes = 0;
                int withMother = 0;
                int withFather = 0;
                int isChild = 0;
                int childWithClan = 0;
                int childInClanList = 0;
                int adultChildInClanList = 0;

                foreach (Hero hero in Hero.AllAliveHeroes)
                {
                    if (hero == null)
                    {
                        continue;
                    }
                    totalHeroes++;
                    if (hero.Mother != null)
                    {
                        withMother++;
                    }
                    if (hero.Father != null)
                    {
                        withFather++;
                    }

                    Clan clan = hero.Clan;
                    bool inList = clan != null && clan.Heroes != null && clan.Heroes.Contains(hero);

                    if (hero.IsChild)
                    {
                        isChild++;
                        if (clan != null)
                        {
                            childWithClan++;
                        }
                        if (inList)
                        {
                            childInClanList++;
                        }
                    }
                    else if (inList
                        && ((hero.Mother != null && hero.Mother.Clan == clan)
                            || (hero.Father != null && hero.Father.Clan == clan)))
                    {
                        adultChildInClanList++;
                    }
                }

                var sb = new StringBuilder();
                sb.Append("clanChildStats: clans=").Append(counts.Count)
                  .Append(" median=").Append(median)
                  .Append(" p90=").Append(counts[(int)(counts.Count * 0.9)])
                  .Append(" max=").Append(max)
                  .Append(" atOrOverLimit=").Append(overLimit)
                  .Append(" withinOneLess=").Append(nearLimit)
                  .Append(" playerClanChildren=").Append(playerClanChildren)
                  .Append(" limits=").Append(Config.Current.PlayerMaxChildren)
                  .Append("/").Append(Config.Current.LordMaxChildren)
                  .Append(" perHero=").Append(Config.Current.PerHeroChildLimit);

                sb.Append(" | heroes=").Append(totalHeroes)
                  .Append(" withMother=").Append(withMother)
                  .Append(" withFather=").Append(withFather)
                  .Append(" isChild=").Append(isChild)
                  .Append(" childWithClan=").Append(childWithClan)
                  .Append(" childInClanList=").Append(childInClanList)
                  .Append(" adultChildInClanList=").Append(adultChildInClanList);

                if (playerClans.Count > 0)
                {
                    sb.Append(" playerClans: ").Append(string.Join(", ", playerClans.ToArray()));
                }

                if (named.Count > 0)
                {
                    sb.Append(" over: ").Append(string.Join(", ", named.ToArray()));
                }

                Log.Info(sb.ToString());
            }
            catch (Exception e)
            {
                Log.Warn("DumpClanChildStats failed: " + e.Message);
            }
        }

        public static void DumpPlayerState()
        {
            try
            {
                var ids = new System.Collections.Generic.List<string>();
                var heroes = FamilyRules.PlayerHeroes();
                for (int i = 0; i < heroes.Count; i++)
                {
                    Hero hero = heroes[i];
                    if (hero == null)
                    {
                        continue;
                    }
                    Clan clan = hero.Clan;
                    ids.Add(Polygamy.NameOf(hero)
                        + "(id=" + SafeId(hero)
                        + " clan=" + (clan == null ? "<none>" : clan.Name.ToString())
                        + " isPlayerClan=" + FamilyRules.IsPlayerClan(clan)
                        + " isLeader=" + (clan != null && clan.Leader == hero)
                        + " " + Polygamy.Describe(hero)
                        + ")");
                }

                Log.Info("playerState: mainHero=" + Polygamy.NameOf(FamilyRules.SafeMainHero)
                    + " playerDefaultClan=" + DescribeClan(FamilyRules.PlayerClan)
                    + " playerHeroes=" + heroes.Count
                    + " [" + string.Join(" | ", ids.ToArray()) + "]"
                    + " coopPlayers=" + CoopPlayerBridge.Describe());
            }
            catch (Exception e)
            {
                Log.Warn("DumpPlayerState failed: " + e.Message);
            }
        }

        private static string DescribeClan(Clan clan)
        {
            if (clan == null)
            {
                return "<none>";
            }
            try
            {
                return clan.Name.ToString() + "(isPlayerClan=" + FamilyRules.IsPlayerClan(clan) + ")";
            }
            catch
            {
                return "<err>";
            }
        }

        // 原版每天只对有配偶的存活女性调用 RefreshSpouseVisit，且先过 CheckAreNearby；
        // Coop 实现要求同聚落/同队伍，或母亲非玩家家族时再掷 20%，不通过就不会调用概率模型。

        private const string PregnancyLogFlag = "CoopFamily.preglog";

        public static void DumpPregnancyState(string tag)
        {
            if (!Env.IsServer)
            {
                return;
            }

            try
            {
                List<Hero> players = FamilyRules.PlayerHeroes();
                for (int i = 0; i < players.Count; i++)
                {
                    DumpCouplesOf(players[i], tag);
                }
            }
            catch (Exception e)
            {
                Log.Warn("DumpPregnancyState failed: " + e.Message);
            }
        }

        public static void LogPregnancyDaily()
        {
            if (!Env.IsServer || !PregnancyLogEnabled())
            {
                return;
            }

            try
            {
                List<Hero> players = FamilyRules.PlayerHeroes();
                for (int i = 0; i < players.Count; i++)
                {
                    DumpCouplesOf(players[i], "daily");
                }
            }
            catch (Exception e)
            {
                Log.Warn("LogPregnancyDaily failed: " + e.Message);
            }
        }

        private static bool PregnancyLogEnabled()
        {
            try
            {
                string dir = Paths.DataRoot;
                return dir != null && System.IO.File.Exists(System.IO.Path.Combine(dir, PregnancyLogFlag));
            }
            catch
            {
                return false;
            }
        }

        private static void DumpCouplesOf(Hero player, string tag)
        {
            if (player == null || !player.IsAlive)
            {
                return;
            }

            // 原版对每个「有配偶的女性」各跑一次，女女夫妻两边都掷骰，所以玩家本人也要打一行。
            if (player.IsFemale)
            {
                Hero spouse = player.Spouse;
                if (spouse != null && spouse.IsAlive)
                {
                    LogCouple(player, spouse, tag);
                }
            }

            List<Hero> wives = Polygamy.WivesOf(player);
            for (int i = 0; i < wives.Count; i++)
            {
                Hero wife = wives[i];
                if (wife == null || !wife.IsAlive || !wife.IsFemale || wife == player)
                {
                    continue;
                }
                LogCouple(wife, player, tag);
            }
        }

        private static void LogCouple(Hero mother, Hero father, string tag)
        {
            try
            {
                Location a = Location.Of(mother);
                Location b = Location.Of(father);
                bool sameSettlement = a.Settlement != null && a.Settlement == b.Settlement;
                bool sameParty = a.Party != null && a.Party == b.Party;

                // 无条件调一次模型只为日志能显示「如果在一起会是几 %」；原版只在 CheckAreNearby 通过后才调它。
                float chance = 0f;
                try
                {
                    if (Campaign.Current != null && Campaign.Current.Models != null)
                    {
                        chance = Campaign.Current.Models.PregnancyModel.GetDailyChanceOfPregnancyForHero(mother);
                    }
                }
                catch
                {
                    chance = -1f;
                }

                bool capacity = false;
                try
                {
                    capacity = FamilyRules.HasCapacityForPregnancy(mother, father);
                }
                catch
                {
                    capacity = false;
                }

                Log.Info("[preg] " + tag
                    + " 母亲=" + Polygamy.NameOf(mother) + "(" + SafeId(mother) + ")"
                    + " 女=" + mother.IsFemale
                    + " 年龄=" + mother.Age.ToString("0.0")
                    + " 怀孕=" + mother.IsPregnant
                    + " 状态=" + DescribeState(mother)
                    + " | 父亲=" + Polygamy.NameOf(father) + "(" + SafeId(father) + ")"
                    + " 状态=" + DescribeState(father)
                    + " | 同聚落=" + sameSettlement + " 同队伍=" + sameParty
                    + " | 母亲位置=" + a.Describe()
                    + " 父亲位置=" + b.Describe()
                    + " | 占用=母(" + DescribeBusy(mother) + ")/父(" + DescribeBusy(father) + ")"
                    + " 天赋=母(" + (FamilyPregnancyModel.HasVirile(mother) ? "儿孙满堂" : "无")
                    + ")/父(" + (FamilyPregnancyModel.HasVirile(father) ? "儿孙满堂" : "无") + ")"
                    + " 母亲家族是玩家家族=" + FamilyRules.IsPlayerClan(mother.Clan)
                    + " 有生育容量=" + capacity
                    + " 各自孩子=母(" + FamilyRules.GetLivingChildCountOfHero(mother)
                    + ")/父(" + FamilyRules.GetLivingChildCountOfHero(father) + ")"
                    + " 模型概率=" + (chance < 0f ? "<err>" : (chance * 100f).ToString("0.##") + "%")
                    + " 距离内概率=" + (((sameSettlement || sameParty) && !IsBusy(mother) && !IsBusy(father))
                        ? (chance < 0f ? "?" : (chance * 100f).ToString("0.##") + "%")
                        : "0%（不同聚落或有人在打仗/围城）"));
            }
            catch (Exception e)
            {
                Log.Warn("[preg] " + tag + " 记录失败: " + e.Message);
            }
        }

        private static string DescribeState(Hero hero)
        {
            try
            {
                return hero.HeroState.ToString() + (hero.IsPregnant ? "/pregnant" : "");
            }
            catch
            {
                return "?";
            }
        }

        /// <summary>Coop 的 `CheckAreNearby` 只要发现父母任一方在 MapEvent / SiegeEvent 里就返回 false，这天不算在一起。</summary>
        private static bool IsBusy(Hero hero)
        {
            try
            {
                MobileParty party = hero.PartyBelongedTo;
                return party != null && (party.MapEvent != null || party.SiegeEvent != null);
            }
            catch
            {
                return false;
            }
        }

        private static string DescribeBusy(Hero hero)
        {
            try
            {
                MobileParty party = hero.PartyBelongedTo;
                if (party == null)
                {
                    return "无队伍";
                }
                if (party.SiegeEvent != null)
                {
                    return "围城";
                }
                if (party.MapEvent != null)
                {
                    return "会战";
                }
                return "闲";
            }
            catch
            {
                return "?";
            }
        }

        private struct Location
        {
            public MobileParty Party;
            public Settlement Settlement;
            public Settlement Staying;

            public static Location Of(Hero hero)
            {
                var result = new Location();
                try
                {
                    result.Staying = hero.StayingInSettlement;

                    MobileParty party = hero.PartyBelongedTo;
                    if (party != null && party.AttachedTo != null)
                    {
                        party = party.AttachedTo;
                    }
                    result.Party = party;

                    Settlement settlement = hero.CurrentSettlement;
                    if (settlement == null && party != null)
                    {
                        settlement = party.CurrentSettlement;
                    }
                    result.Settlement = settlement;
                }
                catch
                {
                    // ignore
                }
                return result;
            }

            public string Describe()
            {
                var sb = new StringBuilder();
                sb.Append("队伍=").Append(Party == null ? "<none>" : Party.Name.ToString());
                sb.Append("/聚落=").Append(Settlement == null ? "<none>" : Settlement.Name.ToString());

                // StayingInSettlement 只在「无队伍、寄住城里」时填；逃亡（Fugitive）下通常是 null，
                // 此时原版的「同聚落」判定永不成立 = 永远不会怀孕。
                sb.Append("/寄住=").Append(Staying == null ? "<none>" : Staying.Name.ToString());
                return sb.ToString();
            }
        }

        private static string SafeId(Hero hero)
        {
            try
            {
                return hero.StringId;
            }
            catch
            {
                return "?";
            }
        }
    }
}
