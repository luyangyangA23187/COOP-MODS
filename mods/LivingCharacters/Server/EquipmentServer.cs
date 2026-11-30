using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;

namespace LivingCharacters
{
    /// <summary>
    /// 服务端应用「装备覆盖」：把客户端声明的三套装备写进英雄。
    ///
    /// **只写装备槽，绝不碰物品栏。** 这一点在 2026-11-29 的审查里改正过：
    /// 原来这里按「服务端当前装备 vs 客户端声明」的差集扣/还物品栏，理由是"Coop 那条路没生效"。
    /// 但 Coop 处理 `TradeAttempted` 时，物品栏快照是**无条件**套到服务端的（两个人物的 roster
    /// 各自 `UpdateRosterWithData`），只有装备数据会按英雄静默跳过。也就是说 Coop 没生效的那个
    /// 场景里，物品栏**已经**扣过/还过了——我们再按差集来一遍就是双倍记账：
    /// 换上一件→背包多扣一件；换下一件→背包白还一件；审计还原时更是把「还原」当成一次交易来记账。
    ///
    /// 真正丢东西的形态也因此清楚了：物品从背包扣掉了、英雄槽位却没写 → 两头都没有。
    /// 我们只补写槽位，正好把它补回来，物品栏一个字都不用动。
    ///
    /// 物品栏的同步交给 Coop（它本来就会广播 roster 增量）；本类只保证「槽位 = 客户端声明的样子」。
    /// </summary>
    internal static class EquipmentServer
    {
        /// <summary>
        /// 服务端"最后已知良好"的装备（应用成功后按**实际写进去的样子**记下来）。
        ///
        /// 这是"装备被吞"的根治点：服务端是权威方，但除了我们，还有别人会写英雄装备——
        /// Coop 自己的 `UpdateEquipmentWithData`（别的客户端关背包时发来的整包快照）、
        /// 原版 `Hero.ResetEquipments()`（移出同伴时会重置装备）、以及各种我们没挂到的路径。
        /// 这些写入都是**静默**的（不掉装备栏、不通知玩家）。所以这里隔几秒对一遍账：
        /// 谁把它改掉了，就按记录还原，并广播给客户端。
        /// </summary>
        private static readonly Dictionary<string, string> Remembered =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private static int _lastAuditTick;
        private const int AuditIntervalMs = 3000;

        private static bool _resetHookTried;

        /// <summary>
        /// 「保护期」到期的 TickCount：账本刚给某个英雄补过装备时登记。
        ///
        /// 为什么需要（2026-11-29 实测）：客户端手里的装备可能是**旧**的（它没收到服务端的槽位更新），
        /// 玩家一关装备界面，客户端就把"空"推上来，我们照做就又把刚补的东西擦掉，
        /// 而且 `Apply` 会把擦过的样子记成新基准，审计也就不再还原了（棘轮）。
        /// 保护期内**拒绝任何会让装备变少的请求**，并说清原因；等客户端推上来的和现场一致
        /// （说明它已经刷新过了）就自动解除。
        /// </summary>
        private static readonly Dictionary<string, int> GuardedUntil =
            new Dictionary<string, int>(StringComparer.Ordinal);

        private const int DefaultGuardSeconds = 1200;

