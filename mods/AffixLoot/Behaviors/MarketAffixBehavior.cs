using System;
using AffixLoot.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>
    /// 城镇商店：每天给货架补几件词缀物品。
    ///
    /// Coop 下这条线是白送的：Town.DailyTick 只在服务端跑（Coop 的 DailyTickTownPatch），
    /// 我们只动 Settlement.ItemRoster，Coop 的 ItemRoster.AddToCounts 后置会把增量广播出去。
    /// 绝对不要直接改 ItemRoster 的内部列表——那样客户端收不到。
    /// </summary>
    internal sealed class MarketAffixBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            CampaignEvents.DailyTickTownEvent.AddNonSerializedListener(this, OnDailyTickTown);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private void OnDailyTickTown(Town town)
        {
            try
            {
                RestockTown(town);
            }
            catch (Exception e)
            {
                Log.Error("[market] 每日补货失败: " + e);
            }
        }

        public static int RestockTown(Town town)
        {
            Config cfg = AffixLootSubModule.Cfg;
            if (cfg == null || !cfg.MarketEnabled || !AffixCatalog.Loaded || town == null)
            {
                return 0;
            }

            if (!town.IsTown)
            {
                return 0;
            }

            ItemRoster roster = town.Settlement == null ? null : town.Settlement.ItemRoster;
            if (roster == null)
            {
                return 0;
            }

            int target = TargetFor(town, cfg);
            int max = Math.Max(0, cfg.MarketMax);
            int current = RosterAffixer.CountAffixed(roster);
            int budget = Math.Min(target - current, max - current);
            if (budget <= 0)
            {
                return 0;
            }

            int applied = RosterAffixer.Apply(roster, cfg, cfg.MarketAffixChance, 0f, budget);
            if (applied > 0)
            {
                Log.Info("[market] " + town.Name + " 补了 " + applied + " 件词缀物品（现有 " + (current + applied)
                    + " / 目标 " + target + " / 上限 " + max + "）");
            }
            else
            {
                Log.Debug("[market] " + town.Name + " 本次没有补到（现有 " + current + " / 目标 " + target + "）");
            }
            return applied;
        }

        private static int TargetFor(Town town, Config cfg)
        {
            float prosperity = 0f;
            try
            {
                prosperity = town.Prosperity;
            }
            catch
            {
                // ignore
            }

            if (prosperity >= 5000f)
            {
                return Math.Max(0, cfg.MarketTargetHigh);
            }
            if (prosperity >= 2000f)
            {
                return Math.Max(0, cfg.MarketTargetMid);
            }
            return Math.Max(0, cfg.MarketTargetLow);
        }
    }
}
