using System;
using System.Text;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion
{
    /// <summary>
    /// 判断"这场 mission 是不是我们要挂的野战"。
    ///
    /// 关键教训（2026-11-27 实测）：**不能用类型名匹配**。Coop 的野战在
    /// `Missions\Battles\CoopFieldBattleLauncher` 里自建 mission，部署控制器是
    /// `CoopBattleDeploymentMissionController : BattleDeploymentMissionController : DeploymentMissionController`，
    /// 它们的 `GetType().Name` 分别是 `CoopBattleDeploymentMissionController` / `BattleDeploymentMissionController`，
    /// 按 `Name == "DeploymentMissionController"` 判断的话野战永远匹配不上，模块就一声不响地不干活。
    /// 所以这里一律用 `is` 判（能命中子类）。
    ///
    /// 规则：
    ///   · CombatType 必须是 Combat（排除竞技场 ArenaCombat / 无战斗 NoCombat）；
    ///   · 不是海战；
    ///   · 有 DeploymentMissionController（或其子类）—— 野战才有部署阶段，藏身处/对话场景没有；
    ///   · 没有 SallyOutMissionController（突围）；攻城部署（SiegeDeploymentMissionController）默认也认，
    ///     由 `Config.BannerAllowSiege`（`banner_allow_siege`，默认 true）开关 —— RYB 原版在攻城里同样举旗，
    ///     而且 `SiegeDeploymentMissionController : DeploymentMissionController`，走同一条部署路径。
    ///     2026-12-06 17:30 之前这里一律排除攻城，实机一连几场都是攻城 `battania_castle_a`，
    ///     `[mission] 跳过（siege-deployment）` → 一整天一面旗都没生成过。
    /// </summary>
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

        /// <summary>把 mission 的 logic/behavior 类型名列出来，排障时一眼看出为什么没匹配上。</summary>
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
