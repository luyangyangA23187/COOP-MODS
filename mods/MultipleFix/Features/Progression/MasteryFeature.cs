using CoopBridge;
using TaleWorlds.CampaignSystem;

namespace MultipleFix
{
    /// <summary>服务端/单机的每日自动精通；联机客户端只装界面补丁，不注册此行为。</summary>
    internal sealed class MasteryFeature : ModFeature
    {
        public override string Id
        {
            get { return "mastery"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            return cfg.MasteryEnable && (Env.IsServer || !Env.IsCoopLoaded);
        }

        public override bool TryEnable()
        {
            MasteryServer.Install();
            MasteryRules.ResetCache();
            Config cfg = MultipleFixSubModule.Cfg;
            Log.Info("[mastery] 技能精通已启用（服务端权威；主角自动=" + cfg.MasteryAutoPlayer
                + "，同伴自动=" + cfg.MasteryAutoCompanions
                + "，AI 领主=" + cfg.MasteryAiLords
                + "，330 保护=" + (cfg.MasteryDisableSafeguards ? "关" : "开") + "）");
            return true;
        }

        public override void OnGameStart(CampaignGameStarter starter)
        {
            if (starter != null)
            {
                starter.AddBehavior(new MasteryBehavior());
            }
        }
    }
}
