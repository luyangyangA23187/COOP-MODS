# CalradiaKingdomExpansion（卡拉迪亚王国拓展 · Coop 移植版）

把 `reference\Rise of the Rhodoks`（罗多克崛起）与 `reference\Amazon_Kingdom`（亚马逊王国）合并成一个物理模组，
跑在 **Bannerlord v1.5.7 + Coop v0.1.9 + 战帆（NavalDLC）**。两个上游模组都是单机 mod，这里按 Coop 的
「接入方」规则重新实现：只用自己的 DLL + Harmony 点 + 公开 API，不引用 0Harmony / MCM。

| 项 | 值 |
|---|---|
| 模块 Id | `CalradiaKingdomExpansion` |
| 版本 | `v1.0.0` |
| 依赖 | Native / SandBoxCore / Sandbox / NavalDLC |
| 内容 | 罗多克：1 文化 + 1 王国 + 21 个原版定居点改造；亚马逊：1 文化 + 1 王国 + 25 个新定居点（2 城 6 堡 17 村）；7 个原版六级贵族兵换 YBKZ 装备；278 个原版普通兵换 YBKZ 装备与技能差量 |
| 双端 | 必须两端同 id、同版本；服务端 `modOptions.warSails` 必须开 |

三层结构与 RhodokDLC / AmazonKingdom 一致：

| 层 | 内容 | 在哪 | 重装频率 |
|---|---|---|---|
| 内容定义 | `ModuleData\*.xml`（50 条 XmlNode 合并：文化/王国/定居点/英雄/物品/船体/创角/六级兵装备…） | 本目录 `ModuleTemplate\ModuleData\` | 改数值才动 |
| 游戏资产 | `AssetPackages`、`Assets`、`AssetSources`、`GUI`、`Music`、`SceneObj`、`Videos`（约 1.0 GB） | `..\..\..\..\coop-assets\CalradiaKingdomExpansion\` | 几乎不动 |
| 逻辑 | `bin`（RhodokDLC.dll + AmazonKingdom.dll + CoopSync.dll + 空主 DLL `CalradiaKingdomExpansion.dll`） + `SubModule.xml` | 本目录 | 每次改代码 |

资产不进 stage，安装时挂**目录联接**：`build.ps1` 只产出逻辑，`install.ps1` 负责覆盖逻辑 + 挂资产。

## 构建 / 安装

```powershell
# 1. 编译两个源模组并汇编 stage（产物：mods\CalradiaKingdomExpansion\stage\CalradiaKingdomExpansion）
powershell -File mods\CalradiaKingdomExpansion\build.ps1

# 2. 双端安装（模块 + 资产联接）；只装一端用 -Target client / -Target server
$env:BANNERLORD_ROOT = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord'
$env:COOP_SERVER_ROOT = 'D:\File\WorkSpace\dsh-im\coop-mods-workspace\COOP 1.5.7\DedicatedServer-v019'
powershell -File mods\CalradiaKingdomExpansion\install.ps1

