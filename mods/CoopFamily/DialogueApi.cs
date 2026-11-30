using System;
using System.Text;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.Party;

namespace CoopFamily
{
    /// <summary>
    /// 婚姻机制的对外入口（**对话本身已经搬去 LivingCharacters**，见那边的
    /// <c>Dialogue\MarriageDialogue.cs</c>）。这里只回答三件事：
    ///
    /// 1. <see cref="CanOffer"/> —— 这个人值不值得给「提亲」选项（不是可谈对象就干脆不出现）；
    /// 2. <see cref="BlockReason"/> —— 能谈、但现在缺什么（返回非空 = 选项置灰 + 悬停提示）；
    /// 3. <see cref="StartBarter"/> —— 真正发起婚姻 barter（Coop 下客户端唯一合法的婚姻通道）。
    ///
    /// 为什么是「公开静态类 + 反射调用」而不是项目引用：两个模组互不依赖，
    /// LivingCharacters 单独装也能跑（只是不会有提亲选项），CoopFamily 缺了也不会把
    /// LivingCharacters 拖崩。**签名是跨模组的契约**，改名字/改参数要同步改
    /// `LivingCharacters\Dialogue\CoopFamilyBridge.cs`，并把 <see cref="ApiVersion"/> 加一。
    ///
    /// **客户端这里的判定只是"按钮该不该亮"的提示**：真正会不会成，由服务端
    /// <c>FamilyRules.EvaluateMarriageRequest</c> 判，结果通过 <c>MarryCommand</c> 的回执回来。
    /// 客户端不再自己跑一遍婚姻模型（那样两套判定迟早不一致，还会在联机时给出假绿灯）。
    /// </summary>
    public static class DialogueApi
    {
        /// <summary>跨模组契约版本。对方发现版本对不上会关掉对话并写日志，而不是崩。</summary>
        public const int ApiVersion = 1;

        /// <summary>「我」是谁。Coop 下不能直接用 <c>Hero.MainHero</c>，走玩家表。</summary>
        public static Hero LocalPlayer()
        {
            try
            {
                return FamilyRules.LocalPlayerHero();
            }
            catch (Exception e)
            {
                Log.Error("[api] LocalPlayer failed", e);
                return FamilyRules.SafeMainHero;
            }
        }

        /// <summary>
        /// 这个 NPC 是不是「可以谈婚论嫁的对象」。返回 false = **选项完全不出现**
        /// （活着、非玩家、不同族、未婚配到本人这些硬条件）。
        /// 注意：**好感不足这类可解释的门槛不在这里**，放 <see cref="BlockReason"/>，
        /// 否则玩家只会觉得「这 mod 没做」。
        /// </summary>
        public static bool CanOffer(Hero me, Hero npc)
        {
            try
            {
                Config cfg = Config.Current;
                if (cfg == null || !cfg.EnableDirectProposal)
                {
                    return false;
                }
                if (me == null || npc == null || me == npc)
                {
                    return false;
                }
                if (!me.IsAlive || !npc.IsAlive)
                {
                    return false;
                }
                if (FamilyRules.IsPlayerHero(npc))
                {
                    return false; // 玩家之间不做婚姻（Coop 没有安全的跨玩家家族路径）
                }
                if (npc.Clan == null || me.Clan == null)
                {
                    return false; // 不是有家族的人，谈不上联姻
                }
                if (npc.Clan == me.Clan)
                {
                    return false; // 同族，永远不给（给了也只是噪音）
                }
                if (me.Spouse == npc)
                {
                    return false; // 已经是正妻，不需要再提一次
                }

                // Coop 服务端默认要求"对话对象本人是族长"，我们用自己的
                // TryResolveMarriageContext 前缀把这条路径接管了，所以这里不再限制族长。
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[api] CanOffer failed", e);
                return false;
            }
        }

