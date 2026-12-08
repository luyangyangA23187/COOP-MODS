using CoopBridge;
using System;
using System.Collections.Generic;
using CoopBridge.Sync;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;

namespace MultipleFix
{
    /// <summary>物品栏由 Coop roster 同步管理，这里再扣还就是双倍记账。
    /// Equipment.set_Item 的结构体数组写入是 stelem.any，Coop 逐槽补丁拦不到，必须补发权威整包。</summary>
    internal static class EquipmentServer
    {
        private static bool _installed;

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

            ItemRoster bag = hero.PartyBelongedTo == null || hero.PartyBelongedTo.Party == null
                ? null
                : hero.PartyBelongedTo.Party.ItemRoster;
            string validationError;
            try
            {
                validationError = ValidateRequest(live, parsed, resolved, bag);
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 装备请求预校验失败：" + heroId + " "
                    + e.GetType().Name + ": " + e.Message);
                return "装备校验失败，这次没有改";
            }
            if (!string.IsNullOrEmpty(validationError))
            {
                Log.Warn("[equip] 拒绝装备请求：英雄=" + heroId + " 原因=" + validationError);
                return validationError;
            }

            int changed = 0;
            int kept = 0;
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
                        // 服务端 MBObjectManager 里没有该物品/词缀（典型：客户端造的 `Created_N` modifier）：原样保留这一槽，绝不能当空槽擦掉。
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

                    // 走原版入口写服务端内存不会触发 Coop 逐槽广播（拦 stelem.ref，结构体数组写是 stelem.any），跨端同步靠下面补发的权威整包。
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

