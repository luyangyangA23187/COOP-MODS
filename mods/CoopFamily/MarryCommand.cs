using System;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.Library;

namespace CoopFamily
{
    /// <summary>
    /// 求婚 / 抢婚（C 车道：client → server 命令）。
    ///
    /// 为什么必须走命令：
    ///   · 客户端直接调 MarriageAction.Apply 会被 Coop 的 RomanceActionPatches 吞掉，
    ///     而且它根本不会再发请求（只对 ChangeRomanticStateAction 有 client→server 请求）；
    ///   · Coop 的 PlayerMarriageModelPatches 对「玩家 ↔ 玩家」的同性/近亲直接 __result=false，
    ///     这条硬否只能由服务端在自己的判定里翻案（FamilyMarriagePatches 的强制配对通道）。
    ///
    /// 判定全部在服务端（FamilyRules.EvaluateMarriageRequest），客户端只负责发一条命令、
    /// 把回执里的中文原因显示出来——客户端不做任何权威判定，也不改任何权威状态。
    /// </summary>
    internal static class MarryCommand
    {
        public const string RequestKind = "marry.request";
        public const string SeizeKind = "marry.seize";

        /// <summary>槽位：0=按现状自动（有正妻就纳妾），1=正妻，2=妾室。</summary>
        public const int SlotAuto = 0;
        public const int SlotPrimary = 1;
        public const int SlotConcubine = 2;

        private static bool _installed;

        public static bool Installed
        {
            get { return _installed; }
        }

        /// <summary>OnSubModuleLoad 调一次：服务端注册两个命令处理器。</summary>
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

        // ── 服务端：处理命令 ───────────────────────────────────────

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
                int gold = req.Body.Int(0);
                if (req.Body.Malformed || string.IsNullOrEmpty(targetId))
                {
                    req.Reply(false, "请求格式损坏，请重试。");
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

        /// <summary>
        /// 服务端落地：先开强制配对通道（翻案 Coop 对玩家↔玩家的同性/近亲硬否），
        /// 再调原版入口 MarriageAction.Apply —— 这是 Coop 有补丁的路径，
        /// 后面的家族/军团/关系变化都会按 Coop 的方式各自复制。
        /// </summary>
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
            // 谁是「保留正妻槽位」的那一位由 PolygamyPatches 的 ChooseAnchor 决定，与先后无关。
            FamilyMarriagePatches.BeginForcedPair(actor, target);
            try
            {
                MarriageAction.Apply(target, actor);
            }
            finally
            {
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

            // 配偶拓扑变了：整份文档立刻广播（含被影响的对方、前妻、前夫）
            SpouseSync.PublishAll("marry");
            return true;
        }

        // ── 客户端：发命令 ─────────────────────────────────────────

        /// <summary>
        /// 客户端发起求婚/抢婚。返回 false = 根本没发出去（调用方可以退回别的通道）。
        /// done(ok, message) 在游戏线程回调：ok 时 message 是服务端的成功文案，
        /// 失败时是玩家能看懂的中文原因。
        /// </summary>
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
