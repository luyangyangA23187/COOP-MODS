using System;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;

namespace CoopFamily
{
    /// <summary>
    /// 婚姻规则：**不再替换 MarriageModel 实例**，改成 Harmony 补丁挂在原版
    /// DefaultMarriageModel 的方法上。
    ///
    /// 原因：Coop 自己用 PlayerMarriageModelPatches 以 Harmony **prefix** 的方式接管
    /// “玩家↔玩家”的配对判定（reference/BannerlordCoop/source/GameInterface/Services/Heroes/
    /// Patches/PlayerMarriageModelPatches.cs:19-31）。prefix 绑在原版类型的方法上，
    /// 一旦我们把 Campaign.Current.Models.MarriageModel 换成自己的子类实例，Coop 那条
    /// prefix 就再也不会被执行——玩家之间的婚姻接管静默失效。
    ///
    /// 同一批方法的补丁顺序上还有一个坑：Coop 的 prefix 返回 false 时 postfix 仍然会跑
    /// （Harmony 语义），所以每个 postfix 都必须先判“这一对是不是两个玩家”，是就原样保留
    /// Coop 写出来的 __result，绝不覆盖。
    /// </summary>
    internal static class FamilyMarriagePatches
    {
        private const string HarmonyId = "CoopFamily.marriageModel";

        private static bool _installed;
        private static HarmonyHandle _harmony;

        // 强制配对通道：服务端 marry 命令落地时临时打开（[ThreadStatic]，只影响当前线程
        // 这次 MarriageAction.Apply 的那一次判定）。用途只有一个——翻案 Coop 对
        // 「玩家↔玩家」同性/近亲的硬否（PlayerMarriageModelPatches.cs:13-31）。
        [ThreadStatic] private static Hero _forcedFirst;
        [ThreadStatic] private static Hero _forcedSecond;

        public static bool Installed
        {
            get { return _installed; }
        }

        /// <summary>打开强制配对（服务端命令专用，必须 try/finally 关掉）。</summary>
        public static void BeginForcedPair(Hero first, Hero second)
        {
            _forcedFirst = first;
            _forcedSecond = second;
        }

        public static void EndForcedPair()
        {
            _forcedFirst = null;
            _forcedSecond = null;
        }

        public static bool IsForcedPair(Hero first, Hero second)
        {
            if (first == null || second == null)
            {
                return false;
            }
            return (ReferenceEquals(_forcedFirst, first) && ReferenceEquals(_forcedSecond, second))
                || (ReferenceEquals(_forcedFirst, second) && ReferenceEquals(_forcedSecond, first));
        }

        public static void Install()
        {
            if (_installed)
            {
                return;
            }
            _installed = true;

            try
            {
                _harmony = HarmonyHost.Create(HarmonyId);
            }
            catch (Exception e)
            {
                Log.Error("[marriage] Harmony 实例创建失败", e);
                return;
            }

            Type model = typeof(DefaultMarriageModel);

            Patch(model, "get_MinimumMarriageAgeMale", null, nameof(MinAgeMalePostfix));
            Patch(model, "get_MinimumMarriageAgeFemale", null, nameof(MinAgeFemalePostfix));
            Patch(model, "IsCoupleSuitableForMarriage", null, nameof(CouplePostfix));
            Patch(model, "IsSuitableForMarriage", null, nameof(SuitablePostfix));
            Patch(model, "GetClanAfterMarriage", null, nameof(ClanAfterMarriagePostfix));
            Patch(model, "NpcCoupleMarriageChance", null, nameof(NpcChancePostfix));

            HarmonyHost.Report();
        }

        private static void Patch(Type type, string target, string prefix, string postfix)
        {
            try
            {
                System.Reflection.MethodInfo original = CoopReflect.Method(type, target);
                if (original == null)
                {
                    Log.Error("[marriage] 目标方法未找到: " + type.Name + "." + target);
                    return;
                }

                System.Reflection.MethodInfo pre = prefix == null
                    ? null
                    : CoopReflect.Method(typeof(FamilyMarriagePatches), prefix);
                System.Reflection.MethodInfo post = postfix == null
                    ? null
                    : CoopReflect.Method(typeof(FamilyMarriagePatches), postfix);

                if (pre == null && post == null)
                {
                    Log.Error("[marriage] 补丁方法未找到: " + target + " (" + prefix + "/" + postfix + ")");
                    return;
                }

                if (_harmony.Patch(original, prefix: pre, postfix: post))
                {
                    Log.Info("[marriage] patch OK: " + type.Name + "." + target);
                }
                else
                {
                    Log.Error("[marriage] patch FAILED: " + type.Name + "." + target);
                }
            }
            catch (Exception e)
            {
                Log.Error("[marriage] patch FAILED: " + target, e);
            }
        }

