using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;

namespace CoopFamily
{
    /// <summary>
    /// 婚姻模型。继承官方 DefaultMarriageModel，只覆盖需要改的方法——
    /// 用「替换模型实例」而不是 Harmony 补丁：这台专用服务器的 .NET 6 运行时
    /// 上 MonoMod 的 DMDEmit 后端不可用（ILGenerator.MarkSequencePoint 缺失），
    /// 任何 Harmony 补丁都会失败；而模型替换是 XpMultiplier 已经验证可行的路径。
    ///
    /// 代价：Coop 自己挂在 DefaultMarriageModel 上的补丁（PlayerMarriageModelPatches）
    /// 对本实例不再生效，所以玩家↔玩家的同性/近亲判定需要在这里重新实现。
    /// </summary>
    public class FamilyMarriageModel : DefaultMarriageModel
    {
        public override int MinimumMarriageAgeMale
        {
            get { return Config.Current.MinMarriageAgeMale; }
        }

        public override int MinimumMarriageAgeFemale
        {
            get { return Config.Current.MinMarriageAgeFemale; }
        }

        public override bool IsCoupleSuitableForMarriage(Hero firstHero, Hero secondHero)
        {
            try
            {
                if (firstHero == null || secondHero == null || firstHero == secondHero)
                {
                    return false;
                }

                Config cfg = Config.Current;

                if (!IsClanSuitableForMarriage(firstHero.Clan)
                    || !IsClanSuitableForMarriage(secondHero.Clan))
                {
                    return false;
                }

                // 两个族长不能互娶（官方规则）
                if (firstHero.Clan != null && secondHero.Clan != null
                    && firstHero.Clan.Leader == firstHero && secondHero.Clan.Leader == secondHero)
                {
                    return false;
                }

                if (!cfg.AllowSameGenderMarriage && firstHero.IsFemale == secondHero.IsFemale)
                {
                    return false;
                }

                if (!cfg.AllowRelatedMarriage && FamilyRules.AreRelated(firstHero, secondHero, 3))
                {
                    return false;
                }

                // 好感度不再是"能不能结婚"的门槛：
                // 它只决定对话里那个"直接求婚"选项是否出现（见 DirectProposal）。
                if (!firstHero.CanMarry() || !secondHero.CanMarry())
                {
                    return false;
                }

                // 抢婚/多配偶时允许"同时和多人有恋爱关系"，否则已婚角色的旧恋情会直接卡死
                if (!cfg.AllowMultipleSpouses
                    && (HasOtherCourtship(firstHero, secondHero) || HasOtherCourtship(secondHero, firstHero)))
                {
                    return false;
                }

                // 把"已婚的别家族长"卷进来会留下无主家族——只有玩家方参与时才需要拦。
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

                // （好感度门槛已移除：不再阻断婚姻，只用来控制"直接求婚"对话是否出现）

                if (cfg.EnableNpcAgeDifferenceLimit
                    && !FamilyRules.IsPlayerHero(firstHero)
                    && !FamilyRules.IsPlayerHero(secondHero)
                    && Math.Abs(firstHero.Age - secondHero.Age) > cfg.NpcMaxAgeDifference)
                {
                    return false;
                }

                return true;
            }
            catch (Exception e)
            {
                Log.Error("IsCoupleSuitableForMarriage failed, falling back to vanilla", e);
                return base.IsCoupleSuitableForMarriage(firstHero, secondHero);
            }
        }

