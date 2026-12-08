# CoopUiExtender —— 公共 UI 扩展层（源码级共享库）

往原版 Gauntlet 页面里**追加原版样式的可折叠分区**（以及往已有按钮行里插一个操作按钮），
业务方只描述「标题 + 每一行显示什么」，不接触 Gauntlet 控件、不接触页面 ViewModel 类型、不写 Harmony。

和 `libs\CoopDialogue` 一样是**源码级共享库**：用到的模组在 csproj 里加一行
`<Compile Include>` 编进去即可，**不新增模块**，因此不参与 Coop 的双端模块校验
（`SubModule.xml` / 模块 id / 版本都不用动）。

```xml
<ItemGroup>
  <Compile Include="..\..\libs\CoopUiExtender\**\*.cs" LinkBase="CoopUiExtender" />
</ItemGroup>
```

> 2026-11-29 全仓统一成 netstandard2.0 单目标、双端同一份 DLL 之后，这条 `Compile Include` 不再需要
> `Condition`，也不再需要按端 `Compile Remove`。库本身只在客户端有实际作用（服务器不加载 Gauntlet，
> 也没有人调 `Install`），编进服务端 DLL 只是多几 KB 死代码。
> 单目标之后源文件里已经没有任何 `#if` 防御；客户端之外没有人调 `Install`，编进服务端 DLL 也不会执行。

---

## 1. 为什么要有这一层

百科人物页那段实现（钩 `GauntletLayer.LoadMovieAux`、往控件树里插
`EncyclopediaDividerButtonWidget`、笔刷名、锚点 Id、布局探针、文本兜底）原本全写在
`mods\LivingCharacters\Client\EncyclopediaSectionPatch.cs` 里，和「性格怎么算、事件从哪来」
搅在一起。改一个笔刷名要在上千行的补丁文件里找好几处，游戏升级要通读整份文件判断哪里会断。

抽出来之后，**会变的东西和不会变的东西分开了**：

| 层 | 内容 | 游戏/Coop 更新时 |
|---|---|---|
| 业务（如 LivingCharacters） | 分区标题、行内容 | **不用动** |
| 本库 `Api.cs` / `UiTheme` | 笔刷名、控件类型名、属性名（**不再有尺寸**） | 改表 |
| 本库 `Layout.cs` | 尺寸/间距/列宽的比例表（`UiMetrics`）与自适应算法（`UiLayout`） | 改比例 |
| 本库 `CoopUiExtender.cs` | 钩在哪个方法、页面 VM 怎么认、分区生命周期 | 改这一处 |
| 本库 `SectionRenderer.cs` | 控件怎么造、怎么插、怎么量 | 改这一处 |
| 本库 `ActionRow.cs` | 往原版页面已有按钮行里插按钮（找不到行就新建一行） | 改这一处 |

---

## 2. 用法

```csharp
using CoopUiExtender;
using UiExt = global::CoopUiExtender.CoopUiExtender;   // 命名空间与类型同名，用别名最稳

// 1) 装钩子（幂等）。装不上返回 false —— 业务自己决定退回什么方案。
if (UiExt.Install(new ExtenderOptions
    {
        HarmonyId = "MyMod.EncyclopediaUi",   // 各模组用自己的，避免互相 UnpatchAll
        Info = Log.Info, Warn = Log.Warn, Error = Log.Error
    }))
{
    // 2) 登记分区（安装前后都能调）
    UiExt.Add(new SectionSpec
    {
        Id = "traits",
        Title = "人格倾向",
        Order = 10,
        Anchor = AnchorSpec.EncyclopediaBetweenInfoAndAllies(),  // 可选，默认就是「信息/好友之间」
        Key = page => (page.Obj as Hero)?.StringId,     // 可选：日志 / 定向刷新
        CanShow = page => page.Obj is Hero,             // 可选：不满足就不插
        Build = ctx =>                                  // 必填：加行
        {
            Hero hero = ctx.PageObject as Hero;
            ctx.KeyValue("性情", "...");                       // 「名称： 值」整行（标签列自动对齐）
            ctx.SubHeader("决策倾向");                          // 分区内小标题（上方自带留空）
            ctx.Row(new Cell("攻", "0.30"), new Cell("守", "-0.1"));  // 一行两列
            ctx.Line("· 某条事件");                            // 整行文本（与键值行同一左边缘）
            ctx.Hint("· 暂无相关事件");                        // 弱化文本
            ctx.Spacer();                                     // 空行（高度按字号算）
        },
        OnFallback = page => { /* 探针判定没渲染出来时，退回纯文本 */ }
    });
}

// 3) 每帧（游戏线程）
UiExt.Tick();
```

