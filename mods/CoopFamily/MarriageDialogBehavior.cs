using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.SaveSystem;

namespace CoopFamily
{
    /// <summary>
    /// "好感度达标就能直接求婚"的对话。
    ///
    /// 不 patch 原版对话，而是注册一个自己的 CampaignBehavior，在
    /// CampaignEvents.OnSessionLaunchedEvent 里往领主主菜单（hero_main_options）
    /// 追加三句：
    ///
    ///   player: 我想与你结为夫妻。      -> 条件：好感度 >= 配置值（且对象是族长）
    ///   NPC   : 既然如此……我愿意。      -> 结果：启动婚姻 barter（沿用 Coop 的通道）
    ///   player: 愿上天保佑我们。        -> barter 成功后才出现
    ///
    /// 为什么还要走 barter：Coop 的客户端 MarriageAction 是被硬拦的，
    /// 客户端→服务端唯一的婚姻通道就是婚姻 barter（MarriageBarterPatch ↔ MarriageBarterHandler）。
    /// </summary>
    internal class MarriageDialogBehavior : CampaignBehaviorBase
    {
        private const string ProposeLine = "coop_family_propose_marriage";
        private const string ReplyToken = "coop_family_propose_reply";
        private const string ResultToken = "coop_family_propose_result";

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
        }

