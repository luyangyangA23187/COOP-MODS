using System;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CharacterCreationContent;
using TaleWorlds.Core;

namespace CalradiaKingdomExpansion
{
    /// <summary>
    /// 创角阶段安全防护：
    /// 1. 原版 GetYouth/Adult/AgeSelection 直接解引用 DefaultEquipment[Horse/HorseHarness].Item，缺马或马具必 NRE；
    /// 2. 非人角色生成（马匹预览）在物品 id 缺失时跳过，防止空引用传进引擎场景。
    /// </summary>
    internal static class CkeCharacterCreationGuards
    {
        private static readonly string[] TargetCultures = { "rhodok", "amazonian" };
        private static bool _installed;
        private static HarmonyHandle _harmony;

        public static void TryInstall()
        {
            if (_installed || Env.IsServer)
            {
                return;
            }

            if (_harmony == null)
            {
                _harmony = HarmonyHost.Create("com.calradiaKingdomExpansion.charcreation.guards");
                if (_harmony == null)
                {
                    return;
                }
            }

            int ok = 0;
            ok += PatchArgsMethod("GetYouthMenuNarrativeMenuCharacterArgs", nameof(YouthPrefix)) ? 1 : 0;
            ok += PatchArgsMethod("GetAdultMenuNarrativeMenuCharacterArgs", nameof(AdultPrefix)) ? 1 : 0;
            ok += PatchArgsMethod("GetAgeSelectionMenuNarrativeMenuCharacterArgs", nameof(AgeSelectionPrefix)) ? 1 : 0;
            ok += PatchSpawnNonHuman() ? 1 : 0;

            _installed = true;
            Log.Info("[cc] 创角安全补丁已安装：" + ok + "/4");
        }

        private static bool PatchArgsMethod(string targetName, string prefixName)
        {
            MethodInfo target = typeof(CharacterCreationCampaignBehavior).GetMethod(
                targetName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo prefix = typeof(CkeCharacterCreationGuards).GetMethod(
                prefixName, BindingFlags.Static | BindingFlags.NonPublic);
            if (target == null || prefix == null)
            {
                Log.Warn("[cc] 未找到创角补丁目标 " + targetName);
                return false;
            }

            return _harmony.Patch(target, prefix);
        }

        private static bool PatchSpawnNonHuman()
        {
            Type viewType = CoopReflect.FindType(
                "SandBox.GauntletUI.CharacterCreation.CharacterCreationNarrativeStageView", "SandBox.GauntletUI");
            if (viewType == null)
            {
                return false;
            }

            MethodInfo target = viewType.GetMethod(
                "SpawnNonHumanNarrativeMenuCharacter", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo prefix = typeof(CkeCharacterCreationGuards).GetMethod(
                nameof(SpawnNonHumanPrefix), BindingFlags.Static | BindingFlags.NonPublic);
            if (target == null || prefix == null)
            {
                return false;
            }

            return _harmony.Patch(target, prefix);
        }

        private static bool IsOurCulture(CultureObject culture)
        {
            if (culture == null)
            {
                return false;
            }

            for (int i = 0; i < TargetCultures.Length; i++)
            {
                if (culture.StringId == TargetCultures[i])
                {
                    return true;
                }
            }

            return false;
        }

        private static bool YouthPrefix(CultureObject culture, CharacterCreationManager characterCreationManager,
            ref List<NarrativeMenuCharacterArgs> __result)
        {
            if (!IsOurCulture(culture))
            {
                return true;
            }

            __result = BuildPlayerArgs(characterCreationManager, culture.StringId, "player_youth_character", 17, "act_inventory_idle_start");
            return false;
        }

        private static bool AdultPrefix(CultureObject culture, CharacterCreationManager characterCreationManager,
            ref List<NarrativeMenuCharacterArgs> __result)
        {
            if (!IsOurCulture(culture))
            {
                return true;
            }

            __result = BuildPlayerArgs(characterCreationManager, culture.StringId, "player_adulthood_character", 20, "act_horse_stand_1");
            return false;
        }

        private static bool AgeSelectionPrefix(CultureObject culture, CharacterCreationManager characterCreationManager,
            ref List<NarrativeMenuCharacterArgs> __result)
        {
            if (!IsOurCulture(culture))
            {
                return true;
            }

            __result = BuildPlayerArgs(characterCreationManager, culture.StringId, "player_age_selection_character",
                characterCreationManager.CharacterCreationContent.StartingAge, "act_horse_stand_1");
            return false;
        }

        private static List<NarrativeMenuCharacterArgs> BuildPlayerArgs(CharacterCreationManager cm,
            string cultureId, string charId, int age, string horseAnim)
        {
            CharacterCreationContent content = cm.CharacterCreationContent;
            string titleType = content.SelectedTitleType;
            string equipKey = CkeCharacterCreationBehavior.ResolveEquipmentKey(cultureId, titleType);
            string gender = Hero.MainHero.IsFemale ? "f" : "m";
            string rosterId = "player_char_creation_" + cultureId + "_" + equipKey + "_" + gender;

            MBEquipmentRoster roster = Game.Current.ObjectManager.GetObject<MBEquipmentRoster>(rosterId);
            if (roster == null)
            {
                string fallbackKey = cultureId == "rhodok" ? "guard" : "1";
                rosterId = "player_char_creation_" + cultureId + "_" + fallbackKey + "_" + gender;
                roster = Game.Current.ObjectManager.GetObject<MBEquipmentRoster>(rosterId);
            }

            List<NarrativeMenuCharacterArgs> list = new List<NarrativeMenuCharacterArgs>
            {
                new NarrativeMenuCharacterArgs(charId, age, rosterId, "act_childhood_schooled",
                    "spawnpoint_player_1", "", "", null, true, CharacterObject.PlayerCharacter.IsFemale),
            };

            if (roster != null && roster.DefaultEquipment != null)
            {
                EquipmentElement horse = roster.DefaultEquipment[EquipmentIndex.ArmorItemEndSlot];
                if (!horse.IsEmpty && horse.Item != null && !string.IsNullOrEmpty(horse.Item.StringId))
                {
                    EquipmentElement harness = roster.DefaultEquipment[EquipmentIndex.HorseHarness];
                    string harnessId = !harness.IsEmpty && harness.Item != null && !string.IsNullOrEmpty(harness.Item.StringId)
                        ? harness.Item.StringId
                        : "";
                    list.Add(new NarrativeMenuCharacterArgs("narrative_character_horse", -1, "", horseAnim,
                        "spawnpoint_mount_1", horse.Item.StringId, harnessId,
                        MountCreationKey.GetRandomMountKey(horse.Item, CharacterObject.PlayerCharacter.GetMountKeySeed()),
                        false, false));
                }
            }

            return list;
        }

        private static bool SpawnNonHumanPrefix(NarrativeMenuCharacter character)
        {
            try
            {
                if (character == null || string.IsNullOrEmpty(character.Item1Id))
                {
                    return false;
                }

                ItemObject horse = Game.Current.ObjectManager.GetObject<ItemObject>(character.Item1Id);
                return horse != null && horse.HorseComponent != null && horse.HorseComponent.Monster != null;
            }
            catch
            {
                return false;
            }
        }
    }
}
