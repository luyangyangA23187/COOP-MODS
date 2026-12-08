using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace LivingCharacters
{
    internal struct TacticalFacts
    {
        public AiBehavior Behavior;

        public bool TargetIsSettlement;

        public bool TargetIsOwnFaction;

        public bool TargetIsParty;

        public float OurStrength;

        public float EnemyStrength;

        public float OurSpeed;

        public float TheirSpeed;

        public float ThreatLevel;

        public float TargetDistance;

        public float ClosestHostileFortDistance;

        public bool AlreadyEngagedTarget;
    }

    internal struct RuleOutcome
    {
        public float Mult;

        public string Tags;
    }
}
