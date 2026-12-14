using CoopBridge;
using TaleWorlds.MountAndBlade;

namespace CoopRtsCamera
{
    /// <summary>相机特性的安装入口，只在客户端调用；视图靠 [DefaultView] 由引擎按 mission 实例化。</summary>
    internal static class CameraFeature
    {
        private static Config _config;

        internal static CameraConfig Current
        {
            get { return _config != null ? _config.Camera : null; }
        }

        internal static void Install(Config cfg)
        {
            if (cfg == null)
            {
                return;
            }

            _config = cfg;
            CameraConfig camera = cfg.Camera;
            if (!camera.Enabled)
            {
                Log.Info("[camera] 已禁用（camera_enabled=false）");
                return;
            }

            // 进程里可能残留上一局的隐藏状态，装上之前先复位
            CameraHud.Reset();
            Log.Info("[camera] 已安装 " + camera.Describe());

            if (camera.GiveHeroToAi)
            {
                Log.Warn("[camera] camera_give_hero_to_ai=true 只改本机英雄的 Controller，联机时可能与服务端的 AI 判定打架");
            }
        }

        // 每场 mission 一次：静态状态（目前只有 HUD）必须复位，不能带到下一场
        internal static void OnMissionBehaviorInitialize(Mission mission)
        {
            CameraHud.Reset();
        }
    }
}
