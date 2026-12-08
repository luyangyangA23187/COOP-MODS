using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace LivingCharacters
{
    /// <summary>
    /// 一次评分裁决需要的全部事实。
    ///
    /// 只有这里放游戏类型：规则本身（TacticalRules）只吃这个结构，不碰 Campaign，
    /// 所以离线自检可以直接拿造出来的数字跑规则，不需要启动战役。
    /// </summary>
    internal struct TacticalFacts
    {
        /// <summary>候选行为类型（AiBehavior 是原版枚举，不能新增类型）。</summary>
        public AiBehavior Behavior;

        /// <summary>候选目标是不是聚落。</summary>
        public bool TargetIsSettlement;

        /// <summary>候选聚落是否属于我军阵营；只有本阵营聚落才能吃「就近守城」加成。</summary>
        public bool TargetIsOwnFaction;

        /// <summary>候选目标是不是部队。</summary>
        public bool TargetIsParty;

        /// <summary>我方兵力（军团里取军团，否则取部队）。</summary>
        public float OurStrength;

        /// <summary>对方兵力：聚落取驻军+民兵+城里部队之和，部队取该部队或所在军团。</summary>
        public float EnemyStrength;

        /// <summary>我方行军速度（缓存值，不重新计算）。</summary>
        public float OurSpeed;

        /// <summary>对方行军速度（只在追击候选里填）。</summary>
        public float TheirSpeed;

        /// <summary>目标聚落被敌方盯上的程度，0 = 没威胁，1 = 已经被打/明显守不住。</summary>
        public float ThreatLevel;

        /// <summary>到目标聚落的地图距离（只在围城候选里填）。</summary>
        public float TargetDistance;

        /// <summary>到最近的敌方要塞的地图距离（没有敌方要塞时为 0）。</summary>
        public float ClosestHostileFortDistance;

        /// <summary>我们已经在打/已经围着这个目标了（这种情况不再套「不要绕过」的惩罚）。</summary>
        public bool AlreadyEngagedTarget;
    }

    /// <summary>规则结果：乘数 + 命中的规则名（只用于日志）。</summary>
    internal struct RuleOutcome
    {
        /// <summary>要乘到候选分上的系数，1 = 不改。</summary>
        public float Mult;

        /// <summary>命中的规则（"no_chase+caution" 这种），没命中时为 null。</summary>
        public string Tags;
    }
}
