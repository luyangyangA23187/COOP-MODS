using System;
using System.IO;
using System.Reflection;

namespace LivingCharacters
{
    /// <summary>专用服务器 AssemblyLoader.LoadFrom 会预加载引用并立即 Assembly.GetTypes()；IPC 若静态依赖 Common，会在其未载入时抛 ReflectionTypeLoadException。
    /// 必须等 Type.GetType("Common.Messaging.IMessage, Common") 命中后再 Assembly.LoadFrom，让 TaleWorlds AssemblyResolve 绑定已载入的 Common/protobuf-net。</summary>
    internal static class IpcBridge
    {
        private const string IpcAssemblyFile = "LivingCharacters.Ipc.dll";
        private const string BridgeTypeName = "LivingCharacters.Ipc.EventsBridge";

        private static readonly object Gate = new object();
        private static bool _failed;
        private static int _retryAtTick;
        private const int RetryBackoffMs = 5000;
        private static Type _bridge;

        private static MethodInfo _startServer;
        private static MethodInfo _startClient;
        private static MethodInfo _drainRequests;
        private static MethodInfo _respond;
        private static MethodInfo _request;
        private static MethodInfo _tryGet;
        private static MethodInfo _drainUpdated;
        private static MethodInfo _drainSeedRequests;
        private static MethodInfo _respondSeed;
        private static MethodInfo _requestSeed;
        private static MethodInfo _tryTakeSeed;
        private static MethodInfo _broadcastAction;
        private static MethodInfo _drainActions;
        // 卫星没有 ResetAll 时仅跳过卫星退订，不算硬失败。
        private static MethodInfo _reset;

        public static bool Available
        {
            get
            {
                lock (Gate)
                {
                    return EnsureLoaded();
                }
            }
        }

        /// <summary>会话重建只复位 IPC；Harmony 补丁不撤，安装槽由 SubModule 重新武装。</summary>
        public static void ResetSession()
        {
            MethodInfo reset;
            lock (Gate)
            {
                if (!EnsureLoaded())
                {
                    return;
                }
                _retryAtTick = 0;
                reset = _reset;
            }

            if (reset == null)
            {
                Log.Warn("[ipc] Ipc.dll 里没有 ResetAll（旧版文件？），会话重建时只复位主 DLL 状态");
                return;
            }

            try
            {
                reset.Invoke(null, null);
            }
            catch (Exception e)
            {
                Exception inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                Log.Warn("[ipc] 会话重建退订失败：" + inner.GetType().Name + ": " + inner.Message);
            }
        }

        private static bool EnsureLoaded()
        {
            if (_bridge != null)
            {
                return true;
            }
            if (_failed)
            {
                return false;
            }
            // 加载异常可能是瞬时竞态，必须退避重试；只有文件缺失或方法形状不符才是硬失败。
            if (unchecked(Environment.TickCount - _retryAtTick) < 0)
            {
                return false;
            }

            try
            {
                Type messageInterface = Type.GetType("Common.Messaging.IMessage, Common", false);
                if (messageInterface == null)
                {
                    return false;
                }

                string coopDir = SafeDirectory(messageInterface.Assembly);
                if (!string.IsNullOrEmpty(coopDir))
                {
                    TryLoadSibling(coopDir, "protobuf-net.Core");
                    TryLoadSibling(coopDir, "protobuf-net");
                }

                string ownDir = SafeDirectory(typeof(IpcBridge).Assembly);
                string path = string.IsNullOrEmpty(ownDir)
                    ? IpcAssemblyFile
                    : Path.Combine(ownDir, IpcAssemblyFile);
                if (!File.Exists(path))
                {
                    _failed = true;
                    Log.Error("[ipc] 缺少 " + IpcAssemblyFile + "（应在 " + (ownDir ?? "?") + "）", null);
                    return false;
                }

                Assembly ipc = Assembly.LoadFrom(path);
                Type bridge = ipc.GetType(BridgeTypeName, true);
                if (bridge == null)
                {
                    _failed = true;
                    Log.Error("[ipc] " + BridgeTypeName + " 未找到", null);
                    return false;
                }

                _startServer = bridge.GetMethod("StartServer");
                _startClient = bridge.GetMethod("StartClient");
                _drainRequests = bridge.GetMethod("DrainRequests");
                _respond = bridge.GetMethod("Respond");
                _request = bridge.GetMethod("Request");
                _tryGet = bridge.GetMethod("TryGet");
                _drainUpdated = bridge.GetMethod("DrainUpdatedHeroes");
                _drainSeedRequests = bridge.GetMethod("DrainSeedRequests");
                _respondSeed = bridge.GetMethod("RespondSeed");
                _requestSeed = bridge.GetMethod("RequestSeed");
                _tryTakeSeed = bridge.GetMethod("TryTakeSeed");
                _broadcastAction = bridge.GetMethod("BroadcastAction");
                _drainActions = bridge.GetMethod("DrainActions");
                _reset = bridge.GetMethod("ResetAll");
                if (_startServer == null || _startClient == null || _drainRequests == null
                    || _respond == null || _request == null || _tryGet == null || _drainUpdated == null
                    || _drainSeedRequests == null || _respondSeed == null
                    || _requestSeed == null || _tryTakeSeed == null
                    || _broadcastAction == null || _drainActions == null)
                {
                    _failed = true;
                    Log.Error("[ipc] EventsBridge 的方法形状对不上", null);
                    return false;
                }

                _bridge = bridge;
                Log.Info("[ipc] 已加载 " + IpcAssemblyFile + "（Coop 的 Common 就绪后动态载入）");
                return true;
            }
            catch (Exception e)
            {
                _retryAtTick = unchecked(Environment.TickCount + RetryBackoffMs);
                Log.Warn("[ipc] 加载 IPC 程序集失败，" + (RetryBackoffMs / 1000) + " 秒后重试："
                    + e.GetType().Name + ": " + e.Message);
                return false;
            }
        }

