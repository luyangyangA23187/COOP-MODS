using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>EquipmentElement.GetModified* 已包含当前词缀，预览必须使用它以保持与人物界面同口径。</summary>
    internal static class ItemPreview
    {
        public static ImageIdentifier Icon(ItemObject item)
        {
            try
            {
                return item == null ? null : new ItemImageIdentifier(item);
            }
            catch
            {
                return null;
            }
        }

        public static string Build(EquipmentElement element, string extraLine)
        {
            try
            {
                ItemObject item = element.Item;
                if (item == null)
                {
                    return extraLine ?? string.Empty;
                }

                StringBuilder sb = new StringBuilder();
                sb.Append("基础物品：").Append(BaseName(item)).Append("（").Append(TypeName(item)).Append("）");

                string stats = StatLine(element);
                if (!string.IsNullOrEmpty(stats))
                {
                    sb.Append('\n').Append(stats);
                }

                AppendAffixLines(sb, element);

                string value = "基础价值 " + item.Value;
                if (!float.IsNaN(item.Weight) && item.Weight > 0f)
                {
                    value += " · 重量 " + item.Weight.ToString("0.0", CultureInfo.InvariantCulture);
                }
                sb.Append('\n').Append(value);

                if (!string.IsNullOrEmpty(extraLine))
                {
                    sb.Append('\n').Append(extraLine);
                }

                return sb.ToString();
            }
            catch (Exception e)
            {
                Log.Debug("[enchant] 生成物品预览失败: " + e.Message);
                return extraLine ?? string.Empty;
            }
        }

        private static string BaseName(ItemObject item)
        {
            try
            {
                return item.Name == null ? item.StringId : item.Name.ToString();
            }
            catch
            {
                return item.StringId;
            }
        }

        private static void AppendAffixLines(StringBuilder sb, EquipmentElement element)
        {
            if (element.ItemModifier == null)
            {
                return;
            }

            List<AffixDefinition> defs;
            RarityTier rarity;
            if (!AffixCatalog.TryIdentifyAll(element.ItemModifier, out defs, out rarity) || defs == null || defs.Count == 0)
            {
                return;
            }

            sb.Append("\n词缀【").Append(rarity == null ? "词缀" : rarity.Name).Append("】：");
            for (int i = 0; i < defs.Count; i++)
            {
                if (i > 0) { sb.Append(" · "); }
                sb.Append(defs[i].Name);
            }

            for (int i = 0; i < defs.Count; i++)
            {
                List<string> lines = defs[i].BuildTooltipLines(rarity);
                if (lines == null || lines.Count == 0)
                {
                    continue;
                }

                sb.Append("\n  ").Append(defs[i].Name).Append(" — ");
                for (int j = 0; j < lines.Count; j++)
                {
                    if (j > 0) { sb.Append("，"); }
                    sb.Append(lines[j]);
                }
            }
        }

        private static string StatLine(EquipmentElement element)
        {
            ItemObject item = element.Item;
            if (item == null)
            {
                return null;
            }

            List<string> parts = new List<string>();

            try
            {
                ArmorComponent armor = item.ArmorComponent;
                if (armor != null)
                {
                    switch (item.Type)
                    {
                        case ItemObject.ItemTypeEnum.HeadArmor:
                            AddStat(parts, "护甲(头)", element.GetModifiedHeadArmor(), armor.HeadArmor);
                            break;
                        case ItemObject.ItemTypeEnum.BodyArmor:
                        case ItemObject.ItemTypeEnum.ChestArmor:
                        case ItemObject.ItemTypeEnum.Cape:
                            AddStat(parts, "护甲(身)", element.GetModifiedBodyArmor(), armor.BodyArmor);
                            break;
                        case ItemObject.ItemTypeEnum.LegArmor:
                            AddStat(parts, "护甲(腿)", element.GetModifiedLegArmor(), armor.LegArmor);
                            break;
                        case ItemObject.ItemTypeEnum.HandArmor:
                            AddStat(parts, "护甲(手)", element.GetModifiedArmArmor(), armor.ArmArmor);
                            break;
                        default:
                            AddStat(parts, "护甲", element.GetModifiedBodyArmor(), armor.BodyArmor);
                            break;
                    }
                }
            }
            catch
            {
                // ignore
            }

            try
            {
                WeaponComponentData weapon = item.PrimaryWeapon;
                if (weapon != null)
                {
                    if (weapon.IsMeleeWeapon)
                    {
                        AddStat(parts, "挥砍", element.GetModifiedSwingDamageForUsage(0), weapon.SwingDamage);
                        AddStat(parts, "刺击", element.GetModifiedThrustDamageForUsage(0), weapon.ThrustDamage);
                    }
                    else if (weapon.IsRangedWeapon || weapon.IsAmmo)
                    {
                        AddStat(parts, "远程伤害", element.GetModifiedMissileDamageForUsage(0), weapon.MissileDamage);
                    }

                    if (weapon.IsAmmo)
                    {
                        AddStat(parts, "弹药", element.GetModifiedStackCountForUsage(0), weapon.MaxDataValue);
                    }
                }
            }
            catch
            {
                // ignore
            }

            if (parts.Count == 0)
            {
                return null;
            }

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < parts.Count; i++)
            {
                if (i > 0) { sb.Append(" · "); }
                sb.Append(parts[i]);
            }
            return sb.ToString();
        }

        private static void AddStat(List<string> parts, string label, int modified, int baseValue)
        {
            if (modified == 0 && baseValue == 0)
            {
                return;
            }

            int delta = modified - baseValue;
            if (delta == 0)
            {
                parts.Add(label + " " + modified);
            }
            else
            {
                parts.Add(label + " " + modified + "（" + (delta > 0 ? "+" : string.Empty) + delta + "）");
            }
        }

        private static string TypeName(ItemObject item)
        {
            switch (item.Type)
            {
                case ItemObject.ItemTypeEnum.Horse: return "马";
                case ItemObject.ItemTypeEnum.OneHandedWeapon: return "单手武器";
                case ItemObject.ItemTypeEnum.TwoHandedWeapon: return "双手武器";
                case ItemObject.ItemTypeEnum.Polearm: return "长杆武器";
                case ItemObject.ItemTypeEnum.Arrows: return "箭";
                case ItemObject.ItemTypeEnum.Bolts: return "弩矢";
                case ItemObject.ItemTypeEnum.SlingStones: return "投石";
                case ItemObject.ItemTypeEnum.Shield: return "盾牌";
                case ItemObject.ItemTypeEnum.Bow: return "弓";
                case ItemObject.ItemTypeEnum.Crossbow: return "弩";
                case ItemObject.ItemTypeEnum.Sling: return "投石索";
                case ItemObject.ItemTypeEnum.Thrown: return "投掷武器";
                case ItemObject.ItemTypeEnum.Goods: return "货物";
                case ItemObject.ItemTypeEnum.HeadArmor: return "头防";
                case ItemObject.ItemTypeEnum.BodyArmor: return "身防";
                case ItemObject.ItemTypeEnum.LegArmor: return "腿防";
                case ItemObject.ItemTypeEnum.HandArmor: return "手防";
                case ItemObject.ItemTypeEnum.ChestArmor: return "胸甲";
                case ItemObject.ItemTypeEnum.Cape: return "披风";
                case ItemObject.ItemTypeEnum.Pistol: return "手枪";
                case ItemObject.ItemTypeEnum.Musket: return "火枪";
                case ItemObject.ItemTypeEnum.Bullets: return "弹丸";
                case ItemObject.ItemTypeEnum.Animal: return "牲畜";
                case ItemObject.ItemTypeEnum.Book: return "书";
                case ItemObject.ItemTypeEnum.HorseHarness: return "马具";
                case ItemObject.ItemTypeEnum.Banner: return "旗帜";
                default: return item.Type.ToString();
            }
        }
    }
}
