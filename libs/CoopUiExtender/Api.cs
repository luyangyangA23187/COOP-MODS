using System;
using System.Collections.Generic;

namespace CoopUiExtender
{
    public enum TextStyle
    {
        Body = 0,

        Label = 1,

        Value = 2,

        Hint = 3,

        SubHeader = 4
    }

    /// <summary>游戏侧名称必须集中在 UiTheme，业务代码不得直接写。</summary>
    public static class UiTheme
    {
        /// <summary>原版分区标题为金色 38 号字。</summary>
        public static string DividerHeaderBrush = "Encyclopedia.SubPage.Header.Text";

        public static string DividerArrowBrush = "SPOptions.GameKeysgroup.ExpandIndicator";

        public static string DividerLineBrush = "SPOptions.CollapserLine";

        public static string LabelBrush = "Encyclopedia.Stat.DefinitionText";

        /// <summary>原版「信息」数值列笔刷。</summary>
        public static string ValueBrush = "Encyclopedia.Stat.ValueText";

        public static string BodyBrush = "Encyclopedia.SubPage.Info.Text";

        public static string HintBrush = "Encyclopedia.SubPage.Info.Text";

        public static string SubHeaderBrush = "Encyclopedia.Stat.DefinitionText";

        public static bool LinesAreLeftAligned = true;


        /// <summary>原版 Encyclopedia.SubPage.Info.Text 字号为 20。</summary>
        public static float BaseFontSize = 20f;

        public static float LabelColumnShare = 0.55f;

        /// <summary>量不到面板宽度时（首次绘制前面板还没布局）假设的内容宽度。</summary>
        public static float FallbackContentWidth = 480f;

        // 必须反射创建，避免原版类型变化拖垮整个 DLL 加载。
        public static string DividerTypeName =
            "TaleWorlds.MountAndBlade.GauntletUI.Widgets.Encyclopedia.EncyclopediaDividerButtonWidget";

        public static string DividerTypeAssembly = "TaleWorlds.MountAndBlade.GauntletUI.Widgets";

        public static string DividerItemListProperty = "ItemListWidget";

        public static string DividerIndicatorProperty = "CollapseIndicator";
    }

    public struct Cell
    {
        public string Label;
        public string Value;
        public TextStyle LabelStyle;
        public TextStyle ValueStyle;

        public float Width;

        public Cell(string label, string value)
            : this(label, value, TextStyle.Label, TextStyle.Value)
        {
        }

        public Cell(string label, string value, TextStyle labelStyle, TextStyle valueStyle)
        {
            Label = label;
            Value = value;
            LabelStyle = labelStyle;
            ValueStyle = valueStyle;
            Width = 0f;
        }

        public static Cell KeyValue(string label, string value)
        {
            return new Cell(label, value, TextStyle.Label, TextStyle.Value);
        }

        public static Cell Plain(string text)
        {
            return new Cell(null, text, TextStyle.Value, TextStyle.Value);
        }

        public static Cell Plain(string text, TextStyle style)
        {
            return new Cell(null, text, style, style);
        }
    }

    public sealed class SectionPage
    {
        internal SectionPage()
        {
        }

        public object ViewModel { get; internal set; }

        public object Obj { get; internal set; }

        public string Key { get; internal set; }
    }

    internal sealed class ContentRow
    {
        public Cell[] Cells;

        public bool IsSpacer;

        public bool IsHeader;

        public float Height = -1f;
    }

    public sealed class SectionContext
    {
        private readonly List<ContentRow> _rows = new List<ContentRow>();

        public object PageObject { get; internal set; }

        public object ViewModel { get; internal set; }

        public string Key { get; internal set; }

        public int RowCount
        {
            get { return _rows.Count; }
        }

        internal List<ContentRow> Rows
        {
            get { return _rows; }
        }

        public void Row(params Cell[] cells)
        {
            if (cells == null || cells.Length == 0)
            {
                return;
            }
            _rows.Add(new ContentRow { Cells = cells });
        }

        public void KeyValue(string label, string value)
        {
            Row(Cell.KeyValue(label, value));
        }

        public void Line(string text)
        {
            if (text == null)
            {
                return;
            }
            Row(Cell.Plain(text));
        }

        public void Hint(string text)
        {
            if (text == null)
            {
                return;
            }
            Row(Cell.Plain(text, TextStyle.Hint));
        }

        public void Lines(IEnumerable<string> lines)
        {
            if (lines == null)
            {
                return;
            }
            foreach (string line in lines)
            {
                if (!string.IsNullOrEmpty(line))
                {
                    Line(line);
                }
            }
        }

        public void Spacer()
        {
            _rows.Add(new ContentRow { IsSpacer = true });
        }

        public void SubHeader(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            _rows.Add(new ContentRow
            {
                Cells = new[] { Cell.Plain(text, TextStyle.SubHeader) },
                IsHeader = true
            });
        }
    }

    public sealed class SectionSpec
    {
        public const string EncyclopediaHeroPage =
            "TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Pages.EncyclopediaHeroPageVM";

        public string Id;

        public string Title;

        public Action<SectionContext> Build;

        public string PageTypeName = EncyclopediaHeroPage;

        public AnchorSpec Anchor;

        public Func<SectionPage, string> Key;

        public Func<SectionPage, bool> CanShow;

        public Action<SectionPage> OnFallback;

        public int Order = 100;

        public bool Enabled = true;

        internal string SourceFile;
    }

    public sealed class ExtenderOptions
    {
        /// <summary>Harmony 实例 id，各模组用自己的，避免互相 UnpatchAll。</summary>
        public string HarmonyId = "CoopUiExtender";

        public Action<string> Info;
        public Action<string> Warn;
        public Action<string, Exception> Error;

        public bool Enabled = true;

        public int FirstProbeDelayMs = 1500;

        public int SecondProbeDelayMs = 2000;


        public string SectionsFile;

        public int WatchIntervalMs = 400;

        /// <summary>返回 null 时隐藏整行；JSON 只存 token，取值必须在 C#。</summary>
        public Func<SectionPage, string, string> ResolveValue;

        /// <summary>未接线的条件名必须按 false（不显示）。</summary>
        public Func<SectionPage, string, bool> ResolveCondition;
    }
}
