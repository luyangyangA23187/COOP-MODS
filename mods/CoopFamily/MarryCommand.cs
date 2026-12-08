using System;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.Library;

namespace CoopFamily
{
    /// <summary>Coop 会吞掉客户端 MarriageAction.Apply 且不发请求，必须走服务端命令；权威判定与状态修改均在服务端。</summary>
    internal static class MarryCommand
    {
        public const string RequestKind = "marry.request";
        public const string SeizeKind = "marry.seize";

        public const int SlotAuto = 0;
        public const int SlotPrimary = 1;
        public const int SlotConcubine = 2;

        private static bool _installed;
        [ThreadStatic] private static int _applyDepth;

        // 命令落地时由外层唯一发布，避免 MarriageAction.Apply 的 postfix 再发同一份图。
        internal static bool IsApplyingCommand
        {
            get { return _applyDepth > 0; }
        }

        public static bool Installed
        {
            get { return _installed; }
        }

        public static void Install()
        {
            if (_installed)
            {
                return;
            }
            _installed = true;
            try
            {
                if (!Env.IsServer)
                {
                    Log.Info("[sync] 客户端：求婚走服务端命令 " + RequestKind + " / " + SeizeKind);
                    return;
                }

                SyncKernel.On(RequestKind, Handle);
                SyncKernel.On(SeizeKind, Handle);
                Log.Info("[sync] 服务端：已注册命令 " + RequestKind + " / " + SeizeKind);
            }
            catch (Exception e)
            {
                Log.Error("[sync] 婚姻命令注册失败", e);
            }
        }

        private static void Handle(SyncRequest req)
        {
            try
            {
                if (!Env.IsServer)
                {
                    return;
                }

                // 归属校验：对端 → 玩家 → 英雄，解析失败必须拒绝（内核注释：不要猜）
                Hero actor = ResolveActor(req);
                if (actor == null)
                {
                    Log.Warn("[sync] marry 拒绝：无法把对端解析成玩家英雄 kind=" + req.Kind + " actor=" + req.Actor);
                    req.Reply(false, "无法识别你的玩家身份（服务端没找到你的英雄），请重新进入游戏后再试。");
                    return;
                }

                string targetId = req.Body.Str();
                int slot = req.Body.Int(SlotAuto);
                int requestedGold = req.Body.Int(0);
                if (req.Body.Malformed || string.IsNullOrEmpty(targetId))
                {
                    req.Reply(false, "请求格式损坏，请重试。");
                    return;
                }
                if (requestedGold < 0)
                {
                    req.Reply(false, "聘礼金额不合法。");
                    return;
                }

                Hero target = SpouseSync.FindHero(targetId);
                if (target == null)
                {
                    req.Reply(false, "服务端找不到对方（可能已经死亡或还没同步过来）。");
                    return;
                }

                bool seize = string.Equals(req.Kind, SeizeKind, StringComparison.Ordinal);
                bool asConcubine;
                string reason = FamilyRules.EvaluateMarriageRequest(actor, target, slot, seize, out asConcubine);
                if (reason != null)
                {
                    Log.Info("[sync] marry 拒绝：actor=" + Polygamy.NameOf(actor) + " target=" + Polygamy.NameOf(target)
                        + " slot=" + slot + " seize=" + seize + " reason=" + reason);
                    req.Reply(false, reason);
                    return;
                }

                // 聘礼不信客户端金额，由服务端按 Coop 验收口径重算。
                int gold = CalculateRequiredGold(actor, target);
                string fail;
                if (!ApplyMarriage(actor, target, asConcubine, gold, out fail))
                {
                    Log.Info("[sync] marry 失败：actor=" + Polygamy.NameOf(actor) + " target=" + Polygamy.NameOf(target)
                        + " reason=" + fail);
                    req.Reply(false, fail);
                    return;
                }

                string message = (seize ? "已抢娶 " : "已迎娶 ") + Polygamy.NameOf(target)
                    + (asConcubine ? "（妾室）" : "（正妻）");
                Log.Info("[sync] marry 成功：" + Polygamy.NameOf(actor) + " -> " + Polygamy.NameOf(target)
                    + " asConcubine=" + asConcubine + " gold=" + gold + " seize=" + seize);
                req.Reply(true, message);
            }
            catch (Exception e)
            {
                Log.Error("[sync] marry 命令处理失败", e);
                try
                {
                    req.Reply(false, "服务端处理婚事时出错，详见服务器日志。");
                }
                catch
                {
                    // 回执发不出去也不能把异常抛回内核
                }
            }
        }

        private static Hero ResolveActor(SyncRequest req)
        {
            try
            {
                string heroId = SyncKernel.ResolveHeroId(req.Peer);
                if (string.IsNullOrEmpty(heroId))
                {
                    return null;
                }
                return SpouseSync.FindHero(heroId);
            }
            catch (Exception e)
            {
                Log.Error("[sync] ResolveHeroId 失败", e);
                return null;
            }
        }

