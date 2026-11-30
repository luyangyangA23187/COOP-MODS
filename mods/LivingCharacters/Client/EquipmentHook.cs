using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Inventory;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;

namespace LivingCharacters
{
    /// <summary>
    /// 装备同步的客户端补丁：把「队伍界面里换装」这件事接上我们自己的通道。
    ///
    /// 背景：Coop 原生的装备同步是 `InventoryLogic.DoneLogic` 前置里拼 `CharacterIdEquipmentsData`
    /// 发给服务端。某些英雄那份数据会静默丢（名单里的 `CharacterObject` 与 `Hero` 不是同一个
    /// 对象 / `IsHero` 为假时，`AddHeroEquipmentData` 直接 return），表现就是"界面里换上了，
    /// 点完成就回滚，服务端永远没有"。
    ///
    /// 这里挂这几个点：
    ///   · `InventoryLogic.TransferItem` 前置：只记"这个英雄动过装备"，**真正读装备放到下一帧**
    ///     （`FlushDirty`）。原因有两个：`TransferItem` 换装时会递归调用自己（内层先返回），
    ///     而且真正往槽里写东西的是随后 `OnAfterTransfer` 派发出去的 UI 回调，
    ///     在 `TransferItem` 的后置里读到的还是**操作前**的样子；
    ///   · `InventoryLogic.Reset` 前置：关界面（完成）时在回滚**之前**把现场抄成基准；
    ///   · `InventoryLogic.Reset` 后置：回滚之后按基准重套 + 提交给服务端；
    ///   · `InventoryScreenHelper.CloseScreen` 前置：记下这次关界面是不是"取消"；
    ///   · `InitializeRosters` 后置 / Coop `UpdateEquipmentWithData` 后置：界面开没开、
    ///     Coop 刚写了谁的装备。
    ///
    /// 为什么基准在关界面时抄现场：Coop 的 `DoneLogic` 前置会在发布消息后**把本地回滚**
    /// （`RestoreInventoryBackup` + `Reset(true)`），完成那一刻读到的已经是旧装备了。
    /// </summary>
    internal static class EquipmentHook
    {
        private const string HarmonyId = "LivingCharacters.EquipmentSync";

        private static bool _installed;
        private static bool _failed;
        private static int _lastWarnTick;

        /// <summary>这一帧里被动过装备的英雄（`TransferItem` 前置登记，下一帧读终态）。</summary>
        private static readonly List<string> Dirty = new List<string>(8);

        /// <summary>正在关这个界面（`CloseScreen` 打过标记）。只有关界面这一下才做「以现场为准」的提交，
        /// 平时 `Reset(false)`（收到网络更新后的安全重置、屠宰等）不参与，免得把服务端刚否掉的改动又复活。</summary>
        private static bool _closing;

        /// <summary>这次关界面是不是「取消」。</summary>
        private static bool _closingCancel;

