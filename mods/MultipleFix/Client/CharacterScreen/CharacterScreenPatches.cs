using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem.ViewModelCollection.CharacterDeveloper;
using TaleWorlds.MountAndBlade.GauntletUI.Widgets.CharacterDeveloper;

namespace MultipleFix
{
    /// <summary>角色界面的全部 Harmony 接线；仅客户端加载，专用服务器不会解析这些 UI 类型。</summary>
    internal static class CharacterScreenPatches
    {
        private const string HarmonyId = "MultipleFix.CharacterScreen";
        private static bool _installed;
        private static bool _failed;

        public static bool TryInstall()
        {
            if (_installed || _failed || !Env.IsClient)
            {
                return _installed;
            }

            try
            {
                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null)
                {
                    return false;
                }

                bool ok = true;
                ok &= Patch(harmony, typeof(CharacterDeveloperVM), "RefreshCharacterSelector",
                    null, null, typeof(CharacterScreenPatches), nameof(OnSelectorRefreshed));
                ok &= Patch(harmony, typeof(CharacterDeveloperVM), "OnFinalize",
                    null, null, typeof(CharacterScreenPatches), nameof(OnDeveloperFinalized));
                ok &= Patch(harmony, typeof(SkillVM), "RefreshWithCurrentValues",
                    null, null, typeof(CharacterScreenPatches), nameof(OnSkillRefreshed));
                ok &= Patch(harmony, typeof(SkillVM), "RefreshNumOfUnopenedPerks",
                    null, null, typeof(CharacterScreenPatches), nameof(OnSkillCount));
                ok &= Patch(harmony, typeof(PerkVM), "RefreshState",
                    null, null, typeof(CharacterScreenPatches), nameof(OnPerkRefreshed));
                ok &= Patch(harmony, typeof(PerkVM), "ExecuteStartSelection",
                    typeof(CharacterScreenPatches), nameof(OnPerkStartSelection), null, null);
                ok &= Patch(harmony, typeof(PerkSelectionBarWidget), "OnLateUpdate",
                    null, null, typeof(CharacterScreenPatches), nameof(OnBarLateUpdate));

                if (!ok)
                {
                    _failed = true;
                    Log.Error("[character-ui] 至少一条角色界面补丁安装失败，见上方补丁记录", null);
                    return false;
                }

                _installed = true;
                Log.Info("[character-ui] 角色界面已接线（精通/技能保底/英雄提醒）");
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[character-ui] 安装角色界面补丁失败", e);
                return false;
            }
        }

        public static void ResetSession()
        {
            // 下拉项事件在 CharacterDeveloperVM.OnFinalize 解绑；同步请求由 MasterySync 清理。
        }

        private static bool Patch(HarmonyHandle harmony, Type targetType, string targetName,
            Type prefixType, string prefixName, Type postfixType, string postfixName)
        {
            MethodInfo target = targetType.GetMethod(targetName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo prefix = prefixType == null ? null : prefixType.GetMethod(prefixName,
                BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo postfix = postfixType == null ? null : postfixType.GetMethod(postfixName,
                BindingFlags.Static | BindingFlags.NonPublic);
            if (target == null || (prefixType != null && prefix == null) || (postfixType != null && postfix == null))
            {
                Log.Error("[character-ui] 方法形状不匹配：" + targetType.FullName + "." + targetName, null);
                return false;
            }
            return harmony.Patch(target, prefix, postfix);
        }

        private static void OnSelectorRefreshed(CharacterDeveloperVM __instance)
        {
            if (MultipleFixSubModule.Cfg.HeroListMarkers)
            {
                HeroListMarkers.OnSelectorRefreshed(__instance);
            }
        }

        private static void OnDeveloperFinalized(CharacterDeveloperVM __instance)
        {
            HeroListMarkers.OnFinalize(__instance);
        }

        private static void OnSkillRefreshed(SkillVM __instance)
        {
            SkillLimitUi.OnSkillRefreshed(__instance);
        }

        private static void OnSkillCount(SkillVM __instance)
        {
            if (MultipleFixSubModule.Cfg.MasteryEnable)
            {
                MasteryUi.OnSkillCount(__instance);
            }
        }

        private static void OnPerkRefreshed(PerkVM __instance)
        {
            MasteryUi.OnRefreshState(__instance);
        }

        private static bool OnPerkStartSelection(PerkVM __instance)
        {
            return MasteryUi.OnStartSelection(__instance);
        }

        private static void OnBarLateUpdate(PerkSelectionBarWidget __instance)
        {
            SkillLimitUi.OnBarLateUpdate(__instance);
        }
    }
}
