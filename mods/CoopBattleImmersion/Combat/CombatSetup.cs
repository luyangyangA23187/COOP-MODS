using System;
using CoopBridge;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion.Combat
{
    /// <summary>
    /// 战场战斗规则（震荡硬直 / 骑枪破盾击倒 / 长杆刺击破防 / 冲撞伤害倍率）。
    /// 补丁只在客户端装：Coop 把伤害结算放在挨打那一端，服务端没有战场。
    /// </summary>
    internal static class CombatSetup
    {
        private static CombatConfig _rules = new CombatConfig();
        private static bool _serverLogged;

        internal static void Install()
        {
            try
            {
                bool created;
                _rules = CombatConfig.Load(out created);
                if (_rules.DebugLog)
                {
                    Log.SetDebug(true);
                }
                Log.Info("[combat] 战斗规则配置: " + _rules.Describe() + (created ? " (created default config)" : string.Empty));

                if (Env.IsServer)
                {
                    Log.Once(ref _serverLogged, "INFO", "[combat] 服务器端只读配置，不安装战斗规则补丁");
                    return;
                }

                if (!_rules.Enabled)
                {
                    Log.Info("[combat] 总开关关闭：不安装震荡硬直、骑枪破盾击倒、长杆刺击破防、冲撞倍率");
                    return;
                }

                if (_rules.StaggerEnabled)
                {
                    StaggerFeature.Install(_rules);
                }

                if (_rules.CouchBreakEnabled)
                {
                    CouchBreakFeature.Install(_rules);
                }

                if (_rules.SpearCrushEnabled)
                {
                    SpearCrushFeature.Install(_rules);
                }

                if (_rules.ChargeDamageEnabled)
                {
                    ChargeDamageFeature.Install(_rules);
                }
            }
            catch (Exception e)
            {
                Log.Error("[combat] 安装战斗规则失败: " + e);
            }
        }

        internal static void OnSessionReset()
        {
            CouchBreakFeature.Clear();
            StaggerFeature.Clear();
        }

        internal static void OnMissionBehaviorInitialize(Mission mission)
        {
            try
            {
                if (Env.IsServer || !_rules.Enabled || mission == null)
                {
                    return;
                }

                foreach (MissionBehavior existing in mission.MissionBehaviors)
                {
                    if (existing is CombatFeedbackBehavior)
                    {
                        return;
                    }
                }

                mission.AddMissionBehavior(new CombatFeedbackBehavior());
            }
            catch (Exception e)
            {
                Log.Warn("[combat] 加 MissionBehavior 失败: " + e.Message);
            }
        }
    }
}
