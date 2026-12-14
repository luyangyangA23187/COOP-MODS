using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace CoopFamily
{
    /// <summary>专用服务器的 Hero.MainHero 和 Clan.PlayerClan 只代表某一个玩家或旧家族；玩家判断必须走 CoopPlayerBridge 玩家表。</summary>
    internal static class FamilyRules
    {
        private static readonly object _childCountGate = new object();
        private static readonly Dictionary<Clan, int> _childCountCache = new Dictionary<Clan, int>();
        private static CampaignTime _childCountCacheTime;

        public static bool IsPlayerHero(Hero hero)
        {
            if (hero == null)
            {
                return false;
            }

            bool coopSays;
            if (CoopPlayerBridge.TryIsPlayerHero(hero, out coopSays))
            {
                return coopSays;
            }

            return hero.IsHumanPlayerCharacter || hero == SafeMainHero;
        }

        /// <summary>Hero.MainHero 的 getter 在 PlayerTroop 为空时会 NRE，这里兜一层。</summary>
        public static Hero SafeMainHero
        {
            get
            {
                try
                {
                    return Hero.MainHero;
                }
                catch
                {
                    return null;
                }
            }
        }

        public static List<Hero> PlayerHeroes()
        {
            List<Hero> heroes;
            if (CoopPlayerBridge.TryGetPlayerHeroes(out heroes) && heroes != null && heroes.Count > 0)
            {
                return heroes;
            }

            List<Hero> fallback = new List<Hero>();
            Hero main = SafeMainHero;
            if (main != null)
            {
                fallback.Add(main);
            }
            return fallback;
        }

        /// <summary>Coop 在 LoadingState 才将 PlayerTroop 换成本地英雄；MainHero 非玩家时需回退主队队长/默认势力族长。</summary>
        public static Hero LocalPlayerHero()
        {
            Hero main = SafeMainHero;
            if (main != null && IsPlayerHero(main))
            {
                return main;
            }

            try
            {
                MobileParty party = MobileParty.MainParty;
                if (party != null && party.LeaderHero != null && IsPlayerHero(party.LeaderHero))
                {
                    return party.LeaderHero;
                }
            }
            catch
            {
                // ignore
            }

            try
            {
                Clan clan = PlayerClan;
                if (clan != null && clan.Leader != null && IsPlayerHero(clan.Leader))
                {
                    return clan.Leader;
                }
            }
            catch
            {
                // ignore
            }

            return main;
        }

        public static Clan PlayerClan
        {
            get
            {
                try
                {
                    return Clan.PlayerClan;
                }
                catch
                {
                    return null;
                }
            }
        }

        public static bool IsPlayerClan(Clan clan)
        {
            if (clan == null)
            {
                return false;
            }

            List<Hero> heroes;
            if (CoopPlayerBridge.TryGetPlayerHeroes(out heroes) && heroes != null && heroes.Count > 0)
            {
                for (int i = 0; i < heroes.Count; i++)
                {
                    Hero hero = heroes[i];
                    if (hero != null && hero.Clan == clan)
                    {
                        return true;
                    }
                }
                return false;
            }

            return PlayerClan == clan;
        }

        public static bool IsPlayerClanHero(Hero hero)
        {
            return hero != null && IsPlayerClan(hero.Clan);
        }

        public static bool IsPlayerOrSpouse(Hero hero)
        {
            if (hero == null)
            {
                return false;
            }
            if (IsPlayerHero(hero))
            {
                return true;
            }
            Hero spouse = hero.Spouse;
            return spouse != null && IsPlayerHero(spouse);
        }

        public static bool AllowsSameGenderPair(Hero first, Hero second)
        {
            Config cfg = Config.Current;
            if (cfg == null || !cfg.AllowSameGenderMarriage)
            {
                return false;
            }
            return IsPlayerHero(first) || IsPlayerHero(second);
        }

        public static bool InvolvesPlayer(Hero first, Hero second)
        {
            return IsPlayerOrSpouse(first) || IsPlayerOrSpouse(second)
                || IsPlayerClanHero(first) || IsPlayerClanHero(second);
        }

        public static bool RelationGateApplies(Hero first, Hero second)
        {
            Config cfg = Config.Current;
            if (!cfg.ShouldApplyRelationGate)
            {
                return false;
            }
            if (cfg.ApplyRelationGateToNpc)
            {
                return true;
            }
            return InvolvesPlayer(first, second);
        }

        /// <summary>与官方 DefaultMarriageModel.AreHeroesRelated(..., 3) 等价的祖先比较。</summary>
        public static bool AreRelated(Hero first, Hero second, int ancestorDepth)
        {
            return RelatedAux2(first, second, ancestorDepth, ancestorDepth);
        }

        private static bool RelatedAux1(Hero first, Hero second, int depth)
        {
            if (first == second)
            {
                return true;
            }
            if (depth <= 0)
            {
                return false;
            }
            if (second.Mother != null && RelatedAux1(first, second.Mother, depth - 1))
            {
                return true;
            }
            return second.Father != null && RelatedAux1(first, second.Father, depth - 1);
        }

        private static bool RelatedAux2(Hero first, Hero second, int depth, int secondDepth)
        {
            if (RelatedAux1(first, second, secondDepth))
            {
                return true;
            }
            if (depth <= 0)
            {
                return false;
            }
            if (first.Mother != null && RelatedAux2(first.Mother, second, depth - 1, secondDepth))
            {
                return true;
            }
            return first.Father != null && RelatedAux2(first.Father, second, depth - 1, secondDepth);
        }

        public static Clan GetChildClan(Hero mother, Hero father)
        {
            if (Config.Current.ChildJoinsMotherClan)
            {
                if (mother != null && mother.Clan != null)
                {
                    return mother.Clan;
                }
            }
            if (father != null && father.Clan != null)
            {
                return father.Clan;
            }
            return mother != null ? mother.Clan : null;
        }

        /// <summary>不能用 `clan.Heroes`：1.4.8 里它只装「领主/成员」、不含未成年子女，只能遍历全部在世英雄按 Clan 比对（含成年子女，婚入的配偶不计）。</summary>
        public static int GetLivingChildCount(Clan clan)
        {
            if (clan == null)
            {
                return 0;
            }

            int count = 0;
            try
            {
                foreach (Hero hero in Hero.AllAliveHeroes)
                {
                    if (hero == null || !hero.IsAlive || hero.Clan != clan)
                    {
                        continue;
                    }
                    if (hero.IsChild)
                    {
                        count++;
                        continue;
                    }
                    Hero mother = hero.Mother;
                    Hero father = hero.Father;
                    if ((mother != null && mother.Clan == clan) || (father != null && father.Clan == clan))
                    {
                        count++;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("GetLivingChildCount failed", e);
            }
            return count;
        }

        public static int MaxBirthSlotsPerPregnancy()
        {
            try
            {
                if (Campaign.Current != null && Campaign.Current.Models != null)
                {
                    return Campaign.Current.Models.PregnancyModel.DeliveringTwinsProbability > 0f ? 2 : 1;
                }
            }
            catch
            {
                // ignore
            }
            return 1;
        }

        public static int GetReservedBirthSlots(Clan clan)
        {
            if (clan == null)
            {
                return 0;
            }

            int pregnant = 0;
            try
            {
                foreach (Hero hero in Hero.AllAliveHeroes)
                {
                    if (hero == null || !hero.IsAlive || !hero.IsPregnant)
                    {
                        continue;
                    }
                    if (GetChildClan(hero, hero.Spouse) == clan)
                    {
                        pregnant++;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("GetReservedBirthSlots failed", e);
            }
            return pregnant * MaxBirthSlotsPerPregnancy();
        }

        public static int GetChildLimit(Clan clan)
        {
            Config cfg = Config.Current;
            return IsPlayerClan(clan) ? cfg.PlayerMaxChildren : cfg.LordMaxChildren;
        }

        /// <summary>单人子女上限；0 = 关闭，只按家族上限算。</summary>
        public static int GetPerHeroChildLimit()
        {
            Config cfg = Config.Current;
            return cfg == null ? 0 : cfg.PerHeroChildLimit;
        }

        /// <summary>这个英雄自己的孩子数（活着的）；父母各自持有全部子女，一夫多妻下也准确。</summary>
        public static int GetLivingChildCountOfHero(Hero hero)
        {
            if (hero == null || hero.Children == null)
            {
                return 0;
            }

            int count = 0;
            try
            {
                foreach (Hero child in hero.Children)
                {
                    if (child != null && child.IsAlive)
                    {
                        count++;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("GetLivingChildCountOfHero failed", e);
            }
            return count;
        }

        /// <summary>容量扫描全部英雄；必须按游戏日缓存，避免日切集中遍历。</summary>
        public static int GetLivingChildCountCached(Clan clan)
        {
            if (clan == null)
            {
                return 0;
            }

            try
            {
                CampaignTime now = CampaignTime.Now;
                lock (_childCountGate)
                {
                    if (!_childCountCacheTime.Equals(now))
                    {
                        _childCountCache.Clear();
                        _childCountCacheTime = now;
                    }

                    int cached;
                    if (_childCountCache.TryGetValue(clan, out cached))
                    {
                        return cached;
                    }

                    int count = GetLivingChildCount(clan);
                    _childCountCache[clan] = count;
                    return count;
                }
            }
            catch
            {
                return GetLivingChildCount(clan);
            }
        }

        public static bool HasCapacityForPregnancy(Hero mother, Hero father)
        {
            int perHeroLimit = GetPerHeroChildLimit();
            if (CheckPerHeroChildLimit(GetLivingChildCountOfHero(mother), GetLivingChildCountOfHero(father), perHeroLimit) != null)
            {
                return false;
            }

            Clan clan = GetChildClan(mother, father);
            if (clan == null)
            {
                return true;
            }

            int limit = GetChildLimit(clan);
            if (limit <= 0)
            {
                return false;
            }

            int remaining = limit - GetLivingChildCountCached(clan) - GetReservedBirthSlots(clan);
            return remaining >= MaxBirthSlotsPerPregnancy();
        }

        // selftest-coopfamily-client.ps1 通过反射调用这些纯函数。

        public static string CheckSameGender(bool sameGender, bool allowSameGender, bool involvesPlayer)
        {
            if (!sameGender)
            {
                return null;
            }
            if (allowSameGender && involvesPlayer)
            {
                return null;
            }
            if (allowSameGender)
            {
                return "同性婚姻只对玩家参与的配对开放（这一对里没有玩家）。";
            }
            return "同性婚姻在本服务器未开启（配置 allowSameGenderMarriage）。";
        }

        public static string CheckRelated(bool related, bool allowRelated)
        {
            if (!related || allowRelated)
            {
                return null;
            }
            return "你们是近亲，本服务器不允许近亲结婚（配置 allowRelatedMarriage）。";
        }

        public static string CheckChildLimit(int livingChildren, int limit)
        {
            if (limit <= 0)
            {
                return "本服务器关闭了生育（子女上限 0），不再添人口。";
            }
            if (livingChildren < limit)
            {
                return null;
            }
            return "子女已达上限（" + livingChildren + "/" + limit + "），不能再添人口。";
        }

        /// <summary>单人上限：一夫多妻时父母各自的孩子数分开算，任一方到量就不再怀。</summary>
        public static string CheckPerHeroChildLimit(int motherChildren, int fatherChildren, int limit)
        {
            if (limit <= 0)
            {
                return null;
            }
            if (motherChildren >= limit)
            {
                return "这位母亲自己已有 " + motherChildren + " 个孩子（单人上限 " + limit + "），不再生育。";
            }
            if (fatherChildren >= limit)
            {
                return "这位父亲自己已有 " + fatherChildren + " 个孩子（单人上限 " + limit + "），不再生育。";
            }
            return null;
        }

        public static string CheckTargetSpouse(
            bool targetMarried, bool targetSpouseIsPlayer, bool allowMarryMarriedTarget, bool seize)
        {
            if (!targetMarried)
            {
                return null;
            }
            if (targetSpouseIsPlayer)
            {
                return "对方已经和另一名玩家成婚，不能再娶。";
            }
            if (!allowMarryMarriedTarget)
            {
                return "对方已有配偶，本服务器不允许抢婚（配置 allowMarryMarriedTarget）。";
            }
            if (!seize)
            {
                return "对方已有配偶：这是抢婚，请从「抢婚」入口发起。";
            }
            return null;
        }

        public static string CheckSlot(int slot, bool hasLivingPrimary, string primaryName)
        {
            if (!hasLivingPrimary || slot != 1)
            {
                return null;
            }
            return "你已有正妻" + (string.IsNullOrEmpty(primaryName) ? "" : "（" + primaryName + "）")
                + "，只能纳为妾室。";
        }

        internal static bool AreAlreadyMarried(Hero first, Hero second)
        {
            if (first == null || second == null)
            {
                return false;
            }
            return ReferenceEquals(Polygamy.GetSpouseRaw(first), second)
                || ReferenceEquals(Polygamy.GetSpouseRaw(second), first);
        }

        /// <summary>服务端权威判定；非 null 原因直接进客户端回执。</summary>
        public static string EvaluateMarriageRequest(
            Hero actor, Hero target, int slot, bool seize, out bool asConcubine)
        {
            asConcubine = false;
            Config cfg = Config.Current;
            if (cfg == null)
            {
                return "服务器配置还没加载，请稍后再试。";
            }
            if (!cfg.EnableDirectProposal)
            {
                return "本服务器未开启直接求婚。";
            }
            if (actor == null)
            {
                return "找不到发起人。";
            }
            if (target == null)
            {
                return "找不到对方。";
            }
            if (ReferenceEquals(actor, target))
            {
                return "不能和自己成婚。";
            }
            if (AreAlreadyMarried(actor, target))
            {
                return "你们已经成婚，不能重复举行婚礼。";
            }
            if (!actor.IsAlive)
            {
                return "你已经不在人世了。";
            }
            if (!target.IsAlive)
            {
                return "对方已经不在人世了。";
            }
            if (!IsPlayerHero(actor))
            {
                return "只有玩家本人可以求婚。";
            }
            if (actor.IsPrisoner)
            {
                return "你正在被关押，谈不了婚事。";
            }
            if (target.IsPrisoner)
            {
                return "对方正在被关押，谈不了婚事。";
            }
            if (actor.Clan == null)
            {
                return "你还没有家族，谈不了婚事。";
            }
            if (target.Clan != null && target.Clan == actor.Clan)
            {
                return "同一个家族的人不能成婚。";
            }
            if (FactionManager.IsAtWarAgainstFaction(actor.MapFaction, target.MapFaction))
            {
                return "双方势力正在交战，谈不了婚事。";
            }

            int minAgeTarget = target.IsFemale ? cfg.MinMarriageAgeFemale : cfg.MinMarriageAgeMale;
            if (target.Age < minAgeTarget)
            {
                return "对方还没到可以成婚的年龄（" + minAgeTarget + " 岁）。";
            }
            int minAgeActor = actor.IsFemale ? cfg.MinMarriageAgeFemale : cfg.MinMarriageAgeMale;
            if (actor.Age < minAgeActor)
            {
                return "你还没到可以成婚的年龄（" + minAgeActor + " 岁）。";
            }

            string reason = CheckSameGender(
                actor.IsFemale == target.IsFemale, cfg.AllowSameGenderMarriage, true);
            if (reason != null)
            {
                return reason;
            }
            reason = CheckRelated(AreRelated(actor, target, 3), cfg.AllowRelatedMarriage);
            if (reason != null)
            {
                return reason;
            }

            // Coop 对玩家↔玩家另有一套规则（PlayerMarriageModelPatches 硬否同性/近亲），且两条玩家谱系谁迁就谁没有权威答案，直接拒掉。
            if (IsPlayerHero(target))
            {
                return "对方是另一名玩家，不能这样成婚。";
            }

            Hero targetSpouse = Polygamy.GetSpouseRaw(target);
            bool targetMarried = targetSpouse != null && targetSpouse.IsAlive && targetSpouse != actor;
            reason = CheckTargetSpouse(
                targetMarried, targetMarried && IsPlayerHero(targetSpouse), cfg.AllowMarryMarriedTarget, seize);
            if (reason != null)
            {
                return reason;
            }

            Hero primary = Polygamy.GetSpouseRaw(actor);
            bool hasPrimary = primary != null && primary.IsAlive && primary != target;
            if (hasPrimary && !cfg.AllowMultipleSpouses)
            {
                return "本服务器只允许一夫一妻：你已经有配偶（" + Polygamy.NameOf(primary) + "）。";
            }
            reason = CheckSlot(slot, hasPrimary, hasPrimary ? Polygamy.NameOf(primary) : null);
            if (reason != null)
            {
                return reason;
            }
            asConcubine = hasPrimary;

            if (cfg.ShouldApplyRelationGate)
            {
                int relation = actor.GetRelation(target);
                if (relation < cfg.MinRelationForMarriage)
                {
                    return "好感度不足：当前 " + relation + "，需要 " + cfg.MinRelationForMarriage + "。";
                }
            }

            Clan clan = actor.Clan;
            if (clan != null)
            {
                reason = CheckChildLimit(GetLivingChildCountCached(clan), GetChildLimit(clan));
                if (reason != null)
                {
                    return reason;
                }
            }

            return null;
        }
    }
}
