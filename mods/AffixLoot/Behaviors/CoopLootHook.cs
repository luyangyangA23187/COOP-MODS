using System;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Library;

namespace AffixLoot
{
    /// <summary>
    /// 联机战利品的挂点。
    ///
    /// 为什么需要它：原版是 MapEvent.LootDefeatedPartyCasualties 结算完再对每个赢家队伍派发
    /// CampaignEvents.OnCollectLootsItemsEvent，而 Coop 把整段结算重写在自己的
    /// MapEventResultsInterface 里（LootDefeatedPartyCasualties / LootDefeatedPartyItems），
    /// **整条链都不派发那个事件**。所以单机能进 OnCollectLootsItemsEvent，联机一行都进不去。
    ///
    /// 做法：在这两个私有方法的**后置**里就地改 playerLootRosters。
    ///   · 时机早于 PackPlayerLootData / NetworkPlayerLootData 打包，改完的物品会随包送到对应玩家；
    ///   · 只改服务端的字典，客户端不装（客户端本地再摇一次必然双端分叉）；
    ///   · 拿不到 Coop 类型/方法就记一条日志放弃，退回单机行为，不影响其它功能。
    ///
    /// 注意：两个方法的参数里都有 `Dictionary&lt;MapEventParty, ItemRoster&gt; playerLootRosters`，
    /// 后置方法的**形参名必须一模一样**，Harmony 是按参数名从原方法实参里取值的。
    /// </summary>
    internal static class CoopLootHook
    {
        private const string InterfaceTypeName = "GameInterface.Services.MapEvents.Interfaces.MapEventResultsInterface";

        /// <summary>1 秒一次的话最多等 4 分钟；Coop 的 GameInterface 通常几秒内就加载完。</summary>
        private const int MaxAttempts = 240;

        private static readonly object Sync = new object();
        private static bool _installed;
        private static bool _gaveUp;
        private static bool _clientSkipped;
        private static bool _warnedOnce;
        private static bool _clientWarned;
        private static int _attempts;
        private static float _sinceTry;

        internal static bool Installed
        {
            get { return _installed; }
        }

        /// <summary>给启动日志/自检用的一句话状态。</summary>
        internal static string Status
        {
            get
            {
                if (_installed) { return "已装"; }
                if (_clientSkipped) { return "客户端跳过（只在服务端结算）"; }
                if (_gaveUp) { return "已放弃（退回单机行为）"; }
                return "等待 Coop 加载";
            }
        }

        /// <summary>新会话/重连后重新允许重试（已经装上的补丁不重装）。</summary>
        internal static void ReArm()
        {
            lock (Sync)
            {
                if (_installed) { return; }
                _attempts = 0;
                _gaveUp = false;
                _clientSkipped = false;
                _warnedOnce = false;
                _sinceTry = 0f;
            }
        }

        /// <summary>每帧调一次，内部按 1 秒节流。装好或放弃后直接返回。</summary>
        internal static void Tick(float dt)
        {
            if (_installed || _gaveUp) { return; }
            _sinceTry += dt;
            if (_sinceTry < 1f) { return; }
            _sinceTry = 0f;
            TryInstall();
        }