        private static string SafeDirectory(Assembly assembly)
        {
            try
            {
                string location = assembly == null ? null : assembly.Location;
                return string.IsNullOrEmpty(location) ? null : Path.GetDirectoryName(location);
            }
            catch
            {
                return null;
            }
        }

        private static void TryLoadSibling(string directory, string simpleName)
        {
            try
            {
                if (Type.GetType("ProtoBuf." + simpleName.Replace("-", "_") + ", " + simpleName, false) != null)
                {
                    return;
                }
            }
            catch
            {
                // 忽略：下面统一按文件加载
            }
            try
            {
                string path = Path.Combine(directory, simpleName + ".dll");
                if (File.Exists(path))
                {
                    Assembly.LoadFrom(path);
                }
            }
            catch
            {
                // 已经加载过 / 版本冲突都不致命，真正的失败会在发消息时体现
            }
        }


        public static bool TryInstallServer()
        {
            lock (Gate)
            {
                if (!EnsureLoaded())
                {
                    return false;
                }
                try
                {
                    object result = _startServer.Invoke(null, new object[]
                    {
                        new Action<string>(Log.Info),
                        new Action<string>(m => Log.Error(m, null))
                    });
                    bool ok = result is bool && (bool)result;
                    return ok;
                }
                catch (Exception e)
                {
                    Log.Error("[ipc] 服务端订阅失败", e);
                    return false;
                }
            }
        }

        public static bool BroadcastAction(string kind, string actorId, string targetId,
            string extraId, string placeId)
        {
            if (!Available)
            {
                return false;
            }
            try
            {
                object result = _broadcastAction.Invoke(null, new object[]
                {
                    kind ?? string.Empty,
                    actorId ?? string.Empty,
                    targetId ?? string.Empty,
                    extraId ?? string.Empty,
                    placeId ?? string.Empty
                });
                return result is bool && (bool)result;
            }
            catch (Exception e)
            {
                Log.Warn("[actions] 行为播报发送失败：" + e.GetType().Name + ": " + e.Message);
                return false;
            }
        }

        public static void TickServer()
        {
            // 物品账本只处理文件标记，必须在 IPC Available 判断之前执行。
            ItemLedger.Tick();
            if (!Available)
            {
                return;
            }
            DrainEventRequests();
            DrainSeedRequests();
        }

