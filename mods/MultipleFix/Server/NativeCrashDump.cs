using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using CoopBridge;

namespace MultipleFix
{
    /// <summary>
    /// 服务端原生崩溃转储。Coop 的 Watchdog 崩溃收集器会独占进程唯一的调试器槽
    /// （ServerTUI --help 写明），WER / AeDebug 都拿不到异常，所以由进程自己在
    /// 第二机会异常里写 minidump，用来定位 0xC0000005 这类原生崩溃。
    /// </summary>
    internal static class NativeCrashDump
    {
        private const uint ExceptionAccessViolation = 0xC0000005;
        private const uint ExceptionIllegalInstruction = 0xC000001D;
        private const uint ExceptionFailFast = 0xC0000409;

        private const uint MiniDumpWithFullMemory = 0x00000002;
        private const uint MiniDumpWithUnloadedModules = 0x00000020;
        private const uint MiniDumpWithThreadInfo = 0x00001000;

        private const int ExceptionContinueSearch = 0;

        private delegate int VectoredHandler(IntPtr exceptionPointers);

        [DllImport("kernel32.dll")]
        private static extern IntPtr AddVectoredExceptionHandler(uint first, IntPtr handler);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        [DllImport("dbghelp.dll", SetLastError = true)]
        private static extern bool MiniDumpWriteDump(
            IntPtr process,
            uint processId,
            IntPtr file,
            uint dumpType,
            IntPtr exceptionParam,
            IntPtr userStreamParam,
            IntPtr callbackParam);

        private static VectoredHandler _handler;
        private static int _installed;
        private static int _dumped;
        private static string _dir;

        /// <summary>默认关闭：设 MULTIPLEFIX_CRASH_DUMP=1 才安装转储。</summary>
        public static bool IsEnabled
        {
            get
            {
                string value = ReadEnv("MULTIPLEFIX_CRASH_DUMP");
                return value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
            }
        }

        public static void Install()
        {
            if (Interlocked.Exchange(ref _installed, 1) != 0)
            {
                return;
            }

            try
            {
                _dir = ResolveDumpDir();
                _handler = OnException;
                IntPtr fn = Marshal.GetFunctionPointerForDelegate(_handler);
                AddVectoredExceptionHandler(0, fn);
                Log.Info("[dump] 原生崩溃转储已就位（第二机会异常 -> 全量 minidump）：" + _dir);
            }
            catch (Exception e)
            {
                Log.Error("[dump] 安装失败，崩溃时不会有 dump", e);
            }
        }

        private static string ResolveDumpDir()
        {
            string overridden = ReadEnv("MULTIPLEFIX_DUMP_DIR");
            if (!string.IsNullOrEmpty(overridden))
            {
                return overridden;
            }

            string logFile = Paths.LogFile("multiple_fix.log", "MULTIPLEFIX");
            string dir = Path.GetDirectoryName(logFile);
            if (string.IsNullOrEmpty(dir))
            {
                dir = Paths.ModuleDir;
            }

            return Path.Combine(dir, "crash-dumps");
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

        private static int OnException(IntPtr exceptionPointers)
        {
            try
            {
                if (exceptionPointers == IntPtr.Zero || _dumped != 0)
                {
                    return ExceptionContinueSearch;
                }

                bool x64 = IntPtr.Size == 8;
                IntPtr record = Marshal.ReadIntPtr(exceptionPointers);
                if (record == IntPtr.Zero)
                {
                    return ExceptionContinueSearch;
                }

                uint code = (uint)Marshal.ReadInt32(record);
                // EXCEPTION_RECORD: code(0) flags(4) nested(8) address(x64:16 / x86:12)
                IntPtr address = Marshal.ReadIntPtr(record, x64 ? 16 : 12);

                if (code != ExceptionAccessViolation && code != ExceptionIllegalInstruction && code != ExceptionFailFast)
                {
                    return ExceptionContinueSearch;
                }

                if (Interlocked.Exchange(ref _dumped, 1) != 0)
                {
                    return ExceptionContinueSearch;
                }

                string where = DescribeAddress(address);
                Log.Error("[dump] 未处理原生异常 code=0x" + code.ToString("X8")
                    + " address=0x" + ((long)address).ToString("X") + " " + where);

                Directory.CreateDirectory(_dir);
                string path = Path.Combine(
                    _dir,
                    "native-crash-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + GetCurrentProcessId() + ".dmp");

                // 在本进程里直接 MiniDumpWriteDump 必失败（ERROR_NOACCESS），
                // 改成让运行时的 createdump.exe 从外部抓，它走的是标准的进程外转储路径。
                string createdump = Path.Combine(
                    Path.GetDirectoryName(typeof(object).Assembly.Location) ?? string.Empty,
                    "createdump.exe");

                if (File.Exists(createdump))
                {
                    Log.Error("[dump] 抓取 " + path + "（createdump -h）");
                    ProcessStartInfo psi = new ProcessStartInfo(createdump, "-f \"" + path + "\" -h " + GetCurrentProcessId());
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;

                    using (Process child = Process.Start(psi))
                    {
                        string stdout = child.StandardOutput.ReadToEnd();
                        string stderr = child.StandardError.ReadToEnd();
                        child.WaitForExit(180000);
                        Log.Error("[dump] createdump exit=" + child.ExitCode + " " + (stdout + " " + stderr).Trim());
                    }
                }
                else
                {
                    Log.Error("[dump] 找不到 createdump.exe，退回进程内 MiniDumpWriteDump");
                    bool ok;
                    int err;
                    using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                    {
                        ok = MiniDumpWriteDump(
                            GetCurrentProcess(),
                            GetCurrentProcessId(),
                            fs.SafeFileHandle.DangerousGetHandle(),
                            MiniDumpWithFullMemory | MiniDumpWithUnloadedModules | MiniDumpWithThreadInfo,
                            exceptionPointers,
                            IntPtr.Zero,
                            IntPtr.Zero);
                        err = Marshal.GetLastWin32Error();
                        fs.Flush();
                    }

                    Log.Error("[dump] 进程内转储 ok=" + ok + " err=" + err);
                }

                try
                {
                    long size = new FileInfo(path).Length;
                    Log.Error("[dump] 完成 文件=" + path + " 大小=" + size);
                }
                catch
                {
                    // 文件可能没生成
                }
            }
            catch (Exception e)
            {
                try
                {
                    Log.Error("[dump] 转储失败", e);
                }
                catch
                {
                    // 崩溃线程上不能再抛
                }
            }

            return ExceptionContinueSearch;
        }

        private static string DescribeAddress(IntPtr address)
        {
            long target = (long)address;
            try
            {
                using (Process p = Process.GetCurrentProcess())
                {
                    foreach (ProcessModule m in p.Modules)
                    {
                        long start = (long)m.BaseAddress;
                        if (target >= start && target < start + m.ModuleMemorySize)
                        {
                            return m.ModuleName + "+0x" + (target - start).ToString("X");
                        }
                    }
                }
            }
            catch
            {
                // 枚举模块可能失败，忽略
            }

            return "(未知模块)";
        }
    }
}
