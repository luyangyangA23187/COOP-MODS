using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.CampaignSystem;

namespace CoopFamily
{
    /// <summary>
    /// 一次性诊断：统计现存各家族的「在世血缘子女数」分布，
    /// 用来确认 playerMaxChildren / lordMaxChildren 的默认值不会把老存档里的
    /// 家族集体绝育。只在加载战役后打印一行，不做任何修改。
    /// </summary>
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

                    // 多玩家：每个玩家家族都记一笔（服务端上不止一个）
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
                  .Append("/").Append(Config.Current.LordMaxChildren);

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

        /// <summary>
        /// 多玩家诊断：列出每个玩家英雄、所属家族、是否被识别为玩家家族，
        /// 以及多配偶状态。排"第二个玩家看不到求婚 / 家族算成 NPC 家族"这类问题时先看这一行。
        /// </summary>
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