        /// <summary>世界状态未恢复时不回答；客户端 2 秒后会重试，绝不临时编一套性格。</summary>
        private static void DrainSeedRequests()
        {
            try
            {
                object[] args = { null };
                object count = _drainSeedRequests.Invoke(null, args);
                int n = count is int ? (int)count : 0;
                if (n <= 0 || !PersonalityState.Ready)
                {
                    return;
                }
                object[] peers = args[0] as object[];
                if (peers == null)
                {
                    return;
                }
                int mode;
                string seed;
                int version;
                if (!PersonalityState.TrySnapshot(out mode, out seed, out version))
                {
                    return;
                }
                for (int i = 0; i < n && i < peers.Length; i++)
                {
                    _respondSeed.Invoke(null, new object[] { peers[i], mode, seed, version });
                }
            }
            catch (Exception e)
            {
                Log.Warn("[personality] 处理世界种子请求失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void DrainEventRequests()
        {
            try
            {
                object[] args = { null, null };
                object count = _drainRequests.Invoke(null, args);
                int n = count is int ? (int)count : 0;
                if (n <= 0)
                {
                    return;
                }
                object[] peers = args[0] as object[];
                string[] heroIds = args[1] as string[];
                if (peers == null || heroIds == null)
                {
                    return;
                }
                for (int i = 0; i < n && i < peers.Length && i < heroIds.Length; i++)
                {
                    string heroId = heroIds[i];
                    int total;
                    string[] lines = HeroEventsLines.BuildLines(heroId, 20, out total);
                    _respond.Invoke(null, new object[] { peers[i], heroId, lines, total });
                }
            }
            catch (Exception e)
            {
                Log.Warn("[ipc] 处理事件请求失败：" + e.GetType().Name + ": " + e.Message);
            }
        }


        public static bool TryInstallClient()
        {
            lock (Gate)
            {
                if (!EnsureLoaded())
                {
                    return false;
                }
                try
                {
                    object result = _startClient.Invoke(null, new object[]
                    {
                        new Action<string>(Log.Info),
                        new Action<string>(m => Log.Error(m, null))
                    });
                    bool ok = result is bool && (bool)result;
                    return ok;
                }
                catch (Exception e)
                {
                    Log.Error("[ipc] 客户端订阅失败", e);
                    return false;
                }
            }
        }

        public static bool TickClient()
        {
            if (!Available)
            {
                return false;
            }
            bool changed = false;
            try
            {
                object[] args = { 0, string.Empty, 0 };
                object arrived = _tryTakeSeed.Invoke(null, args);
                if (arrived is bool && (bool)arrived)
                {
                    changed = PersonalityState.ApplyClient((int)args[0], (string)args[1], (int)args[2]);
                }
                if (!PersonalityState.Ready)
                {
                    _requestSeed.Invoke(null, null);
                }
            }
            catch (Exception e)
            {
                Log.Warn("[personality] 世界种子客户端处理失败：" + e.GetType().Name + ": " + e.Message);
            }

            try
            {
                string[][] actions = _drainActions.Invoke(null, null) as string[][];
                if (actions != null)
                {
                    for (int i = 0; i < actions.Length; i++)
                    {
                        string[] row = actions[i];
                        if (row == null || row.Length != 5)
                        {
                            continue;
                        }
                        ClientNotifierBehavior.EnqueueServerAction(
                            row[0], row[1], row[2], row[3], row[4]);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("[actions] 行为播报客户端处理失败：" + e.GetType().Name + ": " + e.Message);
            }
            return changed;
        }

        public static void Request(string heroId)
        {
            if (!Available)
            {
                return;
            }
            try
            {
                object result = _request.Invoke(null, new object[] { heroId });
                if (!(result is bool) || !(bool)result)
                {
                    Log.Info("[events] 事件请求没发（10 秒冷却中，或还没连上服务端），先用本地记忆");
                }
            }
            catch (Exception e)
            {
                Log.Warn("[ipc] 发事件请求失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        public static bool TryGet(string heroId, out string[] lines)
        {
            lines = null;
            if (!Available)
            {
                return false;
            }
            try
            {
                object[] args = { heroId, null };
                object ok = _tryGet.Invoke(null, args);
                if (ok is bool && (bool)ok)
                {
                    lines = args[1] as string[];
                    return lines != null;
                }
            }
            catch (Exception e)
            {
                Log.Warn("[ipc] 取事件缓存失败：" + e.GetType().Name + ": " + e.Message);
            }
            return false;
        }

        public static string[] DrainUpdatedHeroes()
        {
            if (!Available)
            {
                return new string[0];
            }
            try
            {
                object result = _drainUpdated.Invoke(null, null);
                return result as string[] ?? new string[0];
            }
            catch (Exception e)
            {
                Log.Warn("[ipc] 取更新列表失败：" + e.GetType().Name + ": " + e.Message);
                return new string[0];
            }
        }
    }
}
