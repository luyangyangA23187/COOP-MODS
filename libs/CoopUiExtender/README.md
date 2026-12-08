# CoopUiExtender —— 公共 UI 扩展层（源码级共享库）

往原版 Gauntlet 页面里追加原版样式的可折叠分区，以及往已有按钮行里插一个操作按钮。业务方只描述「标题 + 每一行显示什么」，不接触 Gauntlet 控件、页面 ViewModel 类型和 Harmony。

源码级共享库：用到的模组在 csproj 里加一行 `Compile Include` 编进去，不新增模块，不参与 Coop 的双端模块校验（`SubModule.xml` / 模块 id / 版本都不用动）。库只在客户端有实际作用（服务器不加载 Gauntlet，也没有人调 `Install`）。

```xml
<ItemGroup>
  <Compile Include="..\..\libs\CoopUiExtender\**\*.cs" LinkBase="CoopUiExtender" />
</ItemGroup>
```

## 用法

```csharp
using CoopUiExtender;
using UiExt = global::CoopUiExtender.CoopUiExtender;   // 命名空间与类型同名，用别名最稳

if (UiExt.Install(new ExtenderOptions
    {
        HarmonyId = "MyMod.EncyclopediaUi",   // 各模组用自己的，避免互相 UnpatchAll
        Info = Log.Info, Warn = Log.Warn, Error = Log.Error
    }))
{
    UiExt.Add(new SectionSpec
    {
        Id = "traits",
        Title = "人格倾向",
        Order = 10,
        Key = page => (page.Obj as Hero)?.StringId,     // 可选：日志 / 定向刷新
        CanShow = page => page.Obj is Hero,             // 可选：不满足就不插
        Build = ctx =>                                  // 必填：加行
        {
            ctx.KeyValue("性情", "...");                        // 「名称： 值」整行，标签列自动对齐
            ctx.SubHeader("决策倾向");                          // 分区内小标题，上方自带留空
            ctx.Row(new Cell("攻", "0.30"), new Cell("守", "-0.1"));  // 一行两列
            ctx.Line("· 某条事件");                            // 整行文本，与键值行同一左边缘
            ctx.Hint("· 暂无相关事件");                        // 弱化文本
            ctx.Spacer();                                      // 空行，高度按字号算
        }
    });
}

UiExt.Tick();   // 每帧，游戏线程
```

`Install` 幂等，装不上返回 false，业务自己决定退回什么方案；`Add` 安装前后都能调，同 id 重复会被忽略并告警。`SectionSpec.Build` 是幂等重算：本库会清空列表再按这次给出的行重画，`Build` 里直接读当前数据即可，不需要自己做增量。

| 调用 | 效果 |
|---|---|
| `Rebuild(specId, filter)` | 重画已挂载分区（游戏线程）；`Rebuild(null, null)` 全部重画 |
| `ResetSession()` | 切场景 / 读档：摘掉所有已挂分区、停探针、计数归零（Hook 与分区登记保留） |
| `Shutdown()` | 模组卸载：在 `ResetSession` 基础上再摘 Harmony 补丁、清空分区登记 |

`ResetSession` / `Shutdown` 不会自己发生，要业务显式调。

## 布局模型（`Layout.cs`）

只有两类数：比例（`UiMetrics`，基准字号的倍数，与面板宽度无关）和实测量（`UiLayout` 实例，面板可用宽度 / 标签列宽 / 行高，每次 `Fill` 按实测重算）。单位统一是「未缩放的 Gauntlet 单位」，和 `Widget.SuggestedWidth` / `MarginLeft` 同一个空间。调风格改 `UiMetrics` 的比例值，不要在渲染代码里写像素。

基准字号 `UiTheme.BaseFontSize = 20`（= 原版 `Encyclopedia.SubPage.Info.Text` 的字号）。「换算后」= 比例 × 20；其余键（`ListTopGap` / `RowGap` / `LineGap` / `SpacerHeight` / `SubHeaderGap` / `CursorExtendX` / `CursorExtendY`）只定比例，没有原版出处：

| `UiMetrics` 键 | 比例 | 换算后 | 依据 |
|---|---|---|---|
| `DividerMarginTop` | 1.00 | 20 | 原版分隔线之间的留空 |
| `ArrowSize` | 0.95 | 19 | `EncyclopediaDivider.xml` 的 `CollapseIndicator` 19×19 |
| `ArrowOffsetY` | −0.15 | −3 | 原版 `PositionYOffset=-3` |
| `HeaderMarginLeft` | 0.50 | 10 | 原版分区标题 `MarginLeft=10` |
| `LineThickness` | 0.10 | 2 | 原版 `SPOptions.CollapserLine` 横线 `SuggestedHeight=2` |
| `ContentInset` | 0.75 | 15 | 人物页 Info 文本 `MarginLeft=15` = 横线左端 = 所有行的唯一左边缘 |
| `ContentRightInset` | 1.25 | 25 | 人物页 `MarginRight=25` |
| `LabelColumnShare` | 0.55 | — | 标签列最多占每格宽度的一半多一点；单列时值列还留 45%，两列时每格 27.5% |
| `LabelValueGap` | 0.30 | 6 | 冒号后的空，算进标签列宽（贴太紧会被当成值） |

自适应规则：

