using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace LivingCharacters
{
    internal static class TacticalRules
    {
        public static RuleOutcome Evaluate(TacticalFacts f, TacticsConfig cfg)
        {
            RuleOutcome outcome;
            outcome.Mult = 1f;
            outcome.Tags = null;

            if (cfg == null || !cfg.Enable)
            {
                return outcome;
            }

            // 原版 AiEngagePartyBehavior 对较慢方仍给 0.5*(速度比)^4，可能持续追永远追不上的目标。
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

            // 原版仅围城有兵力硬门槛，劫掠和追击几乎没有门槛，送死候选也可能排第一。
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

            // 原版只在 LastAttackerParty 存在（已经打起来）时产生防守候选，敌军接近途中不会触发。
            if (cfg.DefendNearby && cfg.DefendNearbyBoost > 0.001f
                && f.Behavior == AiBehavior.PatrolAroundPoint && f.TargetIsSettlement
                && f.TargetIsOwnFaction && f.ThreatLevel > 0.01f)
            {
                float level = f.ThreatLevel > 1f ? 1f : f.ThreatLevel;
                outcome.Mult *= 1f + cfg.DefendNearbyBoost * level;
                outcome.Tags = Append(outcome.Tags, "defend_nearby");
            }

            // 原版 CalculateDistanceScoreForBesieging 只看目标城邻居归属，不检查必经之路上的更近敌方要塞。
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
