using System;
using System.Collections.Generic;
using System.Text;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace AffixLoot
{
    /// <summary>
    /// 附魔台的同步层：分解 / 一键分解 / 合成 / 附魔全部走 C 命令（client → server）。
    ///
    /// 为什么必须是命令而不是"客户端改完等同步"：Coop 只把**本机**的 ItemRoster 变更广播出去，
    /// 客户端自己删装备/扣宝石不会变成服务端权威状态，下一次 roster 对账就回弹。
    /// 所以客户端只发命令（不乐观写），服务端校验 + 提交，客户端收到回执才刷新界面。
    ///
    /// 归属：内核给的 req.Actor 在解析失败时会回落到客户端自报值（不可信），
    /// 所以这里自己用 SyncKernel.ResolveHeroId(req.Peer) 反查，再用**两段**纯判定确认：
    ///   ① 反查到的英雄必须等于请求里自报的 HeroId（CheckActor）；
    ///   ② 被操作的物品栏必须属于这个英雄本人的部队（CheckPartyOwner）。
    ///
    /// 幂等：内核按 actor|requestId 去重并缓存回执（重复包不会重放）。
    /// 同一玩家的两次不同 requestId 由 CommitGate 串行化：第二次一定看到第一次提交后的物品栏。
    /// </summary>
    internal static class EnchantSync
    {
        public const string KindDisenchant = "enchant.disenchant";
        public const string KindDisenchantAll = "enchant.disenchant_all";
        public const string KindUpgrade = "enchant.upgrade";
        public const string KindEnchant = "enchant.enchant";

        /// <summary>一次分解最多带多少件（要全拆走 enchant.disenchant_all，服务端自己扫背包）。</summary>
        public const int MaxItemsPerRequest = 512;

        /// <summary>服务端"校验 + 提交"的串行锁（见类注释的幂等一节）。</summary>
        private static readonly object CommitGate = new object();

        private static bool _installed;

        /// <summary>注册命令。两端都注册：服务端执行；客户端只登记不处理，免得收到别人的广播命令时刷"未注册"。</summary>
        public static void Install()
        {
            if (_installed)
            {
                return;
            }

            SyncKernel.On(KindDisenchant, HandleDisenchant);
            SyncKernel.On(KindDisenchantAll, HandleDisenchantAll);
            SyncKernel.On(KindUpgrade, HandleUpgrade);
            SyncKernel.On(KindEnchant, HandleEnchant);
            Log.Info("[enchant] 同步命令已注册: " + KindDisenchant + " / " + KindDisenchantAll
                + " / " + KindUpgrade + " / " + KindEnchant + " side=" + Env.Side);

            // 先订阅成功再置位：订阅要是抛了异常，下次调用还能补注册（别学旧卫星先置 flag 后订阅）。
            _installed = true;
        }

        // ── 客户端：发命令（只发，不改本地）──────────────────────────────
        public static bool RequestDisenchant(IList<EquipmentElement> elements)
        {
            if (elements == null || elements.Count == 0)
            {
                return false;
            }

            // "itemId|modifierId;itemId|modifierId;…"（id 只有字母数字下划线，不会撞分隔符）
            StringBuilder items = new StringBuilder();
            int count = 0;
            for (int i = 0; i < elements.Count; i++)
            {
                EquipmentElement element = elements[i];
                if (element.Item == null)
                {
                    continue;
                }

                if (count > 0)
                {
                    items.Append(';');
                }

                items.Append(element.Item.StringId);
                items.Append('|');
                items.Append(element.ItemModifier == null ? string.Empty : element.ItemModifier.StringId);
                count++;
            }

            if (count == 0)
            {
                return false;
            }

            string raw = items.ToString();
            return SendCommand(KindDisenchant, delegate(SyncWriter w)
            {
                w.Add(SyncKernel.LocalActor);
                w.Add(raw);
            });
        }

        /// <summary>一键分解：不带清单，服务端自己扫背包（几百件也不会把消息撑大）。</summary>
        public static bool RequestDisenchantAll()
        {
            return SendCommand(KindDisenchantAll, delegate(SyncWriter w)
            {
                w.Add(SyncKernel.LocalActor);
            });
        }

        /// <summary>合成：只发档位，比例与数量由服务端自己按配置算（客户端算的不作数）。</summary>
        public static bool RequestUpgrade(int level)
        {
            return SendCommand(KindUpgrade, delegate(SyncWriter w)
            {
                w.Add(SyncKernel.LocalActor);
                w.Add(level);
            });
        }

        /// <summary>附魔：客户端只把"换成哪条组合词缀"发过去，档位/物品组/宝石由服务端校验。</summary>
        public static bool RequestEnchant(string targetItemId, string oldModifierId, string newModifierId, int level)
        {
            return SendCommand(KindEnchant, delegate(SyncWriter w)
            {
                w.Add(SyncKernel.LocalActor);
                w.Add(targetItemId);
                w.Add(oldModifierId == null ? string.Empty : oldModifierId);
                w.Add(newModifierId);
                w.Add(level);
            });
        }

        private static bool SendCommand(string kind, Action<SyncWriter> fill)
        {
            bool sent = SyncKernel.Send(kind, null, fill, OnReply);
            if (!sent && !SyncKernel.Available)
            {
                // 内核未就绪时不会回调，这里补一句，否则界面上什么都没发生。
                EnchantBehavior.OnServerReply("提交失败：同步通道还没就绪（连上服务器后再试）。", false);
            }

            return sent;
        }

        /// <summary>回执（游戏线程）：成功显示服务端摘要，失败显示原因。全程不写本地状态。</summary>
        private static void OnReply(bool ok, string reason)
        {
            string text = string.IsNullOrEmpty(reason)
                ? (ok ? "已生效。" : "服务器没有给出原因，请重试。")
                : reason;
            EnchantBehavior.OnServerReply(text, ok);
        }

        // ── 服务端：校验 + 提交 ──────────────────────────────────────────
        private static void HandleDisenchant(SyncRequest req)
        {
            if (!Env.IsServer)
            {
                return;
            }

            try
            {
                if (req.Body != null && req.Body.Malformed)
                {
                    Reject(req, "请求格式不对。");
                    return;
                }

                string claimedHeroId = req.Body.Str();
                string rawItems = req.Body.Str();

                string error = CheckItems(rawItems, MaxItemsPerRequest);
                if (error != null)
                {
                    Reject(req, error);
                    return;
                }

                ItemRoster roster;
                error = ResolveRoster(req, claimedHeroId, out roster);
                if (error != null)
                {
                    Reject(req, error);
                    return;
                }

                List<EquipmentElement> elements;
                error = BuildElements(rawItems, out elements);
                if (error != null)
                {
                    Reject(req, error);
                    return;
                }

                string text;
                lock (CommitGate)
                {
                    if (!EnchantLogic.TryDisenchant(roster, elements, AffixLootApi.EnchantDisenchantYield,
                            out text, out error))
                    {
                        Reject(req, error);
                        return;
                    }
                }

                Accept(req, text);
            }
            catch (Exception e)
            {
                Fail(req, "服务端异常：" + e.Message, e);
            }
        }

        private static void HandleDisenchantAll(SyncRequest req)
        {
            if (!Env.IsServer)
            {
                return;
            }

            try
            {
                if (req.Body != null && req.Body.Malformed)
                {
                    Reject(req, "请求格式不对。");
                    return;
                }

                string claimedHeroId = req.Body.Str();
                ItemRoster roster;
                string error = ResolveRoster(req, claimedHeroId, out roster);
                if (error != null)
                {
                    Reject(req, error);
                    return;
                }

                string text;
                lock (CommitGate)
                {
                    if (!EnchantLogic.TryDisenchantAll(roster, AffixLootApi.EnchantDisenchantYield, out text, out error))
                    {
                        Reject(req, error);
                        return;
                    }
                }

                Accept(req, text);
            }
            catch (Exception e)
            {
                Fail(req, "服务端异常：" + e.Message, e);
            }
        }

        private static void HandleUpgrade(SyncRequest req)
        {
            if (!Env.IsServer)
            {
                return;
            }

            try
            {
                if (req.Body != null && req.Body.Malformed)
                {
                    Reject(req, "请求格式不对。");
                    return;
                }

                string claimedHeroId = req.Body.Str();
                int level = req.Body.Int();

                string error = CheckUpgradeLevel(level);
                if (error != null)
                {
                    Reject(req, error);
                    return;
                }

                ItemRoster roster;
                error = ResolveRoster(req, claimedHeroId, out roster);
                if (error != null)
                {
                    Reject(req, error);
                    return;
                }

                string text;
                lock (CommitGate)
                {
                    if (!EnchantLogic.TryUpgrade(roster, level, AffixLootApi.EnchantUpgradeRatio, out text, out error))
                    {
                        Reject(req, error);
                        return;
                    }
                }

                Accept(req, text);
            }
            catch (Exception e)
            {
                Fail(req, "服务端异常：" + e.Message, e);
            }
        }

        private static void HandleEnchant(SyncRequest req)
        {
            if (!Env.IsServer)
            {
                return;
            }

            try
            {
                if (req.Body != null && req.Body.Malformed)
                {
                    Reject(req, "请求格式不对。");
                    return;
                }

                string claimedHeroId = req.Body.Str();
                string targetItemId = req.Body.Str();
                string oldModifierId = req.Body.Str();
                string newModifierId = req.Body.Str();
                int level = req.Body.Int();

                if (string.IsNullOrEmpty(targetItemId) || string.IsNullOrEmpty(newModifierId))
                {
                    Reject(req, "附魔请求不完整。");
                    return;
                }

                string error = CheckEnchantLevel(level);
                if (error != null)
                {
                    Reject(req, error);
                    return;
                }

                ItemRoster roster;
                error = ResolveRoster(req, claimedHeroId, out roster);
                if (error != null)
                {
                    Reject(req, error);
                    return;
                }

                string text;
                lock (CommitGate)
                {
                    // EnchantLogic.Enchant 自己会再校验：物品存在、词缀存在且档位一致、
                    // 每条词缀都适合这件物品的组、装备还在背包、宝石够 —— 全过才提交。
                    if (!EnchantLogic.Enchant(roster, targetItemId, oldModifierId, newModifierId,
                            level, AffixLootApi.EnchantCostGems, out text, out error))
                    {
                        Reject(req, error);
                        return;
                    }
                }

                Accept(req, text);
            }
            catch (Exception e)
            {
                Fail(req, "服务端异常：" + e.Message, e);
            }
        }

        /// <summary>服务端解析"这笔请求是谁的"：对端 → 英雄 → 本人部队的物品栏。失败返回中文原因。</summary>
        private static string ResolveRoster(SyncRequest req, string claimedHeroId, out ItemRoster roster)
        {
            roster = null;

            // 服务端权威口径：对端 → 英雄 id。解析失败返回 null，绝不用请求里的 HeroId 当凭据。
            string peerHeroId = SyncKernel.ResolveHeroId(req.Peer);
            string error = CheckActor(peerHeroId, claimedHeroId);
            if (error != null)
            {
                Log.Warn("[enchant] 归属校验失败 kind=" + req.Kind + " req=" + (req.RequestId ?? "-")
                    + " 对端英雄=" + (peerHeroId ?? "null") + " 自报英雄=" + (claimedHeroId ?? "null"));
                return error;
            }

            Hero hero = null;
            try
            {
                hero = Hero.Find(peerHeroId);
            }
            catch (Exception e)
            {
                Log.Warn("[enchant] 按 id 找英雄失败 " + peerHeroId + ": " + e.Message);
            }

            if (hero == null)
            {
                return "找不到你的英雄（服务器上还没有这名玩家？）。";
            }

            MobileParty party = null;
            try
            {
                party = hero.PartyBelongedTo;
            }
            catch (Exception e)
            {
                Log.Warn("[enchant] 读英雄所在部队失败 " + peerHeroId + ": " + e.Message);
            }

            if (party == null)
            {
                return "找不到你的队伍（可能还没上地图）。";
            }

            error = CheckPartyOwner(hero.StringId, PartyOwnerId(party));
            if (error != null)
            {
                Log.Warn("[enchant] 队伍归属不符 kind=" + req.Kind + " 英雄=" + hero.StringId
                    + " 部队=" + SafePartyName(party) + " 队长=" + (PartyOwnerId(party) ?? "null"));
                return error;
            }

            try
            {
                roster = party.ItemRoster;
            }
            catch
            {
                roster = null;
            }

            if (roster == null)
            {
                return "找不到队伍物品栏。";
            }

            return null;
        }

        // ── 纯判定（离线自检直接反射调用，不碰游戏状态）──────────────────
        /// <summary>归属①：服务端反查到的英雄必须等于请求自报的 HeroId。返回 null 表示通过。</summary>
        internal static string CheckActor(string peerHeroId, string claimedHeroId)
        {
            if (string.IsNullOrEmpty(peerHeroId))
            {
                return "服务端没认出你的玩家身份（可能还没连上），已拒绝。";
            }

            if (string.IsNullOrEmpty(claimedHeroId))
            {
                return "请求里没有玩家身份，已拒绝。";
            }

            if (!string.Equals(peerHeroId, claimedHeroId, StringComparison.Ordinal))
            {
                return "只能操作自己的队伍（请求身份与连接身份不符）。";
            }

            return null;
        }

        /// <summary>归属②：物品栏所属部队必须是这个英雄本人的。返回 null 表示通过。</summary>
        internal static string CheckPartyOwner(string heroId, string partyOwnerId)
        {
            if (string.IsNullOrEmpty(partyOwnerId))
            {
                return "找不到你的队伍（可能还没上地图）。";
            }

            if (string.IsNullOrEmpty(heroId) || !string.Equals(heroId, partyOwnerId, StringComparison.Ordinal))
            {
                return "只能操作自己的队伍。";
            }

            return null;
        }

        /// <summary>请求里的物品清单形状校验（"itemId|modifierId;…"）。返回 null 表示通过。</summary>
        internal static string CheckItems(string raw, int maxItems)
        {
            List<string> lines = SplitItemLines(raw);
            if (lines.Count == 0)
            {
                return "没有选中任何装备。";
            }

            if (maxItems > 0 && lines.Count > maxItems)
            {
                return "一次最多拆 " + maxItems + " 件（要全拆请用「一键分解」）。";
            }

            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].IndexOf('|') <= 0)
                {
                    return "物品清单不合法（第 " + (i + 1) + " 项缺少物品 id）。";
                }
            }

            return null;
        }

        /// <summary>把 "a|b;c|" 拆成行（去空行/空白）。</summary>
        internal static List<string> SplitItemLines(string raw)
        {
            List<string> lines = new List<string>();
            if (string.IsNullOrEmpty(raw))
            {
                return lines;
            }

            string[] parts = raw.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string line = parts[i].Trim();
                if (line.Length > 0)
                {
                    lines.Add(line);
                }
            }

            return lines;
        }

        /// <summary>合成档位：要有这一档、也要有上一档。返回 null 表示通过。</summary>
        internal static string CheckUpgradeLevel(int level)
        {
            if (RarityTable.Get(level) == null)
            {
                return "宝石档位不对（第 " + level + " 档不存在）。";
            }

            if (RarityTable.Get(level + 1) == null)
            {
                return "已经是最高档宝石，合成不了。";
            }

            return null;
        }

        /// <summary>附魔/分解的宝石档位必须存在。返回 null 表示通过。</summary>
        internal static string CheckEnchantLevel(int level)
        {
            if (RarityTable.Get(level) == null)
            {
                return "宝石档位不对（第 " + level + " 档不存在）。";
            }

            return null;
        }

        // ── 服务端小工具 ────────────────────────────────────────────────
        private static string BuildElements(string rawItems, out List<EquipmentElement> elements)
        {
            elements = new List<EquipmentElement>();

            MBObjectManager manager = MBObjectManager.Instance;
            if (manager == null)
            {
                return "服务器还没加载好物品表。";
            }

            List<string> lines = SplitItemLines(rawItems);
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];
                int bar = line.IndexOf('|');
                if (bar <= 0)
                {
                    return "物品清单不合法（第 " + (i + 1) + " 项缺少物品 id）。";
                }

                string itemId = line.Substring(0, bar);
                string modifierId = bar + 1 < line.Length ? line.Substring(bar + 1) : string.Empty;

                ItemObject item = manager.GetObject<ItemObject>(itemId);
                if (item == null)
                {
                    return "找不到物品：" + itemId;
                }

                ItemModifier modifier = null;
                if (!string.IsNullOrEmpty(modifierId))
                {
                    modifier = manager.GetObject<ItemModifier>(modifierId);
                    if (modifier == null)
                    {
                        return "找不到词缀：" + modifierId;
                    }
                }

                elements.Add(new EquipmentElement(item, modifier));
            }

            return null;
        }

        private static string PartyOwnerId(MobileParty party)
        {
            if (party == null)
            {
                return null;
            }

            try
            {
                if (party.LeaderHero != null)
                {
                    return party.LeaderHero.StringId;
                }
            }
            catch
            {
                // 专用服务器上读 LeaderHero 可能抛
            }

            try
            {
                return party.Owner == null ? null : party.Owner.StringId;
            }
            catch
            {
                return null;
            }
        }

        private static string SafePartyName(MobileParty party)
        {
            try
            {
                return party == null || party.Name == null ? "?" : party.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }

        private static void Accept(SyncRequest req, string text)
        {
            string summary = string.IsNullOrEmpty(text) ? "已生效。" : text;
            req.Reply(true, summary);
            Log.Info("[enchant] 服务端应用 kind=" + req.Kind + " req=" + (req.RequestId ?? "-")
                + " actor=" + (req.Actor ?? "?") + " 结果=" + summary);
        }

        private static void Reject(SyncRequest req, string reason)
        {
            string text = string.IsNullOrEmpty(reason) ? "服务端拒绝了这笔操作。" : reason;
            req.Reply(false, text);
            Log.Warn("[enchant] 服务端拒绝 kind=" + req.Kind + " req=" + (req.RequestId ?? "-")
                + " actor=" + (req.Actor ?? "?") + " 原因=" + text);
        }

        private static void Fail(SyncRequest req, string reason, Exception e)
        {
            Log.Error("[enchant] " + reason, e);
            Reject(req, reason);
        }
    }
}