        /// <summary>
        /// 为什么现在不能提亲。返回 null = 可以点；返回文字 = 选项**置灰**，
        /// 原版会把这段文字当 tooltip 显示（`ConversationSentence.HintText`）。
        ///
        /// 顺序按「玩家最可能先撞上的」排：在押 → 跨玩家家族 → 交战 → 好感 → 婚姻模型。
        /// </summary>
        public static string BlockReason(Hero me, Hero npc)
        {
            try
            {
                if (me == null || npc == null)
                {
                    return "现在没法对话。";
                }

                Config cfg = Config.Current;
                if (cfg == null || !cfg.EnableDirectProposal)
                {
                    return "「直接求婚」在配置里关掉了。";
                }

                if (me.IsPrisoner || npc.IsPrisoner)
                {
                    return Diag(me, npc, "一方在押", "有一方在押，谈不了婚事。");
                }

                // 另一个玩家的家族：娶走会让对方家族少人（HandleClanChangeAfterMarriageForHero
                // 会把人搬走/解散部队），Coop 下这类跨玩家家族婚姻没有安全路径。
                if (npc.Clan != null && FamilyRules.IsPlayerClan(npc.Clan))
                {
                    return Diag(me, npc, "对方是另一个玩家的家族",
                        "对方属于另一个玩家的家族，跨玩家联姻没有安全路径。");
                }

                if (FactionManager.IsAtWarAgainstFaction(me.MapFaction, npc.MapFaction))
                {
                    return Diag(me, npc, "交战", "双方势力交战中，谈不了婚事。");
                }

                int relation = me.GetRelation(npc);
                if (cfg.ShouldApplyRelationGate && relation < cfg.MinRelationForMarriage)
                {
                    return Diag(me, npc, "好感不足 relation=" + relation,
                        "好感度不足：当前 " + relation + "，需要 " + cfg.MinRelationForMarriage + "。");
                }

                // 只提示"本地就能看出来"的两条（都是配置读出来的，不跑婚姻模型）。
                // 同性 / 近亲 / 子女上限 / 对方已婚这些，最终由服务端判，理由走回执。
                if (me.IsFemale == npc.IsFemale && !cfg.AllowSameGenderMarriage)
                {
                    return Diag(me, npc, "同性且未开启同性婚姻",
                        "同性婚姻在本服务器未开启（最终以服务端回执为准）。");
                }
                if (!cfg.AllowRelatedMarriage && FamilyRules.AreRelated(me, npc, 3))
                {
                    return Diag(me, npc, "近亲且未开启近亲婚姻",
                        "你们是近亲，本服务器不允许近亲结婚（最终以服务端回执为准）。");
                }

                return null;
            }
            catch (Exception e)
            {
                Log.Error("[api] BlockReason failed", e);
                return "条件求值失败，详见 CoopFamily.log。";
            }
        }

        /// <summary>
        /// 发起婚事。联机且同步内核可用时发一条服务端命令（marry.request / marry.seize），
        /// 判定与落地全在服务端；命令发不出去（单机 / 内核不可用）才退回原来的婚姻 barter。
        ///
        /// 为什么不再优先走 barter：barter 那条路服务端最终也调 MarriageAction.Apply，
        /// 但它带着一堆原版前置（恋爱等级、聘礼、对话上下文），同性/近亲/多配偶要在
        /// 三四处补丁上分别开口子；改成一条命令只需要服务端判一次。
        /// </summary>
        public static void StartBarter(Hero me, Hero npc)
        {
            if (Env.IsServer)
            {
                return; // 服务端没有 barter UI
            }

            try
            {
                if (me == null || npc == null)
                {
                    return;
                }

                // 首选：服务端命令（SlotAuto → 有正妻就自动当妾室）
                if (MarryCommand.Request(npc, MarryCommand.SlotAuto, 0, null))
                {
                    Log.Info("[api] 婚事命令已发出: " + Polygamy.NameOf(npc));
                    return;
                }

                if (BarterManager.Instance == null || PartyBase.MainParty == null)
                {
                    Log.Warn("[api] barter 不可用（BarterManager/MainParty 为空）");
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

                Log.Info("[api] marriage barter started with " + Polygamy.NameOf(npc));
            }
            catch (Exception e)
            {
                Log.Error("[api] StartBarter failed", e);
            }
        }

        /// <summary>给自检/日志用：这个入口还活着吗、门槛现在是多少。</summary>
        public static string Describe()
        {
            try
            {
                Config cfg = Config.Current;
                StringBuilder sb = new StringBuilder();
                sb.Append("[api] DialogueApi v").Append(ApiVersion)
                  .Append(" directProposal=").Append(cfg != null && cfg.EnableDirectProposal)
                  .Append(" relationGate=").Append(cfg != null && cfg.ShouldApplyRelationGate)
                  .Append("/").Append(cfg == null ? -1 : cfg.MinRelationForMarriage);
                return sb.ToString();
            }
            catch (Exception e)
            {
                return "[api] Describe failed: " + e.GetType().Name;
            }
        }

        // ── 诊断：同一个对话对象只在结论变化时打一行日志（搬自原 FamilyDialogues，行为不变）──

        private static Hero _diagHero;
        private static string _diagState;

        private static string Diag(Hero me, Hero npc, string key, string hint)
        {
            try
            {
                string state = "BLOCK:" + key + "@" + Polygamy.NameOf(me);
                if (!ReferenceEquals(_diagHero, npc) || _diagState != state)
                {
                    _diagHero = npc;
                    _diagState = state;
                    Log.Info("[api] 提亲选项置灰：" + key
                        + " | me=" + Polygamy.NameOf(me)
                        + " clan=" + (me == null || me.Clan == null ? "<none>" : me.Clan.Name.ToString())
                        + " -> npc=" + Polygamy.NameOf(npc)
                        + " clan=" + (npc == null || npc.Clan == null ? "<none>" : npc.Clan.Name.ToString()));
                }
            }
            catch
            {
                // 日志失败不影响判定
            }
            return hint;
        }
    }
}