        /// <summary>Coop 只要求 counterparty 家族 offer value 不小于 0；GoldBarterable 每第纳尔 +1，可复用 MarriageBarterable 在该家族一侧的估值。</summary>
        internal static int CalculateRequiredGold(Hero actor, Hero target)
        {
            Config cfg = Config.Current;
            if (cfg == null || cfg.InstantMarriageFree)
            {
                return 0;
            }
            if (actor == null || target == null || target.Clan == null)
            {
                return 0;
            }

            MarriageBarterable marriage = new MarriageBarterable(
                actor, actor.PartyBelongedTo == null ? null : actor.PartyBelongedTo.Party, target, actor);
            return GoldRequiredForOffer(marriage.GetUnitValueForFaction(target.Clan));
        }

        internal static int GoldRequiredForOffer(int offerValue)
        {
            long required = offerValue < 0 ? -(long)offerValue : 0L;
            return required > int.MaxValue ? int.MaxValue : (int)required;
        }

        /// <summary>必须经 Coop 已补丁的 MarriageAction.Apply，后续家族/军团/关系变化才会复制。</summary>
        private static bool ApplyMarriage(Hero actor, Hero target, bool asConcubine, int gold, out string fail)
        {
            fail = null;
            if (gold < 0)
            {
                fail = "聘礼金额不合法。";
                return false;
            }
            if (gold > 0 && actor.Gold < gold)
            {
                fail = "金币不足：需要 " + gold + " 第纳尔，你只有 " + actor.Gold + "。";
                return false;
            }

            // 参数顺序按原版 barter 约定：被求婚的一方在前（MarriageBarterable.cs:118-121）。
            FamilyMarriagePatches.BeginForcedPair(actor, target);
            _applyDepth++;
            try
            {
                MarriageAction.Apply(target, actor);
            }
            finally
            {
                _applyDepth--;
                FamilyMarriagePatches.EndForcedPair();
            }

            if (!ReferenceEquals(Polygamy.GetSpouseRaw(target), actor))
            {
                fail = "服务端婚姻落地失败（规则模型仍然拒绝），详见服务器日志。";
                return false;
            }

            if (gold > 0)
            {
                // 聘礼走原版 GiveGoldAction（Coop 有补丁的入口），不裸写 Hero.Gold
                GiveGoldAction.ApplyBetweenCharacters(actor, target, gold, false);
            }

            SpouseSync.PublishAll("marry");
            return true;
        }

        public static bool Request(Hero target, int slot, int gold, Action<bool, string> done)
        {
            try
            {
                if (target == null)
                {
                    Notify(false, "找不到求婚对象。", done);
                    return false;
                }
                if (Env.IsServer)
                {
                    return false;
                }
                if (!SyncKernel.Available)
                {
                    Log.Warn("[sync] 同步内核不可用，求婚命令没发出去（会退回本地 barter）");
                    return false;
                }

                Hero targetHero = target;
                bool seize = HasLivingSpouse(targetHero);
                string kind = seize ? SeizeKind : RequestKind;
                string targetId = targetHero.StringId;
                bool sent = SyncKernel.Send(kind, targetId, delegate (SyncWriter writer)
                {
                    writer.Add(targetId);
                    writer.Add(slot);
                    writer.Add(gold);
                }, delegate (bool ok, string reason)
                {
                    Notify(ok, reason, done);
                });

                if (!sent)
                {
                    Log.Warn("[sync] 求婚命令发送失败 kind=" + kind + " target=" + targetId);
                }
                return sent;
            }
            catch (Exception e)
            {
                Log.Error("[sync] 求婚命令发送异常", e);
                return false;
            }
        }

        private static void Notify(bool ok, string reason, Action<bool, string> done)
        {
            string text = ok
                ? (string.IsNullOrEmpty(reason) ? "婚事成了。" : reason)
                : (string.IsNullOrEmpty(reason) ? "婚事没成（服务端没有给原因）。" : reason);
            try
            {
                InformationManager.DisplayMessage(new InformationMessage(text));
            }
            catch (Exception e)
            {
                Log.Error("[sync] 婚事回执显示失败", e);
            }

            Log.Info("[sync] 婚事回执 ok=" + ok + " reason=" + reason);
            if (done != null)
            {
                try
                {
                    done(ok, text);
                }
                catch (Exception e)
                {
                    Log.Error("[sync] 婚事回执回调失败", e);
                }
            }
        }

        private static bool HasLivingSpouse(Hero hero)
        {
            try
            {
                Hero spouse = Polygamy.GetSpouseRaw(hero);
                return spouse != null && spouse.IsAlive;
            }
            catch
            {
                return false;
            }
        }
    }
}
