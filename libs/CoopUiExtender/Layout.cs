// 布局模型：把散落在各处的「魔法像素」集中成一份按面板宽度自适应的度量表。
//
// 为什么要这一层（2026-11-30）：
//   1) 旧实现到处硬编码 300 / 720 / 20 / 19 / 15，面板一窄（百科右侧栏）就裁切；
//   2) 键值对的标签和值塞在同一个定宽盒里（AddCell），标签长短不同 → 值列参差不齐；
//   3) 整行文字自带 MarginLeft=15，而 cell 盒从 0 起 → 两种行的左边缘差 15。
//
// 现在只有两类数：
//   - 比例（UiMetrics，基准字号的倍数）—— 决定字号/间距/箭头，和面板宽度无关；
//   - 实测量（UiLayout 实例）—— 面板可用宽度、标签列宽、行高，每次 Fill 按实测重算。
// 单位一律是「未缩放的 Gauntlet 单位」，和 Widget.SuggestedWidth / MarginLeft 同一个空间。
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;

namespace CoopUiExtender
{
    /// <summary>
    /// 比例表：所有值都是「基准字号」的倍数（基准字号默认取正文笔刷的 FontSize，原版是 20）。
    /// 括号里是换算成原版单位后的值 —— 它们同时命中原版 prefab 的实测尺寸，
    /// 所以既不是拍脑袋，也不会随面板宽度变形。改风格改这里，别在渲染代码里写数字。
    /// </summary>
    internal static class UiMetrics
    {
        /// <summary>取不到正文笔刷时的基准字号（原版 Encyclopedia.SubPage.Info.Text = 20）。</summary>
        public const float DefaultBaseFontSize = 20f;

        /// <summary>分区标题上方留空（1.00 × 20 = 20，原版分隔线之间就是 20）。</summary>
        public const float DividerMarginTop = 1.00f;

        /// <summary>折叠箭头边长（0.95 × 20 = 19，= 原版 EncyclopediaDivider.xml 的 CollapseIndicator 19×19）。</summary>
        public const float ArrowSize = 0.95f;

        /// <summary>箭头竖直微调（−0.15 × 20 = −3，= 原版 PositionYOffset=-3）。</summary>
        public const float ArrowOffsetY = -0.15f;

        /// <summary>标题文字距箭头的距离（0.50 × 20 = 10，= 原版 Header TextWidget 的 MarginLeft=10）。</summary>
        public const float HeaderMarginLeft = 0.50f;

        /// <summary>标题右侧横线粗细（0.10 × 20 = 2，= 原版 CollapserLine 的 SuggestedHeight=2）。</summary>
        public const float LineThickness = 0.10f;

        /// <summary>
        /// 内容左边缘（0.75 × 20 = 15）。
        /// **所有**行（KeyValue / Wide / Text / List / SubHeader）共用它，这就是「左边缘对齐」的唯一来源：
        /// 列表容器整体缩进 15，行内控件一律不再缩进。
        /// 15 也是原版人物页 Info 文本的 MarginLeft 与分隔线左端。
        /// </summary>
        public const float ContentInset = 0.75f;

        /// <summary>内容右边缘留白（1.25 × 20 = 25，原版人物页 MarginRight=25）。</summary>
        public const float ContentRightInset = 1.25f;

        /// <summary>列表顶部留白（0.20 × 20 = 4）。</summary>
        public const float ListTopGap = 0.20f;

        /// <summary>表格行之间的空（0.15 × 20 = 3）。</summary>
        public const float RowGap = 0.15f;

        /// <summary>纯文字行之间的空（0.10 × 20 = 2）。</summary>
        public const float LineGap = 0.10f;

        /// <summary>空行高度（0.30 × 20 = 6）。</summary>
        public const float SpacerHeight = 0.30f;

        /// <summary>小标题上方留空（0.40 × 20 = 8）。</summary>
        public const float SubHeaderGap = 0.40f;

        /// <summary>点中分区的横向扩展区（0.40 × 20 = 8 / 0.30 × 20 = 6，原版按钮手感）。</summary>
        public const float CursorExtendX = 0.40f;
        public const float CursorExtendY = 0.30f;

