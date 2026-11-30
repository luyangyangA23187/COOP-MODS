using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>
    /// 敌人装备：战斗里敌方小兵按概率穿带词缀的装备。
    ///
    /// 挂 Mission.SpawnAgent 的 Prefix，改 AgentBuildData 里的那套装备（不会动
    /// CharacterObject.BattleEquipments 这种全局数据，退出战斗就自然恢复）。
    ///
    /// 联机说明：每个客户端各自生成本地模拟的小兵，所以队友看到的装备可能不一样——
    /// 只影响观感和本地伤害计算，不影响服务端结算的战役结果（声望/战利品/伤亡）。
    /// 属于"能接受的不同步"，所以放行；真正的战场数值（暴击/吸血）不在 v0.2 范围内。
    /// </summary>
    internal static class EnemyEquipmentPatch
    {
        private static int _logged;

        public static void Prefix(AgentBuildData agentBuildData)
        {
            try
            {
                Config cfg = AffixLootSubModule.Cfg;
                if (cfg == null || !cfg.EnemyEquipmentEnabled || !AffixCatalog.Loaded || agentBuildData == null)
                {
                    return;
                }

                Mission mission = Mission.Current;
                if (mission == null)
                {
                    return;
                }

                Team team = agentBuildData.AgentTeam;
                Team playerTeam = mission.PlayerTeam;
                if (team == null || playerTeam == null)
                {
                    return;
                }
                if (team.Side == playerTeam.Side)
                {
                    return;
                }

                CharacterObject trooper = agentBuildData.AgentCharacter as CharacterObject;
                if (trooper == null || trooper.IsHero)
                {
                    return;
                }

                Equipment source = agentBuildData.AgentOverridenSpawnEquipment;
                if (source == null)
                {
                    source = trooper.BattleEquipments == null
                        ? null
                        : trooper.BattleEquipments.GetRandomElementInefficiently();
                }
                if (source == null)
                {
                    return;
                }

                Equipment copy = null;
                for (int i = 0; i < 12; i++)
                {
                    EquipmentIndex slot = (EquipmentIndex)i;
                    EquipmentElement element = source.GetEquipmentFromSlot(slot);
                    if (element.Item == null)
                    {
                        continue;
                    }

                    EquipmentElement changed = element;
                    if (!AffixCatalog.TryAffix(ref changed, cfg, cfg.EnemyAffixChance, 0f))
                    {
                        continue;
                    }

                    if (copy == null)
                    {
                        copy = new Equipment(source);
                    }
                    copy.AddEquipmentToSlotWithoutAgent(slot, changed);
                }

                if (copy != null)
                {
                    agentBuildData.Equipment(copy);
                    if (_logged < 5)
                    {
                        _logged++;
                        Log.Info("[enemy] " + trooper.StringId + " 穿上了带词缀的装备（本场第 " + _logged + " 个）");
                    }
                }
            }
            catch (Exception e)
            {
                if (_logged < 5)
                {
                    _logged++;
                    Log.Error("[enemy] 敌人装备上词缀失败: " + e.Message);
                }
            }
        }
    }
}