        public static bool TryInstall()
        {
            if (Env.IsServer)
            {
                // 双端同一份 DLL（运行时按端分流）：专用服务器不加载 Gauntlet，
                // 客户端 UI 补丁一律不装，避免在服务器上白跑反射。
                return false;
            }
            if (_installed || _failed)
            {
                return _installed;
            }

            try
            {
                MethodInfo transfer = typeof(InventoryLogic).GetMethod(
                    "TransferItem", BindingFlags.Instance | BindingFlags.NonPublic);
                if (transfer == null)
                {
                    _failed = true;
                    Log.Error("[equip] InventoryLogic.TransferItem 形状对不上，装备同步关闭", null);
                    return false;
                }

                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null)
                {
                    // 0Harmony 由 Coop 加载，可能晚一点；下次 tick 再试。
                    return false;
                }

                MethodInfo before = typeof(EquipmentHook).GetMethod(
                    nameof(BeforeTransferItem), BindingFlags.Static | BindingFlags.NonPublic);
                if (before == null
                    || !harmony.Patch(transfer, before, null, null))
                {
                    _failed = true;
                    Log.Error("[equip] TransferItem 补丁打不上，装备同步关闭", null);
                    return false;
                }

                // 回滚点：`InventoryLogic.Reset` 会把「打开界面时的装备快照」再写回英雄身上
                // （原版 `ResetLogic` → `PartyEquipment.ResetEquipment()`），这是"点完成就没了"、
                // 以及"脱下来的装备又回到手上"的直接来源。
                //
                // 前置：在回滚**之前**把现场（玩家最终拖成的样子）抄下来当基准。这一步不依赖
                // `TransferItem` 抓得快照——右键卸下、批量换装这些不经过它的路径也能覆盖。
                // 后置：回滚写完之后立刻把这份基准重套回去并提交给服务端。
                MethodInfo reset = typeof(InventoryLogic).GetMethod(
                    "Reset", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(bool) }, null);
                MethodInfo beforeReset = typeof(EquipmentHook).GetMethod(
                    nameof(BeforeReset), BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo afterReset = typeof(EquipmentHook).GetMethod(
                    nameof(AfterReset), BindingFlags.Static | BindingFlags.NonPublic);
                if (reset != null && beforeReset != null && afterReset != null
                    && !harmony.Patch(reset, beforeReset, afterReset, null))
                {
                    Log.Warn("[equip] 回滚点（InventoryLogic.Reset）补丁打不上：关界面时仍会短暂看到旧装备");
                }

                // 取消要能区分出来：取消时 Coop 也会走 Reset(true)，不能把玩家取消掉的改动再套回去。
                // `InventoryScreenHelper` 在 `Helpers` 命名空间，版本间可能挪位置，按名字找类型。
                Type closeType = FindType("Helpers.InventoryScreenHelper")
                    ?? FindType("TaleWorlds.CampaignSystem.Inventory.InventoryScreenHelper");
                MethodInfo close = closeType == null
                    ? null
                    : closeType.GetMethod("CloseScreen", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                        null, new[] { typeof(bool) }, null);
                MethodInfo beforeClose = typeof(EquipmentHook).GetMethod(
                    nameof(BeforeCloseScreen), BindingFlags.Static | BindingFlags.NonPublic);
                if (close != null && beforeClose != null
                    && !harmony.Patch(close, beforeClose, null, null))
                {
                    Log.Warn("[equip] CloseScreen 补丁打不上：取消操作的判定会退回默认（当完成处理）");
                }

                _installed = true;

                // 界面开着期间：任何 Coop 自己写的装备都要被我们立刻盖回去（玩家正在挑，不能被服务端重置）。
                // 为此记两件事：界面开没开（`InitializeRosters` 后置）、Coop 刚写过没（`UpdateEquipmentWithData` 后置）。
                InstallScreenWatcher(harmony);

                // 原版自己把装备重置掉的路径（`Hero.ResetEquipments`，唯一调用点是解雇漫游者同伴）：
                // 那是玩家的意图，要把我们的基准一起忘掉，否则自愈/服务端审计会把装备又变出来。
                InstallForgetHook(harmony);

                // 诊断（2026-11-29「武器又没了」）：查是谁把她的装备整包覆写成模板。
                InstallFillFromWatch(harmony);

                Log.Info("[equip] 装备同步补丁已挂上（TransferItem 记脏 + 关界面抄现场 + 回滚后重套）");
                return true;
            }
            catch (Exception e)
            {
                _failed = true;
                Log.Error("[equip] 安装装备同步补丁失败", e);
                return false;
            }
        }