# 卸载（只删模块目录与联接，资产库不动）
powershell -File mods\CalradiaKingdomExpansion\install.ps1 -Uninstall
```

`build.ps1 -SkipBuild` 跳过编译，只重新汇编 stage（改完 SubModule.xml/ModuleData 时用）。

`install.ps1` 装客户端时还会建一个别名联接 `Modules\Amazon_Kingdom\AssetSources`：
上游亚马逊的 tpac 把这个路径烘焙进了纹理元数据，引擎运行时按它读 `AssetSources\GauntletUI\*.png`。
缺了这个联接，创角/百科/自定义战斗里的亚马逊插画会整类不加载（全黑）。

## 发行包

`tools\package.ps1 -Mod CalradiaKingdomExpansion` 产出：

| 包 | 什么时候发 |
|---|---|
| `*-coop.zip` | 只有逻辑，每次更新都发 |
| `*-coop-full.zip` | 首装：逻辑 + `assets.txt` 列出的资产 |
| `*-assets.zip` | 逻辑没变、只有资产变（`-AssetsOnly`） |
| `*-assets-delta.zip` | 与上一版全量包按 CRC 差集（`-AssetsOnly -DeltaFrom <旧全量包>`），只含变化的资产文件 |

资产包与差集包的条目都带 `CalradiaKingdomExpansion/` 前缀，解压到 `Modules\` 覆盖即可；
差集包只覆盖变化文件，不删旧文件。`.orig/.bak/.stub` 备份不进包。

## 和两个源模组的关系

- 源模组 `mods\RhodokDLC\`、`mods\AmazonKingdom\` 仍是源码正本；本模组只做「汇编」：stage 里的
  DLL 与 ModuleData 都是两边构建产物/模板的拷贝，不在这里改业务代码。改罗多克回 RhodokDLC，
  改亚马逊回 AmazonKingdom。
- `ModuleTemplate\ModuleData` 是两边 ModuleData 的叠加，**只有** `Languages\{CNs,RU}\language_data.xml`
  被合并成「一个 LanguageData 挂两条 LanguageFile」，其它文件与源模组逐字节一致。
- 音乐：保留罗多克的 `Music\soundtrack.xml`（PSai 主题 20481–20484）；亚马逊的歌单是它自带的
  NAudio 播放器（不走 PSai），所以亚马逊的 `soundtrack.xml` 没有合并进来，音频文件全部保留。

## 模块显示名与旧模组

- `SubModule.xml` 的 `<Name>` 用 ASCII `Calradia Kingdom Expansion`：启动器的模块列表字体没有中文字形，
  写中文会显示成方框。中文只出现在游戏内文本（语言文件）里。
- 本模组上线后，双端的旧独立模块 `RhodokDLC`、`AmazonKingdom` 已删除；`XXexpandHairsAndSkin_B`
  （1.5.7 不兼容，会让角色变人棍）与 `RealisticCombatAdjustments` 也已从双端移除。
  源码目录 `mods\RhodokDLC\`、`mods\AmazonKingdom\` 保留，它们是本模组的构建输入。

## 原版六级兵装备替换

按 YBKZ 的六级改法，替换 7 个原版 T6 贵族兵的 `<Equipments>`：阿塞莱 `aserai_vanguard_faris`、巴旦
`battanian_fian_champion`、帝国 `imperial_elite_cataphract`、库赛特 `khuzait_khans_guard`、斯特吉亚
`druzhinnik_champion`、瓦兰迪亚 `vlandian_banner_knight`、诺德 `nord_huscarl`。属性、技能、兵种树保持 1.5.7 原样。

| 文件 | 作用 |
|---|---|
| `t6_noble.xslt` | identity + 每个兵一条 `NPCCharacter[@id='...']/Equipments` 模板，装备照抄 YBKZ |
| `t6_noble.xml` | 空壳，只用来挂同名的 `.xslt`（引擎在合并前先变换已累积的文档） |
| `t6_noble_items.xml` | `FLSQQ 法里斯骑枪`（阿塞莱 T6 的骑枪；YBKZ 唯一自造物品，用原版 `TwoHandedPolearm` 的三个部件） |

- 除 `FLSQQ` 外不加任何新物品/资产；`nord_huscarl` 由 NavalDLC 提供，没装战帆时模板不匹配、什么都不做。
- 改装备直接编辑 `t6_noble.xslt` 里对应兵种的模板。
- 服务端也已启用（`server-config.json` 的 `modules` 列了 `CalradiaKingdomExpansion`）；`nord_huscarl` 的替换依赖 NavalDLC 先于本模组加载。

判据：进战役后 `khuzait_khans_guard` 的 `Item0` 是 `Item.steppe_war_bow`，`aserai_vanguard_faris` 的 `Item0` 是 `Item.FLSQQ`。

## 原版普通兵改动（YBKZ 装备/技能差量）

把 YBKZ 对 1.5.7 已有兵种的装备与技能差量搬到 278 个兵上（其中 277 个来自原版核心文件，1 个劫匪线），
**不改**中文名、升级树、等级与兵种树——YBKZ 的整行重写会把战帆海军兵线和 `Mariner` 技能一起冲掉，所以这里只做差量。

| 文件 | 作用 |
|---|---|
| `commoner_troops.xslt` | identity + 每个兵一条模板：`<Equipments _replaceWhileMerging="true">` 照抄 YBKZ；`<skills>` 只写「原版显式技能 + YBKZ 差量」，模板技能（含 `Mariner`）不动 |
| `commoner_troops.xml` | 空壳，挂同名 `.xslt` |
| `commoner_items.xml` | YBKZ 自制物品：6 把锻造武器 + `yddcjj` 箭（沿用原版 `arrow_bl_a` 网格） |

- 需要 YBKZ 自定义网格的两件外观不搬，替换成原版同类型：`smzxd`→`heavy_round_shield`、`camel_scale_armor_1`→`camel_saddle_a`、`camel_lamellar_armor_1`→`camel_saddle_b`。
- YBKZ 新造的 72 个兵里只搬了 15 个持矛步兵（见下节），其余未搬（清单见 `docs\YBKZ_新增兵种.xlsx`）。
- 服务端同样已装本模组，双端用同一份 XML。

判据：进战役后 `imperial_legionary` 的军装变体 3→2、多出 3 套平民装；`sturgian_veteran_warrior` 军装 3→1、平民 0→3。

## YBKZ 新增持矛兵（15）

把 YBKZ 新造的 72 个兵里 15 个持长杆步兵接进 1.5.7 原版兵线：

- 6 个文化各 1 个 21 级精英民兵枪兵：从各自 `*_militia_veteran_spearman` 追加升级目标
- 帝国四级长枪线：`imperial_vigla_recruit` → 16 → 21 → 26 → 31 级（T6）
- 劫匪四级长枪线：`looter` → 11 → 16 → 21 → 26 级

| 文件 | 作用 |
|---|---|
| `new_spear_troops.xslt` | identity + 追加 15 个 `NPCCharacter` + 给 8 个源行各加一条 `upgrade_target` |
| `new_spear_troops.xml` | 空壳，挂同名 `.xslt` |
| `new_spear_items.xml` | `DGYZF 卡拉德战斧`（帝国线 26/31 级引用；锻造部件全是原版的） |

- `smzxd` 筝形盾换成原版 `heavy_round_shield`（YBKZ 没打包它的网格）；其余 136 个物品引用全部命中。
- 等级、中文名、脸、技能、装备照抄 YBKZ，id 也沿用 YBKZ 的；原版升级树只加不减（YBKZ 自己砍的海军枝不会生效）。
- 这 15 个节点排在 `commoner_troops` 之后加载；`Items` 节点在 `NPCCharacters` 之前，保证战斧先注册。

判据：`imperial_vigla_recruit` 的升级目标多出 `20250430220301614_CharacterObject_5409`；`aserai_militia_veteran_spearman` 多出 `tdTroop_V7D5GxB0000S5`；`looter` 多出 `tdTroop_UvnVBIa0001Tg`。

## YBKZ 巴旦名门骑手线（4）

巴旦贵族兵线新增一条骑射手支线，挂在 `battanian_highborn_youth` 后面：

| 级 | id | 中文名 |
|---|---|---|
| 16 | `20250421201508806_CharacterObject_3744` | 巴旦尼亚名门骑手 |
| 21 | `20250421202150629_CharacterObject_3746` | 巴旦尼亚骑士 |
| 26 | `20250421203001959_CharacterObject_3748` | 巴旦尼亚费奥纳骑士 |
| 31 | `20250421203635754_CharacterObject_3750` | 巴旦尼亚费奥纳领军 |

| 文件 | 作用 |
|---|---|
| `battania_noble_troops.xslt` | identity + 追加 4 个 `NPCCharacter` + 给 `battanian_highborn_youth` 加一条 `upgrade_target` |
| `battania_noble_troops.xml` | 空壳，挂同名 `.xslt` |

- 等级、中文名、脸、技能、装备和 `default_group=HorseArcher` 照抄 YBKZ；39 个物品引用全部是原版的。
- 同一批里巴旦的猎户/猎兽人支线（`2945/2947/2949/2951/tdTroop_UnhMPxU00022r`）还没搬。

判据：`battanian_highborn_youth` 的升级目标多出 `20250421201508806_CharacterObject_3744`。

## YBKZ 贵族支线（阿塞莱/库赛特/诺德/斯特吉亚，12）

四国贵族兵线各接一条 YBKZ 新支线（瓦兰迪亚没有）：

| 文化 | 链 | 挂到 |
|---|---|---|
| 阿塞莱 | 部落勇士 16 → 卡希尔 21 → 资深卡希尔 26 → 先锋卡希尔 31（双手剑+标枪步兵） | `aserai_youth` |
| 库赛特 | 乌古斯 16 → 察哈尔 21 → 那可儿 26 → 大纛卫士 31（枪骑） | `khuzait_noble_son` |
| 诺德 | 国王扈从 26 → 战争神侍 31（双手斧步兵） | `nord_jarlsmann` |
| 斯特吉亚 | 贵族侍从 26 → 王公侍从 31（双手斧步兵） | `varyag_veteran` |

| 文件 | 作用 |
|---|---|
| `noble_troops.xslt` | identity + 追加 12 个 `NPCCharacter` + 给 4 个源行各加一条 `upgrade_target` |
| `noble_troops.xml` | 空壳，挂同名 `.xslt` |
| `noble_new_items.xml` | `HYYYD 红缨偃月刀`（库赛特 26/31 级引用；锻造部件全是原版的） |

- `HYYYD` 是 YBKZ 自制双手长杆，按 CraftedItem 搬入；`nnord_throwing_axe_1_t3` 是 YBKZ 的笔误引用，换成原版 `nord_throwing_axe_1_t3`。
- 12 个兵其余 122 个物品引用全部命中；等级、中文名、脸、技能、装备照抄 YBKZ。
- YBKZ 额外给 `sea_raiders_chief`→贵族侍从、`steppe_bandits_chief`→那可儿 两条"强盗头目"入口，**没接**：贵族线只从贵族兵挂出。
- 强度：T6 技能合计 890–975（原版同级 835–1115），最高甲 139–147（原版 135–155），在 1.5.7 区间内，未改数值。

判据：`aserai_youth` 多出 `20250422211644088_CharacterObject_3756`；`khuzait_noble_son` 多出 `tdTroop_VHDrhca0002at`；`nord_jarlsmann` 多出 `tdTroop_V3oR0va0000kj`；`varyag_veteran` 多出 `20250508224343647_CharacterObject_2963`。

## 已知限制

- 模块 Id 变了，**旧存档不能续**（`ModuleRemovedFromGame` + `ModuleAddedToGame`）；旧档请先用两个
  独立模组跑，新战役再用本模组。
- 两个上游的内容此后只能一起更新、一起发版；要单独升级某一个，先改源模组再重新汇编。
- 创角立绘需要 `Assets\GauntletUI\ui_*_tex.tpac`；亚马逊的定制捏脸/美化包（如 XXexpandHairsAndSkin）
  与 1.5.7 不兼容，别勾。
- 亚马逊的 25 个新定居点在战帆地图东界外（`posX` 922–1005），需要扩张地形场景才可见；
  `SceneObj\Main_map` 由本模组的资产库提供，安装后引擎会选它作为大地图。
- 汇编 `SubModule.xml` 时**每个 `<XmlNode>` 都必须带 `<XmlName>`**：缺了引擎在 `Module.Initialize` 里
  直接抛异常（`0xE0434352`），崩在任何模组日志之前，日志目录里什么都看不到。加 XML 要一个文件一个节点。