- 可用宽度：`UiLayout.AvailableWidth(widget)` 沿祖先链找第一个 `Size.X` 合理的容器，除以该控件的缩放换算回未缩放单位。量不到（小于 `UiLayout.MinUsableWidth = 40`）就用 `UiTheme.FallbackContentWidth = 480` 兜底并置 `Provisional`，面板布局完成后 `Tick()` 会检测宽度变化并重画一次（阈值 8 单位、最短间隔 500 ms，防抖动）。
- 标签列宽：`Fill` 时量所有行、所有带标签 cell 的「标签 + 全角冒号」实测文字宽取最大值，再钳到 `Available × LabelColumnShare`，上限 `cellWidth × 0.6`（值列不许被挤没）。不同长度的标签因此右端对齐，值列从同一 x 起。
- 列宽：一行 N 个 cell 时每格 `Available / N`；`Cell.Width > 0` 才回到「业务显式定宽盒」的旧行为（盒内标签与值内联，不参与列对齐），默认 0 = 自动。
- 左边缘：只有列表容器有 `MarginLeft = ContentInset`，行内控件一律不再缩进，所以 `KeyValue` / `Line` / `SubHeader` 共享同一条左边缘。
- 行高：文字行不写死高度，`UiLayout.LineHeight(brush)` 按字体 Base + 5 的倍数算；间距一律取比例表，换字号时整体等比缩放。

## 往原版页面插一个操作按钮（`ActionRow.cs`）

`UiActionRow.Insert(root, spec, onClick, warn)` 返回 `Widget` 或 null；`ActionRowSpec` 的必填项是 `Id`（业务用它 `FindChild` 判重）和 `Text`（已本地化）。本文件只依赖 `TaleWorlds.GauntletUI`，文字宽度用 `Layout.cs` 的 `TextMetrics` 按字体度量算，不构造临时 `TextWidget`。规则：

1. `RowWidgetIds` 里任一个存在就用它（不是容器时取它的 `ParentWidget`），按钮 `AddChild` 到行末尾，和原版图标按钮同一条水平线。
2. 都没有 → 在 `AnchorWidgetIds` 命中的控件之后新建一行（`ListPanel` + `CoverChildren` + 横向 `HorizontalLeftToRight` + 居中），并 warn 一行（带页面 Id）。
3. 宽度 = 实测文字宽 + 2 × `PaddingHorizontal`，与 `MinWidth` 取大；高度 = `Height` 或「字号 × 1.6」（下限 24）；文字控件 `CanBreakWords = false` —— 不写死宽又不断词，才是内容自适应。
4. 插之前按「面板宽 − 行内已用宽 − 间隔」钳一次，太宽就压到可用宽度并 warn，窄面板不越界。
5. 幂等：`root.FindChild(Id, true)` 已存在就直接返回。

## 游戏 / Coop 更新了，改哪里

| 症状 | 改哪里 |
|---|---|
| 笔刷改名 / 字号层级变了 | `UiTheme` 的笔刷名字段；字号整体变了就连 `UiTheme.BaseFontSize` 一起换，比例表才会等比缩放 |
| 原版分区控件换类型名或程序集 | `UiTheme.DividerTypeName` / `DividerTypeAssembly`（反射创建，类型不在只会让 `Install` 返回 false） |
| 折叠属性改名 | `UiTheme.DividerItemListProperty` / `DividerIndicatorProperty`（后者缺失只少个箭头） |
| `LoadMovieAux` 签名变了 | `CoopUiExtender.IsExpectedHook` + `LoadMoviePostfix`；形状对不上时 `Install` 直接失败并写日志 |
| 锚点控件改名 | `AnchorSpec` 的预设；四级退让（`AfterWidgetIds` → `BeforeWidgetIds` → `BrushPrefixes` → `WidgetIds`）下少一个 Id 只会落到次优位置 |
| 版面比例不对 | `Layout.cs` 的 `UiMetrics` 比例表，不要往渲染代码写像素 |
| `AddChildAtIndex` 不好使了 | `SectionRenderer.Attach` / `ActionRow.CreateRow` |
| 页面 VM 类型改名 | `SectionSpec.PageTypeName`（默认 `SectionSpec.EncyclopediaHeroPage`），按类型全名惰性匹配 |

## 本库刻意不引用的东西

这些一引用就等于把版本绑死，全部走反射或字符串：`TaleWorlds.MountAndBlade.GauntletUI.Widgets`（`EncyclopediaDividerButtonWidget` 的家）、`TaleWorlds.CampaignSystem.ViewModelCollection`（页面 VM 的家）、`TaleWorlds.MountAndBlade.GauntletUI`、`TaleWorlds.TwoDimension`（文字度量走 `TextMetrics` 反射）。编译期只依赖 `TaleWorlds.Library`、`TaleWorlds.GauntletUI`、`TaleWorlds.GauntletUI.Data`、`TaleWorlds.Engine.GauntletUI`、`TaleWorlds.ScreenSystem`、`System.Numerics.Vectors`。

判据：构建后 `LivingCharacters.dll` 的 ASCII 里不含 `TaleWorlds.MountAndBlade.GauntletUI.Widgets`。

## 已知限制

- 只做「附加分区」，不做：改原版已有控件的属性/内容、替换原版 prefab 节点、往 ViewModel 上挂绑定属性；一页多个分区各自独立折叠，不支持嵌套子分区。
- `UiActionRow` 只追加按钮（`AddChild` 到行末尾），不重排原版已有按钮、不改它们的间距；行本身空间不够时优先压自己的按钮宽度。
- 注册表是进程内静态的：两个模组各编一份本库时是两份互不干扰的注册表与补丁（各自用自己的 `HarmonyId`），不冲突，但同一个分区别在两个模组里都登记。
- `Tick()` 必须在游戏线程调用（`SubModule.OnApplicationTick`）；网络回调线程只能写缓存。`Tick()` 停调 = 页面关掉后不回收。
- 分区内容为空时不会自动隐藏（原版 `IsVisible = ItemListWidget.ChildCount > 0` 的行为保持不变），空态请业务自己给一行 `Hint`。
- 探针只验证「控件的大小和可见性」，验证不了「文字被裁掉」；样式问题仍要人眼看一次。
