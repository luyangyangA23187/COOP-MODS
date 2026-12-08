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
    /// <summary>
    /// 服务端应用「洗点」（C 命令 perk.reset 的服务端那一半）。
    ///
    ///   - **在这里洗**，客户端不洗。Coop 给 `PerkHelper.ClearPerksForSkill` 挂了前缀
    ///     （`GameInterface\Services\HeroDevelopers\Patches\ResetSkillsPatches.cs`）：
    ///     客户端进到方法体前就被 `return false` 拦掉（什么都不做），服务端则由 Coop 自己清
    ///     `SetPerkValueInternal(perk, false)` —— 那一步有 Coop 的属性同步前缀，会广播给所有客户端 ——
    ///     并顺手 `MemberRoster.UpdateVersion()`。所以客户端本地调用 `Hero.ClearPerks()` 是空操作，
    ///     必须走命令让服务端洗。
    ///   - 洗完的东西（2026-12-04 按需求扩成完整洗点）：
    ///     1. 所有已选专长（`Hero.ClearPerks()` → 每个技能 `PerkHelper.ClearPerksForSkill`）；
    ///     2. 每个属性还原到 1，未分配属性点按当前等级完整重建；
    ///     3. 每个技能的专精还原到 0，未分配专精点按当前等级完整重建；
    ///     4. 技能等级归零、技能经验归零 —— 所以专长要重新练上来才能点。
    ///     **角色等级和等级经验不动**（`Hero.Level` / `HeroDeveloper.TotalXp` 一个都不碰）。
    ///     点数池不能只做「现有分配 + 原未分配」：那会把旧版本或同步异常造成的缺点永久保留。
    ///   - 同步：`Hero._heroSkills` / `_characterAttributes` / `_heroPerks` / `HeroDeveloper._newFocuses` /
    ///     `UnspentAttributePoints` / `UnspentFocusPoints` / `_skillXps` 都是 Coop 的 AutoSync 面
    ///     （`GameInterface\Services\HeroDevelopers\HeroDeveloperSync.cs`、`Services\Heroes\HeroSync.cs`），
    ///     在服务端改这些值会自动广播给客户端，客户端不要自己写。
    ///   - 归属：见 `PerkResetRules.CanReset`（本人 / 同部队队友 / 同家族族长，别人的主角不给洗）。
    /// </summary>
    internal static class PerkResetServer
    {
        private static bool _installed;

        /// <summary>注册 perk.reset（只在服务端）。可重复调用。</summary>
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

        /// <summary>perk.reset 的服务端入口（游戏线程）。请求体只有一个英雄 id。</summary>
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

            // 归属只看服务端自己解析出来的身份（内核解析失败会退回客户端自称的 Actor，必须自己再判）。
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
            // 别人的主角不给洗：Coop 也不允许跨玩家管理英雄，而且洗掉他的专长等于替他做决定。
            bool otherPlayerHero = !string.Equals(playerHeroId, heroId, StringComparison.Ordinal)
                && target != null && PlayerProbe.IsPlayer(target);

            if (!PerkResetRules.CanReset(playerHeroId, heroId, sameClan, isClanLeader, sameParty, otherPlayerHero))
            {
                Log.Warn("[sync] " + SyncCommands.PerkReset + " 归属校验不过：请求者=" + playerHeroId
                    + " 目标=" + heroId + " 同家族=" + sameClan + " 族长=" + isClanLeader
                    + " 同部队=" + sameParty + " 他人的主角=" + otherPlayerHero);
                request.Reply(false, otherPlayerHero
                    ? "那是别的玩家的主角，让他自己洗。"
                    : "只能给自己、同部队的队友或自家成员洗点。");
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

        /// <summary>
        /// 洗点：清专长 + 属性/专精归初始 + 按等级重建未分配池 + 技能等级和经验归零（角色等级、等级经验不动）。
        /// 返回 null 表示已应用；否则是回给客户端的一句话。
        /// 单机（没装 Coop）时客户端也直接调这里 —— 单机没有同步，本地就是权威。
        /// </summary>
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
                // 原版公开入口会遍历每个技能调 PerkHelper.ClearPerksForSkill；联机由 Coop 接管并广播。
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
                // 正常清完一定是 0；留一行日志方便游戏大版本改 ClearPerks 时及时发现。
                Log.Warn("[perkreset] " + heroId + " 洗完还剩 " + left + " 个已选专长（原版 ClearPerks 行为变了？）");
            }
            return null;
        }

        /// <summary>
        /// 是否还有可洗的东西（专长、属性、专精、技能或点数池与当前等级不符即为 true）。
        /// 客户端弹确认框前也用这个判断，避免对着初始角色白点一下；已经缺点的角色仍可再洗修复。
        /// </summary>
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

        /// <summary>按当前角色等级和本局成长模型计算完整洗点后的未分配点数池。</summary>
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

        /// <summary>
        /// 把属性归一到 1，不在此处累加未分配池。必须在清空永久加成专长之后调用，
        /// 否则专长提供的属性会被误当成普通已分配点数退回。
        /// </summary>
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

        /// <summary>把每个技能的专精归一到 0，不在此处累加未分配池。</summary>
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

        /// <summary>
        /// 技能等级归零，并把技能经验拉回「0 级所需」（`InitializeSkillXp` 就是这个意思）。
        /// 等级归零后专长自然全部失效，perk 要重新练上来才能点。
        /// </summary>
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

        /// <summary>已经选过的专长个数（家族界面弹确认框时也用它显示「会清掉几个」）。</summary>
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
