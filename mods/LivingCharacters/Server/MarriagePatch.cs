using System;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace LivingCharacters
{
    /// <summary>记录婚姻事件。只挂 public Apply；失败不影响其它补丁。</summary>
    internal static class MarriagePatch
    {
        public static bool Installed { get; private set; }

        private const string HarmonyId = "LivingCharacters.Marriage";

        public static bool Install()
        {
            if (Installed)
            {
                return true;
            }
            try
            {
                MethodInfo target = CoopReflect.Method(typeof(MarriageAction), "Apply");
                if (target == null)
                {
                    Log.Warn("[patch] MarriageAction.Apply not found");
                    return false;
                }

                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                MethodInfo postfix = typeof(MarriagePatch).GetMethod(
                    nameof(Postfix), BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                harmony.Patch(target, postfix: postfix);
                Installed = true;
                Log.Info("[patch] MarriageAction.Apply patched");
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[patch] marriage install failed", e);
                return false;
            }
        }

        private static void Postfix(Hero firstHero, Hero secondHero, bool showNotification)
        {
            try
            {
                EventCollector.OnMarriage(firstHero, secondHero);
            }
            catch (Exception e)
            {
                Log.Error("[patch] marriage postfix failed", e);
            }
        }
    }
}
