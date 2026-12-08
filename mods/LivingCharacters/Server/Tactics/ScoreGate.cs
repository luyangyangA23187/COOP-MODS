using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace LivingCharacters
{
    /// <summary>
    /// 唯一的介入点：PartyThinkParams.AddBehaviorScore。
    ///
    /// 原版 AiPartyThinkBehavior.PartyHourlyAiTick 会重置 PartyThinkParams、广播 AiHourlyTick
    /// 让每个 AiBehavior 往里塞候选（AiMilitary / AiEngaging / AiPatrolling / AiVisitSettlement ...），
    /// 最后取分最高的一条执行。所有候选都必须经过 AddBehaviorScore，
    /// 所以在这里乘系数 = 一次覆盖全部 AI 行为，而且**在选行动之前**。
    ///
    /// 与 LivingCharacters 的关系：LC 的 PersonalityDrivePatch 是在行动选完之后改写，
    /// 我们是在候选评分阶段加权，两者不抢同一个写入口；LC 的 TargetScorePatch 改的是
    /// GetTargetScoreForFaction（模型层），我们改的是最终候选分（行为层），乘数会叠加，
    /// 但都不会把对方的乘数抹掉。仲裁规则写在 README「与 LivingCharacters 的边界」。
    /// </summary>
    internal static class ScoreGate
    {
        private const string HarmonyId = "LivingCharacters.TacticalScoreGate";

        /// <summary>补丁是否已装上（Offline selftest 也是看这个）。</summary>
        public static bool Installed { get; private set; }

        /// <summary>装不上时的原因（写日志用）。</summary>
        public static string LastError = string.Empty;

        /// <summary>本次会话改过多少条候选分（冒烟测试看这个数 > 0 就说明在生效）。</summary>
        public static int ChangeCount { get; private set; }

        /// <summary>自检专用：让闸门在非服务端进程里也生效（正常游戏永远为 false）。</summary>
        internal static bool TestBypassSideCheck { get; set; }

        private static int _logHour = int.MinValue;
        private static int _logBudget;

        /// <summary>装补丁。不判定端：客户端也装（客户端 AI 被 Coop 短路，prefix 里再判端）。</summary>
        public static bool Install()
        {
            if (Installed)
            {
                return true;
            }

            try
            {
                MethodInfo target = CoopReflect.Method(typeof(PartyThinkParams), "AddBehaviorScore");
                if (target == null)
                {
                    LastError = "PartyThinkParams.AddBehaviorScore 不存在";
                    Log.Error("[tac] " + LastError + "（游戏版本变了？）");
                    return false;
                }

                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null)
                {
                    LastError = "0Harmony 不可用";
                    return false;
                }

                MethodInfo prefix = typeof(ScoreGate).GetMethod(
                    "Prefix", BindingFlags.Static | BindingFlags.NonPublic);
                if (prefix == null)
                {
                    LastError = "Prefix 方法不存在";
                    return false;
                }

                if (!harmony.Patch(target, prefix: prefix))
                {
                    LastError = "Harmony.Patch 返回 false";
                    return false;
                }

                Installed = true;
                LastError = string.Empty;
                Log.Info("[tac] 已挂评分闸门: PartyThinkParams.AddBehaviorScore");
                return true;
            }
            catch (Exception e)
            {
                LastError = e.GetType().Name + ": " + e.Message;
                Log.Error("[tac] 安装评分闸门失败", e);
                return false;
            }
        }

        /// <summary>
        /// 候选行为入队前改分。用 ref 改元组：原版方法参数是 in，Harmony 按引用传进 prefix，
        /// 改的是原方法随后要入队的那一份。
        /// </summary>
        private static void Prefix(PartyThinkParams __instance, ref (AIBehaviorData, float) __0)
        {
            try
            {
                TacticsConfig cfg = TacticsConfig.Current;
                if (!Config.Current.Enable || !Config.Current.AiEnable || cfg == null || !cfg.Enable)
                {
                    return;
                }

                // AI 只在服务端跑（客户端 PartiesThink 被 Coop 前缀短路），这里再判一次端。
                if (!Env.IsServer && !TestBypassSideCheck)
                {
                    return;
                }

                if (__instance == null)
                {
                    return;
                }

                // 原版 AiPartyThinkBehavior 本来就不会给 MainParty 思考，这里不再碰 MobileParty.MainParty
                // （那个静态属性在自制战役之外会 NRE，自检里也会踩到）。
                MobileParty party = __instance.MobilePartyOf;
                if (party == null)
                {
                    return;
                }

                float score = __0.Item2;
                if (score <= 0f)
                {
                    return;
                }

                TacticalFacts facts = Situation.Build(__instance, __0.Item1);
                RuleOutcome outcome = TacticalRules.Evaluate(facts, cfg);
                if (outcome.Mult > 0.999f && outcome.Mult < 1.001f)
                {
                    return;
                }

                float adjusted = score * outcome.Mult;
                if (adjusted < 0f)
                {
                    adjusted = 0f;
                }

                __0.Item2 = adjusted;
                ChangeCount++;

                if (cfg.VerboseLog && AllowLog())
                {
                    Log.Info("[tac] " + Name(party) + " " + __0.Item1.AiBehavior
                        + " 目标=" + TargetName(__0.Item1)
                        + " 规则=" + outcome.Tags
                        + " 分=" + score.ToString("0.###") + "->" + adjusted.ToString("0.###")
                        + " 兵力=" + facts.OurStrength.ToString("0") + "/" + facts.EnemyStrength.ToString("0"));
                }
            }
            catch (Exception e)
            {
                Log.Error("[tac] 评分裁决失败", e);
            }
        }

        /// <summary>每小时最多写 40 行明细（每轮思考候选很多，不限量会把日志刷爆）。</summary>
        private static bool AllowLog()
        {
            int hour = 0;
            try
            {
                if (Campaign.Current != null)
                {
                    hour = (int)CampaignTime.Now.ToHours;
                }
            }
            catch
            {
                hour = 0;
            }

            if (hour != _logHour)
            {
                _logHour = hour;
                _logBudget = 40;
            }

            if (_logBudget <= 0)
            {
                return false;
            }

            _logBudget--;
            return true;
        }

        private static string Name(MobileParty party)
        {
            try
            {
                if (party.LeaderHero != null && party.LeaderHero.Name != null)
                {
                    return party.LeaderHero.Name.ToString();
                }

                return party.StringId ?? "?";
            }
            catch
            {
                return "?";
            }
        }

        private static string TargetName(AIBehaviorData data)
        {
            try
            {
                Settlement settlement = data.Party as Settlement;
                if (settlement != null)
                {
                    return settlement.Name == null ? settlement.StringId : settlement.Name.ToString();
                }

                MobileParty other = data.Party as MobileParty;
                if (other != null)
                {
                    return Name(other);
                }
            }
            catch
            {
                // ignore
            }

            return "-";
        }
    }
}
