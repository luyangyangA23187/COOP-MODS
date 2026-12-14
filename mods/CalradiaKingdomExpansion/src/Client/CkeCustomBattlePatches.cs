using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace CalradiaKingdomExpansion
{
    /// <summary>
    /// 把罗多克与亚马逊接进自定义战斗（陆战 CustomBattle 与战帆海战 NavalCustomBattle）。
    /// 原版 Data.Factions / Characters / ShipHulls 与 Helper.GetDefaultTroopOfFormationForFaction 均写死枚举。
    /// </summary>
    internal static class CkeCustomBattlePatches
    {
        private const string LandDataType = "TaleWorlds.MountAndBlade.CustomBattle.CustomBattle.CustomBattleData";
        private const string LandHelperType = "TaleWorlds.MountAndBlade.CustomBattle.CustomBattle.CustomBattleHelper";
        private const string NavalDataType = "NavalDLC.CustomBattle.CustomBattle.NavalCustomBattleData";
        private const string NavalHelperType = "NavalDLC.CustomBattle.CustomBattle.NavalCustomBattleHelper";

        private static readonly string[] FactionIds = { "rhodok", "amazonian" };
        private static readonly string[] CommanderIds = { "commander_25", "amazonian_noble_1_1" };
        private static readonly string[] ShipHullIds = { "rhodok_heavy_ship" };

        private static readonly HashSet<string> Patched = new HashSet<string>();
        private static HarmonyHandle _harmony;
        private static bool _hookedAssemblyLoad;

        public static void TryInstall()
        {
            if (Env.IsServer)
            {
                return;
            }

            if (_harmony == null)
            {
                _harmony = HarmonyHost.Create("com.calradiaKingdomExpansion.custombattle");
                if (_harmony == null)
                {
                    return;
                }
            }

            TryPatchPair(LandDataType, LandHelperType, "land");
            TryPatchPair(NavalDataType, NavalHelperType, "naval");

            if (!_hookedAssemblyLoad && Patched.Count < 4)
            {
                _hookedAssemblyLoad = true;
                AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
            }
        }

        private static void OnAssemblyLoad(object sender, AssemblyLoadEventArgs args)
        {
            try
            {
                string name = args.LoadedAssembly?.GetName().Name ?? string.Empty;
                if (name.IndexOf("CustomBattle", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return;
                }

                TryPatchPair(LandDataType, LandHelperType, "land:" + name);
                TryPatchPair(NavalDataType, NavalHelperType, "naval:" + name);
            }
            catch (Exception e)
            {
                Log.Warn("[cb] AssemblyLoad 挂载失败：" + e.Message);
            }
        }

        private static void TryPatchPair(string dataTypeName, string helperTypeName, string tag)
        {
            Type dataType = FindType(dataTypeName);
            if (dataType != null && Patched.Add(dataTypeName))
            {
                PatchGetter(dataType, "Factions", nameof(AppendFactions), tag);
                PatchGetter(dataType, "Characters", nameof(AppendCommanders), tag);
                if (dataTypeName == NavalDataType)
                {
                    PatchGetter(dataType, "ShipHulls", nameof(AppendShips), tag);
                }
            }

            Type helperType = FindType(helperTypeName);
            if (helperType != null && Patched.Add(helperTypeName))
            {
                MethodInfo method = helperType.GetMethod(
                    "GetDefaultTroopOfFormationForFaction",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[] { typeof(BasicCultureObject), typeof(FormationClass) },
                    null);
                MethodInfo postfix = typeof(CkeCustomBattlePatches).GetMethod(
                    nameof(SelectDefaultTroop), BindingFlags.Static | BindingFlags.NonPublic);
                if (method != null && postfix != null && _harmony.Patch(method, null, postfix))
                {
                    Log.Info("[cb] 已挂载默认兵种补丁 (" + tag + ")");
                }
            }
        }

        private static void PatchGetter(Type type, string propName, string postfixName, string tag)
        {
            MethodInfo getter = type.GetProperty(propName, BindingFlags.Public | BindingFlags.Static)?.GetGetMethod(true);
            MethodInfo postfix = typeof(CkeCustomBattlePatches).GetMethod(postfixName, BindingFlags.Static | BindingFlags.NonPublic);
            if (getter != null && postfix != null && _harmony.Patch(getter, null, postfix))
            {
                Log.Info("[cb] 已挂载 " + type.Name + "." + propName + " (" + tag + ")");
            }
        }

        private static Type FindType(string fullName)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                try
                {
                    Type t = assemblies[i].GetType(fullName, false);
                    if (t != null)
                    {
                        return t;
                    }
                }
                catch
                {
                    // ignore
                }
            }

            return null;
        }

        private static void AppendFactions(ref IEnumerable<BasicCultureObject> __result)
        {
            MBObjectManager mgr = MBObjectManager.Instance;
            if (mgr == null || __result == null)
            {
                return;
            }

            List<BasicCultureObject> extras = new List<BasicCultureObject>();
            for (int i = 0; i < FactionIds.Length; i++)
            {
                BasicCultureObject culture = mgr.GetObject<BasicCultureObject>(FactionIds[i]);
                if (culture != null)
                {
                    extras.Add(culture);
                }
            }

            if (extras.Count > 0)
            {
                __result = __result.Concat(extras);
            }
        }

        private static void AppendCommanders(ref IEnumerable<BasicCharacterObject> __result)
        {
            MBObjectManager mgr = MBObjectManager.Instance;
            if (mgr == null || __result == null)
            {
                return;
            }

            List<BasicCharacterObject> extras = new List<BasicCharacterObject>();
            for (int i = 0; i < CommanderIds.Length; i++)
            {
                BasicCharacterObject commander = mgr.GetObject<BasicCharacterObject>(CommanderIds[i]);
                if (commander != null && commander.FirstBattleEquipment != null)
                {
                    extras.Add(commander);
                }
            }

            if (extras.Count > 0)
            {
                __result = __result.Concat(extras);
            }
        }

        private static void AppendShips(ref IEnumerable<ShipHull> __result)
        {
            MBObjectManager mgr = MBObjectManager.Instance;
            if (mgr == null || __result == null)
            {
                return;
            }

            List<ShipHull> extras = new List<ShipHull>();
            for (int i = 0; i < ShipHullIds.Length; i++)
            {
                ShipHull hull = mgr.GetObject<ShipHull>(ShipHullIds[i]);
                if (hull != null)
                {
                    extras.Add(hull);
                }
            }

            if (extras.Count > 0)
            {
                __result = __result.Concat(extras);
            }
        }

        private static void SelectDefaultTroop(BasicCultureObject culture, FormationClass formation,
            ref BasicCharacterObject __result)
        {
            if (culture == null || __result != null)
            {
                return;
            }

            string id = ResolveDefaultTroopId(culture.StringId, (int)formation);
            if (string.IsNullOrEmpty(id))
            {
                return;
            }

            BasicCharacterObject troop = MBObjectManager.Instance?.GetObject<BasicCharacterObject>(id);
            if (troop != null && troop.Culture == culture && troop.IsSoldier && !troop.IsObsolete)
            {
                __result = troop;
            }
        }

        private static string ResolveDefaultTroopId(string cultureId, int formation)
        {
            if (cultureId == "rhodok")
            {
                // 罗多克无骑兵线；编组 2（骑兵）原版不自动重分配，用重步兜底防止滑条非零时传空。
                switch (formation)
                {
                    case 0: return "rhodok_veteran_spearman";
                    case 1: return "rhodok_crossbowman";
                    case 2: return "rhodok_knight";
                    default: return null;
                }
            }

            if (cultureId == "amazonian")
            {
                switch (formation)
                {
                    case 0: return "amazonian_veteran_servant_infantry";
                    case 1: return "amazonian_bowwoman";
                    case 2: return "amazonian_veteran_servant_horseman";
                    case 3: return "amazonian_horsearcher_trained";
                    default: return null;
                }
            }

            return null;
        }
    }
}
