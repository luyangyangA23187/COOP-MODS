// 控件层：唯一直接 new Gauntlet 控件的地方。
// 游戏改了控件树结构 / 原版分区控件换名换属性，只改这里。
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.GauntletUI.Layout;

namespace CoopUiExtender
{
    /// <summary>
    /// 锚点：分区要插在哪个控件后面/前面。
    /// 四级退让，**按顺序尝试**，前一个找不到就用下一个：
    ///   1) <see cref="AfterWidgetIds"/>  —— 指定的原版控件之后（最精确，推荐）
    ///   2) <see cref="BeforeWidgetIds"/> —— 指定的原版控件之前（用于「夹在两个分区之间」）
    ///   3) <see cref="BrushPrefixes"/>   —— 按笔刷反查 RichTextWidget，插到它之后（原版换 Id 也不会失效）
    ///   4) <see cref="WidgetIds"/>       —— 按容器 Id 插到末尾（最后兜底）
    /// </summary>
    public sealed class AnchorSpec
    {
        /// <summary>插在这些控件之后（父容器里的下一个位置）。</summary>
        public string[] AfterWidgetIds;

        /// <summary>插在这些控件之前。</summary>
        public string[] BeforeWidgetIds;

        /// <summary>按笔刷名反查控件（RichTextWidget），插到它父容器里"它之后"。</summary>
        public string[] BrushPrefixes;

        /// <summary>按控件 Id 找容器，插到末尾。</summary>
        public string[] WidgetIds;

        /// <summary>百科人物页：人物简介之后（也就是「信息」分区之上）。</summary>
        public static AnchorSpec EncyclopediaAfterIntro()
        {
            return new AnchorSpec
            {
                BrushPrefixes = new[] { "Encyclopedia.SubPage.Info.Text" },
                WidgetIds = new[] { "RightSideList" }
            };
        }

        /// <summary>
        /// 百科人物页（默认）：夹在「信息」和「好友」之间。
        /// 控件树实测（2026-11-26 14:27 日志）：右侧栏 ListPanel 的兄弟顺序是
        ///   … InfoContainer（信息正文）→ AlliesDivider（好友标题）→ AlliesGridParent …
        /// </summary>
        public static AnchorSpec EncyclopediaBetweenInfoAndAllies()
        {
            return new AnchorSpec
            {
                AfterWidgetIds = new[] { "InfoContainer" },
                BeforeWidgetIds = new[] { "AlliesDivider" },
                BrushPrefixes = new[] { "Encyclopedia.SubPage.Info.Text" },
                WidgetIds = new[] { "RightSideList" }
            };
        }
    }

    internal static class SectionRenderer
    {
        /// <summary>本库建出来的控件 Id 前缀；用来识别"哪些控件是我们自己的"。</summary>
        private const string WidgetIdPrefix = "CoopUiExtender_";

        public static string LastError = string.Empty;

        private static Type _dividerType;
        private static ConstructorInfo _dividerCtor;
        private static readonly Dictionary<string, PropertyInfo> PropCache =
            new Dictionary<string, PropertyInfo>(StringComparer.Ordinal);

        // ---- 主题校验 ----

        /// <summary>
        /// 校验「原版可折叠分区控件」还在，并且我们需要的属性还在。
        /// 失败不设永久禁用（可能只是程序集还没加载），调用方下一帧会再试。
        /// </summary>
        public static bool ValidateTheme()
        {
            if (!EnsureDividerType())
            {
                return false;
            }
            PropertyInfo itemList = FindProp(_dividerType, UiTheme.DividerItemListProperty);
            if (itemList == null || !itemList.CanWrite)
            {
                LastError = "原版分区控件没有可写的 " + UiTheme.DividerItemListProperty
                    + "（" + UiTheme.DividerTypeName + "）";
                return false;
            }
            // 折叠箭头属性缺失只是少个图标，不致命（CreateDivider 里 TrySetProp 会静默跳过）。
            LastError = string.Empty;
            return true;
        }

