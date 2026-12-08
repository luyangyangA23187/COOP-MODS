using System;
using System.IO;
using System.Text;

namespace CoopBridge
{
    /// <summary>源码级共享库按程序集各持有一份静态日志状态。</summary>
    internal static class Log
    {
        private const long MaxBytes = 4L * 1024 * 1024;

        private static readonly object Gate = new object();
        private static string _tag = "mod";
        private static string _path;
        private static bool _debug;

        public static string FilePath
        {
            get { return _path; }
        }

        public static bool DebugEnabled
        {
            get { return _debug; }
        }

        public static void Init(string tag, string filePath, bool debug)
        {
            lock (Gate)
            {
                _tag = string.IsNullOrEmpty(tag) ? "mod" : tag;
                _debug = debug;
                if (!string.IsNullOrEmpty(filePath))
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

            Info("log start: tag=" + _tag + " side=" + Env.Side + " path=" + (_path ?? "<none>"));
        }

        public static void SetDebug(bool on)
        {
            _debug = on;
        }

        public static void Debug(string message)
        {
            if (_debug)
            {
                Write("DEBUG", message);
            }
        }

        public static void Info(string message)
        {
            Write("INFO ", message);
        }

        public static void Warn(string message)
        {
            Write("WARN ", message);
        }

        public static void Error(string message)
        {
            Write("ERROR", message);
        }

        public static void Error(string message, Exception e)
        {
            Write("ERROR", message + (e == null ? string.Empty : " :: " + e));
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
            string line = DateTime.Now.ToString("HH:mm:ss.fff")
                + " [" + Env.Mark + "] [" + _tag + "] " + level + " " + (message ?? string.Empty);

            lock (Gate)
            {
                if (_path == null)
                {
                    return;
                }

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
