using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Inventory;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;

namespace MultipleFix
{
    /// <summary>
    /// 「装备装不上」诊断（临时工具，开关 = `debug_log`）。
    ///
    /// 症状：某个英雄在队伍界面点开装备 → 换装 → 点「完成」→ 关掉再打开又变回原样；
    /// 同一操作换别的英雄正常。要分清三种完全不同的失败点：
    ///
    ///   1. 装备写到了**另一个 CharacterObject 实例**上（队伍名单里那个一直是旧的），
    ///      于是提交消息里带的是旧装备，服务端永远收不到；
    ///   2. 写对了，但点完成时本地回滚（Coop 的 DoneLogic 前置）把槽位又抹掉了；
    ///   3. 数据都对，是服务端应用/回退时丢的（`ReconcilePurchases` 的 `TakeGained` 会清槽）。
    ///
    /// 挂两个点：
    ///   · `InventoryLogic.TransferItem` 前置：每次拖拽真正落地时，记下"谁收到了这件装备"
    ///     （StringId / 对象哈希 / 是不是队伍名单里那个对象）以及它当前的三套装备槽；
    ///   · `InventoryLogic.DoneLogic` 后置：点完成之后（此时 Coop 的前置已经回滚过了），记下
    ///     `InitialEquipmentCharacter`、队伍名单里对应条目、`Hero.Find` 拿到的 Hero，
    ///     三者的哈希与装备槽内容。
    ///
    /// 对照同一英雄的 `charHash` / `rosterHash` / `heroHash` 就能定案。最多 300 行，防刷屏。
    /// 只对客户端有意义（专用服务器没有库存界面），但补丁本身两端都能挂，服务器上不会触发。
    /// </summary>
    internal sealed class EquipTraceFeature : ModFeature
    {
        private const string HarmonyId = "MultipleFix.EquipTrace";
        private const string WatchHeroId = "Created_3851";
        private const int MaxLines = 300;

        private static bool _installed;
        private static bool _failed;
        private static int _lines;

        public override string Id
        {
            get { return "equip_trace"; }
        }

        /// <summary>
        /// 临时诊断：先不挂配置键（免得还要改 `fix_config.txt` 再重启一次），查完这段代码
        /// 和 SubModule 里的注册一起删掉。只对 `WatchHeroId` 打日志，且有 300 行上限。
        /// </summary>
        public override bool IsEnabled(Config cfg)
        {
            return true;
        }

        /// <summary>0Harmony 由 Coop 加载，可能比本模块晚，装不上就等下一轮。</summary>
        public override bool WaitsForLateAssembly
        {
            get { return true; }
        }

        public override bool TryEnable()
        {
            if (_installed || _failed)
            {
                return _installed;
            }

            MethodInfo transfer = CoopReflect.Method(typeof(InventoryLogic), "TransferItem");
            MethodInfo done = CoopReflect.Method(typeof(InventoryLogic), "DoneLogic");
            if (transfer == null || done == null)
            {
                _failed = true;
                Log.Error("[equiptrace] InventoryLogic.TransferItem/DoneLogic 找不到（transfer="
                    + (transfer != null) + " done=" + (done != null) + "），诊断关闭");
                return false;
            }

            HarmonyHandle handle = HarmonyHost.Create(HarmonyId);
            if (handle == null)
            {
                // 0Harmony 还没就绪，SubModule 会按 WaitsForLateAssembly 重试。
                return false;
            }

            MethodInfo before = CoopReflect.Method(typeof(EquipTraceFeature), nameof(BeforeTransferItem));
            MethodInfo after = CoopReflect.Method(typeof(EquipTraceFeature), nameof(AfterDoneLogic));
            if (before == null || after == null)
            {
                _failed = true;
                Log.Error("[equiptrace] 自己的补丁方法找不到了，诊断关闭");
                return false;
            }

            if (!handle.Patch(transfer, before, null))
            {
                _failed = true;
                Log.Error("[equiptrace] TransferItem 补丁打不上，诊断关闭");
                return false;
            }
            if (!handle.Patch(done, null, after))
            {
                _failed = true;
                Log.Error("[equiptrace] DoneLogic 补丁打不上，诊断关闭");
                return false;
            }

            _installed = true;
            Log.Info("[equiptrace] 诊断补丁已挂上（TransferItem 前置 + DoneLogic 后置），盯的英雄="
                + WatchHeroId);
            return true;
        }

