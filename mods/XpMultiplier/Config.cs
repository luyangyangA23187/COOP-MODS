using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace XpMultiplier
{
    /// <summary>
    /// 极简日志：写到模块根目录下的 xp_multiplier.log，不带任何第三方依赖。
    /// </summary>
    internal static class Log
    {
        private static readonly object Sync = new object();
        private static string _path;

        public static void Init(string moduleRoot)
        {
            try
            {
                _path = Path.Combine(moduleRoot, "xp_multiplier.log");
            }
            catch
            {
                _path = null;
            }
        }

        public static void Info(string message) { Write("INFO", message); }
        public static void Warn(string message) { Write("WARN", message); }
        public static void Error(string message) { Write("ERROR", message); }

        private static void Write(string level, string message)
        {
            string path = _path;
            if (path == null)
            {
                return;
            }
            try
            {
                lock (Sync)
                {
                    File.AppendAllText(
                        path,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)
                            + " [" + level + "] " + message + Environment.NewLine,
                        new UTF8Encoding(false));
                }
            }
            catch
            {
                // 日志失败绝不影响游戏
            }
        }
    }

    /// <summary>
    /// 定位本模块的根目录（...\Modules\XpMultiplier），用于读写配置文件与日志。
    /// </summary>
    internal static class ModPaths
    {
        private static string _moduleRoot;

        public static string ModuleRoot
        {
            get
            {
                if (_moduleRoot != null)
                {
                    return _moduleRoot;
                }

                string root = string.Empty;
                try
                {
                    string assemblyDir = Path.GetDirectoryName(typeof(XpMultiplierSubModule).Assembly.Location);
                    // ...\Modules\XpMultiplier\bin\Win64_Shipping_Client
                    DirectoryInfo binDir = string.IsNullOrEmpty(assemblyDir) ? null : Directory.GetParent(assemblyDir);
                    DirectoryInfo moduleDir = binDir == null ? null : binDir.Parent;
                    if (moduleDir != null)
                    {
                        root = moduleDir.FullName;
                    }
                    else if (!string.IsNullOrEmpty(assemblyDir))
                    {
                        root = assemblyDir;
                    }
                }
                catch
                {
                    root = string.Empty;
                }

                _moduleRoot = root;
                return _moduleRoot;
            }
        }

        public static string ConfigFile
        {
            get { return Path.Combine(ModuleRoot, "ModuleData", "xp_config.txt"); }
        }
    }

    /// <summary>
    /// 纯文本配置，格式为 key = value，# 或 // 开头为注释。
    /// </summary>
    internal sealed class Config
    {
        public const float DefaultMultiplier = 3f;

        public float SkillXpMultiplier = DefaultMultiplier;
        public float TroopXpMultiplier = DefaultMultiplier;
        public float LevelSpeedMultiplier = DefaultMultiplier;

        /// <summary>true 时只加速玩家所在家族，AI 领主/商队保持原版速度。</summary>
        public bool PlayerOnly = false;

        private const string DefaultText =
            "# Xp Multiplier 配置文件\r\n" +
            "# 修改后重启游戏 / 服务器生效。填 1.0 表示关闭该项，3.0 表示三倍。\r\n" +
            "# 允许范围 0.1 ~ 100。倍率只影响“获得速度”，不会追溯修改已有经验。\r\n" +
            "\r\n" +
            "# 英雄技能经验倍率（战斗、医疗、锻造、劝说、跑商…… 所有技能经验来源）\r\n" +
            "skill_xp = 3.0\r\n" +
            "\r\n" +
            "# 兵种经验倍率（战斗结算、每日训练、队长共享经验）\r\n" +
            "troop_xp = 3.0\r\n" +
            "\r\n" +
            "# 角色等级升级速度（等级所需经验按此倍数下调）\r\n" +
            "level_speed = 3.0\r\n" +
            "\r\n" +
            "# true = 只加速玩家家族（自己和同伴）；false = 全场所有领主一起加速。\r\n" +
            "# 注意：设为 false 时敌方领主和 AI 队伍也会同步变强，等于抵消了优势。\r\n" +
            "player_only = false\r\n";

        public string Describe()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "skill_xp={0:0.##}, troop_xp={1:0.##}, level_speed={2:0.##}, player_only={3}",
                SkillXpMultiplier, TroopXpMultiplier, LevelSpeedMultiplier, PlayerOnly);
        }

        public static Config Load(string filePath, out bool createdDefaultFile)
        {
            createdDefaultFile = false;
            Config config = new Config();

            try
            {
                if (!File.Exists(filePath))
                {
                    string dir = Path.GetDirectoryName(filePath);
                    if (!string.IsNullOrEmpty(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                    File.WriteAllText(filePath, DefaultText, new UTF8Encoding(false));
                    createdDefaultFile = true;
                    ApplyCoopOverride(config);
                    return config;
                }

                foreach (string rawLine in File.ReadAllLines(filePath))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line[0] == '#' || line.StartsWith("//", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                    {
                        continue;
                    }

                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string value = line.Substring(eq + 1).Trim();

                    int comment = value.IndexOf('#');
                    if (comment >= 0)
                    {
                        value = value.Substring(0, comment).Trim();
                    }

                    if (key == "player_only")
                    {
                        config.PlayerOnly = ParseBool(value, config.PlayerOnly);
                        continue;
                    }

                    float parsed;
                    if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                    {
                        continue;
                    }

                    parsed = Clamp(parsed);
                    switch (key)
                    {
                        case "skill_xp":
                            config.SkillXpMultiplier = parsed;
                            break;
                        case "troop_xp":
                            config.TroopXpMultiplier = parsed;
                            break;
                        case "level_speed":
                            config.LevelSpeedMultiplier = parsed;
                            break;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("读取配置失败，使用默认值: " + e);
            }

            // 管理器可视化配置优先：CoopData\mod-config.json 的 "xpMultiplier" 段
            ApplyCoopOverride(config);

            return config;
        }

        private static void ApplyCoopOverride(Config config)
        {
            string coopSource;
            if (CoopConfig.TryApply(config, out coopSource))
            {
                Log.Info("倍率来源: " + coopSource + " 的 xpMultiplier 段（管理器可调）");
            }
        }

        /// <summary>供 CoopConfig 复用的范围钳制。</summary>
        public static float ClampPublic(float value)
        {
            return Clamp(value);
        }

        private static float Clamp(float value)
        {
            if (value < 0.1f)
            {
                return 0.1f;
            }
            if (value > 100f)
            {
                return 100f;
            }
            return value;
        }

        private static bool ParseBool(string value, bool fallback)
        {
            if (string.IsNullOrEmpty(value))
            {
                return fallback;
            }

            switch (value.Trim().ToLowerInvariant())
            {
                case "1":
                case "true":
                case "yes":
                case "on":
                case "y":
                    return true;
                case "0":
                case "false":
                case "no":
                case "off":
                case "n":
                    return false;
                default:
                    return fallback;
            }
        }
    }
}
