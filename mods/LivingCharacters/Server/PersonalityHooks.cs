using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace LivingCharacters
{
    /// <summary>
    /// 性格 → 原版决策评分的挂点（**只在服务端**）。
    ///
    /// 每一处都是「后置 × 一个系数」的纯函数形状：公式全在 <see cref="PersonalityModifiers"/>，
    /// 这里只负责接线、开关、日志。这样加一个决策域 = 在公式表加一个方法 + 在
    /// <see cref="Install"/> 里加一行，不用碰别的。
    ///
    /// 为什么全都 gated 在服务端：Coop 客户端跑的是同一份 DLL、也在本地跑战役模拟。
    /// 只让服务端算，客户端显示以服务端同步下来的结果为准，避免两份系数各自生效。
    /// </summary>
    internal static class PersonalityHooks
    {
        public static bool Installed { get; private set; }
        public static string LastError = string.Empty;

        private const string HarmonyId = "LivingCharacters.PersonalityHooks";

        /// <summary>本次装上的域数量（给 selftest / 启动日志用）。</summary>
        public static int PatchedCount { get; private set; }

        private static readonly string[] PatchedTags = new string[24];
        private static int _tagCount;

        /// <summary>已经成功挂上的域（重试时跳过，避免同一个后置被 Harmony 挂两遍、系数乘两次）。</summary>
        private static readonly HashSet<string> PatchedSet = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>这次没挂上、下次还要重试的域（配置关掉的**不算**失败）。</summary>
        private static readonly HashSet<string> FailedTags = new HashSet<string>(StringComparer.Ordinal);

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

                // 第一批：外交与目标评分
                TryPatch(diplomacy, "GetScoreOfDeclaringWar", "WarPostfix",
                    Config.Current.AiWar, "war");
                TryPatch(diplomacy, "GetScoreOfDeclaringPeaceForClan", "PeacePostfix",
                    Config.Current.AiPeace, "peace");
                TryPatch(diplomacy, "GetScoreOfClanToJoinKingdom", "JoinPostfix",
                    Config.Current.AiJoin, "join");
                TryPatch(diplomacy, "GetRelationIncreaseFactor", "RelationPostfix",
                    Config.Current.AiRelation, "relation");

                // 第二批：巡逻 / 联盟 / 贸易 / 投票 / 自动战斗 / AI 补兵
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

                // 第三批：界面可见的三个数字（**双端都要挂**，客户端见 Client\LocalModelPatches.cs）
                TryPatch(wage, "GetTotalWage", "WagePostfix",
                    Config.Current.AiWage, "wage");
                TryPatch(size, "GetPartyMemberSizeLimit", "SizeLimitPostfix",
                    Config.Current.AiSizeLimit, "size_limit");
                TryPatch(army, "CalculatePartyInfluenceCost", "InfluenceCostPostfix",
                    Config.Current.AiInfluenceCost, "influence_cost");

                // 越线项：拉军团否决（默认关）
                TryPatch(army, "CanLordCreateArmy", "ArmyBanPostfix",
                    Config.Current.AiArmyBan, "army_ban");

                PatchedCount = _tagCount;
                // 2026-11-27 评审修正（P1）：只有「所有启用域都挂上了」才算装完，否则外层
                // 5 秒后重试（原来 `_tagCount > 0` 就算成功，一个域挂失败就永久放弃）。
                // 重试是安全的：`PatchedSet` 让已经挂上的域直接跳过，不会重复 patch。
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
                // 配置关掉是**有意的**，不算失败，也不影响「全部装完」的判定。
                Log.Info("[ai] 域 " + tag + " 已关闭（配置）");
                return true;
            }
            if (PatchedSet.Contains(tag))
            {
                // 上一轮已经挂上了（重试路径），不要重复 patch。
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
                    // 工资 / 带兵上限 / 影响力成本三个后置放在共享的 ModelPostfixes 里（客户端也要用）。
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

                harmony.Patch(target, postfix: postfix);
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

        // ---- 后置：每个域一个，参数一律用 object[] 取，避免原版改参数名后绑定失败 ----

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

                Apply(actor, "宣战", mod, ref __result);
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

                Apply(actor, "议和", mod, ref __result);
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

                Apply(actor, "投靠", PersonalityModifiers.JoinKingdom(
                    PersonalityCalculator.Compute(actor), relation01, affinity,
                    Config.Current.PersonalityWeight), ref __result);
            }
            catch (Exception e)
            {
                Log.Error("[ai] 投靠后置失败", e);
            }
        }

        private static void RelationPostfix(object[] __args, ref float __result)
        {
            if (!Ready(Config.Current.AiRelation))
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
                // PM 还会乘「原版特质修正」——那是 PM 自己外加的一层，原版
                // DefaultDiplomacyModel 里并没有（评审 D4）。每人 0.68~1.38，成对最高 ×1.9。
                Apply(a, "好感", PersonalityModifiers.RelationGain(
                    va, vb, VanillaRelation(a), b == null ? 1f : VanillaRelation(b),
                    Config.Current.PersonalityWeight), ref __result);
            }
            catch (Exception e)
            {
                Log.Error("[ai] 好感后置失败", e);
            }
        }

        /// <summary>
        /// 原版特质层的好感乘子（PM `RelationIncreasePatch.GetVanillaRelationModifier`）。
        /// 用**原版特质等级**做输入，不用性格向量——这样它不受向量层任何缩放影响，
        /// 双端也必然一致（特质是 Coop 同步过的）。
        /// </summary>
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
                    h.GetTraitLevel(DefaultTraits.Honor));
            }
            catch
            {
                return 1f;
            }
        }

        /// <summary>越线项：只把 true 改 false，永不反过来。开了才生效。</summary>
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

        // ---- 第二批后置：巡逻 / 联盟 / 贸易 / 投票 / 自动战斗 / 补兵 ----

        private static void PatrolOffensivePostfix(object[] __args, ref float __result)
        {
            if (!Ready(true) || __result <= 0f)
            {
                return;
            }
            try
            {
                Hero leader = ModelPostfixes.EffectiveLeader(Arg(__args, 2) as MobileParty);
                if (leader == null)
                {
                    return;
                }
                Apply(leader, "攻势巡逻", PersonalityModifiers.PatrolOffensive(
                    PersonalityCalculator.Compute(leader), Config.Current.PersonalityWeight,
                    PersonalityCombos.CombatBonus(leader)),
                    ref __result);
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
                Hero leader = ModelPostfixes.EffectiveLeader(Arg(__args, 2) as MobileParty);
                if (leader == null)
                {
                    return;
                }
                Apply(leader, "守势巡逻", PersonalityModifiers.PatrolDefensive(
                    PersonalityCalculator.Compute(leader), Config.Current.PersonalityWeight,
                    PersonalityCombos.DefenseBonus(leader)),
                    ref __result);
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

        /// <summary>王国投票：所有 `KingdomDecision` 子类的 `DetermineSupport`（PM 的 IdeologyPolicyPatch）。</summary>
        private static void VotePostfix(object[] __args, ref float __result)
        {
            if (!Ready(Config.Current.AiVote))
            {
                return;
            }
            try
            {
                Hero actor = LeaderOf(Arg(__args, 0) as Clan);
                if (actor == null)
                {
                    return;
                }
                Apply(actor, "投票", PersonalityModifiers.VoteSupport(
                    PersonalityCalculator.Compute(actor), Config.Current.PersonalityWeight),
                    ref __result);
            }
            catch (Exception e)
            {
                Log.Error("[ai] 投票后置失败", e);
            }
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
                    // 组合人格（PM `TraitCombinationSystem.GetCombatBonus`）：乘在「战斗指挥」上，
                    // 最高 ×2（战神+天选之人+有勇有谋…），是 PM 战斗数值里最大的单一杠杆。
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
                if (IsPlayerClan(mobileParty))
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
                    int extra = (int)(mod * mobileParty.MemberRoster.GetElementNumber(i)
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
                Type type = FindTypeByName("MobilePartyTrainingBehavior");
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
                    "TroopGrowthPostfix", BindingFlags.Static | BindingFlags.NonPublic);
                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId + ".troop_growth");
                if (harmony == null || postfix == null)
                {
                    FailedTags.Add("troop_growth");
                    Log.Warn("[ai] 域 troop_growth 跳过：Harmony/postfix 未就绪");
                    return;
                }
                harmony.Patch(target, postfix: postfix);
                Mark("troop_growth");
                Log.Info("[ai] 已挂 troop_growth -> " + type.Name + ".OnDailyTickParty");
            }
            catch (Exception e)
            {
                FailedTags.Add("troop_growth");
                Log.Error("[ai] 域 troop_growth 挂载失败", e);
            }
        }

        /// <summary>投票：反射把所有 `KingdomDecision` 子类的 `DetermineSupport` 都挂上（PM 的做法）。</summary>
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
                Type baseType = FindTypeByName("KingdomDecision");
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
                int patched = 0;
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
                            harmony.Patch(target, postfix: postfix);
                            patched++;
                        }
                        catch
                        {
                            // 单个决策类挂不上不影响其它
                        }
                    }
                }

                if (patched > 0)
                {
                    Mark("vote");
                    Log.Info("[ai] 已挂 vote -> " + patched + " 个 KingdomDecision 子类");
                }
                else
                {
                    FailedTags.Add("vote");
                    Log.Warn("[ai] 域 vote 跳过：没有匹配到任何 KingdomDecision 子类");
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

        private static Type FindTypeByName(string name)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type[] types;
                try { types = assemblies[i].GetTypes(); }
                catch { continue; }
                for (int j = 0; j < types.Length; j++)
                {
                    if (types[j] != null && types[j].Name == name)
                    {
                        return types[j];
                    }
                }
            }
            return null;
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

        // ---- 战斗结束：按性格设战场主动性（PM `ApplyPersonalityBattleStance`） ----

        /// <summary>
        /// 战斗结束后给双方统领设「攻击意向 / 避战意向」，24 游戏小时后原版自动恢复。
        /// 由 <see cref="LivingCharactersBehavior.RegisterEvents"/> 挂在 `CampaignEvents.MapEventEnded`（服务端）。
        /// </summary>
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

        /// <summary>
        /// 按性格给一支部队设「攻击意向 / 避战意向」（PM `ApplyPersonalityBattleStance`）。
        /// 战斗结束时给双方统领用（<see cref="OnMapEventEndedStance"/>）；
        /// 第三方介入把部队开进战场时也用它（PM 在 `ExecuteIntervention` 里就是调这个）。
        /// </summary>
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

        // ---- 小工具 ----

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
            return Config.Current.Enable && Config.Current.AiEnable && domainOn && Env.IsServer;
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

        /// <summary>专用服务器上 `Clan.PlayerClan` 可能抛，一律包起来。</summary>
        private static bool IsPlayerClan(MobileParty party)
        {
            try
            {
                PartyBase unit = party.Party;
                if (unit == null || unit.Owner == null)
                {
                    return false;
                }
                Clan playerClan = Clan.PlayerClan;
                return playerClan != null && unit.Owner.Clan == playerClan;
            }
            catch
            {
                return false;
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