        private static bool EnsureDividerType()
        {
            if (_dividerType != null)
            {
                return true;
            }
            Type type = FindType(UiTheme.DividerTypeName);
            if (type == null)
            {
                LastError = "找不到原版分区控件 " + UiTheme.DividerTypeName
                    + "（程序集 " + UiTheme.DividerTypeAssembly + " 可能还没加载）";
                return false;
            }
            ConstructorInfo ctor = type.GetConstructor(new[] { typeof(UIContext) });
            if (ctor == null)
            {
                LastError = UiTheme.DividerTypeName + " 没有 (UIContext) 构造器";
                return false;
            }
            _dividerType = type;
            _dividerCtor = ctor;
            return true;
        }

        private static Type FindType(string fullName)
        {
            if (string.IsNullOrEmpty(fullName))
            {
                return null;
            }
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                try
                {
                    Type type = assemblies[i].GetType(fullName, false);
                    if (type != null)
                    {
                        return type;
                    }
                }
                catch
                {
                    // 跳过读不了元数据的程序集。
                }
            }
            return null;
        }

        // ---- 锚点 ----

        /// <summary>找到插入父容器与下标。找不到返回 false（调用方放弃这个分区）。</summary>
        public static bool FindAnchor(Widget root, AnchorSpec anchor, out Widget parent,
            out int index, out string path)
        {
            parent = null;
            index = 0;
            path = string.Empty;
            if (root == null)
            {
                return false;
            }
            AnchorSpec spec = anchor ?? AnchorSpec.EncyclopediaBetweenInfoAndAllies();

            // 1) 精确控件锚点：插在某个原版控件之后 / 之前。
            if (TryAnchorByWidget(root, spec.AfterWidgetIds, true, out parent, out index, out path))
            {
                return true;
            }
            if (TryAnchorByWidget(root, spec.BeforeWidgetIds, false, out parent, out index, out path))
            {
                return true;
            }

            // 2) 按笔刷反查（原版换 Id 时仍可用）。
            if (spec.BrushPrefixes != null)
            {
                for (int i = 0; i < spec.BrushPrefixes.Length; i++)
                {
                    string prefix = spec.BrushPrefixes[i];
                    if (string.IsNullOrEmpty(prefix))
                    {
                        continue;
                    }
                    RichTextWidget info = FindRichTextByBrush(root, prefix);
                    if (info == null || info.ParentWidget == null)
                    {
                        continue;
                    }
                    parent = info.ParentWidget;
                    index = info.GetSiblingIndex() + 1;
                    path = "笔刷 " + prefix + " 之后";
                    return true;
                }
            }

            // 3) 按容器 Id 插到末尾。
            if (spec.WidgetIds != null)
            {
                for (int i = 0; i < spec.WidgetIds.Length; i++)
                {
                    string id = spec.WidgetIds[i];
                    if (string.IsNullOrEmpty(id))
                    {
                        continue;
                    }
                    Widget node = root.FindChild(id, true);
                    if (node == null)
                    {
                        continue;
                    }
                    parent = node;
                    index = node.ChildCount;
                    path = "容器 " + id + " 末尾";
                    return true;
                }
            }

            return false;
        }

