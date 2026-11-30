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
    }
}
