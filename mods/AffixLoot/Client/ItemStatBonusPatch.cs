using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using CoopBridge;

namespace AffixLoot.Client
{
    /// <summary>
    /// 客户端：在物品说明的数值行后面标出"这一截是词缀加上去的"，
    /// 例如「臂防 6（+4）」。
    ///
    /// 用的是原版自带的通道：`ItemMenuTooltipPropertyVM.ModifierBonusText` +
    /// `IsModifierBeneficial`，prefab `InventoryTooltipInnerContent.xml` 本来就有这个
    /// TextWidget（Positive/Negative 两种颜色），所以不需要自绘任何控件。
    ///
    /// 只处理 ItemModifier 能表达的那几项（护甲/伤害/攻速/弹速/耐久/弹药）；
    /// 马的倍率类数值和战役数值走 tooltip 底部的文字块（ItemDescriptionPatch）。
    /// </summary>
    internal static class ItemStatBonusPatch
    {
        private const string UiAssembly = "TaleWorlds.CampaignSystem.ViewModelCollection";
        private const string MenuVmType = "TaleWorlds.CampaignSystem.ViewModelCollection.Inventory.ItemMenuVM";

        private static bool _installed;
        private static bool _hooked;
        private static HarmonyHandle _harmony;
        private static readonly HashSet<string> Patched = new HashSet<string>();

        /// <summary>装备元素上的数值 → 说明栏里对应的标签字段名。</summary>
        private static readonly string[] ArmorLabels =
        {
            "_headArmorText", "_bodyArmorText", "_legArmorText", "_armArmorText", "_horseArmorText"
        };

        private static readonly string[] DamageLabels = { "_damageText", "_thrustDamageText", "_bonusDamageText" };
        private static readonly string[] SpeedLabels = { "_speedText", "_thrustSpeedText" };
        private static readonly string[] MissileSpeedLabels = { "_missileSpeedText" };
        private static readonly string[] HitPointLabels = { "_hitPointsText" };
        private static readonly string[] StackLabels = { "_stackAmountText" };

        public static void Install(HarmonyHandle harmony)
        {
            if (_installed || harmony == null)
            {
                return;
            }

            _harmony = harmony;
            _installed = true;

            if (!TryInstallNow() && !_hooked)
            {
                _hooked = true;
                try
                {
                    AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
                }
                catch
                {
                    // ignore
                }
            }
        }

        private static void OnAssemblyLoad(object sender, AssemblyLoadEventArgs args)
        {
            try
            {
                if (args.LoadedAssembly != null
                    && string.Equals(args.LoadedAssembly.GetName().Name, UiAssembly, StringComparison.OrdinalIgnoreCase))
                {
                    TryInstallNow();
                }
            }
            catch
            {
                // ignore
            }
        }

        private static bool TryInstallNow()
        {
            try
            {
                Assembly asm = FindLoaded(UiAssembly);
                if (asm == null)
                {
                    return false;
                }

                Type type = asm.GetType(MenuVmType, false);
                if (type == null)
                {
                    Log.Warn("[ui] 找不到 ItemMenuVM，数值增量标注跳过");
                    return true;
                }

                MethodInfo postfix = typeof(ItemStatBonusPatch).GetMethod(
                    "Postfix", BindingFlags.Static | BindingFlags.NonPublic);
                if (postfix == null)
                {
                    return true;
                }

                int patched = 0;
                MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo method = methods[i];
                    if (method.Name != "RefreshItemTooltips")
                    {
                        continue;
                    }

                    string key = method.Module.ModuleVersionId + ":" + method.MetadataToken;
                    if (!Patched.Add(key))
                    {
                        continue;
                    }

                    if (_harmony.Patch(method, postfix: postfix))
                    {
                        patched++;
                    }
                }

                if (patched > 0)
                {
                    Log.Info("[ui] 物品数值增量标注已挂上（" + patched + " 个入口）");
                }
                else
                {
                    Log.Warn("[ui] ItemMenuVM 上没有 RefreshItemTooltips，数值增量标注跳过");
                }
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[ui] 安装数值增量补丁失败: " + e.Message);
                return true;
            }
        }