数据后到时重画（必须在游戏线程）：

```csharp
UiExt.Rebuild("events", obj => (obj as Hero)?.StringId == heroId);  // 只刷命中页面
UiExt.Rebuild(null, null);                                          // 全部重画
```

`SectionSpec.Build` 是**幂等重算**：本库会清空列表再按你这次给出的行重画，
所以 `Build` 里直接读当前数据即可，不需要自己做增量。

切场景 / 读档 / 卸载时清干净（**不会自己发生**，要业务显式调）：

```csharp
UiExt.ResetSession();   // 本局结束：摘掉所有已挂分区、停探针、计数归零（Hook 与分区登记保留）
UiExt.Shutdown();       // 模组卸载：在 ResetSession 基础上再摘 Harmony 补丁、清空分区登记
```

---

## 3. 布局模型（`Layout.cs`）：度量表 + 按面板自适应

2026-11-30 之前，尺寸是散在 `SectionRenderer` 里的魔法像素（`CellWidth=300`、`WideCellWidth=720`、
`DividerMarginTop=20`、`ArrowSize=19`、`LineMarginLeft=15`…），后果有三个：

1. 键值对的标签和值塞在**同一个定宽盒**里 → 标签长短不同，值列就不齐；
2. 两列 300+300=600 再加边距，窄面板（百科右侧栏）必然裁切；
3. 整行文字自带 `MarginLeft=15`，而 cell 盒从 0 起 → 两类行的左边缘差 15。

现在只有两类数：

- **比例**（`UiMetrics`，内部表）：基准字号的倍数，和面板宽度无关；
- **实测量**（`UiLayout` 实例）：面板可用宽度、标签列宽、行高，每次 `Fill` 按实测重算。

单位统一是「未缩放的 Gauntlet 单位」，和 `Widget.SuggestedWidth` / `MarginLeft` 同一个空间。

### 3.1 度量表（键 → 默认值 → 依据）

基准字号 `UiTheme.BaseFontSize = 20`（= 原版 `Encyclopedia.SubPage.Info.Text` 的字号）。
下表「换算后」= 比例 × 20，括号里的依据是它对应的原版实测值：

| `UiMetrics` 键 | 比例 | 换算后 | 依据 |
|---|---|---|---|
| `DefaultBaseFontSize` | 20 | 20 | 正文笔刷字号，取不到笔刷时的兜底 |
| `DividerMarginTop` | 1.00 | 20 | 原版分隔线之间的留空 |
| `ArrowSize` | 0.95 | 19 | `EncyclopediaDivider.xml` 的 `CollapseIndicator` 19×19 |
| `ArrowOffsetY` | −0.15 | −3 | 原版 `PositionYOffset=-3` |
| `HeaderMarginLeft` | 0.50 | 10 | 原版分区标题 `MarginLeft=10` |
| `LineThickness` | 0.10 | 2 | 原版 `SPOptions.CollapserLine` 横线 `SuggestedHeight=2` |
| `ContentInset` | 0.75 | 15 | 人物页 Info 文本 `MarginLeft=15` = 横线左端 = **所有行的唯一左边缘** |
| `ContentRightInset` | 1.25 | 25 | 人物页 `MarginRight=25` |
| `ListTopGap` | 0.20 | 4 | 列表与分区标题之间的呼吸 |
| `RowGap` | 0.15 | 3 | 表格行间距 |
| `LineGap` | 0.10 | 2 | 纯文字行间距 |
| `SpacerHeight` | 0.30 | 6 | `ctx.Spacer()` 的高度 |
| `SubHeaderGap` | 0.40 | 8 | 小标题上方留空 |
| `CursorExtendX` / `CursorExtendY` | 0.40 / 0.30 | 8 / 6 | 原版按钮的 `ExtendCursorArea*` 手感 |
| `LabelColumnShare` | 0.55 | — | 标签列最多占每格宽度的一半多一点；单列时值列还留 45%，两列时每格 27.5% |
| `LabelValueGap` | 0.30 | 6 | 冒号后的空，算进标签列宽（贴太紧会被当成值） |