        /// <summary>
        /// 挂 `Hero.ResetEquipments` 前置：原版自己把装备重置掉时（唯一调用点是解雇漫游者同伴），
        /// 把这个英雄的基准一起作废。不这么做，审计会在 3 秒后把他原来的装备又套回去，
        /// 顺便按差集把模板装备塞进背包——既不是玩家想要的，也是白送一套装备。
        /// </summary>
        public static void Install()
        {
            if (_resetHookTried)
            {
                return;
            }
            _resetHookTried = true;

            try
            {
                MethodInfo target = CoopReflect.Method(typeof(Hero), "ResetEquipments", Type.EmptyTypes);
                MethodInfo prefix = typeof(EquipmentServer).GetMethod(
                    nameof(BeforeResetEquipments), BindingFlags.Static | BindingFlags.NonPublic);
                if (target == null || prefix == null)
                {
                    Log.Warn("[equip] 找不到 Hero.ResetEquipments（或自己的补丁方法），"
                        + "解雇同伴后服务端基准不会清（审计可能把装备变回来）");
                    return;
                }

                HarmonyHandle harmony = HarmonyHost.Create("LivingCharacters.EquipmentReset");
                harmony.Patch(target, prefix: prefix);
                Log.Info("[equip] Hero.ResetEquipments 已挂上（原版重置装备时作废服务端基准）");

                InstallOverwriteWatch();
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 装 ResetEquipments 补丁失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void BeforeResetEquipments(Hero __instance)
        {
            try
            {
                if (__instance != null)
                {
                    // 诊断：三套装备被换成模板（武器全空）的唯一来源就是这里，把调用栈打出来。
                    Log.Warn("[equip][诊断] 服务端 ResetEquipments 被调用：" + __instance.Name
                        + "(" + __instance.StringId + ")\n" + Environment.StackTrace);
                    Forget(__instance.StringId);
                }
            }
            catch (Exception e)
            {
                Log.Warn("[equip] ResetEquipments 前置失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>
        /// 诊断：`Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment(Equipment, Equipment)`
        /// 是「逐槽覆写、不返还旧物品」的那个公共入口（同伴转领主 / 成年 / 换国王 / 锻造订单都会走它）。
        /// 只要目标是某个我们记过的英雄，就打调用栈。
        /// </summary>
        private static void InstallOverwriteWatch()
        {
            try
            {
                Type helper = null;
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length && helper == null; i++)
                {
                    helper = all[i] == null ? null : all[i].GetType("Helpers.EquipmentHelper", false);
                }
                if (helper == null)
                {
                    Log.Warn("[equip][诊断] 找不到 Helpers.EquipmentHelper，覆写诊断没挂上");
                    return;
                }

                MethodInfo target = helper.GetMethod("AssignHeroEquipmentFromEquipment",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                    null, new[] { typeof(Equipment), typeof(Equipment) }, null);
                MethodInfo prefix = typeof(EquipmentServer).GetMethod(
                    nameof(BeforeAssignHeroEquipment), BindingFlags.Static | BindingFlags.NonPublic);
                if (target == null || prefix == null)
                {
                    Log.Warn("[equip][诊断] AssignHeroEquipmentFromEquipment 形状对不上");
                    return;
                }

                HarmonyHandle harmony = HarmonyHost.Create("LivingCharacters.EquipmentOverwrite");
                harmony.Patch(target, prefix: prefix);
                Log.Info("[equip][诊断] AssignHeroEquipmentFromEquipment 监视已挂上");
            }
            catch (Exception e)
            {
                Log.Warn("[equip][诊断] 装覆写监视失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void BeforeAssignHeroEquipment(Equipment __0, Equipment __1)
        {
            try
            {
                string owner = RememberedOwnerOf(__1) ?? RememberedOwnerOf(__0);
                if (string.IsNullOrEmpty(owner))
                {
                    return;
                }
                Log.Warn("[equip][诊断] 有代码整包覆写 " + owner + " 的装备（AssignHeroEquipmentFromEquipment）\n"
                    + Environment.StackTrace);
            }
            catch (Exception e)
            {
                Log.Warn("[equip][诊断] 覆写监视失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>这一套 `Equipment` 是不是某个已知英雄身上那三套之一。</summary>
        private static string RememberedOwnerOf(Equipment equipment)
        {
            if (equipment == null || Remembered.Count == 0)
            {
                return null;
            }
            foreach (string heroId in Remembered.Keys)
            {
                Hero hero = HeroLookup.Find(heroId);
                if (hero == null)
                {
                    continue;
                }
                if (ReferenceEquals(equipment, hero.BattleEquipment)
                    || ReferenceEquals(equipment, hero.CivilianEquipment)
                    || ReferenceEquals(equipment, hero.StealthEquipment))
                {
                    return heroId;
                }
            }
            return null;
        }

        /// <summary>对一个英雄做一次"对不对得上"的对账（返回 true 表示动过手）。</summary>
        public static bool AuditHero(string heroId)
        {
            string wanted;
            if (string.IsNullOrEmpty(heroId) || !Remembered.TryGetValue(heroId, out wanted))
            {
                return false;
            }

            Hero hero = HeroLookup.Find(heroId);
            if (hero == null || hero.IsDead)
            {
                Remembered.Remove(heroId);
                return false;
            }

            // 只在「有人管」的英雄上对账。英雄不在任何队伍里（被解雇后成了闲人、队伍已解散）
            // 或已经成了俘虏时，原版/Coop 改他装备都是正常流程——此时还原等于把装备变出来，
            // 顺手还会复制一份（解雇漫游者同伴会 `ResetEquipments()`，他的装备本来就不该回来）。
            if (hero.PartyBelongedTo == null && hero.PartyBelongedToAsPrisoner == null)
            {
                Remembered.Remove(heroId);
                Log.Info("[equip] 服务端审计：忘记 " + hero.Name + "(" + heroId
                    + ")，他不在任何队伍里了（装备基准随之作废）");
                return false;
            }

            string current = EquipmentSpec.Build(
                hero.BattleEquipment, hero.CivilianEquipment, hero.StealthEquipment);
            if (string.Equals(current, wanted, StringComparison.Ordinal))
            {
                return false;
            }

            Log.Warn("[equip] 服务端审计：" + hero.Name + "(" + heroId + ") 的装备被外部改动（现 "
                + CountItems(current) + " 件 / 记录 " + CountItems(wanted) + " 件），按记录还原");

            string reason = Apply(heroId, wanted);
            if (!string.IsNullOrEmpty(reason))
            {
                Log.Warn("[equip] 服务端审计还原失败：" + heroId + " - " + reason);
                return false;
            }

            // `Apply` 自己会按「实际写进去的样子」广播，这里不用再发一次。
            return true;
        }

        /// <summary>
        /// 服务端每帧由 <see cref="IpcBridge.TickServer"/> 调用（内部节流）。对全部记录过的英雄对一遍账。
        /// 打包成批是为了让 `Apply` 里的日志/广播成组出现。
        /// </summary>
        public static void Audit()
        {
            if (Remembered.Count == 0)
            {
                return;
            }

            int now = Environment.TickCount;
            if (unchecked(now - _lastAuditTick) < AuditIntervalMs)
            {
                return;
            }
            _lastAuditTick = now;

            List<string> ids = new List<string>(Remembered.Keys);
            for (int i = 0; i < ids.Count; i++)
            {
                try
                {
                    if (AuditHero(ids[i]))
                    {
                        LastAuditFixAt = now;
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("[equip] 服务端审计异常：" + ids[i] + " - " + e.GetType().Name + ": " + e.Message);
                }
            }
        }

        /// <summary>最近一次审计动手的时间（TickCount），供日志/诊断看。</summary>
        public static int LastAuditFixAt { get; private set; }

        private static int CountItems(string spec)
        {
            if (string.IsNullOrEmpty(spec))
            {
                return 0;
            }
            int count = 0;
            string[] parts = spec.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                string[] fields = parts[i].Split(':');
                if (fields.Length >= 3 && !string.IsNullOrEmpty(fields[2]) && fields[2] != "-")
                {
                    count++;
                }
            }
            return count;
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

            // 保护期：刚被账本补过装备的英雄，拒绝"变少"的请求（客户端手里是旧数据时会这样推）。
            string guard = CheckGuard(heroId, hero, parsed);
            if (guard != null)
            {
                return guard;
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
                        // 客户端写了物品/词缀 id，但服务端 `MBObjectManager` 里没有（典型：运行时打造的单手剑
                        // 或客户端造的 modifier，带的是客户端的 Created_N）。这里**原样保留**这一槽，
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

                    // 守恒闸门（2026-11-29，实测「武器又没了」）：把一件已经在身上的东西从槽里
                    // **清空**时，它必须已经在该部队的物品栏里（说明是玩家把它放回了背包）。
                    // 不在背包里就说明这件东西会凭空消失——客户端拿着旧数据推上来时正是这个形态。
                    // 这时保留原槽并记日志，宁可"这次换装没生效"，也不能把东西吞掉。
                    if (oldElement.Item != null && newElement.Item == null && !ItemInBag(hero, oldElement))
                    {
                        refused++;
                        Log.Warn("[equip] 拒绝清空装备槽：若被清掉的是 " + oldElement.Item.Name
                            + "（" + oldElement.Item.StringId + "），但它不在 "
                            + (hero.PartyBelongedTo == null ? "任何部队" : hero.PartyBelongedTo.Name)
                            + " 的物品栏里 —— 这会让它凭空消失，先留着。英雄=" + heroId);
                        continue;
                    }

                    // 只写槽位，不碰物品栏（见类注释：物品栏由 Coop 的 roster 同步负责，
                    // 我们这里再扣/还一次就是双倍记账）。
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

            string effective = EquipmentSpec.Build(
                hero.BattleEquipment, hero.CivilianEquipment, hero.StealthEquipment);

            // 记的是**实际写进去的样子**：解析不到、被保留的槽位不会进记录，
            // 否则审计会一直想写一件服务端根本没有的物品，白刷日志。
            Remembered[heroId] = effective;

            Log.Info("[equip] 服务端已应用装备：" + hero.Name + "(" + heroId + ")"
                + " slots=" + changed
                + (kept > 0 ? " 保留槽=" + kept + "（服务端没有那件物品，按原样留着）" : string.Empty)
                + (refused > 0 ? " 拒绝清空=" + refused + "（清掉会凭空消失，已拦住）" : string.Empty)
                + (hero.PartyBelongedTo == null ? " party=<无队伍>" : " party=" + hero.PartyBelongedTo.Name));

            // 广播**实际落地的样子**，不是请求原文：请求里可能有服务端解析不到的 id，
            // 直接转给客户端会让对方按空槽写掉（客户端 `ApplyLocal` 现在也会保留未解析槽，双保险）。
            if (changed > 0)
            {
                IpcBridge.BroadcastEquipment(heroId, effective);
            }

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

                // 逐行比：这一版 `ItemRoster.GetItemNumber` 只收 ItemObject，不收 EquipmentElement。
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

        /// <summary>给一个英雄上保护期（账本补装备之后调用）。</summary>
        public static void Protect(string heroId, int seconds)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return;
            }
            if (seconds <= 0)
            {
                seconds = DefaultGuardSeconds;
            }
            GuardedUntil[heroId] = unchecked(Environment.TickCount + seconds * 1000);
            Log.Info("[equip] 保护期已开：" + heroId + " " + seconds + " 秒内不接受会让装备变少的请求"
                + "（客户端还没刷新时不要跟着它把装备擦掉）");
        }

        /// <summary>
        /// 保护期检查：请求里的非空槽位比现场少 → 拒绝（并说明原因）；
        /// 不减少（说明客户端已经刷新到现场了）→ 解除保护。
        /// 返回 null 表示放行。
        /// </summary>
        private static string CheckGuard(string heroId, Hero hero, EquipmentElement[][] parsed)
        {
            int until;
            if (!GuardedUntil.TryGetValue(heroId, out until))
            {
                return null;
            }
            if (unchecked(Environment.TickCount - until) >= 0)
            {
                GuardedUntil.Remove(heroId);
                Log.Info("[equip] 保护期已到期：" + heroId);
                return null;
            }

            int requested = 0;
            int current = 0;
            Equipment[] live = { hero.BattleEquipment, hero.CivilianEquipment, hero.StealthEquipment };
            for (int kind = 0; kind < EquipmentSpec.KindCount; kind++)
            {
                Equipment equipment = live[kind];
                if (equipment == null)
                {
                    continue;
                }
                for (int slot = 0; slot < Equipment.EquipmentSlotLength; slot++)
                {
                    if (parsed[kind] != null && parsed[kind][slot].Item != null)
                    {
                        requested++;
                    }
                    if (equipment.GetEquipmentFromSlot((EquipmentIndex)slot).Item != null)
                    {
                        current++;
                    }
                }
            }

            if (requested >= current)
            {
                GuardedUntil.Remove(heroId);
                Log.Info("[equip] 保护期解除：" + heroId + "（客户端已和现场一致，请求 "
                    + requested + " 件 / 现场 " + current + " 件）");
                return null;
            }

            int remain = unchecked(until - Environment.TickCount) / 1000;
            Log.Warn("[equip] 拒绝会减少装备的请求：" + hero.Name + "(" + heroId + ") 请求 "
                + requested + " 件 < 现场 " + current + " 件（保护期还剩 " + remain
                + " 秒；多半是客户端还没刷新，重连客户端即可）");
            return "服务端刚给这个人补过装备，正在保护（还剩 " + remain
                + " 秒）。请先重连客户端，别在旧的装备界面上点完成。";
        }

        /// <summary>
        /// 把英雄**现在**的装备记成新基准并广播。
        /// 用于我们"主动"改了装备之后（`ItemLedger` 按清单补装备 / 手工修装备），
        /// 否则审计会把这次改动当成漂移、按旧记录还原回去。
        /// </summary>
        public static void Acknowledge(string heroId)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return;
            }

            Hero hero = HeroLookup.Find(heroId);
            if (hero == null || hero.IsDead)
            {
                return;
            }

            string spec = EquipmentSpec.Build(
                hero.BattleEquipment, hero.CivilianEquipment, hero.StealthEquipment);
            Remembered[heroId] = spec;

            try
            {
                if (hero.PartyBelongedTo != null)
                {
                    hero.PartyBelongedTo.Party.SetVisualAsDirty();
                }
            }
            catch
            {
                // ignore
            }

            IpcBridge.BroadcastEquipment(heroId, spec);
            Log.Info("[equip] 已按现场重新建档并广播：" + hero.Name + "(" + heroId + ")");
        }

        /// <summary>忘掉一个英雄的基准（原版自己重置装备的路径用，例如解雇漫游者同伴）。</summary>
        public static void Forget(string heroId)        {
            if (!string.IsNullOrEmpty(heroId) && Remembered.Remove(heroId))
            {
                Log.Info("[equip] 服务端基准作废：" + heroId + "（原版自己重置了装备）");
            }
        }

        /// <summary>换档 / 新开一局时清空（基准是内存态，不能跨战役用）。</summary>
        public static void Clear()
        {
            if (Remembered.Count > 0)
            {
                Log.Info("[equip] 清空服务端装备基准（" + Remembered.Count + " 个英雄）");
                Remembered.Clear();
            }
        }

        /// <summary>当前记着多少个英雄（诊断/自检用）。</summary>
        public static int Count
        {
            get { return Remembered.Count; }
        }
    }
}