        public override bool IsSuitableForMarriage(Hero maidenOrSuitor)
        {
            try
            {
                if (base.IsSuitableForMarriage(maidenOrSuitor))
                {
                    return true;
                }

                Config cfg = Config.Current;
                if (!cfg.AllowMultipleSpouses || maidenOrSuitor == null)
                {
                    return false;
                }

                Hero spouse = maidenOrSuitor.Spouse;
                bool spouseAlive = spouse != null && spouse.IsAlive;

                // 配偶已经死了但指针还没清（跨存档/Coop 同步都可能出现）：
                // 按"丧偶"处理，允许再婚。之前这里要求 spouse.IsAlive，
                // 结果寡妇/鳏夫永远被判定为"不适合结婚"。
                if (spouseAlive)
                {
                    bool isPlayer = FamilyRules.IsPlayerHero(maidenOrSuitor);
                    if (!isPlayer)
                    {
                        // 抢婚：对象已婚也行，但要显式开关（或关掉"仅玩家多配偶"）。
                        // 族长限制放在 IsCoupleSuitableForMarriage 里按"这一对"判断，
                        // 因为 NPC↔NPC 的婚姻不会把她搬走，也就不需要拦。
                        if (!cfg.AllowMarryMarriedTarget && cfg.OnlyPlayerPolygamy)
                        {
                            return false;
                        }
                    }
                }

                if (!maidenOrSuitor.IsActive || !maidenOrSuitor.IsLord)
                {
                    return false;
                }
                if (maidenOrSuitor.IsMinorFactionHero
                    || maidenOrSuitor.IsNotable
                    || maidenOrSuitor.IsTemplate)
                {
                    return false;
                }

                var party = maidenOrSuitor.PartyBelongedTo;
                if (party != null && (party.MapEvent != null || party.Army != null))
                {
                    return false;
                }

                int minAge = maidenOrSuitor.IsFemale
                    ? MinimumMarriageAgeFemale
                    : MinimumMarriageAgeMale;

                return maidenOrSuitor.Age >= minAge;
            }
            catch (Exception e)
            {
                Log.Error("IsSuitableForMarriage failed", e);
                return false;
            }
        }

        public override Clan GetClanAfterMarriage(Hero firstHero, Hero secondHero)
        {
            try
            {
                Clan original = base.GetClanAfterMarriage(firstHero, secondHero);

                if (!Config.Current.SpouseAlwaysJoinPlayerClan)
                {
                    return original;
                }

                // 同样：用"这一对里的玩家方"的家族，而不是 Clan.PlayerClan。
                // 否则玩家 B 结婚时，配偶会被搬进玩家 A 的家族（服务端单例默认势力）。
                Clan playerClan = PlayerSideClan(firstHero, secondHero);
                if (playerClan == null || original == playerClan)
                {
                    return original;
                }

                if (ShouldAbsorb(firstHero, secondHero, playerClan)
                    || ShouldAbsorb(secondHero, firstHero, playerClan))
                {
                    return playerClan;
                }

                return original;
            }
            catch (Exception e)
            {
                Log.Error("GetClanAfterMarriage failed", e);
                return base.GetClanAfterMarriage(firstHero, secondHero);
            }
        }

        public override float NpcCoupleMarriageChance(Hero firstHero, Hero secondHero)
        {
            try
            {
                Config cfg = Config.Current;
                if (!cfg.EnableNpcMarriage)
                {
                    return base.NpcCoupleMarriageChance(firstHero, secondHero);
                }

                if (firstHero == null || secondHero == null)
                {
                    return 0f;
                }

                if (!IsCoupleSuitableForMarriage(firstHero, secondHero))
                {
                    return 0f;
                }

                int minA = firstHero.IsFemale ? MinimumMarriageAgeFemale : MinimumMarriageAgeMale;
                int minB = secondHero.IsFemale ? MinimumMarriageAgeFemale : MinimumMarriageAgeMale;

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

                return Math.Max(0f, Math.Min(1f, chance));
            }
            catch (Exception e)
            {
                Log.Error("NpcCoupleMarriageChance failed", e);
                return 0f;
            }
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

        /// <summary>这一对里的玩家方所属家族；没有玩家参与时退回 Clan.PlayerClan（单机语义）。</summary>
        private static Clan PlayerSideClan(Hero firstHero, Hero secondHero)
        {
            Hero side = PlayerSideOf(firstHero, secondHero);
            Clan clan = side == null ? null : side.Clan;
            return clan ?? FamilyRules.PlayerClan;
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
            return hero.Spouse != null;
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