另有三个不在比例表里的数：`Layout.cs` 内部的 `UiLayout.MinUsableWidth = 40`（private const，小于它的宽度视为「面板还没布局完」，
用 `UiTheme.FallbackContentWidth = 480` 兜底并置 `Provisional = true`）、
`UiTheme.LabelColumnShare`（业务可覆盖的同一含义）、`UiTheme.BaseFontSize`（业务可覆盖基准字号）。

### 3.2 自适应规则

- **可用宽度**：`UiLayout.AvailableWidth(widget)` 沿祖先链找第一个 `Size.X` 合理的容器，
  再除以该控件的缩放换算回未缩放单位。量不到就 `Provisional`，
  面板布局完成后 `Tick()` 会检测宽度变化并自动重画一次（阈值 8 单位、最短间隔 500 ms，防抖动）。
- **标签列宽**：`Fill` 时先量**所有**行、所有带标签 cell 的「标签 + 全角冒号」的实测文字宽取最大值，
  再按面板宽度钳到 `Available × LabelColumnShare`，上限 `cellWidth × 0.6`（值列不许被挤没）。
  于是不同长度的标签右端对齐，值列从同一 x 起。
- **列宽**：一行 N 个 cell 时每格 `Available / N`；`Cell.Width > 0` 才回到「业务显式定宽盒」的旧行为
  （盒内标签与值内联，不参与列对齐），默认 0 = 自动。
- **左边缘**：只有列表容器有 `MarginLeft = ContentInset`，**行内控件一律不再缩进** ——
  `KeyValue` / `Wide` / `Text` / `List` / `SubHeader` 因此共享同一条左边缘。
- **行高**：文字行不写死高度，`UiLayout.LineHeight(brush)` 按字体 Base + 5 的倍数算；
  间距一律取比例表，所以换字号（本地化/大字体）时整体等比缩放，不会错位。

### 3.3 往原版页面插一个操作按钮（`ActionRow.cs`）

`UiActionRow.Insert` 解决的是「按钮该放哪、该多宽」这个反复踩的坑（家族页「改外观」按钮第一版
插在名字行之后 + 写死 120×32，结果压住关系文字、窄窗口溢出）：

```csharp
Widget button = UiActionRow.Insert(root, new ActionRowSpec
{
    Id = "LCAppearanceButton",
    Text = "改外观",
    RowWidgetIds = new[] { "LastSeenLocationParent", "TalkToHeroButton" },  // ① 已有的按钮行
    AnchorWidgetIds = new[] { "HeroNameParent", "ChangeNameButton" },       // ② 找不到行时的锚点
    TextBrush = "Clan.RightPanel.SubName.Text",
    MinWidth = 84f
}, OnButtonClick, Log.Warn);
```

规则：

1. `RowWidgetIds` 里任一个存在就用它（不是容器时取它的 `ParentWidget`），按钮 `AddChild` 到行末尾 ——
   和原版图标按钮同一条水平线，不会压到名字/关系文字；
2. 都没有 → 在 `AnchorWidgetIds` 命中的控件之后**新建一行**（`ListPanel` + `CoverChildren` +
   横向 `HorizontalLeftToRight` + 居中），并 warn 一行（带页面 Id，方便判断游戏是不是改了控件 Id）；
3. 宽度 = 实测文字宽 + 2 × `PaddingHorizontal`，与 `MinWidth` 取大；高度 = `Height` 或「字号 × 1.6」（下限 24）；
   文字控件 `CanBreakWords = false` —— 不写死宽又不断词，才是「内容自适应」；
4. 插之前按「面板宽 − 行内已用宽 − 间隔」钳一次，太宽就压到可用宽度并 warn，窄面板不越界；
5. 幂等：`root.FindChild(Id, true)` 已存在就直接返回。

辅助类只依赖 `TaleWorlds.GauntletUI`（不引用任何 `MountAndBlade.GauntletUI.Widgets`），
文字宽度用 `Layout.cs` 的 `TextMetrics` 直接按字体度量算，不构造临时 `TextWidget`。

### 3.4 `UiTheme` 字段：保留 / 废弃

