using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;

namespace CoopFamily
{
    /// <summary>只走 LC 对话入口后，客户端不再接管原版求婚条件；仅保留聘礼价格归零——价格不为 0 时 barter 的「同意」按钮是灰的。</summary>
    internal static class MarriageBarterPricePatch
    {
        private const string HarmonyId = "CoopFamily.barterPrice";

        private static bool _installed;

        public static bool Installed { get; private set; }

        public static void Install()
        {
            if (_installed)
            {
                return;
            }
            _installed = true;

            if (!Env.IsClient)
            {
                return;
            }

            if (!HarmonyHost.Available)
            {
                Log.Info("[client] 0Harmony 不可用，聘礼价格不会归零");
                return;
            }

            HarmonyHandle harmony;
            try
            {
                harmony = HarmonyHost.Create(HarmonyId);
            }
            catch (Exception e)
            {
                Log.Error("[client] Harmony 实例创建失败", e);
                return;
            }

            try
            {
                MethodInfo target = CoopReflect.Method(typeof(MarriageBarterable), "GetUnitValueForFaction");
                if (target == null)
                {
                    Log.Info("[client] MarriageBarterable.GetUnitValueForFaction 未找到");
                    return;
                }

                MethodInfo prefix = CoopReflect.Method(typeof(MarriageBarterPricePatch), nameof(UnitValuePrefix));
                Installed = harmony.Patch(target, prefix: prefix);
                Log.Info("[client] patch " + (Installed ? "OK" : "FAILED") + ": MarriageBarterable.GetUnitValueForFaction");
            }
            catch (Exception e)
            {
                Log.Error("[client] patch barter price failed", e);
            }
        }

        private static bool UnitValuePrefix(ref int __result)
        {
            Config cfg = Config.Current;
            if (cfg == null || !cfg.EnableDirectProposal || !cfg.InstantMarriageFree)
            {
                return true;
            }
            __result = 0;
            return false;
        }
    }
}
