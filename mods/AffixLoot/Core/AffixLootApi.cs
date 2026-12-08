using System;

namespace AffixLoot
{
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
