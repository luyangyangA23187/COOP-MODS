using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using CoopBridge;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace AffixLoot
{
    /// <summary>其余成员必须转交 _previous；GetGameModel 取列表最后一个，包装类必须追加注册。</summary>
    internal sealed class AffixAgentStatCalculateModel : AgentStatCalculateModel
    {
        private readonly AgentStatCalculateModel _previous;

        public AffixAgentStatCalculateModel(AgentStatCalculateModel previous)
        {
            _previous = previous;
        }

        public override void InitializeAgentStats(Agent agent, Equipment spawnEquipment, AgentDrivenProperties agentDrivenProperties, AgentBuildData agentBuildData)
        {
            _previous.InitializeAgentStats(agent, spawnEquipment, agentDrivenProperties, agentBuildData);
        }

        public override void InitializeMissionEquipment(Agent agent)
        {
            // 装备在这一步才真正挂到 agent 上（InitializeAgentStats 时 agent.Equipment 还读不到旗子），所以生命/弹药等这里再给。
            _previous.InitializeMissionEquipment(agent);
            try
            {
                SyncAmmoBonus(agent);
                SyncHealthBonus(agent);
            }
            catch (Exception e)
            {
                ModelErrors.Report("InitializeMissionEquipment", e);
            }
        }

        public override void UpdateAgentStats(Agent agent, AgentDrivenProperties agentDrivenProperties)
        {
            _previous.UpdateAgentStats(agent, agentDrivenProperties);
            if (agent == null || agentDrivenProperties == null)
            {
                return;
            }

            try
            {
                FormationBonus bonus = FormationBannerAffixes.GetForAgent(agent);
                if (bonus.MoveSpeed > 0f)
                {
                    // 原版 IncreasedTroopMovementSpeed 的写法：把加成 AddFactor 进 MaxSpeedMultiplier（SandboxAgentStatCalculateModel.cs:1590）。
                    ExplainedNumber speed = new ExplainedNumber(agentDrivenProperties.MaxSpeedMultiplier, false, null);
                    bonus.ApplyMoveSpeed(ref speed);
                    agentDrivenProperties.MaxSpeedMultiplier = speed.ResultNumber;
                }

                // 旗手倒下/换人时光环会变，按差值追随（只改一次不叠加）；开局 InitializeMissionEquipment 时大旗多半还没插上，弹药得在这里补。
                SyncAmmoBonus(agent);
                SyncHealthBonus(agent);

                if (!bonus.IsEmpty)
                {
                    DumpProbe(agent, bonus);
                }
            }
            catch (Exception e)
            {
                ModelErrors.Report("UpdateAgentStats", e);
            }
        }

        /// <summary>
        /// 远程伤害：走 GetWeaponDamageMultiplier 而非 InitializeAgentStats 里的 AgentDrivenProperties，因为每次命中都会问，能吃到"旗手倒下/换人"的变化。
        /// </summary>
        public override float GetWeaponDamageMultiplier(Agent agent, WeaponComponentData weapon)
        {
            float result = _previous.GetWeaponDamageMultiplier(agent, weapon);
            if (weapon == null || agent == null)
            {
                return result;
            }

            try
            {
                FormationBonus bonus = FormationBannerAffixes.GetForAgent(agent);
                result = ApplySkillDamageDelta(agent, weapon, bonus, result);

                if (!weapon.IsRangedWeapon || bonus.RangedDamage <= 0f)
                {
                    return result;
                }
                ExplainedNumber damage = new ExplainedNumber(result, false, null);
                bonus.ApplyRangedDamage(ref damage);
                return damage.ResultNumber;
            }
            catch (Exception e)
            {
                ModelErrors.Report("GetWeaponDamageMultiplier", e);
                return result;
            }
        }

        /// <summary>
        /// 熟练度光环对伤害的作用：原版 GetWeaponDamageMultiplier 用 base.GetEffectiveSkill 算，我们加的熟练度穿不进那条路径，
        /// 所以按 DefaultSkillEffects 同一张表把 基础值→基础值+加成 的倍率差补回来。
        /// </summary>
        private float ApplySkillDamageDelta(Agent agent, WeaponComponentData weapon, FormationBonus bonus, float result)
        {
            SkillObject skill = weapon.RelevantSkill;
            float extra = skill == null ? 0f : SkillBonusFor(bonus, skill);
            if (extra <= 0f)
            {
                return result;
            }

            SkillEffect effect = SkillEffectFor(skill);
            if (effect == null)
            {
                return result;
            }

            int baseSkill = _previous.GetEffectiveSkill(agent, skill);
            ExplainedNumber before = new ExplainedNumber(1f, false, null);
            SkillHelper.AddSkillBonusForSkillLevel(effect, ref before, baseSkill);
            ExplainedNumber after = new ExplainedNumber(1f, false, null);
            SkillHelper.AddSkillBonusForSkillLevel(effect, ref after, baseSkill + (int)Math.Round(extra, MidpointRounding.AwayFromZero));
            float reference = before.ResultNumber;
            if (reference <= 0.001f)
            {
                return result;
            }
            return result * (after.ResultNumber / reference);
        }

        private static SkillEffect SkillEffectFor(SkillObject skill)
        {
            if (skill == DefaultSkills.Bow) { return DefaultSkillEffects.BowDamage; }
            // 弩没有伤害类 SkillEffect（DefaultSkillEffects 只有 CrossbowReloadSpeed/Accuracy，原版也没有弩分支），所以弩熟练度只走 GetEffectiveSkill。
            if (skill == DefaultSkills.TwoHanded) { return DefaultSkillEffects.TwoHandedDamage; }
            if (skill == DefaultSkills.OneHanded) { return DefaultSkillEffects.OneHandedDamage; }
            if (skill == DefaultSkills.Polearm) { return DefaultSkillEffects.PolearmDamage; }
            if (skill == DefaultSkills.Throwing) { return DefaultSkillEffects.ThrowingDamage; }
            return null;
        }

        public override float GetEffectiveMaxHealth(Agent agent)
        {
            float result = _previous.GetEffectiveMaxHealth(agent);
            if (agent == null)
            {
                return result;
            }

            try
            {
                FormationBonus bonus = FormationBannerAffixes.GetForAgent(agent);
                if (bonus.Health <= 0f)
                {
                    return result;
                }
                ExplainedNumber health = new ExplainedNumber(result, false, null);
                bonus.ApplyHealth(ref health);
                return health.ResultNumber;
            }
            catch (Exception e)
            {
                ModelErrors.Report("GetEffectiveMaxHealth", e);
                return result;
            }
        }

        private sealed class AppliedHealth
        {
            public float Value;
        }

        private static readonly ConditionalWeakTable<Agent, AppliedHealth> Applied = new ConditionalWeakTable<Agent, AppliedHealth>();

        /// <summary>
        /// 生命上限加成落到血条上（只给士兵，英雄另有战役生命加成）；按"已经给过多少"的差值追随，绝不重复叠加。
        /// </summary>
        private static void SyncHealthBonus(Agent agent)
        {
            if (agent == null || agent.Character == null || agent.Character.IsHero)
            {
                return;
            }

            FormationBonus bonus = FormationBannerAffixes.GetForAgent(agent);
            AppliedHealth state = Applied.GetOrCreateValue(agent);
            float delta = bonus.Health - state.Value;
            if (Math.Abs(delta) < 0.01f)
            {
                return;
            }

            float ratio = agent.HealthLimit > 0f ? agent.Health / agent.HealthLimit : 1f;
            ExplainedNumber limitNumber = new ExplainedNumber(agent.HealthLimit, false, null);
            limitNumber.Add(delta, null, null);
            float limit = limitNumber.ResultNumber;
            if (limit < 1f)
            {
                limit = 1f;
            }
            agent.HealthLimit = limit;
            agent.Health = limit * ratio;
            state.Value = bonus.Health;
        }

        private sealed class AppliedAmmo
        {
            public float Arrow;
            public float Bolt;
            public float Throwing;
        }

        private static readonly ConditionalWeakTable<Agent, AppliedAmmo> AmmoApplied = new ConditionalWeakTable<Agent, AppliedAmmo>();

        private static readonly ConditionalWeakTable<Agent, string> AmmoRecord = new ConditionalWeakTable<Agent, string>();

        /// <summary>有效熟练度的兜底上限：原版技能值上限 330，加上光环最多再 +60，留一点余量防脏数据。</summary>
        private const float SkillCeiling = 420f;

        private static readonly HashSet<int> ProbeLogged = new HashSet<int>();
        private static Mission _probeMission;

        /// <summary>
        /// 补弹药：按差值追随。开局 InitializeMissionEquipment 时大旗往往还没插上，UpdateAgentStats 会再来把差额补上；光环变小也按差值减回去。
        /// </summary>
        private static void SyncAmmoBonus(Agent agent)
        {
            if (agent == null || !agent.IsActive())
            {
                return;
            }

            FormationBonus bonus = FormationBannerAffixes.GetForAgent(agent);
            if (bonus.ArrowAmount <= 0f && bonus.BoltAmount <= 0f && bonus.ThrowingAmount <= 0f)
            {
                return;
            }

            MissionEquipment equipment = agent.Equipment;
            if (equipment == null)
            {
                return;
            }

            AppliedAmmo state;
            if (!AmmoApplied.TryGetValue(agent, out state))
            {
                state = new AppliedAmmo();
                AmmoApplied.Add(agent, state);
            }

            float dArrow = bonus.ArrowAmount - state.Arrow;
            float dBolt = bonus.BoltAmount - state.Bolt;
            float dThrowing = bonus.ThrowingAmount - state.Throwing;
            if (Math.Abs(dArrow) < 0.01f && Math.Abs(dBolt) < 0.01f && Math.Abs(dThrowing) < 0.01f)
            {
                return;
            }

            string record = null;
            for (int i = 0; i < (int)EquipmentIndex.NumPrimaryWeaponSlots; i++)
            {
                MissionWeapon weapon = equipment[(EquipmentIndex)i];
                if (weapon.IsEmpty || weapon.Item == null || weapon.CurrentUsageItem == null)
                {
                    continue;
                }

                float delta;
                switch (weapon.CurrentUsageItem.WeaponClass)
                {
                    case WeaponClass.Arrow:
                    case WeaponClass.SlingStone:
                    case WeaponClass.Cartridge:
                        delta = dArrow;
                        break;
                    case WeaponClass.Bolt:
                        // 弩矢单独一条：齐射只补箭、补给才补弩矢。
                        delta = dBolt;
                        break;
                    case WeaponClass.ThrowingAxe:
                    case WeaponClass.ThrowingKnife:
                    case WeaponClass.Javelin:
                    case WeaponClass.Stone:
                        delta = dThrowing;
                        break;
                    default:
                        continue;
                }
                if (Math.Abs(delta) < 0.01f)
                {
                    continue;
                }

                int before = weapon.Amount;
                int amount = (int)Math.Round(before + delta, MidpointRounding.AwayFromZero);
                if (amount < 0)
                {
                    amount = 0;
                }
                if (amount > short.MaxValue)
                {
                    amount = short.MaxValue;
                }
                equipment.SetAmountOfSlot((EquipmentIndex)i, (short)amount, false);

                record = (record == null ? string.Empty : record + "; ")
                    + weapon.CurrentUsageItem.WeaponClass + " 槽" + i + " " + before + "→" + amount;
            }

            if (record != null)
            {
                AmmoRecord.Remove(agent);
                AmmoRecord.Add(agent, record);
            }

            state.Arrow = bonus.ArrowAmount;
            state.Bolt = bonus.BoltAmount;
            state.Throwing = bonus.ThrowingAmount;
        }

        private void DumpProbe(Agent agent, FormationBonus bonus)
        {
            try
            {
                Formation formation = agent.Formation;
                Mission mission = Mission.Current;
                if (formation == null || mission == null)
                {
                    return;
                }
                if (!ReferenceEquals(mission, _probeMission))
                {
                    _probeMission = mission;
                    ProbeLogged.Clear();
                }

                int key = (int)formation.FormationIndex + (formation.Team == null ? 0 : formation.Team.TeamIndex * 64);
                if (!ProbeLogged.Add(key))
                {
                    return;
                }

                StringBuilder text = new StringBuilder();
                text.Append("[banner-affix] 实测快照 编队=").Append(formation.FormationIndex);
                text.Append(" 样本=#").Append(agent.Index);
                text.Append(" 人数=").Append(formation.CountOfUnits);
                AppendSkillProbe(text, agent, DefaultSkills.Bow, "弓");
                AppendSkillProbe(text, agent, DefaultSkills.Crossbow, "弩");
                AppendSkillProbe(text, agent, DefaultSkills.Throwing, "投掷");
                AppendSkillProbe(text, agent, DefaultSkills.OneHanded, "单手");
                AppendSkillProbe(text, agent, DefaultSkills.TwoHanded, "双手");
                AppendSkillProbe(text, agent, DefaultSkills.Polearm, "长杆");
                AppendSkillProbe(text, agent, DefaultSkills.Riding, "骑术");

                string ammo;
                if (!AmmoRecord.TryGetValue(agent, out ammo))
                {
                    ammo = "无";
                }
                text.Append(" 弹药=").Append(ammo);

                AgentDrivenProperties driven = agent.AgentDrivenProperties;
                if (driven != null)
                {
                    float speed = driven.MaxSpeedMultiplier;
                    text.Append(" 移速倍率=").Append(speed.ToString("0.###"));
                    if (bonus.MoveSpeed > 0f)
                    {
                        text.Append("(原").Append((speed / (1f + bonus.MoveSpeed)).ToString("0.###")).Append(")");
                    }
                }

                float limit = agent.HealthLimit;
                text.Append(" 生命上限=").Append(limit.ToString("0.#"));
                if (bonus.Health > 0f)
                {
                    text.Append("(原").Append((limit - bonus.Health).ToString("0.#")).Append(")");
                }

                Log.Info(text.ToString());
            }
            catch (Exception e)
            {
                ModelErrors.Report("DumpProbe", e);
            }
        }

        private void AppendSkillProbe(StringBuilder text, Agent agent, SkillObject skill, string label)
        {
            int effective = GetEffectiveSkill(agent, skill);
            int previous = _previous.GetEffectiveSkill(agent, skill);
            text.Append(" ").Append(label).Append("=").Append(effective);
            if (effective != previous)
            {
                text.Append("(原").Append(previous).Append(")");
            }
        }

        public override float GetDifficultyModifier()
        {
            return _previous.GetDifficultyModifier();
        }

        public override bool CanAgentRideMount(Agent agent, Agent targetMount)
        {
            return _previous.CanAgentRideMount(agent, targetMount);
        }

        public override float GetEquipmentStealthBonus(Agent agent)
        {
            return _previous.GetEquipmentStealthBonus(agent);
        }

        public override float GetSneakAttackMultiplier(Agent agent, WeaponComponentData weapon)
        {
            return _previous.GetSneakAttackMultiplier(agent, weapon);
        }

        public override float GetKnockBackResistance(Agent agent)
        {
            return _previous.GetKnockBackResistance(agent);
        }

        public override float GetKnockDownResistance(Agent agent, StrikeType strikeType = StrikeType.Invalid)
        {
            return _previous.GetKnockDownResistance(agent, strikeType);
        }

        public override float GetDismountResistance(Agent agent)
        {
            return _previous.GetDismountResistance(agent);
        }

        public override float GetBreatheHoldMaxDuration(Agent agent, float baseBreatheHoldMaxDuration)
        {
            return _previous.GetBreatheHoldMaxDuration(agent, baseBreatheHoldMaxDuration);
        }
        // 以下 7 个是原版非抽象虚方法，SandboxAgentStatCalculateModel 都有重写；必须透传，否则掉回 AgentStatCalculateModel 的空实现（准度、环境速度、护甲负重、镜头缩放全变默认值）。

        public override int GetEffectiveSkill(Agent agent, SkillObject skill)
        {
            int result = _previous.GetEffectiveSkill(agent, skill);
            if (agent == null || skill == null)
            {
                return result;
            }

            try
            {
                FormationBonus bonus = FormationBannerAffixes.GetForAgent(agent);
                float extra = SkillBonusFor(bonus, skill);
                if (extra == 0f)
                {
                    return result;
                }

                ExplainedNumber number = new ExplainedNumber(result, false, null);
                bonus.ApplySkill(ref number, extra);
                float value = number.ResultNumber;
                // 原版不封顶（队长 perk 能把有效熟练度顶到 330 以上）；夹到 330 会把光环吃掉。
                if (value > SkillCeiling)
                {
                    value = SkillCeiling;
                }
                if (value < 0f)
                {
                    value = 0f;
                }
                return (int)Math.Round(value, MidpointRounding.AwayFromZero);
            }
            catch (Exception e)
            {
                ModelErrors.Report("GetEffectiveSkill", e);
                return result;
            }
        }

        public override int GetEffectiveSkillForWeapon(Agent agent, WeaponComponentData weapon)
        {
            if (weapon == null || weapon.RelevantSkill == null)
            {
                return _previous.GetEffectiveSkillForWeapon(agent, weapon);
            }
            return GetEffectiveSkill(agent, weapon.RelevantSkill);
        }

        public override float GetWeaponInaccuracy(Agent agent, WeaponComponentData weapon, int weaponSkill)
        {
            return _previous.GetWeaponInaccuracy(agent, weapon, weaponSkill);
        }

        public override float GetInteractionDistance(Agent agent)
        {
            return _previous.GetInteractionDistance(agent);
        }

        public override float GetMaxCameraZoom(Agent agent)
        {
            return _previous.GetMaxCameraZoom(agent);
        }

        public override string GetMissionDebugInfoForAgent(Agent agent)
        {
            return _previous.GetMissionDebugInfoForAgent(agent);
        }

        public override float GetEffectiveArmorEncumbrance(Agent agent, Equipment equipment)
        {
            return _previous.GetEffectiveArmorEncumbrance(agent, equipment);
        }

        public override float GetEnvironmentSpeedFactor(Agent agent)
        {
            return _previous.GetEnvironmentSpeedFactor(agent);
        }

        public override bool HasHeavyArmor(Agent agent)
        {
            return _previous.HasHeavyArmor(agent);
        }

        public override void InitializeAgentStatsAfterDeploymentFinished(Agent agent)
        {
            _previous.InitializeAgentStatsAfterDeploymentFinished(agent);
        }

        public override void InitializeMissionEquipmentAfterDeploymentFinished(Agent agent)
        {
            _previous.InitializeMissionEquipmentAfterDeploymentFinished(agent);
        }

        public override float GetDetachmentCostMultiplierOfAgent(Agent agent, IDetachment detachment)
        {
            return _previous.GetDetachmentCostMultiplierOfAgent(agent, detachment);
        }

        private static float SkillBonusFor(FormationBonus bonus, SkillObject skill)
        {
            if (skill == DefaultSkills.Bow) { return bonus.BowSkill; }
            if (skill == DefaultSkills.Crossbow) { return bonus.CrossbowSkill; }
            if (skill == DefaultSkills.TwoHanded) { return bonus.TwoHandedSkill; }
            if (skill == DefaultSkills.OneHanded) { return bonus.OneHandedSkill; }
            if (skill == DefaultSkills.Polearm) { return bonus.PolearmSkill; }
            if (skill == DefaultSkills.Throwing) { return bonus.ThrowingSkill; }
            if (skill == DefaultSkills.Riding) { return bonus.RidingSkill; }
            return 0f;
        }
    }
}
