using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>Coop 的 ItemRosterPatch 会广播这里的物品栏增删，单机与联机服务端必须共用此实现。</summary>
    internal static class EnchantLogic
    {
        public static string GemId(int level)
        {
            return "al_gem_" + level;
        }

        public static ItemObject GemItem(int level)
        {
            try
            {
                MBObjectManager manager = MBObjectManager.Instance;
                return manager == null ? null : manager.GetObject<ItemObject>(GemId(level));
            }
            catch
            {
                return null;
            }
        }

        internal static string CheckGemLevels(IEnumerable<int> levels)
        {
            if (levels == null)
            {
                return "宝石档位为空。";
            }
            foreach (int level in levels)
            {
                if (GemItem(level) == null)
                {
                    return "找不到宝石物品 " + GemId(level) + "（affix_items.xml 没加载？），未改动物品栏。";
                }
            }
            return null;
        }

        public static int CountGems(ItemRoster roster, int level)
        {
            if (roster == null)
            {
                return 0;
            }

            string id = GemId(level);
            int total = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                ItemRosterElement entry = roster.GetElementCopyAtIndex(i);
                if (entry.Amount <= 0 || entry.EquipmentElement.Item == null)
                {
                    continue;
                }
                if (string.Equals(entry.EquipmentElement.Item.StringId, id, StringComparison.Ordinal))
                {
                    total += entry.Amount;
                }
            }
            return total;
        }

        public static bool TakeGems(ItemRoster roster, int level, int amount)
        {
            ItemObject item = GemItem(level);
            if (item == null || amount <= 0)
            {
                return false;
            }
            if (CountGems(roster, level) < amount)
            {
                return false;
            }

            roster.AddToCounts(item, -amount);
            return true;
        }

        public static void AddGems(ItemRoster roster, int level, int amount)
        {
            ItemObject item = GemItem(level);
            if (item == null || amount <= 0)
            {
                Log.Warn("[enchant] 找不到宝石物品 " + GemId(level) + "（affix_items.xml 没加载？）");
                return;
            }

            roster.AddToCounts(item, amount);
        }

        public static RarityTier RarityOf(ItemModifier modifier)
        {
            List<AffixDefinition> defs;
            RarityTier rarity;
            return AffixCatalog.TryIdentifyAll(modifier, out defs, out rarity) ? rarity : null;
        }

        /// <summary>同一格子可被重复选择，必须先聚合数量并全量校验；任何失败都不能部分扣物。</summary>
        public static bool TryDisenchant(ItemRoster roster, IList<EquipmentElement> elements, int yieldPerItem,
            out string text, out string error)
        {
            text = null;
            error = null;

            if (roster == null)
            {
                error = "找不到队伍物品栏。";
                return false;
            }
            if (elements == null || elements.Count == 0)
            {
                error = "没有选中任何装备。";
                return false;
            }

            yieldPerItem = Math.Max(1, yieldPerItem);

            List<int> order = new List<int>();
            Dictionary<int, EquipmentElement> elementAt = new Dictionary<int, EquipmentElement>();
            Dictionary<int, int> levelAt = new Dictionary<int, int>();
            Dictionary<int, int> requestAt = new Dictionary<int, int>();

            for (int i = 0; i < elements.Count; i++)
            {
                EquipmentElement element = elements[i];
                if (element.Item == null)
                {
                    error = "清单里有空物品。";
                    return false;
                }

                string name = SafeName(element);
                RarityTier rarity = RarityOf(element.ItemModifier);
                if (rarity == null)
                {
                    error = "「" + name + "」不是词缀装备，拆不了。";
                    return false;
                }

                int index = roster.FindIndexOfElement(element);
                if (index < 0)
                {
                    error = "「" + name + "」已经不在背包里了（可能刚被拆掉、卖掉或放进了装备槽）。";
                    return false;
                }

                if (!levelAt.ContainsKey(index))
                {
                    order.Add(index);
                    elementAt[index] = element;
                    levelAt[index] = rarity.Level;
                    requestAt[index] = 0;
                }
                requestAt[index] = requestAt[index] + 1;
            }

            for (int i = 0; i < order.Count; i++)
            {
                int index = order[i];
                int have = roster.GetElementCopyAtIndex(index).Amount;
                if (have < requestAt[index])
                {
                    error = "「" + SafeName(elementAt[index]) + "」数量不够（要拆 " + requestAt[index]
                        + " 件，背包里只有 " + have + " 件）。";
                    return false;
                }
            }

            string gemError = CheckGemLevels(levelAt.Values);
            if (gemError != null)
            {
                error = gemError;
                return false;
            }

            Dictionary<int, int> gained = new Dictionary<int, int>();
            int count = 0;
            for (int i = 0; i < order.Count; i++)
            {
                int index = order[i];
                int amount = requestAt[index];
                roster.AddToCounts(elementAt[index], -amount);
                AddGems(roster, levelAt[index], amount * yieldPerItem);

                int haveGems;
                gained.TryGetValue(levelAt[index], out haveGems);
                gained[levelAt[index]] = haveGems + amount * yieldPerItem;
                count += amount;
            }

            text = Summary(count, gained);
            return true;
        }

        public static string Disenchant(ItemRoster roster, IList<EquipmentElement> elements, int yieldPerItem)
        {
            string text;
            string error;
            return TryDisenchant(roster, elements, yieldPerItem, out text, out error) ? text : error;
        }

        public static int CountDisenchantable(ItemRoster roster)
        {
            if (roster == null)
            {
                return 0;
            }

            int total = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                ItemRosterElement entry = roster.GetElementCopyAtIndex(i);
                if (entry.Amount <= 0 || entry.EquipmentElement.Item == null)
                {
                    continue;
                }
                if (RarityOf(entry.EquipmentElement.ItemModifier) == null)
                {
                    continue;
                }
                total += entry.Amount;
            }
            return total;
        }

        /// <summary>遍历与 AddToCounts 必须分两阶段，否则物品栏下标会在遍历中变化。</summary>
        public static bool TryDisenchantAll(ItemRoster roster, int yieldPerItem, out string text, out string error)
        {
            text = null;
            error = null;

            if (roster == null)
            {
                error = "找不到队伍物品栏。";
                return false;
            }

            yieldPerItem = Math.Max(1, yieldPerItem);

            List<EquipmentElement> targets = new List<EquipmentElement>();
            List<int> amounts = new List<int>();
            List<int> levels = new List<int>();
            Dictionary<int, int> gained = new Dictionary<int, int>();

            for (int i = 0; i < roster.Count; i++)
            {
                ItemRosterElement entry = roster.GetElementCopyAtIndex(i);
                if (entry.Amount <= 0 || entry.EquipmentElement.Item == null)
                {
                    continue;
                }

                RarityTier rarity = RarityOf(entry.EquipmentElement.ItemModifier);
                if (rarity == null)
                {
                    continue;
                }

                targets.Add(entry.EquipmentElement);
                amounts.Add(entry.Amount);
                levels.Add(rarity.Level);

                int have;
                gained.TryGetValue(rarity.Level, out have);
                gained[rarity.Level] = have + entry.Amount * yieldPerItem;
            }

            if (targets.Count == 0)
            {
                error = "背包里没有可分解的词缀装备。";
                return false;
            }

            string gemError = CheckGemLevels(gained.Keys);
            if (gemError != null)
            {
                error = gemError;
                return false;
            }

            int count = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                roster.AddToCounts(targets[i], -amounts[i]);
                count += amounts[i];
            }

            foreach (KeyValuePair<int, int> pair in gained)
            {
                AddGems(roster, pair.Key, pair.Value);
            }

            text = Summary(count, gained);
            return true;
        }

        public static string DisenchantAll(ItemRoster roster, int yieldPerItem)
        {
            string text;
            string error;
            return TryDisenchantAll(roster, yieldPerItem, out text, out error) ? text : error;
        }

        private static string SafeName(EquipmentElement element)
        {
            try
            {
                return element.GetModifiedItemName().ToString();
            }
            catch
            {
                try
                {
                    return element.Item == null ? "?" : element.Item.StringId;
                }
                catch
                {
                    return "?";
                }
            }
        }

        private static string Summary(int count, Dictionary<int, int> gained)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("分解 ").Append(count).Append(" 件，获得");

            List<int> levels = new List<int>(gained.Keys);
            levels.Sort();
            for (int i = 0; i < levels.Count; i++)
            {
                RarityTier tier = RarityTable.Get(levels[i]);
                sb.Append(' ').Append(tier == null ? "?" : tier.Name).Append("宝石 ×").Append(gained[levels[i]]);
            }
            return sb.ToString();
        }

        /// <summary>扣宝石失败时不得发放产物。</summary>
        public static bool TryUpgrade(ItemRoster roster, int level, int ratio, out string text, out string error)
        {
            text = null;
            error = null;

            if (roster == null)
            {
                error = "找不到队伍物品栏。";
                return false;
            }

            ratio = Math.Max(2, ratio);
            RarityTier from = RarityTable.Get(level);
            RarityTier to = RarityTable.Get(level + 1);
            if (from == null || to == null)
            {
                error = "宝石档位不对（第 " + level + " 档不存在）。";
                return false;
            }

            string gemError = CheckGemLevels(new[] { level, level + 1 });
            if (gemError != null)
            {
                error = gemError;
                return false;
            }

            int have = CountGems(roster, level);
            int times = have / ratio;
            if (times <= 0)
            {
                error = from.Name + "宝石不够（合成 1 颗" + to.Name + "宝石要 " + ratio + " 颗，现在有 " + have + " 颗）。";
                return false;
            }

            if (!TakeGems(roster, level, times * ratio))
            {
                error = "扣除宝石失败（背包刚被改过？请重试）。";
                return false;
            }

            AddGems(roster, level + 1, times);
            text = "消耗 " + (times * ratio) + " 颗" + from.Name + "宝石，合成 " + times + " 颗" + to.Name + "宝石。";
            return true;
        }

        public static string Upgrade(ItemRoster roster, int level, int ratio)
        {
            string text;
            string error;
            return TryUpgrade(roster, level, ratio, out text, out error) ? text : error;
        }

        public static bool Enchant(ItemRoster roster, string itemId, string oldModifierId, string newModifierId,
            int level, int cost, out string text, out string error)
        {
            text = null;
            error = null;

            MBObjectManager manager = MBObjectManager.Instance;
            if (roster == null || manager == null || string.IsNullOrEmpty(itemId) || string.IsNullOrEmpty(newModifierId))
            {
                error = "附魔请求不完整。";
                return false;
            }

            ItemObject item = manager.GetObject<ItemObject>(itemId);
            if (item == null)
            {
                error = "找不到物品：" + itemId;
                return false;
            }

            ItemModifier newModifier = manager.GetObject<ItemModifier>(newModifierId);
            if (newModifier == null)
            {
                error = "找不到词缀（组合表版本对不上？）：" + newModifierId;
                return false;
            }

            // 词缀必须属于这件物品的组，否则等于凭空造词缀
            string group;
            List<AffixDefinition> pool;
            if (!AffixCatalog.TryGetPool(item, out group, out pool))
            {
                error = "这件物品不能附魔。";
                return false;
            }

            List<AffixDefinition> parts;
            RarityTier rarity;
            if (!AffixCatalog.TryIdentifyAll(newModifier, out parts, out rarity) || parts == null || parts.Count == 0)
            {
                error = "这个 modifier 不是本模组的词缀：" + newModifierId;
                return false;
            }
            if (rarity != null && rarity.Level != level)
            {
                error = "词缀档位与宝石档位不一致。";
                return false;
            }
            for (int i = 0; i < parts.Count; i++)
            {
                if (!parts[i].AllowsGroup(group))
                {
                    error = "词缀「" + parts[i].Name + "」不能用在物品组 " + group + " 上。";
                    return false;
                }
            }

            ItemModifier oldModifier = string.IsNullOrEmpty(oldModifierId)
                ? null
                : manager.GetObject<ItemModifier>(oldModifierId);
            if (!string.IsNullOrEmpty(oldModifierId) && oldModifier == null)
            {
                error = "装备的旧词缀无法解析，请重新打开附魔台后再试：" + oldModifierId;
                return false;
            }
            EquipmentElement target = new EquipmentElement(item, oldModifier);

            if (roster.FindIndexOfElement(target) < 0)
            {
                error = "这件装备已经不在背包里了。";
                return false;
            }

            cost = Math.Max(1, cost);
            RarityTier tier = RarityTable.Get(level);
            string gemError = CheckGemLevels(new[] { level });
            if (gemError != null)
            {
                error = gemError;
                return false;
            }
            if (CountGems(roster, level) < cost)
            {
                error = "宝石不足（需要 " + cost + " 颗" + (tier == null ? "?" : tier.Name) + "宝石）。";
                return false;
            }

            EquipmentElement result = new EquipmentElement(item, newModifier);
            roster.AddToCounts(target, -1);
            roster.AddToCounts(result, 1);
            TakeGems(roster, level, cost);

            string name;
            try
            {
                name = result.GetModifiedItemName().ToString();
            }
            catch
            {
                name = itemId;
            }

            StringBuilder names = new StringBuilder();
            for (int i = 0; i < parts.Count; i++)
            {
                if (i > 0) { names.Append('·'); }
                names.Append(parts[i].Name);
            }

            text = "附魔完成：" + name + "（" + (tier == null ? "?" : tier.Name) + "：" + names + "）";
            return true;
        }
    }
}
