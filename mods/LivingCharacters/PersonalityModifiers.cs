using System;
using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    /// <summary>数值照抄 PersonalityMatters，PM 方法/公式/clamp 见各方法；双端必须算出同一结果。
    /// weight 按 1+(pm-1)*weight 缩偏离量，0=1.0；返回均为乘数，特别标注加分的方法除外。</summary>
    public static class PersonalityModifiers
    {

        /// <summary>宣战：PM `GetWarDeclarationModifier` clamp [0.3, 2.5]。</summary>
        public const float WarMin = 0.3f;
        public const float WarMax = 2.5f;

        /// <summary>议和：PM `GetPeaceModifier` clamp [0.4, 2.0]。</summary>
        public const float PeaceMin = 0.4f;
        public const float PeaceMax = 2.0f;

        /// <summary>进攻（围城）：PM `GetOffensiveModifier` clamp [0.4, 2.5]。</summary>
        public const float OffenseMin = 0.4f;
        public const float OffenseMax = 2.5f;

        /// <summary>防守：PM `GetDefensiveModifier` clamp [0.4, 2.5]。</summary>
        public const float DefenseMin = 0.4f;
        public const float DefenseMax = 2.5f;

        /// <summary>劫掠：PM GetRaidingModifier clamp [0.2, 3.0]。</summary>
        public const float RaidingMin = 0.2f;
        public const float RaidingMax = 3.0f;

        /// <summary>拉军团意愿：PM `GetCreateArmyModifier` clamp [0.3, 2.0]。</summary>
        public const float ArmyMin = 0.3f;
        public const float ArmyMax = 2.0f;

        /// <summary>拉军团的负面门槛：PM 在 `CanLordCreateArmyPatch` 里用 `&lt; 0.7f` 直接否决。</summary>
        public const float ArmyBanThreshold = 0.7f;

        /// <summary>单侧关系修正：PM `GetRelationModifier` clamp [0.5, 1.8]。</summary>
        public const float RelationSideMin = 0.5f;
        public const float RelationSideMax = 1.8f;


        /// <summary>PM `TraitVectorSystem.ToModifier(x, sensitivity) = 1 + x * sensitivity`。</summary>
        public static float ToModifier(float dimension, float sensitivity)
        {
            return 1f + dimension * sensitivity;
        }

        /// <summary>PM 的 `ToModifier` 默认敏感度。</summary>
        public const float DefaultSensitivity = 0.5f;

        /// <summary>宣战倾向。PM `ToModifier(Agg + Risk*0.5 - Dip*0.5 - Mercy*0.3, 0.6)`，clamp [0.3, 2.5]。</summary>
        public static float War(PersonalityVector v, float weight)
        {
            float raw = ToModifier(v.Aggression + v.RiskTaking * 0.5f
                - v.Diplomacy * 0.5f - v.Mercy * 0.3f, 0.6f);
            return Blend(ClampRange(raw, WarMin, WarMax), weight);
        }

        /// <summary>议和倾向。PM `ToModifier(Dip + Mercy*0.5 + Eco*0.3 - Agg*0.3)`（默认敏感度），clamp [0.4, 2.0]。</summary>
        public static float Peace(PersonalityVector v, float weight)
        {
            float raw = ToModifier(v.Diplomacy + v.Mercy * 0.5f + v.Economy * 0.3f
                - v.Aggression * 0.3f, DefaultSensitivity);
            return Blend(ClampRange(raw, PeaceMin, PeaceMax), weight);
        }

        /// <summary>行军目标评分。PM `TargetScoreForFactionPatch` 按 `ArmyTypes` 分三档：围城→进攻档、劫掠→劫掠档、其余（含巡逻）→防守档。</summary>
        public static float Target(PersonalityVector v, Army.ArmyTypes missionType, float weight,
            float combatBonus = 1f, float defenseBonus = 1f)
        {
            float raw;
            float min;
            float max;
            switch (missionType)
            {
                case Army.ArmyTypes.Besieger:
                    // PM GetOffensiveModifier：ToModifier(Agg + Risk*0.3, 0.6) × GetCombatBonus，clamp [0.4, 2.5]
                    raw = ToModifier(v.Aggression + v.RiskTaking * 0.3f, 0.6f) * combatBonus;
                    min = OffenseMin;
                    max = OffenseMax;
                    break;
                case Army.ArmyTypes.Raider:
                    // PM 1.0.4 GetRaidingModifier：ToModifier(Raid + Agg*0.2 + Risk*0.15 + Eco*0.1 - Mercy*0.85 - Dip*0.15 - Loyal*0.1, 0.9) clamp [0.2, 3.0]，没有组合加成
                    raw = ToModifier(v.Raiding + v.Aggression * 0.2f + v.RiskTaking * 0.15f
                        + v.Economy * 0.1f - v.Mercy * 0.85f - v.Diplomacy * 0.15f - v.Loyalty * 0.1f, 0.9f);
                    min = RaidingMin;
                    max = RaidingMax;
                    break;
                default:
                    // PM GetDefensiveModifier：ToModifier(Def + Loyal*0.2, 0.6) × GetDefenseBonus，clamp [0.4, 2.5]
                    raw = ToModifier(v.Defensiveness + v.Loyalty * 0.2f, 0.6f) * defenseBonus;
                    min = DefenseMin;
                    max = DefenseMax;
                    break;
            }
            return Blend(ClampRange(raw, min, max), weight);
        }

        /// <summary>投靠王国倾向。PM `ClanJoinKingdomPatch`：`1 + (Loyal*0.35 + Social*0.15 + Dip*0.2 + 关系*0.2 + 好感*0.2) * 0.08`，无 clamp。</summary>
        public static float JoinKingdom(PersonalityVector v, float relation01, float affinity,
            float weight)
        {
            float raw = 1f + (v.Loyalty * 0.35f + v.Social * 0.15f + v.Diplomacy * 0.2f
                + relation01 * 0.2f + affinity * 0.2f) * 0.08f;
            return Blend(raw, weight);
        }

        /// <summary>人际好感涨落。PM `RelationIncreasePatch.GetRelationGainMultiplier`（`:53-66`）：先乘 `VanillaRelationModifier` 双向乘积（原版 `GetRelationIncreaseFactor` 只算 Charm，没有 Mercy/Generosity/Honor 这层），
        /// 再 `1 + (均值-1)*0.3*weight`（权重只作用在这一项）；两人都在时再乘 `1 + 相似度*0.3`，`b` 为 null 时对方侧取 1.0 且不算相似度（PM 的 `hero2 != null` 判断）。</summary>
        public static float RelationGain(PersonalityVector a, PersonalityVector? b,
            float vanillaA, float vanillaB, float weight)
        {
            float sideA = RelationSide(a);
            float sideB = b.HasValue ? RelationSide(b.Value) : 1f;

            float mean = (sideA + sideB) * 0.5f;
            float raw = 1f + (mean - 1f) * 0.3f * weight;
            raw *= vanillaA * vanillaB;
            if (b.HasValue)
            {
                raw *= 1f + Similarity(a, b.Value) * 0.3f;
            }
            return raw;
        }

        /// <summary>玩家送礼的好感：本地设计（PM 没有这条渠道）。基础分乘魅力、领主经济与慷慨/仁慈/荣誉修正，
        /// 关系超过 40 后递减，结果限 1..20。魅力取玩家 Charm 技能（0..300 线性）。</summary>
        public static int GiftRelation(PersonalityVector lord, int charm, int basePoints,
            int generosity, int mercy, int honor, int currentRelation)
        {
            float factor = 1f + ClampRange(charm, 0f, 300f) / 600f;
            factor *= 1f + lord.Economy * 0.12f;
            if (generosity >= 1) { factor *= 1.2f; }
            if (mercy >= 1) { factor *= 1.1f; }
            if (honor <= -1) { factor *= 1.25f; }
            if (honor >= 2) { factor *= 0.8f; }
            if (currentRelation > 40)
            {
                factor *= 1f - ClampRange((currentRelation - 40) / 120f, 0f, 0.5f);
            }
            return (int)(ClampRange(basePoints * factor, 1f, 20f) + 0.5f);
        }

        /// <summary>PM `GetVanillaRelationModifier`（`RelationIncreasePatch.cs:68-103`）：Mercy≥1 → ×1.2；Generosity≥1 → ×1.15；Honor≤-1 → ×0.8；Generosity≤-1 → ×0.85。
        /// 输入是原版特质等级（-2..2），不是性格向量，不受向量层缩放影响。</summary>
        public static float VanillaRelationModifier(int mercy, int generosity, int honor)
        {
            float mod = 1f;
            if (mercy >= 1) { mod *= 1.2f; }
            if (generosity >= 1) { mod *= 1.15f; }
            if (honor <= -1) { mod *= 0.8f; }
            if (generosity <= -1) { mod *= 0.85f; }
            return mod;
        }

        /// <summary>单侧关系修正 = PM `GetRelationModifier`：`ToModifier(Social + Mercy*0.4 + Loyal*0.3 - Raid*0.2, 0.3)` clamp [0.5, 1.8]。</summary>
        public static float RelationSide(PersonalityVector v)
        {
            return ClampRange(ToModifier(
                v.Social + v.Mercy * 0.4f + v.Loyalty * 0.3f - v.Raiding * 0.2f, 0.3f),
                RelationSideMin, RelationSideMax);
        }

        /// <summary>拉军团意愿。PM `GetCreateArmyModifier`：`ToModifier(Agg + Loyal*0.3 + Social*0.2 - Eco*0.2)` clamp [0.3, 2.0]。只在配置 `ai_army_ban` 打开时做硬否决（&lt; 0.7 不许建），不是乘数。</summary>
        public static float CreateArmy(PersonalityVector v)
        {
            return ClampRange(ToModifier(v.Aggression + v.Loyalty * 0.3f + v.Social * 0.2f
                - v.Economy * 0.2f, DefaultSensitivity), ArmyMin, ArmyMax);
        }


        /// <summary>攻势巡逻评分：PM `GetOffensiveModifier`（含组合人格 `GetCombatBonus`）。</summary>
        public static float PatrolOffensive(PersonalityVector v, float weight, float combatBonus = 1f)
        {
            float raw = ClampRange(ToModifier(v.Aggression + v.RiskTaking * 0.3f, 0.6f) * combatBonus,
                OffenseMin, OffenseMax);
            return Blend(raw, weight);
        }

        /// <summary>守势巡逻评分：PM 用 `GetDefensiveModifier`（含组合人格的 `GetDefenseBonus`）。</summary>
        public static float PatrolDefensive(PersonalityVector v, float weight, float defenseBonus = 1f)
        {
            float raw = ClampRange(ToModifier(v.Defensiveness + v.Loyalty * 0.2f, 0.6f) * defenseBonus,
                DefenseMin, DefenseMax);
            return Blend(raw, weight);
        }

        // 注意：这三个方法返回的是加到原版分数上的点数，不是乘数。

        /// <summary>结盟意愿。PM `AlliancePersonalitySupportPatch`：`+= clamp((Dip*0.34 + Loyal*0.12 + 关系*0.12 + 好感*0.18) * 100, -25, 25)`。</summary>
        public static float AllianceSupport(PersonalityVector v, float relation01, float affinity,
            float weight)
        {
            float raw = (v.Diplomacy * 0.34f + v.Loyalty * 0.12f
                + relation01 * 0.12f + affinity * 0.18f) * 100f;
            return ClampRange(raw * weight, -25f, 25f);
        }

        /// <summary>参战意愿。PM `AllianceCallToWarPersonalityPatch`：`+= clamp((Loyal*0.22 + Agg*0.18 - Mercy*0.18 + 关系*0.12 + 好感*0.18) * 70, -18, 18)`。</summary>
        public static float CallToWar(PersonalityVector v, float relation01, float affinity,
            float weight)
        {
            float raw = (v.Loyalty * 0.22f + v.Aggression * 0.18f - v.Mercy * 0.18f
                + relation01 * 0.12f + affinity * 0.18f) * 70f;
            return ClampRange(raw * weight, -18f, 18f);
        }

        /// <summary>贸易协定意愿。PM `TradeAgreementPersonalityPatch`：`+= clamp((Dip*0.25 + Eco*0.2 + 关系*0.12 + 好感*0.18) * 65, -20, 20)`。</summary>
        public static float TradeAgreement(PersonalityVector v, float relation01, float affinity,
            float weight)
        {
            float raw = (v.Diplomacy * 0.25f + v.Economy * 0.2f
                + relation01 * 0.12f + affinity * 0.18f) * 65f;
            return ClampRange(raw * weight, -20f, 20f);
        }


        /// <summary>王国投票倾向。PM `IdeologyPolicyPatch`：好战 &gt;0.4 → ×1.15；外交或经营 &gt;0.4 → ×0.95；最后 `1 + (num-1) * 0.4`，净效果约 ±6%。
        /// （PM 的寡头特质 ×1.05 与 `pm_benevolent`/`pm_chivalrous` 我们没有，跳过。）</summary>
        public static float VoteSupport(PersonalityVector v, float weight)
        {
            float num = 1f;
            if (v.Aggression > 0.4f)
            {
                num *= 1.15f;
            }
            if (v.Diplomacy > 0.4f || v.Economy > 0.4f)
            {
                num *= 0.95f;
            }
            return Blend(1f + (num - 1f) * 0.4f, weight);
        }

        /// <summary>战斗指挥。PM `GetCombatCommandModifier` = `ToModifier(Combat + Agg*0.2 + Risk*0.15)` × 组合人格 `GetCombatBonus`，clamp [0.5, 2.2]（乘完再夹，顺序别反）。</summary>
        public static float CombatCommand(PersonalityVector v, float combatBonus = 1f)
        {
            return ClampRange(ToModifier(v.Combat + v.Aggression * 0.2f + v.RiskTaking * 0.15f,
                DefaultSensitivity) * combatBonus, 0.5f, 2.2f);
        }

        /// <summary>攻城指挥：PM `GetSiegeModifier` = `ToModifier(Combat + Def*0.3 + Agg*0.2, 0.4)` clamp [0.5, 2.0]。</summary>
        public static float SiegeCommand(PersonalityVector v)
        {
            return ClampRange(ToModifier(v.Combat + v.Defensiveness * 0.3f + v.Aggression * 0.2f, 0.4f),
                0.5f, 2f);
        }

        /// <summary>伏击。PM `GetAmbushModifier`（`ExtendedTraitInfluenceService.cs:102-110`）= `ToModifier(Combat*0.5 + Risk + Dip*0.2 - Loyalty*0.2)` clamp [0.5, 2.0]；自动结算里攻方用这一档。</summary>
        public static float Ambush(PersonalityVector v)
        {
            return ClampRange(ToModifier(v.Combat * 0.5f + v.RiskTaking + v.Diplomacy * 0.2f
                - v.Loyalty * 0.2f, DefaultSensitivity), 0.5f, 2f);
        }

        /// <summary>伤亡减免。PM `GetCasualtyReduction`（`ExtendedTraitInfluenceService.cs:112-120`）= `1 - Combat*0.15 - Eco*0.1 - Def*0.08 + Risk*0.1 + Agg*0.05` clamp [0.5, 1.5]；自动结算里双方都乘 `1 + (1-它)*0.3`。</summary>
        public static float CasualtyReduction(PersonalityVector v)
        {
            return ClampRange(1f - v.Combat * 0.15f - v.Economy * 0.1f - v.Defensiveness * 0.08f
                + v.RiskTaking * 0.1f + v.Aggression * 0.05f, 0.5f, 1.5f);
        }

        /// <summary>自动战斗优势。PM `BattleAdvantagePatch`（`:52-77`）：攻方地形项用 `Ambush`、守方用 `SiegeCommand`；
        /// 权重逐个因子缩放（不用 `Blend`，它会把后面那个乘号一起缩放）；hooks 里再减背叛率、给守方加空城计（攻方没有，与 PM 一致）。</summary>
        public static float BattleAdvantage(PersonalityVector v, bool attacker, float weight,
            float combatBonus = 1f)
        {
            float command = CombatCommand(v, combatBonus);
            float terrain = attacker ? Ambush(v) : SiegeCommand(v);
            float raw = 1f + (command - 1f) * 0.5f * weight + (terrain - 1f) * 0.3f * weight;
            raw *= 1f + (1f - CasualtyReduction(v)) * 0.3f * weight;
            return raw;
        }

        /// <summary>AI 领主的每日补兵速度。PM `AiTroopGrowthPatch`：`1 + Combat*0.15 + Agg*0.08 + Eco*0.04` clamp [0.5, 1.5]。</summary>
        public static float TroopGrowth(PersonalityVector v, float weight)
        {
            float raw = ClampRange(1f + v.Combat * 0.15f + v.Aggression * 0.08f + v.Economy * 0.04f,
                0.5f, 1.5f);
            return Blend(raw, weight);
        }

        /// <summary>部队工资。PM `PartyWagePatch`：`1 - Eco*0.08 - Def*0.03` clamp [0.7, 1.2]。</summary>
        public static float Wage(PersonalityVector v, float weight)
        {
            return Blend(ClampRange(1f - v.Economy * 0.08f - v.Defensiveness * 0.03f, 0.7f, 1.2f),
                weight);
        }

        /// <summary>带兵上限。PM `GetRecruitmentModifier`：`ToModifier(Social + Mercy*0.3 + Eco*0.2 + Loyal*0.2, 0.4)` clamp [0.5, 2.0]。</summary>
        public static float Recruitment(PersonalityVector v, float weight)
        {
            float raw = ClampRange(ToModifier(v.Social + v.Mercy * 0.3f + v.Economy * 0.2f
                + v.Loyalty * 0.2f, 0.4f), 0.5f, 2f);
            return Blend(raw, weight);
        }

        /// <summary>加入军团的影响力成本。PM 用 GetJoinArmyModifier 做除数（更忠诚 = 更便宜）。</summary>
        public static float JoinArmyCost(PersonalityVector v, float weight)
        {
            float raw = ClampRange(ToModifier(v.Loyalty + v.Social * 0.3f + v.Mercy * 0.2f
                - v.Aggression * 0.2f, DefaultSensitivity), 0.4f, 2f);
            return Blend(raw, weight);
        }

        // 恩怨偏向 / 计谋偏置 / 背叛率 / 厌战系数逐个照抄 PM 的 GrudgeSystem.cs / StratagemSystem.cs / BetrayalSystem.cs / WarExhaustionBehavior.cs，
        // 只去掉 `Hero.MainHero` 分支（专用服务器没有主英雄）；返回 PM 原值，调用方用 Blend(x, weight) 缩偏离量。

        /// <summary>攻击偏向。PM `GrudgeSystem.GetAttackBias(attacker, targetHero)`，clamp [0.5, 1.8]。relation 传原版关系点数（-100..100），不是 0~1。
        /// `pm_just` 那支看的是目标的性格（对方残暴/不忠 → 更愿意打），所以参数要目标的向量。</summary>
        public static float TargetAttackBias(PersonalityVector target, string attackerId,
            float relation, float affinity)
        {
            float m = 1f;
            if (relation < -10f)
            {
                m += Math.Abs(relation) * 0.025f;
                if (PersonalityTraits.HasTag(attackerId, "pm_vengeful")) m += 0.4f;
                if (PersonalityTraits.HasTag(attackerId, "pm_ruthless")) m += 0.2f;
            }
            if (affinity < 0f)
            {
                m += Math.Min(0.2f, -affinity * 0.2f);
            }
            if (PersonalityTraits.HasTag(attackerId, "pm_just"))
            {
                m += (target.Mercy < -0.3f || target.Loyalty < -0.3f) ? 0.3f : -0.2f;
            }
            return ClampRange(m, 0.5f, 1.8f);
        }

        /// <summary>回防偏向。PM `GrudgeSystem.GetReinforcementBias`，clamp [0.1, 2.5]；relation 同样是原版点数。PM 里「欠玩家恩情」那支依赖 MainHero，去掉了。</summary>
        public static float TargetReinforceBias(string reinforcerId, float relation, bool sameFaction)
        {
            float m = 1f;
            if (relation > 0f)
            {
                m += relation * 0.02f;
            }
            else if (relation < 0f)
            {
                m += relation * 0.03f;
            }
            if (PersonalityTraits.HasTag(reinforcerId, "pm_grateful") && relation > 0f) m += 0.4f;
            if (PersonalityTraits.HasTag(reinforcerId, "pm_chivalrous")) m += 0.25f;
            if (PersonalityTraits.HasTag(reinforcerId, "pm_devoted") && sameFaction) m += 0.3f;
            if (relation < -20f)
            {
                if (PersonalityTraits.HasTag(reinforcerId, "pm_vengeful")) m -= 0.5f;
                if (PersonalityTraits.HasTag(reinforcerId, "pm_traitor")) m -= 0.4f;
            }
            if (PersonalityTraits.HasTag(reinforcerId, "pm_paranoid")) m -= 0.15f;
            if (PersonalityTraits.HasTag(reinforcerId, "pm_hesitant")) m -= 0.2f;
            return ClampRange(m, 0.1f, 2.5f);
        }

        /// <summary>围魏救赵。PM `StratagemSystem.GetWeiZhaoBias`：自己是 strategist/tactician/spymaster、自家有城被围、目标城民兵 &lt; 200 三条全中才 1.35。</summary>
        public static float WeiZhaoBias(string lordId, bool ownSettlementBesieged, float targetMilitia)
        {
            if (!ownSettlementBesieged)
            {
                return 1f;
            }
            if (!PersonalityTraits.HasTag(lordId, "pm_strategist")
                && !PersonalityTraits.HasTag(lordId, "pm_tactician")
                && !PersonalityTraits.HasTag(lordId, "pm_spymaster"))
            {
                return 1f;
            }
            if (targetMilitia >= 200f)
            {
                return 1f;
            }
            return 1.35f;
        }

        /// <summary>借刀杀人：PM `StratagemSystem.GetBorrowSwordBias`，用作宣战分乘数（PM 再打 0.5 权重）。</summary>
        public static float BorrowSwordBias(string lordId)
        {
            float m = 1f;
            if (PersonalityTraits.HasTag(lordId, "pm_schemer")) m += 0.3f;
            if (PersonalityTraits.HasTag(lordId, "pm_spymaster")) m += 0.35f;
            if (PersonalityTraits.HasTag(lordId, "pm_diplomat")) m += 0.2f;
            return m;
        }

        /// <summary>背叛率：PM `BetrayalSystem.GetBetrayalChance`，clamp [0, 0.7]。它只降低该方自动战斗优势。</summary>
        public static float BetrayalChance(PersonalityVector v, string lordId)
        {
            float chance = 0f;
            if (v.Loyalty < 0f) chance += Math.Abs(v.Loyalty) * 0.15f;
            if (PersonalityTraits.HasTag(lordId, "pm_traitor")) chance += 0.25f;
            if (PersonalityTraits.HasTag(lordId, "pm_ambitious")) chance += 0.1f;
            if (PersonalityTraits.HasTag(lordId, "pm_paranoid")) chance += 0.08f;
            if (PersonalityTraits.HasTag(lordId, "pm_coward")) chance += 0.12f;
            if (PersonalityTraits.HasTag(lordId, "pm_devoted")) chance -= 0.4f;
            if (PersonalityTraits.HasTag(lordId, "pm_loyalguard")) chance -= 0.25f;
            if (v.Loyalty > 0.5f) chance -= v.Loyalty * 0.2f;
            if (chance < 0f) chance = 0f;
            if (chance > 0.7f) chance = 0.7f;
            return chance;
        }

        /// <summary>空城计。PM `StratagemSystem.GetEmptyCityBluff(defender, attackerLeader)`，clamp [0, 0.5]；结果加在守方战斗优势上（乘 0.5 权重）。</summary>
        public static float EmptyCityBluff(string defenderId, string attackerId)
        {
            float bluff = 0f;
            if (PersonalityTraits.HasTag(defenderId, "pm_strategist")) bluff += 0.2f;
            if (PersonalityTraits.HasTag(defenderId, "pm_defender")) bluff += 0.15f;
            if (PersonalityTraits.HasTag(defenderId, "pm_paranoid")) bluff += 0.1f;
            if (PersonalityTraits.HasTag(attackerId, "pm_paranoid")) bluff += 0.25f;
            if (PersonalityTraits.HasTag(attackerId, "pm_hesitant")) bluff += 0.15f;
            if (bluff > 0.5f) bluff = 0.5f;
            return bluff;
        }

        /// <summary>统治者厌战系数。PM `WarExhaustionBehavior.RulerFactor`，clamp [0.5, 1.6]；这是「积累速度」不是「厌战感」。</summary>
        public static float WarExhaustionRulerFactor(PersonalityVector v)
        {
            return ClampRange(1f - v.Aggression * 0.3f + v.Mercy * 0.3f
                + v.Diplomacy * 0.1f - v.Economy * 0.05f, 0.5f, 1.6f);
        }

        /// <summary>厌战 → 宣战分乘数：PM `1 - 厌战/100 * 0.5`（越厌战越不想开新战）。</summary>
        public static float WarScoreByExhaustion(float exhaustion)
        {
            return 1f - exhaustion / 100f * 0.5f;
        }

        /// <summary>厌战 → 议和分乘数：PM `1 + 厌战/100 * 0.8`。</summary>
        public static float PeaceScoreByExhaustion(float exhaustion)
        {
            return 1f + exhaustion / 100f * 0.8f;
        }


        /// <summary>两个性格向量的余弦相似度（PM `CalculatePersonalitySimilarity` 同一思路）；任一向量为 0 时返回 0。</summary>
        public static float Similarity(PersonalityVector a, PersonalityVector b)
        {
            float dot = a.Aggression * b.Aggression + a.Defensiveness * b.Defensiveness
                + a.Raiding * b.Raiding + a.Diplomacy * b.Diplomacy
                + a.Economy * b.Economy + a.Social * b.Social
                + a.Combat * b.Combat + a.RiskTaking * b.RiskTaking
                + a.Loyalty * b.Loyalty + a.Mercy * b.Mercy;

            float na = a.Aggression * a.Aggression + a.Defensiveness * a.Defensiveness
                + a.Raiding * a.Raiding + a.Diplomacy * a.Diplomacy
                + a.Economy * a.Economy + a.Social * a.Social
                + a.Combat * a.Combat + a.RiskTaking * a.RiskTaking
                + a.Loyalty * a.Loyalty + a.Mercy * a.Mercy;
            float nb = b.Aggression * b.Aggression + b.Defensiveness * b.Defensiveness
                + b.Raiding * b.Raiding + b.Diplomacy * b.Diplomacy
                + b.Economy * b.Economy + b.Social * b.Social
                + b.Combat * b.Combat + b.RiskTaking * b.RiskTaking
                + b.Loyalty * b.Loyalty + b.Mercy * b.Mercy;

            if (na <= 0.0001f || nb <= 0.0001f)
            {
                return 0f;
            }

            float cos = dot / (float)(Math.Sqrt(na) * Math.Sqrt(nb));
            if (cos < -1f) return -1f;
            if (cos > 1f) return 1f;
            return cos;
        }

        public static float Blend(float pmModifier, float weight)
        {
            if (weight <= 0f)
            {
                return 1f;
            }
            if (Math.Abs(weight - 1f) < 0.0001f)
            {
                return pmModifier;
            }
            return 1f + (pmModifier - 1f) * weight;
        }

        private static float ClampRange(float value, float min, float max)
        {
            if (float.IsNaN(value))
            {
                return 1f;
            }
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        /// <summary>安全上限：把最终乘数收口在 `1 ± maxDelta`（默认 `ai_max_delta = 2.5`，比 PM 最宽的劫掠档 0.2~3.0 略紧）。</summary>
        public static float SafetyClamp(float mod, float maxDelta)
        {
            if (maxDelta <= 0f || float.IsNaN(mod) || float.IsInfinity(mod))
            {
                return 1f;
            }
            float lo = 1f - maxDelta;
            if (lo < 0.05f) lo = 0.05f;
            float hi = 1f + maxDelta;
            if (mod < lo) return lo;
            if (mod > hi) return hi;
            return mod;
        }

        public static string Describe(PersonalityVector v, float weight)
        {
            return "war=" + F(War(v, weight))
                + " peace=" + F(Peace(v, weight))
                + " join=" + F(JoinKingdom(v, 0f, 0f, weight))
                + " rel=" + F(Blend(RelationSide(v), weight))
                + " army=" + F(Blend(CreateArmy(v), weight));
        }

        private static string F(float value)
        {
            return value.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
        }

        public const float DefaultMaxDelta = 2.5f;

        // 掷骰由调用方传入（战斗 id + 部队 id 派生），不碰 `MBRandom` 全局流——Coop 双端都在跑原版 AI，随机流错开会让 AI 行为漂移。
        // 这一层不吃 `personality_weight`（PM 没有权重概念）；整体关用 `ai_third_party`，缩半径用 `ai_third_party_radius`。

        /// <summary>第三方对一场战斗可以采取的 8 种态度（PM `ThirdPartyAction`）。</summary>
        public enum ThirdPartyAction
        {
            Watch = 0,
            Flee = 1,
            Reinforce = 2,
            Chivalry = 3,
            Revenge = 4,
            Betray = 5,
            Spy = 6,
            Loot = 7
        }

        public enum ThirdPartySide
        {
            None = 0,
            Attacker = 1,
            Defender = 2
        }

        public struct ThirdPartyDecision
        {
            public ThirdPartyAction Action;
            public ThirdPartySide JoinSide;

            /// <summary>PM 的原话（「胆小特质」「感恩特质」…），直接写进日志和百科。</summary>
            public string Reason;

            public bool JoinsSide
            {
                get { return JoinSide != ThirdPartySide.None; }
            }

            public override string ToString()
            {
                return ActionName(Action) + (JoinsSide ? "→" + JoinSide : string.Empty)
                    + "（" + (Reason ?? string.Empty) + "）";
            }
        }

        /// <summary>PM 中文动作名（`GetActionName`）。</summary>
        public static string ActionName(ThirdPartyAction action)
        {
            switch (action)
            {
                case ThirdPartyAction.Flee: return "绕道而逃";
                case ThirdPartyAction.Reinforce: return "增援恩人";
                case ThirdPartyAction.Chivalry: return "侠义相助";
                case ThirdPartyAction.Revenge: return "复仇攻击";
                case ThirdPartyAction.Betray: return "背刺倒戈";
                case ThirdPartyAction.Spy: return "间谍渗透";
                case ThirdPartyAction.Loot: return "趁火打劫";
                default: return "观望";
            }
        }

        public struct ThirdPartyInputs
        {
            public PersonalityVector Vector;

            /// <summary>原版四特质等级（`GetTraitLevel`），PM 直接拿等级判档。</summary>
            public int Valor;
            public int Honor;
            public int Generosity;
            public int Mercy;

            public bool Traitor;
            public bool Spymaster;
            public bool Chivalrous;
            public bool Vengeful;
            public bool Coward;
            public bool Ruthless;
            public bool Schemer;
            public bool Grateful;
            public bool Heroic;

            /// <summary>攻/守方曾经帮过这个第三方（PM `HasHelpRecord(third, X)`）。</summary>
            public bool HelpedByAttacker;
            public bool HelpedByDefender;

            /// <summary>攻/守方曾经害过这个第三方（PM `HasHarmRecord(third, X)`）。</summary>
            public bool HarmedByAttacker;
            public bool HarmedByDefender;

            public float AffinityToAttacker;
            public float AffinityToDefender;
        }

        /// <summary>报恩增援判定。照抄 PM `NPCRevenueSystem.ShouldReinforce`：好感 ≥ 0.12 时看 社交+仁慈*0.5+忠诚*0.3 是否 &gt; 0.5；侠义特质单独 0.7。</summary>
        private static bool ShouldReinforce(ThirdPartyInputs i, float affinity, Func<float> roll)
        {
            float social = i.Vector.Social + i.Vector.Mercy * 0.5f + i.Vector.Loyalty * 0.3f;
            bool warmHearted = social > 0.5f;

            if (affinity >= 0.12f)
            {
                float chance = 0.6f + affinity * 0.2f;
                if (chance < 0.25f) chance = 0.25f;
                if (chance > 0.9f) chance = 0.9f;
                if (warmHearted || i.Grateful || roll() < chance)
                {
                    return true;
                }
            }
            if (i.Chivalrous && roll() < 0.7f)
            {
                return true;
            }
            if (warmHearted && roll() < social * 0.3f)
            {
                return true;
            }
            return false;
        }

        /// <summary>第三方介入主决策。PM `GrudgeBattleBehavior.cs:238-309` 逐行照搬；命中顺序：绕道 → 倒戈 → 复仇 → 增援 → 侠义 → 间谍 → 趁火打劫 → 观望，
        /// 先命中先生效，后面的不再掷骰。</summary>
        public static ThirdPartyDecision DecideThirdParty(ThirdPartyInputs i, Func<float> roll)
        {
            ThirdPartyDecision d = new ThirdPartyDecision();
            d.Action = ThirdPartyAction.Watch;
            d.JoinSide = ThirdPartySide.None;
            d.Reason = "观望";
            if (roll == null)
            {
                return d;
            }

            // ① 绕道而逃：怯懦特质或勇气 ≤ −1 时 0.7（PM:257-260）
            if ((i.Coward || i.Valor <= -1) && roll() < 0.7f)
            {
                d.Action = ThirdPartyAction.Flee;
                d.Reason = i.Coward ? "胆小特质" : "怯懦性格";
                return d;
            }

            // ② 背刺倒戈：叛徒 0.6 / 荣誉 ≤ −1 时 0.25（PM:261-270）
            float betrayChance = i.Traitor ? 0.6f : (i.Honor <= -1 ? 0.25f : 0f);
            string betrayReason = i.Traitor ? "背叛特质" : (i.Honor <= -1 ? "狡诈性格" : "背刺倒戈");
            if (betrayChance > 0f && i.HelpedByDefender && i.HelpedByAttacker && roll() < betrayChance)
            {
                d.Action = ThirdPartyAction.Betray;
                d.JoinSide = ThirdPartySide.Attacker;
                d.Reason = betrayReason;
                return d;
            }
            if (betrayChance > 0f && i.HelpedByAttacker && !i.HelpedByDefender
                && roll() < betrayChance * 0.7f)
            {
                d.Action = ThirdPartyAction.Betray;
                d.JoinSide = ThirdPartySide.Defender;
                d.Reason = betrayReason;
                return d;
            }

            // ③ 向仇人复仇：被哪一边害过就去帮对面（PM:271-278）
            if (i.HarmedByAttacker && (i.Vengeful || roll() < 0.5f))
            {
                d.Action = ThirdPartyAction.Revenge;
                d.JoinSide = ThirdPartySide.Defender;
                d.Reason = "向仇人复仇";
                return d;
            }
            if (i.HarmedByDefender && (i.Vengeful || roll() < 0.5f))
            {
                d.Action = ThirdPartyAction.Revenge;
                d.JoinSide = ThirdPartySide.Attacker;
                d.Reason = "向仇人复仇";
                return d;
            }

            // ④ 报恩增援：被哪一边帮过就去帮哪一边（PM:279-287）
            float reinforceChance = i.Generosity >= 1 ? 0.2f : (i.Generosity <= -1 ? -0.15f : 0f);
            if (i.HelpedByDefender
                && (i.Grateful || ShouldReinforce(i, i.AffinityToDefender, roll) || roll() < reinforceChance))
            {
                d.Action = ThirdPartyAction.Reinforce;
                d.JoinSide = ThirdPartySide.Defender;
                d.Reason = i.Grateful ? "感恩特质" : (i.Generosity >= 1 ? "慷慨性格" : "报恩增援");
                return d;
            }
            if (i.HelpedByAttacker
                && (i.Grateful || ShouldReinforce(i, i.AffinityToAttacker, roll) || roll() < reinforceChance))
            {
                d.Action = ThirdPartyAction.Reinforce;
                d.JoinSide = ThirdPartySide.Attacker;
                d.Reason = i.Grateful ? "感恩特质" : (i.Generosity >= 1 ? "慷慨性格" : "报恩增援");
                return d;
            }

            // ⑤ 侠义相助：荣誉/仁慈各 +0.15，基础 0.6（PM:288-297）
            float chivalryBonus = (i.Honor >= 1 ? 0.15f : 0f) + (i.Mercy >= 1 ? 0.15f : 0f);
            string chivalryReason = i.Chivalrous ? "侠义特质"
                : (i.Honor >= 1 ? "荣誉性格" : (i.Mercy >= 1 ? "仁慈性格" : "侠义相助"));
            if ((i.Chivalrous || i.Honor >= 1 || i.Mercy >= 1) && roll() < 0.6f + chivalryBonus)
            {
                d.Action = ThirdPartyAction.Chivalry;
                d.JoinSide = ThirdPartySide.Defender;
                d.Reason = chivalryReason;
                return d;
            }
            if (i.Heroic && roll() < 0.5f)
            {
                d.Action = ThirdPartyAction.Chivalry;
                d.JoinSide = roll() < 0.6f ? ThirdPartySide.Defender : ThirdPartySide.Attacker;
                d.Reason = "英雄气概";
                return d;
            }

            // ⑥ 间谍渗透（PM:298-301）
            if (i.Spymaster && roll() < 0.4f)
            {
                d.Action = ThirdPartyAction.Spy;
                d.JoinSide = roll() < 0.5f ? ThirdPartySide.Attacker : ThirdPartySide.Defender;
                d.Reason = "间谍渗透";
                return d;
            }

            // ⑦ 趁火打劫：仁慈 ≤ −1 +0.15、慷慨 ≤ −1 +0.1，基础 0.35（PM:302-307）
            float lootBonus = (i.Mercy <= -1 ? 0.15f : 0f) + (i.Generosity <= -1 ? 0.1f : 0f);
            string lootReason = i.Schemer ? "奸诈特质"
                : (i.Ruthless ? "掠夺特质"
                    : (i.Honor <= -1 ? "狡诈性格" : (i.Mercy <= -1 ? "残忍性格" : "趁火打劫")));
            if ((i.Schemer || i.Ruthless || i.Honor <= -1 || i.Mercy <= -1)
                && roll() < 0.35f + lootBonus)
            {
                d.Action = ThirdPartyAction.Loot;
                d.JoinSide = roll() < 0.5f ? ThirdPartySide.Defender : ThirdPartySide.Attacker;
                d.Reason = lootReason;
                return d;
            }

            return d;
        }
    }
}
