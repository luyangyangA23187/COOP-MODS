using System;
using System.IO;
using System.Text;

namespace CoopBridge
{
    /// <summary>日志等级。分发包默认只写 Error；本机放 mod_log_level.txt 或设 COOP_MOD_LOG 打开。</summary>
    internal enum LogLevel
    {
        Off = 0,
        Error = 1,
        Warn = 2,
        Info = 3,
        Debug = 4
    }

    /// <summary>源码级共享库按程序集各持有一份静态日志状态。</summary>
    internal static class Log
    {
        private const long MaxBytes = 4L * 1024 * 1024;
        private const string LevelFileName = "mod_log_level.txt";
        private const string LevelEnv = "COOP_MOD_LOG";
        private const LogLevel DefaultLevel = LogLevel.Error;

        private static readonly object Gate = new object();
        private static string _tag = "mod";
        private static string _path;
        private static LogLevel _level = DefaultLevel;
        private static LogLevel _baseLevel = DefaultLevel;

        public static string FilePath
        {
            get { return _path; }
        }

        public static LogLevel Level
        {
            get { return _level; }
        }

        public static bool DebugEnabled
        {
            get { return _level >= LogLevel.Debug; }
        }

        public static bool InfoEnabled
        {
            get { return _level >= LogLevel.Info; }
        }

        public static void Init(string tag, string filePath, bool debug)
        {
            lock (Gate)
            {
                _tag = string.IsNullOrEmpty(tag) ? "mod" : tag;
                _baseLevel = ResolveLevel(debug);
                _level = _baseLevel;
                if (!string.IsNullOrEmpty(filePath) && _level != LogLevel.Off)
                {
                    try
                    {
                        string dir = Path.GetDirectoryName(filePath);
                        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                        {
                            Directory.CreateDirectory(dir);
                        }

                        RotateIfNeeded(filePath);
                        _path = filePath;
                    }
                    catch
                    {
                        _path = null;
                    }
                }
                else
                {
                    _path = null;
                }
            }

            Info("log start: tag=" + _tag + " side=" + Env.Side + " level=" + _level + " path=" + (_path ?? "<none>"));
        }

        public static void SetDebug(bool on)
        {
            _level = on ? LogLevel.Debug : _baseLevel;
        }

        /// <summary>off/error/warn/info/debug；未知值保持当前等级。</summary>
        public static void SetLevel(string name)
        {
            LogLevel parsed;
            if (TryParseLevel(name, out parsed))
            {
                _level = parsed;
            }
        }

        public static void Debug(string message)
        {
            if (_level >= LogLevel.Debug)
            {
                Write("DEBUG", message);
            }
        }

        public static void Info(string message)
        {
            if (_level >= LogLevel.Info)
            {
                Write("INFO ", message);
            }
        }

        public static void Warn(string message)
        {
            if (_level >= LogLevel.Warn)
            {
                Write("WARN ", message);
            }
        }

        public static void Error(string message)
        {
            if (_level >= LogLevel.Error)
            {
                Write("ERROR", message);
            }
        }

        public static void Error(string message, Exception e)
        {
            if (_level >= LogLevel.Error)
            {
                Write("ERROR", message + (e == null ? string.Empty : " :: " + e));
            }
        }

        public static void Once(ref bool flag, string level, string message)
        {
            if (flag)
            {
                return;
            }

            flag = true;
            Write(level, message + "（后续同类信息不再记录）");
        }

        // 环境变量 > CoopData\mod_log_level.txt > 构建默认；每行不读文件。
        private static LogLevel ResolveLevel(bool debug)
        {
            LogLevel parsed;
            string env = ReadEnv(LevelEnv);
            if (TryParseLevel(env, out parsed))
            {
                return parsed;
            }

            try
            {
                string file = Path.Combine(Paths.DataRoot, LevelFileName);
                if (File.Exists(file))
                {
                    string text = File.ReadAllText(file).Trim();
                    if (TryParseLevel(text, out parsed))
                    {
                        return parsed;
                    }
                }
            }
            catch
            {
                // 读不到就用默认等级
            }

            return debug ? LogLevel.Debug : DefaultLevel;
        }

        private static string ReadEnv(string name)
        {
            try
            {
                return Environment.GetEnvironmentVariable(name);
            }
            catch
            {
                return null;
            }
        }

        private static bool TryParseLevel(string text, out LogLevel level)
        {
            level = DefaultLevel;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            switch (text.Trim().ToLowerInvariant())
            {
                case "off":
                case "0":
                    level = LogLevel.Off;
                    return true;
                case "error":
                case "1":
                    level = LogLevel.Error;
                    return true;
                case "warn":
                case "warning":
                case "2":
                    level = LogLevel.Warn;
                    return true;
                case "info":
                case "3":
                    level = LogLevel.Info;
                    return true;
                case "debug":
                case "4":
                    level = LogLevel.Debug;
                    return true;
                default:
                    return false;
            }
        }

        // 调用方必须持有 Gate；初始化和运行中追加共用同一条轮转路径。
        private static void RotateIfNeeded(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    return;
                }

                FileInfo info = new FileInfo(filePath);
                if (info.Length <= MaxBytes)
                {
                    return;
                }

                string old = filePath + ".1";
                if (File.Exists(old))
                {
                    File.Delete(old);
                }
                File.Move(filePath, old);
            }
            catch
            {
                // 轮转失败不影响继续写
            }
        }

        private static void Write(string level, string message)
        {
            if (_path == null)
            {
                return;
            }

            string line = DateTime.Now.ToString("HH:mm:ss.fff")
                + " [" + Env.Mark + "] [" + _tag + "] " + level + " " + (message ?? string.Empty);

            lock (Gate)
            {
                try
                {
                    RotateIfNeeded(_path);
                    File.AppendAllText(_path, line + Environment.NewLine, Encoding.UTF8);
                }
                catch
                {
                    // 日志失败绝不向上抛：模组功能不能因为写不了日志就停
                }
            }
        }
    }
}
