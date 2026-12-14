using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion.Combat
{
    /// <summary>
    /// 骑枪破盾击倒：盾被一击撞碎时把本人撞倒一次。
    /// 只在「盾的主人就是本机玩家」时触发，所以每个客户端各自管自己的身体，不会重复击倒。
    /// 真正的击倒在下一帧的 OnMissionTick 里做，避免在护甲结算/网络应用回调里再进 RegisterBlow。
    /// </summary>
    internal static class CouchBreakFeature
    {
        private static readonly List<Hit> Queue = new List<Hit>();
        private static readonly object Gate = new object();

        private static readonly List<int> Watching = new List<int>();

        private static HarmonyHandle _harmony;
        private static float _lastKnockTime = -1000f;
        private static float _watchUntil;
        private static bool _loggedOnce;
        private static bool _reportedFall;

        internal static CombatConfig Cfg;

        internal struct Hit
        {
            public Agent Victim;
            public EquipmentIndex Slot;
            public int Damage;
        }

        public static void Install(CombatConfig cfg)
        {
            Cfg = cfg;

            if (_harmony != null)
            {
                return;
            }

            HarmonyHandle handle = HarmonyHost.Create("CoopBattleImmersion.couchbreak");
            if (handle == null)
            {
                Log.Warn("[couch] HarmonyHost.Create 返回空，骑枪破盾击倒不装");
                return;
            }

            _harmony = handle;

            bool ok = handle.PatchByNames(typeof(Agent), "OnShieldDamaged",
                new[] { typeof(EquipmentIndex), typeof(int) },
                typeof(ShieldDamagePatch), null, "Postfix");

            if (ok)
            {
                Log.Info("[couch] 已挂在 Agent.OnShieldDamaged（盾被骑枪撞碎会把本人撞倒）");
            }
            else
            {
                Log.Warn("[couch] 挂 Agent.OnShieldDamaged 失败（1.5.7 签名变了？），骑枪破盾击倒不生效");
            }
        }

        internal static class ShieldDamagePatch
        {
            public static void Postfix(Agent __instance, EquipmentIndex slotIndex, int inflictedDamage)
            {
                try
                {
                    CombatConfig cfg = Cfg;
                    if (cfg == null || !cfg.CouchBreakEnabled || __instance == null)
                    {
                        return;
                    }

                    Mission mission = Mission.Current;
                    if (mission == null || !__instance.IsHuman)
                    {
                        return;
                    }

                    // 只认本机玩家的身体：远端玩家的盾伤也会在本机播一次，不能替别人击倒。
                    if (mission.MainAgent != __instance)
                    {
                        return;
                    }

                    if (inflictedDamage <= 0)
                    {
                        return;
                    }

                    Hit hit = new Hit();
                    hit.Victim = __instance;
                    hit.Slot = slotIndex;
                    hit.Damage = inflictedDamage;

                    lock (Gate)
                    {
                        Queue.Add(hit);
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("[couch] postfix 异常: " + e.Message);
                }
            }
        }

        /// <summary>在游戏线程每帧排空队列；由 CombatFeedbackBehavior 调用。</summary>
        public static void Flush()
        {
            ProbeFallenAction();

            Hit[] batch;
            lock (Gate)
            {
                if (Queue.Count == 0)
                {
                    return;
                }
                batch = Queue.ToArray();
                Queue.Clear();
            }

            for (int i = 0; i < batch.Length; i++)
            {
                try
                {
                    TryKnockDown(batch[i]);
                }
                catch (Exception e)
                {
                    Log.Warn("[couch] 击倒失败: " + e.Message);
                }
            }
        }

        /// <summary>
        /// 看被打那一端有没有真的进入倒地动作：Coop 每帧广播本机 Agent 的动作通道，
        /// 只要这里读到 Fall，其他玩家端就会跟着播同一段倒地动画。
        /// </summary>
        private static void ProbeFallenAction()
        {
            if (Watching.Count == 0)
            {
                return;
            }

            Mission mission = Mission.Current;
            if (mission == null || mission.CurrentTime > _watchUntil)
            {
                Watching.Clear();
                return;
            }

            for (int i = Watching.Count - 1; i >= 0; i--)
            {
                Agent agent = FindByIndex(mission, Watching[i]);
                if (agent == null || !agent.IsActive())
                {
                    Watching.RemoveAt(i);
                    continue;
                }

                Agent.ActionCodeType type = agent.GetCurrentActionType(0);
                if (type != Agent.ActionCodeType.Fall && type != Agent.ActionCodeType.StrikeKnockBack)
                {
                    continue;
                }

                Watching.RemoveAt(i);
                if (!_reportedFall)
                {
                    _reportedFall = true;
                    Log.Info("[couch] 击倒已进入 " + type + " 动作通道，Coop 会把它广播给其他玩家");
                }
            }
        }

        private static Agent FindByIndex(Mission mission, int agentIndex)
        {
            foreach (Agent agent in mission.Agents)
            {
                if (agent != null && agent.Index == agentIndex)
                {
                    return agent;
                }
            }
            return null;
        }

        public static void Clear()
        {
            Watching.Clear();
            _lastKnockTime = -1000f;
            _watchUntil = 0f;
            lock (Gate)
            {
                Queue.Clear();
            }
        }

        private static void TryKnockDown(Hit hit)
        {
            CombatConfig cfg = Cfg;
            Mission mission = Mission.Current;
            if (cfg == null || mission == null || !cfg.CouchBreakEnabled)
            {
                return;
            }

            Agent victim = hit.Victim;
            if (victim == null || !victim.IsActive() || !victim.IsHuman || victim.MountAgent != null)
            {
                return;
            }

            if (mission.MainAgent != victim || victim.Health <= 2f)
            {
                return;
            }

            if (mission.CurrentTime - _lastKnockTime < cfg.CouchCooldown)
            {
                return;
            }

            bool shieldGone = false;
            try
            {
                shieldGone = victim.Equipment == null || victim.Equipment[hit.Slot].IsEmpty;
            }
            catch
            {
                shieldGone = false;
            }

            bool broken = hit.Damage >= cfg.CouchMinShieldDamage || shieldGone;
            if (!broken)
            {
                if (cfg.DebugLog)
                {
                    Log.Debug("[couch] 盾伤 " + hit.Damage + " 未达阈值 " + cfg.CouchMinShieldDamage + "，不击倒");
                }
                return;
            }

            Agent rider = FindMountedEnemy(victim, cfg.CouchRadius);
            if (rider == null && cfg.CouchRequireMountedEnemy)
            {
                if (cfg.DebugLog)
                {
                    Log.Debug("[couch] 盾碎（" + hit.Damage + "）但 " + cfg.CouchRadius.ToString("0.#") + " 米内没有骑马敌人，不击倒");
                }
                return;
            }

            _lastKnockTime = mission.CurrentTime;
            ApplyKnockDown(victim, rider, hit.Damage, shieldGone);
        }

        private static Agent FindMountedEnemy(Agent victim, float radius)
        {
            Mission mission = Mission.Current;
            if (mission == null)
            {
                return null;
            }

            Agent best = null;
            float bestDistance = radius;

            foreach (Agent other in mission.Agents)
            {
                if (other == null || other == victim || !other.IsActive() || !other.IsHuman)
                {
                    continue;
                }

                if (other.Team == null || victim.Team == null || !other.Team.IsEnemyOf(victim.Team))
                {
                    continue;
                }

                if (!other.HasMount || other.MountAgent == null)
                {
                    continue;
                }

                float distance = (other.Position - victim.Position).Length;
                if (distance > radius)
                {
                    continue;
                }

                // 压枪的骑手优先：那就是撞碎盾的那个人。
                if (other.IsDoingPassiveAttack)
                {
                    return other;
                }

                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = other;
                }
            }

            return best;
        }

        private static void ApplyKnockDown(Agent victim, Agent rider, int shieldDamage, bool shieldGone)
        {
            Blow blow = new Blow(rider != null ? rider.Index : -1);
            blow.DamageType = DamageTypes.Blunt;
            blow.BoneIndex = victim.Monster.ThoraxLookDirectionBoneIndex;
            blow.VictimBodyPart = BoneBodyPartType.Chest;
            blow.GlobalPosition = victim.Position;

            Vec3 direction = rider != null ? victim.Position - rider.Position : victim.LookDirection;
            if (direction.LengthSquared < 1e-4f)
            {
                direction = Vec3.Up;
            }
            blow.Direction = direction.NormalizedCopy();
            blow.SwingDirection = blow.Direction;
            blow.BaseMagnitude = 30f;
            blow.InflictedDamage = 1;
            blow.DamageCalculated = true;
            blow.BlowFlag = BlowFlags.KnockDown | BlowFlags.NoSound;
            blow.AttackType = AgentAttackType.Standard;
            blow.DefenderStunPeriod = 1f;
            blow.AttackerStunPeriod = 0f;
            blow.WeaponRecord.FillAsMeleeBlow(null, null, -1, (sbyte)(-1));

            AttackCollisionData collisionData = AttackCollisionData.GetAttackCollisionDataForDebugPurpose(
                _attackBlockedWithShield: false,
                _correctSideShieldBlock: false,
                _isAlternativeAttack: false,
                _isColliderAgent: true,
                _collidedWithShieldOnBack: false,
                _isMissile: false,
                _isMissileBlockedWithWeapon: false,
                _missileHasPhysics: false,
                _entityExists: false,
                _thrustTipHit: false,
                _missileGoneUnderWater: false,
                _missileGoneOutOfBorder: false,
                collisionResult: CombatCollisionResult.Blocked,
                affectorWeaponSlotOrMissileIndex: -1,
                StrikeType: 0,
                DamageType: (int)DamageTypes.Blunt,
                CollisionBoneIndex: blow.BoneIndex,
                VictimHitBodyPart: BoneBodyPartType.Chest,
                AttackBoneIndex: (sbyte)(-1),
                AttackDirection: Agent.UsageDirection.AttackDown,
                PhysicsMaterialIndex: -1,
                CollisionHitResultFlags: (CombatHitResultFlags)0,
                AttackProgress: 0.3f,
                CollisionDistanceOnWeapon: 0.8f,
                AttackerStunPeriod: 0f,
                DefenderStunPeriod: 0f,
                MissileTotalDamage: 0f,
                MissileInitialSpeed: 0f,
                ChargeVelocity: 0f,
                FallSpeed: 0f,
                WeaponRotUp: Vec3.Up,
                _weaponBlowDir: blow.Direction,
                CollisionGlobalPosition: blow.GlobalPosition,
                MissileVelocity: Vec3.Zero,
                MissileStartingPosition: Vec3.Zero,
                VictimAgentCurVelocity: Vec3.Zero,
                GroundNormal: Vec3.Up);

            float healthBefore = victim.Health;
            victim.RegisterBlow(blow, in collisionData);
            // 击倒动画要靠 1 点伤害才会播；这里立刻还原，别让本机生命比别的客户端少一点。
            victim.Health = healthBefore;

            Mission current = Mission.Current;
            Watching.Add(victim.Index);
            _watchUntil = (current != null ? current.CurrentTime : 0f) + 1.5f;

            if (!_loggedOnce)
            {
                _loggedOnce = true;
                Log.Info("[couch] 首次触发：盾被撞碎后本人被击倒（盾伤 " + shieldDamage + (shieldGone ? "，盾已碎" : string.Empty) + "）");
            }
            if (Cfg != null && Cfg.DebugLog)
            {
                Log.Debug("[couch] 击倒 rider=" + (rider != null ? rider.Name : "<none>")
                    + " shieldDamage=" + shieldDamage
                    + " shieldGone=" + shieldGone);
            }
        }
    }
}
