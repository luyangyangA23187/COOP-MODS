using CoopBridge;
using System;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.Core;

namespace MultipleFix
{
    /// <summary>Coop 客户端 ClearPerksForSkill 被 prefix return false，本地 Hero.ClearPerks 是空操作，必须服务端执行。
    /// _heroSkills / _characterAttributes / _heroPerks / _newFocuses / Unspent*Points / _skillXps 属于 Coop AutoSync，服务端修改会广播，客户端不得自行写。</summary>
    internal static class PerkResetServer
    {
        private static bool _installed;

        public static void Install()
        {
            if (_installed || !Env.IsServer)
            {
                return;
            }
            _installed = true;

            SyncKernel.On(SyncCommands.PerkReset, Handle);
            Log.Info("[perkreset] 已注册同步命令 " + SyncCommands.PerkReset);
        }

        private static void Handle(SyncRequest request)
        {
            if (request == null)
            {
                return;
            }

            SyncReader body = request.Body;
            string heroId = body == null ? null : body.Str();
            if (body == null || body.Malformed || string.IsNullOrEmpty(heroId))
            {
                Log.Warn("[sync] " + SyncCommands.PerkReset + " 请求体不完整，拒绝 req=" + request.RequestId);
                request.Reply(false, "洗点请求不完整");
                return;
            }

            string playerHeroId = SyncKernel.ResolveHeroId(request.Peer);
            if (string.IsNullOrEmpty(playerHeroId))
            {
                Log.Warn("[sync] " + SyncCommands.PerkReset + " 认不出请求者（peer→hero 解析失败），拒绝 req="
                    + request.RequestId + " target=" + heroId);
                request.Reply(false, "服务端认不出你是谁（会话还没就绪），这次没有洗点。");
                return;
            }

            Hero target = HeroLookup.Find(heroId);
            if (target == null)
            {
                Log.Warn("[sync] " + SyncCommands.PerkReset + " 服务端找不到目标，拒绝 req="
                    + request.RequestId + " target=" + heroId);
                request.Reply(false, "服务端找不到那个英雄（可能刚离队，或者已经不在这局里）。");
                return;
            }

            Hero player = HeroLookup.Find(playerHeroId);
            bool sameClan = target != null && player != null
                && player.Clan != null && ReferenceEquals(player.Clan, target.Clan);
            bool isClanLeader = player != null && player.Clan != null
                && ReferenceEquals(player.Clan.Leader, player);
            bool sameParty = player != null && target != null
                && player.PartyBelongedTo != null
                && ReferenceEquals(player.PartyBelongedTo, target.PartyBelongedTo);
            bool otherPlayerHero = !string.Equals(playerHeroId, heroId, StringComparison.Ordinal)
                && target != null && PlayerProbe.IsPlayer(target);
            bool targetInOtherPlayerParty = !sameParty && target.PartyBelongedTo != null
                && PlayerProbe.Of(target.PartyBelongedTo) == PlayerKind.Player;

            if (!PerkResetRules.CanReset(playerHeroId, heroId, sameClan, isClanLeader, sameParty,
                otherPlayerHero, targetInOtherPlayerParty))
            {
                Log.Warn("[sync] " + SyncCommands.PerkReset + " 归属校验不过：请求者=" + playerHeroId
                    + " 目标=" + heroId + " 同家族=" + sameClan + " 族长=" + isClanLeader
                    + " 同部队=" + sameParty + " 他人的主角=" + otherPlayerHero
                    + " 目标在其他玩家部队=" + targetInOtherPlayerParty);
                request.Reply(false, otherPlayerHero
                    ? "那是别的玩家的主角，让他自己洗。"
                    : (targetInOtherPlayerParty
                        ? "那个英雄在其他玩家的部队里，不能洗点。"
                        : "只能给自己、同部队的队友或自家成员洗点。"));
                return;
            }

            if (target != null && target.IsDead)
            {
                request.Reply(false, "这个人已经不在了");
                return;
            }

            string reason = Apply(heroId);
            if (!string.IsNullOrEmpty(reason))
            {
                request.Reply(false, reason);
                return;
            }

            request.Reply(true);
        }

