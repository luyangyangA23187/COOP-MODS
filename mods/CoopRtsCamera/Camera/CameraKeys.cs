using System;
using CoopBridge;
using TaleWorlds.InputSystem;

namespace CoopRtsCamera
{
    /// <summary>配置里的热键名 → InputKey。解析失败不让特性失效，退回默认键并记日志。</summary>
    internal sealed class CameraHotKeys
    {
        internal InputKey Toggle;
        internal InputKey Hud;
        internal InputKey FollowAgent;
        internal InputKey FollowFormation;

        internal static CameraHotKeys FromConfig(CameraConfig cfg)
        {
            CameraHotKeys keys = new CameraHotKeys();
            keys.Toggle = Parse(cfg.ToggleKey, InputKey.F10, "camera_toggle_key");
            keys.Hud = Parse(cfg.HudKey, InputKey.F11, "camera_hud_key");
            keys.FollowAgent = Parse(cfg.FollowAgentKey, InputKey.F9, "camera_follow_agent_key");
            keys.FollowFormation = Parse(cfg.FollowFormationKey, InputKey.F8, "camera_follow_formation_key");
            return keys;
        }

        internal static bool Pressed(IInputContext input, InputKey key)
        {
            return input != null && input.IsKeyPressed(key);
        }

        private static InputKey Parse(string text, InputKey fallback, string keyName)
        {
            if (!string.IsNullOrEmpty(text))
            {
                InputKey parsed;
                if (Enum.TryParse<InputKey>(text.Trim(), true, out parsed))
                {
                    return parsed;
                }
            }

            Log.Warn("[camera] 配置 " + keyName + "=" + (text ?? "null") + " 不是合法的 InputKey，改用 " + fallback);
            return fallback;
        }
    }
}
