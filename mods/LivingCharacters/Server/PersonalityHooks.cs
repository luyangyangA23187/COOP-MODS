using System;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace LivingCharacters
{
    /// <summary>只在服务端改评分：Coop 客户端也跑本地战役模拟，必须以其同步结果为准。</summary>
    internal static class PersonalityHooks
    {
        public static bool Installed { get; private set; }
        public static string LastError = string.Empty;

        private const string HarmonyId = "LivingCharacters.PersonalityHooks";

        public static int PatchedCount { get; private set; }

        private static readonly string[] PatchedTags = new string[24];
        private static int _tagCount;

        /// <summary>已经成功挂上的域（重试时跳过，避免同一个后置被 Harmony 挂两遍、系数乘两次）。</summary>
        private static readonly HashSet<string> PatchedSet = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>关系值是整数：缩放后的小数余量按英雄对累积，避免 ±1 的变化被永远抹平。</summary>
        private static readonly Dictionary<string, float> RelationCarry = new Dictionary<string, float>(StringComparer.Ordinal);

        /// <summary>仅记录需重试的失败域；配置关闭不算失败。</summary>
        private static readonly HashSet<string> FailedTags = new HashSet<string>(StringComparer.Ordinal);

        // 投票可以部分失败后重试；按具体方法去重，不能把已成功的决策再乘一次。
        private static readonly HashSet<string> VotePatchedTargets = new HashSet<string>(StringComparer.Ordinal);

        public static void ResetSession()
        {
            RelationCarry.Clear();
        }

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
            if (Campaign.Current == null || Campaign.Current.Models == null)
            {
                LastError = "campaign/models null";
                return false;
            }

            try
            {
                object diplomacy = Campaign.Current.Models.DiplomacyModel;
                object target = Campaign.Current.Models.TargetScoreCalculatingModel;
                object alliance = Campaign.Current.Models.AllianceModel;
                object trade = Campaign.Current.Models.TradeAgreementModel;
                object combat = Campaign.Current.Models.CombatSimulationModel;
                object army = Campaign.Current.Models.ArmyManagementCalculationModel;
                object wage = Campaign.Current.Models.PartyWageModel;
                object size = Campaign.Current.Models.PartySizeLimitModel;

                _tagCount = 0;

                TryPatch(diplomacy, "GetScoreOfDeclaringWar", "WarPostfix",
                    Config.Current.AiWar, "war");
                TryPatch(diplomacy, "GetScoreOfDeclaringPeaceForClan", "PeacePostfix",
                    Config.Current.AiPeace, "peace");
                TryPatch(diplomacy, "GetScoreOfClanToJoinKingdom", "JoinPostfix",
                    Config.Current.AiJoin, "join");
                // 1.5.7：GetRelationIncreaseFactor 没了，改成返回整数关系值的 GetEffectiveRelationChange。
                TryPatch(diplomacy, "GetEffectiveRelationChange", "RelationPostfix",
                    Config.Current.AiRelation, "relation");

                TryPatch(target, "CalculateOffensivePatrollingScoreForSettlement",
                    "PatrolOffensivePostfix", true, "patrol_off");
                TryPatch(target, "CalculateDefensivePatrollingScoreForSettlement",
                    "PatrolDefensivePostfix", true, "patrol_def");
                TryPatch(alliance, "GetSupportScoreOfStartingAllianceForClan",
                    "AlliancePostfix", Config.Current.AiAlliance, "alliance");
                TryPatch(alliance, "GetScoreOfJoiningWar",
                    "CallToWarPostfix", Config.Current.AiAlliance, "call_to_war");
                TryPatch(trade, "GetScoreOfStartingTradeAgreement",
                    "TradeAgreementPostfix", Config.Current.AiTrade, "trade");
                TryPatch(combat, "GetBattleAdvantage",
                    "BattleAdvantagePostfix", Config.Current.AiBattle, "battle");
                InstallTroopGrowth();
                InstallVote();

                TryPatch(wage, "GetTotalWage", "WagePostfix",
                    Config.Current.AiWage, "wage");
                TryPatch(size, "GetPartyMemberSizeLimit", "SizeLimitPostfix",
                    Config.Current.AiSizeLimit, "size_limit");
                TryPatch(army, "CalculatePartyInfluenceCost", "InfluenceCostPostfix",
                    Config.Current.AiInfluenceCost, "influence_cost");

                TryPatch(army, "CanLordCreateArmy", "ArmyBanPostfix",
                    Config.Current.AiArmyBan, "army_ban");

                PatchedCount = _tagCount;
                // 只有「所有启用域都挂上了」才算装完，否则外层 5 秒后重试；重试安全（`PatchedSet` 让已挂上的域跳过，不会重复 patch）。
                Installed = _tagCount > 0 && FailedTags.Count == 0;
                LastError = Installed
                    ? string.Empty
                    : (_tagCount == 0 ? "no domain patched" : "待重试: " + JoinSet(FailedTags));
                Log.Info("[ai] 性格挂点 : " + (_tagCount == 0 ? "(无)" : Join(PatchedTags, _tagCount))
                    + "  maxDelta=" + F(Config.Current.AiMaxDelta)
                    + " weight=" + F(Config.Current.PersonalityWeight)
                    + (FailedTags.Count > 0 ? "  待重试=" + JoinSet(FailedTags) : string.Empty));
                return Installed;
            }
            catch (Exception e)
            {
                LastError = e.GetType().Name + ": " + e.Message;
                Log.Error("[ai] 性格挂点安装失败", e);
                return false;
            }
        }

        private static bool TryPatch(object model, string methodName, string postfixName,
            bool enabled, string tag)
        {
            if (!enabled)
            {
                Log.Info("[ai] 域 " + tag + " 已关闭（配置）");
                return true;
            }
            if (PatchedSet.Contains(tag))
            {
                return true;
            }
            if (model == null)
            {
                FailedTags.Add(tag);
                Log.Warn("[ai] 域 " + tag + " 跳过：模型为 null");
                return false;
            }

            try
            {
                Type type = model.GetType();
                MethodInfo target = CoopReflect.Method(type, methodName);
                if (target == null)
                {
                    FailedTags.Add(tag);
                    Log.Warn("[ai] 域 " + tag + " 跳过：找不到 " + type.FullName + "." + methodName);
                    return false;
                }

                MethodInfo postfix = typeof(PersonalityHooks).GetMethod(
                    postfixName, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (postfix == null)
                {
                    postfix = typeof(ModelPostfixes).GetMethod(
                        postfixName, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                }
                if (postfix == null)
                {
                    FailedTags.Add(tag);
                    Log.Warn("[ai] 域 " + tag + " 跳过：postfix " + postfixName + " 不存在");
                    return false;
                }

                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId + "." + tag);
                if (harmony == null)
                {
                    FailedTags.Add(tag);
                    Log.Warn("[ai] 域 " + tag + " 跳过：Harmony 还没就绪");
                    return false;
                }

                if (!harmony.Patch(target, postfix: postfix))
                {
                    FailedTags.Add(tag);
                    Log.Warn("[ai] 域 " + tag + " 挂载返回 false");
                    return false;
                }
                PatchedSet.Add(tag);
                FailedTags.Remove(tag);
                if (_tagCount < PatchedTags.Length)
                {
                    PatchedTags[_tagCount++] = tag;
                }
                else
                {
                    _tagCount++;
                }
                Log.Info("[ai] 已挂 " + tag + " -> " + type.Name + "." + methodName);
                return true;
            }
            catch (Exception e)
            {
                FailedTags.Add(tag);
                Log.Error("[ai] 域 " + tag + " 挂载失败", e);
                return false;
            }
        }

        // 每个域一个后置，参数一律用 object[] 取，避免原版改参数名后绑定失败。

        private static void WarPostfix(object[] __args, ref float __result)
        {
            if (!Ready(Config.Current.AiWar))
            {
                return;
            }
            try
            {
                Hero actor = LeaderOf(Arg(__args, 2) as Clan);
                if (actor == null)
                {
                    return;
                }

                float weight = Config.Current.PersonalityWeight;
                float mod = PersonalityModifiers.War(PersonalityCalculator.Compute(actor), weight);

                // 借刀杀人（PM DeclareWarScorePatch）：PM 把 (bias-1) 再打 0.5 权重后乘上去。
                float borrow = PersonalityModifiers.BorrowSwordBias(Id(actor));
                mod *= 1f + (borrow - 1f) * weight * 0.5f;

                // 厌战：越厌战越不想开新战（PM `1 - 厌战/100*0.5`）。
                if (Config.Current.AiWarExhaustion)
                {
                    mod *= PersonalityModifiers.WarScoreByExhaustion(
                        WarExhaustion.Get(KingdomOf(actor), Arg(__args, 1) as Kingdom));
                }

                AddConverted(actor, "宣战", mod, ref __result);
            }
            catch (Exception e)
            {
                Log.Error("[ai] 宣战后置失败", e);
            }
        }

        private static void PeacePostfix(object[] __args, ref float __result)
        {
            if (!Ready(Config.Current.AiPeace))
            {
                return;
            }
            try
            {
                Hero actor = LeaderOf(Arg(__args, 2) as Clan);
                if (actor == null)
                {
                    return;
                }

                float mod = PersonalityModifiers.Peace(
                    PersonalityCalculator.Compute(actor), Config.Current.PersonalityWeight);

                // 厌战：越厌战越想议和（PM `1 + 厌战/100*0.8`）。
                if (Config.Current.AiWarExhaustion)
                {
                    mod *= PersonalityModifiers.PeaceScoreByExhaustion(
                        WarExhaustion.Get(KingdomOf(actor), Arg(__args, 1) as Kingdom));
                }

                AddConverted(actor, "议和", mod, ref __result);
            }
            catch (Exception e)
            {
                Log.Error("[ai] 议和后置失败", e);
            }
        }

        private static void JoinPostfix(object[] __args, ref float __result)
        {
            if (!Ready(Config.Current.AiJoin))
            {
                return;
            }
            try
            {
                Clan clan = Arg(__args, 0) as Clan;
                if (clan == null || PlayerProbe.Of(clan) != PlayerKind.NotPlayer)
                {
                    return;
                }
                Hero actor = LeaderOf(clan);
                if (actor == null)
                {
                    return;
                }

                // PM 的公式里带「与目标国王的关系」和「对目标国王的好感」，这里照抄这两项。
                Kingdom kingdom = Arg(__args, 1) as Kingdom;
                Hero ruler = null;
                try
                {
                    ruler = kingdom == null ? null
                        : (kingdom.RulingClan == null ? kingdom.Leader : kingdom.RulingClan.Leader);
                }
                catch
                {
                    ruler = null;
                }

                float relation01 = 0f;
                float affinity = 0f;
                if (ruler != null && ruler != actor)
                {
                    relation01 = SafeRelation(actor, ruler) / 100f;
                    affinity = MemoryStore.Instance.GetImpression(actor, ruler).Affinity;
                }

                float joinFactor = PersonalityModifiers.JoinKingdom(
                    PersonalityCalculator.Compute(actor), relation01, affinity,
                    Config.Current.PersonalityWeight);
                if (PersonalityTraits.HasTag(Id(actor), "pm_ambitious"))
                {
                    joinFactor *= PersonalityModifiers.Blend(0.85f, Config.Current.PersonalityWeight);
                }
                Apply(actor, "投靠", joinFactor, ref __result);
            }
            catch (Exception e)
            {
                Log.Error("[ai] 投靠后置失败", e);
            }
        }

        /// <summary>1.5.7 的 `GetEffectiveRelationChange` 返回 int（原版的 Charm/Honor 层已在内部乘过），所以这里按倍率缩放整数结果。</summary>
        private static void RelationPostfix(object[] __args, ref int __result)
        {
            if (!Ready(Config.Current.AiRelation))
            {
                return;
            }
            // 1.4.8 只在「加好感」时走性格因子；1.5.7 的 GetEffectiveRelationChange 对正负都会调用，
            // 这里保持旧语义：掉好感不乘性格因子。
            if (__result <= 0)
            {
                return;
            }
            try
            {
                // PM 这一处读双方性格（相似度也算在里面），不是只看一方。
                Hero a = Arg(__args, 0) as Hero;
                Hero b = Arg(__args, 1) as Hero;
                if (a == null)
                {
                    return;
                }

                PersonalityVector va = PersonalityCalculator.Compute(a);
                PersonalityVector? vb = b == null ? (PersonalityVector?)null : PersonalityCalculator.Compute(b);
                // PM 还会乘「原版特质修正」；1.5.7 原版已把 Honor 算进结果，所以这里只补 Mercy/Generosity，见 VanillaRelation。
                ApplyRelation(a, b, PersonalityModifiers.RelationGain(
                    va, vb, VanillaRelation(a), b == null ? 1f : VanillaRelation(b),
                    Config.Current.PersonalityWeight), ref __result);
            }
            catch (Exception e)
            {
                Log.Error("[ai] 好感后置失败", e);
            }
        }

        /// <summary>原版特质层的好感乘子（PM `RelationIncreasePatch.GetVanillaRelationModifier`）。1.5.7 的 `GetEffectiveRelationChange` 已内置 Honor 因子，这里传 0 避免双重计算。</summary>
        private static float VanillaRelation(Hero h)
        {
            if (h == null)
            {
                return 1f;
            }
            try
            {
                return PersonalityModifiers.VanillaRelationModifier(
                    h.GetTraitLevel(DefaultTraits.Mercy),
                    h.GetTraitLevel(DefaultTraits.Generosity),
                    0);
            }
            catch
            {
                return 1f;
            }
        }

        /// <summary>拉军团否决只能把 true 改 false，不能反向允许。</summary>
        private static void ArmyBanPostfix(object[] __args, ref bool __result)
        {
            if (!__result || !Ready(Config.Current.AiArmyBan))
            {
                return;
            }
            try
            {
                MobileParty party = Arg(__args, 0) as MobileParty;
                Hero leader = party == null ? null : party.LeaderHero;
                if (leader == null)
                {
                    return;
                }

                float modifier = PersonalityModifiers.CreateArmy(
                    PersonalityCalculator.Compute(leader));
                if (modifier >= PersonalityModifiers.ArmyBanThreshold)
                {
                    return;
                }

                __result = false;
                Log.Info("[ai] 军团否决 " + Name(leader)
                    + " 意愿=" + F(modifier) + "（ai_army_ban）");
            }
            catch (Exception e)
            {
                Log.Error("[ai] 军团否决失败", e);
            }
        }


        private static void PatrolOffensivePostfix(object[] __args, ref float __result)
        {
            if (!Ready(true) || __result <= 0f)
            {
                return;
            }
            try
            {
                MobileParty party = Arg(__args, 2) as MobileParty;
                if (party == null || PlayerProbe.Of(party) != PlayerKind.NotPlayer
                    || party.Army != null || party.SiegeEvent != null)
                {
                    return;
                }
                Hero leader = party.LeaderHero;
                if (leader == null)
                {
                    return;
                }
                float mod = PersonalityModifiers.PatrolOffensive(
                    PersonalityCalculator.Compute(leader), Config.Current.PersonalityWeight,
                    PersonalityCombos.CombatBonus(leader));
                if (mod < 0.6f) mod = 0.6f;
                else if (mod > 1.6f) mod = 1.6f;
                Apply(leader, "攻势巡逻", mod, ref __result);
            }
            catch (Exception e)
            {
                Log.Error("[ai] 攻势巡逻后置失败", e);
            }
        }

        private static void PatrolDefensivePostfix(object[] __args, ref float __result)
        {
            if (!Ready(true) || __result <= 0f)
            {
                return;
            }
            try
            {
                MobileParty party = Arg(__args, 2) as MobileParty;
                if (party == null || PlayerProbe.Of(party) != PlayerKind.NotPlayer
                    || party.Army != null || party.SiegeEvent != null)
                {
                    return;
                }
                Hero leader = party.LeaderHero;
                if (leader == null)
                {
                    return;
                }
                float mod = PersonalityModifiers.PatrolDefensive(
                    PersonalityCalculator.Compute(leader), Config.Current.PersonalityWeight,
                    PersonalityCombos.DefenseBonus(leader));
                if (mod < 0.6f) mod = 0.6f;
                else if (mod > 1.6f) mod = 1.6f;
                Apply(leader, "守势巡逻", mod, ref __result);
            }
            catch (Exception e)
            {
                Log.Error("[ai] 守势巡逻后置失败", e);
            }
        }

        /// <summary>结盟意愿：PM 是加分（±25），不是乘数。</summary>
        private static void AlliancePostfix(object[] __args, ref float __result)
        {
            if (!Ready(Config.Current.AiAlliance))
            {
                return;
            }
            try
            {
                Hero actor = LeaderOf(Arg(__args, 2) as Clan);
                if (actor == null)
                {
                    return;
                }
                Hero other = LeaderOf(Arg(__args, 1) as Kingdom);
                float relation01;
                float affinity;
                Context(actor, other, out relation01, out affinity);

                AddPoints(actor, "结盟", PersonalityModifiers.AllianceSupport(
                    PersonalityCalculator.Compute(actor), relation01, affinity,
                    Config.Current.PersonalityWeight), ref __result);
            }
            catch (Exception e)
            {
                Log.Error("[ai] 结盟后置失败", e);
            }
        }

        /// <summary>盟友叫你参战：PM 加分 ±18。</summary>
        private static void CallToWarPostfix(object[] __args, ref float __result)
        {
            if (!Ready(Config.Current.AiAlliance))
            {
                return;
            }
            try
            {
                Hero actor = LeaderOf(Arg(__args, 3) as IFaction);
                if (actor == null)
                {
                    return;
                }
                Hero other = LeaderOf(Arg(__args, 0) as Kingdom);
                float relation01;
                float affinity;
                Context(actor, other, out relation01, out affinity);

                AddPoints(actor, "参战", PersonalityModifiers.CallToWar(
                    PersonalityCalculator.Compute(actor), relation01, affinity,
                    Config.Current.PersonalityWeight), ref __result);
            }
            catch (Exception e)
            {
                Log.Error("[ai] 参战后置失败", e);
            }
        }

        /// <summary>贸易协定：PM 加分 ±20。</summary>
        private static void TradeAgreementPostfix(object[] __args, ref float __result)
        {
            if (!Ready(Config.Current.AiTrade))
            {
                return;
            }
            try
            {
                Hero actor = LeaderOf(Arg(__args, 2) as Clan);
                if (actor == null)
                {
                    return;
                }
                Hero other = LeaderOf(Arg(__args, 1) as Kingdom);
                float relation01;
                float affinity;
                Context(actor, other, out relation01, out affinity);

                AddPoints(actor, "贸易协定", PersonalityModifiers.TradeAgreement(
                    PersonalityCalculator.Compute(actor), relation01, affinity,
                    Config.Current.PersonalityWeight), ref __result);
            }
            catch (Exception e)
            {
                Log.Error("[ai] 贸易协定后置失败", e);
            }
        }

        /// <summary>王国投票：所有 `KingdomDecision` 子类的 `DetermineSupport`。
        /// 宣战/议和/政策照 PM 1.0.4 改成加固定点数（`WarPeaceDecisionInfluence`），其余决策仍是整票倍率。</summary>
        private static void VotePostfix(object __instance, object[] __args, ref float __result)
        {
            if (!Ready(Config.Current.AiVote))
            {
                return;
            }
            try
            {
                Clan clan = Arg(__args, 0) as Clan;
                if (clan == null || PlayerProbe.Of(clan) != PlayerKind.NotPlayer)
                {
                    return;
                }
                Hero actor = LeaderOf(clan);
                if (actor == null)
                {
                    return;
                }
                float weight = Config.Current.PersonalityWeight;

                DeclareWarDecision war = __instance as DeclareWarDecision;
                if (war != null)
                {
                    DeclareWarDecision.DeclareWarDecisionOutcome outcome =
                        Arg(__args, 1) as DeclareWarDecision.DeclareWarDecisionOutcome;
                    if (outcome == null)
                    {
                        return;
                    }
                    float bias = VoteInfluence.War(PersonalityCalculator.Compute(actor),
                        VoteInfluence.InstabilityOf(clan), VoteInfluence.AffinityOf(actor, war.FactionToDeclareWarOn)) * weight;
                    AddPoints(actor, "宣战票", outcome.ShouldWarBeDeclared ? bias : -bias, ref __result);
                    return;
                }

                MakePeaceKingdomDecision peace = __instance as MakePeaceKingdomDecision;
                if (peace != null)
                {
                    MakePeaceKingdomDecision.MakePeaceDecisionOutcome outcome =
                        Arg(__args, 1) as MakePeaceKingdomDecision.MakePeaceDecisionOutcome;
                    if (outcome == null)
                    {
                        return;
                    }
                    float bias = VoteInfluence.Peace(PersonalityCalculator.Compute(actor),
                        VoteInfluence.InstabilityOf(clan), VoteInfluence.AffinityOf(actor, peace.FactionToMakePeaceWith)) * weight;
                    AddPoints(actor, "议和票", outcome.ShouldPeaceBeDeclared ? bias : -bias, ref __result);
                    return;
                }

                KingdomPolicyDecision policy = __instance as KingdomPolicyDecision;
                if (policy != null)
                {
                    KingdomPolicyDecision.PolicyDecisionOutcome outcome =
                        Arg(__args, 1) as KingdomPolicyDecision.PolicyDecisionOutcome;
                    PolicyObject target = policy.Policy;
                    if (outcome == null || target == null)
                    {
                        return;
                    }
                    float bias = VoteInfluence.Policy(PersonalityCalculator.Compute(actor),
                        target.EgalitarianWeight, target.OligarchicWeight, target.AuthoritarianWeight,
                        outcome.ShouldDecisionBeEnforced, IsInverted(policy)) * weight;
                    AddPoints(actor, "政策票", bias, ref __result);
                    return;
                }

                Apply(actor, "投票", PersonalityModifiers.VoteSupport(
                    PersonalityCalculator.Compute(actor), weight), ref __result);
            }
            catch (Exception e)
            {
                Log.Error("[ai] 投票后置失败", e);
            }
        }

        private static FieldInfo _invertedField;
        private static bool _invertedFieldTried;

        /// <summary>`KingdomPolicyDecision._isInvertedDecision` 是私有字段，1.5.7 没有公开访问器。</summary>
        private static bool IsInverted(KingdomPolicyDecision policy)
        {
            if (!_invertedFieldTried)
            {
                _invertedFieldTried = true;
                _invertedField = typeof(KingdomPolicyDecision).GetField("_isInvertedDecision",
                    BindingFlags.Instance | BindingFlags.NonPublic);
            }
            return _invertedField != null && (bool)_invertedField.GetValue(policy);
        }

        /// <summary>自动战斗优势：PM 给攻/守双方各加一项「指挥官性格加成」。</summary>
        private static void BattleAdvantagePostfix(MapEvent mapEvent,
            ref ExplainedNumber defenderAdvantage, ref ExplainedNumber attackerAdvantage)
        {
            if (!Ready(Config.Current.AiBattle) || mapEvent == null)
            {
                return;
            }
            try
            {
                Hero attacker = null;
                Hero defender = null;
                try { attacker = mapEvent.AttackerSide == null ? null : mapEvent.AttackerSide.LeaderParty == null ? null : mapEvent.AttackerSide.LeaderParty.LeaderHero; }
                catch { attacker = null; }
                try { defender = mapEvent.DefenderSide == null ? null : mapEvent.DefenderSide.LeaderParty == null ? null : mapEvent.DefenderSide.LeaderParty.LeaderHero; }
                catch { defender = null; }

                float weight = Config.Current.PersonalityWeight;
                string attackerTag = TagId(attacker);
                string defenderTag = TagId(defender);
                if (attacker != null)
                {
                    PersonalityVector va = PersonalityCalculator.Compute(attacker);
                    // PM TraitCombinationSystem.GetCombatBonus 乘在战斗指挥上，组合 clamp 最高 ×2。
                    float comboA = PersonalityCombos.CombatBonus(attacker);
                    float mod = PersonalityModifiers.BattleAdvantage(va, true, weight, comboA);
                    // 背叛率：PM `BetrayalSystem` 让该方自动战斗算得更弱（−背叛率 × 0.3 × 权重）。
                    mod -= PersonalityModifiers.BetrayalChance(va, attackerTag) * 0.3f * weight;
                    mod = PersonalityModifiers.SafetyClamp(mod, Config.Current.AiMaxDelta);
                    if (Math.Abs(mod - 1f) >= 0.005f)
                    {
                        attackerAdvantage.Add(mod - 1f, new TextObject("指挥官性格加成"));
                        if (AiLog.Allow("战斗优势|" + Id(attacker)))
                        {
                            Log.Info("[ai] 战斗优势(攻) " + Name(attacker) + " x" + F(mod));
                        }
                    }
                }
                if (defender != null)
                {
                    PersonalityVector vd = PersonalityCalculator.Compute(defender);
                    float comboD = PersonalityCombos.CombatBonus(defender);
                    float mod = PersonalityModifiers.BattleAdvantage(vd, false, weight, comboD);
                    mod -= PersonalityModifiers.BetrayalChance(vd, defenderTag) * 0.3f * weight;
                    // 空城计：守方优势 += bluff × 0.5 × 权重（攻方多疑/犹豫反而帮守方）。
                    mod += PersonalityModifiers.EmptyCityBluff(defenderTag, attackerTag) * 0.5f * weight;
                    mod = PersonalityModifiers.SafetyClamp(mod, Config.Current.AiMaxDelta);
                    if (Math.Abs(mod - 1f) >= 0.005f)
                    {
                        defenderAdvantage.Add(mod - 1f, new TextObject("指挥官性格加成"));
                        if (AiLog.Allow("战斗优势|" + Id(defender)))
                        {
                            Log.Info("[ai] 战斗优势(守) " + Name(defender) + " x" + F(mod));
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[ai] 战斗优势后置失败", e);
            }
        }

        /// <summary>AI 领主每日补兵：PM 直接往兵种经验里加，速度按性格缩放。</summary>
        private static void TroopGrowthPostfix(MobileParty mobileParty)
        {
            if (!Ready(Config.Current.AiTroopGrowth) || mobileParty == null)
            {
                return;
            }
            try
            {
                if (!mobileParty.IsLordParty)
                {
                    return;
                }
                // 玩家自己的队伍不碰（PM 也是这么排除的）。
                if (mobileParty.MapEvent != null)
                {
                    return;
                }
                if (PlayerProbe.Of(mobileParty) != PlayerKind.NotPlayer)
                {
                    return;
                }
                if (mobileParty.Army != null && mobileParty.Army.LeaderParty != null
                    && PlayerProbe.Of(mobileParty.Army.LeaderParty) != PlayerKind.NotPlayer)
                {
                    return;
                }

                Hero leader = mobileParty.LeaderHero;
                float mod = 1f;
                if (leader != null)
                {
                    mod = PersonalityModifiers.TroopGrowth(
                        PersonalityCalculator.Compute(leader), Config.Current.PersonalityWeight);
                }

                for (int i = 0; i < mobileParty.MemberRoster.Count; i++)
                {
                    CharacterObject character = mobileParty.MemberRoster.GetCharacterAtIndex(i);
                    if (character == null || character.IsHero)
                    {
                        continue;
                    }
                    // PM `AiTroopGrowthPatch`：`AiTroopXpMultiplier` 默认 6f。
                    int extra = (int)(6f * mod * mobileParty.MemberRoster.GetElementNumber(i)
                        * (5f + character.Level));
                    if (extra > 0)
                    {
                        mobileParty.MemberRoster.SetElementXp(i,
                            mobileParty.MemberRoster.GetElementXp(i) + extra);
                    }
                }

                if (leader != null && AiLog.Allow("补兵|" + Id(leader)))
                {
                    Log.Info("[ai] 补兵 " + Name(leader) + " x" + F(mod));
                }
            }
            catch (Exception e)
            {
                Log.Error("[ai] 补兵后置失败", e);
            }
        }

        private static void InstallTroopGrowth()
        {
            if (!Config.Current.AiTroopGrowth)
            {
                Log.Info("[ai] 域 troop_growth 已关闭（配置）");
                return;
            }
            if (PatchedSet.Contains("troop_growth"))
            {
                return;
            }

            try
            {
                Type type = typeof(TaleWorlds.CampaignSystem.CampaignBehaviors.MobilePartyTrainingBehavior);
                if (type == null)
                {
                    FailedTags.Add("troop_growth");
                    Log.Warn("[ai] 域 troop_growth 跳过：找不到 MobilePartyTrainingBehavior");
                    return;
                }
                MethodInfo target = CoopReflect.Method(type, "OnDailyTickParty");
                if (target == null)
                {
                    FailedTags.Add("troop_growth");
                    Log.Warn("[ai] 域 troop_growth 跳过：OnDailyTickParty 不在 " + type.FullName);
                    return;
                }
                MethodInfo postfix = typeof(PersonalityHooks).GetMethod(
                    nameof(TroopGrowthPostfix), BindingFlags.Static | BindingFlags.NonPublic);
                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId + ".troop_growth");
                if (harmony == null || postfix == null)
                {
                    FailedTags.Add("troop_growth");
                    Log.Warn("[ai] 域 troop_growth 跳过：Harmony/postfix 未就绪");
                    return;
                }
                if (!harmony.Patch(target, postfix: postfix))
                {
                    FailedTags.Add("troop_growth");
                    Log.Warn("[ai] 域 troop_growth 挂载返回 false");
                    return;
                }
                Mark("troop_growth");
                Log.Info("[ai] 已挂 troop_growth -> " + type.Name + ".OnDailyTickParty");
            }
            catch (Exception e)
            {
                FailedTags.Add("troop_growth");
                Log.Error("[ai] 域 troop_growth 挂载失败", e);
            }
        }

        private static void InstallVote()
        {
            if (!Config.Current.AiVote)
            {
                Log.Info("[ai] 域 vote 已关闭（配置）");
                return;
            }
            if (PatchedSet.Contains("vote"))
            {
                return;
            }

            try
            {
                Type baseType = typeof(KingdomDecision);
                if (baseType == null)
                {
                    FailedTags.Add("vote");
                    Log.Warn("[ai] 域 vote 跳过：找不到 KingdomDecision");
                    return;
                }

                MethodInfo postfix = typeof(PersonalityHooks).GetMethod(
                    "VotePostfix", BindingFlags.Static | BindingFlags.NonPublic);
                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId + ".vote");
                if (postfix == null || harmony == null)
                {
                    FailedTags.Add("vote");
                    Log.Warn("[ai] 域 vote 跳过：Harmony/postfix 未就绪");
                    return;
                }

                Type[] signature = { typeof(Clan), typeof(DecisionOutcome) };
                int matched = 0;
                int failed = 0;
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    Type[] types;
                    try { types = assemblies[i].GetTypes(); }
                    catch { continue; }
                    for (int j = 0; j < types.Length; j++)
                    {
                        Type type = types[j];
                        try
                        {
                            if (type == null || type == baseType || type.IsAbstract
                                || !baseType.IsAssignableFrom(type))
                            {
                                continue;
                            }
                            MethodInfo target = type.GetMethod("DetermineSupport",
                                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                                null, signature, null);
                            if (target == null)
                            {
                                continue;
                            }

                            matched++;
                            string key = (target.DeclaringType == null ? type.FullName : target.DeclaringType.FullName)
                                + "." + target.Name;
                            if (VotePatchedTargets.Contains(key))
                            {
                                continue;
                            }
                            if (!harmony.Patch(target, postfix: postfix))
                            {
                                failed++;
                                continue;
                            }
                            VotePatchedTargets.Add(key);
                        }
                        catch
                        {
                            failed++;
                        }
                    }
                }

                if (matched > 0 && failed == 0)
                {
                    Mark("vote");
                    Log.Info("[ai] 已挂 vote -> " + VotePatchedTargets.Count + " 个 KingdomDecision 子类");
                }
                else
                {
                    FailedTags.Add("vote");
                    Log.Warn("[ai] 域 vote 尚未装全：matched=" + matched + " failed=" + failed
                        + " patched=" + VotePatchedTargets.Count);
                }
            }
            catch (Exception e)
            {
                FailedTags.Add("vote");
                Log.Error("[ai] 域 vote 挂载失败", e);
            }
        }

        private static string JoinSet(HashSet<string> set)
        {
            if (set == null || set.Count == 0)
            {
                return "(无)";
            }
            return string.Join(",", set);
        }

        private static void Mark(string tag)
        {
            PatchedSet.Add(tag);
            FailedTags.Remove(tag);            if (_tagCount < PatchedTags.Length)
            {
                PatchedTags[_tagCount++] = tag;
            }
            else
            {
                _tagCount++;
            }
        }

        private static void Context(Hero actor, Hero other, out float relation01, out float affinity)
        {
            relation01 = 0f;
            affinity = 0f;
            if (actor == null || other == null || other == actor)
            {
                return;
            }
            relation01 = SafeRelation(actor, other) / 100f;
            affinity = MemoryStore.Instance.GetImpression(actor, other).Affinity;
        }

        private static void AddPoints(Hero actor, string domain, float points, ref float result)
        {
            if (float.IsNaN(points) || float.IsInfinity(points) || Math.Abs(points) < 0.01f)
            {
                return;
            }
            result += points;
            if (AiLog.Allow(domain + "|" + Id(actor)))
            {
                Log.Info("[ai] " + domain + " " + Name(actor) + " "
                    + (points > 0f ? "+" : string.Empty) + F(points));
            }
        }

        /// <summary>PM `WarPeaceDecisionInfluence` 的加性收口：Δ分 = (倍率-1) × max(20, |原分|×0.1)，单票封顶 ±45。
        /// 宣战/议和的分差动辄上百，乘倍率在低分时几乎没有效果，PM 1.0.4 因此改成加固定点数。</summary>
        private static void AddConverted(Hero actor, string domain, float factor, ref float result)
        {
            factor = PersonalityModifiers.SafetyClamp(factor, Config.Current.AiMaxDelta);
            if (float.IsNaN(factor) || float.IsInfinity(factor))
            {
                return;
            }
            float scale = Math.Max(20f, Math.Abs(result) * 0.1f);
            float points = (factor - 1f) * scale;
            if (points > 45f) points = 45f;
            else if (points < -45f) points = -45f;
            AddPoints(actor, domain, points, ref result);
        }


        /// <summary>战斗结束后给双方统领设「攻击意向 / 避战意向」，24 游戏小时后原版自动恢复。由 <see cref="LivingCharactersBehavior.RegisterEvents"/> 挂在 `CampaignEvents.MapEventEnded`（服务端）。</summary>
        public static void OnMapEventEndedStance(MapEvent mapEvent)
        {
            if (mapEvent == null || !Ready(Config.Current.AiBattleStance))
            {
                return;
            }
            try
            {
                ApplyStance(mapEvent.AttackerSide);
                ApplyStance(mapEvent.DefenderSide);
            }
            catch (Exception e)
            {
                Log.Error("[ai] 战场主动性失败", e);
            }
        }

        private static void ApplyStance(MapEventSide side)
        {
            if (side == null || side.LeaderParty == null)
            {
                return;
            }
            ApplyPersonalityStance(side.LeaderParty.MobileParty, side.LeaderParty.LeaderHero);
        }

        /// <summary>按性格给一支部队设「攻击意向 / 避战意向」（PM `ApplyPersonalityBattleStance`）；战斗结束时给双方统领用，第三方介入把部队开进战场时也用它（PM 在 `ExecuteIntervention` 里就是调这个）。</summary>
        public static void ApplyPersonalityStance(MobileParty party, Hero hero)
        {
            if (party == null || hero == null)
            {
                return;
            }
            if (party.Ai == null)
            {
                return;
            }

            PersonalityVector v = PersonalityCalculator.Compute(hero);
            float attack = 1f + v.Aggression * 0.3f + v.RiskTaking * 0.2f;
            float avoid = 1f + (v.RiskTaking < 0f ? -v.RiskTaking * 0.3f : 0f) - v.Aggression * 0.2f;
            party.Ai.SetInitiative(attack, avoid, 24f);

            // PM 还会顺手改士气（只有这三个特质动）。
            string tag = TagId(hero);
            if (PersonalityTraits.HasTag(tag, "pm_ironwill")) party.RecentEventsMorale += 8f;
            if (PersonalityTraits.HasTag(tag, "pm_veteran")) party.RecentEventsMorale += 4f;
            if (PersonalityTraits.HasTag(tag, "pm_coward")) party.RecentEventsMorale -= 6f;

            if (AiLog.Allow("主动性|" + Id(hero)))
            {
                Log.Info("[ai] 主动性 " + Name(hero) + " 攻击=" + F(attack) + " 避战=" + F(avoid));
            }
        }


        /// <summary>给公式表用的 id：拿不到就返回空串（`HasTag` 对空串一律 false），不能拿 "?" 去哈希。</summary>
        private static string TagId(Hero hero)
        {
            try
            {
                return hero == null ? string.Empty : (hero.StringId ?? string.Empty);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static Kingdom KingdomOf(Hero hero)
        {
            try
            {
                return hero == null || hero.Clan == null ? null : hero.Clan.Kingdom;
            }
            catch
            {
                return null;
            }
        }

        private static bool Ready(bool domainOn)
        {
            return Config.Current.Enable && Config.Current.AiEnable && domainOn && Env.IsServer
                && PersonalityState.Ready;
        }

        private static void Apply(Hero actor, string domain, float factor, ref float result)
        {
            factor = PersonalityModifiers.SafetyClamp(factor, Config.Current.AiMaxDelta);
            if (Math.Abs(factor - 1f) < 0.0005f)
            {
                return;
            }
            if (float.IsNaN(factor) || float.IsInfinity(factor))
            {
                return;
            }

            result *= factor;
            if (AiLog.Allow(domain + "|" + Id(actor)))
            {
                Log.Info("[ai] " + domain + " " + Name(actor) + " x" + F(factor));
            }
        }

        /// <summary>1.5.7 的关系增益是 int：按倍率缩放并四舍五入，余量留在 RelationCarry 里跨次累积。</summary>
        private static void ApplyRelation(Hero a, Hero b, float factor, ref int result)
        {
            factor = PersonalityModifiers.SafetyClamp(factor, Config.Current.AiMaxDelta);
            if (result == 0 || Math.Abs(factor - 1f) < 0.02f)
            {
                return;
            }
            if (float.IsNaN(factor) || float.IsInfinity(factor))
            {
                return;
            }

            string key = PairKey(a, b);
            float carry;
            RelationCarry.TryGetValue(key, out carry);
            int before = result;
            float scaled = before * factor + carry;
            int rounded = (int)Math.Round(scaled, MidpointRounding.AwayFromZero);
            if (rounded == 0 && before != 0)
            {
                // 性格因子再小也不该把「有增幅」变成 0；符号跟随原值。
                rounded = before > 0 ? 1 : -1;
            }
            RelationCarry[key] = Math.Max(-0.99f, Math.Min(0.99f, scaled - rounded));
            if (RelationCarry.Count > 4096)
            {
                RelationCarry.Clear();
            }
            result = rounded;
            if (AiLog.Allow("好感|" + Id(a)))
            {
                Log.Info("[ai] 好感 " + Name(a) + " x" + F(factor) + " " + before + " -> " + rounded);
            }
        }

        private static string PairKey(Hero a, Hero b)
        {
            string x = Id(a) ?? string.Empty;
            string y = Id(b) ?? string.Empty;
            return string.CompareOrdinal(x, y) <= 0 ? x + "|" + y : y + "|" + x;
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

        private static object Arg(object[] args, int index)
        {
            if (args == null || index < 0 || index >= args.Length)
            {
                return null;
            }
            return args[index];
        }

        private static Hero LeaderOf(Clan clan)
        {
            try
            {
                return clan == null ? null : clan.Leader;
            }
            catch
            {
                return null;
            }
        }

        private static Hero LeaderOf(Kingdom kingdom)
        {
            try
            {
                if (kingdom == null)
                {
                    return null;
                }
                if (kingdom.RulingClan != null)
                {
                    return kingdom.RulingClan.Leader;
                }
                return kingdom.Leader;
            }
            catch
            {
                return null;
            }
        }

        private static Hero LeaderOf(IFaction faction)
        {
            try
            {
                if (faction == null)
                {
                    return null;
                }
                Kingdom kingdom = faction as Kingdom;
                if (kingdom != null)
                {
                    return LeaderOf(kingdom);
                }
                Clan clan = faction as Clan;
                if (clan != null)
                {
                    return clan.Leader;
                }
                return null;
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

        private static string Join(string[] items, int count)
        {
            string result = string.Empty;
            for (int i = 0; i < count && i < items.Length; i++)
            {
                if (i > 0)
                {
                    result += ",";
                }
                result += items[i];
            }
            return result;
        }
    }
}
