using CoopBridge;

namespace MultipleFix
{
    /// <summary>角色界面依赖晚加载的 ViewModel/Gauntlet 程序集，失败只影响显示，不影响服务端成长。</summary>
    internal sealed class CharacterScreenFeature : ModFeature
    {
        public override string Id
        {
            get { return "character-screen"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            return Env.IsClient && (cfg.MasteryEnable || cfg.SkillLimitDisplay || cfg.HeroListMarkers);
        }

        public override bool WaitsForLateAssembly
        {
            get { return true; }
        }

        public override bool TryEnable()
        {
            return CharacterScreenPatches.TryInstall();
        }
    }
}
