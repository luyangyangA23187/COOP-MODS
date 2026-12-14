using System;
using CoopBridge;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion.Combat
{
    /// <summary>每帧排空骑枪破盾的待办，补丁本身只排队。</summary>
    internal sealed class CombatFeedbackBehavior : MissionBehavior
    {
        public override MissionBehaviorType BehaviorType
        {
            get { return MissionBehaviorType.Other; }
        }

        public override void OnMissionTick(float dt)
        {
            try
            {
                CouchBreakFeature.Flush();
            }
            catch (Exception e)
            {
                Log.Warn("[couch] OnMissionTick 异常: " + e.Message);
            }
        }

        public override void OnRemoveBehavior()
        {
            CouchBreakFeature.Clear();
            StaggerFeature.Clear();
        }
    }
}