        // ── 年龄门槛 ────────────────────────────────────────────────

        private static void MinAgeMalePostfix(ref int __result)
        {
            Config cfg = Config.Current;
            if (cfg != null)
            {
                __result = cfg.MinMarriageAgeMale;
            }
        }

        private static void MinAgeFemalePostfix(ref int __result)
        {
            Config cfg = Config.Current;
            if (cfg != null)
            {
                __result = cfg.MinMarriageAgeFemale;
            }
        }

        // ── 这一对能不能结婚 ────────────────────────────────────────

        private static void CouplePostfix(
            DefaultMarriageModel __instance, Hero firstHero, Hero secondHero, ref bool __result)
        {
            // 强制配对优先：服务端的 marry 命令已经在我们自己的规则里判过了，
            // 这里把 Coop prefix 写的 false 直接翻成 true——
            // Harmony 的语义是「prefix 返回 false 时 postfix 照样执行」，
            // 所以这个 postfix 正好能改掉 Coop 的硬否（坑 §7.3 的反向用法）。
            if (IsForcedPair(firstHero, secondHero))
            {
                Log.Info("[marriage] 强制配对放行: " + Polygamy.NameOf(firstHero) + " <-> " + Polygamy.NameOf(secondHero));
                __result = true;
                return;
            }

            // Coop 的玩家↔玩家接管：它 prefix 里自己写 __result 并跳过原版，
            // 我们的 postfix 照样会被调用，这里必须原样放行。
            if (FamilyRules.IsPlayerHero(firstHero) && FamilyRules.IsPlayerHero(secondHero))
            {
                return;
            }

            try
            {
                __result = EvaluateCouple(__instance, firstHero, secondHero);
            }
            catch (Exception e)
            {
                Log.Error("[marriage] IsCoupleSuitableForMarriage 判定失败，保留原版结果", e);
            }
        }

        private static bool EvaluateCouple(DefaultMarriageModel model, Hero firstHero, Hero secondHero)
        {
            if (firstHero == null || secondHero == null || firstHero == secondHero)
            {
                return false;
            }

            Config cfg = Config.Current;

            if (!model.IsClanSuitableForMarriage(firstHero.Clan)
                || !model.IsClanSuitableForMarriage(secondHero.Clan))
            {
                return false;
            }

            // 玩家↔玩家不做多配偶：任一方已有在世配偶就拒绝。
            // （这段在 CouplePostfix 里已经被放行给 Coop，这里只是兜住作弊命令路径。）
            if (FamilyRules.IsPlayerHero(firstHero) && FamilyRules.IsPlayerHero(secondHero)
                && (HasLivingSpouseOtherThan(firstHero, secondHero)
                    || HasLivingSpouseOtherThan(secondHero, firstHero)))
            {
                return false;
            }

            // 两个族长不能互娶（官方规则）
            if (firstHero.Clan != null && secondHero.Clan != null
                && firstHero.Clan.Leader == firstHero && secondHero.Clan.Leader == secondHero)
            {
                return false;
            }

            // 同性婚姻：只允许玩家参与（玩家↔同性 NPC / 玩家↔玩家）。
            // 普通 NPC 之间永远不允许，否则 AI 每日通婚会自己配出同性夫妻。
            if (firstHero.IsFemale == secondHero.IsFemale
                && !FamilyRules.AllowsSameGenderPair(firstHero, secondHero))
            {
                return false;
            }

            if (!cfg.AllowRelatedMarriage && FamilyRules.AreRelated(firstHero, secondHero, 3))
            {
                return false;
            }

            // 好感度不再是能不能结婚的门槛：
            // 它只决定对话里那个直接求婚选项是否出现（见 LivingCharacters 的对话层）。
            if (!firstHero.CanMarry() || !secondHero.CanMarry())
            {
                return false;
            }

            // 抢婚/多配偶时允许多段恋爱关系，否则已婚角色的旧恋情会直接卡死
            if (!cfg.AllowMultipleSpouses
                && (HasOtherCourtship(firstHero, secondHero) || HasOtherCourtship(secondHero, firstHero)))
            {
                return false;
            }

            // 把已婚的别家族长卷进来会留下无主家族——只有玩家方参与时才需要拦。
            // 玩家家族必须从**这一对**里推出来：服务端上 Clan.PlayerClan 只等于
            // 某一个玩家（或一个旧家族），拿它判断会把第二个玩家的家族当成别家，
            // 也会误伤 NPC↔NPC 的婚姻。
            if (cfg.AllowMultipleSpouses)
            {
                Hero playerSide = PlayerSideOf(firstHero, secondHero);
                if (playerSide != null)
                {
                    Hero otherSide = ReferenceEquals(playerSide, firstHero) ? secondHero : firstHero;
                    Clan playerClan = playerSide.Clan;
                    if (playerClan != null && IsMarriedForeignClanLeader(otherSide, playerClan))
                    {
                        return false;
                    }
                }
            }

            if (cfg.EnableNpcAgeDifferenceLimit
                && !FamilyRules.IsPlayerHero(firstHero)
                && !FamilyRules.IsPlayerHero(secondHero)
                && Math.Abs(firstHero.Age - secondHero.Age) > cfg.NpcMaxAgeDifference)
            {
                return false;
            }

            return true;
        }

