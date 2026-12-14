# CalradiaKingdomExpansion 迁移记录（1.5.7 + Coop v0.1.9）

> 面向接手的人或 AI。写之前先读仓库 `AGENTS.md`。
> 本文记三件事：**迁移思路**、**已经做了什么**、**遇到什么问题**；外加一份"现场脏状态"清单，
> 接手第一件事是按 §5 把环境恢复干净，再动代码。

**一句话现状**：客户端内容（创角图、装备、XML 校验、职业套装）已修通并一度被用户确认；
但 2026-12-13 14:20 用户复测"创建战役直接崩溃"且"自定义战斗里没有罗多克/亚马逊"——这两条**未排查**。
服务器端定位到"模块里带了客户端资源目录"导致原生崩溃（`0xC0000005`），收口未完成。

---

## 1. 迁移思路

### 1.1 为什么不再沿用"复用上游模块"的装配方式

旧方案是**把上游三个东西拼在一起**：`RhodokDLC`（Rise of the Rhodoks）、`AmazonKingdom`、以及
`Amazon_Kingdom_WarSails_Patch`，靠目录联接（junction）和空壳别名模块让硬编码路径能解析。
这条路每一步都在继承上游的"私有约定"：

| 上游的约定 | 后果 |
|---|---|
| 资产放在 `AssetSources\`（罗多克 / 亚马逊各一套） | 引擎发现该目录后**改去读源 PNG**，源图不在包里就是空图 / 透明装备（见 §4.1） |
| 模块名写死进贴图元数据（`Modules/Rhodok DLC/...`） | 必须用目录联接伪造 `Rhodok DLC` 和 `Amazon_Kingdom` 两个模块名 |
| 三家各自的语言文件、各自的文件命名 | 文本 id 大量悬空，界面显示原始 id（见 §4.8） |
| 亚马逊侧没有 `AssetPackages`、罗多克侧没有整表 PNG | 双端资源清单天然不一致，谁缺谁崩 |

**现在的做法：物理合并成一个模块 `CalradiaKingdomExpansion`**，两家的 ModuleData、资产、
语言、场景全部收进自己的目录，不再依赖任何上游模块名或外部路径。
代价是要自己做合并与校验，好处是**装配规则只有一套，出问题只在一个模块里找**。

### 1.2 四条统一规则（这是"统一方式"的落点）

1. **资源加载只有一条链**：模块带 `AssetPackages\*.tpac`（含像素数据）+ `GUI\*SpriteData.xml`（分类→贴图名），
   **绝不带 `AssetSources\`**。运行时 `Texture.GetFromResource("<分类>_1")` 按全局资源名取，
   取不到不抛异常、不写日志，只显示空——所以必须靠打包期保证"名字对得上、包里真有像素"。
2. **数据只走 XML**：王国 / 文化 / 定居点 / 兵种 / 装备 / 语言全部在 `ModuleTemplate\ModuleData\`，
   双端加载同一份、同一顺序（Coop 的对象身份含按注册顺序生成的 MBGUID，顺序不同就分叉）。
3. **部署分两套**：客户端装全量（bin + ModuleData + AssetPackages + Assets + GUI + Music + SceneObj）；
   **服务端只装 bin + ModuleData（不含 `DistanceCaches`）+ SceneObj**。服务端不需要贴图/音频/视频，
   带了就会崩（§4.4 的现场证据）。
4. **一致性只认两样**：`SubModule.xml` 的 `<Id>` + `<Version>`（第三方模块四位全同）双端一致，且双端装**同一份 DLL**。
   Coop 不校验 DLL 哈希（D 报告：`ModuleValidator.cs` 只带 `isDlc/Id/IsOfficial/Version` 四个字段）。

### 1.3 为什么不做"运行时生成"王国/定居点

Coop 的 `SettlementSync` 只镜像字段，**没有"新建"通道**；客户端没有任何原版 API 能让非 XML 定居点进
`Settlement.All` / 地图 / 围城。运行时生成定居点必然导致"服务端有、客户端没有"，之后所有同步都查不到对象。
运行时生成只对**王国**成立（Coop 自带 `KingdomCreator` 建国协议）。所以两个新王国也一律走 XML。

另外两条硬约束来自 D 报告：
- 服务端**不能自己建世界**：非默认模块列表 + 目标存档不存在 = 退出码 2（`CoopServerHost.cs`）；
  新档必须在客户端建好，服务器只加载。
- 每个新定居点必须有 `LocationComplex`，否则服务端跳过人口/名册流程（`SettlementPopulationTracker.cs`）。

---

## 2. 现在是什么

| 部件 | 位置 | 状态 |
|---|---|---|
| 源码 | `mods\CalradiaKingdomExpansion\src\` | 可编译；**含两处诊断注释，未还原**（§5） |
| ModuleData | `mods\CalradiaKingdomExpansion\ModuleTemplate\ModuleData\` | 44 个 XML，全部通过 `tools\selftest-cke-schema.ps1` |
| 资产库 | `coop-assets\CalradiaKingdomExpansion\` | `AssetPackages`（罗多克 4 表 + 背景板）、`Assets`、`GUI`、`Music`、`SceneObj`（`Main_map` 客户端 / `Main_map_ds` 服务端） |
| 客户端安装 | `<游戏>\Modules\CalradiaKingdomExpansion\` | 全量 + 5 个 junction；DLL 前缀 `6A07D05F…` |
| 服务端安装 | `COOP 1.5.7\DedicatedServer-v019\engine\Modules\CalradiaKingdomExpansion\` | **诊断态**：DLL 前缀 `6656C92E…`（地图补丁被注释）、资产目录未联接、`ModuleData\DistanceCaches.off` |

历史事实（上一轮已验证）：客户端能建出 11 王国 / 565 定居点（含 `town_amazonian_01`）的战役，
创角文化列表可选罗多克与亚马逊；服务端能在同一模块下加载战役并把地图换成 `Main_map_ds`。

---

## 3. 已经做了什么

### 3.1 资产管线（解决"创角图空白 + 新装备透明"）

同一个根因，两个症状。查清的两条注册路由（详见 `_scratch\research-cke-20261213\G-装备透明与资产解析.md`）：

- `AssetSources\` 存在 → 引擎把该模块的贴图按**源 PNG 路径**注册进 `Assets`；
- 只放 `AssetPackages\`（`pack0.tpac` 等）→ 引擎按**包内像素**注册。

做法：
1. 移走 7 个元数据 stub（562–595 字节、无像素的 tpac），避免同名资源先注册后覆盖；
2. 用 `_scratch\tpac\` 的打包器把罗多克 4 张整表（`ui_charactercreation_rhodok` / `ui_loading` /
   `ui_rhodok_loadscreen` / `ui_rhodok_naval`）压进 `pack0.tpac`，并把亚马逊 2 张整表（创角 + 全屏背景）
   打成第二个包；
3. 罗多克的 `ui_loading` 分类改名 `cke_rd_loading`（避免顶掉原版同名分类），新增
   `GUI\Brushes\CkeCultureCharacterCreation.xml` 给 `Culture.Banner.Layer.1..4` 补 `rhodok` / `amazonian` 样式；
4. `install.ps1` 的资产目录清单改为 `AssetPackages / Assets / GUI / Music / SceneObj`（删掉 `AssetSources` / `RuntimeDataCache`）。

结果：创角条目的图（`amazonian_1..4`、`rhodok_1`）与左侧大图都显示出来了，用户当场确认过。
原版 7 个文化的图来自 `SandBox\GUI\SandBoxSpriteData.xml`，我们模块里查不到属正常。

### 3.2 ModuleData 校验（解决"XML 改了没反应"）

`MBObjectManager.LoadXML` 的异常是空 `catch {}`：任何一处 schema 不合法，**整份文件静默丢弃、日志零行**。
所以写了 `tools\selftest-cke-schema.ps1`：按 `SubModule.xml` 的 `XmlName` 找游戏自带 XSD 逐份校验。
从 228 条错误修到 0：

| 问题 | 数量 | 修法 |
|---|---|---|
| 装备表文件挂成 `NPCCharacters` 类型（根是 `<EquipmentRosters>`） | 1 个文件 | `XmlName` 改 `EquipmentRosters` |
| `<Equipments>` 里 `EquipmentRoster` 位置/大小写不对 | 12 个文件 | 重排为 `EquipmentRoster* → EquipmentSet* → equipment*` |
| 武器属性 1.5.7 已删（`holster_position_shift`、`floating_force_multiplier`） | 3 处 | 删属性 |
| 材料引用了不存在的 Handle 件（原生 Handle 件本就没有 `<Materials>`） | 23 块 | 删块 |
| `rhobolt_e` 同文件重复 id | 1 处 | 第二个改名 `rhobolt_packed_e` |
| 定居点缺 `name` / `posX,posY` | 2 + 42 处 | 从原版坐标表补齐（亚马逊 25 个定居点东移到 X922–1005，仍在扩张边界内） |
| `heroes.xml` 未声明的 `culture` / `is_noble` 属性 | 70 处 | 删（该文件只补技能与属性） |

### 3.3 创角行为

`src\Client\CkeCharacterCreationBehavior.cs` 走官方的 `ICharacterCreationContentHandler`（不打 Harmony），
优先级 41000–41099 避让原版 800 / 战帆 1000，只在客户端注册。
职业装备套装按 `player_char_creation_<culture>_<职业>_<性别>` 命名，原缺 14 套（亚马逊 6 职业 × 2 性别 + 罗多克铁匠 2 套），已按相近职业克隆补齐。

### 3.4 服务器地图

`src\Server\ServerMapPatches.cs` 做两件事：
1. `Scene.Read` 前缀：把 `Main_map` 换成去实体精简场景 `Main_map_ds`（316 KB，服务端不需要 22 MB 的全量场景）；
2. 地图范围：`A.g.A(string)`（`DedicatedServer.Core` 里解析 `extents.json` 的混淆方法）**被 Harmony 拒绝**
   （`InvalidProgramException`，wrapper 生成失败），改为挂 `A.k.A(MapScene, Vec2 min, Vec2 max, float maxHeight)` 前缀直接改写边界。
日志证据：`[map] 服务器地图补丁已安装：… 范围 border=(13.353,6.733)..(1025.846,937.948) maxHeight=756.484`。
补丁目标可能晚于模块就绪，因此按秒重试、最多 60 次，且每条前缀只装一次（避免每帧叠加）。

### 3.5 部署

`install.ps1 -Target client|server|both`：复制 `stage\` 到目标模块目录，再对资产目录建 junction（不复制大文件）。
双端 `SubModule.xml` 的 id + `v0.1.0` 一致；服务端旧包（`v1.0.0`，带旧 `AmazonKingdom.dll` / `RhodokDLC.dll`）已整体替换。

---

## 4. 遇到的问题与根因

### 4.1 创角图空白 / 新装备透明 —— `AssetSources` 目录
引擎只按资源名查贴图，找不到**不报错、不写日志**，直接渲染空。`AssetSources` 一旦被装载，引擎改按源 PNG 路径注册，
而那些 PNG 不在安装包里。→ 规则：模块不带 `AssetSources`，像素进 `AssetPackages`。

### 4.2 XML 改了没反应 —— 空 `catch`
见 §3.2。任何 schema 错误都会让整份文件消失且无日志。→ 规则：改完 ModuleData 必须跑 `selftest-cke-schema.ps1`。

### 4.3 服务端与客户端模块对不上 —— 旧包没换
服务端曾留着 `v1.0.0` 旧包（65 个 ModuleData、两个旧 DLL、无 `<DependedModule Id="Coop">`），
Coop 按 id + 版本比对，客户端必然 `Wrong version of module`。→ 已整体替换为 `v0.1.0` 新包。

### 4.4 服务端装了这个模块就原生崩溃（`0xC0000005`）—— 客户端资源目录
症状：服务端加载战役后约 2 秒崩，Windows 事件日志三条都是 `engine\dotnet\dotnet.exe` / `0xc0000005` / 模块名 `unknown`；
把本模块从 `modules` 里去掉，10 秒进 `ServerRunningState`。

二分结论（每条都是一次真实起服）：

| 变量 | 结果 |
|---|---|
| 换不含 CKE 的存档 | 仍崩 |
| 去掉全部 44 个 `<XmlNode>`（只剩 DLL） | 仍崩 |
| 关掉地图补丁（`TryInstall` 全注释） | 仍崩 |
| 移走 `Main_map`（只剩 `Main_map_ds`） | 仍崩 |
| 移走 `AssetPackages + Assets + GUI + Music + Videos + DistanceCaches` | **正常 `SERVING`**（14:08:40） |
| 只加回 `ModuleData\DistanceCaches` | 再次崩（14:16:16，待复跑坐实） |

→ 规则：**服务端不装任何客户端资源目录，也不装 `ModuleData\DistanceCaches`**。这条同时解释了"为什么以前能起"：
旧包的服务端安装里没有这些目录。

### 4.5 客户端创建战役直接崩溃（2026-12-13 14:20 用户报告，未查）
当时现场有两个可疑变量，其中一个是**我自己造成的**：
- 排查 4.4 时把资产库 `SceneObj\Main_map` 改名成 `Main_map.off`（经由 junction 生效，客户端同样受影响）——
  已于 14:25 改回 `Main_map`；
- 服务端/客户端 DLL 此刻不同（服务端是诊断版）。
下一步：先用干净部署复现，再取客户端崩溃日志（`&lt;游戏&gt;\Modules\CalradiaKingdomExpansion\calradia_kingdom_expansion.log`、
`BootPatches.log`、%USERPROFILE% 下的 crash 报告）。

### 4.6 自定义战斗里没有罗多克 / 亚马逊（用户报告，未查）
推测与 `CustomBattle` 侧的文化/兵种表有关（本模块目前只接了战役侧的 `SPCultures`、`Equipments`，
自定义战斗需要文化在 `CustomBattle` 的游戏选项里可选）。未验证，列为待办第 2 项。

### 4.7 `A.g.A` 被 Harmony 拒绝
混淆类型的方法签名无法生成 wrapper（`InvalidProgramException` at `PatchFunctions.UpdateWrapper`）。→ 改挂 `A.k.A` 前缀（§3.4）。

### 4.8 文本显示原始 id
亚马逊上游语言文件只合并了少量条目：模块内引用 851 个 id、定义 195 个，**513 个只存在于**
`_scratch\upstream\amazon-131\...\Languages\EN\std_module_strings_xml-eng.xml`。→ 待办：合并进
`ModuleData\Languages\`（中文另建），并清理 `cke_cc_*` / `ama.create.*` 这类只靠内联文本兜底的 id。

### 4.9 战帆不对称
亚马逊侧缺 `NavalPartyTemplates` / 海战技能 / 港口数据，罗多克侧有。→ 待办。

### 4.10 其它已知小坑
- `SubModule.xml` 的 `<Version>` 是 `v0.1.0`（四位比较，第三方模块含 ChangeSet）。
- 模块目录结构：`ModuleData\DistanceCaches` 是客户端用的 LOD 缓存，服务端不要。
- `.ps1` 必须 UTF-8 with BOM（PowerShell 5.1 按 ANSI 读，中文注释会吞下一行）。
- 目录联接指向实时资产库，**绝不能递归删除**；`install.ps1` 的 `Remove-Module` 用 `cmd /c rmdir` 逐个卸。

---

## 5. 现场脏状态（接手第一件事：恢复干净）

1. **源码**：`src\SubModule.cs` 里两处 `ServerMapPatches.TryInstall()` 被注释成诊断模式
   （`Log.Info("[cke] 诊断模式：地图补丁未安装")`）——要联机必须还原。
2. **服务端 DLL**：当前是诊断构建（SHA-256 前缀 `6656C92E…`，无地图补丁）；客户端是 `6A07D05F…`。
   双端必须换回同一份正式构建。
3. **服务端模块目录**：只剩 `bin` / `ModuleData` / `SceneObj`(junction)；
   `AssetPackages`、`Assets`、`GUI`、`Music`、`Videos` 未联接（符合 §4.4 结论），
   `ModuleData\DistanceCaches` 被改名为 `DistanceCaches.off`；目录里还留着诊断用的 `SubModule.xml.orig`。
4. **资产库**：`SceneObj\Main_map` 已恢复；`AssetSources`、`RuntimeDataCache` 仍在库里但**不应部署**。
5. 冒烟脚本在 `_scratch\cke-smoke\`（`run.ps1` / `variant.ps1`，端口 5001，独立 data-dir），
   是临时脚本，不进 git。

---

## 6. 未完成 / 下一步（按优先级）

| # | 事项 | 说明 |
|---|---|---|
| 1 | 客户端建战役崩溃 | 先恢复干净部署（§5）再复现；取模块日志 + 崩溃报告 |
| 2 | 自定义战斗没有两国 | 查 `CustomBattle` 侧文化/兵种注册 |
| 3 | 服务端 `DistanceCaches` 结论坐实 | 复跑两次：只带 DistanceCaches / 不带它 |
| 4 | 服务端最小化部署固化 | 把"服务端只装 bin + ModuleData(无 DistanceCaches) + SceneObj"写进 `install.ps1` 与打包规则 |
| 5 | 真机联机验证 | 客户端建含 CKE 的战役 → 服务端加载 → 验 11 王国 / 565 定居点 / 创角装备 / 名字 / 地图可达 |
| 6 | 语言合并 | 513 个 id（§4.8） |
| 7 | 战帆内容补齐 | 亚马逊 NavalPartyTemplates / 海战技能 / 港口（§4.9） |
| 8 | 罗多克战斗规则 / 亚马逊战役逻辑 | 上游逻辑在别的 DLL，本模块目前只有"数据 + 创角 + 地图"三件事 |
| 9 | `README.md` / `CHANGELOG.md` / selftest | 仓库 `AGENTS.md` §4 已指向不存在的 README；schema 校验脚本可挂进 `tools\` 惯例 |

---

## 7. 常用命令

```powershell
# 构建（必须显式给 1.5.7 游戏目录，否则按 1.4.8 编）
Set-Location -LiteralPath 'D:\File\WorkSpace\dsh-im\coop-mods-workspace\COOP 1.5.7\coop-mods-157'
$env:BANNERLORD_DIR = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord'
powershell -NoProfile -ExecutionPolicy Bypass -File 'mods\CalradiaKingdomExpansion\build.ps1'

