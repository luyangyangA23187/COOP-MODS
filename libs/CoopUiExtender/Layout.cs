// 所有尺寸都是未缩放 Gauntlet 单位，与 SuggestedWidth/Margin 同空间。
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;

namespace CoopUiExtender
{
    internal static class UiMetrics
    {
        /// <summary>原版 Encyclopedia.SubPage.Info.Text 字号为 20。</summary>
        public const float DefaultBaseFontSize = 20f;

        /// <summary>原版分隔线间距为 20。</summary>
        public const float DividerMarginTop = 1.00f;

        /// <summary>原版 EncyclopediaDivider.xml 的 CollapseIndicator 为 19×19。</summary>
        public const float ArrowSize = 0.95f;

        /// <summary>原版 PositionYOffset=-3。</summary>
        public const float ArrowOffsetY = -0.15f;

        /// <summary>原版 Header TextWidget 的 MarginLeft=10。</summary>
        public const float HeaderMarginLeft = 0.50f;

        /// <summary>原版 CollapserLine 的 SuggestedHeight=2。</summary>
        public const float LineThickness = 0.10f;

        /// <summary>原版人物页 Info 的 MarginLeft=15；所有行只能共用列表容器缩进，行内不得再缩进。</summary>
        public const float ContentInset = 0.75f;

        /// <summary>原版人物页 MarginRight=25。</summary>
        public const float ContentRightInset = 1.25f;

        public const float ListTopGap = 0.20f;

        public const float RowGap = 0.15f;

        public const float LineGap = 0.10f;

        public const float SpacerHeight = 0.30f;

        public const float SubHeaderGap = 0.40f;

        public const float CursorExtendX = 0.40f;
        public const float CursorExtendY = 0.30f;

        /// <summary>标签超宽必须换行，不能把值列挤没。</summary>
        public const float LabelColumnShare = 0.55f;

        public const float LabelValueGap = 0.30f;
    }

    public sealed class UiLayout
    {
        private UiLayout()
        {
        }

        public float Base { get; private set; }

        public float Available { get; private set; }

        /// <summary>true = 面板宽度还没量到，用的是兜底宽度，布局完成后会按实测重画一次。</summary>
        public bool Provisional { get; private set; }

        public float ContentInset { get; private set; }

        public float RightInset { get; private set; }
        public float ListTopGap { get; private set; }
        public float RowGap { get; private set; }
        public float LineGap { get; private set; }
        public float SpacerHeight { get; private set; }
        public float SubHeaderGap { get; private set; }
        public float DividerGap { get; private set; }
        public float ArrowSize { get; private set; }
        public float ArrowOffsetY { get; private set; }
        public float HeaderIndent { get; private set; }
        public float LineThickness { get; private set; }
        public float CursorExtendX { get; private set; }
        public float CursorExtendY { get; private set; }

        public float LabelColumn { get; set; }


        public static UiLayout Create(UIContext ui, Brush bodyBrush, float available)
        {
            UiLayout layout = new UiLayout();

            float baseSize = UiTheme.BaseFontSize;
            if (baseSize <= 0f)
            {
                baseSize = FontSizeOf(bodyBrush);
            }
            if (baseSize <= 0f)
            {
                baseSize = UiMetrics.DefaultBaseFontSize;
            }

            layout.Base = baseSize;
            layout.Provisional = available < MinUsableWidth;
            layout.Available = layout.Provisional
                ? Math.Max(UiTheme.FallbackContentWidth, MinUsableWidth)
                : available;

            layout.ContentInset = Round(baseSize * UiMetrics.ContentInset);
            layout.RightInset = Round(baseSize * UiMetrics.ContentRightInset);
            layout.ListTopGap = Round(baseSize * UiMetrics.ListTopGap);
            layout.RowGap = Round(baseSize * UiMetrics.RowGap);
            layout.LineGap = Round(baseSize * UiMetrics.LineGap);
            layout.SpacerHeight = Round(baseSize * UiMetrics.SpacerHeight);
            layout.SubHeaderGap = Round(baseSize * UiMetrics.SubHeaderGap);
            layout.DividerGap = Round(baseSize * UiMetrics.DividerMarginTop);
            layout.ArrowSize = Round(baseSize * UiMetrics.ArrowSize);
            layout.ArrowOffsetY = baseSize * UiMetrics.ArrowOffsetY;
            layout.HeaderIndent = Round(baseSize * UiMetrics.HeaderMarginLeft);
            layout.LineThickness = Math.Max(1f, Round(baseSize * UiMetrics.LineThickness));
            layout.CursorExtendX = Round(baseSize * UiMetrics.CursorExtendX);
            layout.CursorExtendY = Round(baseSize * UiMetrics.CursorExtendY);
            return layout;
        }