        public static string Apply(string heroId)
        {
            Hero hero = HeroLookup.Find(heroId);
            if (hero == null)
            {
                return "服务端找不到这个英雄";
            }
            if (hero.IsDead)
            {
                return "这个人已经不在了";
            }

            if (!HasAnythingToReset(hero))
            {
                return "这个英雄还是初始状态，没什么可洗的。";
            }

            HeroDeveloper developer = hero.HeroDeveloper;
            if (developer == null)
            {
                return "这个角色的成长数据还没就绪，这次没有洗点。";
            }

            int perks = CountSelectedPerks(hero);
            int refundedAttributes;
            int refundedFocuses;
            int clearedSkills;
            try
            {
                // 在任何写入之前算好目标点数；模型没就绪时直接失败，避免清了一半才报错。
                int expectedAttributes;
                int expectedFocuses;
                GetExpectedPointPools(hero, out expectedAttributes, out expectedFocuses);

                // 先清专长：部分专长会移除永久属性/专精加成，不能把这些加成再折成普通点数返还。
                hero.ClearPerks();
                refundedAttributes = ResetAttributes(hero);
                refundedFocuses = ResetFocuses(hero);
                clearedSkills = ZeroSkills(hero);

                // 完整洗点的目标状态只取决于等级，不继承洗点前已经存在的点数缺口或盈余。
                developer.UnspentAttributePoints = expectedAttributes;
                developer.UnspentFocusPoints = expectedFocuses;
            }
            catch (Exception e)
            {
                Log.Error("[perkreset] 洗点失败：" + heroId, e);
                return "洗点失败（服务端日志有详情）";
            }

            int left = CountSelectedPerks(hero);
            Log.Info("[perkreset] 服务端已洗点：" + hero.Name + "(" + heroId + ")"
                + " 清专长=" + perks
                + " 退属性点=" + refundedAttributes
                + " 退专精点=" + refundedFocuses
                + " 归零技能=" + clearedSkills
                + " 剩余专长=" + left
                + " 未分配池=属性" + SafeUnspent(hero, true) + "/专精" + SafeUnspent(hero, false)
                + " 等级=" + hero.Level
                + " 部队=" + SafePartyName(hero));
            if (left > 0)
            {
                Log.Warn("[perkreset] " + heroId + " 洗完还剩 " + left + " 个已选专长（原版 ClearPerks 行为变了？）");
            }
            return null;
        }

        public static bool HasAnythingToReset(Hero hero)
        {
            if (hero == null)
            {
                return false;
            }

            try
            {
                if (CountSelectedPerks(hero) > 0)
                {
                    return true;
                }

                foreach (CharacterAttribute attribute in Attributes.All)
                {
                    if (hero.GetAttributeValue(attribute) != 1)
                    {
                        return true;
                    }
                }

                HeroDeveloper developer = hero.HeroDeveloper;
                foreach (SkillObject skill in Skills.All)
                {
                    if (hero.GetSkillValue(skill) != 0)
                    {
                        return true;
                    }
                    if (developer != null && developer.GetFocus(skill) != 0)
                    {
                        return true;
                    }
                }

                if (developer != null)
                {
                    int expectedAttributes;
                    int expectedFocuses;
                    GetExpectedPointPools(hero, out expectedAttributes, out expectedFocuses);
                    if (developer.UnspentAttributePoints != expectedAttributes
                        || developer.UnspentFocusPoints != expectedFocuses)
                    {
                        return true;
                    }
                }
                return false;
            }
            catch (Exception e)
            {
                Log.Warn("[perkreset] 判断是否可洗失败：" + e.GetType().Name + ": " + e.Message);
                // 判不出来就放行：真正的拦截在 Apply 里，别让玩家因为一次反射异常点不动按钮。
                return true;
            }
        }

