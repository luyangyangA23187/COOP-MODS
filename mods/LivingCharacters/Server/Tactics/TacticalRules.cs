using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace LivingCharacters
{
    /// <summary>
    /// 孙兵法移植过来的四条战术判断，全部是「给候选分乘一个系数」，
    /// 不改已经选好的行动、不写任何状态、不碰玩家队伍。
    ///
    /// 之所以能用一个函数覆盖所有 AI 行为：原版所有候选行为最终都走
    /// PartyThinkParams.AddBehaviorScore，ScoreGate 就在那里取分。
    ///
    /// 纯函数：不读 Campaign、不读 Config 以外的全局状态，离线自检可以直接跑。
    /// </summary>
    internal static class TacticalRules
    {
        /// <summary>按配置给一个候选算乘数。返回 1 表示不改。</summary>
        public static RuleOutcome Evaluate(TacticalFacts f, TacticsConfig cfg)
        {
            RuleOutcome outcome;
            outcome.Mult = 1f;
            outcome.Tags = null;

            if (cfg == null || !cfg.Enable)
            {
                return outcome;
            }

            // 1) 追击修正：不追速度比自己快的部队。
            //    原版 AiEngagePartyBehavior 里速度慢的一方只拿 0.5 * (速度比)^4，
            //    但仍会给分，AI 于是经常朝一个永远追不上的目标跑几十里。
            if (cfg.NoChaseFaster && cfg.ChasePenalty < 0.999f
                && f.Behavior == AiBehavior.GoAroundParty && f.TargetIsParty
                && f.OurSpeed > 0.01f && f.TheirSpeed > 0.01f)
            {
                float reachable = f.TheirSpeed * (1f + cfg.ChaseSpeedMargin);
                if (f.OurSpeed <= reachable)
                {
                    outcome.Mult *= cfg.ChasePenalty;
                    outcome.Tags = Append(outcome.Tags, "no_chase");
                }
            }

            // 2) 谨慎度：进攻型候选要求兵力比。
            //    原版只在围城那一档有硬门槛（我方兵力不足目标守军一定比例直接返回 0），
            //    劫掠和追击几乎没有门槛，送死的选择经常排第一。
            if (cfg.Caution > 0.001f && IsOffensive(f.Behavior) && f.EnemyStrength > 1f)
            {
                float ratio = f.OurStrength / f.EnemyStrength;
                float required = 1f + cfg.Caution;
                if (ratio < required)
                {
                    float span = required - 0.5f;
                    if (span < 0.05f)
                    {
                        span = 0.05f;
                    }

                    float t = (ratio - 0.5f) / span;
                    if (t < 0f)
                    {
                        t = 0f;
                    }
                    else if (t > 1f)
                    {
                        t = 1f;
                    }

                    float min = cfg.CautionMinMult;
                    if (min < 0f) min = 0f;
                    else if (min > 1f) min = 1f;
                    outcome.Mult *= min + (1f - min) * t;
                    outcome.Tags = Append(outcome.Tags, "caution");
                }
            }

            // 3) 就近守城：被敌方盯上的自家聚落，巡逻分加权。
            //    原版的防守候选只在 LastAttackerParty 存在（已经打起来）时才产生，
            //    敌军开过来的路上没人管。
            if (cfg.DefendNearby && cfg.DefendNearbyBoost > 0.001f
                && f.Behavior == AiBehavior.PatrolAroundPoint && f.TargetIsSettlement
                && f.TargetIsOwnFaction && f.ThreatLevel > 0.01f)
            {
                float level = f.ThreatLevel > 1f ? 1f : f.ThreatLevel;
                outcome.Mult *= 1f + cfg.DefendNearbyBoost * level;
                outcome.Tags = Append(outcome.Tags, "defend_nearby");
            }

            // 4) 围城目标：不绕过必经之路上的敌方要塞。
            //    原版 CalculateDistanceScoreForBesieging 只看目标城周围邻居的归属比例，
            //    不检查路上是否横着一座更近的敌方要塞，军团会从它旁边绕过去打更远的城。
            if (cfg.SiegeNoBypass && cfg.BypassPenalty < 0.999f
                && f.Behavior == AiBehavior.BesiegeSettlement && f.TargetIsSettlement
                && !f.AlreadyEngagedTarget
                && f.TargetDistance > 0.01f && f.ClosestHostileFortDistance > 0.01f
                && f.ClosestHostileFortDistance < f.TargetDistance * cfg.BypassRatio)
            {
                outcome.Mult *= cfg.BypassPenalty;
                outcome.Tags = Append(outcome.Tags, "no_bypass");
            }

            if (outcome.Mult < 0f)
            {
                outcome.Mult = 0f;
            }

            return outcome;
        }

        /// <summary>进攻型候选：围城 / 劫掠 / 追击 / 强攻。</summary>
        public static bool IsOffensive(AiBehavior behavior)
        {
            switch (behavior)
            {
                case AiBehavior.BesiegeSettlement:
                case AiBehavior.RaidSettlement:
                case AiBehavior.GoAroundParty:
                case AiBehavior.AssaultSettlement:
                    return true;
                default:
                    return false;
            }
        }

        private static string Append(string tags, string tag)
        {
            return string.IsNullOrEmpty(tags) ? tag : tags + "+" + tag;
        }
    }
}
