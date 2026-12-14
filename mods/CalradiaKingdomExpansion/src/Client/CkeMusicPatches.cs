using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterCreationContent;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CalradiaKingdomExpansion
{
    /// <summary>
    /// 接通 Music\soundtrack.xml 中的 PSai 主题（前缀 2048：20481-20486 罗多克，20487 亚马逊）。
    /// PsaiCore / NavalDLC.View / ViewModelCollection 全走反射，保证双端共享 DLL 不引用仅客户端程序集。
    /// </summary>
    internal static class CkeMusicPatches
    {
        private const int ModulePrefix = 2048;
        private const int RhodokCampaignTheme = 20481;
        private const int RhodokVictoryTheme = 20482;
        private const int RhodokCharCreationTheme = 20483;
        private const int RhodokLandBattleTheme = 20484;
        private const int RhodokNavalBattleTheme = 20485;
        private const int RhodokSiegeTheme = 20486;
        private const int AmazonianCampaignTheme = 20487;

        private static readonly Random Rng = new Random();
        private static readonly HashSet<int> AvailableThemes = new HashSet<int>();

        private static bool _soundtrackScanned;
        private static bool _corePatched;
        private static bool _navalPatched;
        private static bool _charCreationPatched;
        private static bool _charThemePlaying;

        private static object _rolledMissionKey;
        private static bool _rolledResult;

        private static HarmonyHandle _harmony;
        private static Type _navalEnumType;
        private static PropertyInfo _psaiInstanceProp;
        private static MethodInfo _psaiMenuEnter;
        private static MethodInfo _psaiMenuLeave;

        public static void TryInstall()
        {
            if (Env.IsServer)
            {
                return;
            }

            ScanSoundtrackOnce();
            if (AvailableThemes.Count == 0)
            {
                return;
            }

            if (_corePatched && _navalPatched && _charCreationPatched)
            {
                return;
            }

            if (_harmony == null)
            {
                _harmony = HarmonyHost.Create("com.calradiaKingdomExpansion.music");
                if (_harmony == null)
                {
                    return;
                }
            }

            if (!_corePatched)
            {
                int ok = 0;
                ok += PatchCore("GetCampaignMusicTheme", nameof(CampaignMusicPostfix)) ? 1 : 0;
                ok += PatchCore("GetBattleEndTheme", nameof(BattleEndPostfix)) ? 1 : 0;
                ok += PatchCore("GetBattleTheme", nameof(BattleThemePostfix)) ? 1 : 0;
                ok += PatchCore("GetSiegeTheme", nameof(SiegeThemePostfix)) ? 1 : 0;
                _corePatched = ok > 0;
                if (_corePatched)
                {
                    Log.Info("[music] MBMusicManager 补丁已安装：" + ok + "/4，可用主题 " + AvailableThemes.Count + " 个");
                }
            }

            if (!_navalPatched)
            {
                Type navalType = CoopReflect.FindType("NavalDLC.View.MusicNavalBattleMissionView", "NavalDLC.View");
                if (navalType != null)
                {
                    _navalEnumType = navalType.GetNestedType("NavalBattleThemes", BindingFlags.Public | BindingFlags.NonPublic);
                    MethodInfo target = navalType.GetMethod("GetNavalBattleTheme", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    MethodInfo postfix = typeof(CkeMusicPatches).GetMethod(nameof(NavalBattleThemePostfix), BindingFlags.Static | BindingFlags.NonPublic);
                    if (_navalEnumType != null && target != null && postfix != null && _harmony.Patch(target, null, postfix))
                    {
                        _navalPatched = true;
                        Log.Info("[music] 海战音乐补丁已安装");
                    }
                }
            }

            if (!_charCreationPatched)
            {
                Type vmType = CoopReflect.FindType(
                    "TaleWorlds.CampaignSystem.ViewModelCollection.CharacterCreation.CharacterCreationCultureStageVM",
                    "TaleWorlds.CampaignSystem.ViewModelCollection");
                if (vmType != null)
                {
                    MethodInfo target = vmType.GetMethod("OnCultureSelection", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    MethodInfo postfix = typeof(CkeMusicPatches).GetMethod(nameof(CultureSelectedPostfix), BindingFlags.Static | BindingFlags.NonPublic);
                    if (target != null && postfix != null && _harmony.Patch(target, null, postfix))
                    {
                        _charCreationPatched = true;
                        Log.Info("[music] 创角文化音乐补丁已安装");
                    }
                }
            }
        }

        public static void Tick()
        {
            if (_charThemePlaying && !(GameStateManager.Current?.ActiveState is CharacterCreationState))
            {
                StopCharCreationTheme();
            }
        }

        public static void StopCharCreationTheme()
        {
            if (!_charThemePlaying)
            {
                return;
            }

            _charThemePlaying = false;
            InvokePsaiMenuLeave();
        }

        private static bool PatchCore(string targetName, string postfixName)
        {
            MethodInfo target = typeof(MBMusicManager).GetMethod(targetName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo postfix = typeof(CkeMusicPatches).GetMethod(postfixName, BindingFlags.Static | BindingFlags.NonPublic);
            if (target == null || postfix == null)
            {
                return false;
            }

            return _harmony.Patch(target, null, postfix);
        }

        private static void ScanSoundtrackOnce()
        {
            if (_soundtrackScanned)
            {
                return;
            }

            _soundtrackScanned = true;
            try
            {
                string path = Path.Combine(Paths.ModuleRoot, "Music", "soundtrack.xml");
                if (!File.Exists(path))
                {
                    Log.Warn("[music] 未找到 " + path);
                    return;
                }

                XmlDocument doc = new XmlDocument();
                doc.Load(path);
                XmlNodeList themes = doc.SelectNodes("/PsaiProject/Themes/Theme");
                if (themes == null)
                {
                    return;
                }

                for (int i = 0; i < themes.Count; i++)
                {
                    XmlNode idNode = themes[i].SelectSingleNode("Id");
                    int localId;
                    if (idNode != null
                        && int.TryParse(idNode.InnerText.Trim(), out localId)
                        && themes[i].SelectSingleNode("Groups/Group/Segments/Segment") != null)
                    {
                        // Bannerlord PSai 引擎用字符串拼接 ModuleIdPrefix + localId 形成全局主题 ID。
                        int globalId;
                        if (int.TryParse(ModulePrefix.ToString() + localId.ToString(), out globalId))
                        {
                            AvailableThemes.Add(globalId);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("[music] 读取 soundtrack.xml 失败：" + e.Message);
            }
        }

        private static bool HasTheme(int globalId)
        {
            ScanSoundtrackOnce();
            return AvailableThemes.Contains(globalId);
        }

        private static bool IsRhodokContext(BasicCultureObject missionCulture)
        {
            if (missionCulture != null && missionCulture.StringId == "rhodok")
            {
                return true;
            }

            try
            {
                if (Campaign.Current != null && Hero.MainHero != null && Hero.MainHero.Culture != null)
                {
                    return Hero.MainHero.Culture.StringId == "rhodok";
                }
            }
            catch
            {
                // ignore
            }

            return false;
        }

        private static bool RollMission(double chance)
        {
            object current = Mission.Current;
            if (!ReferenceEquals(current, _rolledMissionKey))
            {
                _rolledMissionKey = current;
                _rolledResult = Rng.NextDouble() < chance;
            }

            return _rolledResult;
        }

        private static void CampaignMusicPostfix(BasicCultureObject culture, bool isDark, bool isWarMode, bool isAtSea,
            ref MusicTheme __result)
        {
            if (isAtSea || culture == null)
            {
                return;
            }

            if (culture.StringId == "rhodok" && HasTheme(RhodokCampaignTheme))
            {
                __result = (MusicTheme)RhodokCampaignTheme;
            }
            else if (culture.StringId == "amazonian" && HasTheme(AmazonianCampaignTheme))
            {
                __result = (MusicTheme)AmazonianCampaignTheme;
            }
        }

        private static void BattleEndPostfix(BasicCultureObject culture, bool isVictory, ref MusicTheme __result)
        {
            if (isVictory && IsRhodokContext(culture) && HasTheme(RhodokVictoryTheme))
            {
                __result = (MusicTheme)RhodokVictoryTheme;
            }
        }

        private static void BattleThemePostfix(BasicCultureObject culture, ref MusicTheme __result, ref bool isPaganBattle)
        {
            if (HasTheme(RhodokLandBattleTheme) && IsRhodokContext(culture) && RollMission(2.0 / 3.0))
            {
                __result = (MusicTheme)RhodokLandBattleTheme;
                isPaganBattle = false;
            }
        }

        private static void SiegeThemePostfix(BasicCultureObject culture, ref MusicTheme __result)
        {
            if (HasTheme(RhodokSiegeTheme) && IsRhodokContext(culture))
            {
                __result = (MusicTheme)RhodokSiegeTheme;
            }
        }

        private static void NavalBattleThemePostfix(BasicCultureObject culture, ref object __result)
        {
            if (_navalEnumType == null || !HasTheme(RhodokNavalBattleTheme))
            {
                return;
            }

            if (IsRhodokContext(culture) && RollMission(2.0 / 3.0))
            {
                __result = Enum.ToObject(_navalEnumType, RhodokNavalBattleTheme);
            }
        }

        private static void CultureSelectedPostfix(object selectedCulture)
        {
            try
            {
                string id = null;
                if (selectedCulture != null)
                {
                    object cultureObj = selectedCulture.GetType().GetProperty("Culture", BindingFlags.Public | BindingFlags.Instance)
                        ?.GetValue(selectedCulture, null);
                    BasicCultureObject bc = cultureObj as BasicCultureObject;
                    if (bc != null)
                    {
                        id = bc.StringId;
                    }
                }

                if (id == "rhodok" && HasTheme(RhodokCharCreationTheme))
                {
                    if (!_charThemePlaying)
                    {
                        InvokePsaiMenuLeave();
                        InvokePsaiMenuEnter(RhodokCharCreationTheme, 0.5f);
                        _charThemePlaying = true;
                    }
                }
                else
                {
                    StopCharCreationTheme();
                }
            }
            catch
            {
                // ignore
            }
        }

        private static bool EnsurePsai()
        {
            if (_psaiInstanceProp != null)
            {
                return true;
            }

            Type psaiType = CoopReflect.FindType("psai.net.PsaiCore", "TaleWorlds.PSAI");
            if (psaiType == null)
            {
                return false;
            }

            _psaiInstanceProp = psaiType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            _psaiMenuEnter = psaiType.GetMethod("MenuModeEnter", new[] { typeof(int), typeof(float) });
            _psaiMenuLeave = psaiType.GetMethod("MenuModeLeave", Type.EmptyTypes);
            return _psaiInstanceProp != null && _psaiMenuEnter != null && _psaiMenuLeave != null;
        }

        private static void InvokePsaiMenuEnter(int themeId, float intensity)
        {
            try
            {
                if (!EnsurePsai())
                {
                    return;
                }

                object instance = _psaiInstanceProp.GetValue(null, null);
                if (instance != null)
                {
                    _psaiMenuEnter.Invoke(instance, new object[] { themeId, intensity });
                }
            }
            catch
            {
                // ignore
            }
        }

        private static void InvokePsaiMenuLeave()
        {
            try
            {
                if (!EnsurePsai())
                {
                    return;
                }

                object instance = _psaiInstanceProp.GetValue(null, null);
                if (instance != null)
                {
                    _psaiMenuLeave.Invoke(instance, null);
                }
            }
            catch
            {
                // ignore
            }
        }
    }
}