**保留（游戏侧名字，升级时要改的就是它们）**：`DividerHeaderBrush`、`DividerArrowBrush`、
`DividerLineBrush`、`LabelBrush`、`ValueBrush`、`BodyBrush`、`HintBrush`、`SubHeaderBrush`、
`LinesAreLeftAligned`、`DividerTypeName`、`DividerTypeAssembly`、`DividerItemListProperty`、
`DividerIndicatorProperty`，以及新增的三个布局开关 `BaseFontSize`、`LabelColumnShare`、
`FallbackContentWidth`。

v2 已经把旧版写死的像素常量（`CellWidth` / `WideCellWidth` / `LineMarginLeft` / `SpacerHeight` …）
**全部删掉**了：间距和列宽只存在于 `Layout.cs`。要调风格改 `UiMetrics` 的比例值，
不要在渲染代码里写数字。

`Cell.KeyValue` 的 `Width` 默认 0 = 自动列宽；多列由 `ctx.Row(...)` 的 cell 数决定。

---

## 4. API 速查

| 成员 | 说明 |
|---|---|
| `CoopUiExtender.Install(ExtenderOptions)` | 装 `GauntletLayer.LoadMovieAux` 后置。幂等；时序性失败（程序集没好）会在下一帧重试 |
| `CoopUiExtender.Add(SectionSpec)` | 登记分区；同 id 重复会被忽略并告警 |
| `CoopUiExtender.Rebuild(specId, filter)` | 重画已挂载分区，返回命中页数 |
| `CoopUiExtender.Tick()` | 每帧：① 清扫已关闭页面的分区 ② 面板宽度变了就重画 ③ 跑布局探针 |
| `CoopUiExtender.ResetSession()` | 清掉本局所有已挂分区 / 探针（Hook 与登记保留） |
| `CoopUiExtender.Shutdown()` | 卸载：`ResetSession` + 摘 Harmony 补丁 + 清空分区登记 |
| `Installed / Failed / LastError / InjectedCount / LiveCount` | 诊断 |
| `SectionContext` | `PageObject` / `ViewModel` / `Key`；`Row` `KeyValue` `Line` `Hint` `Lines` `Spacer` `SubHeader` |
| `Cell` | `(label, value)` 或纯文本；`Width` 默认 0 = 自动列宽（推荐） |
| `TextStyle` | `Body` / `Label` / `Value` / `Hint` / `SubHeader`，具体笔刷由 `UiTheme` 决定 |
| `SectionSpec` | `Id` `Title` `Build` `PageTypeName` `Anchor` `Key` `CanShow` `OnFallback` `Order` `Enabled` |
| `AnchorSpec` | 找插入位置，四级退让：`AfterWidgetIds` → `BeforeWidgetIds` → `BrushPrefixes` → `WidgetIds`；预设 `EncyclopediaAfterIntro()`（简介之后）/ `EncyclopediaBetweenInfoAndAllies()`（信息与好友之间，默认） |
| `UiLayout` | `Create(ui, bodyBrush, available)` 造一份实测量；`Available` `LabelColumn` `ContentInset` `RowGap` `TextWidth` `LineHeight` 等（业务一般不需要直接用它） |
| `UiActionRow.Insert(root, ActionRowSpec, onClick, warn)` | 往已有按钮行插按钮 / 找不到就新建一行；返回 `Widget` 或 null |
| `UiTheme` | **所有游戏侧名字**：笔刷、控件类型名与属性名；尺寸比例在 `Layout.cs` |

---

## 5. 游戏 / Coop 更新了，改哪里

按顺序看，命中哪条改哪条：

1. **笔刷改名 / 字号层级变了** → `UiTheme` 里的笔刷名字段（顺带看一眼 `UiTheme.BaseFontSize`：
   字号整体变了，比例表也要跟着换基准，间距才会等比缩放）。
2. **原版分区控件换了类型名或程序集** → `UiTheme.DividerTypeName` / `DividerTypeAssembly`。
   本库用**反射**创建它，类型不在也不会把整个 DLL 拖垮，只会让 `Install` 返回 false
   （业务退回纯文本方案）。
3. **折叠属性改名** → `UiTheme.DividerItemListProperty` / `DividerIndicatorProperty`
   （后者缺失只少个箭头，不致命）。
4. **`LoadMovieAux` 签名变了** → `CoopUiExtender.IsExpectedHook` + `LoadMoviePostfix` 的签名。
   形状对不上时 `Install` 直接失败并写日志，不会静默半死。
