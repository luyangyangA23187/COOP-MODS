using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace CoopBridge
{
    internal enum Side
    {
        Unknown = 0,
        Client = 1,
        Server = 2,
    }

    /// <summary>OnSubModuleLoad 时 Coop IsServer 两端都 false，必须先判进程身份且只采信其 true；Server 进程结论缓存，客户端每次重读 Coop 标记。</summary>
    internal static class Env
    {
        private static Side _processSide = Side.Unknown;

        private static PropertyInfo _serverFlag;

        private static DateTime _serverFlagMissAt = DateTime.MinValue;

        public static Side Side
        {
            get
            {
                // 进程身份是常量，算一次就够；Env.IsServer 在逐帧路径上被调，重算要每次读命令行和进程名。
                if (_processSide == Side.Unknown)
                {
                    _processSide = DetectProcess();
                }

                if (_processSide == Side.Server)
                {
                    return Side.Server;
                }

                // 只有进程看着像客户端时才问 Coop：它可能在连上服务器后由 false 变 true。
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

        public static string Mark
        {
            get { return IsServer ? "S" : "C"; }
        }

        /// <summary>会话开始/切换时调用：重新解析 Coop 标记（进程身份不变）。</summary>
        public static void Refresh()
        {
            _serverFlag = null;
            _serverFlagMissAt = DateTime.MinValue;
        }

        public static bool IsCoopLoaded
        {
            get { return CoopReflect.FindType("Common.ModInformation", "Common") != null; }
        }

        private static Type _containerProvider;

        private static MethodInfo _tryGetContainer;

        private static bool _containerProviderFound;

        /// <summary>Coop 是否真在跑一个会话（已连服务器，或本进程已起服务端）。只装了 Coop 模块的单机返回 false。</summary>
        public static bool InCoopSession
        {
            get
            {
                Type t = ResolveContainerProvider();
                if (t == null)
                {
                    return false;
                }

                // BannerlordCoop 的 ContainerProvider.Alive 是静态字段初始化器（恒为 false），改调 TryGetContainer 判活。
                if (_tryGetContainer != null)
                {
                    try
                    {
                        object[] args = new object[] { null };
                        object ok = _tryGetContainer.Invoke(null, args);
                        return ok is bool && (bool)ok;
                    }
                    catch
                    {
                        return false;
                    }
                }

                return CoopNet.Resolve("Common.Network.INetwork") != null;
            }
        }

        /// <summary>端判定是否可信：进程身份已确认是服务端，或 Coop 的服务端标志读得到。</summary>
        public static bool SideKnown
        {
            get { return _processSide == Side.Server || ReadCoopServerFlag() >= 0; }
        }

        private static Type ResolveContainerProvider()
        {
            // 找不到时下次再找：Coop 程序集可能晚于本模块加载。
            if (_containerProviderFound)
            {
                return _containerProvider;
            }

            _containerProvider = CoopReflect.FindType("GameInterface.ContainerProvider", "GameInterface");
            if (_containerProvider != null)
            {
                _tryGetContainer = FindTryGetContainer(_containerProvider);
                _containerProviderFound = true;
            }
            return _containerProvider;
        }

        private static MethodInfo FindTryGetContainer(Type containerProvider)
        {
            try
            {
                MethodInfo[] methods = containerProvider.GetMethods(BindingFlags.Public | BindingFlags.Static);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo m = methods[i];
                    if (m.Name == "TryGetContainer" && !m.IsGenericMethodDefinition)
                    {
                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length == 1 && ps[0].ParameterType.IsByRef)
                        {
                            return m;
                        }
                    }
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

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
                // ignore
            }

            return Side.Client;
        }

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
                // 类型被换容器/重载过：丢掉句柄，下次重新解析。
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
                // ignore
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
                // ignore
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
                // ignore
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
