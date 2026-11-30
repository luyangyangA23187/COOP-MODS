using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace CoopFamily
{
    /// <summary>
    /// 规则运算：婚姻关系判定、子女计数、生育容量。
    /// 全部是只读计算，服务端与客户端跑同一套，保证判定一致。
    ///
    /// 多玩家要点：专用服务器上 Hero.MainHero 和 Clan.PlayerClan 都只指向"某一个"
    /// 玩家（Clan.PlayerClan 甚至是某个请求期间临时换上的、或者早就不用的旧家族），
    /// 所以凡是"这是不是玩家的"判断，一律走 CoopPlayerBridge 的玩家表，
    /// 不要用 MainHero / PlayerClan 当唯一依据。
    /// </summary>
    internal static class FamilyRules
    {
        // 子女数按游戏日的缓存（见 GetLivingChildCountCached）
        private static readonly object _childCountGate = new object();
        private static readonly Dictionary<Clan, int> _childCountCache = new Dictionary<Clan, int>();
        private static CampaignTime _childCountCacheTime;

        public static bool IsPlayerHero(Hero hero)
        {
            if (hero == null)
            {
                return false;
            }

            // 专用服务器上 MainHero 只指向其中一个玩家，所以优先问 Coop 的玩家表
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

        /// <summary>所有玩家英雄（玩家表优先；Coop 不可用时退回 MainHero）。</summary>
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

        /// <summary>
        /// "正在操作的这个英雄"。客户端上正常就是 Hero.MainHero（Coop 在 LoadingState
        /// 里把 PlayerTroop 换成本地英雄），但这里不做无条件假设：
        /// MainHero 不是玩家英雄时，依次退到主队队长、当前默认势力的族长。
        /// </summary>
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

        /// <summary>
        /// 这个家族是不是"玩家家族"。不能用 Clan.PlayerClan 单点判断——
        /// 服务端上它只等于最后一个被替换进来的玩家（或者干脆是个旧家族），
        /// 第二个玩家的家族会被当成 NPC 家族（子女上限、婚后家族归属都会算错）。
        /// </summary>
        public static bool IsPlayerClan(Clan clan)
        {
            if (clan == null)
            {
                return false;
            }

            List<Hero> heroes;
            if (CoopPlayerBridge.TryGetPlayerHeroes(out heroes) && heroes != null && heroes.Count > 0)
            {
                // 玩家表可用时以它为准：Clan.PlayerClan 在服务端可能是个早就不用的旧家族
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

            // 兜底（单机 / Coop 未加载）
            return PlayerClan == clan;
        }

        public static bool IsPlayerClanHero(Hero hero)
        {
            return hero != null && IsPlayerClan(hero.Clan);
        }

        /// <summary>「主角或主角配偶」——三档怀孕概率的第一档。</summary>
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

        /// <summary>
        /// 同性配对是否允许。`allowSameGenderMarriage` **只对玩家参与的配对生效**：
        /// 玩家可以和同性 NPC 结婚、玩家之间也可以；**普通 NPC 之间永远不允许**，
        /// 免得 AI 世界里冒出一堆同性夫妻。
        ///
        /// 注意"玩家"走 Coop 玩家表（IsPlayerHero），不是 Hero.MainHero——
        /// 专用服务器上 MainHero 只指向其中一个玩家，甚至会指向一个旧英雄。
        /// </summary>
        public static bool AllowsSameGenderPair(Hero first, Hero second)
        {
            Config cfg = Config.Current;
            if (cfg == null || !cfg.AllowSameGenderMarriage)
            {
                return false;
            }
            return IsPlayerHero(first) || IsPlayerHero(second);
        }

        /// <summary>该对夫妻是否至少有一方属于玩家（用于决定关系门槛是否生效）。</summary>
        public static bool InvolvesPlayer(Hero first, Hero second)
        {
            return IsPlayerOrSpouse(first) || IsPlayerOrSpouse(second)
                || IsPlayerClanHero(first) || IsPlayerClanHero(second);
        }

        /// <summary>关系门槛是否作用于这一对。</summary>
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

        // ── 子女上限 ────────────────────────────────────────────────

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

        /// <summary>
        /// 家族里在世的「血缘子女」数量（含成年子女；婚入的配偶不计）。
        ///
        /// 注意：不能用 clan.Heroes —— 1.4.8 里它只装「领主/成员」，
        /// 实测 1833 个英雄中有 248 个未成年子女，clan.Heroes 一个都没包含，
        /// 只能遍历全部在世英雄按 Clan 比对。
        /// </summary>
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

        /// <summary>家族内正在怀孕的女性预留的出生名额。</summary>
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
                    // 孩子将来落到哪个家族，就占用哪个家族的名额
                    // （childJoinsMotherClan=false 时是父亲的家族，之前写死按母亲算）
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

        /// <summary>
        /// 生育判定用的子女数（按"游戏日"缓存）。
        /// 每天会给每个有配偶的女性英雄查一次容量，每次都要扫全部英雄；
        /// 不缓存的话每天上百万次遍历，日切时会明显卡一下。
        /// </summary>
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
            Clan clan = GetChildClan(mother, father);
            if (clan == null)
            {
                return true;
            }

            int limit = GetChildLimit(clan);
            if (limit <= 0)
            {
                // 0 = 关闭生育
                return false;
            }

            int remaining = limit - GetLivingChildCountCached(clan) - GetReservedBirthSlots(clan);
            return remaining >= MaxBirthSlotsPerPregnancy();
        }

        // ── 纯逻辑规则（只吃值参，不碰 TaleWorlds 对象）───────────────
        // 这三条 + CheckTargetSpouse/CheckSlot 是「服务端命令判定」的骨架：
        // 抽成纯函数才能被 tools\selftest-coopfamily-client.ps1 反射跑到，
        // 否则同性/近亲/上限这些规则只能靠真人开游戏试。

        /// <summary>
        /// 同性配对。null = 通过。
        /// 和 AllowsSameGenderPair 同一语义：配置开着**且**这一对里有玩家才放行
        /// （否则 AI 世界会自己冒出同性夫妻）。
        /// </summary>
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

        /// <summary>近亲。null = 通过。</summary>
        public static string CheckRelated(bool related, bool allowRelated)
        {
            if (!related || allowRelated)
            {
                return null;
            }
            return "你们是近亲，本服务器不允许近亲结婚（配置 allowRelatedMarriage）。";
        }

        /// <summary>子女上限。null = 通过；limit &lt;= 0 表示本服务器关闭生育。</summary>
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

        /// <summary>对方是否已经有配偶、那个人是不是另一个玩家。null = 通过。</summary>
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

        /// <summary>槽位：已经有正妻时只能纳妾（1 = 正妻，2 = 妾室）。null = 通过。</summary>
        public static string CheckSlot(int slot, bool hasLivingPrimary, string primaryName)
        {
            if (!hasLivingPrimary || slot != 1)
            {
                return null;
            }
            return "你已有正妻" + (string.IsNullOrEmpty(primaryName) ? "" : "（" + primaryName + "）")
                + "，只能纳为妾室。";
        }

        /// <summary>
        /// 服务端权威判定：能不能把 target 娶/抢为妻妾。
        /// 返回 null = 通过；非 null = 玩家能看懂的中文原因（直接进回执）。
        /// asConcubine：这次落地后 target 是妾室（true）还是正妻（false）。
        /// </summary>
        public static string EvaluateMarriageRequest(
            Hero actor, Hero target, int slot, bool seize, out bool asConcubine)
        {
            asConcubine = false;
            Config cfg = Config.Current;
            if (cfg == null)
            {
                return "服务器配置还没加载，请稍后再试。";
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

            // 玩家↔玩家的婚事在 Coop 里另外一套规则（PlayerMarriageModelPatches 硬否同性/近亲），
            // 而且两条玩家谱系谁迁就谁没有权威答案：这里直接拒掉，让玩家之间各自找 NPC。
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
