// 公共 UI 扩展层（源码级共享库，编进各模组，不单独出模块）。
//
// 目标：业务方只描述「往哪个页面的哪个锚点、加一个什么标题的分区、里面有哪些行」，
// 完全不接触 Gauntlet 控件类型、不接触 ViewModel 类型、不写 Harmony。
// 游戏 / Coop 更新导致 UI 内部变化时，改动只落在本库（首选 UiTheme 的表，其次 CoopUiExtender 的钩子）。
using System;
using System.Collections.Generic;

namespace CoopUiExtender
{
    /// <summary>行内文字的语义样式。具体用哪支笔刷由 <see cref="UiTheme"/> 决定。</summary>
    public enum TextStyle
    {
        /// <summary>正文（人物简介那种）。</summary>
        Body = 0,

        /// <summary>字段名（「攻：」）。</summary>
        Label = 1,

        /// <summary>字段值（「0.30」）。</summary>
        Value = 2,

        /// <summary>弱化的说明文字（占位、空态）。</summary>
        Hint = 3,

        /// <summary>分区内的小标题（比正文重、比分区标题轻），用于把行分成几组。</summary>
        SubHeader = 4
    }

    /// <summary>
    /// 主题表：**所有"游戏侧的名字"都集中在这里**。
    ///
    /// 游戏更新最可能变的就是这些东西（笔刷改名、层级调整、控件类型挪程序集）。
    /// 只要它们集中在一处，升级时改这里就行，业务代码一行不动。
    /// 想换风格（比如把正文换成历史条目笔刷）也只改这里。
    /// </summary>
    public static class UiTheme
    {
        // ---- 笔刷名 ----
        /// <summary>分区标题（原版金色 38 号字）。</summary>
        public static string DividerHeaderBrush = "Encyclopedia.SubPage.Header.Text";

        /// <summary>折叠箭头。</summary>
        public static string DividerArrowBrush = "SPOptions.GameKeysgroup.ExpandIndicator";

        /// <summary>标题右侧那条横线。</summary>
        public static string DividerLineBrush = "SPOptions.CollapserLine";

        /// <summary>字段名。</summary>
        public static string LabelBrush = "Encyclopedia.Stat.DefinitionText";

        /// <summary>字段值 / 列表行（原版「信息」数值列）。</summary>
        public static string ValueBrush = "Encyclopedia.Stat.ValueText";

        /// <summary>正文。</summary>
        public static string BodyBrush = "Encyclopedia.SubPage.Info.Text";

        /// <summary>弱化文字。</summary>
        public static string HintBrush = "Encyclopedia.SubPage.Info.Text";

        /// <summary>分区内小标题（默认复用字段名那支笔刷；想更重就换成别的）。</summary>
        public static string SubHeaderBrush = "Encyclopedia.Stat.DefinitionText";

        /// <summary>
        /// 整行文字（小标题 / 行 / 占位）是否强制左对齐。
        ///
        /// **为什么需要这个开关（2026-11-26 实测）**：原版这几支笔刷在自己的 XML 里是
        /// `TextHorizontalAlignment="Center"` —— `Encyclopedia.Stat.DefinitionText` 和
        /// `Encyclopedia.Stat.ValueText` 都是，因为原版拿它们画**定宽的数值列**，居中才对。
        /// 但我们把它们用在 `StretchToParent` 的整行文字上，结果整行被居中，看起来像是「缩进到第二列」。
        /// 开这个开关后，中间层给整行文字用一支 `Brush.Clone()` + `TextHorizontalAlignment=Left`
        /// 的**副本**（不修改共享笔刷，原版界面不受影响）。
        /// </summary>
        public static bool LinesAreLeftAligned = true;