        /// <summary>
        /// `__args[0]` 是 `ref TransferCommand`（装箱后的值），只需要里面的 Character。
        /// 这里**只登记"这个英雄动过装备"**，真正读装备交给下一帧的 <see cref="FlushDirty"/>。
        ///
        /// 为什么不在后置里读：`TransferItem` 换装时会递归调用自己（先把目标槽里原有那件
        /// 转到背包，再写新件），内层返回时槽里是**中间态**；而"卸下"真正的清空发生在
        /// `OnAfterTransfer` 派发出去的 UI 回调里，比后置还晚。两件事都让后置读到操作前的样子，
        /// 于是 `LastGood` 永远比现场慢一步（这就是"脱下来又回到手上"的根）。
        /// 下一帧读就没有这些问题：那时 UI 回调早跑完了，槽位是终态。
        /// </summary>
        private static void BeforeTransferItem(object[] __args)
        {
            try
            {
                CharacterObject character = __args != null && __args.Length > 0 && __args[0] is TransferCommand
                    ? ((TransferCommand)__args[0]).Character
                    : null;
                if (character == null)
                {
                    return;
                }

                string heroId = ResolveHeroId(character);
                if (!string.IsNullOrEmpty(heroId) && !Dirty.Contains(heroId))
                {
                    Dirty.Add(heroId);
                }
            }
            catch (Exception e)
            {
                WarnThrottled("[equip] 记录换装角色失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>
        /// 每帧（游戏线程，在 `EquipmentSync.Tick` 之前）调用：把上一帧动过装备的英雄读一遍，
        /// 更新"最后已知良好"的基准。此时 UI 的 `AfterTransfer` 已经跑完，读到的就是玩家最终的样子。
        /// </summary>
        public static void FlushDirty()
        {
            if (Dirty.Count == 0)
            {
                return;
            }

            string[] ids = Dirty.ToArray();
            Dirty.Clear();

            for (int i = 0; i < ids.Length; i++)
            {
                try
                {
                    Hero hero = HeroLookup.Find(ids[i]);
                    if (hero == null || hero.IsDead)
                    {
                        continue;
                    }

                    EquipmentSync.Remember(ids[i], EquipmentSpec.Build(
                        hero.BattleEquipment, hero.CivilianEquipment, hero.StealthEquipment));
                }
                catch (Exception e)
                {
                    WarnThrottled("[equip] 抓装备快照失败：" + e.GetType().Name + ": " + e.Message);
                }
            }
        }

        /// <summary>
        /// 两个"状态灯"补丁，都不改任何数据：
        ///   · `InventoryLogic.InitializeRosters` 后置 → 界面开着（`ScreenOpen = true`）；
        ///   · Coop 的 `InventoryLogicInterface.UpdateEquipmentWithData` 后置 → 它刚写过装备，
        ///     之后 2.5 秒内如果装备对不上，就是我们该盖回去的（而不是玩家的改动）。
        /// 任一挂不上只写日志，退回旧的"最近有写入就修"判据。
        /// </summary>
        private static void InstallScreenWatcher(HarmonyHandle harmony)
        {
            try
            {
                MethodInfo init = typeof(InventoryLogic).GetMethod(
                    "InitializeRosters", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo afterInit = typeof(EquipmentHook).GetMethod(
                    nameof(AfterInitializeRosters), BindingFlags.Static | BindingFlags.NonPublic);
                if (init != null && afterInit != null
                    && !harmony.Patch(init, null, afterInit, null))
                {
                    Log.Warn("[equip] InitializeRosters 补丁打不上：界面开着的判定退回（仍按旧判据自愈）");
                }

                MethodInfo coopWrite = FindCoopEquipmentWrite();
                MethodInfo afterCoop = typeof(EquipmentHook).GetMethod(
                    nameof(AfterCoopEquipmentWrite), BindingFlags.Static | BindingFlags.NonPublic);
                if (coopWrite != null && afterCoop != null
                    && harmony.Patch(coopWrite, null, afterCoop, null))
                {
                    EquipmentSync.SetCoopHookInstalled(true);
                    Log.Info("[equip] Coop 装备写入打点已挂上（服务端回声会被立刻盖回玩家正在挑的样子）");
                }
                else
                {
                    Log.Warn("[equip] 找不到/挂不上 Coop 的 UpdateEquipmentWithData：自愈退回旧判据");
                }
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 装状态灯补丁失败： " + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>Coop 的 `InventoryLogicInterface.UpdateEquipmentWithData(MobileParty, Dictionary, Hero)`。</summary>
        private static MethodInfo FindCoopEquipmentWrite()
        {
            try
            {
                Type type = FindType("GameInterface.Services.Inventory.Interfaces.InventoryLogicInterface");
                if (type == null)
                {
                    return null;
                }

                MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo method = methods[i];
                    if (method.Name == "UpdateEquipmentWithData" && method.GetParameters().Length == 3)
                    {
                        return method;
                    }
                }
            }
            catch (Exception e)
            {
                WarnThrottled("[equip] 找 Coop 装备写入方法失败：" + e.Message);
            }
            return null;
        }

        private static void AfterInitializeRosters(InventoryLogic __instance)
        {
            EquipmentSync.SetScreenOpen(true);
        }

        /// <summary>
        /// Coop 的 `UpdateEquipmentWithData(MobileParty, Dictionary&lt;CharacterObject, Equipment[]&gt;, Hero)`
        /// 后置：按**这次被写的英雄**打点，而不是打一个全局时间戳。
        /// 全局时间戳的问题：任何人关一次背包都会给全队英雄打开 2.5 秒"这是 Coop 覆盖"窗口，
        /// 期间别的英雄的合法改动会被误判成漂移还原。
        /// </summary>
        private static void AfterCoopEquipmentWrite(object[] __args)
        {
            CharacterObject[] characters = null;

            try
            {
                if (__args != null && __args.Length > 1)
                {
                    Dictionary<CharacterObject, Equipment[]> data =
                        __args[1] as Dictionary<CharacterObject, Equipment[]>;
                    if (data != null && data.Count > 0)
                    {
                        characters = new CharacterObject[data.Count];
                        data.Keys.CopyTo(characters, 0);
                    }
                }
            }
            catch (Exception e)
            {
                WarnThrottled("[equip] 读 Coop 写入名单失败：" + e.GetType().Name + ": " + e.Message);
            }

            if (characters == null)
            {
                EquipmentSync.NoticeCoopWrite(null);
                return;
            }

            for (int i = 0; i < characters.Length; i++)
            {
                CharacterObject character = characters[i];
                string heroId = character == null ? null : ResolveHeroId(character);
                EquipmentSync.NoticeCoopWrite(heroId);
            }
        }

        /// <summary>
        /// `Hero.ResetEquipments()`：原版唯一调用点是解雇漫游者同伴，会把三套装备换成模板装备
        /// （旧物品既不进背包也不进队伍，直接消失）。这是**玩家的意图**，不能事后又还原回去，
        /// 所以先把我们的基准忘掉。
        /// </summary>
        private static void InstallForgetHook(HarmonyHandle harmony)
        {
            try
            {
                MethodInfo resetEquipments = typeof(Hero).GetMethod(
                    "ResetEquipments", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null, Type.EmptyTypes, null);
                MethodInfo before = typeof(EquipmentHook).GetMethod(
                    nameof(BeforeResetEquipments), BindingFlags.Static | BindingFlags.NonPublic);
                if (resetEquipments == null || before == null)
                {
                    Log.Warn("[equip] 找不到 Hero.ResetEquipments：解雇同伴后的装备基准不会清（自愈可能把装备套回去）");
                    return;
                }

                if (!harmony.Patch(resetEquipments, before, null, null))
                {
                    Log.Warn("[equip] Hero.ResetEquipments 补丁打不上：解雇同伴后的装备基准不会清");
                }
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
                    // 诊断：`Hero.ResetEquipments` 是"三套装备被换成模板（武器全空）"的唯一来源，
                    // 原版唯一调用点是解雇漫游者同伴。这里把调用栈打出来，谁清的她就一目了然。
                    Log.Warn("[equip][诊断] 客户端 ResetEquipments 被调用：" + Name(__instance)
                        + "(" + __instance.StringId + ")\n" + Environment.StackTrace);
                    EquipmentSync.Forget(__instance.StringId);
                }
            }
            catch (Exception e)
            {
                WarnThrottled("[equip] 清装备基准失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static string Name(Hero hero)
        {
            try
            {
                return hero.Name == null ? hero.StringId : hero.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }

        /// <summary>
        /// 诊断：`Equipment.FillFrom(Equipment)` 是 Coop 那两条整包覆写路径的落点
        /// （`InventoryLogicInterface.UpdateEquipmentWithData` 与
        /// `EquipmentAdjustmentHandler`）。只要被覆写的是我们正在盯的英雄的装备，就打调用栈。
        /// </summary>
        private static void InstallFillFromWatch(HarmonyHandle harmony)
        {
            try
            {
                MethodInfo fillFrom = typeof(Equipment).GetMethod(
                    "FillFrom", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null, new[] { typeof(Equipment) }, null);
                MethodInfo before = typeof(EquipmentHook).GetMethod(
                    nameof(BeforeFillFrom), BindingFlags.Static | BindingFlags.NonPublic);
                if (fillFrom == null || before == null)
                {
                    Log.Warn("[equip][诊断] 找不到 Equipment.FillFrom(Equipment)，整包覆写诊断没挂上");
                    return;
                }
                if (!harmony.Patch(fillFrom, before, null, null))
                {
                    Log.Warn("[equip][诊断] FillFrom 补丁打不上");
                }
            }
            catch (Exception e)
            {
                Log.Warn("[equip][诊断] 装 FillFrom 监视失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void BeforeFillFrom(Equipment __instance, Equipment __0)
        {
            try
            {
                if (__instance == null)
                {
                    return;
                }

                string heroId = EquipmentSync.WatchedOwnerOf(__instance);
                if (string.IsNullOrEmpty(heroId))
                {
                    return;
                }

                int from = __0 == null ? 0 : EquipmentSpec.Build(__0, null, null).Split(';').Length;
                Log.Warn("[equip][诊断] 本机有人整包覆写 " + heroId + " 的装备（来源 "
                    + (__0 == null ? "null" : "另一套") + "）\n" + Environment.StackTrace);
            }
            catch (Exception e)
            {
                WarnThrottled("[equip][诊断] FillFrom 监视失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>`InventoryScreenHelper.CloseScreen(bool fromCancel)`：记下这次关界面是不是"取消"。</summary>
        private static void BeforeCloseScreen(object[] __args)
        {
            try
            {
                bool cancel = __args != null && __args.Length > 0 && __args[0] is bool && (bool)__args[0];

                // 关界面（非取消）前，把 `InventoryLogic.CharacterEquipments`（开界面那一刻的快照）
                // 刷成现场——Coop 的 `DoneLogic` 前置发出去的 `TradeAttempted` 带的就是这份快照，
                // 不刷的话"开界面时她是空的 → 我们补好 → 你关界面"就会把空状态推给服务端。
                if (!cancel)
                {
                    EquipmentSnapshotSync.RefreshOpenScreen();
                }

                EquipmentSync.SetScreenOpen(false);
                _closing = true;
                _closingCancel = cancel;
            }
            catch (Exception e)
            {
                _closing = false;
                _closingCancel = false;
                WarnThrottled("[equip] 记录关界面标记失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>
        /// `InventoryLogic.Reset` 前置（回滚**之前**）：把队伍里每个英雄**当前**的三套装备抄成基准。
        /// 这里刻意"以现场为准"，不依赖 `TransferItem` 抓到每一次改动——右键卸下、批量换装、
        /// 或者别的模组直接改装备，只要关界面时现场是对的，就不会被回滚吃掉。
        /// </summary>
        private static void BeforeReset(InventoryLogic __instance)
        {
            try
            {
                if (!_closing || _closingCancel || __instance == null)
                {
                    return;
                }
                CaptureLive(__instance.OwnerParty);
            }
            catch (Exception e)
            {
                WarnThrottled("[equip] 关界面时抄现场失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>
        /// `InventoryLogic.Reset` 后置：原版刚把"打开界面时的装备"写回英雄。
        /// 完成 → 按刚才抄下来的现场重套 + 提交；取消 → 接受回滚结果（基准改成回滚后的样子）。
        ///
        /// **不是我们关的界面（`Reset(false)`）也要管**（2026-11-29 定位到的根因）：
        /// `ResetLogic` 最后一定会调 `_partyInitialEquipment.ResetEquipment()`，而它是
        /// `CharacterEquipments`（**打开界面那一刻的装备快照**）逐槽 `FillFrom` 回英雄身上。
        /// Coop 收到 roster 更新时会调 `Reset(false)`（`InventoryScreenRosterRefresher`），
        /// 于是"拿开界面时的旧快照把当前装备覆盖掉"——这就是玩着玩着武器突然没了、
        /// 而工程日志里只有一句"采纳外部改动 原 21 件 → 现 15 件"的原因。
        /// 这里按 `LastGood` 重套一遍（`HandleRollback` 会顺带提交给服务端）。
        /// </summary>
        private static void AfterReset(InventoryLogic __instance)
        {
            try
            {
                MobileParty party = __instance == null ? null : __instance.OwnerParty;

                if (!_closing)
                {
                    // Coop 的 `Reset(false)`（收到 roster 更新时的安全重置）：只把被旧快照覆盖掉的
                    // 英雄重套回去，不为没漂移的人发请求（这类重置很频繁）。
                    EquipmentSync.HandleRollback(party, false, false);
                    return;
                }

                bool canceled = _closingCancel;
                _closing = false;
                _closingCancel = false;
                EquipmentSync.SetScreenOpen(false);

                EquipmentSync.HandleRollback(party, canceled);
            }
            catch (Exception e)
            {
                WarnThrottled("[equip] 回滚后重套装备失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>把队伍里每个英雄当前的装备抄成基准（`LastGood`）。</summary>
        private static void CaptureLive(MobileParty party)
        {
            if (party == null)
            {
                return;
            }

            TroopRoster roster = party.MemberRoster;
            if (roster == null)
            {
                return;
            }

            for (int i = 0; i < roster.Count; i++)
            {
                CharacterObject character = roster.GetElementCopyAtIndex(i).Character;
                if (character == null || !character.IsHero)
                {
                    continue;
                }

                Hero hero = character.HeroObject;
                if (hero == null || hero.IsDead)
                {
                    continue;
                }

                string heroId = hero.StringId;
                if (string.IsNullOrEmpty(heroId))
                {
                    continue;
                }

                string spec = EquipmentSpec.Build(
                    character.FirstBattleEquipment,
                    character.FirstCivilianEquipment,
                    character.FirstStealthEquipment);

                EquipmentSync.Remember(heroId, spec);
            }
        }

        /// <summary>
        /// 从 CharacterObject 拿英雄 id。`HeroObject` 为空时退回 CharacterObject 自己的 StringId
        /// （两边同名），再确认本机确实能找到这个英雄，避免把普通兵种也发上去。
        /// </summary>
        private static string ResolveHeroId(CharacterObject character)
        {
            if (character.HeroObject != null && !string.IsNullOrEmpty(character.HeroObject.StringId))
            {
                return character.HeroObject.StringId;
            }

            string id = character.StringId;
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }
            return HeroLookup.Find(id) != null ? id : null;
        }

        /// <summary>按全名在已加载的程序集里找类型（`InventoryScreenHelper` 之类版本间会挪位置）。</summary>
        private static Type FindType(string fullName)
        {
            try
            {
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length; i++)
                {
                    Assembly asm = all[i];
                    if (asm == null)
                    {
                        continue;
                    }
                    Type type = asm.GetType(fullName, false);
                    if (type != null)
                    {
                        return type;
                    }
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }

        private static void WarnThrottled(string message)
        {
            int now = Environment.TickCount;
            if (unchecked(now - _lastWarnTick) < 5000)
            {
                return;
            }
            _lastWarnTick = now;
            Log.Warn(message);
        }
    }
}
