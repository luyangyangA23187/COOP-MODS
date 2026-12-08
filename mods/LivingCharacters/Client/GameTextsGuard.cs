using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapBar;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace LivingCharacters
{
    /// <summary>
    /// 联机客户端读档期的 GameTexts 兜底 + 崩溃取证（见 docs\联机UI扩展-百科性格-方案.md §5）。
    ///
    /// 症状：`CampaignUIHelper` 的静态构造第一行是 `GameTexts.FindText("str_party_morale")`，
    /// 一旦此刻文本表取不到东西就是 `NullReferenceException → TypeInitializationException
    /// → 顶层 0xE0434352`；而这个类型**一旦失败就永久失败**（CLR 不会重跑静态构造），
    /// 之后地图界面一碰就崩。
    ///
    /// 三版踩坑记录（都在 §5.5）：
    ///  - v1 只挂 `Campaign.OnDestroy` 后置：09:58 那轮整轮没有 `OnDestroy`，没兜住；
    ///  - v2 加"拦截 ClearInstance + 看门狗"，但看门狗只判 `_gameTextManager != null`：
    ///    10:10 那轮 `GameTexts.Initialize` 明明被调用过，三秒后 `FindText` 仍然 NRE，
    ///    说明"字段非空"不等于"文字查得出来"（manager 可能是空壳/半截）。
    ///
    /// v3（本版）把健康判据换成**真实查询**：`GameTexts.FindText("str_party_morale")`
    /// 既不抛异常、也不返回 "ERROR: Text with id … doesn't exist!"，才算健康。
    /// 五层：
    ///  1) `GameTexts.ClearInstance` 前缀返回 false：不让文本表被清空（可能被内联，故有第 3 层）；
    ///  2) `GameTexts.FindText` 前缀自愈：**每次调用都直接读字段**，真的为空就先重建
    ///     （2026-12-04 20:24 那轮：`Initialize(2333)` 之后 99 毫秒，缓存标志还说"有"，
    ///     `CampaignUIHelper` 的静态构造照样 NRE，所以判据不能是缓存标志）；
    ///  3) `Campaign.OnDestroy` 前缀探针 + 后置修复；
    ///  4) 看门狗（0.5 秒）：按"查询健康度"判断，坏了就重建，并把状态快照写进日志；
    ///  5) 预热只有在**查询健康且战役已经起来**时才碰 `CampaignUIHelper`，失败一次就不再重试。
    /// 另有 `GameTexts.Initialize` / `Game.Destroy` 两条只写日志的补丁做取证。
    /// </summary>
    internal static class GameTextsGuard
    {
        private const string HarmonyId = "LivingCharacters.GameTextsGuard";

        /// <summary>取样文本：`CampaignUIHelper` 静态构造要的第一个 id，用它验健康度最贴切。</summary>
        private const string ProbeTextId = "str_party_morale";

        private const int MaxWatchdogRepairs = 6;

        /// <summary>FindText 前缀自愈的次数上限，防止"重建→又空→再重建"死循环刷爆日志。</summary>
        private const int MaxFindTextHeals = 40;

        private static bool _installed;
        private static bool _failed;
        private static bool _busy;
        private static bool _warm;
        private static bool _warmFailed;
        private static bool _loggedNoCampaign;
        private static int _destroyLogged;
        private static int _clearCalls;
        private static int _initCalls;
        private static int _gameDestroyCalls;
        private static int _watchdogRepairs;
        private static int _findTextHeals;
        private static int _findTextSwallowed;
        private static int _lastTick;
        private static int _nextWatchdogRetry;
        private static bool _loggedBrokenState;
        private static bool _loggedWiring;

        /// <summary>
        /// 看门狗最近一次看到的"文本表字段是不是空的"，只用来写日志取证。
        /// **不能**当成 `FindText` 自愈的判据：它有 0.5 秒的节流窗口，20:24 那轮就是
        /// 标志说"有"、字段其实已经空了（见 `FindTextPrefix`）。
        /// </summary>
        private static volatile bool _managerNull = true;

        /// <summary>正在重建文本表：自愈前缀要跳过，否则重建过程里自己的 `FindText` 会递归进来。</summary>
        private static volatile bool _restoring;
        private static FieldInfo _managerField;
        private static FieldInfo _textsField;
        private static FieldInfo _helperFlagsField;

        public static bool Installed
        {
            get { return _installed; }
        }

        public static string LastError = string.Empty;

        public static bool TryInstall()
        {
            if (Env.IsServer)
            {
                // 双端同一份 DLL（运行时按端分流）：专用服务器不加载 Gauntlet，
                // 客户端 UI 补丁一律不装，避免在服务器上白跑反射。
                return false;
            }
            if (_installed)
            {
                return true;
            }
            if (_failed)
            {
                return false;
            }
            if (!Config.Current.Enable || !Config.Current.GuardGameTexts)
            {
                LastError = "disabled by config";
                return false;
            }

            try
            {
                MethodInfo onDestroy = typeof(Campaign).GetMethod(
                    "OnDestroy",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (onDestroy == null || onDestroy.GetParameters().Length != 0)
                {
                    LastError = "Campaign.OnDestroy not found";
                    Log.Warn("[guard] 目标方法形状不对：" + (onDestroy == null ? "未找到" : "参数数量不一致"));
                    _failed = true;
                    return false;
                }

                EnsureManagerField();
                if (_managerField == null)
                {
                    Log.Warn("[guard] GameTexts._gameTextManager 未找到：只装探针，不做重建");
                }

                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null)
                {
                    LastError = "harmony not ready";
                    return false;
                }

                MethodInfo prefix = typeof(GameTextsGuard).GetMethod(
                    nameof(OnDestroyPrefix), BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo postfix = typeof(GameTextsGuard).GetMethod(
                    nameof(OnDestroyPostfix), BindingFlags.Static | BindingFlags.NonPublic);
                if (prefix == null || postfix == null
                    || !harmony.Patch(onDestroy, prefix, postfix, null))
                {
                    LastError = "patch Campaign.OnDestroy failed";
                    return false;
                }

                // 下面四条都是"多一层保险 + 取证"，装不上不影响主兜底。
                PatchClearInstance(harmony);
                PatchFindText(harmony);
                PatchInitialize(harmony);
                PatchGameDestroy(harmony);
                PatchMapInfoCtor(harmony);

                _installed = true;
                LastError = string.Empty;
                Log.Info("[guard] Campaign.OnDestroy 探针 + GameTexts 兜底已安装（健康判据：FindText 实测）"
                    + (_managerField == null ? "（无重建）" : ""));
                LogWiringOnce();
                return true;
            }
            catch (Exception e)
            {
                _failed = true;
                LastError = e.GetType().Name + ": " + e.Message;
                Log.Error("[guard] 安装失败", e);
                return false;
            }
        }

        private static void PatchClearInstance(HarmonyHandle harmony)
        {
            try
            {
                MethodInfo clear = typeof(GameTexts).GetMethod(
                    "ClearInstance", BindingFlags.Static | BindingFlags.Public);
                MethodInfo clearPrefix = typeof(GameTextsGuard).GetMethod(
                    nameof(ClearInstancePrefix), BindingFlags.Static | BindingFlags.NonPublic);
                if (clear == null || clearPrefix == null)
                {
                    Log.Warn("[guard] GameTexts.ClearInstance 未找到，只能靠看门狗重建");
                    return;
                }
                if (!harmony.Patch(clear, clearPrefix, null, null))
                {
                    Log.Warn("[guard] GameTexts.ClearInstance 打补丁失败，只能靠看门狗重建");
                    return;
                }
                Log.Info("[guard] GameTexts.ClearInstance 已拦截（文本表不再被清空）");
            }
            catch (Exception e)
            {
                Log.Warn("[guard] 拦截 ClearInstance 失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>
        /// `GameTexts.FindText` 的两道保险：
        ///  1) 前缀自愈：字段真的是空就先补好（见 `FindTextPrefix`）；
        ///  2) 终结器：万一还是抛了 `NullReferenceException`，就吞掉并给一个占位文本。
        ///
        /// 为什么必须在 FindText 上拦：`CampaignUIHelper` 的静态构造第一句就是 `GameTexts.FindText(...)`，
        /// 那一刻出错就是 NRE → **类型永久失败**（CLR 不会重跑静态构造）→ 进地图建地图栏时整进程崩溃。
        /// 而谁先碰这个类型是控制不了的（原版 UI、Coop、其它模组都可能），所以只在共用的必经入口兜底。
        /// </summary>
        private static void PatchFindText(HarmonyHandle harmony)
        {
            try
            {
                MethodInfo findText = typeof(GameTexts).GetMethod(
                    "FindText",
                    BindingFlags.Static | BindingFlags.Public,
                    null,
                    new[] { typeof(string), typeof(string) },
                    null);
                MethodInfo findTextPrefix = typeof(GameTextsGuard).GetMethod(
                    nameof(FindTextPrefix), BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo findTextFinalizer = typeof(GameTextsGuard).GetMethod(
                    nameof(FindTextFinalizer), BindingFlags.Static | BindingFlags.NonPublic);
                if (findText == null || findTextPrefix == null || findTextFinalizer == null
                    || !harmony.Patch(findText, findTextPrefix, null, findTextFinalizer))
                {
                    Log.Warn("[guard] GameTexts.FindText 自愈前缀装不上（只能靠看门狗重建）");
                    return;
                }
                Log.Info("[guard] GameTexts.FindText 自愈前缀 + 异常终结器已安装"
                    + "（字段为空时先重建；再出错就换成占位文本，不让 CampaignUIHelper 静态构造失败）");
            }
            catch (Exception e)
            {
                Log.Warn("[guard] 给 GameTexts.FindText 装前缀失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>
        /// `GameTexts.FindText` 的终结器：查询过程中抛 `NullReferenceException` 就吞掉，
        /// 改成"把 id 当文本"返回。这是防止 `CampaignUIHelper` 静态构造失败的最后一道闸：
        /// 那个类型一旦失败就永久失败，之后一建地图栏就整进程崩（20:15 / 20:24 两次都是这条链）。
        /// 代价是那一处界面显示的是 id（例如 `str_party_morale`），而不是整个游戏崩掉。
        /// 只吞 NRE，别的异常照常往上抛，免得把真正的 bug 藏起来。
        /// </summary>
        private static Exception FindTextFinalizer(
            string id, string variation, ref TextObject __result, Exception __exception)
        {
            if (__exception == null || !(__exception is NullReferenceException))
            {
                return __exception;
            }
            try
            {
                _findTextSwallowed++;
                if (_findTextSwallowed <= 20)
                {
                    Log.Warn("[guard] FindText(\"" + id + "\") 抛 NRE 已吞掉，返回占位文本（第 "
                        + _findTextSwallowed + " 次）\n" + __exception.StackTrace);
                }
                __result = new TextObject(string.IsNullOrEmpty(id) ? string.Empty : id);
            }
            catch
            {
                // 连占位文本都造不出来也只能让原异常走掉
                return __exception;
            }
            return null;
        }

        private static void PatchInitialize(HarmonyHandle harmony)
        {
            try
            {
                MethodInfo initialize = typeof(GameTexts).GetMethod(
                    "Initialize",
                    BindingFlags.Static | BindingFlags.Public,
                    null,
                    new[] { typeof(GameTextManager) },
                    null);
                MethodInfo initializePostfix = typeof(GameTextsGuard).GetMethod(
                    nameof(InitializePostfix), BindingFlags.Static | BindingFlags.NonPublic);
                if (initialize == null || initializePostfix == null
                    || !harmony.Patch(initialize, null, initializePostfix, null))
                {
                    Log.Warn("[guard] GameTexts.Initialize 打补丁失败（只影响取证）");
                }
            }
            catch (Exception e)
            {
                Log.Warn("[guard] 给 GameTexts.Initialize 装日志失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void PatchGameDestroy(HarmonyHandle harmony)
        {
            try
            {
                MethodInfo destroy = typeof(Game).GetMethod(
                    "Destroy", BindingFlags.Instance | BindingFlags.Public);
                MethodInfo destroyPrefix = typeof(GameTextsGuard).GetMethod(
                    nameof(GameDestroyPrefix), BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo destroyPostfix = typeof(GameTextsGuard).GetMethod(
                    nameof(GameDestroyPostfix), BindingFlags.Static | BindingFlags.NonPublic);
                if (destroy == null || destroyPrefix == null || destroyPostfix == null
                    || !harmony.Patch(destroy, destroyPrefix, destroyPostfix, null))
                {
                    Log.Warn("[guard] Game.Destroy 打补丁失败（只影响取证）");
                }
            }
            catch (Exception e)
            {
                Log.Warn("[guard] 给 Game.Destroy 装日志失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>
        /// 崩溃点前的最后一道保险：`MapInfoVM` 的无参构造第一行就是
        /// `CampaignUIHelper.GetDenarTooltip()`，也就是触发那个静态构造的地方。
        /// 在构造前缀里先确认文本表可用、并把这个类型预热掉，剩下才是原版逻辑。
        /// </summary>
        private static void PatchMapInfoCtor(HarmonyHandle harmony)
        {
            try
            {
                ConstructorInfo ctor = typeof(MapInfoVM).GetConstructor(Type.EmptyTypes);
                MethodInfo ctorPrefix = typeof(GameTextsGuard).GetMethod(
                    nameof(MapInfoCtorPrefix), BindingFlags.Static | BindingFlags.NonPublic);
                if (ctor == null || ctorPrefix == null
                    || !harmony.Patch(ctor, ctorPrefix, null, null))
                {
                    Log.Warn("[guard] MapInfoVM 构造前缀装不上（只影响最后一道保险）");
                    return;
                }
                Log.Info("[guard] MapInfoVM 构造前缀已安装（地图栏出现前再补一次文本表 + 预热）");
            }
            catch (Exception e)
            {
                Log.Warn("[guard] 给 MapInfoVM..ctor 装前缀失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void MapInfoCtorPrefix()
        {
            try
            {
                RepairAndWarm("MapInfoVM..ctor");
            }
            catch (Exception e)
            {
                Log.Warn("[guard] MapInfoVM 前缀异常：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>文本表坏了就先修，然后再尝试预热（预热内部还有一次健康检查）。</summary>
        internal static void RepairAndWarm(string where)
        {
            string detail;
            if (!TextHealthy(out detail))
            {
                Log.Warn("[guard] " + where + " 前发现文本表不可用（" + Snapshot(detail) + "），先重建");
                RestoreNow(where);
            }
            WarmupCampaignUIHelper();
        }

        // ---- 健康度 ----
        /// <summary>
        /// 文本表能不能用：拿 `CampaignUIHelper` 静态构造要的第一个 id 真查一次。
        /// 抛异常（字段为空）或返回 "ERROR: Text with id …"（manager 是空壳）都算不健康。
        /// </summary>
        private static bool ProbeText(out string detail)
        {
            detail = string.Empty;
            try
            {
                TextObject text = GameTexts.FindText(ProbeTextId);
                if (text == null)
                {
                    detail = "FindText 返回 null";
                    return false;
                }
                string value = text.ToString();
                if (string.IsNullOrEmpty(value))
                {
                    detail = "FindText 返回空文本";
                    return false;
                }
                if (value.StartsWith("ERROR: Text with id", StringComparison.Ordinal))
                {
                    detail = "FindText 返回占位文本（manager 里没有这条）：「" + value + "」";
                    return false;
                }
                detail = "ok";
                return true;
            }
            catch (Exception e)
            {
                detail = "FindText 抛 " + e.GetType().Name + ": " + e.Message;
                return false;
            }
        }

        private static bool TextHealthy(out string detail)
        {
            if (!EnsureManagerField())
            {
                detail = "拿不到 _gameTextManager 字段";
                return true;    // 字段都解析不到就别乱判"坏了"
            }

            object manager;
            try
            {
                manager = _managerField.GetValue(null);
            }
            catch (Exception e)
            {
                detail = "读 _gameTextManager 抛 " + e.GetType().Name;
                return true;
            }

            if (manager == null)
            {
                detail = "字段为空";
                return false;
            }
            return ProbeText(out detail);
        }

        /// <summary>manager 里装了多少条文本；拿不到返回 -1。用来区分"空壳 manager"和"没 manager"。</summary>
        private static int ManagerTextCount()
        {
            try
            {
                if (_managerField == null)
                {
                    return -1;
                }
                return TextCountOf(_managerField.GetValue(null));
            }
            catch
            {
                return -1;
            }
        }

        private static int TextCountOf(object manager)
        {
            try
            {
                if (manager == null)
                {
                    return -1;
                }
                if (_textsField == null)
                {
                    _textsField = manager.GetType().GetField(
                        "_gameTexts", BindingFlags.Instance | BindingFlags.NonPublic);
                }
                if (_textsField == null)
                {
                    return -1;
                }
                object dict = _textsField.GetValue(manager);
                ICollection collection = dict as ICollection;
                return collection == null ? -1 : collection.Count;
            }
            catch
            {
                return -1;
            }
        }

        /// <summary>一次性把"谁在管文本"记下来：TaleWorlds.Core 被加载了几份、CampaignUIHelper 走哪份。</summary>
        private static void LogWiringOnce()
        {
            if (_loggedWiring)
            {
                return;
            }
            _loggedWiring = true;
            try
            {
                List<string> cores = new List<string>();
                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (string.Equals(assembly.GetName().Name, "TaleWorlds.Core", StringComparison.Ordinal))
                    {
                        cores.Add(SafeLocation(assembly));
                    }
                }
                Log.Info("[guard] TaleWorlds.Core 已加载 " + cores.Count + " 份："
                    + (cores.Count == 0 ? "<无>" : string.Join(" | ", cores.ToArray())));
            }
            catch (Exception e)
            {
                Log.Warn("[guard] 记录程序集环境失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static string SafeLocation(Assembly assembly)
        {
            try
            {
                return assembly.Location;
            }
            catch
            {
                return "<no-location>";
            }
        }

        /// <summary>状态快照，出问题时一眼看出是哪一种坏法。</summary>
        private static string Snapshot(string detail)
        {
            string game;
            string campaign;
            try
            {
                game = Game.Current != null ? "有" : "空";
            }
            catch
            {
                game = "抛异常";
            }
            try
            {
                campaign = Campaign.Current != null ? "有" : "空";
            }
            catch
            {
                campaign = "抛异常";
            }
            return "健康=" + detail
                + "；manager 文本条数=" + ManagerTextCount()
                + "；Game=" + game
                + "；Campaign=" + campaign;
        }

        // ---- 看门狗 ----

        /// <summary>
        /// 每个 tick 调（内部 0.5 秒节流）。按"文字查得出来吗"判断，坏了就重建。
        /// 重建失败就 5 秒后再试，别把日志刷爆。
        /// </summary>
        public static void Tick()
        {
            if (!_installed)
            {
                return;
            }

            int now = Environment.TickCount;
            if (unchecked(now - _lastTick) < 500)
            {
                return;
            }
            _lastTick = now;

            try
            {
                string detail;
                // 给 FindText 自愈前缀刷新标志：这里读一次字段，换前面每帧几百次查询都只读一个 bool。
                _managerNull = ManagerTextCount() < 0;
                if (TextHealthy(out detail))
                {
                    _loggedBrokenState = false;
                    TryWarmIfSafe();
                    return;
                }

                if (!_loggedBrokenState)
                {
                    _loggedBrokenState = true;
                    Log.Warn("[guard] 看门狗：文本表不可用（" + Snapshot(detail) + "）"
                        + "\n" + Environment.StackTrace);
                }

                if (unchecked(now - _nextWatchdogRetry) < 0)
                {
                    return;
                }
                if (_watchdogRepairs >= MaxWatchdogRepairs)
                {
                    if (_watchdogRepairs == MaxWatchdogRepairs)
                    {
                        _watchdogRepairs++;
                        Log.Error("[guard] 看门狗已重试 " + MaxWatchdogRepairs + " 次仍不健康，停止重试"
                            + "（" + Snapshot(detail) + "）", null);
                    }
                    return;
                }

                _watchdogRepairs++;
                _nextWatchdogRetry = unchecked(now + 5000);
                Log.Warn("[guard] 看门狗：第 " + _watchdogRepairs + " 次重建文本表（" + Snapshot(detail) + "）");

                bool repaired;
                try
                {
                    _busy = true;
                    repaired = RestoreNow("tick-watchdog");
                }
                finally
                {
                    _busy = false;
                }

                if (!repaired)
                {
                    return;
                }

                string after;
                if (TextHealthy(out after))
                {
                    _loggedBrokenState = false;
                    TryWarmIfSafe();
                }
            }
            catch (Exception e)
            {
                Log.Warn("[guard] 看门狗异常：" + e.GetType().Name + ": " + e.Message);
            }
        }

        // ---- Campaign.OnDestroy ----

        private static void OnDestroyPrefix()
        {
            try
            {
                // 探针：回答"谁销毁了 Campaign"。正常只在退出/切档时出现，不会刷屏。
                _destroyLogged++;
                if (_destroyLogged <= 5)
                {
                    Log.Info("[guard] Campaign.OnDestroy 被调用（第 " + _destroyLogged + " 次）\n"
                        + Environment.StackTrace);
                }
                else if (_destroyLogged == 6)
                {
                    Log.Info("[guard] Campaign.OnDestroy 已多次触发，后续不再打印调用栈");
                }
            }
            catch
            {
                // 探针永远不影响游戏
            }
        }

        private static void OnDestroyPostfix()
        {
            if (_busy)
            {
                return;
            }
            try
            {
                _busy = true;
                string detail;
                if (!TextHealthy(out detail))
                {
                    RestoreNow("Campaign.OnDestroy");
                }
            }
            catch (Exception e)
            {
                Log.Error("[guard] 重建 GameTexts 失败", e);
            }
            finally
            {
                _busy = false;
            }
        }

        // ---- 取证钩子 ----

        /// <summary>
        /// 前缀返回 false = 不执行原方法。清空文本表对游戏没有用处（下一次 Initialize 会整个换掉），
        /// 但会打开崩溃窗口，所以直接拦掉。方法只有一条赋值指令，可能被内联，故还要靠看门狗。
        /// </summary>
        private static bool ClearInstancePrefix()
        {
            try
            {
                _clearCalls++;
                if (_clearCalls <= 5)
                {
                    Log.Info("[guard] GameTexts.ClearInstance 被调用（第 " + _clearCalls + " 次），已拦截"
                        + "（" + Snapshot("拦截前") + "）\n" + Environment.StackTrace);
                }
            }
            catch
            {
                // 日志失败也要拦住
            }
            return false;
        }

        /// <summary>
        /// `GameTexts.FindText` 的自愈前缀：**直接读 `_gameTextManager` 字段**（不信缓存标志），
        /// 真的为空才重建，然后原版照常往下查。
        ///
        /// 20:24 那轮证明了缓存标志不可靠：看门狗 0.5 秒才刷新一次 `_managerNull`，
        /// 日志里 `Initialize(2333)` 之后 99 毫秒、标志还是"有"，而 `FindText` 里照样 NRE
        /// （栈是 `GameTexts.FindText_Patch1` ← `CampaignUIHelper..cctor`）。
        /// 所以这里以字段本身为准：一次静态字段读取（几十纳秒）比一次游戏重启便宜。
        /// </summary>
        private static void FindTextPrefix()
        {
            if (_restoring || _findTextHeals >= MaxFindTextHeals)
            {
                return;
            }
            try
            {
                if (!Config.Current.Enable || !Config.Current.GuardGameTexts)
                {
                    return;
                }
                if (_managerField == null || _managerField.GetValue(null) != null)
                {
                    return;
                }
                // 启动最早期（还没 Game.Current）别自己造文本表，交给原版 Game.Initialize。
                if (Game.Current == null)
                {
                    return;
                }
                _findTextHeals++;
                Log.Warn("[guard] FindText 之前 `_gameTextManager` 确实是 null（第 " + _findTextHeals
                    + " 次）：先重建，否则 CampaignUIHelper 的静态构造会永久失败\n" + Environment.StackTrace);
                if (!RestoreNow("FindText"))
                {
                    Log.Error("[guard] FindText 自愈失败：重建后字段仍然是 null");
                }
            }
            catch (Exception e)
            {
                Log.Error("[guard] FindText 自愈失败", e);
            }
        }

        private static void InitializePostfix(GameTextManager gameTextManager)
        {
            try
            {
                // 这是唯一会写这个字段的地方（ClearInstance 已被拦掉），顺手把标志同步过来。
                _managerNull = gameTextManager == null;
                _initCalls++;
                if (_initCalls <= 5)
                {
                    string detail;
                    TextHealthy(out detail);
                    Log.Info("[guard] GameTexts.Initialize 被调用（第 " + _initCalls + " 次），传入 manager"
                        + (gameTextManager == null ? "=null" : " 文本条数=" + TextCountOf(gameTextManager))
                        + "；" + Snapshot(detail) + "\n" + Environment.StackTrace);
                }
            }
            catch
            {
                // 只写日志
            }
        }

        private static void GameDestroyPrefix()
        {
            try
            {
                _gameDestroyCalls++;
                if (_gameDestroyCalls > 3)
                {
                    return;
                }
                string detail;
                TextHealthy(out detail);
                Log.Info("[guard] Game.Destroy 开始（第 " + _gameDestroyCalls + " 次）：" + Snapshot(detail)
                    + "\n" + Environment.StackTrace);
            }
            catch
            {
                // 只写日志
            }
        }

        private static void GameDestroyPostfix()
        {
            try
            {
                if (_gameDestroyCalls > 3)
                {
                    return;
                }
                string detail;
                TextHealthy(out detail);
                Log.Info("[guard] Game.Destroy 结束：" + Snapshot(detail));
            }
            catch
            {
                // 只写日志
            }
        }

        // ---- 重建 ----

        private static bool EnsureManagerField()
        {
            if (_managerField != null)
            {
                return true;
            }
            try
            {
                _managerField = typeof(GameTexts).GetField(
                    "_gameTextManager",
                    BindingFlags.Static | BindingFlags.NonPublic);
            }
            catch
            {
                _managerField = null;
            }
            return _managerField != null;
        }

        /// <summary>
        /// 无条件重建一份文本表（Game.Initialize 里做的就是这三步），然后回读实际效果。
        /// </summary>
        internal static bool RestoreNow(string reason)
        {
            if (!Config.Current.Enable || !Config.Current.GuardGameTexts)
            {
                return false;
            }
            if (!EnsureManagerField())
            {
                return false;
            }

            string before;
            TextHealthy(out before);

            // 重建过程里自己也会查文本（`LoadGameTexts` / `InitializeGlobalTags`），
            // 置上标志让 FindText 自愈前缀让路，不然会自己递归自己。
            _restoring = true;
            try
            {
                GameTextManager manager = new GameTextManager();
                manager.LoadGameTexts();
                GameTexts.Initialize(manager);
            }
            catch (Exception e)
            {
                Log.Error("[guard] 重建文本表抛异常（" + reason + "，重建前：" + before + "）", e);
                return false;
            }
            finally
            {
                _restoring = false;
            }

            string after;
            bool ok = TextHealthy(out after);
            Log.Info("[guard] GameTexts 已重建（" + reason + "，成功=" + ok + "；重建前：" + before
                + "；重建后：" + after + "；文本条数=" + ManagerTextCount() + "）");
            return ok;
        }

        /// <summary>
        /// 兼容旧名字（自检脚本里有引用）：只在文本表不健康时才重建。
        /// </summary>
        internal static bool RestoreIfNeeded(string reason)
        {
            string detail;
            if (TextHealthy(out detail))
            {
                return false;
            }
            // 游戏本体已经销毁时不用管（马上退出，没有 UI 会再用文本）。
            try
            {
                if (Game.Current == null)
                {
                    Log.Info("[guard] 文本表不可用（" + detail + "），但 Game.Current 已销毁，跳过重建（"
                        + reason + "）");
                    return false;
                }
            }
            catch
            {
                // 读不到就照常尝试
            }
            return RestoreNow(reason);
        }

        // ---- 预热 CampaignUIHelper ----

        /// <summary>
        /// 看门狗用：只在"战役已经起来"之后才去碰 `CampaignUIHelper`。
        ///
        /// 2026-12-04 的崩溃（客户端 pid 20816，0xE0434352）就是这里踩的：
        /// 主菜单阶段文本表被看门狗重建（2037 条，`FindText("str_party_morale")` 测得健康），
        /// 紧接着预热触发静态构造 → NRE → `TypeInitializationException`，类型永久失败；
        /// 19:21:5x 读档进地图、`MapBarVM` 建 `MapInfoVM` 时 `GetDenarTooltip()` 一碰就崩。
        /// 所以：没有战役就绝不预热，让它由原版在地图栏出现时自己建；失败过也不许重试。
        /// </summary>
        private static void TryWarmIfSafe()
        {
            if (_warm || _warmFailed)
            {
                return;
            }
            if (!CampaignStarted())
            {
                if (!_loggedNoCampaign)
                {
                    _loggedNoCampaign = true;
                    Log.Info("[guard] 战役还没开始，暂不预热 CampaignUIHelper（等地图栏自己建）");
                }
                return;
            }
            _warm = WarmupCampaignUIHelper();
        }

        /// <summary>`Campaign.Current` 存在且已经开始运行：此时原版 UI 才真正要用 CampaignUIHelper。</summary>
        private static bool CampaignStarted()
        {
            try
            {
                Campaign campaign = Campaign.Current;
                return campaign != null && campaign.CampaignObjectManager != null;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 提前触发 CampaignUIHelper 的静态构造。**只在文字真的查得出来、且战役已经起来时才碰它**——
        /// 这个类型一旦静态构造失败就永久失败，主动去踩等于自己制造崩溃。
        /// </summary>
        public static bool WarmupCampaignUIHelper()
        {
            if (!Config.Current.Enable || !Config.Current.GuardGameTexts)
            {
                return false;
            }
            if (_warm)
            {
                return true;
            }
            if (_warmFailed)
            {
                return false;
            }
            if (!CampaignStarted())
            {
                return false;
            }

            string detail;
            if (!TextHealthy(out detail))
            {
                if (!RestoreIfNeeded("warmup"))
                {
                    string after;
                    TextHealthy(out after);
                    Log.Warn("[guard] 文本表仍不可用，跳过 CampaignUIHelper 预热"
                        + "（避免把静态构造永久打成失败；" + Snapshot(after) + "）");
                    return false;
                }
            }

            try
            {
                if (_helperFlagsField == null)
                {
                    Type helper = Type.GetType(
                        "TaleWorlds.CampaignSystem.ViewModelCollection.CampaignUIHelper, "
                        + "TaleWorlds.CampaignSystem.ViewModelCollection", false);
                    if (helper == null)
                    {
                        Log.Warn("[guard] CampaignUIHelper 类型未找到，跳过预热");
                        return false;
                    }
                    _helperFlagsField = helper.GetField(
                        "IssueQuestFlagsValues", BindingFlags.Public | BindingFlags.Static);
                    if (_helperFlagsField == null)
                    {
                        Log.Warn("[guard] CampaignUIHelper.IssueQuestFlagsValues 未找到，跳过预热");
                        return false;
                    }
                }

                // 访问任意静态成员都会触发该类型的静态构造（beforefieldinit）。
                object value = _helperFlagsField.GetValue(null);
                if (value == null)
                {
                    Log.Warn("[guard] CampaignUIHelper 预热返回空（静态构造可能未执行）");
                    return false;
                }
                _warm = true;
                Log.Info("[guard] CampaignUIHelper 预热完成");
                return true;
            }
            catch (TypeInitializationException e)
            {
                _warmFailed = true;
                Log.Error("[guard] CampaignUIHelper 预热失败：静态构造抛异常，类型已永久失败，不再重试"
                    + "（进地图时若原版再碰它就会崩，只能重启；" + Snapshot("静态构造失败") + "）", e);
                return false;
            }
            catch (Exception e)
            {
                // 反射取静态字段时，静态构造的异常会被包成 TargetInvocationException。
                if (e.InnerException is TypeInitializationException)
                {
                    _warmFailed = true;
                    Log.Error("[guard] CampaignUIHelper 预热失败：静态构造抛异常，类型已永久失败，不再重试"
                        + "（进地图时若原版再碰它就会崩，只能重启；" + Snapshot("静态构造失败") + "）", e);
                }
                else
                {
                    Log.Error("[guard] CampaignUIHelper 预热异常", e);
                }
                return false;
            }
        }
    }
}