                EquipmentProtectionFeature.BroadcastAuthoritativeEquipment(hero, "equip.set");
            }

            if (changed == 0 && kept > 0)
            {
                EquipmentProtectionFeature.BroadcastAuthoritativeEquipment(hero, "equip.set.rejected");
                Log.Warn("[equip] 装备请求没有任何槽位可应用：英雄=" + heroId
                    + " 保留槽=" + kept);
                return "装备变更未应用：服务端无法解析请求中的物品或词缀";
            }

            Log.Info("[equip] 服务端已应用装备：" + hero.Name + "(" + heroId + ")"
                + " slots=" + changed
                + (kept > 0 ? " 保留槽=" + kept + "（服务端没有那件物品，按原样留着）" : string.Empty)
                + (hero.PartyBelongedTo == null ? " party=<无队伍>" : " party=" + hero.PartyBelongedTo.Name));

            return null;
        }

        internal static string ValidateRequest(Equipment[] live, EquipmentElement[][] requested,
            bool[] resolved, ItemRoster bag)
        {
            if (live == null || requested == null
                || live.Length < EquipmentSpec.KindCount || requested.Length < EquipmentSpec.KindCount)
            {
                return "装备数据不完整";
            }
            for (int kind = 0; kind < EquipmentSpec.KindCount; kind++)
            {
                if (requested[kind] == null || requested[kind].Length < Equipment.EquipmentSlotLength)
                {
                    return "装备数据不完整";
                }
            }

            Dictionary<string, long> currentCounts = new Dictionary<string, long>(StringComparer.Ordinal);
            for (int kind = 0; kind < EquipmentSpec.KindCount; kind++)
            {
                Equipment equipment = live[kind];
                if (equipment == null)
                {
                    continue;
                }
                for (int slot = 0; slot < Equipment.EquipmentSlotLength; slot++)
                {
                    AddCount(currentCounts, equipment.GetEquipmentFromSlot((EquipmentIndex)slot), 1);
                }
            }

            Dictionary<string, long> desiredCounts = new Dictionary<string, long>(StringComparer.Ordinal);
            for (int kind = 0; kind < EquipmentSpec.KindCount; kind++)
            {
                Equipment equipment = live[kind];
                for (int slot = 0; slot < Equipment.EquipmentSlotLength; slot++)
                {
                    EquipmentElement oldElement = equipment == null
                        ? default(EquipmentElement)
                        : equipment.GetEquipmentFromSlot((EquipmentIndex)slot);
                    int index = kind * Equipment.EquipmentSlotLength + slot;
                    bool keep = resolved != null
                        && (index >= resolved.Length || !resolved[index]);
                    EquipmentElement newElement = keep ? oldElement : requested[kind][slot];
                    if (!EquipmentSpec.SameElement(oldElement, newElement)
                        && !IsLegalForSlot((EquipmentIndex)slot, newElement.Item))
                    {
                        return "装备请求包含不能放入该槽位的物品";
                    }
                    AddCount(desiredCounts, newElement, 1);
                }
            }

            // 总量不变的清槽是跨槽移动；只有真实减少装备数量时才要求旧物已回背包。
            for (int kind = 0; kind < EquipmentSpec.KindCount; kind++)
            {
                Equipment equipment = live[kind];
                if (equipment == null)
                {
                    continue;
                }
                for (int slot = 0; slot < Equipment.EquipmentSlotLength; slot++)
                {
                    EquipmentElement oldElement = equipment.GetEquipmentFromSlot((EquipmentIndex)slot);
                    if (oldElement.Item == null)
                    {
                        continue;
                    }
                    int index = kind * Equipment.EquipmentSlotLength + slot;
                    bool keep = resolved != null
                        && (index >= resolved.Length || !resolved[index]);
                    EquipmentElement newElement = keep ? oldElement : requested[kind][slot];
                    if (newElement.Item != null)
                    {
                        continue;
                    }

                    string key = ElementKey(oldElement);
                    long current = currentCounts[key];
                    long desired;
                    desiredCounts.TryGetValue(key, out desired);
                    if (desired < current && !ItemInBag(bag, oldElement))
                    {
                        return "装备变更未应用：卸下的物品尚未回到部队背包";
                    }
                }
            }
            return null;
        }

        private static bool IsLegalForSlot(EquipmentIndex slot, ItemObject item)
        {
            if (item == null)
            {
                return true;
            }
            InventoryScreenHelper.InventoryItemType type =
                InventoryScreenHelper.GetInventoryItemTypeOfItem(item);
            switch (slot)
            {
                case EquipmentIndex.WeaponItemBeginSlot:
                case EquipmentIndex.Weapon1:
                case EquipmentIndex.Weapon2:
                case EquipmentIndex.Weapon3:
                    return type == InventoryScreenHelper.InventoryItemType.Weapon
                        || type == InventoryScreenHelper.InventoryItemType.Shield;
                case EquipmentIndex.NumAllWeaponSlots:
                    return type == InventoryScreenHelper.InventoryItemType.HeadArmor;
                case EquipmentIndex.Body:
                    return type == InventoryScreenHelper.InventoryItemType.BodyArmor;
                case EquipmentIndex.Leg:
                    return type == InventoryScreenHelper.InventoryItemType.LegArmor;
                case EquipmentIndex.Gloves:
                    return type == InventoryScreenHelper.InventoryItemType.HandArmor;
                case EquipmentIndex.Cape:
                    return type == InventoryScreenHelper.InventoryItemType.Cape;
                case EquipmentIndex.ArmorItemEndSlot:
                    return type == InventoryScreenHelper.InventoryItemType.Horse;
                case EquipmentIndex.HorseHarness:
                    return type == InventoryScreenHelper.InventoryItemType.HorseHarness;
                case EquipmentIndex.ExtraWeaponSlot:
                    return type == InventoryScreenHelper.InventoryItemType.Banner;
                default:
                    return false;
            }
        }

        private static void AddCount(Dictionary<string, long> counts, EquipmentElement element, int amount)
        {
            if (element.Item == null)
            {
                return;
            }
            string key = ElementKey(element);
            long current;
            counts.TryGetValue(key, out current);
            counts[key] = current + amount;
        }

        private static string ElementKey(EquipmentElement element)
        {
            string itemId = element.Item == null ? string.Empty : (element.Item.StringId ?? string.Empty);
            string modifierId = element.ItemModifier == null
                ? string.Empty
                : (element.ItemModifier.StringId ?? string.Empty);
            return itemId.Length + ":" + itemId + modifierId;
        }

        private static bool ItemInBag(ItemRoster roster, EquipmentElement element)
        {
            if (roster == null)
            {
                return false;
            }
            foreach (ItemRosterElement row in roster)
            {
                if (row.Amount <= 0 || !ReferenceEquals(row.EquipmentElement.Item, element.Item))
                {
                    continue;
                }
                EquipmentElement other = row.EquipmentElement;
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

        internal static bool ItemInBag(Hero hero, EquipmentElement element)
        {
            if (element.Item == null)
            {
                return true;
            }

            try
            {
                if (hero == null)
                {
                    Log.Warn("[equip] 清槽守恒检查拿不到英雄，按物品未回背包处理");
                    return false;
                }

                MobileParty party = hero.PartyBelongedTo;
                if (party == null || party.Party == null)
                {
                    // 无法确认物品已经回背包时不能放行，否则正好会把离队/异常状态里的装备吞掉。
                    Log.Warn("[equip] 清槽守恒检查拿不到部队：英雄=" + hero.StringId + "，按物品未回背包处理");
                    return false;
                }

                ItemRoster roster = party.Party.ItemRoster;
                if (roster == null)
                {
                    Log.Warn("[equip] 清槽守恒检查拿不到背包：英雄=" + hero.StringId + "，按物品未回背包处理");
                    return false;
                }

                return ItemInBag(roster, element);
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 清槽守恒检查读取背包失败："
                    + e.GetType().Name + ": " + e.Message + "，按物品未回背包处理");
                return false;
            }
        }
    }
}