        // ── 单人是否还在可出嫁/可娶状态 ─────────────────────────────

        private static void SuitablePostfix(Hero maidenOrSuitor, ref bool __result)
        {
            if (__result || maidenOrSuitor == null)
            {
                return;
            }

            try
            {
                Config cfg = Config.Current;
                if (!cfg.AllowMultipleSpouses)
                {
                    return;
                }

                Hero spouse = Polygamy.GetSpouseRaw(maidenOrSuitor);
                bool spouseAlive = spouse != null && spouse.IsAlive;

                // 配偶已经死了但指针还没清（跨存档/Coop 同步都可能出现）：
                // 按丧偶处理，允许再婚。之前这里要求 spouse.IsAlive，
                // 结果寡妇/鳏夫永远被判定为不适合结婚。
                if (spouseAlive)
                {
                    bool isPlayer = FamilyRules.IsPlayerHero(maidenOrSuitor);
                    if (!isPlayer)
                    {
                        // 抢婚：对象已婚也行，但要显式开关（或关掉仅玩家多配偶）。
                        // 族长限制放在 IsCoupleSuitableForMarriage 里按这一对判断，
                        // 因为 NPC↔NPC 的婚姻不会把她搬走，也就不需要拦。
                        if (!cfg.AllowMarryMarriedTarget && cfg.OnlyPlayerPolygamy)
                        {
                            return;
                        }
                    }
                }

                if (!maidenOrSuitor.IsActive || !maidenOrSuitor.IsLord)
                {
                    return;
                }
                if (maidenOrSuitor.IsMinorFactionHero
                    || maidenOrSuitor.IsNotable
                    || maidenOrSuitor.IsTemplate)
                {
                    return;
                }

                var party = maidenOrSuitor.PartyBelongedTo;
                if (party != null && (party.MapEvent != null || party.Army != null))
                {
                    return;
                }

                int minAge = maidenOrSuitor.IsFemale
                    ? cfg.MinMarriageAgeFemale
                    : cfg.MinMarriageAgeMale;

                if (maidenOrSuitor.Age < minAge)
                {
                    return;
                }

                __result = true;
            }
            catch (Exception e)
            {
                Log.Error("[marriage] IsSuitableForMarriage 判定失败", e);
            }
        }

        // ── 婚后归属哪个家族 ────────────────────────────────────────

