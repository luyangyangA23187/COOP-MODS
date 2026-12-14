using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CoopBridge;

namespace CoopRtsCamera
{
    /// <summary>三段配置：总开关在这里，相机与指挥各自的键在对应特性的 Apply 里，服务端也要读同一份文件。</summary>
    internal sealed class Config
    {
        public bool Enabled = true;
        public bool DebugLog = false;

        public readonly CameraConfig Camera = new CameraConfig();
        public readonly CommandConfig Command = new CommandConfig();
        public readonly OrderPanelConfig OrderPanel = new OrderPanelConfig();

        public static Config ParseText(string text, out List<string> unknownKeys)
        {
            Config cfg = new Config();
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
            }

            // 特性自己的键：camera_* / command_* / orderui_*。键表由各自文件拥有，新增键不必改本文件。
            return Camera.Apply(key, value) || Command.Apply(key, value) || OrderPanel.Apply(key, value);
        }

        private void Clamp()
        {
            Camera.Clamp();
            Command.Clamp();
            OrderPanel.Clamp();
        }

        public static string TemplateFile
        {
            get { return Path.Combine(CoopBridge.Paths.ModuleRoot, "ModuleData", "rts_config.txt"); }
        }

        public static Config Load(out bool created)
        {
            created = false;
            try
            {
                CfgSection section = Cfg.Load("rtsCamera", TemplateFile);
                if (section.Count == 0)
                {
                    created = true;
                    WriteTemplate();
                    return new Config();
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
                Config cfg = ParseText(text.ToString(), out unknown);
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

            return new Config();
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
            sb.Append(", camera=").Append(Camera.Enabled ? "true" : "false");
            sb.Append(", command=").Append(Command.Enabled ? "true" : "false");
            sb.Append(", debug=").Append(DebugLog ? "true" : "false");
            sb.Append(", [camera] ").Append(Camera.Describe());
            sb.Append(", [command] ").Append(Command.Describe());
            sb.Append(", [orderui] ").Append(OrderPanel.Describe());
            return sb.ToString();
        }

        public static string DefaultText
        {
            get
            {
                return
@"# CoopRtsCamera 配置（改完重启游戏生效）
# 服务端也加载本模块并读同一份文件，但相机与指挥只在客户端安装。

# 总开关：false 时相机与指挥都不安装
enabled = true

# 诊断日志（写 rts_camera.log）
debug_log = false

# ── 相机 ────────────────────────────────────────────────────
" + CameraConfig.DefaultText + @"
# ── 指挥 ────────────────────────────────────────────────────
" + CommandConfig.DefaultText + @"
" + OrderPanelConfig.DefaultText;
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
