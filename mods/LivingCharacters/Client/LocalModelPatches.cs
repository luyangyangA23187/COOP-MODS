using System;
using System.Reflection;
using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    /// <summary>
    /// 客户端侧的三个「模型值」补丁：工资 / 带兵上限 / 军团影响力成本。
    ///
    /// 为什么客户端也要挂：这三个数字**界面会显示**，而客户端是用自己的
    /// `Campaign.Current.Models` 现算一遍画出来的。只在服务端改，玩家就会看到
    /// 「显示 120、实际扣 90」。两边跑同一份 <see cref="ModelPostfixes"/>，结果才一致。
    ///
    /// 客户端没有真 Harmony 引用，走中间层 <see cref="CoopBridge.HarmonyHost"/>（和百科纯文本兜底同一套）。
    /// 服务端不经过这里（服务端由 <c>Server\PersonalityHooks.cs</c> 挂），
    /// 否则同一方法会被打两次。
    /// </summary>
    internal static class LocalModelPatches
    {
        private const string HarmonyId = "LivingCharacters.LocalModels";

        public static bool Installed { get; private set; }
        public static string LastError = string.Empty;

        private static bool _logged;

        /// <summary>每帧调：战役和模型就绪后才装，装不上只记一次日志。</summary>
        public static void Tick()
        {
            if (Installed)
            {
                return;
            }
            if (Env.IsServer)
            {
                Installed = true;   // 服务端由 PersonalityHooks 负责
                return;
            }

            try
            {
                if (!Config.Current.Enable || !Config.Current.AiEnable)
                {
                    Installed = true;
                    return;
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

                Installed = true;
                LastError = patched > 0 ? string.Empty : "no model patched";
                Log.Info("[ai] 客户端模型补丁：" + patched + " 处（工资/带兵上限/军团影响力）"
                    + (patched == 0 ? "，全部跳过" : string.Empty));
            }
            catch (Exception e)
            {
                Installed = true;   // 别每帧重试
                LastError = e.GetType().Name + ": " + e.Message;
                Log.Error("[ai] 客户端模型补丁失败", e);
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

                MethodInfo target = model.GetType().GetMethod(methodName);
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
