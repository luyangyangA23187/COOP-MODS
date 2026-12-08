using System;
using System.Text;
using CoopBridge;
using TaleWorlds.ObjectSystem;
using TaleWorlds.Core;

namespace MultipleFix
{
    /// <summary>线上编码必须恰好包含 3×12 个不重复槽位；缺槽、重复槽或额外字段整单拒绝。</summary>
    internal static class EquipmentSpec
    {
        public const int KindCount = 3;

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

        /// <summary>此重载不得用于写装备：运行时打造物品与客户端 Created_N 词缀在对端查不到，按空处理会抹槽。
        /// 写装备必须用 <see cref="Parse(string, out bool[])"/> 并保留 resolved=false 的槽位。</summary>
        public static EquipmentElement[][] Parse(string spec)
        {
            bool[] ignored;
            return Parse(spec, out ignored);
        }

        /// <summary>resolved=false 的槽必须原样保留，不能按空槽擦掉。</summary>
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
            int expected = KindCount * Equipment.EquipmentSlotLength;
            if (parts.Length != expected)
            {
                return null;
            }

            bool[] seen = new bool[expected];
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (string.IsNullOrEmpty(part))
                {
                    return null;
                }

                string[] fields = part.Split(':');
                if (fields.Length != 4)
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
                if (seen[index])
                {
                    return null;
                }
                seen[index] = true;

                string itemId = fields[2];
                bool emptySlot = string.IsNullOrEmpty(itemId) || itemId == "-";
                if (emptySlot)
                {
                    if (!string.IsNullOrEmpty(fields[3]))
                    {
                        return null;
                    }
                    result[kind][slot] = default(EquipmentElement);
                    flags[index] = true;
                    continue;
                }

                ItemObject item = ResolveItem(itemId);
                if (item == null)
                {
                    flags[index] = false;
                    Log.Warn("[equip] 解析不到物品 " + itemId + "（第 " + kind + "/" + slot + " 槽），该槽按原样保留");
                    continue;
                }

                // 词缀解析不出来必须标为未解析：照写 null 等于把附魔洗掉（典型：客户端词缀 id 是 `Created_N`）。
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

            for (int i = 0; i < seen.Length; i++)
            {
                if (!seen[i])
                {
                    return null;
                }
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
