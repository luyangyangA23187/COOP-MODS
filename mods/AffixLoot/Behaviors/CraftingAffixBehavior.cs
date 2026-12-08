using System;
using AffixLoot.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>联机客户端的 roster 改动不会上传，因此这条投放线只能在单机启用。</summary>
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
                if (PlayerScope.CoopAvailable)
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
