using System;
using AffixLoot.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>
    /// 锻造：打造出来的装备按概率换成带词缀的同款。
    ///
    /// 注意：打造是客户端行为（打造界面在本地），事件里改的是本地玩家的队伍 roster。
    /// Coop 下客户端改已登记的 roster 只会本地生效（服务端不会回传），
    /// 所以这条线**只在单机可靠**；联机时以战利品/商店为主，锻造词缀当作本机惊喜。
    /// 真要服务端权威，得走 Coop 的服务端请求通道（v0.3 再说）。
    /// </summary>
    internal sealed class CraftingAffixBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            CampaignEvents.OnNewItemCraftedEvent.AddNonSerializedListener(this, OnNewItemCrafted);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private void OnNewItemCrafted(ItemObject item, ItemModifier originalModifier, bool isCraftingOrderItem)
        {
            try
            {
                Config cfg = AffixLootSubModule.Cfg;
                if (cfg == null || !cfg.CraftEnabled || !AffixCatalog.Loaded)
                {
                    return;
                }
                if (isCraftingOrderItem || item == null || !item.IsCraftedByPlayer)
                {
                    return;
                }
                if (!AffixCatalog.CanAffix(item, cfg))
                {
                    return;
                }

                PartyBase mainParty = PartyBase.MainParty;
                if (mainParty == null || mainParty.ItemRoster == null)
                {
                    return;
                }

                ItemRoster roster = mainParty.ItemRoster;
                EquipmentElement original = new EquipmentElement(item, originalModifier, null, false);
                int index = roster.FindIndexOfElement(original);
                if (index < 0)
                {
                    return;
                }

                EquipmentElement changed = original;
                if (!AffixCatalog.TryAffix(ref changed, cfg, cfg.CraftAffixChance, 0f))
                {
                    return;
                }

                roster.AddToCounts(original, -1);
                roster.AddToCounts(changed, 1);
                AffixDefinition affix;
                RarityTier rarity;
                if (AffixCatalog.TryIdentify(changed.ItemModifier, out affix, out rarity) && affix != null)
                {
                    Log.Info("[craft] 打造出词缀物品: " + changed.GetModifiedItemName()
                        + "（" + affix.Name + "/" + (rarity == null ? "?" : rarity.Name) + "）");
                }
            }
            catch (Exception e)
            {
                Log.Error("[craft] 锻造上词缀失败: " + e);
            }
        }
    }
}
