using System;
using System.Text;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.Party;

namespace CoopFamily
{
    /// <summary>签名是跨模组契约：变更须同步 LivingCharacters CoopFamilyBridge 并递增 ApiVersion；婚姻结果由服务端 FamilyRules 判定。</summary>
    public static class DialogueApi
    {
        public const int ApiVersion = 1;

        /// <summary>Coop 下 Hero.MainHero 不可靠，玩家英雄必须走玩家表。</summary>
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
                    return false;
                }
                if (FamilyRules.AreAlreadyMarried(me, npc))
                {
                    return false;
                }

                // Coop 服务端默认要求对话对象是族长；TryResolveMarriageContext 前缀已接管，必须放行非族长对象。
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[api] CanOffer failed", e);
                return false;
            }
        }

        /// <summary>非 null 文本由原版 ConversationSentence.HintText 显示为置灰 tooltip。</summary>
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

        /// <summary>原版 barter 自带恋爱等级/聘礼/对话上下文前置；放宽配对须走服务端命令，判定与落地均在服务端。</summary>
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
                // ignore
            }
            return hint;
        }
    }
}
