using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

namespace CoopBridge
{
    /// <summary>Bannerlord 的 rgl_log 与 Coop_client.log 不带托管栈；FirstChanceException 只记录含本模组程序集帧的异常。</summary>
    internal static class CrashGuard
    {
        private static int _installed;
        private static int _reported;
        private const int MaxReports = 40;
        private static readonly Assembly OwnAssembly = typeof(CrashGuard).Assembly;
        private static readonly string OwnPrefix = BuildOwnPrefix();
        private static readonly HashSet<string> Seen = new HashSet<string>();
        private static readonly object Gate = new object();

        [ThreadStatic]
        private static bool _inHandler;

        public static void Install(string tag)
        {
            if (Interlocked.Exchange(ref _installed, 1) != 0)
            {
                return;
            }

            try
            {
                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
                {
                    Report(tag, "未处理异常（进程会退出）", e.ExceptionObject as Exception, true);
                };

                TaskScheduler.UnobservedTaskException += delegate(object sender, UnobservedTaskExceptionEventArgs e)
                {
                    Report(tag, "未观察的后台任务异常", e.Exception, false);
                };

                AppDomain.CurrentDomain.FirstChanceException += delegate(object sender, FirstChanceExceptionEventArgs e)
                {
                    if (_inHandler || Volatile.Read(ref _reported) >= MaxReports)
                    {
                        return;
                    }

                    _inHandler = true;
                    try
                    {
                        if (!IsOurs(e.Exception))
                        {
                            return;
                        }
                        Report(tag, "本模组代码抛出的异常", e.Exception, false);
                    }
                    finally
                    {
                        _inHandler = false;
                    }
                };

                Log.Info("[crash] 崩溃守卫已挂上（" + tag + "）：未处理异常 / 后台任务异常 / 本模组首次异常都会落盘");
            }
            catch (Exception e)
            {
                Log.Error("[crash] 崩溃守卫挂载失败: " + e.Message);
            }
        }

        private static string BuildOwnPrefix()
        {
            try
            {
                string name = OwnAssembly.GetName().Name;
                return string.IsNullOrEmpty(name) ? null : "at " + name + ".";
            }
            catch
            {
                return null;
            }
        }

        private static bool IsOurs(Exception e)
        {
            if (e == null || OwnPrefix == null)
            {
                return false;
            }

            // CoopBridge 是源码级共享库，编进模组自己的 DLL，所以 OwnAssembly 就是所在模组。
            try
            {
                MethodBase site = e.TargetSite;
                if (site != null && site.DeclaringType != null && site.DeclaringType.Assembly == OwnAssembly)
                {
                    return true;
                }

                string stack = e.StackTrace;
                if (stack == null)
                {
                    return false;
                }
                return stack.IndexOf(OwnPrefix, StringComparison.Ordinal) >= 0;
            }
            catch
            {
                return false;
            }
        }

        private static void Report(string tag, string kind, Exception e, bool fatal)
        {
            if (e == null)
            {
                return;
            }

            string body;
            try
            {
                body = e.ToString();
            }
            catch
            {
                body = e.GetType().FullName + ": " + e.Message;
            }

            string key = e.GetType().FullName + "|" + FirstFrame(body);
            lock (Gate)
            {
                if (!Seen.Add(key))
                {
                    return;
                }
                if (_reported >= MaxReports)
                {
                    return;
                }
                _reported++;
            }

            Log.Error("[crash] " + kind + "｜模组=" + tag + "｜致命=" + (fatal ? "是" : "否") + "｜" + e.GetType().FullName + ": " + e.Message);
            Log.Error("[crash] ---- 以下是完整异常（含栈）----");
            Log.Error(body);
            Log.Error("[crash] ---- 异常结束 ----");
        }

        private static string FirstFrame(string body)
        {
            if (string.IsNullOrEmpty(body))
            {
                return string.Empty;
            }

            int index = body.IndexOf("\n", StringComparison.Ordinal);
            return index < 0 ? body : body.Substring(0, index);
        }
    }
}