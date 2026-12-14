using System;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion.Combat
{
    /// <summary>
    /// 长杆刺击破防（Realistic Combat Adjustments 的规则）：刺击被格挡时，长杆类武器可以把盾/兵器格挡打穿。
    /// 判定用确定性哈希而不是 Random：同一击在攻击方与受害方客户端会算出同一个结论。
    /// 只改引擎的 crushedThrough，伤害仍由攻击方客户端算、走 Coop 的既有伤害路由。
    /// </summary>
    internal static class SpearCrushFeature
    {
        private static HarmonyHandle _harmony;
        private static bool _loggedOnce;
        internal static CombatConfig Cfg;

        private static readonly Type[] Signature =
        {
            typeof(Agent), typeof(Agent), typeof(CombatCollisionResult), typeof(int), typeof(bool),
            typeof(StrikeType), typeof(Agent.UsageDirection), typeof(float), typeof(float),
            typeof(bool), typeof(bool), typeof(bool),
            typeof(float).MakeByRefType(), typeof(float).MakeByRefType(),
            typeof(bool).MakeByRefType(), typeof(bool).MakeByRefType(),
        };

        public static void Install(CombatConfig cfg)
        {
            Cfg = cfg;

            if (_harmony != null)
            {
                return;
            }

            HarmonyHandle handle = HarmonyHost.Create("CoopBattleImmersion.spearcrush");
            if (handle == null)
            {
                Log.Warn("[crush] HarmonyHost.Create 返回空，长杆刺击破防不装");
                return;
            }

            _harmony = handle;

            bool ok = handle.PatchByNames(typeof(MissionCombatMechanicsHelper), "GetDefendCollisionResults",
                Signature, typeof(CrushPatch), null, "Postfix");

            if (ok)
            {
                Log.Info("[crush] 已挂在 MissionCombatMechanicsHelper.GetDefendCollisionResults（长杆刺击可破防）");
            }
            else
            {
                Log.Warn("[crush] 挂 GetDefendCollisionResults 失败（1.5.7 签名变了？），长杆刺击破防不生效");
            }
        }

        internal static class CrushPatch
        {
            public static void Postfix(Agent attackerAgent, Agent defenderAgent, CombatCollisionResult collisionResult,
                StrikeType strikeType, float attackProgress, int attackerWeaponSlotIndex, ref bool crushedThrough)
            {
                try
                {
                    CombatConfig cfg = Cfg;
                    if (cfg == null || !cfg.SpearCrushEnabled || crushedThrough)
                    {
                        return;
                    }

                    if (strikeType != StrikeType.Thrust || collisionResult != CombatCollisionResult.Blocked)
                    {
                        return;
                    }

                    if (attackerAgent == null || defenderAgent == null || Mission.Current == null)
                    {
                        return;
                    }

                    WeaponClass weaponClass = GetWeaponClass(attackerAgent, attackerWeaponSlotIndex);
                    if (!IsPolearm(weaponClass))
                    {
                        return;
                    }

                    bool shieldBlocked;
                    WeaponClass shieldClass;
                    GetDefenderBlock(defenderAgent, out shieldBlocked, out shieldClass);

                    int chance;
                    if (shieldBlocked)
                    {
                        chance = shieldClass == WeaponClass.LargeShield
                            ? cfg.SpearCrushLargeShieldChance
                            : cfg.SpearCrushShieldChance;
                    }
                    else
                    {
                        if (!cfg.SpearCrushVsWeaponBlock)
                        {
                            return;
                        }
                        chance = 100;
                    }

                    int roll = Roll(attackerAgent, defenderAgent, attackProgress);
                    if (roll >= chance)
                    {
                        if (cfg.DebugLog)
                        {
                            Log.Debug("[crush] 掷点 " + roll + " >= " + chance + "，这一下不破防（盾格挡=" + shieldBlocked + "）");
                        }
                        return;
                    }

                    crushedThrough = true;

                    if (!_loggedOnce)
                    {
                        _loggedOnce = true;
                        Log.Info("[crush] 首次触发：长杆刺击破防（盾格挡=" + shieldBlocked
                            + "，盾类=" + shieldClass + "，掷点 " + roll + "/" + chance + "）");
                    }
                    if (cfg.DebugLog)
                    {
                        Log.Debug("[crush] 破防 weapon=" + weaponClass + " shield=" + shieldClass
                            + " roll=" + roll + "/" + chance + " progress=" + attackProgress.ToString("0.00"));
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("[crush] postfix 异常: " + e.Message);
                }
            }

            private static WeaponClass GetWeaponClass(Agent attacker, int slotIndex)
            {
                try
                {
                    if (slotIndex < 0 || slotIndex >= (int)EquipmentIndex.NumAllWeaponSlots)
                    {
                        return WeaponClass.Undefined;
                    }

                    MissionWeapon weapon = attacker.Equipment[(EquipmentIndex)slotIndex];
                    if (weapon.IsEmpty || weapon.CurrentUsageItem == null)
                    {
                        return WeaponClass.Undefined;
                    }

                    return weapon.CurrentUsageItem.WeaponClass;
                }
                catch
                {
                    return WeaponClass.Undefined;
                }
            }

            private static void GetDefenderBlock(Agent defender, out bool shieldBlocked, out WeaponClass shieldClass)
            {
                shieldBlocked = false;
                shieldClass = WeaponClass.Undefined;

                try
                {
                    EquipmentIndex offhand = defender.GetOffhandWieldedItemIndex();
                    if (offhand == EquipmentIndex.None)
                    {
                        return;
                    }

                    MissionWeapon weapon = defender.Equipment[offhand];
                    if (weapon.IsEmpty || weapon.CurrentUsageItem == null || !weapon.CurrentUsageItem.IsShield)
                    {
                        return;
                    }

                    shieldBlocked = true;
                    shieldClass = weapon.CurrentUsageItem.WeaponClass;
                }
                catch
                {
                    shieldBlocked = false;
                }
            }

            private static bool IsPolearm(WeaponClass weaponClass)
            {
                return weaponClass == WeaponClass.OneHandedPolearm
                    || weaponClass == WeaponClass.TwoHandedPolearm
                    || weaponClass == WeaponClass.LowGripPolearm
                    || weaponClass == WeaponClass.Javelin;
            }

            /// <summary>
            /// 0..99 的确定性掷点：只依赖双方角色 id 与攻击进度，两个客户端对同一击得到同一个值。
            /// </summary>
            private static int Roll(Agent attacker, Agent defender, float attackProgress)
            {
                uint hash = 2166136261u;
                hash = Mix(hash, CharacterId(attacker));
                hash = Mix(hash, CharacterId(defender));
                hash = Mix(hash, (uint)(Clamp(attackProgress, 0f, 1f) * 1000f));
                return (int)(hash % 100u);
            }

            private static string CharacterId(Agent agent)
            {
                try
                {
                    Agent origin = agent;
                    if (agent.IsMount && agent.RiderAgent != null)
                    {
                        origin = agent.RiderAgent;
                    }

                    if (origin.Character != null && !string.IsNullOrEmpty(origin.Character.StringId))
                    {
                        return origin.Character.StringId;
                    }
                }
                catch
                {
                    // 退回索引：跨客户端可能不同，但至少同端稳定。
                }

                return "idx:" + agent.Index;
            }

            private static uint Mix(uint hash, string text)
            {
                if (string.IsNullOrEmpty(text))
                {
                    return Mix(hash, 0u);
                }

                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash *= 16777619u;
                }
                return hash;
            }

            private static uint Mix(uint hash, uint value)
            {
                hash ^= value;
                hash *= 16777619u;
                return hash;
            }

            private static float Clamp(float value, float min, float max)
            {
                return value < min ? min : (value > max ? max : value);
            }
        }
    }
}
