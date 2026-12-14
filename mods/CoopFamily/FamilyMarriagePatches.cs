using System;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;

namespace CoopFamily
{
    /// <summary>必须补丁原版 DefaultMarriageModel，替换模型会绕过 Coop PlayerMarriageModelPatches；prefix 返回 false 时 postfix 仍执行，双玩家配对必须保留 Coop 的 __result。</summary>
    internal static class FamilyMarriagePatches
    {
        private const string HarmonyId = "CoopFamily.marriageModel";

        private static bool _installed;
        private static HarmonyHandle _harmony;

        [ThreadStatic] private static Hero _forcedFirst;
        [ThreadStatic] private static Hero _forcedSecond;

        public static bool Installed
        {
            get { return _installed; }
        }

        /// <summary>服务端命令专用；必须 try/finally 关闭。</summary>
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

        private static void CouplePostfix(
            DefaultMarriageModel __instance, Hero firstHero, Hero secondHero, ref bool __result)
        {
            // Coop prefix 跳过原版后 postfix 仍执行，这里可覆盖其 false。
            if (IsForcedPair(firstHero, secondHero))
            {
                Log.Info("[marriage] 强制配对放行: " + Polygamy.NameOf(firstHero) + " <-> " + Polygamy.NameOf(secondHero));
                __result = true;
                return;
            }

            // Coop 在 prefix 里自己写 __result 并跳过原版，我们的 postfix 照样会被调用，必须原样放行。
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

            if (FamilyRules.IsPlayerHero(firstHero) && FamilyRules.IsPlayerHero(secondHero)
                && (HasLivingSpouseOtherThan(firstHero, secondHero)
                    || HasLivingSpouseOtherThan(secondHero, firstHero)))
            {
                return false;
            }

            if (firstHero.Clan != null && secondHero.Clan != null
                && firstHero.Clan.Leader == firstHero && secondHero.Clan.Leader == secondHero)
            {
                return false;
            }

            if (firstHero.IsFemale == secondHero.IsFemale
                && !FamilyRules.AllowsSameGenderPair(firstHero, secondHero))
            {
                return false;
            }

            if (!cfg.AllowRelatedMarriage && FamilyRules.AreRelated(firstHero, secondHero, 3))
            {
                return false;
            }

            if (!firstHero.CanMarry() || !secondHero.CanMarry())
            {
                return false;
            }

            bool firstIsPlayer = FamilyRules.IsPlayerHero(firstHero);
            bool secondIsPlayer = FamilyRules.IsPlayerHero(secondHero);
            bool firstMarried = HasLivingSpouseOtherThan(firstHero, secondHero);
            bool secondMarried = HasLivingSpouseOtherThan(secondHero, firstHero);
            bool npcMonogamy = cfg.OnlyPlayerPolygamy && !firstIsPlayer && !secondIsPlayer;

            // 抢婚/多配偶时允许多段恋爱关系，否则已婚角色的旧恋情会直接卡死。
            // 若 OnlyPlayerPolygamy=true，NPC 之间仍走一夫一妻，不能多婚或互抢。
            if ((!cfg.AllowMultipleSpouses || npcMonogamy)
                && (HasOtherCourtship(firstHero, secondHero) || HasOtherCourtship(secondHero, firstHero)))
            {
                return false;
            }

            if (cfg.AllowMultipleSpouses)
            {
                if (npcMonogamy && (firstMarried || secondMarried))
                {
                    return false;
                }

                if (firstIsPlayer != secondIsPlayer)
                {
                    bool npcMarried = firstIsPlayer ? secondMarried : firstMarried;
                    if (npcMarried && !cfg.AllowMarryMarriedTarget)
                    {
                        return false;
                    }
                }
            }

            // 把已婚的别家族长卷进来会留下无主家族，只有玩家方参与时才需要拦。
            // 玩家家族必须从这一对里推出来：服务端上 `Clan.PlayerClan` 只等于某一个玩家（或一个旧家族），用它判断会误伤第二个玩家和 NPC↔NPC 的婚姻。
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

                // 配偶已死但指针未清（跨存档/Coop 同步都可能出现）按丧偶处理，允许再婚。
                if (spouseAlive)
                {
                    bool isPlayer = FamilyRules.IsPlayerHero(maidenOrSuitor);
                    if (!isPlayer)
                    {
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
            return outsider.Clan == null || outsider.Clan.Leader != outsider;
        }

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
