using System;
using System.Text;
using TaleWorlds.ObjectSystem;
using TaleWorlds.Core;

namespace LivingCharacters
{
    /// <summary>
    /// 三套装备（战斗 / 民用 / 潜行）的线上编码：双端共用，避免两边各写一份解析。
    ///
    /// 格式（`;` 分隔，每段一个槽位）：
    ///
    ///     kind:slot:itemId:modifierId
    ///
    ///   · kind：0 战斗、1 民用、2 潜行；
    ///   · slot：0..11（`EquipmentIndex`）；
    ///   · itemId：物品 StringId，`-` 表示空槽；
    ///   · modifierId：词缀/锻造 modifier 的 StringId，空表示没有。
    ///
    /// 只发**所有非空槽位 + 被清空的槽位**会很省，但这里干脆把 3×12=36 个槽位全发：一条消息
    /// 不到 1 KB，换来"服务端拿到的一定是完整的一套"，不用猜哪些槽该保留。
    /// </summary>
    internal static class EquipmentSpec
    {
        public const int KindCount = 3;

        /// <summary>把三套装备编码成一行字符串。</summary>
        public static string Build(Equipment battle, Equipment civilian, Equipment stealth)
        {
            StringBuilder builder = new StringBuilder();
            Equipment[] sets = { battle, civilian, stealth };
            for (int kind = 0; kind < KindCount; kind++)
            {
                Equipment equipment = sets[kind];
                for (int slot = 0; slot < Equipment.EquipmentSlotLength; slot++)
                {
                    EquipmentElement element = equipment == null
                        ? default(EquipmentElement)
                        : equipment.GetEquipmentFromSlot((EquipmentIndex)slot);
                    ItemObject item = element.Item;
                    ItemModifier modifier = element.ItemModifier;

                    if (builder.Length > 0)
                    {
                        builder.Append(';');
                    }
                    builder.Append(kind).Append(':').Append(slot).Append(':');
                    builder.Append(item == null || string.IsNullOrEmpty(item.StringId)
                        ? "-"
                        : item.StringId);
                    builder.Append(':').Append(modifier == null ? string.Empty : (modifier.StringId ?? string.Empty));
                }
            }
            return builder.ToString();
        }

        /// <summary>
        /// 解析成 3 套（每套 12 槽）。格式错就返回 null（调用方当失败处理，不要半应用）。
        ///
        /// 物品 / 词缀 id 解析不到时该槽按空处理。**两端都不要用这个重载去写装备**——
        /// 运行时打造出来的物品、以及客户端的 `Created_N` 词缀，在对端
        /// （甚至自己重启之后）的 `MBObjectManager` 里都可能查不到，按空处理就等于把
        /// 那一槽抹掉。写装备请用 <see cref="Parse(string, out bool[])"/> 并跳过
        /// `resolved=false` 的槽位。
        /// </summary>
        public static EquipmentElement[][] Parse(string spec)
        {
            bool[] ignored;
            return Parse(spec, out ignored);
        }

        /// <summary>
        /// 同上，多返回每个槽位的"解析成功"标记（索引 = kind * 12 + slot）。
        /// `resolved=false` 表示这一槽写的是物品 id，但本机解析不出来——调用方应当**原样保留**
        /// 这一槽，而不是当成空槽擦掉。
        /// </summary>
        public static EquipmentElement[][] Parse(string spec, out bool[] resolved)
        {
            resolved = null;
            if (string.IsNullOrEmpty(spec))
            {
                return null;
            }

            EquipmentElement[][] result = new EquipmentElement[KindCount][];
            for (int kind = 0; kind < KindCount; kind++)
            {
                result[kind] = new EquipmentElement[Equipment.EquipmentSlotLength];
            }

            bool[] flags = new bool[KindCount * Equipment.EquipmentSlotLength];
            resolved = flags;

            string[] parts = spec.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (string.IsNullOrEmpty(part))
                {
                    continue;
                }

                string[] fields = part.Split(':');
                if (fields.Length < 4)
                {
                    Log.Warn("[equip] 装备编码段格式不对：" + part);
                    return null;
                }

                int kind;
                int slot;
                if (!int.TryParse(fields[0], out kind) || !int.TryParse(fields[1], out slot))
                {
                    Log.Warn("[equip] 装备编码段数字不对：" + part);
                    return null;
                }
                if (kind < 0 || kind >= KindCount
                    || slot < 0 || slot >= Equipment.EquipmentSlotLength)
                {
                    Log.Warn("[equip] 装备编码段越界：" + part);
                    return null;
                }

                int index = kind * Equipment.EquipmentSlotLength + slot;
                string itemId = fields[2];
                bool emptySlot = string.IsNullOrEmpty(itemId) || itemId == "-";
                if (emptySlot)
                {
                    result[kind][slot] = default(EquipmentElement);
                    flags[index] = true;
                    continue;
                }

                ItemObject item = ResolveItem(itemId);
                if (item == null)
                {
                    // 非空槽但本机查不到这个物品：标记为"未解析"，调用方别擦这一槽。
                    flags[index] = false;
                    Log.Warn("[equip] 解析不到物品 " + itemId + "（第 " + kind + "/" + slot + " 槽），该槽按原样保留");
                    continue;
                }

                // 词缀也必须解析得出来才算这一槽「已解析」。原来只要物品在就照写，
                // `ResolveModifier` 失败返回 null 就等于**把附魔洗掉**；写入之后
                // `EquipmentServer` 还会把洗过的样子记成新的基线，于是永久丢失。
                // 典型：客户端的词缀 id 是 `Created_N`（运行时造的 modifier），服务端没有那个对象。
                ItemModifier modifier = ResolveModifier(fields[3]);
                if (modifier == null && !string.IsNullOrEmpty(fields[3]))
                {
                    flags[index] = false;
                    Log.Warn("[equip] 解析不到词缀 " + fields[3] + "（第 " + kind + "/" + slot
                        + " 槽），该槽按原样保留");
                    continue;
                }

                flags[index] = true;
                result[kind][slot] = new EquipmentElement(item, modifier);
            }
            return result;
        }

        private static ItemObject ResolveItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || itemId == "-")
            {
                return null;
            }
            try
            {
                MBObjectManager manager = MBObjectManager.Instance;
                return manager == null ? null : manager.GetObject<ItemObject>(itemId);
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 解析物品 " + itemId + " 失败：" + e.Message);
                return null;
            }
        }

        private static ItemModifier ResolveModifier(string modifierId)
        {
            if (string.IsNullOrEmpty(modifierId))
            {
                return null;
            }
            try
            {
                MBObjectManager manager = MBObjectManager.Instance;
                return manager == null ? null : manager.GetObject<ItemModifier>(modifierId);
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 解析词缀 " + modifierId + " 失败：" + e.Message);
                return null;
            }
        }

        /// <summary>两个槽位是不是同一件东西（物品 + 词缀）。</summary>
        public static bool SameElement(EquipmentElement left, EquipmentElement right)
        {
            if (left.Item != right.Item)
            {
                return false;
            }
            return ReferenceEquals(left.ItemModifier, right.ItemModifier)
                || (left.ItemModifier != null && right.ItemModifier != null
                    && left.ItemModifier.StringId == right.ItemModifier.StringId);
        }
    }
}