        /// <summary>比这还窄就当没量到（首帧 Size 是 0，或者面板被折叠）。</summary>
        private const float MinUsableWidth = 40f;

        private static float Round(float value)
        {
            return (float)Math.Round(value, 1);
        }


        public static float AvailableWidth(Widget widget)
        {
            int guard = 0;
            for (Widget w = widget; w != null && guard < 8; w = w.ParentWidget, guard++)
            {
                if (w.Size.X > MinUsableWidth && !w.IsHidden)
                {
                    return w.Size.X / ScaleOf(w);
                }
            }
            return 0f;
        }

        /// <summary>控件当前用的缩放系数：Gauntlet 的 _scaleToUse 默认就是 UIContext.CustomScale（我们建出来的控件都不改 DoNotUseCustomScale）。</summary>
        public static float ScaleOf(Widget widget)
        {
            UIContext ui = widget == null ? null : widget.Context;
            float scale = ui == null ? 1f : ui.CustomScale;
            return scale > 0.01f ? scale : 1f;
        }

        public float LabelColumnFor(int cells)
        {
            int columns = cells < 1 ? 1 : cells;
            float cap = Available * UiTheme.LabelColumnShare / columns;
            if (LabelColumn <= 0f || cap <= 0f)
            {
                return 0f;
            }
            return Math.Min(LabelColumn, Math.Max(cap, Base * 1.5f));
        }

        public float TextWidth(Brush brush, string text)
        {
            return TextMetrics.Width(brush, text, Base);
        }

        public float LineHeight(Brush brush)
        {
            return TextMetrics.LineHeight(brush, Base);
        }

        public static float FontSizeOf(Brush brush)
        {
            if (brush == null)
            {
                return 0f;
            }
            if (brush.FontSize > 0)
            {
                return brush.FontSize;
            }
            return TextMetrics.FontSizeOf(brush);
        }
    }

    /// <summary>
    /// 文字宽度/行高，刻意全走反射：`Brush.Font` 的返回类型是 TaleWorlds.TwoDimension.Font，而宿主模组的 csproj 不引用该程序集，本库是源码级共享库，不能强制宿主加引用。
    /// 算式照抄原版 `Text.GetPreferredSize`：scale = 字号 / Font.Size；字符宽 = (XAdvance + 0.5) × scale；行高 = (Font.Base + 5) × scale。字体里没有的字符（中文）按全角 1 × 字号估。
    /// </summary>
    internal static class TextMetrics
    {
        private const float ExtraPaddingHorizontal = 0.5f;
        private const float ExtraPaddingVertical = 5f;

        private static PropertyInfo _brushFont;
        private static PropertyInfo _fontSizeOfFont;
        private static PropertyInfo _fontBase;
        private static PropertyInfo _fontCharacters;
        private static FieldInfo _xAdvance;
        private static bool _reflectionFailed;

        private static object _cachedFont;
        private static float _cachedFontSize;
        private static readonly Dictionary<char, float> WidthRatioCache = new Dictionary<char, float>();

        public static float FontSizeOf(Brush brush)
        {
            try
            {
                int size = brush == null ? 0 : brush.FontSize;
                if (size > 0)
                {
                    return size;
                }
                object font = ResolveFont(brush);
                if (font == null)
                {
                    return 0f;
                }
                EnsureReflection();
                return (int)_fontSizeOfFont.GetValue(font);
            }
            catch
            {
                return 0f;
            }
        }

        public static float Width(Brush brush, string text, float fallbackFontSize)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0f;
            }
            float fontSize = UiLayout.FontSizeOf(brush);
            if (fontSize <= 0f)
            {
                fontSize = fallbackFontSize;
            }

            object font = ResolveFont(brush);
            if (font == null)
            {
                return Estimate(text, fontSize);
            }

