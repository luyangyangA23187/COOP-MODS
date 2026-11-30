using System;
using System.Globalization;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace LivingCharacters
{
    /// <summary>
    /// MVP 唯一的 AI 影响：按"领主对目标家族的印象"微调目标评分。
    /// 实际模型可能被其它 mod 替换，所以按运行时类型取方法，不写死 Default 类型。
    /// </summary>
    internal static class TargetScorePatch
    {
        public static bool Installed { get; private set; }
        public static string LastError = string.Empty;

        private const string HarmonyId = "LivingCharacters.TargetScore";

        public static bool Install()
        {
            if (Installed)
            {
                return true;
            }
            if (!Env.IsServer)
            {
                LastError = "not server";
                return false;
            }

            try
            {
                if (Campaign.Current == null || Campaign.Current.Models == null)
                {
                    LastError = "campaign/models null";
                    return false;
                }

                object model = Campaign.Current.Models.TargetScoreCalculatingModel;
                if (model == null)
                {
                    LastError = "TargetScoreCalculatingModel null";
                    return false;
                }

                Type modelType = model.GetType();
                MethodInfo target = CoopReflect.Method(modelType, "GetTargetScoreForFaction");
                if (target == null)
                {
                    LastError = "method not found on " + modelType.FullName;
                    return false;
                }

                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                MethodInfo postfix = typeof(TargetScorePatch).GetMethod(
                    nameof(Postfix), BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                harmony.Patch(target, postfix: postfix);
                Installed = true;
                LastError = string.Empty;
                Log.Info("[patch] target-score patched: " + modelType.FullName);
                return true;
            }
            catch (Exception e)
            {
                LastError = e.GetType().Name + ": " + e.Message;
                Log.Error("[patch] target-score install failed", e);
                return false;
            }
        }

        /// <summary>给 selftest 用：只验证目标方法存在，不需要战役。</summary>
        public static bool VerifyTarget()
        {
            try
            {
                MethodInfo m = CoopReflect.Method(
                    typeof(DefaultTargetScoreCalculatingModel), "GetTargetScoreForFaction");
                return m != null;
            }
            catch (Exception e)
            {
                Log.Error("[patch] verify target failed", e);
                return false;
            }
        }

        private static void Postfix(Settlement targetSettlement, Army.ArmyTypes missionType,
            MobileParty mobileParty, float ourStrength, ref float __result)
        {
            try
            {
                if (!Config.Current.Enable || !Config.Current.AiEnable)
                {
                    return;
                }
                if (targetSettlement == null || targetSettlement.OwnerClan == null)
                {
                    return;
                }
                if (mobileParty == null || mobileParty.LeaderHero == null)
                {
                    return;
                }

                Hero leader = mobileParty.LeaderHero;
                Hero targetLeader = targetSettlement.OwnerClan.Leader;
                if (targetLeader == null || leader == targetLeader)
                {
                    return;
                }

                Impression imp = MemoryStore.Instance.GetImpression(leader, targetLeader);

                float weight = Config.Current.PersonalityWeight;
                PersonalityVector v = PersonalityCalculator.Compute(leader);

                // 性格项（乘数，1 = 不改）：公式照抄 PM 的 offensive/defensive/raiding 三档。
                float persFactor = 1f;
                if (Config.Current.PersonalityEnable)
                {
                    // 组合人格（PM `TraitCombinationSystem`）：进攻档乘 GetCombatBonus、守备档乘 GetDefenseBonus，
                    // 劫掠档没有（PM 的 GetRaidingModifier 不含组合加成）。
                    persFactor = PersonalityModifiers.Target(v, missionType, weight,
                        PersonalityCombos.CombatBonus(leader), PersonalityCombos.DefenseBonus(leader));
                }

                // 好感高 → 更不愿意动手（降低目标分）；怨恨（Affinity < 0）→ 提高。见需求 §5.7。
                // 记忆层目前只做记录，这里是它少数影响行为的地方；把 ai_weight 设 0 就彻底断开。
                float affFactor = 1f - Config.Current.AiWeight * imp.Affinity;

                // 恩怨偏向（PM `GrudgeSystem`）：打谁 / 救谁。只对「围城+劫掠」「守城」两档生效，
                // 和 PM 的 missionType 判断完全一致。
                float relation = SafeRelation(leader, targetLeader);
                float grudgeFactor = 1f;
                if (missionType == Army.ArmyTypes.Besieger || missionType == Army.ArmyTypes.Raider)
                {
                    grudgeFactor = PersonalityModifiers.Blend(
                        PersonalityModifiers.TargetAttackBias(
                            PersonalityCalculator.Compute(targetLeader), IdOf(leader),
                            relation, imp.Affinity), weight);
                }
                else if (missionType == Army.ArmyTypes.Defender)
                {
                    bool sameFaction = false;
                    try
                    {
                        sameFaction = leader.MapFaction != null
                            && leader.MapFaction == targetLeader.MapFaction;
                    }
                    catch
                    {
                        sameFaction = false;
                    }
                    grudgeFactor = PersonalityModifiers.Blend(
                        PersonalityModifiers.TargetReinforceBias(IdOf(leader), relation, sameFaction),
                        weight);
                }

                // 围魏救赵（PM `StratagemSystem.GetWeiZhaoBias`）。
                float weiZhao = PersonalityModifiers.Blend(
                    PersonalityModifiers.WeiZhaoBias(IdOf(leader),
                        OwnSettlementBesieged(leader), MilitiaOf(targetSettlement)), weight);

                float mod = affFactor * persFactor * grudgeFactor * weiZhao;

                // PM 的收口顺序：先把总乘数钳到 0.6~1.6，再对「自己正在围攻的那座城」额外 ×1.4。
                if (mod < 0.6f) mod = 0.6f;
                else if (mod > 1.6f) mod = 1.6f;
                if (IsBesieging(leader, targetSettlement)) mod *= 1.4f;

                mod = PersonalityModifiers.SafetyClamp(mod, Config.Current.AiMaxDelta);
                if (Math.Abs(mod - 1f) < 0.001f)
                {
                    return;
                }

                __result *= mod;
                if (AiLog.Allow("目标|" + IdOf(leader) + "|" + (int)missionType))
                {
                    Log.Info("[ai] 目标 " + Name(leader) + " -> " + Name(targetSettlement)
                        + " aff=" + imp.Affinity.ToString("0.00", CultureInfo.InvariantCulture)
                        + " pers=x" + persFactor.ToString("0.000", CultureInfo.InvariantCulture)
                        + " grudge=x" + grudgeFactor.ToString("0.000", CultureInfo.InvariantCulture)
                        + " weiZhao=x" + weiZhao.ToString("0.000", CultureInfo.InvariantCulture)
                        + " mod=x" + mod.ToString("0.000", CultureInfo.InvariantCulture));
                }
            }
            catch (Exception e)
            {
                Log.Error("[ai] postfix failed", e);
            }
        }

        private static int SafeRelation(Hero a, Hero b)
        {
            try
            {
                return a.GetRelation(b);
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>自己家族有没有城正在被围（PM `GetWeiZhaoBias` 的前提之一）。</summary>
        private static bool OwnSettlementBesieged(Hero leader)
        {
            try
            {
                Clan clan = leader == null ? null : leader.Clan;
                if (clan == null || clan.Settlements == null)
                {
                    return false;
                }
                for (int i = 0; i < clan.Settlements.Count; i++)
                {
                    Settlement settlement = clan.Settlements[i];
                    if (settlement != null && settlement.SiegeEvent != null)
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // ignore
            }
            return false;
        }

        private static float MilitiaOf(Settlement settlement)
        {
            try
            {
                Town town = settlement == null ? null : settlement.Town;
                return town == null ? 0f : town.Militia;
            }
            catch
            {
                return 0f;
            }
        }

        /// <summary>这支部队此刻是不是正在围攻这座城（PM 在收口之后额外 ×1.4）。</summary>
        private static bool IsBesieging(Hero leader, Settlement targetSettlement)
        {
            try
            {
                MobileParty party = leader == null ? null : leader.PartyBelongedTo;
                if (party == null || party.SiegeEvent == null)
                {
                    return false;
                }
                return party.SiegeEvent.BesiegedSettlement == targetSettlement;
            }
            catch
            {
                return false;
            }
        }

        private static string IdOf(Hero hero)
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
            try { return hero.Name == null ? hero.StringId : hero.Name.ToString(); }
            catch { return "?"; }
        }

        private static string Name(Settlement settlement)
        {
            try { return settlement.Name == null ? settlement.StringId : settlement.Name.ToString(); }
            catch { return "?"; }
        }
    }
}
