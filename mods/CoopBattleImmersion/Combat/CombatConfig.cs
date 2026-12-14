using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CoopBridge;

namespace CoopBattleImmersion
{
    /// <summary>四段配置：震荡硬直、骑枪破盾击倒、长杆刺击破防、冲撞伤害倍率。服务端也读同一份文件，但只在客户端装补丁。</summary>
    internal sealed class CombatConfig
    {
        public bool Enabled = true;
        public bool DebugLog = false;

        // 震荡硬直
        public bool StaggerEnabled = true;
        public float StaggerShockThreshold = 5f;
        public float StaggerCooldown = 1.5f;

        // 骑枪破盾击倒
        public bool CouchBreakEnabled = true;
        public int CouchMinShieldDamage = 100;
        public float CouchRadius = 8f;
        public bool CouchRequireMountedEnemy = true;
        public float CouchCooldown = 2f;

        // 长杆刺击破防（Realistic Combat Adjustments 的规则，默认关）
        public bool SpearCrushEnabled = false;
        public bool SpearCrushVsWeaponBlock = true;
        public int SpearCrushShieldChance = 100;
        public int SpearCrushLargeShieldChance = 50;

        // 冲撞伤害倍率（Realistic Combat 的骑兵冲撞；默认 1 = 原版，不区分战役）
        public bool ChargeDamageEnabled = false;
        public float ChargeDamageMultiplier = 1f;

        public static CombatConfig ParseText(string text, out List<string> unknownKeys)
        {
            CombatConfig cfg = new CombatConfig();
            unknownKeys = null;

            if (string.IsNullOrEmpty(text))
            {
                return cfg;
            }

            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';' || line.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                int sep = line.IndexOfAny(new[] { '=', ':' });
                if (sep <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, sep).Trim().ToLowerInvariant();
                string value = line.Substring(sep + 1).Trim();
                if (value.Length == 0)
                {
                    continue;
                }

                if (!cfg.Apply(key, value))
                {
                    if (unknownKeys == null)
                    {
                        unknownKeys = new List<string>();
                    }
                    unknownKeys.Add(key + "=" + value);
                }
            }

            cfg.Clamp();
            return cfg;
        }

        private bool Apply(string key, string value)
        {
            switch (key)
            {
                case "enabled": return TryBool(value, ref Enabled);
                case "debug_log": return TryBool(value, ref DebugLog);

                case "stagger_enabled": return TryBool(value, ref StaggerEnabled);
                case "stagger_shock_threshold": return TryFloat(value, ref StaggerShockThreshold);
                case "stagger_cooldown": return TryFloat(value, ref StaggerCooldown);

                case "couch_break_enabled": return TryBool(value, ref CouchBreakEnabled);
                case "couch_break_min_shield_damage": return TryInt(value, ref CouchMinShieldDamage);
                case "couch_break_radius": return TryFloat(value, ref CouchRadius);
                case "couch_break_require_mounted_enemy": return TryBool(value, ref CouchRequireMountedEnemy);
                case "couch_break_cooldown": return TryFloat(value, ref CouchCooldown);

                case "spear_crush_enabled": return TryBool(value, ref SpearCrushEnabled);
                case "spear_crush_vs_weapon_block": return TryBool(value, ref SpearCrushVsWeaponBlock);
                case "spear_crush_shield_chance": return TryInt(value, ref SpearCrushShieldChance);
                case "spear_crush_large_shield_chance": return TryInt(value, ref SpearCrushLargeShieldChance);

                case "charge_damage_enabled": return TryBool(value, ref ChargeDamageEnabled);
                case "charge_damage_multiplier": return TryFloat(value, ref ChargeDamageMultiplier);

                default: return false;
            }
        }

        private void Clamp()
        {
            StaggerShockThreshold = ClampFloat(StaggerShockThreshold, 0f, 100f);
            StaggerCooldown = ClampFloat(StaggerCooldown, 0f, 10f);

            CouchMinShieldDamage = ClampInt(CouchMinShieldDamage, 1, 100000);
            CouchRadius = ClampFloat(CouchRadius, 0.5f, 30f);
            CouchCooldown = ClampFloat(CouchCooldown, 0f, 10f);

            SpearCrushShieldChance = ClampInt(SpearCrushShieldChance, 0, 100);
            SpearCrushLargeShieldChance = ClampInt(SpearCrushLargeShieldChance, 0, 100);

            ChargeDamageMultiplier = ClampFloat(ChargeDamageMultiplier, 0.1f, 20f);
        }

        public static CombatConfig Load(out bool created)
        {
            created = false;
            try
            {
                CfgSection section = Cfg.Load("battleImmersionCombat", TemplateFile);
                if (section.Count == 0)
                {
                    created = true;
                    WriteTemplate();
                    return new CombatConfig();
                }

                StringBuilder text = new StringBuilder();
                foreach (string key in section.Keys)
                {
                    string value = section.Get(key, null);
                    if (string.IsNullOrEmpty(value))
                    {
                        continue;
                    }
                    text.Append(key).Append('=').Append(value).Append('\n');
                }

                List<string> unknown;
                CombatConfig cfg = ParseText(text.ToString(), out unknown);
                if (unknown != null && unknown.Count > 0)
                {
                    Log.Warn("配置里有 " + unknown.Count + " 个不认识的键（已忽略）: " + string.Join(", ", unknown.ToArray()));
                }
                return cfg;
            }
            catch (Exception e)
            {
                Log.Warn("读取配置失败，使用默认值: " + e.Message);
            }

            return new CombatConfig();
        }