        private static void GetExpectedPointPools(Hero hero, out int attributes, out int focuses)
        {
            CharacterDevelopmentModel model = Campaign.Current.Models.CharacterDevelopmentModel;
            attributes = GetAttributePointTotal(hero.Level, model.AttributePointsAtStart, model.LevelsPerAttributePoint);
            focuses = GetFocusPointTotal(hero.Level, model.FocusPointsAtStart, model.FocusPointsPerLevel);
        }

        /// <summary>与原版 SetupDefaultPoints 同式：初始点数 + 已升等级 / 每点所需等级。</summary>
        public static int GetAttributePointTotal(int level, int pointsAtStart, int levelsPerPoint)
        {
            if (levelsPerPoint <= 0)
            {
                throw new ArgumentOutOfRangeException("levelsPerPoint");
            }
            return pointsAtStart + (Math.Max(1, level) - 1) / levelsPerPoint;
        }

        /// <summary>与原版 SetupDefaultPoints 同式：初始点数 + 已升等级 × 每级点数。</summary>
        public static int GetFocusPointTotal(int level, int pointsAtStart, int pointsPerLevel)
        {
            return pointsAtStart + (Math.Max(1, level) - 1) * pointsPerLevel;
        }

        private static int ResetAttributes(Hero hero)
        {
            HeroDeveloper developer = hero.HeroDeveloper;
            if (developer == null)
            {
                return 0;
            }

            int removed = 0;
            foreach (CharacterAttribute attribute in Attributes.All)
            {
                int value = hero.GetAttributeValue(attribute);
                if (value > 1)
                {
                    int extra = value - 1;
                    developer.RemoveAttribute(attribute, extra);
                    removed += extra;
                }
                else if (value < 1)
                {
                    developer.AddAttribute(attribute, 1 - value, checkUnspentPoints: false);
                }
            }
            return removed;
        }

        private static int ResetFocuses(Hero hero)
        {
            HeroDeveloper developer = hero.HeroDeveloper;
            if (developer == null)
            {
                return 0;
            }

            int removed = 0;
            foreach (SkillObject skill in Skills.All)
            {
                int focus = developer.GetFocus(skill);
                if (focus > 0)
                {
                    developer.RemoveFocus(skill, focus);
                    removed += focus;
                }
                else if (focus < 0)
                {
                    developer.AddFocus(skill, -focus, false);
                }
            }
            return removed;
        }

        private static int ZeroSkills(Hero hero)
        {
            HeroDeveloper developer = hero.HeroDeveloper;
            int cleared = 0;
            foreach (SkillObject skill in Skills.All)
            {
                if (hero.GetSkillValue(skill) > 0)
                {
                    hero.SetSkillValue(skill, 0);
                    cleared++;
                }
                if (developer != null)
                {
                    developer.InitializeSkillXp(skill);
                }
            }
            return cleared;
        }

        private static string SafeUnspent(Hero hero, bool attribute)
        {
            try
            {
                HeroDeveloper developer = hero.HeroDeveloper;
                if (developer == null)
                {
                    return "?";
                }
                return (attribute ? developer.UnspentAttributePoints : developer.UnspentFocusPoints).ToString();
            }
            catch
            {
                return "?";
            }
        }

        public static int CountSelectedPerks(Hero hero)
        {
            if (hero == null)
            {
                return 0;
            }
            int count = 0;
            try
            {
                foreach (PerkObject perk in PerkObject.All)
                {
                    if (perk != null && hero.GetPerkValue(perk))
                    {
                        count++;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("[perkreset] 统计已选专长失败：" + e.GetType().Name + ": " + e.Message);
            }
            return count;
        }

        private static string SafePartyName(Hero hero)
        {
            try
            {
                if (hero.PartyBelongedTo == null)
                {
                    return "<无>";
                }
                return hero.PartyBelongedTo.Name == null ? "<party>" : hero.PartyBelongedTo.Name.ToString();
            }
            catch
            {
                return "<unknown>";
            }
        }
    }
}
