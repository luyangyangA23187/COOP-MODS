using CoopBridge;
using System;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Inventory;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;

namespace MultipleFix
{
    /// <summary>Coop 未应用装备数据时才补交 equip.set；本地修改只是预览，权威值在服务端。
    /// 打开至关闭期间必须 Hold equip.auth，避免其他英雄整包覆盖未提交预览。</summary>
    internal static class EquipmentHook
    {
        private const string HarmonyId = "MultipleFix.EquipmentHook";

        private static bool _installed;
        private static bool _failed;
        private static int _lastWarnTick;

        private static readonly Dictionary<string, string> AtOpen =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private static bool _authorityHeld;

        internal static void ResetSession()
        {
            AtOpen.Clear();
            // SyncKernel.ResetSession 会清 Holds；这里不能在旧会话 Release 后应用旧文档。
            _authorityHeld = false;
        }

        public static bool TryInstall()
        {
            if (Env.IsServer)
            {
                // 专用服务器不加载 Gauntlet，客户端补丁一律不装。
                return false;
            }
            if (_installed || _failed)
            {
                return _installed;
            }

            try
            {
                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null)
                {
                    // 0Harmony 由 Coop 加载，可能晚一点；下次 tick 再试。
                    return false;
                }

                MethodInfo initialize = typeof(InventoryLogic).GetMethod(
                    "InitializeRosters", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo afterInitialize = typeof(EquipmentHook).GetMethod(
                    nameof(AfterInitializeRosters), BindingFlags.Static | BindingFlags.NonPublic);
                if (initialize == null || afterInitialize == null
                    || !harmony.Patch(initialize, null, afterInitialize, null))
                {
                    _failed = true;
                    Log.Error("[equip] InventoryLogic.InitializeRosters 补丁打不上，装备提交关闭", null);
                    return false;
                }

                // InventoryScreenHelper 在 Helpers 命名空间，版本间可能挪位置，按名字找类型。
                Type closeType = FindType("Helpers.InventoryScreenHelper")
                    ?? FindType("TaleWorlds.CampaignSystem.Inventory.InventoryScreenHelper");
                MethodInfo close = closeType == null
                    ? null
                    : closeType.GetMethod("CloseScreen", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                        null, new[] { typeof(bool) }, null);
                MethodInfo beforeClose = typeof(EquipmentHook).GetMethod(
                    nameof(BeforeCloseScreen), BindingFlags.Static | BindingFlags.NonPublic);
                if (close == null || beforeClose == null
                    || !harmony.Patch(close, beforeClose, null, null))
                {
                    _failed = true;
                    Log.Error("[equip] InventoryScreenHelper.CloseScreen 补丁打不上，装备提交关闭", null);
                    return false;
                }

                _installed = true;
                Log.Info("[equip] 装备提交补丁已挂上（开界面记现场 → 关界面把变过的英雄提交给服务端）");
                return true;
            }
            catch (Exception e)
            {
                _failed = true;
                Log.Error("[equip] 安装装备提交补丁失败", e);
                return false;
            }
        }

        /// <summary>只在没有基准时记：Coop 收到 roster 更新会调 Reset + InitializeRosters，每次都重记的话基准被一路刷新，
        /// 关界面时就永远看不出玩家改了什么。</summary>
        private static void AfterInitializeRosters(InventoryLogic __instance)
        {
            try
            {
                if (AtOpen.Count > 0 || __instance == null)
                {
                    return;
                }
                Capture(__instance.OwnerParty);
            }
            catch (Exception e)
            {
                AtOpen.Clear();
                ReleaseAuthorityHold();
                WarnThrottled("[equip] 记录开界面时的装备失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void BeforeCloseScreen(object[] __args)
        {
            bool cancel = __args != null && __args.Length > 0 && __args[0] is bool && (bool)__args[0];

            try
            {
                if (!cancel)
                {
                    SubmitChanged();
                }
            }
            catch (Exception e)
            {
                WarnThrottled("[equip] 关界面提交换装结果失败：" + e.GetType().Name + ": " + e.Message);
            }
            finally
            {
                AtOpen.Clear();
                ReleaseAuthorityHold();
            }
        }

        private static void ReleaseAuthorityHold()
        {
            if (!_authorityHeld)
            {
                return;
            }
            _authorityHeld = false;
            SyncKernel.Release(EquipmentAuthoritySync.DocKey);
        }

        private static void SubmitChanged()
        {
            if (AtOpen.Count == 0)
            {
                return;
            }
            if (!Env.IsCoopLoaded)
            {
                return;
            }

            int changed = 0;
            List<string> ids = new List<string>(AtOpen.Keys);
            for (int i = 0; i < ids.Count; i++)
            {
                string heroId = ids[i];
                Hero hero = HeroLookup.Find(heroId);
                if (hero == null || hero.IsDead)
                {
                    continue;
                }

                string now = EquipmentSpec.Build(
                    hero.BattleEquipment, hero.CivilianEquipment, hero.StealthEquipment);
                string before;
                if (!AtOpen.TryGetValue(heroId, out before)
                    || string.Equals(now, before, StringComparison.Ordinal))
                {
                    continue;
                }

                changed++;
                EquipmentCommands.Submit(heroId, now);
            }

            if (changed > 0)
            {
                Log.Info("[equip] 关界面：有 " + changed + " 个英雄的装备与开界面时不同，已提交 "
                    + SyncCommands.EquipSet);
            }
            else
            {
                Log.Debug("[equip] 关界面：没有英雄的装备发生变化，不发请求");
            }
        }

        private static void Capture(MobileParty party)
        {
            if (party == null)
            {
                return;
            }

            if (!_authorityHeld)
            {
                SyncKernel.Hold(EquipmentAuthoritySync.DocKey);
                _authorityHeld = true;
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

                string heroId = ResolveHeroId(character);
                if (string.IsNullOrEmpty(heroId))
                {
                    continue;
                }

                Hero hero = character.HeroObject;
                string spec = hero != null && !hero.IsDead
                    ? EquipmentSpec.Build(hero.BattleEquipment, hero.CivilianEquipment, hero.StealthEquipment)
                    : EquipmentSpec.Build(
                        character.FirstBattleEquipment,
                        character.FirstCivilianEquipment,
                        character.FirstStealthEquipment);
                AtOpen[heroId] = spec;
            }
        }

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
