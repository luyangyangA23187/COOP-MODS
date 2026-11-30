using System;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;

namespace LivingCharacters
{
    /// <summary>
    /// 服务端应用装备变更（C 命令 equip.set 的服务端那一半）。
    ///
    /// 2026-12 改造后的定位：**只负责"把请求的样子写进英雄的装备槽"这一件事**。
    ///   · 不再自己广播：服务端经原版入口（Equipment.AddEquipmentToSlotWithoutAgent → 索引器
    ///     setter → _itemSlots 赋值）写槽位时，Coop 的 EquipmentCollectionPatches 会拦下发
    ///     ItemSlotsArrayUpdated，ItemSlotHandler 再 SendAll(NetworkUpdateItemSlots)，客户端自动应用。
    ///   · 不再维护"最后已知良好"基准、不再周期对账、不再有保护期闸门、不再挂
    ///     ResetEquipments/AssignHeroEquipmentFromEquipment 的补丁——那套影子状态是客户端零权威
    ///     之前的历史包袱，现在权威状态只有 Coop 同步下来的那一份。
    ///
    /// 仍然保留的校验（都不是对账，只是"这一次请求"的合法性）：
    ///   · 归属：请求者必须就是目标英雄本人，或者他所在部队的队长（EquipmentRules.CanEdit）；
    ///   · 守恒：把一件已经在身上的东西从槽里清空时，它必须已经在该部队的物品栏里，
    ///     否则这次清空会让物品凭空消失（客户端拿着旧数据推上来时就是这种形态）。
    ///
    /// 只写装备槽，绝不碰物品栏：物品栏由 Coop 的 roster 同步负责，这里再扣/还一次就是双倍记账。
    /// </summary>
    internal static class EquipmentServer
    {
        private static bool _installed;

        /// <summary>注册 equip.set（只在服务端；双端同一份 DLL，靠运行时判定分流）。可重复调用。</summary>
        public static void Install()
        {
            if (_installed || !Env.IsServer)
            {
                return;
            }
            _installed = true;

            SyncKernel.On(SyncCommands.EquipSet, Handle);
            Log.Info("[equip] 已注册同步命令 " + SyncCommands.EquipSet);
        }

        /// <summary>
        /// equip.set 的服务端入口（SyncKernel 在游戏线程里派发）。
        /// 请求体：heroId（目标英雄）、spec（三套装备的整份编码，见 EquipmentSpec）。
        /// </summary>
        private static void Handle(SyncRequest request)
        {
            if (request == null)
            {
                return;
            }

            SyncReader body = request.Body;
            string heroId = body == null ? null : body.Str();
            string spec = body == null ? null : body.Str();

            if (body == null || body.Malformed || string.IsNullOrEmpty(heroId))
            {
                Log.Warn("[sync] " + SyncCommands.EquipSet + " 请求体不完整，拒绝 req=" + request.RequestId);
                request.Reply(false, "装备数据不完整");
                return;
            }

            // 归属只看服务端自己解析出来的身份，绝不用客户端自称的 Actor 当凭据：
            // 内核在解析失败时会退回客户端填的 Actor，所以这里必须自己再严格判一次。
            string playerHeroId = SyncKernel.ResolveHeroId(request.Peer);
            if (string.IsNullOrEmpty(playerHeroId))
            {
                Log.Warn("[sync] " + SyncCommands.EquipSet + " 认不出请求者（peer→hero 解析失败），拒绝 req="
                    + request.RequestId + " target=" + heroId);
                request.Reply(false, "服务端认不出你是谁（会话还没就绪），这次没有改。");
                return;
            }

            Hero target = HeroLookup.Find(heroId);
            if (target == null)
            {
                // 先判存在再判归属：否则不存在的英雄会被当成越权，日志会误导。
                Log.Warn("[sync] " + SyncCommands.EquipSet + " 目标英雄不存在，拒绝 req="
                    + request.RequestId + " target=" + heroId);
                request.Reply(false, "服务端找不到这个英雄");
                return;
            }

            string partyLeaderHeroId = null;
            if (target.PartyBelongedTo != null && target.PartyBelongedTo.LeaderHero != null)
            {
                partyLeaderHeroId = target.PartyBelongedTo.LeaderHero.StringId;
            }

            if (!EquipmentRules.CanEdit(playerHeroId, heroId, partyLeaderHeroId))
            {
                Log.Warn("[sync] " + SyncCommands.EquipSet + " 归属校验不过：请求者=" + playerHeroId
                    + " 目标=" + heroId + " 目标队长=" + (partyLeaderHeroId ?? "<无>"));
                request.Reply(false, "这不是你队伍里的英雄，不能改他的装备。");
                return;
            }

            string reason = Apply(heroId, spec);
            if (!string.IsNullOrEmpty(reason))
            {
                request.Reply(false, reason);
                return;
            }

            request.Reply(true);
        }

        /// <summary>返回 null 表示已应用；否则是回给请求方的一句话。</summary>
        public static string Apply(string heroId, string spec)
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

            bool[] resolved;
            EquipmentElement[][] parsed = EquipmentSpec.Parse(spec, out resolved);
            if (parsed == null)
            {
                return "装备数据不完整";
            }

            Equipment[] live =
            {
                hero.BattleEquipment,
                hero.CivilianEquipment,
                hero.StealthEquipment
            };