        // ---- 布局基准（2026-11-29 起；旧的像素魔法数已废弃） ----
        // 中间层不再写死「300 宽」「左缩进 15」这类值：所有间距 / 尺寸都是**基准字号的倍数**
        // （见 Layout.cs 的 UiMetrics 比例表），可用宽度取面板实测宽度，列宽按最长标签实测。
        // 于是「键值对的标签对齐」「窄面板不裁切」「文字行与 cell 盒左边缘一致」三件事同时成立。

        /// <summary>布局基准字号。默认 20 = 原版 <c>Encyclopedia.SubPage.Info.Text</c> 的字号。</summary>
        public static float BaseFontSize = 20f;

        /// <summary>标签列最多占内容宽度的比例（一行一个键值对时；多列时按列数摊分）。</summary>
        public static float LabelColumnShare = 0.55f;

        /// <summary>量不到面板宽度时（首次绘制前面板还没布局）假设的内容宽度。</summary>
        public static float FallbackContentWidth = 480f;

        // ---- 原版「可折叠分区」控件 ----
        // 反射创建：类型改了只改这两行，不会把整个 DLL 的加载拖垮。
        public static string DividerTypeName =
            "TaleWorlds.MountAndBlade.GauntletUI.Widgets.Encyclopedia.EncyclopediaDividerButtonWidget";

        public static string DividerTypeAssembly = "TaleWorlds.MountAndBlade.GauntletUI.Widgets";

        /// <summary>分区控件上"被折叠的列表"属性名。</summary>
        public static string DividerItemListProperty = "ItemListWidget";

        /// <summary>分区控件上"折叠箭头"属性名（可选，缺失只是没有箭头）。</summary>
        public static string DividerIndicatorProperty = "CollapseIndicator";
    }

    /// <summary>
    /// 行里的一个单元格。两种形态：
    ///   - 有 Label：「攻： 0.30」（Label 用 <see cref="TextStyle.Label"/>，Value 用 Value）
    ///   - 无 Label：整段文字（只用 Value 那支笔刷）
    /// </summary>
    public struct Cell
    {
        public string Label;
        public string Value;
        public TextStyle LabelStyle;
        public TextStyle ValueStyle;

        /// <summary>
        /// 0 = **自动**（推荐）：由 <see cref="UiLayout"/> 按面板可用宽度与最长标签分配列宽。
        /// &gt;0 = 业务显式指定的定宽盒（盒内 label 与 value 内联，不参与列对齐）。
        /// </summary>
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

        /// <summary>「名称： 值」。宽度自动：所有键值行共用同一标签列，标签右端对齐。</summary>
        public static Cell KeyValue(string label, string value)
        {
            return new Cell(label, value, TextStyle.Label, TextStyle.Value);
        }

        /// <summary>纯文字一行。</summary>
        public static Cell Plain(string text)
        {
            return new Cell(null, text, TextStyle.Value, TextStyle.Value);
        }

        /// <summary>指定样式的纯文字一行。</summary>
        public static Cell Plain(string text, TextStyle style)
        {
            return new Cell(null, text, style, style);
        }
    }

    /// <summary>
    /// 页面上下文：给业务回调（Key / CanShow / OnFallback）用的只读快照。
    /// 业务不直接碰 ViewModel 类型，需要时自己 cast <see cref="ViewModel"/>。
    /// </summary>
    public sealed class SectionPage
    {
        internal SectionPage()
        {
        }

        /// <summary>页面 ViewModel 对象。</summary>
        public object ViewModel { get; internal set; }

        /// <summary>页面的业务对象（VM.Obj，百科人物页就是 Hero）。</summary>
        public object Obj { get; internal set; }

        /// <summary>业务自定义键。</summary>
        public string Key { get; internal set; }
    }

    /// <summary>
    /// 内容行：一个单元格或多个单元格（多格就是一行多列）。
    /// 只描述"要显示什么"，不涉及控件。
    /// </summary>
    internal sealed class ContentRow
    {
        public Cell[] Cells;

