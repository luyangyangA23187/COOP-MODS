using System;

namespace MultipleFix
{
    /// <summary>Limitless 的纯预算算法：人数不变，只把坐骑占用的额外 Agent 槽计入。</summary>
    internal static class BattleSlotBudget
    {
        internal static int[] CompositionCosts(int count, int mountedTroops)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException("count");
            }
            if (mountedTroops < 0)
            {
                throw new ArgumentOutOfRangeException("mountedTroops");
            }
            int[] costs = new int[count + 1];
            for (int i = 1; i <= count; i++)
            {
                costs[i] = i + Math.Min(i, mountedTroops);
            }
            return costs;
        }

        /// <summary>
        /// 本机只拿得到整侧兵力的自己那一份时，用已知那份的带马比例把成本表外推到计划人数。
        /// 表的下标是“整侧人数”，不能按本机 reserve 截短：截短后二分会把另一端的兵当成越界/不可行，
        /// 把 battleSize 压到本机 reserve 大小（2026-12-06 01:24 的 1047→532 事故）。
        /// </summary>
        internal static int[] ScaledCompositionCosts(int count, int knownTroops, int knownMounted)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException("count");
            }
            if (knownTroops < 0)
            {
                throw new ArgumentOutOfRangeException("knownTroops");
            }
            if (knownMounted < 0 || knownMounted > knownTroops)
            {
                throw new ArgumentOutOfRangeException("knownMounted");
            }

            int mounted;
            if (knownTroops == 0 || knownTroops >= count)
            {
                mounted = Math.Min(knownMounted, count);
            }
            else
            {
                // 向上取整，宁可让外推值略偏保守。
                mounted = (int)Math.Min(int.MaxValue, ((long)knownMounted * count + knownTroops - 1) / knownTroops);
            }
            return CompositionCosts(count, mounted);
        }

        internal static void Allocate(int battleSize, int defenderTotal, int attackerTotal,
            int defenderInitial, int attackerInitial, float maximumSideRatio, float defenderAdvantage,
            out int defenders, out int attackers)
        {
            if (defenderTotal + attackerTotal <= 0 || battleSize <= 0)
            {
                defenders = 0;
                attackers = 0;
                return;
            }

            float defenderRatio = Math.Min(maximumSideRatio,
                (float)defenderTotal / (defenderTotal + attackerTotal) * defenderAdvantage);
            float attackerRatio = 1f - defenderRatio;
            bool defenderMajority = defenderRatio >= attackerRatio;
            float majority = defenderMajority ? defenderRatio : attackerRatio;
            float minority = defenderMajority ? attackerRatio : defenderRatio;
            if (majority > maximumSideRatio)
            {
                minority = 1f - maximumSideRatio;
            }

            int minorityCount = Math.Min((int)Math.Ceiling(minority * battleSize),
                defenderMajority ? attackerTotal : defenderTotal);
            defenders = Math.Min(defenderInitial,
                defenderMajority ? battleSize - minorityCount : minorityCount);
            attackers = Math.Min(attackerInitial,
                defenderMajority ? minorityCount : battleSize - minorityCount);
        }

        internal static int FindBattleSize(int availableSlots, int defenderTotal, int attackerTotal,
            int defenderInitial, int attackerInitial, float maximumSideRatio, float defenderAdvantage,
            int[] defenderCosts, int[] attackerCosts)
        {
            if (availableSlots < 0 || defenderTotal < 0 || attackerTotal < 0
                || defenderInitial < 0 || attackerInitial < 0
                || defenderInitial > defenderTotal || attackerInitial > attackerTotal
                || maximumSideRatio < 0.5f || maximumSideRatio > 1f
                || float.IsNaN(maximumSideRatio) || float.IsNaN(defenderAdvantage)
                || float.IsInfinity(defenderAdvantage) || defenderAdvantage < 0f
                || defenderCosts == null || attackerCosts == null)
            {
                throw new ArgumentException("Unsupported battle allocation parameters");
            }
            if (defenderTotal == 0 && attackerTotal == 0)
            {
                return 0;
            }

            int best = 0;
            // 上限取整侧总兵力：再多也招不出人，只会让 Coop 把初始份额算到不存在的兵上。
            int upper = Math.Min(availableSlots, defenderTotal + attackerTotal);
            while (best < upper)
            {
                int candidate = best + (upper - best + 1) / 2;
                Allocate(candidate, defenderTotal, attackerTotal, defenderInitial, attackerInitial,
                    maximumSideRatio, defenderAdvantage, out int defenders, out int attackers);
                if (CostOf(defenderCosts, defenders) + CostOf(attackerCosts, attackers) <= availableSlots)
                {
                    best = candidate;
                }
                else
                {
                    upper = candidate - 1;
                }
            }
            return best;
        }

        /// <summary>
        /// 成本表只覆盖本机实际拿得到的那部分兵；表外下标按最坏情况（一人一马 = 两个槽）续算。
        /// 越界必须当成“比表尾更贵”而不是“不可行”，否则跨端供兵时整场战斗会被算成缩水。
        /// </summary>
        private static long CostOf(int[] costs, int count)
        {
            if (count <= 0)
            {
                return 0;
            }
            if (costs.Length == 0)
            {
                return (long)count * 2;
            }
            if (count < costs.Length)
            {
                return costs[count];
            }
            return costs[costs.Length - 1] + (long)(count - costs.Length + 1) * 2;
        }
    }
}
