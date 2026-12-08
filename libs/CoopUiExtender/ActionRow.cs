using System;
using System.Collections.Generic;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.GauntletUI.Layout;

namespace CoopUiExtender
{
    /// <summary>默认值对应原版家族页右侧按钮条样式。</summary>
    public sealed class ActionRowSpec
    {
        public string Id;

        public string Text;

        public string[] RowWidgetIds;

        public string[] AnchorWidgetIds;

        public string TextBrush = "Clan.RightPanel.SubName.Text";

        public string ButtonBrush;

        public float MinWidth;

        public float Height;

        public float PaddingHorizontal = 10f;

        public float MarginLeft = 10f;

        public float RowMarginTop;
    }

    public static class UiActionRow
    {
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

        /// <summary>行是 CoverChildren，面板宽必须沿祖先链取最宽容器（未缩放单位）。</summary>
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
