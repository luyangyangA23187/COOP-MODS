using CoopBridge;
using TaleWorlds.CampaignSystem;

namespace MultipleFix
{
    /// <summary>家族成员代征兵：客户端多一棵对话树，服务端管任务表（来回时间 + 到点交付兵）。
    /// 关掉开关就完全不装（对话入口、命令、文档订阅都不注册）。</summary>
    internal sealed class CompanionRecruitFeature : ModFeature
    {
        public override string Id
        {
            get { return "companion_recruit"; }
        }

        public override bool IsEnabled(Config config)
        {
            return config != null && config.CompanionRecruitEnable;
        }

        public override bool TryEnable()
        {
            CompanionRecruitServer.Install();
            if (Env.IsClient)
            {
                CompanionRecruitClient.Install();
            }

            return true;
        }

        public override void OnGameStart(CampaignGameStarter starter)
        {
            if (starter == null)
            {
                return;
            }

            if (CompanionRecruitServer.IsAuthoritative)
            {
                starter.AddBehavior(new CompanionRecruitServer.PersistenceBehavior());
            }

            if (Env.IsClient)
            {
                CompanionRecruitDialogue.Install(starter);
            }
        }
    }
}
