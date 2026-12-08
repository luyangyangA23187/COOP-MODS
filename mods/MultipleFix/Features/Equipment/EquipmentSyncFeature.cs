using CoopBridge;

namespace MultipleFix
{
    /// <summary>客户端队伍界面的正常换装提交；防吞保护由 EquipmentProtectionFeature 独立负责。</summary>
    internal sealed class EquipmentSyncFeature : ModFeature
    {
        public override string Id
        {
            get { return "equipment-sync"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            return Env.IsClient;
        }

        public override bool WaitsForLateAssembly
        {
            get { return true; }
        }

        public override bool TryEnable()
        {
            return EquipmentHook.TryInstall();
        }
    }
}
