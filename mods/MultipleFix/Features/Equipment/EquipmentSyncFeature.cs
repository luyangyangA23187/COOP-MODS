using CoopBridge;

namespace MultipleFix
{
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
