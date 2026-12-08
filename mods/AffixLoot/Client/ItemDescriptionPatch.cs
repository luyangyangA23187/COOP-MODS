using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using TaleWorlds.Core;
using CoopBridge;

namespace AffixLoot.Client
{
    /// <summary>专用服务器不加载 CampaignSystem.ViewModelCollection，Install 等不到程序集时必须静默跳过。</summary>
    internal static class ItemDescriptionPatch
    {
        private const string UiAssembly = "TaleWorlds.CampaignSystem.ViewModelCollection";
        private const string SpItemVmType = "TaleWorlds.CampaignSystem.ViewModelCollection.Inventory.SPItemVM";

        private static bool _installed;
        private static bool _hooked;
        private static HarmonyHandle _harmony;
        private static readonly HashSet<string> Patched = new HashSet<string>();

        public static void Install(HarmonyHandle harmony)
        {
            if (_installed || harmony == null)
            {
                return;
            }

            _harmony = harmony;
            _installed = true;

            if (!TryInstallNow())
            {
                if (!_hooked)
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

                Type type = asm.GetType(SpItemVmType, false);
                if (type == null)
                {
                    Log.Warn("[ui] 找不到 SPItemVM（游戏版本变了？），tooltip 词缀信息跳过");
                    return false;
                }

                MethodInfo postfix = typeof(ItemDescriptionPatch).GetMethod(
                    "Postfix", BindingFlags.Static | BindingFlags.NonPublic);

                int patched = 0;
                foreach (MethodInfo method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (method.Name != "RefreshValues" && method.Name != "RefreshWith")
                    {
                        continue;
                    }
                    if (PatchMethod(method, postfix))
                    {
                        patched++;
                    }
                }

                foreach (ConstructorInfo ctor in type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (PatchMethod(ctor, postfix))
                    {
                        patched++;
                    }
                }

                if (patched > 0)
                {
                    Log.Info("[ui] 物品 tooltip 词缀信息已挂上（" + patched + " 个入口）");
                    return true;
                }

                Log.Warn("[ui] SPItemVM 上没有可挂的入口，tooltip 词缀信息跳过");
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[ui] 安装 tooltip 补丁失败: " + e.Message);
                return true;
            }
        }

        private static bool PatchMethod(MethodBase method, MethodInfo postfix)
        {
            if (method == null || postfix == null)
            {
                return false;
            }

            string key = method.Module.ModuleVersionId + ":" + method.MetadataToken;
            if (!Patched.Add(key))
            {
                return false;
            }

            // HarmonyHandle.Patch 第一个参数就是 MethodBase，构造函数也能直接挂。
            if (_harmony.Patch(method, postfix: postfix))
            {
                return true;
            }

            Log.Debug("[ui] 挂 " + (method is ConstructorInfo ? "构造函数" : "方法") + " 失败: " + method.Name);
            return false;
        }

        private static void Postfix(object __instance)
        {
            try
            {
                if (__instance == null)
                {
                    return;
                }

                ItemModifier modifier = ReadModifier(__instance);
                if (modifier == null)
                {
                    return;
                }

                AffixDefinition affix;
                RarityTier rarity;
                if (!AffixCatalog.TryIdentify(modifier, out affix, out rarity) || affix == null)
                {
                    return;
                }


                StringBuilder sb = new StringBuilder();
                string current = ReadDescription(__instance);
                sb.Append(current);

                List<AffixDefinition> defs;
                RarityTier comboRarity;
                if (!AffixCatalog.TryIdentifyAll(modifier, out defs, out comboRarity) || defs == null || defs.Count == 0)
                {
                    return;
                }
                if (comboRarity != null)
                {
                    rarity = comboRarity;
                }

                StringBuilder names = new StringBuilder();
                for (int i = 0; i < defs.Count; i++)
                {
                    if (i > 0) { names.Append('·'); }
                    names.Append(defs[i].Name);
                }

                string rarityName = rarity == null ? "词缀" : rarity.Name;
                sb.Append(Environment.NewLine);
                sb.Append("[").Append(rarityName).Append("] ").Append(names);

                // 战役数值必须先累加再取整，避免同字段分别四舍五入并重复成行。
                CampaignBonus campaign = new CampaignBonus();
                for (int i = 0; i < defs.Count; i++)
                {
                    campaign.Add(defs[i].BonusAt(rarity));
                }
                List<string> campaignLines = new List<string>();
                campaign.AppendLines(campaignLines);
                if (campaignLines.Count > 0)
                {
                    for (int i = 0; i < campaignLines.Count; i++)
                    {
                        sb.Append(Environment.NewLine).Append("  ").Append(campaignLines[i]);
                    }
                }

                WriteDescription(__instance, sb.ToString());
            }
            catch (Exception e)
            {
                Log.Debug("[ui] tooltip 补词缀失败: " + e.Message);
            }
        }

        private static ItemModifier ReadModifier(object vm)
        {
            object rosterElement = GetMember(vm, "ItemRosterElement");
            if (rosterElement == null)
            {
                return null;
            }
            object equipmentElement = GetMember(rosterElement, "EquipmentElement");
            if (equipmentElement == null)
            {
                return null;
            }
            return GetMember(equipmentElement, "ItemModifier") as ItemModifier;
        }

        private static string ReadDescription(object vm)
        {
            object value = GetMember(vm, "ItemDescription");
            return value as string ?? string.Empty;
        }

        private static void WriteDescription(object vm, string text)
        {
            try
            {
                PropertyInfo property = vm.GetType().GetProperty("ItemDescription", BindingFlags.Instance | BindingFlags.Public);
                if (property == null)
                {
                    return;
                }
                MethodInfo setter = property.GetSetMethod(true);
                if (setter == null)
                {
                    return;
                }
                setter.Invoke(vm, new object[] { text });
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
