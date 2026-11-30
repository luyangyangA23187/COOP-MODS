using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace LivingCharacters
{
    /// <summary>
    /// 客户端侧的「装备覆盖」：
    ///   · <see cref="Submit"/>：把英雄的三套装备交给服务端写（服务端权威，客户端不自己写）；
    ///   · <see cref="Tick"/>：收到服务端广播后在本机套用（装备槽不是 Coop 自动同步的字段）；
    ///   · <see cref="ApplyLocal"/>：离线 / 单机兜底，直接用同一份编码写本机装备。
    ///
    /// 和「改外观」的区别：外观由 Coop 的属性同步自动广播，这里必须自己广播、自己套用。
    /// </summary>
    internal static class EquipmentSync
    {
        /// <summary>每个英雄"最后一次被本地改成的样子"（每次拖拽落地就更新，不等点完成）。</summary>
        private static readonly Dictionary<string, string> LastGood =
            new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>每个英雄上一次**我们自己**写装备的时间（拖拽、提交、套用回声、关界面重套都算）。</summary>
        private static readonly Dictionary<string, int> LastWrite =
            new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>
        /// 自愈的有效窗口：只修「我们刚写完就被别的路径改掉」这种情况。
        /// 超出窗口还对不上，说明是玩家/游戏自己改的（比如右键卸下走了我们没挂的代码路径），
        /// 那就**接受现状**，不能把卸下来的装备又套回去。
        /// </summary>
        private const int RepairWindowMs = 10000;

        /// <summary>
        /// Coop 最近一次自己写装备的时间（`UpdateEquipmentWithData` 后置里按英雄打点）。
        /// **按英雄分开记**：原来只有一个全局时间戳，任何人关一次背包都会给所有英雄
        /// 打开 2.5 秒「这是 Coop 覆盖」窗口，期间别的英雄的合法改动会被误还原。
        /// </summary>
        private static readonly Dictionary<string, int> CoopWriteAt =
            new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>Coop 写完之后的这段时间内对不上，就认定是它覆盖的，恢复。</summary>
        private const int CoopWriteWindowMs = 2500;

        /// <summary>装备/交易界面是否开着。开着的时候不自作主张提交物品栏增量。</summary>
        private static bool _screenOpen;

        /// <summary>`UpdateEquipmentWithData` 的后置补丁有没有挂上。挂不上就退回"最近有写入"的旧判据。</summary>
        private static bool _coopHookInstalled;

        private static int _coopWrites;
        private static int _lastCoopLogTick;

        /// <summary>Coop 刚往这个英雄身上写过装备（整包回声 / 点完成回滚）。</summary>
        public static void NoticeCoopWrite(string heroId)
        {
            int now = Environment.TickCount;
            if (!string.IsNullOrEmpty(heroId))
            {
                CoopWriteAt[heroId] = now;
            }

            _coopWriteAt = now;
            _coopWrites++;
            if (unchecked(now - _lastCoopLogTick) >= 10000)
            {
                _lastCoopLogTick = now;
                Log.Info("[equip] Coop 写入英雄装备 " + _coopWrites + " 次（最近一次："
                    + (string.IsNullOrEmpty(heroId) ? "整包" : heroId) + "）");
            }
        }

        /// <summary>「另有补丁挂不上」时退回的全局判据用的时间戳。</summary>
        private static int _coopWriteAt;

        /// <summary>这个英雄的装备最近是不是被 Coop 自己覆盖过。</summary>
        private static bool CoopWrote(string heroId, int now)
        {
            if (!_coopHookInstalled)
            {
                return unchecked(now - _coopWriteAt) <= CoopWriteWindowMs;
            }

            int at;
            return !string.IsNullOrEmpty(heroId)
                && CoopWriteAt.TryGetValue(heroId, out at)
                && unchecked(now - at) <= CoopWriteWindowMs;
        }

        /// <summary>编码里有几件东西（判断"是不是被清空"用）。</summary>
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
                if (fields.Length >= 3
                    && !string.IsNullOrEmpty(fields[2])
                    && fields[2] != "-")
                {
                    count++;
                }
            }
            return count;
        }

        public static void SetCoopHookInstalled(bool installed)
        {
            _coopHookInstalled = installed;
        }

        public static void SetScreenOpen(bool open)
        {
            _screenOpen = open;
        }

        private static int _lastScreenCheck;

        private const int ScreenCheckMs = 250;

        /// <summary>
        /// 界面开没开，**按当前游戏状态自己校正**，不完全依赖 `CloseScreen` 补丁。
        ///
        /// 原来 `_screenOpen` 只在 `CloseScreen` 前置与 `Reset` 后置里清。只要有一次界面不是走
        /// 这条路关掉的（任务/场景切换、被 Coop 或别的模组弹栈、异常），这个标记就永远是 true，
        /// 之后所有「界面开着别提交」的判断全部失效——服务端再也收不到装备，而玩家还会看到改动被反复改回去。
        /// </summary>
        private static void RefreshScreenOpen()
        {
            int now = Environment.TickCount;
            if (unchecked(now - _lastScreenCheck) < ScreenCheckMs)
            {
                return;
            }
            _lastScreenCheck = now;

            try
            {
                Game game = Game.Current;
                if (game == null)
                {
                    return;
                }

                bool open = game.GameStateManager != null
                    && game.GameStateManager.ActiveState is InventoryState;
                if (open != _screenOpen)
                {
                    _screenOpen = open;
                    Log.Info("[equip] 界面状态校正：" + (open ? "打开" : "已关闭"));
                }
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 校正界面状态失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>
        /// 诊断用：这一套 `Equipment` 是不是某个「我们正在盯的」英雄身上那三套之一。
        /// 返回那个英雄的 id，不是就返回 null。（用来把整包覆写定位到具体的人。）
        /// </summary>
        public static string WatchedOwnerOf(Equipment equipment)
        {
            if (equipment == null || LastGood.Count == 0)
            {
                return null;
            }

            try
            {
                foreach (KeyValuePair<string, string> pair in LastGood)
                {
                    Hero hero = HeroLookup.Find(pair.Key);
                    if (hero == null || hero.IsDead)
                    {
                        continue;
                    }
                    if (ReferenceEquals(equipment, hero.BattleEquipment)
                        || ReferenceEquals(equipment, hero.CivilianEquipment)
                        || ReferenceEquals(equipment, hero.StealthEquipment))
                    {
                        return pair.Key;
                    }
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }

        /// <summary>
        /// 忘掉这个英雄的「最后已知良好」。
        /// 用于原版自己把装备重置掉的路径（`Hero.ResetEquipments`，解雇漫游者同伴时调）——
        /// 那是玩家的意图，不能事后又给他套回去，更不能让服务端审计把装备变出来。
        /// </summary>
        public static void Forget(string heroId)
        {
            if (!string.IsNullOrEmpty(heroId))
            {
                LastGood.Remove(heroId);
                Touch(heroId);
            }
        }

        public static bool ScreenOpen
        {
            get { return _screenOpen; }
        }

        /// <summary>每个英雄上一次自愈的时间（避免和玩家连续拖动打架）。</summary>
        private static readonly Dictionary<string, int> LastRepairAt =
            new Dictionary<string, int>(StringComparer.Ordinal);

        private const int RepairIntervalMs = 1500;

        /// <summary>自愈扫描的整体节流（每帧都拼 36 个槽位的字符串太浪费）。</summary>
        private static int _lastEnforceTick;
        private const int EnforceIntervalMs = 500;

        private static void Touch(string heroId)
        {
            if (!string.IsNullOrEmpty(heroId))
            {
                LastWrite[heroId] = Environment.TickCount;
            }
        }

        /// <summary>拖拽落地时由 `EquipmentHook` 调用，记下"这就是我要的样子"。</summary>
        public static void Remember(string heroId, string spec)
        {
            if (string.IsNullOrEmpty(heroId) || string.IsNullOrEmpty(spec))
            {
                return;
            }
            LastGood[heroId] = spec;
            Touch(heroId);
        }

        public static bool Submit(string heroId, string spec)
        {
            if (string.IsNullOrEmpty(heroId) || string.IsNullOrEmpty(spec))
            {
                return false;
            }

            Touch(heroId);

            if (!Env.IsCoopLoaded)
            {
                // 单机/离线：没有服务端，直接写本机，至少能用。
                return ApplyLocal(heroId, spec, "单机");
            }

            bool sent = IpcBridge.RequestEquipment(heroId, spec);
            if (!sent)
            {
                Log.Warn("[equip] 装备覆盖没发出去（IPC 通道未就绪或没连上服务端）：" + heroId);
            }
            return sent;
        }

        /// <summary>客户端每帧（游戏线程）调用：套用服务端广播、提示失败。</summary>
        public static void Tick()
        {
            RefreshScreenOpen();

            string[] applied = IpcBridge.DrainEquipmentApplied();
            for (int i = 0; i < applied.Length; i++)
            {
                string entry = applied[i];
                if (string.IsNullOrEmpty(entry))
                {
                    continue;
                }
                int split = entry.IndexOf('|');
                if (split <= 0)
                {
                    continue;
                }
                string heroId = entry.Substring(0, split);
                string spec = entry.Substring(split + 1);

                // 界面开着的时候不要拿广播去改玩家正在编辑的槽位：那会把面板上的预览和实际槽位
                // 撕开（玩家看到一件、拖出来另一件）。关界面时 `BeforeReset` 会以现场为准提交，
                // 服务端自然收敛，不需要在这里插一手。
                if (ScreenOpen)
                {
                    continue;
                }

                ApplyLocal(heroId, spec, "服务端");
            }

            string[] failures = IpcBridge.DrainEquipmentFailures();
            for (int i = 0; i < failures.Length; i++)
            {
                string entry = failures[i];
                if (string.IsNullOrEmpty(entry))
                {
                    continue;
                }
                int split = entry.IndexOf('|');
                string heroId = split < 0 ? entry : entry.Substring(0, split);
                string reason = split < 0 ? string.Empty : entry.Substring(split + 1);
                Log.Warn("[equip] 服务端拒绝装备覆盖：" + heroId + " - " + reason);
                AppearanceEditor.Notify("装备同步失败：" + reason);
            }

            Enforce();
        }

        /// <summary>
        /// 自愈：**只修"我们刚写完就被别的路径改掉"**（Coop 的回滚、`UpdateEquipmentClients` 整包同步、
        /// 界面关掉时的 `Reset`）。边界是 `RepairWindowMs`：
        ///
        ///   · 窗口内对不上 → 是我们自己的写入被覆盖了，恢复 + 重新提交；
        ///   · 窗口外对不上 → 认为玩家/游戏自己改的（右键卸下、别的模组、角色成长自动换装），
        ///     **接受现状**，否则就会出现"把装备脱下来、过一会儿又自己回到手上"。
        ///
        /// 每个英雄最多 1.5 秒修一次，整体 0.5 秒扫一次。
        /// </summary>
        private static void Enforce()
        {
            if (!Env.IsCoopLoaded || LastGood.Count == 0)
            {
                return;
            }
            if (Campaign.Current == null)
            {
                return;
            }

            int now = Environment.TickCount;
            if (unchecked(now - _lastEnforceTick) < EnforceIntervalMs)
            {
                return;
            }
            _lastEnforceTick = now;

            List<string> adopt = null;
            foreach (KeyValuePair<string, string> pair in LastGood)
            {
                string heroId = pair.Key;
                string wanted = pair.Value;

                int lastAt;
                if (LastRepairAt.TryGetValue(heroId, out lastAt)
                    && unchecked(now - lastAt) < RepairIntervalMs)
                {
                    continue;
                }

                Hero hero = HeroLookup.Find(heroId);
                if (hero == null || hero.IsDead)
                {
                    continue;
                }

                string current = EquipmentSpec.Build(
                    hero.BattleEquipment, hero.CivilianEquipment, hero.StealthEquipment);
                if (string.Equals(current, wanted, StringComparison.Ordinal))
                {
                    continue;
                }

                int lastWrite;
                bool recent = LastWrite.TryGetValue(heroId, out lastWrite)
                    && unchecked(now - lastWrite) <= RepairWindowMs;

                // 判据：这次对不上是不是 **Coop 刚写进去的**（`UpdateEquipmentClients` 整包回声、
                // 点完成时的回滚）。只有这种才恢复；其余一律认为玩家/游戏自己改的（右键卸下等），接受现状。
                //
                // 原来这里还有一条 `|| ScreenOpen`（界面开着就一律恢复）。那条是错的，也是
                // 「装备脱下来又回到手上」的直接原因：`TransferItem` 是递归的（换装时内层先跑），
                // 后置里抓到的装备比现场慢一步；界面开着时又把「慢一步的旧样子」当成权威写回去，
                // 玩家刚卸下的东西就在 0.5 秒内回到手上。现在快照改成下一帧再抓（`EquipmentHook.FlushDirty`），
                // 界面里玩家的改动本来就反映在 `LastGood` 里，不需要这条兜底。
                bool causedByCoop = CoopWrote(heroId, now);
                bool repair = causedByCoop || (!_coopHookInstalled && recent);
                if (!repair)
                {
                    Log.Info("[equip] 采纳外部改动（不在界面里，当成玩家/游戏自己的改动）：" + heroId
                        + " 原 " + CountItems(wanted) + " 件 → 现 " + CountItems(current) + " 件");
                    if (adopt == null)
                    {
                        adopt = new List<string>();
                    }
                    adopt.Add(heroId + "|" + current);
                    continue;
                }

                LastRepairAt[heroId] = now;
                Log.Info("[equip] 发现装备被外部改动，恢复上次记住的状态：" + heroId);
                ApplyLocal(heroId, wanted, "自愈");
                if (!ScreenOpen)
                {
                    Submit(heroId, wanted);
                }
            }

            if (adopt != null)
            {
                for (int i = 0; i < adopt.Count; i++)
                {
                    int split = adopt[i].IndexOf('|');
                    string heroId = adopt[i].Substring(0, split);
                    string current = adopt[i].Substring(split + 1);
                    LastGood[heroId] = current;
                    // 既然认定这是玩家的意图，就把它推给服务端——否则服务端还是旧状态，
                    // 下一次整包回声又会把这件装备带回来。装备界面开着时先不发，
                    // 等服务端界面的「完成/取消」再一次性提交（避免把物品栏增量插进正在编辑的界面）。
                    if (!ScreenOpen)
                    {
                        Submit(heroId, current);
                    }
                }
            }
        }

        /// <summary>
        /// 装备界面的回滚点（`InventoryLogic.Reset` 之后）被 `EquipmentHook` 调用。
        ///
        /// 原版 `ResetLogic` → `PartyEquipment.ResetEquipment()` 会把**打开界面那一刻**的装备
        /// 写回英雄身上，这就是"点完成之后回来就没了"的直接来源（Coop 只是把界面操作发到服务端，
        /// 本地这份回滚它不补）。这里在同一帧里把玩家最后拖成的样子重套一遍，
        /// 所以界面关掉那一瞬间看到的就是新装备，不再有"过一秒才回来"的窗口。
        ///
        /// `canceled`：玩家点的是取消，那就**接受**回滚结果（并把基准改成回滚后的样子），
        /// 不能把玩家主动放弃的改动又套回去。
        /// </summary>
        public static void HandleRollback(MobileParty party, bool canceled)
        {
            HandleRollback(party, canceled, true);
        }

        /// <summary>`submitAll=false`：只给"确实漂移过"的英雄提交（用于 Coop 那种频繁的 `Reset(false)`）。</summary>
        public static void HandleRollback(MobileParty party, bool canceled, bool submitAll)
        {
            if (!Env.IsCoopLoaded || LastGood.Count == 0)
            {
                return;
            }
            if (Campaign.Current == null)
            {
                return;
            }

            int now = Environment.TickCount;
            List<string> accept = null;
            List<string> reapply = null;

            foreach (KeyValuePair<string, string> pair in LastGood)
            {
                Hero hero = HeroLookup.Find(pair.Key);
                if (hero == null || hero.IsDead)
                {
                    continue;
                }

                if (party != null)
                {
                    try
                    {
                        if (hero.PartyBelongedTo != party)
                        {
                            continue;
                        }
                    }
                    catch
                    {
                        continue;
                    }
                }

                string current = EquipmentSpec.Build(
                    hero.BattleEquipment, hero.CivilianEquipment, hero.StealthEquipment);
                bool drifted = !string.Equals(current, pair.Value, StringComparison.Ordinal);

                if (canceled)
                {
                    if (!drifted)
                    {
                        continue;
                    }
                    if (accept == null)
                    {
                        accept = new List<string>();
                    }
                    accept.Add(pair.Key + "|" + current);
                }
                else
                {
                    if (reapply == null)
                    {
                        reapply = new List<string>();
                    }
                    // 即使没漂移也提交：服务端要有一份"最后已知良好"的记录，
                    // 它那边的审计（`EquipmentServer.Audit`）才有东西可以对照。
                    reapply.Add(pair.Key + "|" + pair.Value + "|" + (drifted ? "1" : "0"));
                }
            }

            if (accept != null)
            {
                for (int i = 0; i < accept.Count; i++)
                {
                    int split = accept[i].IndexOf('|');
                    LastGood[accept[i].Substring(0, split)] = accept[i].Substring(split + 1);
                }
            }

            if (reapply != null)
            {
                for (int i = 0; i < reapply.Count; i++)
                {
                    string entry = reapply[i];
                    int first = entry.IndexOf('|');
                    int last = entry.LastIndexOf('|');
                    string heroId = entry.Substring(0, first);
                    string wanted = entry.Substring(first + 1, last - first - 1);
                    bool drifted = entry.Substring(last + 1) == "1";

                    if (drifted)
                    {
                        LastRepairAt[heroId] = now;
                        ApplyLocal(heroId, wanted, "回滚后");
                    }
                    if (drifted || submitAll)
                    {
                        Submit(heroId, wanted);
                    }
                }
            }
        }

        /// <summary>
        /// 用同一份编码把装备写到本机英雄（不碰物品栏，物品栏由服务端/原版逻辑负责）。
        ///
        /// 两个必须小心的点：
        ///   · 写入要包在 Coop 的 `AllowedThread` 里，否则在客户端会被 transpiler 整个丢掉
        ///     （见 `CoopWriteGuard` 的说明）；
        ///   · 解析不出来的槽位（对端才有的物品/词缀 id）**原样保留**，不能当空槽写掉。
        /// </summary>
        public static bool ApplyLocal(string heroId, string spec, string source)
        {
            Hero hero = HeroLookup.Find(heroId);
            if (hero == null)
            {
                Log.Warn("[equip] 本机找不到英雄 " + heroId + "（来源 " + source + "）");
                return false;
            }

            // 死人的 `BattleEquipment` 会落到 `Campaign.Current.DeadBattleEquipment`（全局共享），
            // 写它等于改所有死者的装备，绝对不能碰。
            if (hero.IsDead)
            {
                Log.Warn("[equip] 跳过已死亡的英雄 " + heroId + "（来源 " + source + "）");
                return false;
            }

            bool[] resolved;
            EquipmentElement[][] parsed = EquipmentSpec.Parse(spec, out resolved);
            if (parsed == null)
            {
                return false;
            }

            Equipment[] live =
            {
                hero.BattleEquipment,
                hero.CivilianEquipment,
                hero.StealthEquipment
            };

            int changed = 0;
            int kept = 0;
            bool guard = CoopWriteGuard.Enter("ApplyLocal/" + source);
            try
            {
                for (int kind = 0; kind < EquipmentSpec.KindCount; kind++)
                {
                    Equipment target = live[kind];
                    if (target == null)
                    {
                        continue;
                    }
                    for (int slot = 0; slot < Equipment.EquipmentSlotLength; slot++)
                    {
                        int flag = kind * Equipment.EquipmentSlotLength + slot;
                        if (resolved != null && flag < resolved.Length && !resolved[flag])
                        {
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
                        target.AddEquipmentToSlotWithoutAgent(index, newElement);
                        changed++;
                    }
                }
            }
            finally
            {
                CoopWriteGuard.Exit(guard);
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
                    Log.Warn("[equip] 刷新部队外观失败：" + e.Message);
                }
            }

            Log.Info("[equip] 本机已套用装备（" + source + "）：" + heroId + " slots=" + changed
                + (kept > 0 ? " 保留槽=" + kept : string.Empty)
                + (guard ? string.Empty : " 写锁=无"));
            Touch(heroId);
            return true;
        }
    }
}
