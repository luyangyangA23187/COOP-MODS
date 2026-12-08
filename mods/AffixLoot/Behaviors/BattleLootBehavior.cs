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
    /// Coop 的 MapEventResultsInterface.LootDefeatedPartyItems 仍派发 CampaignEvents.OnCollectLootsItemsEvent，无需 Harmony。
    /// MBRandom 双端各自独立，随机只能在服务端执行。
    /// </summary>
    internal sealed class BattleLootBehavior : CampaignBehaviorBase
    {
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

        /// <summary>预算必须扣除名单已有词缀物品，避免两个来源先后触发时突破上限。</summary>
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