            int changed = 0;
            int kept = 0;
            int refused = 0;
            for (int kind = 0; kind < EquipmentSpec.KindCount; kind++)
            {
                Equipment target = live[kind];
                if (target == null)
                {
                    continue;
                }

                for (int slot = 0; slot < Equipment.EquipmentSlotLength; slot++)
                {
                    if (resolved != null && slot + kind * Equipment.EquipmentSlotLength < resolved.Length
                        && !resolved[kind * Equipment.EquipmentSlotLength + slot])
                    {
                        // 客户端写了物品/词缀 id，但服务端 MBObjectManager 里没有（典型：运行时打造的单手剑
                        // 或客户端造的 modifier，带的是客户端的 Created_N）。这里原样保留这一槽，
                        // 绝不能当空槽擦掉，否则就是"装备被服务器吞了"。
                        kept++;
                        continue;
                    }

                    EquipmentIndex index = (EquipmentIndex)slot;
                    EquipmentElement oldElement = target.GetEquipmentFromSlot(index);
                    EquipmentElement newElement = parsed[kind][slot];
                    if (EquipmentSpec.SameElement(oldElement, newElement))
                    {
                        continue;
                    }

                    // 守恒闸门：把一件已经在身上的东西从槽里清空时，它必须已经在该部队的物品栏里
                    // （说明是玩家把它放回了背包）。不在背包里就说明这件东西会凭空消失，
                    // 这时保留原槽并记日志 —— 宁可"这次换装没生效"，也不能把东西吞掉。
                    if (oldElement.Item != null && newElement.Item == null && !ItemInBag(hero, oldElement))
                    {
                        refused++;
                        Log.Warn("[equip] 拒绝清空装备槽：若被清掉的是 " + oldElement.Item.Name
                            + "（" + oldElement.Item.StringId + "），但它不在 "
                            + (hero.PartyBelongedTo == null ? "任何部队" : hero.PartyBelongedTo.Name)
                            + " 的物品栏里 —— 这会让它凭空消失，先留着。英雄=" + heroId);
                        continue;
                    }

                    // 走原版入口（Equipment.AddEquipmentToSlotWithoutAgent → 索引器 setter）：
                    // Coop 的 transpiler 拦的就是这条赋值，服务端写完之后它会自动逐槽广播给客户端。
                    target.AddEquipmentToSlotWithoutAgent(index, newElement);
                    changed++;
                }
            }

            if (changed > 0)
            {
                try
                {
                    if (hero.PartyBelongedTo != null)
                    {
                        hero.PartyBelongedTo.Party.SetVisualAsDirty();
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("[equip] 服务端刷新部队外观失败：" + e.Message);
                }
            }

            Log.Info("[equip] 服务端已应用装备：" + hero.Name + "(" + heroId + ")"
                + " slots=" + changed
                + (kept > 0 ? " 保留槽=" + kept + "（服务端没有那件物品，按原样留着）" : string.Empty)
                + (refused > 0 ? " 拒绝清空=" + refused + "（清掉会凭空消失，已拦住）" : string.Empty)
                + (hero.PartyBelongedTo == null ? " party=<无队伍>" : " party=" + hero.PartyBelongedTo.Name));

            return null;
        }

        /// <summary>这件装备是不是已经在该英雄所在部队的物品栏里（=玩家把它放回了背包）。</summary>
        private static bool ItemInBag(Hero hero, EquipmentElement element)
        {
            if (element.Item == null)
            {
                return true;
            }

            try
            {
                MobileParty party = hero.PartyBelongedTo;
                if (party == null || party.Party == null)
                {
                    // 拿不到背包（俘虏/离队）就不拦，避免误伤。
                    return true;
                }

                ItemRoster roster = party.Party.ItemRoster;
                if (roster == null)
                {
                    return true;
                }

                // 逐行比：这一版 ItemRoster.GetItemNumber 只收 ItemObject，不收 EquipmentElement。
                // 物品同一对象 + 词缀同一对象（或同 StringId）才算"就是那一件"。
                foreach (ItemRosterElement row in roster)
                {
                    if (row.Amount <= 0)
                    {
                        continue;
                    }
                    EquipmentElement other = row.EquipmentElement;
                    if (!ReferenceEquals(other.Item, element.Item))
                    {
                        continue;
                    }
                    if (ReferenceEquals(other.ItemModifier, element.ItemModifier))
                    {
                        return true;
                    }

                    string a = other.ItemModifier == null ? null : other.ItemModifier.StringId;
                    string b = element.ItemModifier == null ? null : element.ItemModifier.StringId;
                    if (!string.IsNullOrEmpty(a) && a == b)
                    {
                        return true;
                    }
                }
                return false;
            }
            catch
            {
                return true;
            }
        }

        // ---- 兼容垫片（保留的唯一理由：别的文件还在调，而那些文件不归这次改造）----
        // ItemLedger 与 LivingCharactersBehavior 里各有一处调用。旧的"服务端基准 + 保护期"
        // 已经整体删掉（权威状态由 Coop 同步），所以这三个入口只剩空实现，等那两个文件
        // 下次重构时一并删掉调用点。

        /// <summary>旧 API：账本补完装备后"按现场重新建档并广播"。现在服务端写槽位由 Coop 自动广播，无需动作。</summary>
        public static void Acknowledge(string heroId)
        {
        }

        /// <summary>旧 API：给英雄上"禁止装备变少"的保护期。周期对账删掉后不再需要。</summary>
        public static void Protect(string heroId, int seconds)
        {
        }

        /// <summary>旧 API：换档时清空装备基准。基准已经不存在，无需动作。</summary>
        public static void Clear()
        {
        }
    }
}
