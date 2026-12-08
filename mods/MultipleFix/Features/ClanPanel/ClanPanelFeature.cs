using CoopBridge;
using TaleWorlds.CampaignSystem;

namespace MultipleFix
{
    /// <summary>UI 程序集晚加载，必须用 WaitsForLateAssembly；专用服务器永远没有 Gauntlet，不能保留重试。</summary>
    internal sealed class ClanPanelFeature : ModFeature
    {
        public override string Id
        {
            get { return "clan-panel-buttons"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            return Env.IsClient && (cfg.AppearanceEnable || cfg.PerkResetEnable);
        }

        public override bool WaitsForLateAssembly
        {
            get { return true; }
        }

        public override bool TryEnable()
        {
            bool panel = ClanPanelButtons.TryInstall();
            // 只开「洗点」时不该装捏脸宿主：AppearanceEditor.TryInstall 会把 `_failed` 置上并永远返回 false，整个 Feature 卡在待装列表里每 500ms 重试。
            bool editor = !MultipleFixSubModule.Cfg.AppearanceEnable || AppearanceEditor.TryInstall();
            return panel && editor;
        }

        /// <summary>AppearanceEditor.Tick 必须每帧执行，否则完成不提交且 _pendingHero 永不清。</summary>
        public override void OnApplicationTick()
        {
            if (!Env.IsClient)
            {
                return;
            }
            AppearanceEditor.Tick();
        }
    }
}