            try
            {
                EnsureReflection();
                float total = 0f;
                for (int i = 0; i < text.Length; i++)
                {
                    total += WidthRatio(font, text[i], fontSize);
                }
                return total * fontSize;
            }
            catch
            {
                return Estimate(text, fontSize);
            }
        }

        public static float LineHeight(Brush brush, float fallbackFontSize)
        {
            float fontSize = UiLayout.FontSizeOf(brush);
            if (fontSize <= 0f)
            {
                fontSize = fallbackFontSize;
            }
            object font = ResolveFont(brush);
            if (font == null)
            {
                return fontSize * 1.2f;
            }
            try
            {
                EnsureReflection();
                int baseLine = (int)_fontBase.GetValue(font);
                int fontPixels = (int)_fontSizeOfFont.GetValue(font);
                if (fontPixels <= 0)
                {
                    return fontSize * 1.2f;
                }
                return (baseLine + ExtraPaddingVertical) * fontSize / fontPixels;
            }
            catch
            {
                return fontSize * 1.2f;
            }
        }


        private static float WidthRatio(object font, char c, float fontSize)
        {
            if (!ReferenceEquals(font, _cachedFont) || Math.Abs(_cachedFontSize - fontSize) > 0.01f)
            {
                _cachedFont = font;
                _cachedFontSize = fontSize;
                WidthRatioCache.Clear();
            }
            float ratio;
            if (WidthRatioCache.TryGetValue(c, out ratio))
            {
                return ratio;
            }

            int fontPixels = (int)_fontSizeOfFont.GetValue(font);
            IDictionary characters = _fontCharacters.GetValue(font, null) as IDictionary;
            int code = c;
            if (characters != null && characters.Contains(code))
            {
                object info = characters[code];
                int advance = (int)_xAdvance.GetValue(info);
                ratio = fontPixels <= 0 ? 0.5f : (advance + ExtraPaddingHorizontal) / fontPixels;
            }
            else if (IsFullWidth(c))
            {
                // 字体里没有的中日韩字符：渲染时会换用 CJK 字体，宽度就是 1 个全角（与字号相同）。
                ratio = 1f;
            }
            else if (characters != null && characters.Contains(0))
            {
                // .notdef（原版也是这么量的：找不到的字符按 0 号字符算）。
                object info = characters[0];
                int advance = (int)_xAdvance.GetValue(info);
                ratio = fontPixels <= 0 ? 0.5f : (advance + ExtraPaddingHorizontal) / fontPixels;
            }
            else
            {
                ratio = 0.5f;
            }

            WidthRatioCache[c] = ratio;
            return ratio;
        }

        private static bool IsFullWidth(char c)
        {
            return (c >= 0x1100 && c <= 0x115F)
                || (c >= 0x2E80 && c <= 0x303E)
                || (c >= 0x3041 && c <= 0x33FF)
                || (c >= 0x3400 && c <= 0x4DBF)
                || (c >= 0x4E00 && c <= 0x9FFF)
                || (c >= 0xA000 && c <= 0xA4CF)
                || (c >= 0xAC00 && c <= 0xD7A3)
                || (c >= 0xF900 && c <= 0xFAFF)
                || (c >= 0xFE30 && c <= 0xFE6F)
                || (c >= 0xFF00 && c <= 0xFF60)
                || (c >= 0xFFE0 && c <= 0xFFE6);
        }

        /// <summary>完全量不了时的估算：全角 1.0、其余 0.5（原版拉丁字平均就是这个量级）。</summary>
        private static float Estimate(string text, float fontSize)
        {
            float total = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                total += IsFullWidth(text[i]) ? 1f : 0.5f;
            }
            return total * fontSize;
        }

        private static object ResolveFont(Brush brush)
        {
            EnsureReflection();
            if (_reflectionFailed || _brushFont == null || brush == null)
            {
                return null;
            }
            try
            {
                return _brushFont.GetValue(brush, null);
            }
            catch
            {
                return null;
            }
        }

        private static void EnsureReflection()
        {
            if (_reflectionFailed || _brushFont != null)
            {
                return;
            }
            try
            {
                Type fontType = null;
                _brushFont = typeof(Brush).GetProperty("Font", BindingFlags.Public | BindingFlags.Instance);
                if (_brushFont != null)
                {
                    fontType = _brushFont.PropertyType;
                }
                if (fontType == null)
                {
                    _reflectionFailed = true;
                    return;
                }
                _fontSizeOfFont = fontType.GetProperty("Size", BindingFlags.Public | BindingFlags.Instance);
                _fontBase = fontType.GetProperty("Base", BindingFlags.Public | BindingFlags.Instance);
                _fontCharacters = fontType.GetProperty("Characters", BindingFlags.Public | BindingFlags.Instance);
                Type characterType = _fontCharacters == null ? null : _fontCharacters.PropertyType;
                if (characterType != null && characterType.IsGenericType)
                {
                    Type[] arguments = characterType.GetGenericArguments();
                    if (arguments.Length == 2)
                    {
                        _xAdvance = arguments[1].GetField("XAdvance", BindingFlags.Public | BindingFlags.Instance);
                    }
                }
                _reflectionFailed = _fontSizeOfFont == null || _fontBase == null
                    || _fontCharacters == null || _xAdvance == null;
            }
            catch
            {
                _reflectionFailed = true;
            }
        }
    }
}