        /// <summary>
        /// 标签列最多占「每格可用宽度」的比例（超了就让标签换行，值列不许被挤没）。
        /// 0.55 的依据：单列行里标签最多占半屏出头，值列至少还有 45%；
        /// 两列行每格 0.275，值列仍有 0.225 × 面板宽，窄面板也能读。
        /// </summary>
        public const float LabelColumnShare = 0.55f;

        /// <summary>「：」后面留的空（0.30 × 20 = 6），算进标签列宽。贴太紧会认成值的一部分。</summary>
        public const float LabelValueGap = 0.30f;
    }

    /// <summary>
    /// 一次渲染用的实测量。由 <see cref="UiLayout.Create"/> 按「面板实际宽度 + 基准字号」算出来，
    /// 面板宽度变了就重算（<see cref="CoopUiExtender.Tick"/> 里会检测）。
    /// </summary>
    public sealed class UiLayout
    {
        private UiLayout()
        {
        }

        /// <summary>基准字号（正文笔刷的 FontSize，取不到时 20）。所有间距都是它的倍数。</summary>
        public float Base { get; private set; }

        /// <summary>行可用宽度（单位）。面板还没布局完时是兜底宽度，此时 <see cref="Provisional"/> 为 true。</summary>
        public float Available { get; private set; }

        /// <summary>true = 面板宽度还没量到，用的是兜底宽度，布局完成后会按实测重画一次。</summary>
        public bool Provisional { get; private set; }

        /// <summary>内容左边缘（列表容器的 MarginLeft；行内不再缩进）。</summary>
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

        /// <summary>标签列宽（由 SectionRenderer 按本节最长标签回填；0 = 本节没有带标签的格）。</summary>
        public float LabelColumn { get; set; }

        // ---- 组装 ----

        /// <summary>
        /// 按面板可用宽度造一份度量。available &lt;= 0 表示「还没布局」，用 UiTheme.FallbackContentWidth 兜底并标记 Provisional。
        /// </summary>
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

        // ---- 量 ----

        /// <summary>
        /// 某个控件「里面」可用的宽度（单位）。沿祖先链找第一个已经布局过的宽度。
        /// 返回 0 表示还没布局（调用方用 Create 的兜底）。
        /// </summary>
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

        /// <summary>
        /// 控件当前用的缩放系数。Gauntlet 的 _scaleToUse 默认就是 UIContext.CustomScale
        /// （Widget.DoNotUseCustomScale 为 false 时），我们建出来的控件都不改这个开关。
        /// </summary>
        public static float ScaleOf(Widget widget)
        {
            UIContext ui = widget == null ? null : widget.Context;
            float scale = ui == null ? 1f : ui.CustomScale;
            return scale > 0.01f ? scale : 1f;
        }

        /// <summary>标签列宽：本节最长标签和「面板宽度上限」取小者。</summary>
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

        /// <summary>文字自然宽度（单位）。字体信息取不到时退回按字号估算。</summary>
        public float TextWidth(Brush brush, string text)
        {
            return TextMetrics.Width(brush, text, Base);
        }

        /// <summary>单行文字高度（单位，含行距；= Text.GetPreferredSize 的 (Font.Base + 5) × 字号 / Font.Size）。</summary>
        public float LineHeight(Brush brush)
        {
            return TextMetrics.LineHeight(brush, Base);
        }

        /// <summary>笔刷用的字号（取不到时用基准字号）。</summary>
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
    /// 文字宽度/行高。**刻意全走反射**：
    /// `Brush.Font` / `FontFactory.GetMappedFontForLocalization` 的返回类型是 TaleWorlds.TwoDimension.Font，
    /// 而宿主模组（LivingCharacters）的 csproj 不引用 TaleWorlds.TwoDimension（只引用 GauntletUI），
    /// 本库是源码级共享库，不能强制宿主加引用。算式照抄原版 `Text.GetPreferredSize`：
    ///   scale = 字号 / Font.Size；字符宽 = (XAdvance + 0.5) × scale；行高 = (Font.Base + 5) × scale。
    /// 字体里没有的字符（中文！）按全角 1 × 字号估。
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

        // 上一次量过的（字体, 字号）：同一页里几十个标签共用，省掉重复反射。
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

        // ---- 内部 ----

        /// <summary>字符宽 / 字号（比值）。命中缓存时几乎零成本。</summary>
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

        /// <summary>按笔刷取字体；取不到返回 null（调用方退回按字号估算）。</summary>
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
