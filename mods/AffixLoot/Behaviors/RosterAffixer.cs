using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Library;
using CoopBridge;

namespace AffixLoot.Behaviors
{
    internal static class RosterAffixer
    {
        public static int LastCandidateCount;

        public static void ResetCounters()
        {
            LastCandidateCount = 0;
        }

        public static int CountAffixed(ItemRoster roster)
        {
            if (roster == null)
            {
                return 0;
            }

            int count = 0;
            try
            {
                for (int i = 0; i < roster.Count; i++)
                {
                    ItemRosterElement element = roster.GetElementCopyAtIndex(i);
                    if (element.Amount <= 0)
                    {
                        continue;
                    }
                    if (AffixCatalog.IsAffixed(element.EquipmentElement.ItemModifier))
                    {
                        count += element.Amount;
                    }
                }
            }
            catch
            {
                // ignore
            }
            return count;
        }

        public static int Apply(ItemRoster roster, Config cfg, float chance, float luck, int budget)
        {
            if (roster == null || budget <= 0)
            {
                return 0;
            }

            List<EquipmentElement> candidates = new List<EquipmentElement>();
            try
            {
                for (int i = 0; i < roster.Count; i++)
                {
                    ItemRosterElement element = roster.GetElementCopyAtIndex(i);
                    if (element.Amount <= 0)
                    {
                        continue;
                    }

                    EquipmentElement equipment = element.EquipmentElement;
                    if (equipment.Item == null || AffixCatalog.IsAffixed(equipment.ItemModifier))
                    {
                        continue;
                    }
                    if (!AffixCatalog.CanAffix(equipment.Item, cfg))
                    {
                        continue;
                    }
                    candidates.Add(equipment);
                }
            }
            catch (Exception e)
            {
                Log.Debug("[roster] 收集候选失败: " + e.Message);
                return 0;
            }

            LastCandidateCount = candidates.Count;
            Shuffle(candidates);

            int applied = 0;
            for (int i = 0; i < candidates.Count && applied < budget; i++)
            {
                EquipmentElement original = candidates[i];
                EquipmentElement changed = original;
                if (!AffixCatalog.TryAffix(ref changed, cfg, chance, luck))
                {
                    continue;
                }

                try
                {
                    // 先加后扣：加失败时原物品还在；反之先扣后加，一旦加失败（满栈/异常）物品就凭空消失。
                    roster.AddToCounts(changed, 1);
                    roster.AddToCounts(original, -1);
                    applied++;
                }
                catch (Exception e)
                {
                    Log.Error("[roster] 替换物品失败 " + original.Item.StringId + ": " + e.Message);
                }
            }

            return applied;
        }

        private static void Shuffle(List<EquipmentElement> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = MBRandom.RandomInt(i + 1);
                EquipmentElement tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
