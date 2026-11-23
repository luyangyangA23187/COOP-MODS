using System;
using System.IO;
using System.Text;

namespace CoopFamily
{
    /// <summary>
    /// 极简日志：同时写控制台（专用服务器会收进 coop-server-*.log）和文件，
    /// 不依赖 TaleWorlds 的任何 UI 组件，服务端/客户端都能用。
    ///
    /// 行格式： MM-dd HH:mm:ss [角色][级别] 正文
    /// 角色：S = 专用服务器，C = 客户端，? = 还没探测出来。
    /// 服务端和本机客户端会写**同一个** CoopData\CoopFamily.log（同一台机器时），
    /// 所以角色标记和日期是必需的——之前的日志只有 HH:mm:ss，跨天之后完全分不清
    /// 哪一行是哪一方、哪一天。
    /// </summary>
    internal static class Log
    {
        private static readonly object Gate = new object();
        private static string _file;
        private static string _role;

        public static void Init(string coopDataDir)
        {
            try
            {
                string dir = string.IsNullOrEmpty(coopDataDir) ? null : coopDataDir;

                // 没解析到 CoopData 目录时不能静默丢掉日志（线上就踩到过一次：
                // 服务器那份配置直接 0 字节，只能靠存档反推）。这里退到
                // 文档目录并主动创建，再退到临时目录。
                if (string.IsNullOrEmpty(dir))
                {
                    dir = FallbackDir();
                }

                if (string.IsNullOrEmpty(dir))
                {
                    _file = null;
                    return;
                }

                Directory.CreateDirectory(dir);
                _file = Path.Combine(dir, "CoopFamily.log");
            }
            catch
            {
                _file = null;
            }
        }

        /// <summary>探测出自己是服务端还是客户端之后调用一次（避免在写日志时递归探测）。</summary>
        public static void SetRole(string role)
        {
            _role = role;
        }

        public static string FilePath
        {
            get { return _file; }
        }

        private static string Role
        {
            get { return string.IsNullOrEmpty(_role) ? "?" : _role; }
        }

        private static string FallbackDir()
        {
            try
            {
                string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (!string.IsNullOrEmpty(documents))
                {
                    return Path.Combine(documents, "Mount and Blade II Bannerlord", "CoopData");
                }
            }
            catch
            {
                // ignore
            }

            try
            {
                string temp = Path.GetTempPath();
                if (!string.IsNullOrEmpty(temp))
                {
                    return Path.Combine(temp, "CoopFamily");
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        public static void Info(string message)
        {
            Write("INFO", message);
        }

        public static void Warn(string message)
        {
            Write("WARN", message);
        }

        public static void Error(string message)
        {
            Write("ERROR", message);
        }

        public static void Error(string message, Exception e)
        {
            Write("ERROR", message + Environment.NewLine + (e == null ? string.Empty : e.ToString()));
        }

        private static void Write(string level, string message)
        {
            string line = DateTime.Now.ToString("MM-dd HH:mm:ss")
                + " [" + Role + "][" + level + "] " + message;

            // 注意：不要往 Console 写。专用服务器的控制台由 Serilog 独占，
            // 混写会把日志行撕开（实测会变成 "ERROR: Serilo[CoopFamily] ..."）。
            if (_file == null)
            {
                return;
            }

            try
            {
                lock (Gate)
                {
                    File.AppendAllText(_file, line + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch
            {
                // ignore
            }
        }
    }
}
