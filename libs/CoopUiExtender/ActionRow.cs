// 「按钮行」辅助：把业务按钮插到原版页面已有的按钮条里（找不到才新建一行）。
//
// 这是从家族页「改外观」按钮那次事故（2026-11-29 截图：按钮文字竖排三行、压在家谱/关系文字上）
// 提炼出来的通用做法，任何页面都能用：
//   1) 位置跟着原版走 —— 优先插进真实的按钮行，而不是"某个文字控件之后"；
//   2) 尺寸按实测文字算 —— 固定宽度 = 文字宽 + 左右内边距，不用魔法数 120；
//   3) 宽度钳到面板可用宽度 —— 窄面板/长文字不越界，挤了就 warn。
using System;
using System.Collections.Generic;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.GauntletUI.Layout;

namespace CoopUiExtender
{
    /// <summary>一个「按钮行」按钮的声明。默认值对应家族页右侧按钮条的样式。</summary>
    public sealed class ActionRowSpec
    {
        /// <summary>控件 Id（业务用它 <c>FindChild</c> 判重，必填）。</summary>
        public string Id;

        /// <summary>按钮文字（已本地化的字符串，必填）。</summary>
        public string Text;

        /// <summary>① 已有的按钮行：按顺序找，命中就把按钮追加到这一行末尾。</summary>
        public string[] RowWidgetIds;

        /// <summary>② 找不到行时：在这些控件之后新建一行（建议放名字/标题行，别放正文）。</summary>
        public string[] AnchorWidgetIds;

        /// <summary>按钮文字笔刷（默认跟家族页副标题一致）。</summary>
        public string TextBrush = "Clan.RightPanel.SubName.Text";

        /// <summary>按钮底图笔刷；空表示不设（原版图标按钮本来就没有底图）。</summary>
        public string ButtonBrush;

        /// <summary>最小宽度（&gt;0 时生效；文字更宽仍按文字算）。</summary>
        public float MinWidth;

        /// <summary>固定高度（&gt;0）；&lt;=0 用「基准字号 × 1.6」，即 20 号字的 32 高。</summary>
        public float Height;

        /// <summary>左右内边距（默认 10）。</summary>
        public float PaddingHorizontal = 10f;

        /// <summary>与行内已有按钮的间隔（原版按钮条用 10）。</summary>
        public float MarginLeft = 10f;

        /// <summary>只有新建行才用；&lt;=0 用「行间距 × 2」。</summary>
        public float RowMarginTop;
    }

    /// <summary>把按钮插到原版按钮行里。失败返回 null（调用方照常工作，只是没这个按钮）。</summary>
    public static class UiActionRow
    {
        /// <summary>
        /// 插入（或复用）一个文字按钮。幂等：同 Id 已存在时直接返回它。
        /// 规则：① 已有按钮行 → 追加到行末尾；② 否则在锚点控件之后新建一行；③ 都不行 → warn + null。
        /// </summary>
        /// <param name="root">页面根控件（movie 的 RootWidget）。</param>
        /// <param name="spec">按钮声明。</param>
        /// <param name="onClick">点击回调。</param>
        /// <param name="warn">诊断输出（可为 null）。</param>
        public static Widget Insert(Widget root, ActionRowSpec spec, Action<Widget> onClick, Action<string> warn)
        {
            if (root == null || spec == null || string.IsNullOrEmpty(spec.Id) || string.IsNullOrEmpty(spec.Text))
            {
                Report(warn, "按钮声明不完整（需要 Id/Text）：" + (spec == null ? "<null>" : spec.Id));
                return null;
            }

            UIContext ui = root.Context;
            if (ui == null)
            {
                Report(warn, "页面根控件没有 UIContext，跳过按钮 " + spec.Id);
                return null;
            }

            Widget existing = root.FindChild(spec.Id, true);
            if (existing != null)
            {
                return existing;
            }

            Brush textBrush = ResolveBrush(ui, spec.TextBrush);
            float textWidth = MeasureText(ui, textBrush, spec.Text);
            float padding = spec.PaddingHorizontal > 0f ? spec.PaddingHorizontal : 10f;
            float width = Math.Max(textWidth + padding * 2f, spec.MinWidth);
            float height = spec.Height > 0f ? spec.Height : Math.Max(24f, UiLayout.FontSizeOf(textBrush) * 1.6f);

            Widget button = CreateButton(ui, spec, textBrush, width, height, onClick);
            if (button == null)
            {
                return null;
            }

            Widget row = FindRow(root, spec.RowWidgetIds);
            bool createdRow = false;
            if (row == null)
            {
                row = CreateRow(root, spec, out createdRow, warn);
            }
            if (row == null)
            {
                Report(warn, "页面里既没有按钮行也没有可用锚点，跳过按钮 " + spec.Id);
                return null;
            }

            // 钳宽度：面板可用宽度 − 行内已用宽度 − 间隔。窄面板不能越界。
            float available = PanelWidth(row) - RowUsedWidth(row) - (spec.MarginLeft > 0f ? spec.MarginLeft : 0f);
            if (available > 0f && width > available)
            {
                Report(warn, "按钮 " + spec.Id + " 太宽（" + SectionRenderer.F(width) + " > 可用 "
                    + SectionRenderer.F(available) + "），已压缩到可用宽度");
                width = Math.Max(available, 1f);
                SetFixedWidth(button, width);
            }

            row.AddChild(button);
            return button;
        }

