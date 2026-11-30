using System;
using System.Globalization;
using System.IO;
using System.Text;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>
    /// 纯文本配置（ModuleData\affix_config.txt），格式 key = value，# 或 // 开头为注释。
    /// CoopData\mod-config.json 的 affixLoot 段优先，读不到才退回这里。
    ///
    /// 每一项都是独立开关：填 0 / false 就等于关掉那一项功能，
    /// 全部关掉时本模块只保留「物品名字染色」这类纯显示的东西。
    /// </summary>
    internal sealed class Config
    {
        // ── 城镇商店 ────────────────────────────────────────────────
        public bool MarketEnabled = true;
        /// <summary>每件货架物品被改成词缀物品的概率。</summary>
        public float MarketAffixChance = 0.35f;
        /// <summary>低/中/高繁荣城镇的目标词缀物品件数。</summary>
        public int MarketTargetLow = 2;
        public int MarketTargetMid = 4;
        public int MarketTargetHigh = 6;
        /// <summary>单个城镇货架上词缀物品的硬上限。</summary>
        public int MarketMax = 8;
        /// <summary>低于这个价值的物品不上词缀（避免整店都是"锋锐的破木棍"）。</summary>
        public int MinItemValue = 120;

        // ── 战斗战利品 ──────────────────────────────────────────────
        public bool BattleEnabled = true;
        /// <summary>每件战利品被改成词缀物品的概率。</summary>
        public float BattleAffixChance = 0.30f;
        /// <summary>一场战斗最多投放几件词缀战利品。</summary>
        public int BattleMax = 6;

        // ── 真实战利品规则（从 TrueBattleLoot 移植）─────────────────
        /// <summary>每具尸体最多摸几件；0 = 不改原版。</summary>
        public int LootPerBodyMax = 1;
        /// <summary>
        /// 联机下玩家真打的仗，服务端的 MapEventParty.ContributionToBattle 常常还是 0，
        /// 原版会把玩家从战利品名单里剔掉 → 赢了也一件战利品都没有。
        /// true 时按部队人数把玩家补回名单。
        /// </summary>
        public bool LootRestorePlayerShare = true;
        /// <summary>单件战利品价值上限；0 = 不限。</summary>
        public int LootValueCap = 0;
        /// <summary>战败掉钱比例（原版 0 就是不掉钱）。</summary>
        public float DefeatGoldRatio = 0.05f;
        /// <summary>战败掉钱上限；0 = 只受比例限制。</summary>
        public int DefeatGoldCap = 0;

        // ── 竞技场 / 锻造 / 敌人装备 ────────────────────────────────
        public bool ArenaEnabled = true;
        public bool CraftEnabled = true;
        public float CraftAffixChance = 0.25f;
        public bool EnemyEquipmentEnabled = true;
        public float EnemyAffixChance = 0.25f;

        // ── 战役数值（B 层）────────────────────────────────────────
        public bool CampaignModelsEnabled = true;
        /// <summary>true 时词缀的战役数值只对"玩家队伍"生效（AI 队伍不吃）。</summary>
        public bool PlayerOnly = true;

        // ── 附魔台 ─────────────────────────────────────────────────
        /// <summary>城镇/城堡菜单里的「去附魔台」入口（拆解 → 合成宝石 → 附魔）。</summary>
        public bool EnchantEnabled = true;
        /// <summary>附魔一次消耗几颗同档宝石。</summary>
        public int EnchantCostGems = 2;
        /// <summary>几颗同档宝石合成 1 颗高一档（下限 2）。</summary>
        public int EnchantUpgradeRatio = 3;
        /// <summary>拆一件词缀装备给几颗同档宝石。</summary>
        public int EnchantDisenchantYield = 1;

        // ── 杂项 ───────────────────────────────────────────────────
        public bool NameColorEnabled = true;
        public bool TooltipEnabled = true;
        public bool DebugLog = false;

        /// <summary>
        /// 从中间层配置段构造配置：段名 affixLoot（CoopData\mod-config.json），
        /// 段缺失时由中间层自动退回 ModuleData\affix_config.txt（key = value 文本）。
        /// 键名与 JSON 里的键一一对应，缺的键保留上面的字段默认值。
        /// </summary>
        public static Config Load(CfgSection section)
        {
            Config cfg = new Config();

            try
            {
                if (section == null)
                {
                    return cfg;
                }

                int applied = 0;
                int seen = 0;
                foreach (string key in section.Keys)
                {
                    seen++;
                    if (cfg.ApplyValue(key, section.Get(key, null)))
                    {
                        applied++;
                    }
                }

                Log.Debug("[cfg] 段 " + section.Name + " 读到 " + seen + " 个键，生效 " + applied
                    + (string.IsNullOrEmpty(section.FallbackFile) ? string.Empty : "（兜底文件 " + section.FallbackFile + "）"));
            }
            catch (Exception e)
            {
                Log.Warn("读取配置失败: " + e.Message);
            }

            return cfg;
        }

        /// <summary>首次运行时写一份带注释的兜底配置，方便用户知道有哪些键（已存在则不动）。</summary>
        public static void SaveDefaultIfMissing(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || File.Exists(path))
                {
                    return;
                }

                new Config().WriteDefault(path);
            }
            catch (Exception e)
            {
                Log.Warn("写默认配置失败: " + e.Message);
            }
        }

        public bool ApplyValue(string key, string value)
        {
            if (key == null)
            {
                return false;
            }

            key = key.Trim().ToLowerInvariant();
            bool b;
            int i;
            float f;

            switch (key)
            {
                case "market_enabled": if (TryBool(value, out b)) { MarketEnabled = b; return true; } break;
                case "market_affix_chance": if (TryFloat(value, out f)) { MarketAffixChance = Clamp01(f); return true; } break;
                case "market_target_low": if (TryInt(value, out i)) { MarketTargetLow = Math.Max(0, i); return true; } break;
                case "market_target_mid": if (TryInt(value, out i)) { MarketTargetMid = Math.Max(0, i); return true; } break;
                case "market_target_high": if (TryInt(value, out i)) { MarketTargetHigh = Math.Max(0, i); return true; } break;
                case "market_max": if (TryInt(value, out i)) { MarketMax = Math.Max(0, i); return true; } break;
                case "min_item_value": if (TryInt(value, out i)) { MinItemValue = Math.Max(0, i); return true; } break;

                case "battle_enabled": if (TryBool(value, out b)) { BattleEnabled = b; return true; } break;
                case "battle_affix_chance": if (TryFloat(value, out f)) { BattleAffixChance = Clamp01(f); return true; } break;
                case "battle_max": if (TryInt(value, out i)) { BattleMax = Math.Max(0, i); return true; } break;

                case "loot_per_body_max": if (TryInt(value, out i)) { LootPerBodyMax = Math.Max(0, i); return true; } break;
                case "loot_restore_player_share": if (TryBool(value, out b)) { LootRestorePlayerShare = b; return true; } break;
                case "loot_value_cap": if (TryInt(value, out i)) { LootValueCap = Math.Max(0, i); return true; } break;
                case "defeat_gold_ratio": if (TryFloat(value, out f)) { DefeatGoldRatio = Clamp01(f); return true; } break;
                case "defeat_gold_cap": if (TryInt(value, out i)) { DefeatGoldCap = Math.Max(0, i); return true; } break;

                case "arena_enabled": if (TryBool(value, out b)) { ArenaEnabled = b; return true; } break;
                case "craft_enabled": if (TryBool(value, out b)) { CraftEnabled = b; return true; } break;
                case "craft_affix_chance": if (TryFloat(value, out f)) { CraftAffixChance = Clamp01(f); return true; } break;
                case "enemy_equipment_enabled": if (TryBool(value, out b)) { EnemyEquipmentEnabled = b; return true; } break;
                case "enemy_affix_chance": if (TryFloat(value, out f)) { EnemyAffixChance = Clamp01(f); return true; } break;

                case "campaign_models_enabled": if (TryBool(value, out b)) { CampaignModelsEnabled = b; return true; } break;
                case "player_only": if (TryBool(value, out b)) { PlayerOnly = b; return true; } break;

                case "enchant_enabled": if (TryBool(value, out b)) { EnchantEnabled = b; return true; } break;
                case "enchant_cost_gems": if (TryInt(value, out i)) { EnchantCostGems = Math.Max(1, i); return true; } break;
                case "enchant_upgrade_ratio": if (TryInt(value, out i)) { EnchantUpgradeRatio = Math.Max(2, i); return true; } break;
                case "enchant_disenchant_yield": if (TryInt(value, out i)) { EnchantDisenchantYield = Math.Max(1, i); return true; } break;

                case "name_color_enabled": if (TryBool(value, out b)) { NameColorEnabled = b; return true; } break;
                case "tooltip_enabled": if (TryBool(value, out b)) { TooltipEnabled = b; return true; } break;
                case "debug_log": if (TryBool(value, out b)) { DebugLog = b; return true; } break;
            }

            return false;
        }

        public string Describe()
        {
            return "market=" + MarketEnabled + "(chance=" + MarketAffixChance.ToString("0.##", CultureInfo.InvariantCulture)
                + ",targets=" + MarketTargetLow + "/" + MarketTargetMid + "/" + MarketTargetHigh
                + ",max=" + MarketMax + ",minValue=" + MinItemValue + ")"
                + " battle=" + BattleEnabled + "(chance=" + BattleAffixChance.ToString("0.##", CultureInfo.InvariantCulture)
                + ",max=" + BattleMax + ")"
                + " lootRules(perBody=" + LootPerBodyMax + ",restorePlayerShare=" + LootRestorePlayerShare + ",valueCap=" + LootValueCap
                + ",defeatGold=" + DefeatGoldRatio.ToString("0.###", CultureInfo.InvariantCulture) + "/" + DefeatGoldCap + ")"
                + " arena=" + ArenaEnabled + " craft=" + CraftEnabled + " enemyGear=" + EnemyEquipmentEnabled
                + " campaignModels=" + CampaignModelsEnabled + "(playerOnly=" + PlayerOnly + ")"
                + " enchant=" + EnchantEnabled + "(cost=" + EnchantCostGems + ",upgrade=" + EnchantUpgradeRatio
                + ",yield=" + EnchantDisenchantYield + ")"
                + " ui(color=" + NameColorEnabled + ",tooltip=" + TooltipEnabled + ")"
                + " debug=" + DebugLog;
        }

        private void WriteDefault(string path)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# 词缀战利品 配置（ModuleData\\affix_config.txt）");
                sb.AppendLine("# 优先级低于 CoopData\\mod-config.json 的 affixLoot 段；这一份是兜底。");
                sb.AppendLine("# 0 / false = 关，1 / true = 开。");
                sb.AppendLine();
                sb.AppendLine("# ── 城镇商店 ──");
                sb.AppendLine("market_enabled = " + BoolText(MarketEnabled));
                sb.AppendLine("market_affix_chance = " + MarketAffixChance.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine("market_target_low = " + MarketTargetLow);
                sb.AppendLine("market_target_mid = " + MarketTargetMid);
                sb.AppendLine("market_target_high = " + MarketTargetHigh);
                sb.AppendLine("market_max = " + MarketMax);
                sb.AppendLine("min_item_value = " + MinItemValue);
                sb.AppendLine();
                sb.AppendLine("# ── 战斗战利品 ──");
                sb.AppendLine("battle_enabled = " + BoolText(BattleEnabled));
                sb.AppendLine("battle_affix_chance = " + BattleAffixChance.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine("battle_max = " + BattleMax);
                sb.AppendLine();
                sb.AppendLine("# ── 真实战利品规则 ──");
                sb.AppendLine("loot_per_body_max = " + LootPerBodyMax);
                sb.AppendLine("loot_restore_player_share = " + BoolText(LootRestorePlayerShare));
                sb.AppendLine("loot_value_cap = " + LootValueCap);
                sb.AppendLine("defeat_gold_ratio = " + DefeatGoldRatio.ToString("0.###", CultureInfo.InvariantCulture));
                sb.AppendLine("defeat_gold_cap = " + DefeatGoldCap);
                sb.AppendLine();
                sb.AppendLine("# ── 竞技场 / 锻造 / 敌人装备 ──");
                sb.AppendLine("arena_enabled = " + BoolText(ArenaEnabled));
                sb.AppendLine("craft_enabled = " + BoolText(CraftEnabled));
                sb.AppendLine("craft_affix_chance = " + CraftAffixChance.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine("enemy_equipment_enabled = " + BoolText(EnemyEquipmentEnabled));
                sb.AppendLine("enemy_affix_chance = " + EnemyAffixChance.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine();
                sb.AppendLine("# ── 战役数值 ──");
                sb.AppendLine("campaign_models_enabled = " + BoolText(CampaignModelsEnabled));
                sb.AppendLine("player_only = " + BoolText(PlayerOnly));
                sb.AppendLine();
                sb.AppendLine("# ── 附魔台 ──");
                sb.AppendLine("enchant_enabled = " + BoolText(EnchantEnabled));
                sb.AppendLine("enchant_cost_gems = " + EnchantCostGems);
                sb.AppendLine("enchant_upgrade_ratio = " + EnchantUpgradeRatio);
                sb.AppendLine("enchant_disenchant_yield = " + EnchantDisenchantYield);
                sb.AppendLine();
                sb.AppendLine("# ── 杂项 ──");
                sb.AppendLine("name_color_enabled = " + BoolText(NameColorEnabled));
                sb.AppendLine("tooltip_enabled = " + BoolText(TooltipEnabled));
                sb.AppendLine("debug_log = " + BoolText(DebugLog));

                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
            }
            catch (Exception e)
            {
                Log.Warn("写默认配置失败: " + e.Message);
            }
        }

        private static string BoolText(bool value)
        {
            return value ? "true" : "false";
        }

        private static float Clamp01(float value)
        {
            if (value < 0f) { return 0f; }
            if (value > 1f) { return 1f; }
            return value;
        }

        private static bool TryBool(string raw, out bool value)
        {
            value = false;
            if (raw == null)
            {
                return false;
            }
            string s = raw.Trim().ToLowerInvariant();
            if (s == "1" || s == "true" || s == "yes" || s == "on") { value = true; return true; }
            if (s == "0" || s == "false" || s == "no" || s == "off") { value = false; return true; }
            return false;
        }

        private static bool TryInt(string raw, out int value)
        {
            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryFloat(string raw, out float value)
        {
            return float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
    }
}
