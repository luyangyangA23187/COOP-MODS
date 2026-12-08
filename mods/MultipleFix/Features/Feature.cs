using TaleWorlds.CampaignSystem;

namespace MultipleFix
{
    /// <summary>
    /// 一个独立功能开关。每个 Feature 自己判断配置里是否打开、自己负责安装，
    /// 安装失败只写日志不影响其它 Feature。
    /// </summary>
    internal abstract class ModFeature
    {
        /// <summary>配置里的开关名，用于日志与排查。</summary>
        public abstract string Id { get; }

        /// <summary>配置里这一项是否启用。</summary>
        public abstract bool IsEnabled(Config cfg);

        /// <summary>安装这个功能（补丁 / 模型替换准备）。返回 false 表示安装失败。</summary>
        public abstract bool TryEnable();

        /// <summary>
        /// true 表示这个功能依赖「比本模块更晚加载的程序集」（比如客户端 UI 的
        /// TaleWorlds.CampaignSystem.ViewModelCollection），装不上时 SubModule 会定时重试，
        /// 专用服务器上永远等不到，就当跳过。
        /// </summary>
        public virtual bool WaitsForLateAssembly
        {
            get { return false; }
        }

        /// <summary>每帧回调；默认空实现，只有需要观察真实游戏状态的功能重写。</summary>
        public virtual void OnApplicationTick()
        {
        }

        /// <summary>战役启动时回调（用于替换 GameModel）。</summary>
        public virtual void OnGameStart(CampaignGameStarter starter)
        {
        }

        /// <summary>战役初始化完成时回调（用于绑定模型到 live GameModels）。</summary>
        public virtual void OnGameInitializationFinished(Campaign campaign)
        {
        }
    }
}
