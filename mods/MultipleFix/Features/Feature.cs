using TaleWorlds.CampaignSystem;

namespace MultipleFix
{
    internal abstract class ModFeature
    {
        public abstract string Id { get; }

        public abstract bool IsEnabled(Config cfg);

        public abstract bool TryEnable();

        /// <summary>晚加载程序集导致的安装失败可由 SubModule 重试；专用服务器不得永久等待 UI。</summary>
        public virtual bool WaitsForLateAssembly
        {
            get { return false; }
        }

        public virtual void OnApplicationTick()
        {
        }

        public virtual void OnGameStart(CampaignGameStarter starter)
        {
        }

        public virtual void OnGameInitializationFinished(Campaign campaign)
        {
        }
    }
}
