using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>
    /// 附魔台的三种操作（分解 / 合成 / 附魔）的**纯物品栏实现**。
    ///
    /// 单机：`EnchantBehavior` 直接调这里。
    /// 联机：客户端只发请求，`AffixServer` 在服务端调这里 → Coop 的 `ItemRosterPatch` 自动广播。
    /// 两边共用同一份代码，避免"线上和单机行为不一样"。
    /// </summary>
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

        /// <summary>
        /// 分解（原子）。单机与服务端共用这一份。
        ///
        /// 旧版是"边遍历边扣装备"，中途任一件不合法（已经被拆掉/被卖掉/数量不够）时，
        /// 前面几件已经变了、后面几件没变 —— 玩家看到的是"部分生效"，复盘也说不清到底拆了几件。
        /// 现在分两步：先只读地把每一件都校验一遍（含同一格子被选两次的聚合件数），
        /// 任何一件不合法就整笔拒绝、物品栏一个字都不改；全部通过才一次性扣装备 + 加宝石。
        /// </summary>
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

            // ── 第一步：校验（只读，绝不改物品栏）──
            // 同一格子可能被选中两次（重复点击 / 列表里出现两行），所以按背包下标聚合请求件数，
            // 再跟背包里的实际件数比，避免"删两次删成负数"。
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

            // ── 第二步：提交（校验全过，这里不再做判断）──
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

        /// <summary>旧接口（只要一句话）：成功给摘要，失败给错误文本。</summary>
        public static string Disenchant(ItemRoster roster, IList<EquipmentElement> elements, int yieldPerItem)
        {
            string text;
            string error;
            return TryDisenchant(roster, elements, yieldPerItem, out text, out error) ? text : error;
        }

        /// <summary>
        /// 背包里一共有多少件带词缀的装备（叠放的按件数累加，不是按格子数）。
        /// 一键分解的确认框用它算"要拆多少件"。
        /// </summary>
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

        /// <summary>
        /// 一键分解：把背包里**所有**带词缀的装备（叠放的全部件数）都拆成对应档位的宝石。
        /// 联机下这条由服务端执行（op=4，不带任何物品清单）——几百件也不会把消息撑爆，
        /// 而且不用客户端先枚举一遍再发过去。
        ///
        /// 也是两段式：先把整包扫一遍收集目标（边遍历边 AddToCounts 会让下标错乱），
        /// 收集阶段确认至少有一件，提交阶段一次性扣装备、最后一次加宝石。
        /// </summary>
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

            // ── 第一步：只读扫描，收集目标与档位 ──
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

            // ── 第二步：提交 ──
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

        /// <summary>旧接口（只要一句话）：成功给摘要，失败给错误文本。</summary>
        public static string DisenchantAll(ItemRoster roster, int yieldPerItem)
        {
            string text;
            string error;
            return TryDisenchantAll(roster, yieldPerItem, out text, out error) ? text : error;
        }

        /// <summary>物品名（读不到就退回 StringId，绝不因为取名失败把整笔操作搞挂）。</summary>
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

        /// <summary>「分解 N 件，获得 稀有宝石 ×3 史诗宝石 ×1」——档位从小到大排。</summary>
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

        /// <summary>
        /// 合成宝石：把这一档所有够数的都合掉。单机与服务端共用。
        /// 先算清"要扣多少、给多少"，再一次扣、一次给；扣失败就不给（不会出现只扣不给）。
        /// </summary>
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

        /// <summary>旧接口（只要一句话）：成功给摘要，失败给错误文本。</summary>
        public static string Upgrade(ItemRoster roster, int level, int ratio)
        {
            string text;
            string error;
            return TryUpgrade(roster, level, ratio, out text, out error) ? text : error;
        }

        /// <summary>
        /// 附魔：把背包里的（itemId + oldModifierId）换成（itemId + newModifierId），扣 cost 颗同档宝石。
        /// 服务端和单机都走这里，所以校验只写一份。
        /// </summary>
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
            EquipmentElement target = new EquipmentElement(item, oldModifier);

            if (roster.FindIndexOfElement(target) < 0)
            {
                error = "这件装备已经不在背包里了。";
                return false;
            }

            cost = Math.Max(1, cost);
            RarityTier tier = RarityTable.Get(level);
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
