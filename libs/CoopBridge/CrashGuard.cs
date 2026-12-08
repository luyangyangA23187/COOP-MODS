using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

namespace CoopBridge
{
    /// <summary>
    /// 崩溃守卫：把 .NET 没兜住的异常原文落进模组日志。
    ///
    /// 为什么需要它：Bannerlord 崩溃时通常只有 WER 的 0xe0434352 / 0xc0000005，
    /// 游戏自己的 rgl_log 和 Coop 的 Coop_client.log 都不带托管栈，只能靠猜。
    /// 这里挂三个入口：
    ///   1) AppDomain.UnhandledException —— 真正会杀进程的那个异常，带完整 ToString()；
    ///   2) TaskScheduler.UnobservedTaskException —— 后台 Task 静默失败的常见来源；
    ///   3) AppDomain.FirstChanceException —— 只认堆栈里有本模组程序集的帧，
    ///      这样即使异常被上层 catch 掉，也能看到"我们的代码抛了什么"。
    /// 三个入口都去重，同类异常只写一次，不会把日志刷爆。
    /// </summary>
    public static class CrashGuard
    {
        private static int _installed;
        private static int _reported;
        private const int MaxReports = 40;
        private static readonly HashSet<string> Seen = new HashSet<string>();
        private static readonly object Gate = new object();

        /// <summary>装一次即可，可重复调用。</summary>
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
                    if (!IsOurs(e.Exception))
                    {
                        return;
                    }
                    Report(tag, "本模组代码抛出的异常", e.Exception, false);
                };

                Log.Info("[crash] 崩溃守卫已挂上（" + tag + "）：未处理异常 / 后台任务异常 / 本模组首次异常都会落盘");
            }
            catch (Exception e)
            {
                Log.Error("[crash] 崩溃守卫挂载失败: " + e.Message);
            }
        }

        private static bool IsOurs(Exception e)
        {
            if (e == null)
            {
                return false;
            }

            // 只看本模组程序集的帧。CoopBridge 是源码级共享库，编进模组自己的 DLL，
            // 所以 typeof(CrashGuard).Assembly 就是所在模组（AffixLoot / CoopBattleImmersion ...）。
            try
            {
                string assembly = typeof(CrashGuard).Assembly.GetName().Name;
                if (string.IsNullOrEmpty(assembly))
                {
                    return false;
                }

                string stack = e.StackTrace;
                if (stack == null)
                {
                    return false;
                }
                return stack.IndexOf("at " + assembly + ".", StringComparison.Ordinal) >= 0;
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