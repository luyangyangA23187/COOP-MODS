using System;
using System.Text;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion
{
    /// <summary>必须用 is：Coop 部署控制器类型名不同；SiegeDeploymentMissionController 继承 DeploymentMissionController，攻城共用部署路径。</summary>
    internal static class MissionEligibility
    {
        public static bool IsFieldBattle(Mission mission, out string reason)
        {
            return IsEligible(mission, false, out reason);
        }

        public static bool IsEligible(Mission mission, bool allowSiege, out string reason)
        {
            reason = null;

            if (mission == null)
            {
                reason = "mission=null";
                return false;
            }

            try
            {
                if (mission.CombatType != Mission.MissionCombatType.Combat)
                {
                    reason = "combatType=" + mission.CombatType;
                    return false;
                }

                if (mission.IsNavalBattle)
                {
                    reason = "naval";
                    return false;
                }

                var logics = mission.MissionLogics;
                if (logics == null || logics.Count == 0)
                {
                    reason = "no-logics";
                    return false;
                }

                DeploymentMissionController deployment = null;
                for (int i = 0; i < logics.Count; i++)
                {
                    MissionLogic logic = logics[i];
                    if (logic == null)
                    {
                        continue;
                    }

                    if (logic is SallyOutMissionController)
                    {
                        reason = "sally-out";
                        return false;
                    }

                    if (logic is SiegeDeploymentMissionController && !allowSiege)
                    {
                        reason = "siege-deployment";
                        return false;
                    }

                    if (deployment == null && logic is DeploymentMissionController)
                    {
                        deployment = (DeploymentMissionController)logic;
                    }
                }

                if (deployment == null)
                {
                    reason = "no-deployment-controller";
                    return false;
                }

                reason = "ok(deployment=" + deployment.GetType().Name + ")";
                return true;
            }
            catch (Exception e)
            {
                reason = "exception:" + e.Message;
                return false;
            }
        }

        public static string DescribeLogics(Mission mission, int max)
        {
            if (mission == null)
            {
                return "<no mission>";
            }

            StringBuilder sb = new StringBuilder();
            try
            {
                var logics = mission.MissionLogics;
                int count = logics == null ? 0 : logics.Count;
                sb.Append("mode=").Append(mission.Mode).Append(", combat=").Append(mission.CombatType)
                  .Append(", teamCount=").Append(mission.Teams == null ? 0 : mission.Teams.Count)
                  .Append(", logics[").Append(count).Append("]=");

                for (int i = 0; i < count && i < max; i++)
                {
                    if (i > 0)
                    {
                        sb.Append('|');
                    }
                    sb.Append(logics[i] == null ? "<null>" : logics[i].GetType().Name);
                }

                if (count > max)
                {
                    sb.Append("|…");
                }
            }
            catch (Exception e)
            {
                sb.Append("<error:").Append(e.Message).Append('>');
            }

            return sb.ToString();
        }
    }
}
