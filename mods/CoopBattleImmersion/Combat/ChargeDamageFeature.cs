using System;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion.Combat
{
    /// <summary>
    /// 冲撞伤害倍率：骑马冲撞的最终伤害乘一个可配倍率（默认 1，即原版）。
    /// 只放大攻击方算出来的伤害值，不碰护甲公式，也不区分战役（不乘 RCM 的 2.5）；
    /// 伤害仍由攻击方客户端算、随 Coop 的 Blow 转发给受害方。
    /// </summary>
    internal static class ChargeDamageFeature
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

            HarmonyHandle handle = HarmonyHost.Create("CoopBattleImmersion.charge");
            if (handle == null)
            {
                Log.Warn("[charge] HarmonyHost.Create 返回空，冲撞倍率不装");
                return;
            }

            _harmony = handle;

            Type[] args =
            {
                typeof(AttackInformation).MakeByRefType(),
                typeof(AttackCollisionData).MakeByRefType(),
                typeof(WeaponComponentData),
                typeof(DamageTypes),
                typeof(float),
                typeof(int),
                typeof(bool),
                typeof(int).MakeByRefType(),
                typeof(int).MakeByRefType(),
                typeof(bool).MakeByRefType(),
            };

            bool ok = handle.PatchByNames(typeof(MissionCombatMechanicsHelper), "ComputeBlowDamage",
                args, typeof(ChargePatch), null, "Postfix");

            if (ok)
            {
                Log.Info("[charge] 已挂在 MissionCombatMechanicsHelper.ComputeBlowDamage（冲撞伤害 x"
                    + cfg.ChargeDamageMultiplier.ToString("0.##") + "）");
            }
            else
            {
                Log.Warn("[charge] 挂 ComputeBlowDamage 失败（1.5.7 签名变了？），冲撞倍率不生效");
            }
        }

        internal static class ChargePatch
        {
            private static bool _loggedOnce;

            public static void Postfix(in AttackCollisionData attackCollisionData, ref int inflictedDamage)
            {
                try
                {
                    CombatConfig cfg = Cfg;
                    if (cfg == null || !cfg.ChargeDamageEnabled)
                    {
                        return;
                    }

                    float mult = cfg.ChargeDamageMultiplier;
                    if (mult <= 0f || inflictedDamage <= 0 || !attackCollisionData.IsHorseCharge)
                    {
                        return;
                    }

                    int scaled = (int)Math.Round(inflictedDamage * (double)mult);
                    if (scaled == inflictedDamage)
                    {
                        return;
                    }

                    // 骑枪冲撞本来就可能把伤害压到 0（护甲吃满），倍率不该把 0 变成穿透。
                    if (scaled < 1)
                    {
                        scaled = 1;
                    }

                    if (!_loggedOnce)
                    {
                        _loggedOnce = true;
                        Log.Info("[charge] 首次触发：骑马冲撞伤害 x" + mult.ToString("0.##"));
                    }

                    if (cfg.DebugLog)
                    {
                        Log.Debug("[charge] 冲撞伤害 " + inflictedDamage + " -> " + scaled
                            + " (x" + mult.ToString("0.##") + ")");
                    }

                    inflictedDamage = scaled;
                }
                catch (Exception e)
                {
                    Log.Warn("[charge] postfix 异常: " + e.Message);
                }
            }
        }
    }
}