# ModuleData 校验（44 个文件必须全绿）
powershell -NoProfile -ExecutionPolicy Bypass -File 'mods\CalradiaKingdomExpansion\tools\selftest-cke-schema.ps1' `
  -BannerlordRoot 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord'

# 部署（服务端先确认旧安装已整体挪走，别让 Remove-Module 穿过 junction）
powershell -NoProfile -ExecutionPolicy Bypass -File 'mods\CalradiaKingdomExpansion\install.ps1' -Target both
```

服务端模块日志：`<DedicatedServer>\engine\Modules\CalradiaKingdomExpansion\calradia_kingdom_expansion.log`；
Coop 服务端日志：`<data-dir>\logs\Coop_server.log`；崩溃看 Windows 事件查看器 → Application Error。

反编译：

```powershell
$t = & 'D:\File\WorkSpace\dsh-im\coop-mods-workspace\tools\ilspy\ilspycmd.exe' -t '<完整类型名>' '<dll>' 2>&1
[System.IO.File]::WriteAllLines($out, [string[]]$t)   # PowerShell 的 `>` 会写成 UTF-16LE
```

---

## 8. 调研报告（`_scratch\research-cke-20261213\`）

| 文件 | 内容 |
|---|---|
| `C-资源与GUI管线.md` | 运行时贴图解析链、tpac/AssetSources 两条注册路由、SpriteData 与 brush 机制 |
| `D-Coop约束.md` | Coop 模块校验、存档同步、定居点/王国注册的 20 条硬约束（含"服务端不能建世界"） |
| `E-当前CKE审查.md` | 本模块 P0×3 / P1×8 / P2×6、7964 条引用里 2 条悬空、与官方 38 处撞名 |
| `F-战帆DLC样板.md` | NavalDLC 的模块布局、NavalPartyTemplates / 海战技能 / 港口数据的接法 |
| `G-装备透明与资产解析.md` | `AssetSources → Assets` 路由、单件护甲的资源名解析链、修法 A/B/C |

---

## 9. 旧件去向（不要碰）

| 旧件 | 现位置 | 注意 |
|---|---|---|
| 旧源码 `CalradiaKingdomExpansion` / `RhodokDLC` / `AmazonKingdom` | `_backup\prev-cke-20261213\mods\` | 归档，本轮未参考 |
| 旧资产库 | `_backup\prev-cke-20261213\coop-assets\CalradiaKingdomExpansion` | 归档；同名新库已重建 |
| 客户端旧安装（含空壳 `Amazon_Kingdom`） | `_backup\prev-cke-client-20261213\DO-NOT-RECURSE-DELETE-含目录联接\` | 里面有 `警告-勿递归删除.txt`，junction 可能指向实时资产库 |
| `reference\Rise of the Rhodoks`、`reference\亚马逊\`、`reference\Amazon_Kingdom_WarSails_Patch` | 只读 | 未采用其中代码 |
| `_scratch\tpac\` | 打包器 + 罗多克整表 | 已用于 §3.1，可复用 |