        private static void ClanAfterMarriagePostfix(
            Hero firstHero, Hero secondHero, ref Clan __result)
        {
            try
            {
                Config cfg = Config.Current;
                if (!cfg.SpouseAlwaysJoinPlayerClan)
                {
                    return;
                }

                // 用这一对里的玩家方的家族，而不是 Clan.PlayerClan。
                // 否则玩家 B 结婚时，配偶会被搬进玩家 A 的家族（服务端单例默认势力）。
                // 没有玩家参与（NPC 通婚）就保持原版归属——不能退回 Clan.PlayerClan，
                // 它在服务端可能是个早就不用的旧家族，会把无关的 NPC 妻子搬进去。
                Hero playerSide = PlayerSideOf(firstHero, secondHero);
                if (playerSide == null || playerSide.Clan == null)
                {
                    return;
                }

                Clan playerClan = playerSide.Clan;
                if (__result == playerClan)
                {
                    return;
                }

                if (ShouldAbsorb(firstHero, secondHero, playerClan)
                    || ShouldAbsorb(secondHero, firstHero, playerClan))
                {
                    __result = playerClan;
                }
            }
            catch (Exception e)
            {
                Log.Error("[marriage] GetClanAfterMarriage 判定失败，保留原版结果", e);
            }
        }

        // ── NPC 每日通婚概率 ───────────────────────────────────────

        private static void NpcChancePostfix(Hero firstHero, Hero secondHero, ref float __result)
        {
            try
            {
                Config cfg = Config.Current;
                if (!cfg.EnableNpcMarriage)
                {
                    return;
                }

                if (firstHero == null || secondHero == null)
                {
                    __result = 0f;
                    return;
                }

                if (!Campaign.Current.Models.MarriageModel.IsCoupleSuitableForMarriage(firstHero, secondHero))
                {
                    __result = 0f;
                    return;
                }

                int minA = firstHero.IsFemale ? cfg.MinMarriageAgeFemale : cfg.MinMarriageAgeMale;
                int minB = secondHero.IsFemale ? cfg.MinMarriageAgeFemale : cfg.MinMarriageAgeMale;

                float chance = cfg.NpcDailyMarriageChance / 100f;
                chance *= 1f + Math.Max(0f, firstHero.Age - minA) / 50f;
                chance *= 1f + Math.Max(0f, secondHero.Age - minB) / 50f;
                chance *= Math.Max(0f, 1f - Math.Abs(firstHero.Age - secondHero.Age) / 50f);

                Clan clanA = firstHero.Clan;
                Clan clanB = secondHero.Clan;
                if (clanA != null && clanB != null && clanA != clanB)
                {
                    if (clanA.Kingdom != clanB.Kingdom)
                    {
                        chance *= 0.5f;
                    }
                    chance *= 0.5f + clanA.GetRelationWithClan(clanB) / 200f;
                }

                __result = Math.Max(0f, Math.Min(1f, chance));
            }
            catch (Exception e)
            {
                Log.Error("[marriage] NpcCoupleMarriageChance 判定失败", e);
            }
        }

        // ── 辅助 ────────────────────────────────────────────────────

        private static bool HasLivingSpouseOtherThan(Hero hero, Hero other)
        {
            Hero spouse = Polygamy.GetSpouseRaw(hero);
            return spouse != null && spouse.IsAlive && !ReferenceEquals(spouse, other);
        }

        private static bool ShouldAbsorb(Hero playerSide, Hero outsider, Clan playerClan)
        {
            if (playerSide == null || outsider == null || playerSide.Clan != playerClan)
            {
                return false;
            }
            if (outsider.Clan == playerClan)
            {
                return false;
            }
            // 不搬运别家族长，否则会留下无主家族
            return outsider.Clan == null || outsider.Clan.Leader != outsider;
        }

        /// <summary>这一对里的玩家方（服务端上可能是第二个玩家，所以不能只看 MainHero）。</summary>
        private static Hero PlayerSideOf(Hero firstHero, Hero secondHero)
        {
            if (FamilyRules.IsPlayerHero(firstHero))
            {
                return firstHero;
            }
            if (FamilyRules.IsPlayerHero(secondHero))
            {
                return secondHero;
            }
            return null;
        }

        /// <summary>已婚的别家族长：玩家把她娶走会让她的家族没有族长。</summary>
        private static bool IsMarriedForeignClanLeader(Hero hero, Clan playerClan)
        {
            if (hero == null || hero.Clan == null || hero.Clan.Leader != hero)
            {
                return false;
            }
            if (playerClan == null || hero.Clan == playerClan)
            {
                return false;
            }
            return Polygamy.GetSpouseRaw(hero) != null;
        }

        private static bool HasOtherCourtship(Hero hero, Hero partner)
        {
            try
            {
                Hero courted = Romance.GetCourtedHeroInOtherClan(hero, partner);
                return courted != null && courted != partner;
            }
            catch
            {
                return false;
            }
        }
    }
}