5. **锚点控件改名了**（`InfoContainer` / `AlliesDivider` / 人物简介那行 / `RightSideList`）→
   改 `AnchorSpec` 的预设。中间层按四级退让找位置，前一个找不到自动用下一个，
   所以少一个 Id 只会让分区落到次优位置，不会消失。
6. **版面比例不对了**（行挤、字大、留白多） → `Layout.cs` 的 `UiMetrics` 比例表，
   不要再往渲染代码里写像素。
7. **插入后用 `AddChildAtIndex` 不好使了**（布局系统换了） → `SectionRenderer.Attach` / `ActionRow.CreateRow`。
8. **页面 VM 类型改名** → `SectionSpec.PageTypeName`（默认值在 `SectionSpec.EncyclopediaHeroPage`）。
   本库按**类型全名**惰性匹配，不编译期依赖任何 `ViewModelCollection` 类型。

---

## 6. 本库刻意**不**引用的东西

这些一引用就等于把版本绑死，所以全部走反射或字符串：

- `TaleWorlds.MountAndBlade.GauntletUI.Widgets`（`EncyclopediaDividerButtonWidget` 的家）
- `TaleWorlds.CampaignSystem.ViewModelCollection`（页面 VM 的家）
- `TaleWorlds.MountAndBlade.GauntletUI`
- `TaleWorlds.TwoDimension`（文字度量走 `TextMetrics` 反射，见 `Layout.cs`）

编译期只依赖比较稳定的：`TaleWorlds.Library`、`TaleWorlds.GauntletUI`、
`TaleWorlds.GauntletUI.Data`、`TaleWorlds.Engine.GauntletUI`、`TaleWorlds.ScreenSystem`、
`System.Numerics.Vectors`。

验证方式（构建后）：

```powershell
$dll = 'mods\LivingCharacters\stage\LivingCharacters\bin\Win64_Shipping_Client\LivingCharacters.dll'
$text = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes((Resolve-Path $dll)))
$text.Contains('TaleWorlds.MountAndBlade.GauntletUI.Widgets')   # 应为 False
```

---

## 7. 已知限制

- **只做「附加分区」**，不做：改原版已有控件的属性/内容、替换原版 prefab 节点、往
  ViewModel 上挂绑定属性。要做那些得另开 API（`GauntletLayer` 的兄弟钩子不同）。
- `UiActionRow` 只**追加**按钮（`AddChild` 到行末尾），不重排原版已有按钮、不改它们的间距；
  行本身空间不够时优先压自己的按钮宽度。
- **一页多个分区会各自独立折叠**，不支持嵌套子分区。
- **注册表是进程内静态的**：两个模组各编一份本库时，是两份互不干扰的注册表与补丁
  （各自用自己的 `HarmonyId`）。这不会冲突，但同一个分区别在两个模组里都登记。
- **`Tick()` 必须在游戏线程调用**（`SubModule.OnApplicationTick`）；网络回调线程只能写缓存。
- **分区生命周期由 `Tick()` 清扫**：页面关掉后 `Divider.ParentWidget` 变成 null，
  下一帧 `SweepDetached()` 会把整棵控件树的强引用释放掉（`Live` 里只剩已挂载的页面）。
  所以 `Tick()` 停调 = 页面关掉后不回收；场景切换时请显式 `ResetSession()`。
- 分区内容为空时不会自动隐藏（原版 `IsVisible = ItemListWidget.ChildCount > 0` 的行为保持不变），
  空态请业务自己给一行 `Hint`。
- 探针只验证「控件的大小和可见性」，验证不了「文字被裁掉」。样式问题仍要人眼看一次。

---

## 8. 自检

不启动游戏，分别验证百科分区与家族页按钮的实际接线：

```powershell
# LivingCharacters：钩子、原版分区控件与业务分区登记
powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-lcsection.ps1

# MultipleFix：家族页按钮、命令、归属规则与功能注册
powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-multiplefix.ps1
```

---

## 9. 参考

- 机制与踩坑全过程：`docs\archive\联机UI扩展-百科性格-方案.md`
- 百科分区：`mods\LivingCharacters\Client\EncyclopediaSectionPatch.cs`（只描述分区内容）
- 家族页按钮：`mods\MultipleFix\Client\ClanPanelButtons.cs`（声明按钮 Id、文字与插入位置）
