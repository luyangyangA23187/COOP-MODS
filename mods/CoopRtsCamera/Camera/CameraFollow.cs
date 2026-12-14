using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopRtsCamera
{
    internal enum CameraFollowKind
    {
        None,
        Agent,
        Formation
    }

    /// <summary>观战跟随的目标。只读 Agent / Formation 的位置，不改控制权、不写 Coop 字段。</summary>
    internal sealed class CameraFollow
    {
        private Agent _agent;
        private Formation _formation;

        internal CameraFollowKind Kind { get; private set; }

        internal void Clear()
        {
            Kind = CameraFollowKind.None;
            _agent = null;
            _formation = null;
        }

        internal void Bind(Agent agent)
        {
            Clear();
            if (agent == null)
            {
                return;
            }

            _agent = agent;
            Kind = CameraFollowKind.Agent;
        }

        internal void Bind(Formation formation)
        {
            Clear();
            if (formation == null)
            {
                return;
            }

            _formation = formation;
            Kind = CameraFollowKind.Formation;
        }

        // 目标阵亡、被删或编队清空时自动解除，避免相机卡在一个不再更新的坐标上
        internal bool TryGetPosition(out Vec3 position)
        {
            position = Vec3.Zero;

            if (Kind == CameraFollowKind.Agent)
            {
                Agent agent = _agent;
                if (agent == null || !agent.IsActive())
                {
                    Clear();
                    return false;
                }

                position = agent.GetChestGlobalPosition();
                return true;
            }

            if (Kind == CameraFollowKind.Formation)
            {
                Formation formation = _formation;
                if (formation == null || formation.CountOfUnits <= 0)
                {
                    Clear();
                    return false;
                }

                position = formation.SmoothedAverageUnitPosition.ToVec3(formation.OrderGroundPosition.z);
                return true;
            }

            return false;
        }
    }
}