        /// <summary>true 表示这是一个空行（高度：Height &gt; 0 用它，否则用 <see cref="UiLayout.SpacerHeight"/>）。</summary>
        public bool IsSpacer;

        /// <summary>true 表示这是一行小标题（上方多留空、用 <see cref="TextStyle.SubHeader"/>）。</summary>
        public bool IsHeader;

        /// <summary>空行的显式高度；&lt;= 0 表示用 <see cref="UiLayout.SpacerHeight"/>（业务一般不设）。</summary>
        public float Height = -1f;
    }

    /// <summary>
    /// 业务方拿到的"画布"：往里面加行即可。
    /// 中间层负责把这些行翻译成原版样式的控件，并在数据变化时可重复调用 <see cref="SectionSpec.Build"/> 重画。
    /// </summary>
    public sealed class SectionContext
    {
        private readonly List<ContentRow> _rows = new List<ContentRow>();

        /// <summary>当前页面的业务对象（百科人物页就是 <c>Hero</c>）。业务自己 cast。</summary>
        public object PageObject { get; internal set; }

        /// <summary>当前页面 ViewModel（需要原版 VM 专有信息时用，业务自己 cast）。</summary>
        public object ViewModel { get; internal set; }

        /// <summary>业务自定义的键（如 Hero.StringId），用于日志和定向刷新。</summary>
        public string Key { get; internal set; }

        public int RowCount
        {
            get { return _rows.Count; }
        }

        internal List<ContentRow> Rows
        {
            get { return _rows; }
        }

        /// <summary>一行多列。</summary>
        public void Row(params Cell[] cells)
        {
            if (cells == null || cells.Length == 0)
            {
                return;
            }
            _rows.Add(new ContentRow { Cells = cells });
        }

        /// <summary>「名称： 值」整行。</summary>
        public void KeyValue(string label, string value)
        {
            Row(Cell.KeyValue(label, value));
        }

        /// <summary>纯文字一行（默认用数值笔刷，也就是正文强调色）。</summary>
        public void Line(string text)
        {
            if (text == null)
            {
                return;
            }
            Row(Cell.Plain(text));
        }

        /// <summary>弱化文字一行（占位、空态）。</summary>
        public void Hint(string text)
        {
            if (text == null)
            {
                return;
            }
            Row(Cell.Plain(text, TextStyle.Hint));
        }

        /// <summary>批量文字行，空串会被跳过。</summary>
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

        /// <summary>空一行（视觉分组）。高度由布局决定（<see cref="UiLayout.SpacerHeight"/>）。</summary>
        public void Spacer()
        {
            _rows.Add(new ContentRow { IsSpacer = true });
        }

        /// <summary>一组内容的小标题（比正文重、比分区标题轻），上方自带留空。</summary>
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

    /// <summary>
    /// 一个附加分区的声明。业务方 new 一个填好字段交给 <see cref="CoopUiExtender.Add"/> 即可。
    ///
    /// 例子（百科人物页加「人格倾向」）：
    /// <code>
    /// CoopUiExtender.Add(new SectionSpec {
    ///     Id = "traits",
    ///     Title = "人格倾向",
    ///     Key = page => (page.Obj as Hero)?.StringId,
    ///     Build = ctx => {
    ///         Hero hero = ctx.PageObject as Hero;
    ///         ctx.KeyValue("性情", ...);
    ///         ctx.Row(new Cell("攻", "0.30"), new Cell("守", "-0.10"));
    ///     }
    /// });
    /// </code>
    /// </summary>
    public sealed class SectionSpec
    {
        /// <summary>百科人物页的 ViewModel 全名（默认值）。换页面就换这里。</summary>
        public const string EncyclopediaHeroPage =
            "TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Pages.EncyclopediaHeroPageVM";

        /// <summary>唯一标识，日志与定向刷新用。必填。</summary>
        public string Id;

        /// <summary>分区标题（金色可折叠那一行）。必填。</summary>
        public string Title;

