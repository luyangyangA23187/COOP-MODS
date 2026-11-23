using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace XpMultiplier
{
    /// <summary>
    /// 从 CoopData\mod-config.json 的 "xpMultiplier" 段读取倍率。
    /// 这样专用服务器管理器（BannerlordCoopServerManager.exe）的「模组配置」页
    /// 就能直接可视化调整倍率，不需要手改 xp_config.txt。
    ///
    /// 该段由本模组自己定义，Coop 不认识也不会改动它；管理器补丁会往这里写值。
    /// 读不到时自动退回 ModuleData\xp_config.txt。
    /// </summary>
    internal static class CoopConfig
    {
        private const string SectionName = "\"xpMultiplier\"";

        /// <summary>
        /// 尝试用 mod-config.json 里的倍率覆盖 config。返回 true 表示成功套用。
        /// </summary>
        public static bool TryApply(Config config, out string source)
        {
            source = null;

            foreach (string path in Candidates())
            {
                try
                {
                    if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    {
                        continue;
                    }

                    string text;
                    try
                    {
                        text = File.ReadAllText(path);
                    }
                    catch (IOException)
                    {
                        continue;
                    }

                    string body;
                    if (!TryExtractSection(text, out body))
                    {
                        continue;
                    }

                    if (ApplyValues(body, config))
                    {
                        source = path;
                        return true;
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("读取 Coop 配置失败 (" + path + "): " + e.Message);
                }
            }

            return false;
        }

        private static IEnumerable<string> Candidates()
        {
            List<string> list = new List<string>();

            string coopDataDir = SafeGetEnv("COOP_DATA_DIR");
            if (!string.IsNullOrEmpty(coopDataDir))
            {
                list.Add(Path.Combine(coopDataDir, "mod-config.json"));
            }

            // 管理器把这个变量指向 ...\CoopData\DedicatedServer，配置文件在上一级
            string userDir = SafeGetEnv("BANNERLORD_USER_DIR");
            if (!string.IsNullOrEmpty(userDir))
            {
                string parent = SafeParent(userDir);
                if (!string.IsNullOrEmpty(parent))
                {
                    list.Add(Path.Combine(parent, "mod-config.json"));
                }
                list.Add(Path.Combine(userDir, "mod-config.json"));
            }

            string documents = null;
            try
            {
                documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            }
            catch
            {
                documents = null;
            }
            if (!string.IsNullOrEmpty(documents))
            {
                list.Add(Path.Combine(
                    documents, "Mount and Blade II Bannerlord", "CoopData", "mod-config.json"));
            }

            return list;
        }

        private static string SafeGetEnv(string name)
        {
            try
            {
                return Environment.GetEnvironmentVariable(name);
            }
            catch
            {
                return null;
            }
        }

        private static string SafeParent(string path)
        {
            try
            {
                DirectoryInfo parent = Directory.GetParent(path);
                return parent == null ? null : parent.FullName;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>截出 "xpMultiplier": { ... } 的对象体（不含大括号），先去掉注释。</summary>
        private static bool TryExtractSection(string text, out string body)
        {
            body = null;

            // 去掉整行 // 注释，避免注释里的括号干扰配对
            string clean = Regex.Replace(text, @"//[^\r\n]*", string.Empty);

            int key = clean.IndexOf(SectionName, StringComparison.Ordinal);
            if (key < 0)
            {
                return false;
            }

            int open = clean.IndexOf('{', key + SectionName.Length);
            if (open < 0)
            {
                return false;
            }

            int depth = 0;
            for (int i = open; i < clean.Length; i++)
            {
                char c = clean[i];
                if (c == '{')
                {
                    depth++;
                }
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        body = clean.Substring(open + 1, i - open - 1);
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool ApplyValues(string body, Config config)
        {
            bool any = false;
            Regex rx = new Regex(
                "\"([A-Za-z_][A-Za-z0-9_]*)\"\\s*:\\s*(\"[^\"]*\"|true|false|-?[0-9]+(?:\\.[0-9]+)?)",
                RegexOptions.IgnoreCase);

            foreach (Match m in rx.Matches(body))
            {
                string key = m.Groups[1].Value.ToLowerInvariant();
                string raw = m.Groups[2].Value.Trim();
                if (raw.Length > 1 && raw[0] == '"' && raw[raw.Length - 1] == '"')
                {
                    raw = raw.Substring(1, raw.Length - 2);
                }

                if (key == "player_only")
                {
                    config.PlayerOnly = ParseBool(raw, config.PlayerOnly);
                    any = true;
                    continue;
                }

                float parsed;
                if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                {
                    continue;
                }

                parsed = Config.ClampPublic(parsed);
                switch (key)
                {
                    case "skill_xp":
                        config.SkillXpMultiplier = parsed;
                        any = true;
                        break;
                    case "troop_xp":
                        config.TroopXpMultiplier = parsed;
                        any = true;
                        break;
                    case "level_speed":
                        config.LevelSpeedMultiplier = parsed;
                        any = true;
                        break;
                }
            }

            return any;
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
