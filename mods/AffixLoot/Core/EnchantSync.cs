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
    /// Coop 只广播本机 ItemRoster 变更，客户端直写会在下次对账回弹，四种操作必须走 C 命令。
    /// 归属必须同时满足 ResolveHeroId(req.Peer) 等于自报 HeroId，且物品栏属于该英雄本人部队。
    /// 幂等由内核按 actor|requestId 去重，CommitGate 串行化同玩家请求。
    /// </summary>
    internal static class EnchantSync
    {
        public const string KindDisenchant = "enchant.disenchant";
        public const string KindDisenchantAll = "enchant.disenchant_all";
        public const string KindUpgrade = "enchant.upgrade";
        public const string KindEnchant = "enchant.enchant";

        /// <summary>清单必须限量以避免消息过大；全拆由服务端扫描背包。</summary>
        public const int MaxItemsPerRequest = 512;

        private static readonly object CommitGate = new object();

        private static bool _installed;

        /// <summary>客户端也必须登记命令，否则收到广播时会提示未注册。</summary>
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

            // 先订阅成功再置位：订阅抛异常时下次调用还能补注册。
            _installed = true;
        }

        public static bool RequestDisenchant(IList<EquipmentElement> elements)
        {
            if (elements == null || elements.Count == 0)
            {
                return false;
            }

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

        public static bool RequestDisenchantAll()
        {
            return SendCommand(KindDisenchantAll, delegate(SyncWriter w)
            {
                w.Add(SyncKernel.LocalActor);
            });
        }

        public static bool RequestUpgrade(int level)
        {
            return SendCommand(KindUpgrade, delegate(SyncWriter w)
            {
                w.Add(SyncKernel.LocalActor);
                w.Add(level);
            });
        }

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

        private static void OnReply(bool ok, string reason)
        {
            string text = string.IsNullOrEmpty(reason)
                ? (ok ? "已生效。" : "服务器没有给出原因，请重试。")
                : reason;
            EnchantBehavior.OnServerReply(text, ok);
        }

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

        internal static string CheckEnchantLevel(int level)
        {
            if (RarityTable.Get(level) == null)
            {
                return "宝石档位不对（第 " + level + " 档不存在）。";
            }

            return null;
        }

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
