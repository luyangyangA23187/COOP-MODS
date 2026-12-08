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
    /// <summary>CampaignUIHelper 静态构造首句是 GameTexts.FindText("str_party_morale")；失败会让该 CLR 类型永久失败，读档时必须保证文本表可用。
    /// 健康判据必须真查 FindText：manager 字段非空不代表能查到文字（可能是空壳）。</summary>
    internal static class GameTextsGuard
    {
        private const string HarmonyId = "LivingCharacters.GameTextsGuard";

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

        /// <summary>_managerNull 仅供日志，不能作 FindText 自愈判据：看门狗有 0.5 秒节流窗口。</summary>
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
                // 双端同一份 DLL（运行时按端分流）：专用服务器不加载 Gauntlet，客户端 UI 补丁一律不装，避免在服务器上白跑反射。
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

        /// <summary>必须拦 FindText：任一模组都可能先触发 CampaignUIHelper 静态构造，失败即永久失败。</summary>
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

        /// <summary>MapInfoVM 无参构造首句会触发 CampaignUIHelper.GetDenarTooltip；构造前必须修复文本并预热。</summary>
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

        /// <summary>FindText 抛 NRE 或返回 "ERROR: Text with id …" 都视为不健康；空壳 manager 也会走后者。</summary>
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


        private static void OnDestroyPrefix()
        {
            try
            {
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


        /// <summary>前缀返回 false = 不执行原方法：清空文本表对游戏没用（下次 Initialize 会整个换掉）却会打开崩溃窗口。方法只有一条赋值指令、可能被内联，故还要靠看门狗。</summary>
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

        /// <summary>自愈必须直读 _gameTextManager；看门狗缓存有 0.5 秒窗口，不能作判据。</summary>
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

        /// <summary>按 Game.Initialize 的顺序重建文本表，并回读验证。</summary>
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


        /// <summary>看门狗用：只在战役已经起来之后才去碰 `CampaignUIHelper`——主菜单阶段预热会触发静态构造失败，类型永久失败，
        /// 之后读档进地图时 `MapInfoVM` 一碰 `GetDenarTooltip()` 就崩。没有战役绝不预热，失败过也不重试。</summary>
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
