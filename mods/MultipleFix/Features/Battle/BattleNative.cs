using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using CoopBridge;
using TaleWorlds.MountAndBlade;

namespace MultipleFix
{
    /// <summary>
    /// Limitless 原生扩容层的 Coop 适配。
    ///
    /// Coop 使用自己的网络会话，不能拿 GameNetwork.IsMultiplayer 把它当成原生多人模式。
    /// 原生容量必须在第一场战斗前、初始主菜单阶段一次性设置；专用服务器不渲染 Agent，跳过。
    /// 所有客户端都预留同一份容量，不依赖客户端能否读到服务器的 battle_size。
    /// </summary>
    internal static class BattleNative
    {
        internal const int AgentCapacity = 6750;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int InitializeDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate uint CapacityDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate double AnimationIntervalDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr StatusDelegate();

        private static readonly object Gate = new object();
        private static IntPtr _module;
        private static CapacityDelegate _capacity;
        private static StatusDelegate _status;
        private static bool _attempted;
        private static bool _initialized;

        internal static string LastError { get; private set; }

        internal static uint Capacity
        {
            get
            {
                if (!_initialized || _capacity == null || GetModuleHandleW("Limitless.Patcher.dll") != _module)
                {
                    return 0;
                }
                return _capacity();
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern IntPtr GetModuleHandleW(string moduleName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern uint GetModuleFileNameW(IntPtr module, StringBuilder path, int size);

        internal static bool InitializeFromMenu()
        {
            if (Env.IsServer)
            {
                return false;
            }

            lock (Gate)
            {
                if (_initialized)
                {
                    return Capacity != 0;
                }
                if (_attempted)
                {
                    return false;
                }

                _attempted = true;
                try
                {
                    return InitializeOnce();
                }
                catch (Exception e)
                {
                    LastError = e.GetBaseException().Message;
                    Log.Error("[battle-native] 初始化失败，人数覆盖退回原生容量；请重启游戏后再试: " + e);
                    return false;
                }
            }
        }

        private static bool InitializeOnce()
        {
            Config cfg = MultipleFixSubModule.Cfg ?? new Config();
            string systemDir = Path.GetFullPath(Path.Combine(Paths.ModuleRoot, "System"));
            string patcherPath = Path.Combine(systemDir, "Limitless.Patcher.dll");
            string injectorPath = Path.Combine(systemDir, "Limitless.Injector.exe");
            if (!File.Exists(patcherPath) || !File.Exists(injectorPath))
            {
                throw new FileNotFoundException("MultipleFix\\System 缺少 Limitless 原生组件", systemDir);
            }

            WriteNativeIni(Path.Combine(systemDir, "Limitless.ini"), cfg);
            _module = GetModuleHandleW("Limitless.Patcher.dll");
            if (_module == IntPtr.Zero)
            {
                using (Process current = Process.GetCurrentProcess())
                {
                    ProcessStartInfo start = new ProcessStartInfo
                    {
                        FileName = injectorPath,
                        Arguments = "--pid " + current.Id + " \"" + patcherPath + "\"",
                        WorkingDirectory = systemDir,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using (Process injector = Process.Start(start))
                    {
                        if (injector == null || !injector.WaitForExit(45000))
                        {
                            throw new InvalidOperationException("原生组件加载超过 45 秒，未重复尝试");
                        }
                        if (injector.ExitCode != 0)
                        {
                            throw new InvalidOperationException("原生组件加载器退出码 " + injector.ExitCode);
                        }
                    }
                }
                _module = GetModuleHandleW("Limitless.Patcher.dll");
            }
            if (_module == IntPtr.Zero)
            {
                throw new InvalidOperationException("Limitless.Patcher.dll 未载入当前游戏进程");
            }

            string loadedPath = GetModulePath(_module);
            if (!string.Equals(Path.GetFullPath(loadedPath), patcherPath, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("已加载另一份 Limitless.Patcher.dll，请移除旧 Limitless 模组并重启: " + loadedPath);
            }

            InitializeDelegate initialize = Resolve<InitializeDelegate>(_module, "Limitless_InitializeSinglePlayerFromMenu");
            _capacity = Resolve<CapacityDelegate>(_module, "Limitless_GetCapacity");
            CapacityDelegate features = Resolve<CapacityDelegate>(_module, "Limitless_GetFeatures");
            AnimationIntervalDelegate animation = Resolve<AnimationIntervalDelegate>(_module, "Limitless_GetAnimationIntervalMs");
            _status = Resolve<StatusDelegate>(_module, "Limitless_GetStatus");

            int result = initialize();
            string status = ReadStatus();
            if (result != 1)
            {
                throw new InvalidOperationException("原生补丁拒绝初始化: " + status);
            }

            uint capacity = _capacity();
            uint wantedFeatures = FeatureMask(cfg);
            double wantedAnimation = cfg.BattlePerformance ? cfg.BattleAnimationIntervalMs : 0.0;
            double actualAnimation = animation();
            if (capacity != AgentCapacity || features() != wantedFeatures
                || double.IsNaN(actualAnimation) || double.IsInfinity(actualAnimation)
                || Math.Abs(actualAnimation - wantedAnimation) > 0.000001
                || DefaultBattleMissionAgentSpawnLogic.MaxNumberOfAgentsForMission != capacity)
            {
                throw new InvalidOperationException("原生容量/性能参数与引擎读回值不一致: capacity=" + capacity
                    + ", features=" + features() + ", animation=" + actualAnimation
                    + ", engine=" + DefaultBattleMissionAgentSpawnLogic.MaxNumberOfAgentsForMission);
            }

            _initialized = true;
            LastError = null;
            Log.Info("[battle-native] Agent 总容量=" + capacity + "（含坐骑）；性能优化=" + cfg.BattlePerformance
                + (cfg.BattlePerformance ? "，远处动画间隔=" + wantedAnimation.ToString("0.###", CultureInfo.InvariantCulture) + "ms" : string.Empty)
                + "；状态: " + status);

            // 容量已经生效时，托管生成预算失败也不能撤掉原生补丁；明确报错并保留原版生成路径。
            if (!BattleSpawnBudget.Install())
            {
                Log.Error("[battle-size] 托管生成预算未安装，保留原生容量并退回原版生成规则: "
                    + BattleSpawnBudget.LastError);
            }
            return true;
        }

        private static uint FeatureMask(Config cfg)
        {
            if (cfg == null || !cfg.BattlePerformance)
            {
                return 0;
            }
            // bit0（尸体）不移植；动画、查询、导航网格、目标惩罚分别对应 bit1~bit4。
            return 2u | 4u | 8u | 16u;
        }

        private static void WriteNativeIni(string path, Config cfg)
        {
            bool performance = cfg != null && cfg.BattlePerformance;
            double interval = cfg == null ? 350.0 : cfg.BattleAnimationIntervalMs;
            string text = "; Generated by MultipleFix. Edit MultipleFix settings and restart the game.\r\n"
                + "[Limitless]\r\n"
                + "AgentLimit=" + AgentCapacity.ToString(CultureInfo.InvariantCulture) + "\r\n"
                + "RealUnlimitedCorpses=false\r\n"
                + "CustomAnimationSampling=" + (performance ? "true" : "false") + "\r\n"
                + "DistantAnimationIntervalMs=" + interval.ToString("R", CultureInfo.InvariantCulture) + "\r\n"
                + "OptimizeAgentCalls=" + (performance ? "true" : "false") + "\r\n"
                + "AgentNavmeshOptimisation=" + (performance ? "true" : "false") + "\r\n"
                + "AgentTargetPenaltyOptimizations=" + (performance ? "true" : "false") + "\r\n";

            if (File.Exists(path) && string.Equals(File.ReadAllText(path), text, StringComparison.Ordinal))
            {
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, text, new UTF8Encoding(false));
                File.Copy(temporary, path, true);
            }
            finally
            {
                if (File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }
        }

        private static string GetModulePath(IntPtr module)
        {
            StringBuilder path = new StringBuilder(32768);
            uint length = GetModuleFileNameW(module, path, path.Capacity);
            if (length == 0 || length >= path.Capacity)
            {
                throw new InvalidOperationException("无法读取原生组件路径");
            }
            string value = path.ToString();
            return value.StartsWith("\\\\?\\", StringComparison.Ordinal) ? value.Substring(4) : value;
        }

        private static T Resolve<T>(IntPtr module, string name) where T : class
        {
            IntPtr address = GetProcAddress(module, name);
            if (address == IntPtr.Zero)
            {
                throw new InvalidOperationException("缺少原生导出: " + name);
            }
            return (T)(object)Marshal.GetDelegateForFunctionPointer(address, typeof(T));
        }

        private static string ReadStatus()
        {
            IntPtr value = _status == null ? IntPtr.Zero : _status();
            return value == IntPtr.Zero ? "<null native status>" : Marshal.PtrToStringAnsi(value);
        }
    }
}
