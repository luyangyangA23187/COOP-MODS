using System;
using System.Reflection;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Inventory;
using TaleWorlds.Core;

namespace LivingCharacters
{
    /// <summary>
    /// 把「界面快照」刷新成现场状态。
    ///
    /// 根因（2026-11-29 定位）：`InventoryLogic` 里有一份 `CharacterEquipments`
    /// ——**打开界面那一刻**每个英雄的三套装备副本。它有两个用途：
    ///   1. `ResetLogic` 最后用它回滚（`PartyEquipment.ResetEquipment()` → `FillFrom` 到英雄身上）；
    ///   2. Coop 的 `DoneLogic` 前置发的 `TradeAttempted` 里带的就是**这份快照**，
    ///      服务端拿去 `UpdateEquipmentWithData` 整包覆写。
    ///
    /// 于是出现死循环：她的界面在你补装备**之前**就打开了（快照 = 空的 15 件）→ 我们
    /// 在服务端/客户端把装备补好（只改活对象，快照不动）→ 你一关界面，Coop 把**旧快照**
    /// 发给服务端 → 服务端被 15 件覆盖 → 审计 3 秒后还原 → 你再开再关，又来一次。
    /// 这就是「怎么修都会莫名其妙少东西」的真身。
    ///
    /// 这里在**关界面（非取消）的前一刻**把快照刷成现场，让 Coop 发出去的、以及它
    /// `ResetLogic` 回滚用的，都是真实状态。取消时**不刷**（取消本来就该还原）。
    /// </summary>
    internal static class EquipmentSnapshotSync
    {
        private static int _refreshed;
        private static int _lastLogTick;

        /// <summary>把当前打开的装备界面里的快照刷成现场。返回刷了多少个英雄。</summary>
        public static int RefreshOpenScreen()
        {
            try
            {
                if (!Env.IsCoopLoaded)
                {
                    return 0;
                }

                InventoryLogic logic = ActiveInventoryLogic();
                if (logic == null)
                {
                    return 0;
                }

                // `CharacterEquipments` 在私有嵌套类 `InventoryLogic.PartyEquipment` 上，
                // 由两个私有字段 `_partyInitialEquipment` / `_otherPartyInitialEquipment` 持有
                // （原版 `ResetLogic` 就是 `_partyInitialEquipment.ResetEquipment()`）。
                // 只能反射。
                _ownerField = _ownerField ?? typeof(InventoryLogic).GetField(
                    "_partyInitialEquipment", BindingFlags.Instance | BindingFlags.NonPublic);
                _otherField = _otherField ?? typeof(InventoryLogic).GetField(
                    "_otherPartyInitialEquipment", BindingFlags.Instance | BindingFlags.NonPublic);

                int refreshed = 0;
                RefreshedHolder holder = new RefreshedHolder();
                RefreshOne(_ownerField == null ? null : _ownerField.GetValue(logic), holder);
                RefreshOne(_otherField == null ? null : _otherField.GetValue(logic), holder);
                refreshed = holder.Count;

                if (refreshed > 0)
                {
                    _refreshed += refreshed;
                    int now = Environment.TickCount;
                    if (unchecked(now - _lastLogTick) >= 3000)
                    {
                        _lastLogTick = now;
                        Log.Info("[equip] 已把现场写回界面快照：" + refreshed + " 个英雄（累计 " + _refreshed
                            + " 次；避免 Coop 把关界面前的旧快照发给服务端）");
                    }
                }

                return refreshed;
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 刷新界面快照失败：" + e.GetType().Name + ": " + e.Message);
                return 0;
            }
        }

        private static FieldInfo _ownerField;
        private static FieldInfo _otherField;
        private static PropertyInfo _charEquipments;

        private sealed class RefreshedHolder
        {
            public int Count;
        }

        /// <summary>刷新一份 `PartyEquipment`（null 安全）。</summary>
        private static void RefreshOne(object partyEquipment, RefreshedHolder holder)
        {
            if (partyEquipment == null || holder == null)
            {
                return;
            }

            try
            {
                _charEquipments = _charEquipments ?? partyEquipment.GetType().GetProperty(
                    "CharacterEquipments", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (_charEquipments == null)
                {
                    return;
                }

                Dictionary<CharacterObject, Equipment[]> snapshot =
                    _charEquipments.GetValue(partyEquipment, null) as Dictionary<CharacterObject, Equipment[]>;
                if (snapshot == null || snapshot.Count == 0)
                {
                    return;
                }

                bool guard = CoopWriteGuard.Enter("SnapshotRefresh");
                try
                {
                    foreach (KeyValuePair<CharacterObject, Equipment[]> pair in snapshot)
                    {
                        CharacterObject character = pair.Key;
                        Equipment[] target = pair.Value;
                        if (character == null || target == null || target.Length < 3)
                        {
                            continue;
                        }

                        Equipment[] live =
                        {
                            character.FirstBattleEquipment,
                            character.FirstCivilianEquipment,
                            character.FirstStealthEquipment
                        };

                        int changed = 0;
                        for (int kind = 0; kind < 3; kind++)
                        {
                            if (target[kind] == null || live[kind] == null)
                            {
                                continue;
                            }
                            for (int slot = 0; slot < Equipment.EquipmentSlotLength; slot++)
                            {
                                EquipmentIndex index = (EquipmentIndex)slot;
                                EquipmentElement now = live[kind].GetEquipmentFromSlot(index);
                                EquipmentElement old = target[kind].GetEquipmentFromSlot(index);
                                if (EquipmentSpec.SameElement(now, old))
                                {
                                    continue;
                                }
                                target[kind].AddEquipmentToSlotWithoutAgent(index, now);
                                changed++;
                            }
                        }

                        if (changed > 0)
                        {
                            holder.Count++;
                        }
                    }
                }
                finally
                {
                    CoopWriteGuard.Exit(guard);
                }
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 刷新界面快照（单个）失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static InventoryLogic ActiveInventoryLogic()        {
            try
            {
                Game game = Game.Current;
                if (game == null || game.GameStateManager == null)
                {
                    return null;
                }
                InventoryState state = game.GameStateManager.ActiveState as InventoryState;
                return state == null ? null : state.InventoryLogic;
            }
            catch
            {
                return null;
            }
        }
    }
}