        /// <summary>往 <see cref="SectionContext"/> 里加行。必填。</summary>
        public Action<SectionContext> Build;

        /// <summary>页面 ViewModel 类型全名，默认百科人物页。</summary>
        public string PageTypeName = EncyclopediaHeroPage;

        /// <summary>插在哪。null 用百科人物页默认锚点（「信息」和「好友」之间）。</summary>
        public AnchorSpec Anchor;

        /// <summary>可选：从页面取一个稳定键（用于日志/定向刷新，如 Hero.StringId）。</summary>
        public Func<SectionPage, string> Key;

        /// <summary>可选：返回 false 就不插这个分区（如「英雄信息未解锁」）。</summary>
        public Func<SectionPage, bool> CanShow;

        /// <summary>
        /// 可选：中间层判定"插进去了但没渲染出来"时回调，业务可以在这里退回纯文本方案。
        /// 不设置就只写日志。
        /// </summary>
        public Action<SectionPage> OnFallback;

        /// <summary>排序，小的在前（同一页面多个分区时）。</summary>
        public int Order = 100;

        /// <summary>关掉就不插（配合配置项）。</summary>
        public bool Enabled = true;

        /// <summary>
        /// 来源文件（ui_sections.json 的绝对路径）。null = 业务在 C# 里直接注册的分区。
        /// 热更新只替换/删除"来自这个文件"的分区，C# 注册的永远不动。
        /// </summary>
        internal string SourceFile;
    }

    /// <summary>
    /// 中间层的日志出口与行为选项。业务把模组自己的 Log 接进来，库本身不写日志文件。
    /// </summary>
    public sealed class ExtenderOptions
    {
        /// <summary>Harmony 实例 id，各模组用自己的，避免互相 UnpatchAll。</summary>
        public string HarmonyId = "CoopUiExtender";

        public Action<string> Info;
        public Action<string> Warn;
        public Action<string, Exception> Error;

        /// <summary>总开关。false 时 <see cref="CoopUiExtender.Install"/> 直接返回 false。</summary>
        public bool Enabled = true;

        /// <summary>插进去多久后做第一次布局探针（毫秒）。</summary>
        public int FirstProbeDelayMs = 1500;

        /// <summary>第一次探针不通过时再试一次的间隔（毫秒）。</summary>
        public int SecondProbeDelayMs = 2000;

        // ---- 界面热更新（ui_sections.json） ----

        /// <summary>
        /// 分区描述文件（绝对路径）。设置后：
        ///   * <see cref="CoopUiExtender.Install"/> 时会先读它，把里面的分区登记进来；
        ///   * 游戏运行中文件被改写（含改一个标点保存）后，<see cref="CoopUiExtender.Tick"/> 会在
        ///     <see cref="WatchIntervalMs"/> 内自动重载，并把已经打开的页面按新内容重画。
        /// null / 空 = 不启用文件驱动（只用 C# 注册的分区）。
        /// </summary>
        public string SectionsFile;

        /// <summary>多久检查一次 <see cref="SectionsFile"/> 的修改时间（毫秒）。默认 400。</summary>
        public int WatchIntervalMs = 400;

        /// <summary>
        /// 占位符取值：JSON 里写 <c>"{traits}"</c>，这里收到 token="traits"。
        /// 返回 null 表示"这个值现在没有" → 整行隐藏（不是显示空串）。
        /// 业务在这里读游戏状态；JSON 里只放 token 名，计算永远在 C#。
        /// </summary>
        public Func<SectionPage, string, string> ResolveValue;

        /// <summary>
        /// 条件求值：JSON 里写 <c>"when": "aiEnabled"</c>，这里收到 name="aiEnabled"。
        /// 未接线的名字按 false 处理（不显示），避免把不该露的东西露出来。
        /// </summary>
        public Func<SectionPage, string, bool> ResolveCondition;
    }
}
