using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace CoopRtsCamera
{
    /// <summary>把配置里的 InputKey 名解析成按键组合；解析不出来的键退回默认值并记一条警告。</summary>
    internal sealed class CommandBindings
    {
        internal readonly InputKey[] Modifier;
        internal readonly InputKey[] Queue;
        internal readonly InputKey[] Width;
        internal readonly InputKey[] Charge;
        internal readonly InputKey[] Defend;
        internal readonly InputKey[] FaceEnemy;
        internal readonly InputKey[] Follow;
        internal readonly InputKey[] Volley;
        internal readonly InputKey[] SelectAll;
        internal readonly InputKey[] Clear;

        internal CommandBindings(CommandConfig cfg)
        {
            Modifier = Parse(cfg.KeyModifier, InputKey.LeftAlt);
            Queue = Parse(cfg.KeyQueue, InputKey.LeftShift);
            Width = Parse(cfg.KeyWidth, InputKey.LeftControl);
            Charge = Parse(cfg.KeyCharge, InputKey.C);
            Defend = Parse(cfg.KeyDefend, InputKey.B);
            FaceEnemy = Parse(cfg.KeyFaceEnemy, InputKey.G);
            Follow = Parse(cfg.KeyFollow, InputKey.H);
            Volley = Parse(cfg.KeyVolley, InputKey.V);
            SelectAll = Parse(cfg.KeySelectAll, InputKey.A);
            Clear = Parse(cfg.KeyClear, InputKey.D);
        }

        internal bool ModifierDown { get { return Down(Modifier); } }
        internal bool QueueDown { get { return Down(Queue); } }
        internal bool WidthDown { get { return Down(Width); } }

        /// <summary>最后一个键刚按下、前面的键都按住，才算组合键触发。</summary>
        internal static bool Pressed(InputKey[] keys)
        {
            if (keys == null || keys.Length == 0) return false;
            for (int i = 0; i < keys.Length - 1; i++)
            {
                if (!Input.IsKeyDown(keys[i])) return false;
            }
            return Input.IsKeyPressed(keys[keys.Length - 1]);
        }

        internal static bool Down(InputKey[] keys)
        {
            if (keys == null || keys.Length == 0) return false;
            for (int i = 0; i < keys.Length; i++)
            {
                if (!Input.IsKeyDown(keys[i])) return false;
            }
            return true;
        }

        /// <summary>鼠标被相机捕获时用屏幕中心瞄准，和原版指挥一致。</summary>
        internal static Vec2 MouseScreenPoint()
        {
            ScreenBase top = ScreenManager.TopScreen;
            return top != null && top.MouseVisible ? Input.MousePositionRanged : new Vec2(0.5f, 0.5f);
        }

        private static InputKey[] Parse(string text, InputKey fallback)
        {
            if (string.IsNullOrEmpty(text)) return new[] { fallback };

            string[] parts = text.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            List<InputKey> keys = new List<InputKey>(parts.Length);
            for (int i = 0; i < parts.Length; i++)
            {
                InputKey key;
                if (!TryParseKey(parts[i].Trim(), out key))
                {
                    Log.Warn("[command] 按键配置无法解析: " + text + "，退回 " + fallback);
                    return new[] { fallback };
                }
                keys.Add(key);
            }

            return keys.Count > 0 ? keys.ToArray() : new[] { fallback };
        }

        private static bool TryParseKey(string name, out InputKey key)
        {
            key = InputKey.Invalid;
            if (string.IsNullOrEmpty(name)) return false;
            if (name.Equals("Alt", StringComparison.OrdinalIgnoreCase)) { key = InputKey.LeftAlt; return true; }
            if (name.Equals("Shift", StringComparison.OrdinalIgnoreCase)) { key = InputKey.LeftShift; return true; }
            if (name.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || name.Equals("Control", StringComparison.OrdinalIgnoreCase))
            {
                key = InputKey.LeftControl;
                return true;
            }
            return Enum.TryParse<InputKey>(name, true, out key) && key != InputKey.Invalid;
        }
    }
}