        internal static bool TryInstall()
        {
            lock (Sync)
            {
                if (_installed) { return true; }
                if (_gaveUp) { return false; }

                _attempts++;
                if (!Env.IsCoopLoaded)
                {
                    if (_attempts >= MaxAttempts) { GiveUp("Common 一直没加载（没装 Coop？）"); }
                    return false;
                }

                if (!Env.IsServer)
                {
                    // 客户端不需要这个补丁：联机战利品是服务端算完随 NetworkPlayerLootData 下发的。
                    _clientSkipped = true;
                    _gaveUp = true;
                    Log.Info("[loot] 本端是客户端：联机战利品词缀只在服务端结算，钩子不装（单机事件照旧生效）");
                    return false;
                }

                Type type = CoopReflect.FindType(InterfaceTypeName, "GameInterface");
                if (type == null)
                {
                    if (_attempts >= MaxAttempts) { GiveUp("找不到类型 " + InterfaceTypeName); }
                    return false;
                }

                if (!HarmonyHost.Ensure())
                {
                    if (_attempts >= MaxAttempts)
                    {
                        HarmonyHost.Report();
                        GiveUp("Coop 的 0Harmony 一直没用上（HarmonyHost.Ensure 失败）");
                    }
                    return false;
                }

                HarmonyHandle harmony = HarmonyHost.Create("AffixLoot.CoopLoot");
                if (harmony == null)
                {
                    GiveUp("HarmonyHost.Create 失败");
                    return false;
                }

                // 按名字 + 参数个数找，不按精确签名：Coop 小版本改参数类型时不至于整条路失效。
                MethodInfo casualties = FindByName(type, "LootDefeatedPartyCasualties", 5);
                MethodInfo items = FindByName(type, "LootDefeatedPartyItems", 3);
                if (casualties == null || items == null)
                {
                    GiveUp("方法形状对不上（" + InterfaceTypeName + " 上找不到 LootDefeatedPartyCasualties/5 或 LootDefeatedPartyItems/3，"
                        + "可能 Coop 版本变了）");
                    return false;
                }

                MethodInfo onCasualties = typeof(CoopLootHook).GetMethod("OnCasualtiesLooted",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo onItems = typeof(CoopLootHook).GetMethod("OnItemsLooted",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (onCasualties == null || onItems == null)
                {
                    GiveUp("本模块的后置方法丢了（不会发生，除非被裁剪）");
                    return false;
                }

                bool okCasualties = harmony.Patch(casualties, postfix: onCasualties);
                bool okItems = harmony.Patch(items, postfix: onItems);
                if (!okCasualties || !okItems)
                {
                    GiveUp("挂后置失败（尸体掉落=" + okCasualties + " 败方物品=" + okItems + "）");
                    return false;
                }

                _installed = true;
                Log.Info("[loot] 已挂上 Coop 战利品钩子：" + Describe(casualties) + " / " + Describe(items)
                    + "（后置时机早于 NetworkPlayerLootData 打包）");
                return true;
            }
        }

        /// <summary>后置：尸体掉落算完。形参名必须和原方法一致（playerLootRosters）。</summary>
        public static void OnCasualtiesLooted(Dictionary<MapEventParty, ItemRoster> playerLootRosters)
        {
            ApplyRosters(BattleLootBehavior.SourceCoopCasualties, playerLootRosters);
        }

        /// <summary>后置：败方队伍物品分发完。形参名必须和原方法一致（playerLootRosters）。</summary>
        public static void OnItemsLooted(Dictionary<MapEventParty, ItemRoster> playerLootRosters)
        {
            ApplyRosters(BattleLootBehavior.SourceCoopItems, playerLootRosters);
        }

        private static void ApplyRosters(string source, Dictionary<MapEventParty, ItemRoster> rosters)
        {
            try
            {
                if (rosters == null || rosters.Count == 0) { return; }

                if (!Env.IsServer)
                {
                    Log.Once(ref _clientWarned, "info",
                        "[loot] 客户端命中了 Coop 结算后置，但战利品只在服务端结算 —— 已跳过（按 Env 判定不该走到这里，出现请查 Env）");
                    return;
                }

                Config cfg = AffixLootSubModule.Cfg;
                if (cfg == null || !cfg.BattleEnabled || !AffixCatalog.Loaded)
                {
                    Log.Info("[loot] " + source + " 跳过：开关=" + (cfg != null && cfg.BattleEnabled)
                        + " 词缀表=" + AffixCatalog.Loaded);
                    return;
                }

                int total = 0;
                int empty = 0;
                foreach (KeyValuePair<MapEventParty, ItemRoster> pair in rosters)
                {
                    ItemRoster roster = pair.Value;
                    if (roster == null || roster.Count <= 0)
                    {
                        empty++;
                        continue;
                    }

                    PartyBase party = pair.Key == null ? null : pair.Key.Party;
                    total += BattleLootBehavior.ApplyToRoster(roster, party, source);
                }

                if (total > 0)
                {
                    Log.Info("[loot] " + source + " 合计上词缀 " + total + " 件（玩家名单 " + rosters.Count
                        + " 份，空名单 " + empty + " 份）");
                }
            }
            catch (Exception e)
            {
                Log.Error("[loot] Coop 战利品后置失败(" + source + "): " + e);
            }
        }

        private static MethodInfo FindByName(Type type, string name, int parameterCount)
        {
            try
            {
                MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Static
                    | BindingFlags.Public | BindingFlags.NonPublic);
                for (int i = 0; i < methods.Length; i++)
                {
                    if (methods[i].Name != name) { continue; }
                    if (methods[i].GetParameters().Length != parameterCount) { continue; }
                    return methods[i];
                }
            }
            catch (Exception e)
            {
                Log.Error("[loot] 枚举方法失败: " + e);
            }

            return null;
        }

        private static string Describe(MethodInfo method)
        {
            try
            {
                string text = method.Name + "(";
                ParameterInfo[] parameters = method.GetParameters();
                for (int i = 0; i < parameters.Length; i++)
                {
                    text += (i == 0 ? "" : ", ") + parameters[i].ParameterType.Name;
                }

                return text + ")";
            }
            catch
            {
                return method.Name;
            }
        }

        private static void GiveUp(string reason)
        {
            _gaveUp = true;
            if (_warnedOnce) { return; }

            _warnedOnce = true;
            Log.Warn("[loot] 联机战利品钩子没装上：" + reason
                + "；退回单机行为（只在原版 OnCollectLootsItemsEvent 上生效，联机战利品不会有词缀）");
        }
    }
}
