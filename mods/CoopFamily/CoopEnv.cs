using System;
using System.Reflection;

namespace CoopFamily
{
    /// <summary>
    /// 判断自己是「权威端（服务端）」还是「客户端」。
    ///
    /// Coop 的 Common.dll 里有 public static bool ModInformation.IsServer。
    /// 这里用反射读取，避免编译期硬依赖 Coop 程序集——单机环境下没有 Coop，
    /// 就当成权威端处理。
    /// </summary>
    internal static class CoopEnv
    {
        private static bool? _isServer;
        private static bool? _isCoopPresent;

        public static bool IsServer
        {
            get
            {
                if (!_isServer.HasValue)
                {
                    _isServer = DetectIsServer(out bool present);
                    _isCoopPresent = present;
                }
                return _isServer.Value;
            }
        }

        public static bool IsCoopPresent
        {
            get
            {
                if (!_isCoopPresent.HasValue)
                {
                    IsServer.ToString();
                }
                return _isCoopPresent.GetValueOrDefault(false);
            }
        }

        private static bool DetectIsServer(out bool coopPresent)
        {
            coopPresent = false;

            try
            {
                Type type = FindType("Common.ModInformation");
                if (type != null)
                {
                    coopPresent = true;

                    PropertyInfo property = type.GetProperty(
                        "IsServer", BindingFlags.Public | BindingFlags.Static);

                    if (property != null)
                    {
                        object value = property.GetValue(null, null);
                        if (value is bool flag)
                        {
                            return flag;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("ModInformation lookup failed: " + e.Message);
            }

            // 兜底：看进程名。专用服务器是 BannerlordCoopServer.exe，
            // 客户端是 Bannerlord.exe。
            try
            {
                string processName = System.Diagnostics.Process.GetCurrentProcess().ProcessName;
                Log.Info("process=" + processName + " (ModInformation not found, using process name)");

                if (processName.IndexOf("CoopServer", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
                if (processName.IndexOf("Bannerlord", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }
            }
            catch (Exception e)
            {
                Log.Warn("process name lookup failed: " + e.Message);
            }

            // 都判断不出来（单机/测试环境）：当作权威端
            return true;
        }

        private static Type FindType(string fullName)
        {
            try
            {
                Type direct = Type.GetType(fullName + ", Common", false);
                if (direct != null)
                {
                    return direct;
                }
            }
            catch
            {
                // ignore
            }

            try
            {
                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        Type type = assembly.GetType(fullName, false);
                        if (type != null)
                        {
                            return type;
                        }
                    }
                    catch
                    {
                        // ignore
                    }
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }
    }
}