        public static string TemplateFile
        {
            get { return Path.Combine(Paths.ModuleRoot, "ModuleData", "combat_config.txt"); }
        }

        private static void WriteTemplate()
        {
            try
            {
                string path = TemplateFile;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(path, DefaultText, new UTF8Encoding(false));
                Log.Info("已生成默认配置模板: " + path);
            }
            catch (Exception e)
            {
                Log.Warn("写默认配置模板失败: " + e.Message);
            }
        }

        public string Describe()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("enabled=").Append(Enabled ? "true" : "false");
            sb.Append(", stagger=").Append(StaggerEnabled ? "true" : "false");
            sb.Append("(shock>=").Append(StaggerShockThreshold.ToString("0.#", CultureInfo.InvariantCulture));
            sb.Append(",cd=").Append(StaggerCooldown.ToString("0.#", CultureInfo.InvariantCulture)).Append("s)");
            sb.Append(", couch=").Append(CouchBreakEnabled ? "true" : "false");
            sb.Append("(dmg>=").Append(CouchMinShieldDamage);
            sb.Append(",r=").Append(CouchRadius.ToString("0.#", CultureInfo.InvariantCulture)).Append("m");
            sb.Append(",mounted=").Append(CouchRequireMountedEnemy ? "required" : "optional").Append(")");
            sb.Append(", crush=").Append(SpearCrushEnabled ? "true" : "false");
            sb.Append("(shield=").Append(SpearCrushShieldChance).Append("%,large=").Append(SpearCrushLargeShieldChance);
            sb.Append("%,weapon=").Append(SpearCrushVsWeaponBlock ? "on" : "off").Append(")");
            sb.Append(", charge=").Append(ChargeDamageEnabled ? "true" : "false");
            sb.Append("(x").Append(ChargeDamageMultiplier.ToString("0.##", CultureInfo.InvariantCulture)).Append(")");
            sb.Append(", debug=").Append(DebugLog ? "true" : "false");
            return sb.ToString();
        }

        public static string DefaultText
        {
            get
            {
                return
@"# CoopBattleImmersion 配置（改完重启游戏生效）
# 服务端也加载本模块并读同一份文件，但补丁只在客户端安装。

# 总开关：false 时四段都不装
enabled = true

# 诊断日志（写 battle_immersion.log）
debug_log = false

# ── 震荡硬直 ────────────────────────────────────────────────
# 重击被护甲完全吃住（伤害 0）时不再像打在棉花上：给一次受击硬直动作。
# 只接管头部/颈部、且只作用于本机玩家的身体；生命值在补丁内立即还原，不改变实际掉血。
stagger_enabled = true

# 触发所需的最小打击力度（Blow.BaseMagnitude）；只有力大身沉的命中才会晃。
stagger_shock_threshold = 5

# 同一具身体的硬直间隔（秒），防止连续命中把人晃成木偶。
stagger_cooldown = 1.5

# ── 骑枪破盾击倒 ────────────────────────────────────────────
# 骑枪把盾撞碎时把本人撞倒一次（Coop 的伤害结算在本人客户端生效，所以只对本人生效）。
couch_break_enabled = true

# 单次命中打掉这么多盾耐才算「撞碎」；盾被这一下打没（槽位空了）也判定为撞碎。
couch_break_min_shield_damage = 100

# 判定「附近有骑手」的半径（米）。
couch_break_radius = 8

# true：必须找到附近骑马的敌人才击倒；false：只看盾伤/破盾，任何来源都算。
couch_break_require_mounted_enemy = true

# 两次击倒的最小间隔（秒）。
couch_break_cooldown = 2

# ── 长杆刺击破防（默认关）────────────────────────────────────
# Realistic Combat Adjustments 的规则：长杆类（单/双手长杆、低握把长杆、标枪）刺击被格挡时，
# 可以打穿盾牌或兵器格挡。判定用确定性哈希，两端对同一击得到同一结论。
spear_crush_enabled = false

# 对兵器格挡（副手不是盾）是否也破防；这条比盾牌那条激进，单独开关。
spear_crush_vs_weapon_block = true

# 对小盾格挡的破防概率（%）。
spear_crush_shield_chance = 100

# 对大盾格挡的破防概率（%）。
spear_crush_large_shield_chance = 50

# ── 冲撞伤害倍率（默认 1 = 原版）────────────────────────────
# 骑马冲撞的最终伤害乘这个倍率。RCM 原版是 3.5，并且战役里再乘 2.5；这里都不带，只有一个倍率。
charge_damage_enabled = false

# 倍率；作用在最终伤害上（护甲吸收之后），所以重甲单位也会按倍数放大。
charge_damage_multiplier = 1.0
";
            }
        }

        internal static bool TryBool(string value, ref bool target)
        {
            switch (value.ToLowerInvariant())
            {
                case "true":
                case "1":
                case "yes":
                case "on":
                    target = true;
                    return true;
                case "false":
                case "0":
                case "no":
                case "off":
                    target = false;
                    return true;
                default:
                    return false;
            }
        }

        internal static bool TryInt(string value, ref int target)
        {
            int parsed;
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                target = parsed;
                return true;
            }
            return false;
        }

        internal static bool TryFloat(string value, ref float target)
        {
            float parsed;
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                target = parsed;
                return true;
            }
            return false;
        }

        internal static int ClampInt(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        internal static float ClampFloat(float value, float min, float max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
