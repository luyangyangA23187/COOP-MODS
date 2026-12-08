using System;
using System.Globalization;
using System.IO;
using CoopBridge;

namespace HOI
{
    internal sealed class HoiConfig
    {
        public const int DefaultVolume = 70;

        public bool WarSoundEnabled = true;
        public int WarSoundVolume = DefaultVolume;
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
            string fallback = Path.Combine(Paths.ModuleRoot, "ModuleData", "hoi_config.txt");

            try
            {
                CfgSection section = Cfg.Load("hoi");
                if (section.Count > 0)
                {
                    cfg.Source = Paths.ConfigFile;
                }
                else
                {
                    section = Cfg.Load("hoi", fallback);
                    if (section.Count > 0)
                    {
                        cfg.Source = fallback;
                    }
                }

                cfg.WarSoundEnabled = ParseBool(section.Get("war_sound_enabled", null), cfg.WarSoundEnabled);
                cfg.WarSoundVolume = ParseVolume(section.Get("war_sound_volume", null), cfg.WarSoundVolume);
            }
            catch (Exception e)
            {
                Log.Warn("读取 HOI 配置失败: " + e.Message);
            }

            return cfg;
        }

        internal static int ParseVolume(string raw, int fallback)
        {
            float value;
            if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                return fallback;
            }
            if (value > 0f && value <= 1f && raw.IndexOf('.') >= 0)
            {
                value *= 100f;
            }
            value = Math.Max(0f, Math.Min(100f, value));
            return (int)Math.Round(value);
        }

        internal static bool ParseBool(string raw, bool fallback)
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
