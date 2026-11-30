namespace AffixLoot
{
    /// <summary>附魔台操作码（主 DLL 与 Coop 卫星共用同一套编号）。</summary>
    internal static class AffixOp
    {
        public const int Disenchant = 1;
        public const int Upgrade = 2;
        public const int Enchant = 3;
        /// <summary>一键分解：不带物品清单，服务端自己扫背包（见 EnchantLogic.DisenchantAll）。</summary>
        public const int DisenchantAll = 4;
    }
}