        private static void Postfix(object __instance)
        {
            try
            {
                if (__instance == null)
                {
                    return;
                }

                object targetItem = GetMember(__instance, "_targetItem");
                if (targetItem == null)
                {
                    return;
                }

                object rosterElement = GetMember(targetItem, "ItemRosterElement");
                object equipmentElement = GetMember(rosterElement, "EquipmentElement");
                if (equipmentElement == null)
                {
                    return;
                }

                ItemModifier modifier = GetMember(equipmentElement, "ItemModifier") as ItemModifier;
                if (modifier == null)
                {
                    return;
                }

                List<AffixDefinition> defs;
                RarityTier rarity;
                if (!AffixCatalog.TryIdentifyAll(modifier, out defs, out rarity))
                {
                    return;
                }

                object properties = GetMember(__instance, "TargetItemProperties");
                IEnumerable list = properties as IEnumerable;
                if (list == null)
                {
                    return;
                }

                List<object> lines = new List<object>();
                foreach (object line in list)
                {
                    if (line != null)
                    {
                        lines.Add(line);
                    }
                }
                if (lines.Count == 0)
                {
                    return;
                }

                // 护甲：ItemModifier.Armor 对头/身/腿/臂各加一次
                Mark(__instance, lines, ArmorLabels, modifier.Armor);
                Mark(__instance, lines, DamageLabels, modifier.Damage);
                Mark(__instance, lines, SpeedLabels, modifier.Speed);
                Mark(__instance, lines, MissileSpeedLabels, modifier.MissileSpeed);
                Mark(__instance, lines, HitPointLabels, modifier.HitPoints);
                Mark(__instance, lines, StackLabels, modifier.StackCount);
            }
            catch (Exception e)
            {
                Log.Debug("[ui] 数值增量标注失败: " + e.Message);
            }
        }

        /// <summary>把 delta 写到这些标签对应的那一行的 ModifierBonusText 上。</summary>
        private static void Mark(object menu, List<object> lines, string[] labelFields, int delta)
        {
            if (delta == 0)
            {
                return;
            }

            for (int i = 0; i < labelFields.Length; i++)
            {
                string label = LabelOf(menu, labelFields[i]);
                if (string.IsNullOrEmpty(label))
                {
                    continue;
                }

                for (int j = 0; j < lines.Count; j++)
                {
                    object line = lines[j];
                    string definition = GetMember(line, "DefinitionLabel") as string;
                    if (definition == null || Normalize(definition) != label)
                    {
                        continue;
                    }

                    SetProperty(line, "ModifierBonusText", "（" + (delta > 0 ? "+" : string.Empty) + delta + "）");
                    SetProperty(line, "IsModifierBeneficial", delta > 0);
                    SetProperty(line, "HasModifierBonus", true);
                }
            }
        }

        private static string LabelOf(object menu, string fieldName)
        {
            object textObject = GetMember(menu, fieldName);
            if (textObject == null)
            {
                return null;
            }

            string text;
            try
            {
                text = textObject.ToString();
            }
            catch
            {
                return null;
            }
            return string.IsNullOrEmpty(text) ? null : Normalize(text);
        }

        /// <summary>去掉标签末尾的冒号（中英文）和空白，方便对比。</summary>
        private static string Normalize(string text)
        {
            if (text == null)
            {
                return null;
            }
            return text.Trim().TrimEnd(':', '：', ' ').Trim();
        }

        private static void SetProperty(object instance, string name, object value)
        {
            try
            {
                PropertyInfo property = instance.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
                if (property != null && property.CanWrite)
                {
                    property.SetValue(instance, value, null);
                }
            }
            catch
            {
                // ignore
            }
        }

        private static object GetMember(object instance, string name)
        {
            if (instance == null)
            {
                return null;
            }

            try
            {
                Type type = instance.GetType();
                PropertyInfo property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (property != null)
                {
                    return property.GetValue(instance, null);
                }
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null)
                {
                    return field.GetValue(instance);
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        private static Assembly FindLoaded(string simpleName)
        {
            try
            {
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length; i++)
                {
                    Assembly a = all[i];
                    if (a != null && string.Equals(a.GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase))
                    {
                        return a;
                    }
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }
    }
}
