using System;
using System.IO;
using System.Reflection;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>
    /// 主 DLL → Coop 卫星（`AffixLoot.Coop.dll`）的反射桥。
    ///
    /// 为什么不直接在主 DLL 里引用 Coop 的 `Common.dll`：实测会**加载失败**
    /// （`Could not load file or assembly 'Common'`）——游戏加载模块程序集时会先做类型扫描，
    /// 那一步发生在 Coop 的常见程序集解析器生效之前。所以主 DLL 保持零 Coop 依赖，
    /// 卫星程序集在运行时、**确认 `Common` 已经被 Coop 加载之后**才 LoadFrom，
    /// 这样它绑定到的就是 Coop 自己那一份 Common。
    ///
    /// 卫星内部的消息收发走 CoopBridge.Msg（订阅用实例方法、由中间层强引用保活），
    /// 这里只负责加载入口与转调，不碰网络。
    /// </summary>
    internal static class SatelliteBridge
    {
        private static readonly object Sync = new object();

        private static Assembly _satellite;
        private static MethodInfo _initialize;
        private static MethodInfo _send;
        private static bool _missingWarned;

        /// <summary>加载（一次）+ 初始化（每次进战役都要重跑：Coop 每个会话重建容器）。</summary>
        public static void Initialize()
        {
            if (!Env.IsCoopLoaded)
            {
                return; // 单机不需要网络层
            }

            lock (Sync)
            {
                if (!EnsureLoaded())
                {
                    return;
                }
            }

            try
            {
                _initialize?.Invoke(null, null);
            }
            catch (Exception e)
            {
                Log.Error("[net] 初始化 Coop 卫星失败: " + e.Message);
            }
        }

        /// <summary>
        /// 发一条附魔台请求。返回 false 表示没发出去（单机/卫星没加载/连不上）。
        /// </summary>
        public static bool Send(int op, string heroId, string items, string targetItemId,
            string targetModifierId, string newModifierId, int level)
        {
            if (!Env.IsCoopLoaded)
            {
                Log.Info("[net] 发不出去：不是联机环境");
                return false;
            }

            lock (Sync)
            {
                if (!EnsureLoaded() || _send == null)
                {
                    Log.Info("[net] 发不出去：卫星程序集没加载（见上面的日志）");
                    return false;
                }
            }

            try
            {
                object result = _send.Invoke(null, new object[]
                {
                    op, heroId, items, targetItemId, targetModifierId, newModifierId, level
                });
                return result is bool && (bool)result;
            }
            catch (Exception e)
            {
                Log.Error("[net] 调用 Coop 卫星发送失败: " + e.Message);
                return false;
            }
        }

        /// <summary>会话重置：程序集已加载就不用重载，但下次进战役必须重新 Initialize。</summary>
        public static void Reset()
        {
            lock (Sync)
            {
                _missingWarned = false;
            }
        }

        private static bool EnsureLoaded()
        {
            if (_satellite != null)
            {
                return true;
            }

            // 单机不需要；Coop 的 Common 还没加载好也先不加载（否则会绑到不存在的程序集上）
            if (!Env.IsCoopLoaded || CoopReflect.FindAssembly("Common") == null)
            {
                Log.Debug("[net] 等 Coop 的 Common 就绪后再加载卫星程序集");
                return false;
            }

            try
            {
                string dir = Paths.ModuleDir;
                string path = string.IsNullOrEmpty(dir)
                    ? "AffixLoot.Coop.dll"
                    : Path.Combine(dir, "AffixLoot.Coop.dll");

                if (!File.Exists(path))
                {
                    if (!_missingWarned)
                    {
                        _missingWarned = true;
                        Log.Warn("[net] 找不到卫星程序集: " + path + "（联机附魔台不可用，单机不受影响）");
                    }
                    return false;
                }

                Assembly asm = Assembly.LoadFrom(path);
                Type type = asm.GetType("AffixLoot.Coop.CoopBridge", true);
                _initialize = type.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Static);
                _send = type.GetMethod("Send", BindingFlags.Public | BindingFlags.Static);
                if (_initialize == null || _send == null)
                {
                    Log.Error("[net] 卫星程序集缺少入口（Initialize/Send），联机附魔台不可用");
                    return false;
                }

                _satellite = asm;
                Log.Info("[net] 已加载 Coop 卫星程序集: " + path);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[net] 加载卫星程序集失败: " + e.Message);
                return false;
            }
        }
    }
}
