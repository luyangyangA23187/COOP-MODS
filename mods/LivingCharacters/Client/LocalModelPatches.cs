using System;
using System.Reflection;
using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    /// <summary>工资/带兵上限/军团影响力由客户端现算给 UI，双端必须用同一 ModelPostfixes，否则显示与结算不一致。
    /// 服务端由 PersonalityHooks 挂载，不能在这里重复 patch。</summary>
    internal static class LocalModelPatches
    {
        private const string HarmonyId = "LivingCharacters.LocalModels";

        public static bool Installed { get; private set; }
        public static string LastError = string.Empty;

        private static bool _logged;
        private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
        private static long _nextTryMs;
        private static int _attempts;

        public static void Tick()
        {
            if (Installed)
            {
                return;
            }
            if (Clock.ElapsedMilliseconds < _nextTryMs)
            {
                return;
            }
            _nextTryMs = Clock.ElapsedMilliseconds + 1000;
            if (Env.IsServer)
            {
                Installed = true;   // 服务端由 PersonalityHooks 负责
                return;
            }

            try
            {
                if (!Config.Current.Enable || !Config.Current.AiEnable)
                {
                    return;   // 配置可能在会话中途打开，保持可重试
                }
                if (Campaign.Current == null || Campaign.Current.Models == null)
                {
                    return;   // 战役还没起来，下次再来
                }

                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null)
                {
                    if (!_logged)
                    {
                        _logged = true;
                        Log.Warn("[ai] 客户端模型补丁等待 0Harmony");
                    }
                    return;
                }

                int patched = 0;
                if (Config.Current.AiWage)
                {
                    patched += TryPatch(harmony, Campaign.Current.Models.PartyWageModel,
                        "GetTotalWage", "WagePostfix") ? 1 : 0;
                }
                if (Config.Current.AiSizeLimit)
                {
                    patched += TryPatch(harmony, Campaign.Current.Models.PartySizeLimitModel,
                        "GetPartyMemberSizeLimit", "SizeLimitPostfix") ? 1 : 0;
                }
                if (Config.Current.AiInfluenceCost)
                {
                    patched += TryPatch(harmony, Campaign.Current.Models.ArmyManagementCalculationModel,
                        "CalculatePartyInfluenceCost", "InfluenceCostPostfix") ? 1 : 0;
                }

                if (patched > 0)
                {
                    Installed = true;
                    LastError = string.Empty;
                }
                else
                {
                    _attempts++;
                    Installed = _attempts >= 5;
                    LastError = "no model patched";
                }
                Log.Info("[ai] 客户端模型补丁：" + patched + " 处（工资/带兵上限/军团影响力）"
                    + (patched == 0 ? "，全部跳过" : string.Empty));
            }
            catch (Exception e)
            {
                _attempts++;
                Installed = _attempts >= 5;   // 重试 5 次仍失败才放弃
                LastError = e.GetType().Name + ": " + e.Message;
                Log.Error("[ai] 客户端模型补丁失败（第 " + _attempts + " 次）", e);
            }
        }

        internal static void ResetSession()
        {
            if (Installed && !string.IsNullOrEmpty(LastError))
            {
                Installed = false;
                _attempts = 0;
                _nextTryMs = 0;
            }
        }

        private static bool TryPatch(HarmonyHandle harmony, object model, string methodName,
            string postfixName)
        {
            try
            {
                if (model == null)
                {
                    Log.Warn("[ai] 客户端跳过 " + methodName + "：模型为 null");
                    return false;
                }

                MethodInfo target = CoopReflect.Method(model.GetType(), methodName);
                if (target == null)
                {
                    Log.Warn("[ai] 客户端跳过 " + methodName + "：方法不在 "
                        + model.GetType().FullName);
                    return false;
                }

                MethodInfo postfix = typeof(ModelPostfixes).GetMethod(postfixName,
                    BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (postfix == null)
                {
                    Log.Warn("[ai] 客户端跳过 " + methodName + "：找不到 " + postfixName);
                    return false;
                }

                if (!harmony.Patch(target, null, postfix, null))
                {
                    Log.Warn("[ai] 客户端跳过 " + methodName + "：Patch 返回 false");
                    return false;
                }

                Log.Info("[ai] 客户端已挂 " + methodName);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[ai] 客户端挂 " + methodName + " 失败", e);
                return false;
            }
        }
    }
}
