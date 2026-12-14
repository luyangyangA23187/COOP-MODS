using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion.Combat
{
    /// <summary>
    /// 震荡硬直：重击被护甲完全吃住（伤害 0）时给身体一次受击硬直动作。
    /// 只改这一击的 InflictedDamage，不改护甲链；掉的血在同一次调用里还原。
    /// </summary>
    internal static class StaggerFeature
    {
        private static HarmonyHandle _harmony;
        internal static CombatConfig Cfg;

        public static void Install(CombatConfig cfg)
        {
            Cfg = cfg;

            if (_harmony != null)
            {
                return;
            }

            HarmonyHandle handle = HarmonyHost.Create("CoopBattleImmersion.stagger");
            if (handle == null)
            {
                Log.Warn("[stagger] HarmonyHost.Create 返回空，震荡硬直不装");
                return;
            }

            _harmony = handle;

            bool ok = handle.PatchByNames(typeof(Agent), "HandleBlow",
                new[] { typeof(Blow).MakeByRefType(), typeof(AttackCollisionData).MakeByRefType() },
                typeof(StaggerPatch), "Prefix", "Postfix");

            if (ok)
            {
                Log.Info("[stagger] 已挂在 Agent.HandleBlow（头部/颈部伤害为 0 的力大命中会晃一下）");
            }
            else
            {
                Log.Warn("[stagger] 挂 Agent.HandleBlow 失败（1.5.7 签名变了？），震荡硬直不生效");
            }
        }

        public static void Clear()
        {
            StaggerPatch.Clear();
        }

        internal static class StaggerPatch
        {
            private static readonly Dictionary<int, float> Cooldowns = new Dictionary<int, float>();
            private static bool _loggedOnce;

            internal static void Clear()
            {
                Cooldowns.Clear();
            }

            public static void Prefix(Agent __instance, ref Blow b, out float __state)
            {
                __state = -1f;

                try
                {
                    CombatConfig cfg = Cfg;
                    if (cfg == null || !cfg.StaggerEnabled || __instance == null)
                    {
                        return;
                    }

                    Mission mission = Mission.Current;
                    if (mission == null || mission.MainAgent != __instance)
                    {
                        return;
                    }

                    if (!__instance.IsHuman || __instance.MountAgent != null)
                    {
                        return;
                    }

                    // 有真实伤害时不接管：原版已经会播硬直。
                    if (b.InflictedDamage > 0)
                    {
                        return;
                    }

                    if (b.VictimBodyPart != BoneBodyPartType.Head && b.VictimBodyPart != BoneBodyPartType.Neck)
                    {
                        return;
                    }

                    if (b.BaseMagnitude < cfg.StaggerShockThreshold)
                    {
                        return;
                    }

                    // 残血不接管：硬直要 1 点伤害才能播，可能直接把人打死。
                    if (__instance.Health <= 2f)
                    {
                        return;
                    }

                    float now = mission.CurrentTime;
                    float last;
                    if (Cooldowns.TryGetValue(__instance.Index, out last) && now - last < cfg.StaggerCooldown)
                    {
                        return;
                    }

                    Cooldowns[__instance.Index] = now;
                    __state = __instance.Health;
                    b.InflictedDamage = 1;

                    if (!_loggedOnce)
                    {
                        _loggedOnce = true;
                        Log.Info("[stagger] 首次触发：头部/颈部被完全卸力的一击会播受击硬直");
                    }
                    if (cfg.DebugLog)
                    {
                        Log.Debug("[stagger] 触发 magnitude=" + b.BaseMagnitude.ToString("0.0")
                            + " part=" + b.VictimBodyPart);
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("[stagger] prefix 异常: " + e);
                }
            }

            public static void Postfix(Agent __instance, float __state)
            {
                if (__state < 0f)
                {
                    return;
                }

                try
                {
                    if (__instance != null)
                    {
                        __instance.Health = __state;
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("[stagger] 还原生命失败: " + e);
                }
            }
        }
    }
}
