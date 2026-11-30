using System;
using AffixLoot.Behaviors;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;

namespace AffixLoot
{
    /// <summary>
    /// 战斗战利品：把赢家拿到的战利品名单里的白板物品换成带词缀的同款。
    ///
    /// 只有一条来源：原版 CampaignEvents.OnCollectLootsItemsEvent。
    /// 联机下它照样会派发 —— Coop v0.1.7 没有重写掉原版结算，只是替换了"物品从哪来"：
    /// reference\BannerlordCoop\source\GameInterface\Services\MapEvents\Interfaces\MapEventResultsInterface.cs
    /// 的 LootDefeatedPartyItems 在 :536 派发 OnCollectLootItems(winnerParty.Party, playerLootRosters[winnerParty])
    /// （有 Coop 玩家专属背包时），否则 :540 派发 OnCollectLootItems(winnerParty.Party, winnerParty.RosterToReceiveLootItems)。
    /// 所以这里不需要任何 Harmony 钩子；以前那条双跑钩子（CoopLootHook）只会让同一份 roster
    /// 在 LootDefeatedPartyCasualties 与 LootDefeatedPartyItems 之间被上两遍词缀，已整条删除。
    ///
    /// 真正"上词缀"的逻辑在 ApplyToRoster 里。
    /// 随机的部分只能在服务端跑：MBRandom 在双端各是各的，客户端自己摇必然分叉。
    /// </summary>
    internal sealed class BattleLootBehavior : CampaignBehaviorBase
    {
        /// <summary>来源标记（写进日志）。</summary>
        internal const string SourceVanilla = "原版事件";

