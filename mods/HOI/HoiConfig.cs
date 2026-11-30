using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using CoopBridge;

namespace HOI
{
    /// <summary>
    /// HOI 的少量配置。优先级：
    ///   1) CoopData\mod-config.json 的 "hoi" 段（管理器「模组配置」写入）
    ///   2) 模块自己的 ModuleData\hoi_config.txt（单机/没装管理器时用）
    ///   3) 内置默认值
    ///
    /// 目前只有两个键：
    ///   war_sound_enabled = true/false
    ///   war_sound_volume  = 0..100（百分比）
    /// </summary>
    internal sealed class HoiConfig
    {
        public const int DefaultVolume = 70;

        public bool WarSoundEnabled = true;
        public int WarSoundVolume = DefaultVolume;

        /// <summary>读到的配置来源，仅用于日志。</summary>
        public string Source = "default";

        public float Volume01
        {
            get { return Math.Max(0f, Math.Min(1f, WarSoundVolume / 100f)); }
        }

        public string Describe()
        {
            return "war_sound_enabled=" + WarSoundEnabled
                + ", war_sound_volume=" + WarSoundVolume + "%"
                + " (source: " + Source + ")";
        }

        public static HoiConfig Load()
        {
            HoiConfig cfg = new HoiConfig();

            try
            {
                ApplyTextFile(Path.Combine(Paths.ModuleRoot, "ModuleData", "hoi_config.txt"), cfg);
            }
            catch (Exception e)
            {
                Log.Warn("读取 hoi_config.txt 失败: " + e.Message);
            }

            foreach (string path in CandidateJsonPaths())
            {
                try
                {
                    if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    {
                        continue;
                    }

                    string text = File.ReadAllText(path);
                    string body;
                    if (!TryExtractSection(text, "\"hoi\"", out body))
                    {
                        continue;
                    }

                    ApplyJsonValues(body, cfg);
                    cfg.Source = path;
                    Log.Info("已套用 Coop 配置: " + path);
                    break;
                }
                catch (Exception e)
                {
                    Log.Warn("读取 Coop 配置失败 (" + path + "): " + e.Message);
                }
            }

            if (cfg.WarSoundVolume < 0) cfg.WarSoundVolume = 0;
            if (cfg.WarSoundVolume > 100) cfg.WarSoundVolume = 100;
            return cfg;
        }

        private static void ApplyTextFile(string path, HoiConfig cfg)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return;
            }

            foreach (string rawLine in File.ReadAllLines(path))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//"))
                {
                    continue;
                }

                int eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, eq).Trim();
                string value = line.Substring(eq + 1).Trim();
                // 去掉行尾注释
                int hash = value.IndexOf('#');
                if (hash >= 0) value = value.Substring(0, hash).Trim();
                int slash = value.IndexOf("//", StringComparison.Ordinal);
                if (slash >= 0) value = value.Substring(0, slash).Trim();

                if (ApplyValue(key, value, cfg))
                {
                    cfg.Source = path;
                }
            }
        }

        private static IEnumerable<string> CandidateJsonPaths()
        {
            List<string> list = new List<string>();

            string coopDataDir = SafeGetEnv("COOP_DATA_DIR");
            if (!string.IsNullOrEmpty(coopDataDir))
            {
                list.Add(Path.Combine(coopDataDir, "mod-config.json"));
            }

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

        /// <summary>截出 "hoi": { ... } 的对象体（不含大括号），先去掉整行 // 注释。</summary>
        private static bool TryExtractSection(string text, string sectionName, out string body)
        {
            body = null;
            string clean = Regex.Replace(text, @"//[^\r\n]*", string.Empty);

            int key = clean.IndexOf(sectionName, StringComparison.Ordinal);
            if (key < 0)
            {
                return false;
            }

            int open = clean.IndexOf('{', key + sectionName.Length);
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

        private static void ApplyJsonValues(string body, HoiConfig cfg)
        {
            Regex rx = new Regex(
                "\"([A-Za-z_][A-Za-z0-9_]*)\"\\s*:\\s*(\"[^\"]*\"|true|false|-?[0-9]+(?:\\.[0-9]+)?)",
                RegexOptions.IgnoreCase);

            foreach (Match m in rx.Matches(body))
            {
                string key = m.Groups[1].Value;
                string raw = m.Groups[2].Value.Trim();
                if (raw.Length > 1 && raw[0] == '"' && raw[raw.Length - 1] == '"')
                {
                    raw = raw.Substring(1, raw.Length - 2);
                }
                ApplyValue(key, raw, cfg);
            }
        }

        private static bool ApplyValue(string key, string raw, HoiConfig cfg)
        {
            if (string.IsNullOrEmpty(key) || raw == null)
            {
                return false;
            }

            key = key.Trim().ToLowerInvariant();
            raw = raw.Trim();

            if (key == "war_sound_enabled")
            {
                cfg.WarSoundEnabled = ParseBool(raw, cfg.WarSoundEnabled);
                return true;
            }

            if (key == "war_sound_volume")
            {
                float f;
                if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                {
                    // 兼容手写的 0.0~1.0 小数写法
                    if (f > 0f && f <= 1f && raw.IndexOf('.') >= 0)
                    {
                        f *= 100f;
                    }
                    if (f < 0f) f = 0f;
                    if (f > 100f) f = 100f;
                    cfg.WarSoundVolume = (int)Math.Round(f);
                    return true;
                }
            }

            return false;
        }

        private static bool ParseBool(string raw, bool fallback)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return fallback;
            }
            switch (raw.Trim().ToLowerInvariant())
            {
                case "1":
                case "true":
                case "yes":
                case "on":
                    return true;
                case "0":
                case "false":
                case "no":
                case "off":
                    return false;
                default:
                    return fallback;
            }
        }
    }
}
