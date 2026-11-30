using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace AffixLoot
{
    /// <summary>
    /// 给 `AffixLoot.Coop.dll`（引用了 Coop 的 Common.dll 的那个小卫星程序集）用的公开入口。
    ///
    /// 为什么要拆成两个 DLL：主 DLL **不能**引用 Coop 的 `Common.dll`。
    /// 实测：游戏加载模块程序集时会先做类型扫描，那时 Coop 的常见程序集解析器还没生效，
    /// 主 DLL 一旦带 `Common` 引用就会 `Could not load file or assembly 'Common'` 直接加载失败。
    /// 所以主 DLL 保持零 Coop 依赖，真正收发消息的那一层放在卫星里，运行时**等 Coop 的 Common
    /// 已经加载好之后**再 Assembly.LoadFrom，这样它绑定的就是 Coop 自己那一份 Common。
    /// </summary>
    public static class AffixLootApi
    {
        public static bool IsPlayerParty(PartyBase party)
        {
            try
            {
                return PlayerScope.IsPlayerParty(party);
            }
            catch
            {
                return false;
            }
        }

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

        public static string RarityName(int level)
        {
            RarityTier tier = RarityTable.Get(level);
            return tier == null ? "?" : tier.Name;
        }

        public static int GemCount(ItemRoster roster, int level)
        {
            return EnchantLogic.CountGems(roster, level);
        }

        /// <summary>
        /// 分解指定装备（服务端/客户端共用）。先全量校验再一次提交，失败时 roster 一点没动；
        /// 失败原因放在 error 里，直接回给客户端显示。
        /// </summary>
        public static bool TryDisenchant(ItemRoster roster, IList<EquipmentElement> elements, int yieldPerItem,
            out string text, out string error)
        {
            return EnchantLogic.TryDisenchant(roster, elements, yieldPerItem, out text, out error);
        }

        public static string Disenchant(ItemRoster roster, IList<EquipmentElement> elements, int yieldPerItem)
        {
            return EnchantLogic.Disenchant(roster, elements, yieldPerItem);
        }

        public static int CountDisenchantable(ItemRoster roster)
        {
            return EnchantLogic.CountDisenchantable(roster);
        }

        public static bool TryDisenchantAll(ItemRoster roster, int yieldPerItem, out string text, out string error)
        {
            return EnchantLogic.TryDisenchantAll(roster, yieldPerItem, out text, out error);
        }

        public static string DisenchantAll(ItemRoster roster, int yieldPerItem)
        {
            return EnchantLogic.DisenchantAll(roster, yieldPerItem);
        }

        public static bool TryUpgrade(ItemRoster roster, int level, int ratio, out string text, out string error)
        {
            return EnchantLogic.TryUpgrade(roster, level, ratio, out text, out error);
        }

        public static string Upgrade(ItemRoster roster, int level, int ratio)
        {
            return EnchantLogic.Upgrade(roster, level, ratio);
        }

        public static bool Enchant(ItemRoster roster, string itemId, string oldModifierId, string newModifierId,
            int level, int cost, out string text, out string error)
        {
            return EnchantLogic.Enchant(roster, itemId, oldModifierId, newModifierId, level, cost, out text, out error);
        }

        public static void ToClient(string text, bool ok)
        {
            try
            {
                InformationManager.DisplayMessage(new InformationMessage(text, ok ? Colors.Cyan : Colors.Yellow));
            }
            catch
            {
                // ignore
            }
        }
    }
}
