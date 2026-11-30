using System;
using System.Collections.Generic;
using System.Text;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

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

        // ── 生育诊断 ────────────────────────────────────────────────
        //
        // 排「配偶一直不怀孕」时，光看配置没用：原版每天只对**有配偶的存活女性**跑一次
        // `RefreshSpouseVisit`，而它先过 `CheckAreNearby`（`&&` 短路），不通过连
        // `PregnancyModel.GetDailyChanceOfPregnancyForHero` 都不会被调用。专用服务器上
        // `CheckAreNearby` 还被 Coop 换成了它自己的实现（同聚落/同队伍，或"母亲不是玩家家族"
        // 才再掷 20%）。所以真正要看的不是概率，而是：她在哪、你俩算不算"在一起"、
        // 有没有卡在逃亡/无聚落状态、家族子女上限还剩多少。
        //
        // 触发方式：
        //   1) 服务器启动/读档后自动打一次（DumpPregnancyState）；
        //   2) `CoopData\CoopFamily.preglog` 存在时，每个游戏日再打一次（LogPregnancyDaily）。
        // 只读，不改任何状态。

        private const string PregnancyLogFlag = "CoopFamily.preglog";

        /// <summary>读档后打一次所有玩家配偶的生育状态。</summary>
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

        /// <summary>每日一行（需要 CoopData\CoopFamily.preglog 这个标记文件）。</summary>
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

            // 女女夫妻两边都会各自掷骰（原版对每个"有配偶的女性"都跑一次），
            // 所以玩家本人也要打一行。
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

                // 只读地问一次模型：真实概率是它给的（注意原版只在 CheckAreNearby 通过后
                // 才会调用它；这里无条件调用是为了让日志能显示"如果在一起会是几 %"）。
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

        /// <summary>
        /// 原版/Coop 的生育判定会跳过「有人在打仗」的那天：Coop 的
        /// `CheckAreNearby` 只要发现父母任一方在 MapEvent / SiegeEvent 里就直接返回 false。
        /// </summary>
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

                // StayingInSettlement 只有"无队伍、寄住在城里"的英雄才会填；
                // 逃亡（Fugitive）状态下通常是 null —— 那就是"没有位置"，
                // 原版的"同聚落"判定永远不成立，等于永远不会怀孕。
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