        // ---- 内部 ----

        private static Widget CreateButton(UIContext ui, ActionRowSpec spec, Brush textBrush,
            float width, float height, Action<Widget> onClick)
        {
            ButtonWidget button = new ButtonWidget(ui)
            {
                Id = spec.Id,
                DoNotPassEventsToChildren = true,
                IsEnabled = true,
                UpdateChildrenStates = true,
                GamepadNavigationIndex = 0,
                WidthSizePolicy = SizePolicy.Fixed,
                HeightSizePolicy = SizePolicy.Fixed,
                SuggestedWidth = width,
                SuggestedHeight = height,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MarginLeft = spec.MarginLeft > 0f ? spec.MarginLeft : 10f
            };

            Brush buttonBrush = string.IsNullOrEmpty(spec.ButtonBrush) ? null : ui.GetBrush(spec.ButtonBrush);
            if (buttonBrush != null)
            {
                button.Brush = buttonBrush;
            }

            TextWidget label = new TextWidget(ui)
            {
                Text = spec.Text,
                DoNotAcceptEvents = true,
                CanBreakWords = false,          // 关键：不能断词，否则窄盒里会竖排
                WidthSizePolicy = SizePolicy.CoverChildren,
                HeightSizePolicy = SizePolicy.CoverChildren,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (textBrush != null)
            {
                label.Brush = textBrush;
            }
            button.AddChild(label);

            if (onClick != null)
            {
                button.ClickEventHandlers.Add(onClick);
            }
            return button;
        }

        /// <summary>在已有的按钮行里找（返回行容器本身）。</summary>
        private static Widget FindRow(Widget root, string[] ids)
        {
            if (ids == null)
            {
                return null;
            }
            for (int i = 0; i < ids.Length; i++)
            {
                if (string.IsNullOrEmpty(ids[i]))
                {
                    continue;
                }
                Widget found = root.FindChild(ids[i], true);
                if (found == null)
                {
                    continue;
                }
                // 命中的可能是行里某个 50×50 的图标控件，真正的行在它父级。
                if (!LooksLikeRow(found) && found.ParentWidget != null)
                {
                    found = found.ParentWidget;
                }
                if (LooksLikeRow(found))
                {
                    return found;
                }
            }
            return null;
        }

        /// <summary>行容器：横向排布、且不是「单个按钮/图标」本身。</summary>
        private static bool LooksLikeRow(Widget widget)
        {
            if (widget == null || widget.ChildCount == 0)
            {
                return false;
            }
            if (widget is Container)
            {
                return true;
            }
            return widget.ChildCount >= 2;
        }

        /// <summary>找不到按钮行时新建一行（横向 ListPanel），插在锚点控件之后。</summary>
        private static Widget CreateRow(Widget root, ActionRowSpec spec, out bool created, Action<string> warn)
        {
            created = false;
            if (spec.AnchorWidgetIds == null)
            {
                return null;
            }

            for (int i = 0; i < spec.AnchorWidgetIds.Length; i++)
            {
                if (string.IsNullOrEmpty(spec.AnchorWidgetIds[i]))
                {
                    continue;
                }
                Widget anchor = root.FindChild(spec.AnchorWidgetIds[i], true);
                if (anchor == null || anchor.ParentWidget == null)
                {
                    continue;
                }

                UIContext ui = anchor.Context;
                if (ui == null)
                {
                    continue;
                }
                ListPanel row = new ListPanel(ui)
                {
                    WidthSizePolicy = SizePolicy.CoverChildren,
                    HeightSizePolicy = SizePolicy.CoverChildren,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    DoNotAcceptEvents = true,
                    UpdateChildrenStates = true,
                    MarginTop = spec.RowMarginTop > 0f ? spec.RowMarginTop : UiMetrics.RowGap * 2f * BaseOf(anchor)
                };
                row.StackLayout.LayoutMethod = LayoutMethod.HorizontalLeftToRight;

                Widget parent = anchor.ParentWidget;
                int index = parent.GetChildIndex(anchor);
                if (index < 0)
                {
                    index = parent.ChildCount - 1;
                }
                parent.AddChildAtIndex(row, index + 1);
                created = true;
                Report(warn, "页面里没有按钮行，已在 " + spec.AnchorWidgetIds[i] + " 之后新建一行放按钮 " + spec.Id);
                return row;
            }
            return null;
        }

        private static float BaseOf(Widget widget)
        {
            // 基准字号（未缩放单位）：用来把比例值换回像素单位。
            return UiTheme.BaseFontSize > 0f ? UiTheme.BaseFontSize : UiMetrics.DefaultBaseFontSize;
        }

        private static float MeasureText(UIContext ui, Brush brush, string text)
        {
            float fontSize = UiLayout.FontSizeOf(brush);
            return TextMetrics.Width(brush, text, fontSize);
        }

        private static Brush ResolveBrush(UIContext ui, string name)
        {
            Brush brush = null;
            if (!string.IsNullOrEmpty(name))
            {
                try
                {
                    brush = ui.GetBrush(name);
                }
                catch
                {
                    brush = null;
                }
            }
            if (brush != null)
            {
                return brush;
            }
            brush = ui.GetBrush(UiTheme.LabelBrush);
            return brush ?? ui.DefaultBrush;
        }

        /// <summary>沿祖先链取最宽的那个容器宽度（未缩放单位）—— 行本身是 CoverChildren，不能拿它当面板宽。</summary>
        private static float PanelWidth(Widget widget)
        {
            float best = 0f;
            Widget current = widget;
            for (int i = 0; i < 8 && current != null; i++)
            {
                if (!current.IsHidden)
                {
                    float width = current.Size.X / UiLayout.ScaleOf(current);
                    if (width > best)
                    {
                        best = width;
                    }
                }
                current = current.ParentWidget;
            }
            return best;
        }

        /// <summary>行内已占宽度（含各自 MarginLeft/Right，未缩放单位）。</summary>
        private static float RowUsedWidth(Widget row)
        {
            float used = 0f;
            float scale = UiLayout.ScaleOf(row);
            if (scale <= 0.01f)
            {
                scale = 1f;
            }
            for (int i = 0; i < row.ChildCount; i++)
            {
                Widget child = row.GetChild(i);
                if (child == null || child.IsHidden)
                {
                    continue;
                }
                used += child.Size.X / scale + child.MarginLeft + child.MarginRight;
            }
            return used;
        }

        private static void SetFixedWidth(Widget widget, float width)
        {
            widget.WidthSizePolicy = SizePolicy.Fixed;
            widget.SuggestedWidth = Math.Max(1f, width);
        }

        private static void Report(Action<string> warn, string message)
        {
            if (warn == null)
            {
                return;
            }
            try
            {
                warn(message);
            }
            catch
            {
                // 诊断通道自己抛异常就吞掉：按钮插不插得上都不该影响页面。
            }
        }
    }
}