        public override void RegisterEvents()
        {
            CampaignEvents.OnCollectLootsItemsEvent.AddNonSerializedListener(this, OnCollectLootItems);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private void OnCollectLootItems(PartyBase winnerParty, ItemRoster gainedLoots)
        {
            // 这一段是"战利品到底有没有走到我们这里"的唯一证据来源：
            // 无论成功失败都留一行，免得再出现"日志里什么都没有、不知道哪一步被跳过"的情况。
            try
            {
                bool isPlayerParty = PlayerScope.IsPlayerParty(winnerParty);
                Log.Info("[loot] 原版事件: 队伍=" + Describe(winnerParty)
                    + " 是玩家队伍=" + isPlayerParty
                    + " 名单件数=" + (gainedLoots == null ? -1 : gainedLoots.Count));

                if (winnerParty == null || gainedLoots == null)
                {
                    Log.Info("[loot] 跳过：队伍或名单为 null");
                    return;
                }

                if (!isPlayerParty)
                {
                    Log.Debug("[loot] 跳过：不是玩家队伍（AI 的战利品直接进它自己背包，不上词缀）");
                    return;
                }

                ApplyToRoster(gainedLoots, winnerParty, SourceVanilla);
            }
            catch (Exception e)
            {
                Log.Error("[loot] 战利品上词缀失败: " + e);
            }
        }

        /// <summary>
        /// 给一份战利品名单上词缀，返回上成功的件数。单机事件与联机 Coop 后置共用。
        /// 一局战斗的预算按"名单里已有几件词缀物品"算，所以两条来源先后触发也不会超上限。
        /// </summary>
        internal static int ApplyToRoster(ItemRoster roster, PartyBase ownerParty, string source)
        {
            try
            {
                Config cfg = AffixLootSubModule.Cfg;
                if (cfg == null || !cfg.BattleEnabled || !AffixCatalog.Loaded)
                {
                    Log.Info("[loot] " + source + " 跳过：开关=" + (cfg != null && cfg.BattleEnabled)
                        + " 词缀表=" + AffixCatalog.Loaded);
                    return 0;
                }

                if (roster == null)
                {
                    Log.Info("[loot] " + source + " 跳过：名单为 null");
                    return 0;
                }

                if (roster.Count <= 0)
                {
                    Log.Info("[loot] " + source + " 跳过：服务端算出来的战利品名单是空的（这场的掉落为 0，不是词缀的问题）"
                        + " | 战斗: " + DescribeEvent(ownerParty));
                    return 0;
                }

                CampaignBonus bonus = ownerParty == null ? null : AffixTotals.ForParty(ownerParty);
                float luck = bonus == null ? 0f : Math.Max(0f, Math.Min(1f, bonus.LootQuality));

                int already = RosterAffixer.CountAffixed(roster);
                int budget = Math.Max(0, cfg.BattleMax) - already;
                if (budget <= 0)
                {
                    Log.Info("[loot] " + source + " 跳过：这份名单已经有 " + already + " 件词缀物品，达到上限 " + cfg.BattleMax);
                    return 0;
                }

                AffixCatalog.ResetCounters();
                RosterAffixer.ResetCounters();
                int applied = RosterAffixer.Apply(roster, cfg, cfg.BattleAffixChance, luck, budget);

                Log.Info("[loot] 结果(" + source + "): 上词缀 " + applied + " 件 / 候选 " + RosterAffixer.LastCandidateCount
                    + " / 预算 " + budget + " / 概率 " + cfg.BattleAffixChance.ToString("0.##")
                    + " / 幸运 " + luck.ToString("0.##")
                    + " | 词缀侧统计: " + AffixCatalog.DescribeCounters());
                return applied;
            }
            catch (Exception e)
            {
                Log.Error("[loot] 战利品上词缀失败(" + source + "): " + e);
                return 0;
            }
        }

        /// <summary>把"这场是什么仗、败方还剩多少人"写清楚，用来看空名单是撤退/攻城/无伤亡哪一种。</summary>
        private static string DescribeEvent(PartyBase winnerParty)
        {
            try
            {
                if (winnerParty == null)
                {
                    return "队伍=null";
                }

                MapEvent mapEvent = winnerParty.MapEvent;
                if (mapEvent == null)
                {
                    return "MapEvent=null（结算已结束）";
                }

                string type;
                if (mapEvent.IsSiegeAssault) { type = "攻城"; }
                else if (mapEvent.IsSiegeOutside) { type = "城郊战"; }
                else if (mapEvent.IsHideoutBattle) { type = "藏身处"; }
                else if (mapEvent.IsRaid) { type = "掠夺"; }
                else if (mapEvent.IsFieldBattle) { type = "野战"; }
                else { type = "其它"; }

                MapEventSide defeated = mapEvent.GetMapEventSide(mapEvent.DefeatedSide);
                int parties = 0;
                int died = 0;
                int wounded = 0;
                string names = "";
                if (defeated != null)
                {
                    foreach (MapEventParty party in defeated.Parties)
                    {
                        parties++;
                        died += party.DiedInBattle.TotalManCount;
                        wounded += party.WoundedInBattle.TotalManCount;
                        if (parties <= 3)
                        {
                            names += (names.Length == 0 ? "" : ",") + (party.Party.Name == null ? "?" : party.Party.Name.ToString());
                        }
                    }
                }

                return type + " 状态=" + mapEvent.BattleState + " 胜方=" + mapEvent.WinningSide
                    + " 败方队伍=" + parties + "(" + names + ")"
                    + " 败方阵亡=" + died + " 受伤=" + wounded
                    + (mapEvent.IsNavalMapEvent ? " 海战" : string.Empty);
            }
            catch (Exception e)
            {
                return "上下文读取失败: " + e.Message;
            }
        }

        private static string Describe(PartyBase party)
        {
            try
            {
                if (party == null)
                {
                    return "?";
                }

                if (party.MobileParty != null && party.MobileParty.LeaderHero != null)
                {
                    return party.MobileParty.Name.ToString() + "(" + party.MobileParty.LeaderHero.Name + ")";
                }
                return party.Name == null ? "?" : party.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }
    }
}
