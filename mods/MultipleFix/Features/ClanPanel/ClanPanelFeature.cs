using CoopBridge;
using TaleWorlds.CampaignSystem;

namespace MultipleFix
{
    /// <summary>
    /// 家族界面「成员详情」里那两个按钮：改外观、洗点。
    ///
    /// 这两个按钮要等客户端的 UI 程序集（TaleWorlds.CampaignSystem.ViewModelCollection /
    /// GauntletUI）加载完才能挂上，所以走 ModFeature 的 WaitsForLateAssembly 重试路径；
    /// 专用服务器上永远等不到 Gauntlet，IsEnabled 直接返回 false，不留重试。
    ///
    /// 真正的动作都不在这里：客户端只发 C 命令（appearance.set / perk.reset），
    /// 服务端在游戏线程校验归属后应用并回执，见 Server\AppearanceServer.cs、Server\PerkResetServer.cs。
    /// </summary>
    internal sealed class ClanPanelFeature : ModFeature
    {
        public override string Id
        {
            get { return "clan-panel-buttons"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            // 按钮是纯客户端界面，服务器上没有意义（也不该每 0.5 秒去查一次程序集）。
            return Env.IsClient && (cfg.AppearanceEnable || cfg.PerkResetEnable);
        }

        public override bool WaitsForLateAssembly
        {
            get { return true; }
        }

        public override bool TryEnable()
        {
            bool panel = ClanPanelButtons.TryInstall();
            // 捏脸宿主（BarberState / BodyGeneratorView 的补丁）单独装，按钮挂上了它没挂上时会提示失败。
            // 只开「洗点」、关掉「改外观」时不该去装捏脸宿主：AppearanceEditor.TryInstall 会把
            // `_failed` 置上并且永远返回 false，整个 Feature 就会被卡在待装列表里每 500ms 重试。
            bool editor = !MultipleFixSubModule.Cfg.AppearanceEnable || AppearanceEditor.TryInstall();
            return panel && editor;
        }

        /// <summary>
        /// 每帧驱动 `AppearanceEditor` 的状态机：保存时抓到的外观在这里提交、取消/超时在这里清待办、
        /// 预览没出来时在这里补催一次。**这一行不能少**——2026-12-05 从 LivingCharacters 搬过来时
        /// 漏掉了 `SubModule` 里的 `SafeTick("appearance-editor", AppearanceEditor.Tick)`，
        /// 结果 `AppearanceEditor.Tick` 只定义、从未被调用：点「完成」不会提交，`_pendingHero`
        /// 也永远不清，玩家看到的就是「外观没变、再点按钮没反应」。
        /// </summary>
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
