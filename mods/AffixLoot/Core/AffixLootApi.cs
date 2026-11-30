using System;

namespace AffixLoot
{
    /// <summary>
    /// 附魔台三件套的公开入口：把"当前配置"换算成可用的数值。
    ///
    /// 以前这个类是给 `AffixLoot.Coop.dll` 卫星（唯一引用 Coop `Common.dll` 的地方）当门面用的。
    /// 现在同步走 `Core\EnchantSync.cs` 的 C 命令，卫星已删除，
    /// 这里只剩"配置 → 数值"这一层（服务端与单机都用同一份，保证两边算出来的比例一致）。
    /// </summary>
    public static class AffixLootApi
    {
        public static int EnchantCostGems
        {
            get
            {
                Config cfg = AffixLootSubModule.Cfg;
                return cfg == null ? 2 : Math.Max(1, cfg.EnchantCostGems);
            }
        }

        public static int EnchantUpgradeRatio
        {
            get
            {
                Config cfg = AffixLootSubModule.Cfg;
                return cfg == null ? 3 : Math.Max(2, cfg.EnchantUpgradeRatio);
            }
        }

        public static int EnchantDisenchantYield
        {
            get
            {
                Config cfg = AffixLootSubModule.Cfg;
                return cfg == null ? 1 : Math.Max(1, cfg.EnchantDisenchantYield);
            }
        }
    }
}