        /// <summary>拖拽落地。`__args[0]` 是 `ref TransferCommand`（装箱后的值）。</summary>
        private static void BeforeTransferItem(InventoryLogic __instance, object[] __args)
        {
            try
            {
                if (__args == null || __args.Length == 0 || !(__args[0] is TransferCommand))
                {
                    return;
                }

                TransferCommand command = (TransferCommand)__args[0];
                CharacterObject character = command.Character;
                if (!IsWatchCharacter(character))
                {
                    return;
                }

                ItemObject item = command.ElementToTransfer.EquipmentElement.Item;
                ItemModifier modifier = command.ElementToTransfer.EquipmentElement.ItemModifier;

                Write("[equiptrace] transfer item=" + ItemId(item)
                    + " mod=" + (modifier == null ? "<null>" : modifier.StringId)
                    + " toSlot=" + command.ToEquipmentIndex
                    + " char=" + CharId(character)
                    + " charHash=" + ObjHash(character)
                    + " hero=" + HeroIdOf(character)
                    + " heroHash=" + ObjHash(character == null ? null : character.HeroObject)
                    + " isHero=" + (character != null && character.IsHero)
                    + " rosterSame=" + RosterHasSameInstance(__instance, character)
                    + " battleNow=" + Slots(character == null ? null : character.FirstBattleEquipment));
            }
            catch (Exception e)
            {
                Log.Warn("[equiptrace] transfer 记录失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>点「完成」之后（Coop 的前置已经把客户端回滚过了）。</summary>
        private static void AfterDoneLogic(InventoryLogic __instance)
        {
            try
            {
                CharacterObject initial = __instance == null ? null : __instance.InitialEquipmentCharacter;
                if (!IsWatchCharacter(initial))
                {
                    return;
                }

                Hero hero = FindHero(HeroIdOf(initial) ?? CharId(initial));

                Write("[equiptrace] done initial=" + CharId(initial)
                    + " initHash=" + ObjHash(initial)
                    + " isHero=" + (initial != null && initial.IsHero)
                    + " hero=" + HeroIdOf(initial)
                    + " ownerParty=" + (__instance.OwnerParty == null ? "<null>" : __instance.OwnerParty.StringId)
                    + " rosterCount=" + RosterCount(__instance)
                    + " battleNow=" + Slots(initial == null ? null : initial.FirstBattleEquipment));

                if (hero != null)
                {
                    Write("[equiptrace] lookup hero=" + CharId(hero.CharacterObject)
                        + " heroHash=" + ObjHash(hero)
                        + " charHash=" + ObjHash(hero.CharacterObject)
                        + " battle=" + Slots(hero.BattleEquipment));
                }
                else
                {
                    Write("[equiptrace] lookup hero=<null>（Hero.Find 找不到 " + CharId(initial) + "）");
                }

                WriteRosterLines(__instance, initial);
            }
            catch (Exception e)
            {
                Log.Warn("[equiptrace] done 记录失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void WriteRosterLines(InventoryLogic logic, CharacterObject initial)
        {
            try
            {
                if (logic == null || logic.OwnerParty == null || logic.OwnerParty.MemberRoster == null)
                {
                    Write("[equiptrace] roster=<null>（OwnerParty/MemberRoster 为空）");
                    return;
                }

                string wantedChar = CharId(initial);
                string wantedHero = HeroIdOf(initial);
                for (int i = 0; i < logic.OwnerParty.MemberRoster.Count; i++)
                {
                    CharacterObject character = logic.OwnerParty.MemberRoster.GetElementCopyAtIndex(i).Character;
                    if (character == null)
                    {
                        continue;
                    }

                    bool sameChar = string.Equals(CharId(character), wantedChar, StringComparison.Ordinal);
                    bool sameHero = !string.IsNullOrEmpty(wantedHero)
                        && string.Equals(HeroIdOf(character), wantedHero, StringComparison.Ordinal);
                    if (!sameChar && !sameHero)
                    {
                        continue;
                    }

                    Write("[equiptrace] roster[" + i + "] char=" + CharId(character)
                        + " charHash=" + ObjHash(character)
                        + " isHero=" + character.IsHero
                        + " heroObj=" + HeroIdOf(character)
                        + " heroObjHash=" + ObjHash(character.HeroObject)
                        + " sameAsInitial=" + ReferenceEquals(character, initial)
                        + " battle=" + Slots(character.FirstBattleEquipment));
                }
            }
            catch (Exception e)
            {
                Log.Warn("[equiptrace] roster 记录失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static Hero FindHero(string heroId)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return null;
            }

            try
            {
                Hero hero = Hero.Find(heroId);
                if (hero != null)
                {
                    return hero;
                }
            }
            catch
            {
                // 战役没就绪时 Hero.Find 可能抛，退到对象管理器。
            }

            try
            {
                Campaign campaign = Campaign.Current;
                if (campaign != null && campaign.CampaignObjectManager != null)
                {
                    return campaign.CampaignObjectManager.Find<Hero>(heroId);
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }

        private static bool IsWatchCharacter(CharacterObject character)
        {
            if (character == null)
            {
                return false;
            }
            string charId = CharId(character);
            string heroId = HeroIdOf(character);
            return string.Equals(charId, WatchHeroId, StringComparison.Ordinal)
                || string.Equals(heroId, WatchHeroId, StringComparison.Ordinal);
        }

        private static bool RosterHasSameInstance(InventoryLogic logic, CharacterObject character)
        {
            if (logic == null || logic.OwnerParty == null || character == null)
            {
                return false;
            }
            try
            {
                TroopRoster roster = logic.OwnerParty.MemberRoster;
                if (roster == null)
                {
                    return false;
                }
                for (int i = 0; i < roster.Count; i++)
                {
                    if (ReferenceEquals(roster.GetElementCopyAtIndex(i).Character, character))
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // ignore
            }
            return false;
        }

        private static int RosterCount(InventoryLogic logic)
        {
            try
            {
                if (logic != null && logic.OwnerParty != null && logic.OwnerParty.MemberRoster != null)
                {
                    return logic.OwnerParty.MemberRoster.Count;
                }
            }
            catch
            {
                // ignore
            }
            return -1;
        }

        private static string CharId(CharacterObject character)
        {
            if (character == null)
            {
                return "<null>";
            }
            return string.IsNullOrEmpty(character.StringId) ? "<empty>" : character.StringId;
        }

        private static string HeroIdOf(CharacterObject character)
        {
            if (character == null || character.HeroObject == null)
            {
                return null;
            }
            return character.HeroObject.StringId;
        }

        private static string ItemId(ItemObject item)
        {
            if (item == null)
            {
                return "<null>";
            }
            return string.IsNullOrEmpty(item.StringId) ? "<empty>" : item.StringId;
        }

        private static int ObjHash(object value)
        {
            return value == null ? 0 : RuntimeHelpers.GetHashCode(value);
        }

        private static string Slots(Equipment equipment)
        {
            if (equipment == null)
            {
                return "<null>";
            }

            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < Equipment.EquipmentSlotLength; i++)
            {
                if (i > 0)
                {
                    builder.Append(',');
                }
                EquipmentElement element = equipment.GetEquipmentFromSlot((EquipmentIndex)i);
                ItemObject item = element.Item;
                if (item == null)
                {
                    builder.Append('-');
                    continue;
                }
                builder.Append(ItemId(item));
                if (element.ItemModifier != null)
                {
                    builder.Append('~').Append(element.ItemModifier.StringId);
                }
            }
            return builder.ToString();
        }

        private static void Write(string line)
        {
            if (_lines >= MaxLines)
            {
                return;
            }
            _lines++;
            Log.Info(line);
        }
    }
}