        /// <summary>按控件 Id 定位：after=true 插在它后面，false 插在它前面。</summary>
        private static bool TryAnchorByWidget(Widget root, string[] ids, bool after,
            out Widget parent, out int index, out string path)
        {
            parent = null;
            index = 0;
            path = string.Empty;
            if (ids == null || ids.Length == 0)
            {
                return false;
            }
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                if (string.IsNullOrEmpty(id))
                {
                    continue;
                }
                Widget node = root.FindChild(id, true);
                if (node == null || node.ParentWidget == null)
                {
                    continue;
                }
                parent = node.ParentWidget;
                index = node.GetSiblingIndex() + (after ? 1 : 0);
                path = "控件 " + id + (after ? " 之后" : " 之前");
                return true;
            }
            return false;
        }

        private static RichTextWidget FindRichTextByBrush(Widget root, string brushPrefix)
        {
            return root.GetFirstInChildrenRecursive(widget =>
            {
                RichTextWidget richText = widget as RichTextWidget;
                if (richText == null)
                {
                    return false;
                }
                Brush brush = richText.ReadOnlyBrush;
                return brush != null && brush.Name != null
                    && brush.Name.StartsWith(brushPrefix, StringComparison.Ordinal);
            }) as RichTextWidget;
        }

        // ---- 建分区 ----

        /// <summary>建「折叠头 + 列表」两个控件并插进控件树。</summary>
        public static bool Attach(LiveSection live, Widget parent, int index)
        {
            if (live == null || parent == null || !EnsureDividerType())
            {
                return false;
            }

            // 同一容器里已经有本库的分区时往后排，否则 Order 大的会插到 Order 小的前面
            // （锚点都是"人物简介之后"，index 一样）。
            index = AdvancePastOwn(parent, index);

            UIContext context = parent.Context;
            if (context == null)
            {
                LastError = "控件树的 UIContext 为空";
                return false;
            }

            try
            {
                // 建控件时的尺寸只跟字号有关（与面板宽度无关），所以这里用面板实测宽度或兜底值都一样；
                // 真正按面板宽度分配列宽发生在 Fill() 里。
                UiLayout layout = UiLayout.Create(context, ResolveBrush(context, TextStyle.Body),
                    UiLayout.AvailableWidth(parent));

                Widget divider = CreateDivider(context, live.Spec, layout);
                if (divider == null)
                {
                    return false;
                }
                Widget list = CreateList(context, live.Spec, layout);

                parent.AddChildAtIndex(divider, index);
                parent.AddChildAtIndex(list, index + 1);

                // 折叠头要知道自己折叠谁；拿不到这个属性就是原版改了形状，直接失败。
                if (!TrySetProp(divider, UiTheme.DividerItemListProperty, list))
                {
                    lastErrorOnAttach = "分区控件设置 " + UiTheme.DividerItemListProperty + " 失败";
                    LastError = lastErrorOnAttach;
                    divider.ParentWidget = null;
                    list.ParentWidget = null;
                    return false;
                }

                live.Divider = divider;
                live.List = list;
                live.Attached = true;
                return true;
            }
            catch (Exception e)
            {
                LastError = "建分区控件失败：" + e.GetType().Name + ": " + e.Message;
                return false;
            }
        }

        /// <summary>从 index 起连续跳过本库自己插的控件，返回第一个"别人"的位置。</summary>
        private static int AdvancePastOwn(Widget parent, int index)
        {
            if (index < 0)
            {
                index = 0;
            }
            if (index > parent.ChildCount)
            {
                index = parent.ChildCount;
            }
            int result = index;
            int count = parent.ChildCount;
            for (int i = index; i < count; i++)
            {
                Widget child = parent.GetChild(i);
                if (child == null || string.IsNullOrEmpty(child.Id)
                    || !child.Id.StartsWith(WidgetIdPrefix, StringComparison.Ordinal))
                {
                    break;
                }
                result = i + 1;
            }
            return result;
        }

        private static string lastErrorOnAttach;

        private static Widget CreateDivider(UIContext context, SectionSpec spec, UiLayout layout)
        {
            Widget divider = (Widget)_dividerCtor.Invoke(new object[] { context });
            divider.Id = WidgetIdPrefix + SafeIdPart(spec.Id) + "_Divider";
            divider.WidthSizePolicy = SizePolicy.StretchToParent;
            divider.HeightSizePolicy = SizePolicy.CoverChildren;
            divider.MarginTop = layout.DividerGap;

            // 这几条是"能点、有手感"的关键；属性万一被改名就静默降级（分区仍显示，只是点不动）。
            TrySetProp(divider, "UpdateChildrenStates", true);
            TrySetProp(divider, "DoNotPassEventsToChildren", true);
            TrySetProp(divider, "ExtendCursorAreaLeft", layout.CursorExtendX);
            TrySetProp(divider, "ExtendCursorAreaRight", layout.CursorExtendX);
            TrySetProp(divider, "ExtendCursorAreaTop", layout.CursorExtendY);
            TrySetProp(divider, "ExtendCursorAreaBottom", layout.CursorExtendY);

            ListPanel row = new ListPanel(context)
            {
                WidthSizePolicy = SizePolicy.StretchToParent,
                HeightSizePolicy = SizePolicy.CoverChildren,
                UpdateChildrenStates = true
            };

            Brush arrowBrush = context.GetBrush(UiTheme.DividerArrowBrush);
            if (arrowBrush != null)
            {
                BrushWidget arrow = new BrushWidget(context)
                {
                    WidthSizePolicy = SizePolicy.Fixed,
                    HeightSizePolicy = SizePolicy.Fixed,
                    SuggestedWidth = layout.ArrowSize,
                    SuggestedHeight = layout.ArrowSize,
                    VerticalAlignment = VerticalAlignment.Center,
                    PositionYOffset = layout.ArrowOffsetY,
                    Brush = arrowBrush
                };
                row.AddChild(arrow);
                TrySetProp(divider, UiTheme.DividerIndicatorProperty, arrow);
            }

            TextWidget header = new TextWidget(context)
            {
                WidthSizePolicy = SizePolicy.CoverChildren,
                HeightSizePolicy = SizePolicy.CoverChildren,
                Brush = context.GetBrush(UiTheme.DividerHeaderBrush),
                Text = spec.Title,
                MarginLeft = layout.HeaderIndent
            };
            row.AddChild(header);

            Brush lineBrush = context.GetBrush(UiTheme.DividerLineBrush);
            if (lineBrush != null)
            {
                ImageWidget line = new ImageWidget(context)
                {
                    WidthSizePolicy = SizePolicy.StretchToParent,
                    HeightSizePolicy = SizePolicy.Fixed,
                    SuggestedHeight = layout.LineThickness,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    // 横线左端 = 内容左边缘：列表里的所有行（键值对 / 文字 / 小标题）也从这里起。
                    MarginLeft = layout.ContentInset,
                    Brush = lineBrush
                };
                row.AddChild(line);
            }

            divider.AddChild(row);
            return divider;
        }

        private static Widget CreateList(UIContext context, SectionSpec spec, UiLayout layout)
        {
            // 内容整体缩进一次（ContentInset），行内控件不再各自缩进 —— 这样键值对与文字行的左边缘天然一致。
            ListPanel list = new ListPanel(context)
            {
                Id = WidgetIdPrefix + SafeIdPart(spec.Id) + "_List",
                WidthSizePolicy = SizePolicy.StretchToParent,
                HeightSizePolicy = SizePolicy.CoverChildren,
                DoNotAcceptEvents = true,
                MarginLeft = layout.ContentInset,
                MarginRight = layout.RightInset,
                MarginTop = layout.ListTopGap
            };
            list.StackLayout.LayoutMethod = LayoutMethod.VerticalTopToBottom;
            return list;
        }

        // ---- 填内容 ----

        /// <summary>清空并重画列表内容。业务只在 <see cref="SectionSpec.Build"/> 里描述行。</summary>
        public static void Fill(LiveSection live)
        {
            SectionSpec spec = live.Spec;
            SectionContext context = new SectionContext
            {
                PageObject = live.PageObject,
                ViewModel = live.Page,
                Key = live.Key ?? string.Empty
            };
            spec.Build(context);

            live.Context = context;

            ListPanel list = live.List as ListPanel;
            if (list == null)
            {
                return;
            }
            ClearChildren(list);

            UIContext ui = list.Context;
            List<ContentRow> rows = context.Rows;

            // 度量：可用宽度取面板实测宽度（面板还没布局时先按兜底宽度画，Tick 里会按实测重画一次），
            // 标签列宽取「本节最长的标签」实测 —— 所有键值行共用这一列，于是长短标签的值列起点一致。
            UiLayout layout = UiLayout.Create(ui, ResolveBrush(ui, TextStyle.Body),
                UiLayout.AvailableWidth(list));
            layout.LabelColumn = MeasureLabelColumn(ui, layout, rows);
            live.Layout = layout;
            live.FilledWidth = layout.Available;

            for (int i = 0; i < rows.Count; i++)
            {
                ContentRow row = rows[i];
                if (row == null)
                {
                    continue;
                }
                if (row.IsSpacer)
                {
                    list.AddChild(new ListPanel(ui)
                    {
                        WidthSizePolicy = SizePolicy.StretchToParent,
                        HeightSizePolicy = SizePolicy.Fixed,
                        SuggestedHeight = row.Height > 0f ? row.Height : layout.SpacerHeight,
                        DoNotAcceptEvents = true
                    });
                    continue;
                }

                Cell[] cells = row.Cells;
                if (cells == null || cells.Length == 0)
                {
                    continue;
                }

                // 小标题：一行文字，上方多留一点空，和上一组内容分开。
                if (row.IsHeader)
                {
                    RichTextWidget header = NewLine(
                        ui,
                        ResolveBrush(ui, cells[0].ValueStyle),
                        cells[0].Value,
                        layout);
                    header.MarginTop = layout.SubHeaderGap;
                    list.AddChild(header);
                    continue;
                }

                // 单格且无标签 → 整行文本（事件流这种）；否则是一行多列（数值表这种）。
                if (cells.Length == 1 && string.IsNullOrEmpty(cells[0].Label))
                {
                    list.AddChild(NewLine(
                        ui,
                        ResolveBrush(ui, cells[0].ValueStyle),
                        cells[0].Value,
                        layout));
                    continue;
                }

                // 一行多列 = 等宽列（和原版数值表一样），列内再分「标签列 + 值列」。
                // 以前是写死 300 / 720 的定宽盒，面板一窄必然裁切；现在按可用宽度摊。
                ListPanel rowPanel = NewRowPanel(ui, list, layout);
                float cellWidth = layout.Available / cells.Length;
                float labelWidth = layout.LabelColumnFor(cells.Length);
                for (int c = 0; c < cells.Length; c++)
                {
                    AddCell(rowPanel, ui, cells[c], cellWidth, labelWidth);
                }
            }
        }

        private static ListPanel NewRowPanel(UIContext ui, ListPanel parent, UiLayout layout)
        {
            ListPanel row = new ListPanel(ui)
            {
                WidthSizePolicy = SizePolicy.StretchToParent,
                HeightSizePolicy = SizePolicy.CoverChildren,
                DoNotAcceptEvents = true,
                MarginTop = layout.RowGap
            };
            row.StackLayout.LayoutMethod = LayoutMethod.HorizontalLeftToRight;
            parent.AddChild(row);
            return row;
        }

        /// <summary>
        /// 本节最长标签占多宽（单位）。只量一遍，之后所有键值行共用同一标签列 ——
        /// 这就是「不同长度的标签对齐」的来源（旧版每格各自定宽 300，标签和值挤在一个盒里）。
        /// </summary>
        private static float MeasureLabelColumn(UIContext ui, UiLayout layout, List<ContentRow> rows)
        {
            float widest = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                Cell[] cells = rows[i] == null ? null : rows[i].Cells;
                if (cells == null)
                {
                    continue;
                }
                for (int c = 0; c < cells.Length; c++)
                {
                    string label = cells[c].Label;
                    if (string.IsNullOrEmpty(label) || cells[c].Width > 0f)
                    {
                        continue;
                    }
                    float width = layout.TextWidth(
                        ResolveBrush(ui, cells[c].LabelStyle), label + "：");
                    if (width > widest)
                    {
                        widest = width;
                    }
                }
            }
            return widest;
        }

        /// <summary>
        /// 一格 = 「标签列 + 值列」两个独立控件（旧版把两者挤进一个定宽盒，标签长短不同就参差不齐）。
        /// 标签列宽全场统一，值列吃掉剩下的宽度；两个控件都是 Fixed 宽 + CoverChildren 高，超长自动换行。
        /// 业务显式给了 <see cref="Cell.Width"/> 时退回旧行为（定宽盒内联），保持兼容。
        /// </summary>
        private static void AddCell(ListPanel row, UIContext ui, Cell cell, float cellWidth, float labelWidth)
        {
            if (cell.Width > 0f)
            {
                AddFixedBox(row, ui, cell, cell.Width);
                return;
            }

            string label = cell.Label;
            if (string.IsNullOrEmpty(label))
            {
                RichTextWidget only = NewText(ui, ResolveBrush(ui, cell.ValueStyle), cell.Value ?? string.Empty);
                SetFixedWidth(only, cellWidth);
                row.AddChild(only);
                return;
            }

            // 标签最多占一格的 60%：极窄面板下宁可标签换行，也不能把值列挤没。
            float labelW = labelWidth > 0f ? labelWidth : cellWidth * 0.45f;
            labelW = Math.Min(labelW, cellWidth * 0.6f);
            RichTextWidget labelText = NewText(ui, ResolveBrush(ui, cell.LabelStyle), label + "：");
            SetFixedWidth(labelText, labelW);
            row.AddChild(labelText);

            RichTextWidget valueText = NewText(ui, ResolveBrush(ui, cell.ValueStyle), cell.Value ?? string.Empty);
            SetFixedWidth(valueText, Math.Max(cellWidth - labelW, 1f));
            row.AddChild(valueText);
        }

        /// <summary>业务显式指定宽度时的旧路径：一个定宽盒，label 与 value 内联。</summary>
        private static void AddFixedBox(ListPanel row, UIContext ui, Cell cell, float width)
        {
            ListPanel box = new ListPanel(ui)
            {
                WidthSizePolicy = SizePolicy.Fixed,
                SuggestedWidth = width,
                HeightSizePolicy = SizePolicy.CoverChildren,
                DoNotAcceptEvents = true
            };
            box.StackLayout.LayoutMethod = LayoutMethod.HorizontalLeftToRight;
            row.AddChild(box);

            if (!string.IsNullOrEmpty(cell.Label))
            {
                box.AddChild(NewText(ui, ResolveBrush(ui, cell.LabelStyle), cell.Label + "： "));
            }
            box.AddChild(NewText(ui, ResolveBrush(ui, cell.ValueStyle), cell.Value ?? string.Empty));
        }

        private static void SetFixedWidth(Widget widget, float width)
        {
            if (widget == null)
            {
                return;
            }
            widget.WidthSizePolicy = SizePolicy.Fixed;
            widget.SuggestedWidth = Math.Max(1f, width);
        }

        private static RichTextWidget NewLine(UIContext ui, Brush brush, string text, UiLayout layout)
        {
            return new RichTextWidget(ui)
            {
                WidthSizePolicy = SizePolicy.StretchToParent,
                HeightSizePolicy = SizePolicy.CoverChildren,
                DoNotAcceptEvents = true,
                ClipContents = false,
                Text = text ?? string.Empty,
                Brush = AsLeftAligned(brush),
                // 不再设 MarginLeft / MarginRight：列表容器已整体缩进 ContentInset，
                // 行内再缩进就是「文字行与键值行左边缘差 15」的根因。
                MarginTop = layout.LineGap
            };
        }

        /// <summary>
        /// 整行文字用的左对齐笔刷副本。原版笔刷（DefinitionText / ValueText）在 XML 里是居中的，
        /// 直接拿来画 `StretchToParent` 的整行就会「整行居中」。这里克隆一份改左对齐，
        /// **不动共享笔刷**；克隆失败就退回原笔刷（宁可居中，不能崩）。
        /// </summary>
        private static Brush AsLeftAligned(Brush brush)
        {
            if (brush == null || !UiTheme.LinesAreLeftAligned)
            {
                return brush;
            }

            Brush left;
            if (LeftAlignedBrushes.TryGetValue(brush, out left) && left != null)
            {
                return left;
            }

            try
            {
                left = brush.Clone();
                // 故意走反射：TextHorizontalAlignment 这个枚举定义在 TaleWorlds.TwoDimension 里，
                // 而本共享库刻意不引用游戏程序集（见 README「刻意不引用」一节）。
                PropertyInfo alignment = brush.GetType().GetProperty("TextHorizontalAlignment",
                    BindingFlags.Public | BindingFlags.Instance);
                if (alignment == null || !alignment.CanWrite)
                {
                    CoopUiExtender.Warn("笔刷没有可写的 TextHorizontalAlignment，整行文字沿用笔刷原本的对齐");
                    LeftAlignedBrushes[brush] = brush;
                    return brush;
                }
                alignment.SetValue(left, Enum.Parse(alignment.PropertyType, "Left"), null);
                LeftAlignedBrushes[brush] = left;
                return left;
            }
            catch (Exception e)
            {
                CoopUiExtender.Warn("左对齐笔刷克隆失败，退回原笔刷（整行会居中）："
                    + e.GetType().Name + ": " + e.Message);
                LeftAlignedBrushes[brush] = brush;
                return brush;
            }
        }

        private static readonly Dictionary<Brush, Brush> LeftAlignedBrushes =
            new Dictionary<Brush, Brush>();

        private static RichTextWidget NewText(UIContext ui, Brush brush, string text)
        {
            return new RichTextWidget(ui)
            {
                WidthSizePolicy = SizePolicy.CoverChildren,
                HeightSizePolicy = SizePolicy.CoverChildren,
                DoNotAcceptEvents = true,
                ClipContents = false,
                Text = text ?? string.Empty,
                Brush = brush
            };
        }

        private static void ClearChildren(ListPanel list)
        {
            for (int i = list.ChildCount - 1; i >= 0; i--)
            {
                Widget child = list.GetChild(i);
                if (child != null)
                {
                    child.ParentWidget = null;
                }
            }
        }

        private static Brush ResolveBrush(UIContext ui, TextStyle style)
        {
            string name;
            switch (style)
            {
                case TextStyle.Label:
                    name = UiTheme.LabelBrush;
                    break;
                case TextStyle.Value:
                    name = UiTheme.ValueBrush;
                    break;
                case TextStyle.Hint:
                    name = UiTheme.HintBrush;
                    break;
                case TextStyle.SubHeader:
                    name = UiTheme.SubHeaderBrush;
                    break;
                default:
                    name = UiTheme.BodyBrush;
                    break;
            }

            Brush brush = string.IsNullOrEmpty(name) ? null : ui.GetBrush(name);
            if (brush == null && !string.IsNullOrEmpty(UiTheme.BodyBrush)
                && !string.Equals(name, UiTheme.BodyBrush, StringComparison.Ordinal))
            {
                brush = ui.GetBrush(UiTheme.BodyBrush);
            }
            return brush ?? ui.DefaultBrush;
        }

        // ---- 测量 ----

        public static void Measure(LiveSection live, out bool attached, out bool visible,
            out float dividerHeight, out float listHeight)
        {
            attached = live != null && live.Divider != null && live.Divider.ParentWidget != null
                && live.List != null && live.List.ParentWidget != null;
            visible = attached && live.Divider.IsVisible && !live.Divider.IsHidden;
            dividerHeight = live.Divider == null ? 0f : live.Divider.Size.Y;
            listHeight = live.List == null ? 0f : live.List.Size.Y;
        }

        /// <summary>探针通过时把上下文打出来：祖先可见性、兄弟控件（对不上时不用瞎猜）。</summary>
        public static string Describe(LiveSection live)
        {
            Widget parent = live.Divider == null ? null : live.Divider.ParentWidget;
            StringBuilder text = new StringBuilder();
            try
            {
                for (Widget w = parent; w != null; w = w.ParentWidget)
                {
                    text.Append("\n  ← ").Append(w.GetType().Name)
                        .Append('<').Append(SafeId(w)).Append("> ")
                        .Append(SizeOf(w))
                        .Append(" vis=").Append(w.IsVisible)
                        .Append(" hidden=").Append(w.IsHidden);
                    if (text.Length > 900)
                    {
                        text.Append("\n  …");
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                text.Append("\n  (祖先链读取失败 ").Append(e.GetType().Name).Append(")");
            }

            try
            {
                if (parent != null)
                {
                    text.Append("\n  兄弟：");
                    int count = parent.ChildCount;
                    for (int i = 0; i < count && i < 16; i++)
                    {
                        Widget child = parent.GetChild(i);
                        if (child == null)
                        {
                            continue;
                        }
                        text.Append("\n  [").Append(i).Append("] ")
                            .Append(child.GetType().Name)
                            .Append('<').Append(SafeId(child)).Append("> ")
                            .Append(SizeOf(child))
                            .Append(" vis=").Append(child.IsVisible);
                    }
                }
            }
            catch (Exception e)
            {
                text.Append("\n  (兄弟读取失败 ").Append(e.GetType().Name).Append(")");
            }

            return text.ToString();
        }

        // ---- 反射小工具（对属性改名/挪窝容错） ----

        private static PropertyInfo FindProp(Type type, string name)
        {
            if (type == null || string.IsNullOrEmpty(name))
            {
                return null;
            }
            string cacheKey = type.FullName + "." + name;
            PropertyInfo cached;
            if (PropCache.TryGetValue(cacheKey, out cached))
            {
                return cached;
            }
            PropertyInfo property = null;
            try
            {
                property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
            }
            catch
            {
                property = null;
            }
            PropCache[cacheKey] = property;
            return property;
        }

        /// <summary>尽量设，设不上返回 false（调用方决定是致命还是降级）。</summary>
        private static bool TrySetProp(object target, string name, object value)
        {
            if (target == null || string.IsNullOrEmpty(name))
            {
                return false;
            }
            try
            {
                PropertyInfo property = FindProp(target.GetType(), name);
                if (property == null || !property.CanWrite)
                {
                    return false;
                }
                if (value != null && !property.PropertyType.IsInstanceOfType(value))
                {
                    return false;
                }
                property.SetValue(target, value, null);
                return true;
            }
            catch
            {
                return false;
            }
        }

        internal static string SafeId(Widget widget)
        {
            if (widget == null)
            {
                return "<null>";
            }
            try
            {
                return string.IsNullOrEmpty(widget.Id) ? "<no-id>" : widget.Id;
            }
            catch
            {
                return "<err>";
            }
        }

        private static string SizeOf(Widget widget)
        {
            try
            {
                return F(widget.Size.X) + "x" + F(widget.Size.Y);
            }
            catch
            {
                return "?x?";
            }
        }

        private static string SafeIdPart(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return "Section";
            }
            StringBuilder text = new StringBuilder(id.Length);
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                text.Append(char.IsLetterOrDigit(c) ? c : '_');
            }
            return text.ToString();
        }

        internal static string F(float value)
        {
            return value.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
