using System;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;

namespace MultipleFix
{
    /// <summary>
    /// 服务端权威授予精通专长。客户端只提交 hero/perk id；资格、归属和实际写入都在这里重查。
    /// HeroDeveloper.AddPerk 走原版入口，Coop 的 SetPerkValueInternal 补丁负责广播并触发专长事件。
    /// </summary>
    internal static class MasteryServer
    {
        private static bool _installed;

        public static void Install()
        {
            if (_installed || !Env.IsServer)
            {
                return;
            }
            _installed = true;
            SyncKernel.On(SyncCommands.PerkMastery, Handle);
            Log.Info("[mastery] 已注册服务端命令 " + SyncCommands.PerkMastery);
        }

        private static void Handle(SyncRequest request)
        {
            if (request == null)
            {
                return;
            }

            SyncReader body = request.Body;
            string heroId = body == null ? null : body.Str();
            string perkId = body == null ? null : body.Str();
            if (body == null || body.Malformed || string.IsNullOrEmpty(heroId) || string.IsNullOrEmpty(perkId))
            {
                request.Reply(false, "精通请求不完整。");
                return;
            }
            if (!MultipleFixSubModule.Cfg.MasteryEnable)
            {
                request.Reply(false, "服务端没有开启技能精通。");
                return;
            }

            string playerHeroId = SyncKernel.ResolveHeroId(request.Peer);
            Hero player = HeroLookup.Find(playerHeroId);
            Hero target = HeroLookup.Find(heroId);
            if (player == null || target == null)
            {
                request.Reply(false, "服务端暂时找不到请求者或目标英雄。");
                return;
            }

            bool sameClan = player.Clan != null && ReferenceEquals(player.Clan, target.Clan);
            bool clanLeader = sameClan && ReferenceEquals(player.Clan.Leader, player);
            bool sameParty = player.PartyBelongedTo != null
                && ReferenceEquals(player.PartyBelongedTo, target.PartyBelongedTo);
            bool otherPlayer = !string.Equals(playerHeroId, heroId, StringComparison.Ordinal)
                && PlayerProbe.IsPlayer(target);
            if (!PerkResetRules.CanReset(playerHeroId, heroId, sameClan, clanLeader, sameParty, otherPlayer))
            {
                request.Reply(false, otherPlayer ? "不能替别的玩家选择精通。" : "只能给自己或可管理的家族成员精通。");
                return;
            }

            PerkObject perk = MasteryRules.FindPerk(perkId);
            if (perk == null)
            {
                request.Reply(false, "服务端找不到这个专长。");
                return;
            }

            string error = Apply(target, perk);
            if (!string.IsNullOrEmpty(error))
            {
                Log.Info("[sync] " + SyncCommands.PerkMastery + " 拒绝 hero=" + heroId
                    + " perk=" + perkId + " reason=" + error);
                request.Reply(false, error);
                return;
            }

            Log.Info("[sync] " + SyncCommands.PerkMastery + " 成功 hero=" + heroId + " perk=" + perkId);
            request.Reply(true);
        }

        /// <summary>
        /// 每日自动精通与单机入口也走这里；返回 null 表示已经取得。
        /// 谁会被自动分配由 <see cref="MasteryRules.IsAutoMasteryHero"/> 决定：
        /// 主角看 mastery_auto_player，家族成员看 mastery_auto_companions，AI 领主看 mastery_ai_lords。
        /// </summary>
        public static string Apply(Hero hero, PerkObject perk)
        {
            if (hero == null || perk == null)
            {
                return "英雄或专长不存在。";
            }
            if (!MultipleFixSubModule.Cfg.MasteryEnable)
            {
                return "技能精通未开启。";
            }
            if (hero.GetPerkValue(perk))
            {
                return null;
            }
            if (!hero.IsAlive || hero.HeroDeveloper == null)
            {
                return "这个角色现在不能取得专长。";
            }
            if (!MasteryRules.IsEligible(hero, perk))
            {
                int required = MasteryRules.RequiredLevel(hero, perk);
                return "尚未达到精通条件（需要 " + perk.Skill.Name + " " + required + " 级，且已选择另一分支）。";
            }

            try
            {
                hero.HeroDeveloper.AddPerk(perk);
                if (!hero.GetPerkValue(perk))
                {
                    Log.Error("[mastery] AddPerk 后仍未取得专长：" + hero.StringId + " / " + perk.StringId, null);
                    return "服务端授予专长失败。";
                }
                Log.Info("[mastery] " + hero.Name + "(" + hero.StringId + ") 精通 "
                    + perk.Name + "(" + perk.StringId + ")，技能等级=" + hero.GetSkillValue(perk.Skill));
                return null;
            }
            catch (Exception e)
            {
                Log.Error("[mastery] 授予专长异常：" + hero.StringId + " / " + perk.StringId, e);
                return "授予专长失败，详情见服务端日志。";
            }
        }
    }

    /// <summary>只在服务端或纯单机注册；联机客户端不跑每日自动授予。</summary>
    internal sealed class MasteryBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            CampaignEvents.DailyTickHeroEvent.AddNonSerializedListener(this, OnDailyTickHero);
        }

        public override void SyncData(IDataStore dataStore)
        {
            // 没有自有状态；取得的原版 Perk 随英雄存档。
        }

        private static void OnDailyTickHero(Hero hero)
        {
            if (!MasteryRules.IsAutoMasteryHero(hero))
            {
                return;
            }

            try
            {
                foreach (PerkObject perk in PerkObject.All)
                {
                    if (MasteryRules.IsCandidate(hero, perk) && MasteryRules.IsEligible(hero, perk))
                    {
                        MasteryServer.Apply(hero, perk);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[mastery] 每日自动精通失败：" + hero.StringId, e);
            }
        }
    }
}
