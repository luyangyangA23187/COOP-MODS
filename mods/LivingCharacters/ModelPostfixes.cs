using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace LivingCharacters
{
    /// <summary>
    /// 三个「界面上会显示出来」的数字：部队工资、带兵上限、加入军团的影响力成本。
    ///
    /// **这三个必须双端都挂**：服务端算实际扣多少，客户端算界面显示多少，
    /// 只挂一边就会出现「显示 120 实际扣 90」。公式同在这一份代码里，所以两边结果一致。
    /// 服务端由 <c>Server\PersonalityHooks.cs</c> 挂，客户端由
    /// <c>Client\LocalModelPatches.cs</c> 挂（客户端走反射版 Harmony）。
    ///
    /// 数值照抄 PM：`PartyWagePatch` / `PartySizeLimitPatch` / `PartyInfluenceCostPatch`。
    /// PM 在这三处还会乘「王国性格气候」，我们没有那套系统，跳过。
    /// </summary>
    internal static class ModelPostfixes
    {
        /// <summary>`DefaultPartyWageModel.GetTotalWage` 后置。</summary>
        public static void WagePostfix(MobileParty mobileParty, ref ExplainedNumber __result)
        {
            try
            {
                if (!Ready(Config.Current.AiWage))
                {
                    return;
                }

                Hero leader = EffectiveLeader(mobileParty);
                if (leader == null)
                {
                    return;
                }

                float mod = PersonalityModifiers.SafetyClamp(
                    PersonalityModifiers.Wage(PersonalityCalculator.Compute(leader),
                        Config.Current.PersonalityWeight),
                    Config.Current.AiMaxDelta);
                if (Math.Abs(mod - 1f) < 0.005f)
                {
                    return;
                }

                __result.Add(__result.ResultNumber * (mod - 1f), new TextObject("性格持家"));
                if (AiLog.Allow("工资|" + Id(leader)))
                {
                    Log.Info("[ai] 工资 " + Name(leader) + " x" + F(mod));
                }
            }
            catch (Exception e)
            {
                Log.Error("[ai] 工资后置失败", e);
            }
        }

        /// <summary>`DefaultPartySizeLimitModel.GetPartyMemberSizeLimit` 后置。</summary>
        public static void SizeLimitPostfix(PartyBase party, ref ExplainedNumber __result)
        {
            try
            {
                if (!Ready(Config.Current.AiSizeLimit))
                {
                    return;
                }

                Hero leader = party == null ? null : party.LeaderHero;
                if (leader == null)
                {
                    return;
                }

                // PM 在这里还乘了 0.5 的权重（GlobalInfluenceMultiplier * 0.5）。
                float raw = PersonalityModifiers.Recruitment(
                    PersonalityCalculator.Compute(leader), Config.Current.PersonalityWeight);
                float mod = 1f + (raw - 1f) * 0.5f;
                mod = PersonalityModifiers.SafetyClamp(mod, Config.Current.AiMaxDelta);
                if (Math.Abs(mod - 1f) < 0.005f)
                {
                    return;
                }

                __result.Add(__result.ResultNumber * (mod - 1f), new TextObject("性格带兵"));
                if (AiLog.Allow("带兵上限|" + Id(leader)))
                {
                    Log.Info("[ai] 带兵上限 " + Name(leader) + " x" + F(mod));
                }
            }
            catch (Exception e)
            {
                Log.Error("[ai] 带兵上限后置失败", e);
            }
        }

        /// <summary>`DefaultArmyManagementCalculationModel.CalculatePartyInfluenceCost` 后置。</summary>
        public static void InfluenceCostPostfix(MobileParty armyLeaderParty, MobileParty party,
            ref int __result)
        {
            try
            {
                if (!Ready(Config.Current.AiInfluenceCost) || __result <= 0 || party == null)
                {
                    return;
                }

                Hero leader = party.LeaderHero;
                if (leader == null)
                {
                    return;
                }

                int original = __result;
                float mod = PersonalityModifiers.SafetyClamp(
                    PersonalityModifiers.JoinArmyCost(PersonalityCalculator.Compute(leader),
                        Config.Current.PersonalityWeight),
                    Config.Current.AiMaxDelta);

                // PM 的用法是「除」：越忠诚越便宜。
                if (mod > 1f)
                {
                    __result = (int)(__result / mod);
                }

                // 围城中的军团再打 6 折（PM 原值）。
                bool besieging = false;
                try
                {
                    besieging = armyLeaderParty != null && armyLeaderParty.Army != null
                        && armyLeaderParty.Army.ArmyType == Army.ArmyTypes.Besieger;
                }
                catch
                {
                    besieging = false;
                }
                if (besieging)
                {
                    __result = (int)(__result * 0.6f);
                }

                if (__result < 1 && original >= 1)
                {
                    __result = 1;
                }

                if (__result != original && AiLog.Allow("军团影响力|" + Id(leader)))
                {
                    Log.Info("[ai] 军团影响力 " + Name(leader) + " " + original + " -> " + __result);
                }
            }
            catch (Exception e)
            {
                Log.Error("[ai] 军团影响力后置失败", e);
            }
        }

        // ---- 小工具 ----

        private static bool Ready(bool domainOn)
        {
            return Config.Current.Enable && Config.Current.AiEnable && domainOn;
        }

        /// <summary>军团里取军团长，否则取队伍领袖（PM `GetEffectiveLeader`）。</summary>
        internal static Hero EffectiveLeader(MobileParty party)
        {
            if (party == null)
            {
                return null;
            }
            try
            {
                if (party.Army != null && party.Army.LeaderParty != null
                    && party.Army.LeaderParty.LeaderHero != null)
                {
                    return party.Army.LeaderParty.LeaderHero;
                }
            }
            catch
            {
                // ignore
            }
            try
            {
                return party.LeaderHero;
            }
            catch
            {
                return null;
            }
        }

        private static string Id(Hero hero)
        {
            try
            {
                return hero == null ? "?" : (hero.StringId ?? "?");
            }
            catch
            {
                return "?";
            }
        }

        private static string Name(Hero hero)
        {
            try
            {
                return hero.Name == null ? hero.StringId : hero.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }

        private static string F(float value)
        {
            return value.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
