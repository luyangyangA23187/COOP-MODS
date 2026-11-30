using System;
using System.IO;
using System.Text;

namespace CoopBridge
{
    /// <summary>
    /// 统一日志。每个模组（= 每个程序集，因为本库是源码级编译进去的）持有自己的一份。
    ///
    /// 设计要点（都是踩过的坑）：
    ///   · 行首带角色标记 [S]/[C]，联机排障时一眼看出这行来自哪一端；
    ///   · 写盘加锁，避免 Harmony 回调与主线程交叉写文件；
    ///   · 超过 4 MB 自动轮转成 .1（只保留一代），长期挂着不会把盘写满；
    ///   · Debug 级别受模组自己的开关控制，默认关；失败路径只写一次（需要调用的地方自己节流）。
    /// </summary>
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

                        if (File.Exists(filePath))
                        {
                            FileInfo fi = new FileInfo(filePath);
                            if (fi.Length > MaxBytes)
                            {
                                string old = filePath + ".1";
                                try
                                {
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
                        }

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

        /// <summary>只在第一次命中时写一条，用来给高频失败路径降噪。</summary>
        public static void Once(ref bool flag, string level, string message)
        {
            if (flag)
            {
                return;
            }

            flag = true;
            Write(level, message + "（后续同类信息不再记录）");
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
