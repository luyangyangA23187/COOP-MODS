using CoopBridge;
using TaleWorlds.MountAndBlade;

namespace CoopRtsCamera
{
    /// <summary>指挥特性的安装入口。只允许在客户端调用，服务端由 SubModule 挡在外面。</summary>
    internal static class CommandFeature
    {
        private static CommandConfig _cfg;
        private static bool _installed;

        internal static void Install(Config cfg)
        {
            _cfg = cfg != null ? cfg.Command : new CommandConfig();

            if (_installed)
            {
                Log.Debug("[command] 已安装过，跳过");
                return;
            }

            _installed = true;
            Log.Info("[command] 安装完成（" + _cfg.Describe() + "）");
        }

        internal static void OnMissionBehaviorInitialize(Mission mission)
        {
            if (_cfg == null || !_cfg.Enabled || mission == null) return;
            if (mission.GetMissionBehavior<CommandMissionBehavior>() != null) return;

            mission.AddMissionBehavior(new CommandMissionBehavior(_cfg));
            Log.Debug("[command] 指挥层已挂到本场 mission");
        }
    }
}
