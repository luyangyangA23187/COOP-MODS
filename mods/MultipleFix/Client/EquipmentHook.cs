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
    /// <summary>
    /// 装备的客户端补丁（只剩两个点，全部只读、不做任何本地写入）：
    ///
    ///   · InventoryLogic.InitializeRosters 后置：记下"开界面那一刻"队伍里每个英雄的三套装备；
    ///   · InventoryScreenHelper.CloseScreen 前置：把"关界面时与那一刻不同"的英雄，用一条
    ///     equip.set 提交给服务端（服务端校验归属后再写）。
    ///
    /// 为什么客户端不自己写：Coop 对 Equipment 的每个方法都做了 transpile
    /// （GenericPatches.ArrayAssignIntercept 拦 _itemSlots 的赋值），客户端分支直接 return，
    /// 本地写会被丢掉，然后由 Coop 自己的交易消息（TradeAttempted / UpdateEquipmentClients）
    /// 在服务端应用并广播回来。所以这里**不做乐观写、不做回滚重套、不做周期对账**：
    /// 客户端界面显示的就是 Coop 同步下来的权威值。
    ///
    /// 常规联机里这个提交多数时候是空操作：客户端"换装"的槽位写入被 Coop 丢掉了，装备根本
    /// 没变（变的是物品栏与 Coop 的交易基线），关界面时的现场与开界面时一致，于是不发请求；
    /// 真正落地的是 Coop 自己那条路。留着这个点是为了 Coop 那条路没生效时（它的补丁没装、
    /// 或者某次交易的装备数据被静默跳过）我们还能用一条 C 命令把现场补上去，
    /// 而不是像旧实现那样在客户端写、再靠对账互相打架。
    /// </summary>
    internal static class EquipmentHook
    {
        private const string HarmonyId = "MultipleFix.EquipmentHook";

        private static bool _installed;
        private static bool _failed;
        private static int _lastWarnTick;

        /// <summary>开界面那一刻的现场：heroId → 三套装备的整份编码。</summary>
        private static readonly Dictionary<string, string> AtOpen =
            new Dictionary<string, string>(StringComparer.Ordinal);

        internal static void ResetSession()
        {
            AtOpen.Clear();
        }

        public static bool TryInstall()
        {
            if (Env.IsServer)
            {
                // 双端同一份 DLL（运行时按端分流）：专用服务器不加载 Gauntlet，客户端补丁一律不装。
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

        /// <summary>
        /// 开界面（InitializeRosters 后置）记一次现场。
        ///
        /// 只在没有基准时记：Coop 收到 roster 更新会调 Reset + InitializeRosters，
        /// 每次都重记的话，基准被一路刷新，关界面时就永远看不出玩家改了什么。
        /// </summary>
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
                WarnThrottled("[equip] 记录开界面时的装备失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>关界面（非取消）时提交差异；取消就把基准丢掉。两种情况都要清基准。</summary>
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
            }
        }

        private static void SubmitChanged()
        {
            if (AtOpen.Count == 0)
            {
                return;
            }
            if (!Env.IsCoopLoaded)
            {
                // 单机：本地写就是权威，装备界面已经生效，不需要提交。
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

        /// <summary>把队伍里每个英雄当前的装备抄成基准。</summary>
        private static void Capture(MobileParty party)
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

        /// <summary>
        /// 从 CharacterObject 拿英雄 id。HeroObject 为空时退回 CharacterObject 自己的 StringId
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

        /// <summary>按全名在已加载的程序集里找类型（InventoryScreenHelper 之类版本间会挪位置）。</summary>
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
