using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CalradiaKingdomExpansion
{
    /// <summary>
    /// 罗多克基础运行补丁：
    /// 1. 投石索归类为投掷武器（避免原版把纯投石索当成远程常驻武器卡 AI）；
    /// 2. 客户端大地图对话气氛 conv_rhodok_* 回落到 conv_vlandia_*（无自定义对话场景）。
    /// </summary>
    internal static class CkeRhodokPatches
    {
        private static bool _slingPatched;
        private static bool _atmoPatched;
        private static HarmonyHandle _harmony;

        public static void TryInstall()
        {
            if (_slingPatched && (Env.IsServer || _atmoPatched))
            {
                return;
            }

            if (_harmony == null)
            {
                _harmony = HarmonyHost.Create("com.calradiaKingdomExpansion.rhodok");
                if (_harmony == null)
                {
                    return;
                }
            }

            if (!_slingPatched)
            {
                MethodInfo gather = typeof(MissionEquipment).GetMethod("GatherInformation", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo slingPost = typeof(CkeRhodokPatches).GetMethod(nameof(ReclassifySlingAsThrown), BindingFlags.Static | BindingFlags.NonPublic);
                if (gather != null && slingPost != null && _harmony.Patch(gather, null, slingPost))
                {
                    _slingPatched = true;
                    Log.Info("[rhodok] 投石索归类补丁已安装");
                }
            }

            if (!Env.IsServer && !_atmoPatched)
            {
                Type convType = CoopReflect.FindType("SandBox.View.Map.DefaultMapConversationDataProvider", "SandBox.View");
                if (convType != null)
                {
                    MethodInfo atmo = FindAtmosphereMethod(convType);
                    MethodInfo atmoPost = typeof(CkeRhodokPatches).GetMethod(nameof(RemapRhodokAtmosphere), BindingFlags.Static | BindingFlags.NonPublic);
                    if (atmo != null && atmoPost != null && _harmony.Patch(atmo, null, atmoPost))
                    {
                        _atmoPatched = true;
                        Log.Info("[rhodok] 对话气氛回落补丁已安装");
                    }
                }
            }
        }

        private static MethodInfo FindAtmosphereMethod(Type type)
        {
            MethodInfo[] methods = type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name.EndsWith("GetAtmosphereNameFromData", StringComparison.Ordinal)
                    && methods[i].ReturnType == typeof(string))
                {
                    return methods[i];
                }
            }

            return null;
        }

        private static void RemapRhodokAtmosphere(ref string __result)
        {
            if (!string.IsNullOrEmpty(__result) && __result.StartsWith("conv_rhodok_", StringComparison.OrdinalIgnoreCase))
            {
                __result = "conv_vlandia_" + __result.Substring("conv_rhodok_".Length);
            }
        }

        private static void ReclassifySlingAsThrown(MissionEquipment __instance,
            ref bool containsNonConsumableRangedWeaponWithAmmo, ref bool containsThrownWeapon)
        {
            if (!containsNonConsumableRangedWeaponWithAmmo)
            {
                return;
            }

            bool hasSling = false;
            for (EquipmentIndex idx = EquipmentIndex.WeaponItemBeginSlot; idx < EquipmentIndex.NumAllWeaponSlots; idx++)
            {
                MissionWeapon w = __instance[idx];
                if (w.IsEmpty || w.CurrentUsageItem == null)
                {
                    continue;
                }

                WeaponClass cls = w.CurrentUsageItem.WeaponClass;
                if (cls == WeaponClass.Bow || cls == WeaponClass.Crossbow)
                {
                    return;
                }

                if (cls == WeaponClass.Sling)
                {
                    hasSling = true;
                }
            }

            if (hasSling)
            {
                containsNonConsumableRangedWeaponWithAmmo = false;
                containsThrownWeapon = true;
            }
        }
    }
}
