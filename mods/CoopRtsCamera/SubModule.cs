using System;
using CoopBridge;
using TaleWorlds.MountAndBlade;

namespace CoopRtsCamera
{
    /// <summary>服务端只读配置并早退：没有 Gauntlet 与 View 程序集，任何相机/指挥类型都不得在服务端 JIT。</summary>
    public class CoopRtsCameraSubModule : MBSubModuleBase
    {
        internal static Config Cfg = new Config();

        private static bool _sessionHooked;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            try
            {
                Log.Init("CoopRtsCamera", Paths.LogFile("rts_camera.log", "RTSCAMERA"), false);
                CrashGuard.Install("CoopRtsCamera");

                // Coop 重连/换存档必须清本机缓存的 Coop 对象。
                Env.Refresh();
                HookSession();

                bool created;
                Cfg = Config.Load(out created);
                Log.SetDebug(Cfg.DebugLog);

                Log.Info("CoopRtsCamera " + VersionString() + " loaded from " + Paths.ModuleRoot
                    + " | side=" + Env.Side
                    + " | config: " + Cfg.Describe()
                    + (created ? " (created default config)" : string.Empty));

                if (Env.IsServer)
                {
                    Log.Once(ref _serverLogged, "INFO", "服务器端只读配置，不安装相机与指挥");
                    return;
                }

                if (!Cfg.Enabled)
                {
                    Log.Info("总开关关闭：不安装相机与指挥");
                    return;
                }

                if (Cfg.Camera.Enabled)
                {
                    CameraFeature.Install(Cfg);
                }

                if (Cfg.Command.Enabled)
                {
                    CommandFeature.Install(Cfg);
                }

                if (Cfg.OrderPanel.Enabled)
                {
                    OrderPanelUi.Install(Cfg.OrderPanel);
                }
            }
            catch (Exception e)
            {
                Log.Error("OnSubModuleLoad 失败: " + e);
            }
        }

        private static void HookSession()
        {
            if (_sessionHooked)
            {
                return;
            }
            _sessionHooked = true;

            Session.OnReset("cooprtscamera", delegate
            {
                PlayerProbe.Invalidate();
            });
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);

            try
            {
                if (Env.IsServer || !Cfg.Enabled || mission == null)
                {
                    return;
                }

                if (Cfg.Camera.Enabled)
                {
                    CameraFeature.OnMissionBehaviorInitialize(mission);
                }

                if (Cfg.Command.Enabled)
                {
                    CommandFeature.OnMissionBehaviorInitialize(mission);
                }
            }
            catch (Exception e)
            {
                Log.Error("OnMissionBehaviorInitialize 失败: " + e);
            }
        }

        private static bool _serverLogged;

        private static string VersionString()
        {
            try
            {
                return typeof(CoopRtsCameraSubModule).Assembly.GetName().Version.ToString();
            }
            catch
            {
                return "?";
            }
        }
    }
}
