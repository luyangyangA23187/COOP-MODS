using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace CoopBridge
{
    /// <summary>当前进程在联机里的角色。</summary>
    internal enum Side
    {
        Unknown = 0,
        Client = 1,
        Server = 2,
    }

    /// <summary>
    /// 进程角色判定（唯一的判定入口）。
    ///
    /// 为什么不用 Coop 的 Common.ModInformation.IsServer 当唯一判据：它在
    /// OnSubModuleLoad 阶段两端都还是 false（Coop 要等到启动/加入联机时才写），
    /// 先问就会把专用服务器判成客户端。所以顺序是：
    ///   1. 程序集所在目录（专用服务器是 engine\bin\Win64_Shipping_Server）；
    ///   2. 命令行 / 进程名（/server、/dedicatedcustomserver、CoopServer*）；
    ///   3. 最后才参考 Coop 的 ModInformation.IsServer —— 只有它为 true 时才采信，
    ///      为 false 时不改变结论（可能还没初始化）。
    ///
    /// 结果只在判定为 Server 时缓存；客户端会在每次访问时重新看 Coop 的标记，
    /// 这样"先加载模组、后连上服务器"的场景也能纠正过来。
    /// </summary>
    internal static class Env
    {
        /// <summary>进程身份（目录/命令行/进程名）的判定结果：进程内不会变，只算一次。</summary>
        private static Side _processSide = Side.Unknown;

        /// <summary>Coop 的 ModInformation.IsServer 成员，解析一次就钉住（找不到时按 TTL 重试）。</summary>
        private static PropertyInfo _serverFlag;

        /// <summary>上次解析 IsServer 成员失败的时间（UINT_MAX 表示还没试过）。</summary>
        private static DateTime _serverFlagMissAt = DateTime.MinValue;

        public static Side Side
        {
            get
            {
                // 进程身份是常量：算一次就够。以前这里每次都重算，客户端于是每次都
                // Environment.GetCommandLineArgs() + Process.GetCurrentProcess()，
                // 而 Env.IsServer 在逐帧/逐事件的路径上被调（共 80 多处调用点）。
                if (_processSide == Side.Unknown)
                {
                    _processSide = DetectProcess();
                }

                if (_processSide == Side.Server)
                {
                    return Side.Server;
                }

                // 只有「进程看着像客户端」时才去问 Coop：它可能在连上服务器后由 false 变 true。
                // 读的是钉住的静态属性，没有分配，可以放心高频调用。
                return ReadCoopServerFlag() == 1 ? Side.Server : Side.Client;
            }
        }

        public static bool IsServer
        {
            get { return Side == Side.Server; }
        }

        public static bool IsClient
        {
            get { return Side == Side.Client; }
        }

        /// <summary>日志里的角色标记。</summary>
        public static string Mark
        {
            get { return IsServer ? "S" : "C"; }
        }

        /// <summary>会话开始/切换时调用：重新解析 Coop 的服务端标记（进程身份不变，不用重算）。</summary>
        public static void Refresh()
        {
            _serverFlag = null;
            _serverFlagMissAt = DateTime.MinValue;
        }

        /// <summary>Coop 是否已经加载（判断要不要走联机路径）。</summary>
        public static bool IsCoopLoaded
        {
            get { return CoopReflect.FindType("Common.ModInformation", "Common") != null; }
        }

        /// <summary>只判进程身份（目录 / 命令行 / 进程名）。这部分进程内永远不变。</summary>
        private static Side DetectProcess()
        {
            try
            {
                string baseDir = SafeBaseDir();
                if (Contains(baseDir, "Win64_Shipping_Server") || Contains(baseDir, "DedicatedServer"))
                {
                    return Side.Server;
                }

                if (LooksLikeServerCommandLine())
                {
                    return Side.Server;
                }
            }
            catch
            {
                // 判不出来就当客户端：后面还有 Coop 的标记兜底
            }

            return Side.Client;
        }

        /// <summary>
        /// Coop 的 ModInformation.IsServer：1 = true，0 = false，-1 = 读不到。
        /// 成员解析一次就钉住（找不到时 5 秒后重试，等 Coop 懒加载），之后每次只是一次静态属性读。
        /// </summary>
        private static int ReadCoopServerFlag()
        {
            PropertyInfo p = ResolveServerFlag();
            if (p == null)
            {
                return -1;
            }

            try
            {
                object v = p.GetValue(null, null);
                return v is bool && (bool)v ? 1 : 0;
            }
            catch
            {
                // Coop 换过一次容器/重载过类型：丢掉句柄，下次重新解析。
                _serverFlag = null;
                return -1;
            }
        }

        private static PropertyInfo ResolveServerFlag()
        {
            if (_serverFlag != null)
            {
                return _serverFlag;
            }

            if (_serverFlagMissAt != DateTime.MinValue && DateTime.UtcNow - _serverFlagMissAt < TimeSpan.FromSeconds(5))
            {
                return null;
            }

            try
            {
                Type t = CoopReflect.FindType("Common.ModInformation", "Common");
                if (t != null)
                {
                    PropertyInfo p = t.GetProperty("IsServer", BindingFlags.Public | BindingFlags.Static);
                    if (p != null && p.PropertyType == typeof(bool) && p.GetGetMethod() != null)
                    {
                        _serverFlag = p;
                        return p;
                    }
                }
            }
            catch
            {
                // 读不到就当未知
            }

            _serverFlagMissAt = DateTime.UtcNow;
            return null;
        }

        private static bool LooksLikeServerCommandLine()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                if (args != null && args.Length > 0 && Contains(args[0], "CoopServer"))
                {
                    return true;
                }

                for (int i = 1; args != null && i < args.Length; i++)
                {
                    string a = args[i] ?? string.Empty;
                    if (string.Equals(a, "/server", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(a, "/dedicatedcustomserver", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // 命令行读不到不算错
            }

            try
            {
                string name = Process.GetCurrentProcess().ProcessName;
                if (Contains(name, "CoopServer"))
                {
                    return true;
                }
            }
            catch
            {
                // 进程名读不到不算错
            }

            return false;
        }

        private static string SafeBaseDir()
        {
            try
            {
                return AppDomain.CurrentDomain.BaseDirectory ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static bool Contains(string text, string part)
        {
            return !string.IsNullOrEmpty(text)
                && text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
