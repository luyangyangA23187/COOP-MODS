using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>
    /// 只能改 AgentBuildData，不能动 CharacterObject.BattleEquipments 全局数据。
    /// 联机客户端各自生成本地小兵，装备差异只影响本地观感与伤害计算，不影响服务端战役结算。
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