        public override void SyncData(IDataStore dataStore)
        {
            // 无自有状态
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                if (starter == null)
                {
                    return;
                }

                Config cfg = Config.Current;
                if (cfg == null || !cfg.EnableDirectProposal)
                {
                    Log.Info("[dialog] direct proposal disabled");
                    return;
                }

                starter.AddPlayerLine(
                    ProposeLine,
                    "hero_main_options",
                    ReplyToken,
                    "{=!}我想与你结为夫妻。",
                    CanPropose,
                    null,
                    200);

                // 很多玩家走的是「我有事跟你谈谈」这条外交支线，
                // 它停在 lord_talk_speak_diplomacy_2，不是 hero_main_options，所以两边都挂。
                starter.AddPlayerLine(
                    ProposeLine + "_diplo",
                    "lord_talk_speak_diplomacy_2",
                    ReplyToken,
                    "{=!}我想与你结为夫妻。",
                    CanPropose,
                    null,
                    200);

                starter.AddDialogLine(
                    "coop_family_propose_reply",
                    ReplyToken,
                    ResultToken,
                    "{=!}既然如此……我愿意。",
                    null,
                    StartMarriageBarter,
                    200);

                starter.AddDialogLine(
                    "coop_family_propose_ok",
                    ResultToken,
                    "close_window",
                    "{=!}愿上天保佑我们。",
                    BarterSucceeded,
                    null,
                    200);

                starter.AddDialogLine(
                    "coop_family_propose_fail",
                    ResultToken,
                    "close_window",
                    "{=!}看来今天不是时候，改日再谈。",
                    BarterFailed,
                    null,
                    199);

                Log.Info("[dialog] direct proposal registered | relation>=" + cfg.MinRelationForMarriage
                    + " freeMarriage=" + cfg.InstantMarriageFree
                    + " role=" + (CoopEnv.IsServer ? "SERVER" : "CLIENT"));
            }
            catch (Exception e)
            {
                Log.Error("[dialog] register failed", e);
            }
        }

        /// <summary>选项是否出现：好感度够 + 这一对确实能结婚（族/性别/近亲等规则都在 model 里）。</summary>
        private static bool CanPropose()
        {
            Hero me = null;
            Hero npc = null;
            try
            {
                Config cfg = Config.Current;
                if (cfg == null || !cfg.EnableDirectProposal)
                {
                    return Hide(me, npc, "总开关关闭");
                }
                // 阈值 <= 0 = 不限好感度（谁都能直接求婚）

                // 不能用 Hero.MainHero 直接当"我"：服务端上它只是某一个玩家，
                // 客户端也可能因为 barter/继承等情况临时指向别人。
                me = FamilyRules.LocalPlayerHero();
                npc = Hero.OneToOneConversationHero;
                if (me == null || npc == null)
                {
                    return Hide(me, npc, "没有对话对象");
                }
                if (npc == me)
                {
                    return Hide(me, npc, "就是在跟自己说话");
                }
                if (!npc.IsAlive || !me.IsAlive)
                {
                    return Hide(me, npc, "有一方已死亡");
                }
                if (FamilyRules.IsPlayerHero(npc))
                {
                    return Hide(me, npc, "对方是玩家");
                }
                // Coop 服务端默认要求"对话对象本人是族长"，我们用自己的
                // TryResolveMarriageContext 前缀把这条路径接管了，所以这里不再限制族长。
                if (npc.Clan == null || me.Clan == null)
                {
                    return Hide(me, npc, "某一方没有家族");
                }
                if (npc.Clan == me.Clan)
                {
                    return Hide(me, npc, "同家族（" + npc.Clan.Name.ToString() + "）");
                }
                // 另一个玩家的家族：把她娶走会让对方的家族少人（HandleClanChangeAfterMarriageForHero
                // 会把人搬走/解散部队），Coop 下这类跨玩家家族的婚姻没有安全路径，直接不给选项。
                if (FamilyRules.IsPlayerClan(npc.Clan))
                {
                    return Hide(me, npc, "对方在另一个玩家的家族里（" + npc.Clan.Name.ToString() + "）");
                }
                if (npc.IsPrisoner || me.IsPrisoner)
                {
                    return Hide(me, npc, "囚犯");
                }
                if (me.Spouse == npc)
                {
                    return Hide(me, npc, "已经是配偶了");
                }
                if (FactionManager.IsAtWarAgainstFaction(me.MapFaction, npc.MapFaction))
                {
                    return Hide(me, npc, "交战中");
                }

                int relation = me.GetRelation(npc);

                // 关系门槛只在**显式配置过** minRelationForMarriage 的机器上生效。
                // familyRules 不会随 Coop 同步（它落在 ModConfigData.UnknownKeys 里，
                // NetworkLoadModConfig 只带 modOptions），队友机器上常常整段都缺；
                // 用内置默认 50 去挡人家，表现就是"只有主机能看到求婚"。
                // 真正的判定在服务端（ResolveContextPrefix / ValidateMarriagePrefix）。
                if (cfg.ShouldApplyRelationGate && relation < cfg.MinRelationForMarriage)
                {
                    return Hide(me, npc, "好感不足 relation=" + relation + " < " + cfg.MinRelationForMarriage);
                }

                bool suitable = Campaign.Current != null
                    && Campaign.Current.Models != null
                    && Campaign.Current.Models.MarriageModel.IsCoupleSuitableForMarriage(me, npc);
                if (!suitable)
                {
                    return Hide(me, npc, "婚姻模型判定不合适（isLeader=" + (npc.Clan.Leader == npc)
                        + " isFemale=" + npc.IsFemale
                        + " isLord=" + npc.IsLord
                        + " isMarried=" + (npc.Spouse != null)
                        + " relation=" + relation + "）");
                }

                LogShow(me, npc, relation);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[dialog] condition failed", e);
                return false;
            }
        }

        // ── 诊断：同一个对话对象只在结论变化时打一行日志 ──────────────

        private static Hero _diagHero;
        private static string _diagState;

        private static bool Hide(Hero me, Hero npc, string reason)
        {
            if (npc == null)
            {
                try
                {
                    npc = Hero.OneToOneConversationHero;
                }
                catch
                {
                    // ignore
                }
            }
            if (me == null)
            {
                try
                {
                    me = FamilyRules.LocalPlayerHero();
                }
                catch
                {
                    // ignore
                }
            }

            // 日志里必须带双方名字：只写原因的话，没法判断算的是哪个英雄
            // （之前正是因为这个，"是不是只有 main hero 能看到"根本查不出来）。
            string state = "HIDE:" + reason + "@" + Polygamy.NameOf(me);
            if (!ReferenceEquals(_diagHero, npc) || _diagState != state)
            {
                _diagHero = npc;
                _diagState = state;
                Log.Info("[dialog] 求婚选项不显示：" + reason
                    + " | me=" + Polygamy.NameOf(me)
                    + " clan=" + (me == null || me.Clan == null ? "<none>" : me.Clan.Name.ToString())
                    + " -> npc=" + Polygamy.NameOf(npc)
                    + " clan=" + (npc == null || npc.Clan == null ? "<none>" : npc.Clan.Name.ToString()));
            }
            return false;
        }

        private static void LogShow(Hero me, Hero npc, int relation)
        {
            if (!ReferenceEquals(_diagHero, npc) || _diagState != "SHOW")
            {
                _diagHero = npc;
                _diagState = "SHOW";
                Log.Info("[dialog] 求婚选项显示：" + Polygamy.NameOf(me) + " -> " + Polygamy.NameOf(npc)
                    + " relation=" + relation
                    + " clan=" + npc.Clan.Name.ToString()
                    + " isLeader=" + (npc.Clan.Leader == npc));
            }
        }

        /// <summary>启动婚姻 barter（只在客户端；服务端没有 barter UI）。</summary>
        private static void StartMarriageBarter()
        {
            if (CoopEnv.IsServer)
            {
                return;
            }

            try
            {
                Hero me = FamilyRules.LocalPlayerHero();
                Hero npc = Hero.OneToOneConversationHero;
                if (me == null || npc == null)
                {
                    return;
                }
                if (BarterManager.Instance == null || PartyBase.MainParty == null)
                {
                    Log.Warn("[dialog] barter 不可用（BarterManager/MainParty 为空）");
                    return;
                }

                MarriageBarterable marriage = new MarriageBarterable(me, PartyBase.MainParty, npc, me);
                Hero target = npc;

                BarterManager.Instance.StartBarterOffer(
                    me,
                    npc,
                    PartyBase.MainParty,
                    npc.PartyBelongedTo == null ? null : npc.PartyBelongedTo.Party,
                    null,
                    delegate (Barterable barterable, BarterData barterData, object obj)
                    {
                        return BarterManager.Instance.InitializeMarriageBarterContext(
                            barterable, barterData, new Tuple<Hero, Hero>(target, me));
                    },
                    0,
                    false,
                    new Barterable[] { marriage });

                Log.Info("[dialog] marriage barter started with " + Polygamy.NameOf(npc));
            }
            catch (Exception e)
            {
                Log.Error("[dialog] start barter failed", e);
            }
        }

        private static bool BarterSucceeded()
        {
            try
            {
                BarterManager mgr = BarterManager.Instance;
                return mgr != null && mgr.LastBarterIsAccepted;
            }
            catch
            {
                return false;
            }
        }

        private static bool BarterFailed()
        {
            return !BarterSucceeded();
        }
    }
}
