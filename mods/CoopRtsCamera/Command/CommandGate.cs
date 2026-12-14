using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.MountAndBlade;

namespace CoopRtsCamera
{
    /// <summary>下令门禁：只允许本机玩家的编队，AI 接管或别人的编队一律拒绝并落一行日志。</summary>
    internal static class CommandGate
    {
        private static bool _noTeam;
        private static bool _noPower;
        private static bool _noController;
        private static bool _aiFormation;
        private static bool _foreignFormation;
        private static bool _sergeantFormation;
        private static bool _emptyFormation;
        private static bool _noSelection;

        /// <summary>一次性日志开关每场 mission 复位，避免跨场丢掉提示。</summary>
        internal static void Reset()
        {
            _noTeam = false;
            _noPower = false;
            _noController = false;
            _aiFormation = false;
            _foreignFormation = false;
            _sergeantFormation = false;
            _emptyFormation = false;
            _noSelection = false;
        }

        internal static bool TryGetController(Mission mission, out Team team, out OrderController controller)
        {
            team = null;
            controller = null;
            if (mission == null || mission.MainAgent == null) return false;

            team = mission.PlayerTeam;
            if (team == null)
            {
                Log.Once(ref _noTeam, "warn", "[command] 本机没有玩家队伍，指挥键不生效");
                return false;
            }

            // 不做硬性拒绝：Coop 不一定写 IsPlayerGeneral/IsPlayerSergeant，真正的门禁落在逐编队的归属检查上
            if (!team.IsPlayerGeneral && !team.IsPlayerSergeant)
            {
                Log.Once(ref _noPower, "info", "[command] 本机不是将军/中士，只接受本机名下编队的命令");
            }

            controller = team.PlayerOrderController;
            if (controller == null)
            {
                Log.Once(ref _noController, "warn", "[command] 玩家 OrderController 不可用，指挥键不生效");
                return false;
            }

            return true;
        }

        /// <summary>单编队门禁：本方、非 AI 接管、将军或本人名下编队、还有能动的兵。</summary>
        internal static bool CanOrder(Formation formation, Mission mission, Team team)
        {
            if (formation == null) return false;

            if (formation.Team != team)
            {
                Log.Once(ref _foreignFormation, "warn", "[command] 拒绝下令：目标不是本机队伍的编队");
                return false;
            }

            // Coop 可能把编队交给 AI 当 puppet，此时硬发命令会被覆盖
            if (formation.IsAIControlled)
            {
                Log.Once(ref _aiFormation, "warn", "[command] 拒绝下令：编队当前由 AI 接管（Coop puppet 或已委派）");
                return false;
            }

            if (formation.PlayerOwner != null && formation.PlayerOwner != mission.MainAgent)
            {
                Log.Once(ref _sergeantFormation, "info", "[command] 拒绝下令：编队归属其他玩家（PlayerOwner 不是本机英雄）");
                return false;
            }

            if (!team.IsPlayerGeneral && formation.PlayerOwner != mission.MainAgent)
            {
                Log.Once(ref _sergeantFormation, "info", "[command] 拒绝下令：不是本机名下的编队（非将军时只能指挥自己的编队）");
                return false;
            }

            if (formation.CountOfUnitsWithoutDetachedOnes <= 0)
            {
                Log.Once(ref _emptyFormation, "info", "[command] 拒绝下令：编队没有可指挥的士兵");
                return false;
            }

            return true;
        }

        /// <summary>原版 SetOrder* 一次作用于全部选中编队，所以要求每一个都过门禁。</summary>
        internal static bool AllSelected(OrderController controller, Mission mission, Team team, out List<Formation> selected)
        {
            selected = null;
            List<Formation> result = new List<Formation>();
            foreach (Formation formation in controller.SelectedFormations)
            {
                if (CanOrder(formation, mission, team)) result.Add(formation);
            }

            if (result.Count == 0)
            {
                Log.Once(ref _noSelection, "info", "[command] 没有可下令的选中编队");
                return false;
            }

            if (result.Count != controller.SelectedFormations.Count)
            {
                Log.Warn("[command] 选中编队里有 " + (controller.SelectedFormations.Count - result.Count) + " 个过不了门禁，放弃这条命令");
                return false;
            }

            selected = result;
            return true;
        }

        /// <summary>只保留下得了令的编队，用于逐编队下发的命令（齐射/防守）。</summary>
        internal static List<Formation> FilterSelected(OrderController controller, Mission mission, Team team)
        {
            List<Formation> result = new List<Formation>();
            foreach (Formation formation in controller.SelectedFormations)
            {
                if (CanOrder(formation, mission, team)) result.Add(formation);
            }

            if (result.Count == 0)
            {
                Log.Once(ref _noSelection, "info", "[command] 没有可下令的选中编队");
            }
            return result;
        }
    }
}
