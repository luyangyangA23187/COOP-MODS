#if NET6_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;

namespace CoopFamily
{
    /// <summary>
    /// 一次性验证：在这台专用服务器上，Harmony 到底能不能用。
    ///
    /// 验证三件事：
    ///   1) 能不能拿到 Harmony 实例（依赖重定向是否生效）
    ///   2) 补丁能不能真的挂上（IL 生成是否还会崩）
    ///   3) 能不能 hook 到 Coop 自己的内部方法（RomanceAuthority.TryValidatePair）
    /// </summary>
    internal static class HarmonyProbe
    {
        /// <summary>M3 用：置 true 后，Coop 的"双方必须未婚"校验会被放行。</summary>
        public static bool AllowMarriedPair;

        private static bool _clanHit;
        private static bool _spouseHit;
        private static bool _romanceHit;
        private static bool _romanceMarriageHit;
        private static int _clanCalls;
        private static Harmony _harmony;
        private static bool _lateDone;

        /// <summary>专门用来验证"prefix 能替换返回值"的靶子。</summary>
        private static int ProbeValue
        {
            get { return 1; }
        }

        public static void Install()
        {
            Assembly harmonyAssembly = typeof(Harmony).Assembly;
            Log.Info("[harmony] 0Harmony: " + harmonyAssembly.FullName
                + " | " + HarmonyBridge.SafeLocation(harmonyAssembly));

            Harmony harmony;
            try
            {
                harmony = new Harmony("CoopFamily.probe");
            }
            catch (Exception e)
            {
                Log.Error("[harmony] new Harmony() failed", e);
                return;
            }

            _harmony = harmony;
            Log.Info("[harmony] instance created: " + harmony.Id);

            TryPatch(harmony, typeof(Hero), "get_Clan", nameof(ClanPrefix), null);
            TryPatch(harmony, typeof(Hero), "get_Spouse", nameof(SpousePrefix), null);

            // 返回值替换能力验证（打在自己的静态属性上，零风险）
            TryPatch(harmony, typeof(HarmonyProbe), "get_ProbeValue", nameof(ProbeValuePrefix), null);
            Log.Info("[harmony] result-override test: before=" + ProbeValue + " (expect 1, patched prefix returns 42)");
            Log.Info("[harmony] result-override test: after=" + ProbeValue + " (expect 42 if __result override works)");

            ReportPatchedCount(harmony);
        }

        /// <summary>
        /// 第二次尝试：Coop 的 GameInterface 程序集要等 Coop 自己的 SubModule 跑起来才加载，
        /// 所以 OnSubModuleLoad 时找不到 RomanceAuthority，得在战役初始化完成后再补。
        /// </summary>
        public static void InstallLate()
        {
            if (_harmony == null || _lateDone)
            {
                return;
            }
            _lateDone = true;

            Assembly gameInterface = HarmonyBridge.FindLoaded("GameInterface");
            if (gameInterface == null)
            {
                Log.Info("[harmony] late: GameInterface assembly STILL not loaded");
                return;
            }

            Log.Info("[harmony] late: GameInterface loaded from " + HarmonyBridge.SafeLocation(gameInterface));

            Type romanceAuthority = null;
            try
            {
                romanceAuthority = gameInterface.GetType(
                    "GameInterface.Services.Heroes.RomanceFlow.RomanceAuthority", false);
            }
            catch (Exception e)
            {
                Log.Error("[harmony] late: GetType failed", e);
            }

            if (romanceAuthority == null)
            {
                Log.Info("[harmony] late: RomanceAuthority type NOT FOUND");
            }
            else
            {
                Log.Info("[harmony] late: found type " + romanceAuthority.FullName
                    + " | public=" + romanceAuthority.IsPublic + " | internal=" + romanceAuthority.IsNotPublic);

                MethodInfo validatePair = AccessTools.Method(romanceAuthority, "TryValidatePair");
                if (validatePair == null)
                {
                    Log.Info("[harmony] late: TryValidatePair NOT FOUND");
                }
                else
                {
                    Log.Info("[harmony] late: TryValidatePair is static=" + validatePair.IsStatic
                        + " private=" + validatePair.IsPrivate
                        + " params=" + validatePair.GetParameters().Length);
                    TryPatch(_harmony, romanceAuthority, "TryValidatePair", nameof(RomancePairPrefix), validatePair);
                }

                // 顺便确认 Coop 的婚姻校验入口也够得着
                MethodInfo validateMarriage = AccessTools.Method(romanceAuthority, "TryValidateMarriage");
                if (validateMarriage != null)
                {
                    TryPatch(_harmony, romanceAuthority, "TryValidateMarriage", nameof(RomanceMarriagePrefix), validateMarriage);
                }
            }

            ReportPatchedCount(_harmony);
        }

        private static void ReportPatchedCount(Harmony harmony)
        {
            try
            {
                int count = 0;
                foreach (MethodBase unused in harmony.GetPatchedMethods())
                {
                    count++;
                }
                Log.Info("[harmony] patchedMethods=" + count + " | " + Stats());
            }
            catch (Exception e)
            {
                Log.Error("[harmony] GetPatchedMethods failed", e);
            }
        }

        private static void TryPatch(Harmony harmony, Type type, string methodName, string prefixName, MethodInfo resolved)
        {
            try
            {
                MethodInfo target = resolved ?? AccessTools.Method(type, methodName);
                if (target == null)
                {
                    Log.Info("[harmony] patch " + type.FullName + "." + methodName + ": target NOT FOUND");
                    return;
                }

                MethodInfo prefix = typeof(HarmonyProbe).GetMethod(
                    prefixName, BindingFlags.Static | BindingFlags.NonPublic);

                harmony.Patch(target, prefix: new HarmonyMethod(prefix));
                Log.Info("[harmony] patch OK: " + type.FullName + "." + methodName);
            }
            catch (Exception e)
            {
                Log.Error("[harmony] patch FAILED: " + type.FullName + "." + methodName, e);
            }
        }

        // ── prefixes ──────────────────────────────────────────────

        private static bool ClanPrefix()
        {
            _clanCalls++;
            if (!_clanHit)
            {
                _clanHit = true;
                Log.Info("[harmony] HIT Hero.get_Clan (prefix is running!)");
            }
            return true;
        }

        private static bool SpousePrefix()
        {
            if (!_spouseHit)
            {
                _spouseHit = true;
                Log.Info("[harmony] HIT Hero.get_Spouse (prefix is running!)");
            }
            return true;
        }

        private static bool RomancePairPrefix(Hero playerHero, Hero targetHero)
        {
            if (!_romanceHit)
            {
                _romanceHit = true;
                Log.Info("[harmony] HIT RomanceAuthority.TryValidatePair (coop internals are hookable!)");
            }
            return true;
        }

        private static bool RomanceMarriagePrefix(Hero playerHero, Hero targetHero)
        {
            if (!_romanceMarriageHit)
            {
                _romanceMarriageHit = true;
                Log.Info("[harmony] HIT RomanceAuthority.TryValidateMarriage");
            }
            return true;
        }

        private static bool ProbeValuePrefix(ref int __result)
        {
            __result = 42;
            return false;
        }

        public static string Stats()
        {
            return "clanCalls=" + _clanCalls + " clan=" + _clanHit
                + " spouse=" + _spouseHit + " romance=" + _romanceHit
                + " marriage=" + _romanceMarriageHit;
        }
    }
}
#endif
