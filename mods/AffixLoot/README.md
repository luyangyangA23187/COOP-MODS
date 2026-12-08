# AffixLoot —— 词缀战利品（Coop）

给 **Bannerlord v1.4.8 + Bannerlord Coop v0.1.7** 用的「词缀 + 真实战利品」模组。

商店货架、战斗战利品、竞技场奖品、打造出来的装备、敌人身上穿的装备，都可能带一层词缀；
词缀只加**数值**和**售价**，不做卡拉狄亚词缀那套战场技能/粒子/召唤炮兵。

- 版本：**0.2.0**
- 模块 id：`AffixLoot`（客户端 `Modules\AffixLoot\`，服务端 `engine\Modules\AffixLoot\`）
- 单目标 `netstandard2.0`，**双端同一份 DLL**（Coop 会校验模块 id + 版本，双端必须用同一个包）
- 不引用 0Harmony / ButterLib / MCM：Harmony 走反射用 Coop 已经加载的那一份

---

## 1. 它到底做了什么

| 子系统 | 行为 |
|---|---|
| **词缀表** | 63 条词缀 × 4 档稀有度（稀有/史诗/传说/神话）= 844 个静态 ItemModifier |
| **组合词缀** | 构建期枚举出来的「多条词缀叠在同一个 modifier 里」= 9205 个静态条目（档位越高叠得越多），只由附魔台产出 |
| **附魔台** | 城镇/城堡菜单「去附魔台」：拆词缀装备换宝石 → 3 颗同档合 1 颗高一档 → 消耗宝石给装备打组合词缀 |
| **物品数值** | 伤害/攻速/弹速/护甲/耐久/弹药，马的速度/操控/冲锋/生命（倍率）——全靠原版 `ItemModifier` 机制，**零补丁** |
| **金额** | 每档一个 `price_factor`（1.25 → 7.2），卖价跟着涨；物品名自带"锋锐的"前缀 |
| **战役数值** | 19 项：队伍上限/俘虏上限/负重/士气/生命上限/队伍移速/工资降低/治疗/食物/视野/战利品数量/品质/声望/影响力/练兵/招降/攻城器械/兵员存活/招募费 |
| **城镇商店** | 每日给货架补词缀物品；目标数按繁荣度分档（2/4/6），单城上限 8 |
| **战斗战利品** | 赢家拿到的战利品名单里按概率换词缀；一场最多 6 件；只给玩家队伍。订阅原版 `CampaignEvents.OnCollectLootItems`——Coop 的 `MapEventResultsInterface.LootDefeatedPartyItems` 在 `:536` / `:540` 确实派发它（`reference\BannerlordCoop\source\GameInterface\Services\MapEvents\Interfaces\MapEventResultsInterface.cs`），见 §8 |
| **竞技场奖品** | 玩家夺冠时奖品换成词缀版（替掉原版发奖逻辑，不会发两件） |
| **锻造** | 玩家打造的装备按概率换词缀版（**联机下只有本机生效**，见 §7） |
| **敌人装备** | 敌方小兵按概率穿词缀装备（**各客户端本地生成，观感可能不同**，见 §7） |
| **真实战利品规则** | 每具尸体期望件数可调、单件价值上限、战败掉钱比例/上限；联机下补全的玩家份额照样吃流氓习气加成 |
| **物品名** | 「稀有的锋锐长剑」「神话的统御板甲」，按档位染色（稀有蓝/史诗紫/传说橙/神话红），无词条不染色 |
| **tooltip** | 数值行后面标出词缀贡献，如「臂防 6（+4）」（用原版 `ModifierBonusText` 通道）；底部再补「[传说] 锋锐·沉重」与战役数值（战役数值**已按档位倍数放大**，跟实际生效值同口径） |

> 每个部位能出哪些词缀、每条词缀在四个档位各是多少：`docs\词缀战利品-部位与词缀一览.xlsx`
> （由 `_scratch\build-affix-xlsx.py` 现读 `affix_defs.xml` 生成，改完 defs 重跑一遍即可）。

### 稀有度阶梯（4 档 + 无词条）

| 档 | 名称 | 物品名颜色 | 数值缩放 | 售价倍率 | 相对权重 | 组合条数 |
|---|---|---|---|---|---|---|
| 0 | 无词条 | 不染色 | — | ×1 | — | — |
| 1 | 稀有 | 蓝 `#4A90FF` | 1.00 | 1.30 | 200 | 2 |
| 2 | 史诗 | 紫 `#A855F7` | 1.50 | 1.90 | 45 | 3 |
| 3 | 传说 | 橙 `#F59E0B` | 3.00 | 3.10 | 6 | 4 |
| 4 | 神话 | 红 `#EF4444` | 5.00 | 5.00 | 0.5 | 5 |

权重是"已经摇到词缀之后"再选档位的相对值（合计 251.5）：稀有 ≈80%、史诗 ≈18%、传说 ≈2.4%、
神话 ≈0.2%。改档位/倍率/权重全在 `ModuleData\affix_defs.xml`，改完重新构建即可。

物品名 = 「稀有的锋锐长剑」这种格式（**构建期**写进 `ItemModifier.name`），界面上的颜色由
`Client\ItemNameColorPatch.cs` 在客户端按档位染色：给每个 `TextWidget` 克隆一份 Brush 再改
`FontColor`，所以不会波及没有词缀的物品；列表行是复用的，换回无词条时会还原原来的 Brush。

### 组合词缀（附魔台用）

| 档 | 1 稀有 | 2 史诗 | 3 传说 | 4 神话 |
|---|---|---|---|---|
| `pick`（叠几条） | 2 | 3 | 4 | 5 |

id 形如 `al_c_<物品组>_r<档>_<词缀1>_<词缀2>…`，词缀顺序固定按 `affix_defs.xml` 里的先后排，
例：`al_c_sword_r3_sharp_swift_sturdy_heavy` = 「传说的锋锐·迅捷·强韧·沉重长剑」。

组合的数值是**各词缀数值相加后乘档位倍率**，不封顶——多叠一条就是实打实多一份数值。
当前表里最极端的一批（神话五条）：伤害 +95（剑）、护甲 +75（板甲）、耐久 +300（盾）、
弹药 +70（箭/弩矢）、攻速 +45（剑）、弹速 +40（弓）。想调强弱就改 `affix_defs.xml` 的基础值或档位 `scale`，
不要在生成脚本里夹上限（夹过之后"多叠一条"看不出提升，手感更怪）。

### 战旗（原版 `Type="Banner"`）

原版战旗在 `banners.xml` 里**没有 `modifier_group`**，游戏本来就不给战旗掷词缀，
所以我们自己加了一个逻辑组 `banner`（`FallbackGroup(Banner)` 返回它）：

- **战旗词缀是战场内「编队光环」**（2026-12-06 起，C 层），**只认扛大旗的那个士兵、不叠加**：
  `Models\FormationBannerAffixes.cs` 扫编队里扛大旗（`RYB_malfoy_banner_*`，与 CoopBattleImmersion 的
  `IsLargeBanner` 同一判据）的那一个兵，只扫他的 5 个武器槽（`MissionEquipment` 只有 5 槽，`MissionEquipment.cs:147`），
  把大旗上的 `ItemModifier` 汇成一组加成（0.5 秒缓存），再由 `Models\AffixAgentStatCalculateModel.cs` /
  `Models\AffixAgentApplyDamageModel.cs` 两个追加模型叠加给**该编队**。一个编队只会命中一个大旗手（第一个命中的胜出），
  小旗（`RYB_small_*`）不参与，所以大战场上百面小旗也不会把加成叠到封顶。
- **缓存用 int 键 + 一把锁**（2026-12-06 17:35）：`Formation` 的 `GetHashCode()` 是 `Team.TeamIndex * 10 + FormationIndex`
  且没有 `Equals` 覆盖（引用相等），编队在部署/合并期间会被重建、`Team` 也可能已析构——`HashSet<Formation>` 曾在
  `AddIfNotPresent` 里抛 `IndexOutOfRangeException`，被 `ModelErrors` 兜住，光环每次白算。现在键是
  `team.TeamIndex * 64 + (int)FormationIndex`，`Dictionary<int, Entry>` + `HashSet<int>`，`Get` 全程 `lock (Gate)`，
  `Invalidate()` 只置标志、由 `Get` 在锁内应用。**先写缓存再打日志**；部署期（`LogWarmupSeconds = 8` 之前）的空结果不落日志，
  免得开局第一次查询就把「光环=空」写死。
- **词缀跟着旗进战场**：`Models\BannerAffixSource.cs` 在**这个编队的成员**身上找第一面带得起光环的旗
  （先 `Agent.SpawnEquipment` 的 5 个武器槽，再 `Agent.Equipment`），把它的 `ItemModifier.StringId`
  挂到 `CoopBridge.BannerAffixBridge.Resolver` 上，CoopBattleImmersion 造旗时取用
  （`BannerBearerBehavior` 的 `BannerAffixBridge.Resolve(formation)`），并随小旗计划（`SmallBannerEntry.ModifierId`）
  同步到各端，接收端用 `MBObjectManager.GetObject<ItemModifier>` 还原。取的是该编队士兵自己的旗，
  所以玩家身上那面旗不会顶替给别人；一个编队只取第一面命中的，不会叠加。两个模组之间只走 CoopBridge 的委托，互不引用程序集。
  离场即失效，双端按同一份装备各算各的，结果天然一致。战旗不参与攻击/护甲/耐久任何计算，
  `damage`/`armor` 这类字段写在战旗上就是空词缀——构建脚本的 `allowedStats['banner'] = @()` 会直接拦下。
- 实机确认看客户端 `affix_loot.log` 的 `[banner-affix]`：有光环时打 `编队光环 编队=N 来源=大旗手#索引(名字) speed=… 1h=…`，
  没有时打 `编队 N 光环=空 编队内没有大旗` / `大旗手#N 旗无词缀(N面)`，一眼能分清是「这个编队没插大旗」还是「大旗没词缀」。
- 七条光环：齐射（编队远程伤害 + 弓箭/弩熟练度）、疾行（编队移速 + 骑术熟练度）、补给（编队箭矢/弩矢）、
  投矛（编队投掷物 + 投掷熟练度）、军威（编队减伤）、死战（编队生命）、破阵（编队单手/双手/长杆熟练度）。
  基础值写在 `ModuleData\affix_defs.xml` 的 `formation_*` 属性上，实得 = 基础值 × 档位倍率 1/1.5/3/5
  （神话档 = 基础值 ×5）；这些属性不进 `ItemModifier`，装备上表达不了。
- 数值全部走原版 `ExplainedNumber`，加成语义与 `BannerHelper.AddBannerEffectToStat` 一致；熟练度加在
  `GetEffectiveSkill`（游戏里所有问「他多少熟练度」的地方都看得到），另外在 `GetWeaponDamageMultiplier`
  里按原版 `DefaultSkillEffects` 补一次「熟练度→伤害」的差值（原版内部对技能用的是 base 调用，光环穿不进去）。
- 战旗挂在**武器的装备位上**（`EquipmentIndex.Weapon0..ExtraWeaponSlot`），所以正好吃
  `AffixTotals` 那套"按装备位汇总"的 B 层数值，附完魔装回身上就生效。
- **只能手动附魔**：`CanAffix` 里仍然挡掉 `Banner`，商店/战利品/锻造/敌人装备都不会往战旗上生词缀
  （原版战旗多数还是 `is_merchandise="false"`）。要给战旗附魔，把它放进背包、脱下来再上附魔台。
- **不新增游戏数据**：`ItemModifierGroup` 是游戏对象，新建它要往 ModuleData 里加一份
  `ItemModifierGroups` 再注册进 `SubModule.xml`；为了少动游戏数据，生成的战旗 modifier 挂到原版
  那个**没有任何物品在用**的 `ItemModifierGroup.companion` 上（只有 3 条原版 modifier 引用它）。
  `ItemModifier` 的组只影响"原版随机掷词缀"，战旗永远不会被随机掷，所以这层映射是安全的。
  `gen-modifiers.ps1` 的 `$groupAlias` 与 `selftest-affixloot.ps1` 里的同名表**必须一致**。
- 池子 7 条 → 每档组合 `C(7,2..5)`；条目总数与文件大小由生成脚本每次重算，别在文档里写死（看 `selftest-affixloot.ps1` 的输出）。

为什么组合要构建期枚举、而不是像卡拉狄亚那样在附魔时现拼：见 §2。
组合数取决于每个组的可选池宽度——护甲 5 个组各有 24 条词缀，`C(24,5)=42504`，
所以 `affix_defs.xml` 里用 `pool="0"` 把护甲池压到 12 条（其余 12 条只能靠掉落/升档拿到）。
其它物品组的池宽度见 `ModuleData\affix_defs.xml` 的 `pool` 属性；条目总数与文件大小由生成脚本每次重算，不要在文档里写死（看 `affix_defs.xml` 与 `tools\selftest-affixloot.ps1` 的输出）。

---

## 2. 为什么词缀表要「构建期生成静态 XML」

因为 Coop 下**运行时 `new ItemModifier()` 会三重失败**：

1. Coop 给 `ItemModifier` 的构造器挂了补丁，服务端一 `new` 就被分配 `Created_<N>` 并改写 `StringId`，
   之后业务想写回自己的 id 会被 `MBObjectBase.StringId` 的 setter 补丁挡掉；
2. 客户端收到的是 `SkipConstructor` 新建的副本，**不会进 `MBObjectManager`**；
3. 库存/战利品/装备槽三条同步线全靠 `MBObjectManager.GetObject<ItemModifier>(id)` 反查，
   查不到就**静默变白板**；更糟的是服务端拿不到网络 handle 时整条库存增量都不发（商店"数量不动"）。
   而且 Coop 加入服务器时补登记 id 只扫 `ItemModifierGroup.ItemModifiers`，不在组里的 modifier 后加入的玩家永远拿不到。

所以词缀的 `ItemModifier` 全部由 `gen-modifiers.ps1` 在构建时从 `affix_defs.xml` 展开成
`ModuleData\affix_modifiers.xml`，游戏启动时按原版数据加载：id 定死、进 MBObjectManager、
按 `modifier_group` 挂进原版物品组、存档能反查、双端完全一致。

**组合词缀是同一个道理**：卡拉狄亚的附魔台允许玩家自选 2~6 条属性，它在附魔那一刻
`new ItemModifier()` 把数值拼进去——那正是上面三条会全部踩中的写法。我们的替代方案是
**把所有组合提前枚举成静态条目**，附魔台只负责"从表里挑一条现成的"。代价是表变大、
可选池必须有上限；换来的是双端一致、存档安全、零运行时创建。

### 材料为什么是"真物品"

碎片/宝石如果存在 `CampaignBehavior` 的字段里，Coop **不会同步第三方 behavior 的自定义字段**，
两个玩家看到的数量不同，"这次花的是谁的"就没法判。所以宝石做成 4 个真物品（`al_gem_1..4`），
拆装备、合成、附魔全是 `ItemRoster` 的增删，而 roster delta 本来就由 Coop 同步——
材料层**一行自定义网络代码都不用写**。

---

## 3. 构建与安装

```powershell
# 构建（会先跑 gen-modifiers.ps1 展开词缀表）
powershell -NoProfile -ExecutionPolicy Bypass -File mods\AffixLoot\build.ps1

# 或构建全部模组
powershell -NoProfile -ExecutionPolicy Bypass -File tools\build-all.ps1
```

产物：`mods\AffixLoot\stage\AffixLoot\`，整个目录拷到：

- 客户端：`...\Mount & Blade II Bannerlord\Modules\AffixLoot\`
- 服务端：`...\DedicatedServer\engine\Modules\AffixLoot\`

双端必须用**同一个包**（模块 id + 版本一致，否则 Coop 拒绝加入）。
`bin\Win64_Shipping_Client` 与 `bin\Win64_Shipping_Server` 里各有**两个** DLL：`AffixLoot.dll`（同一份）
和全仓共用的 `CoopSync.dll`（`libs\CoopSync`，六个模组双端装的是同一个文件，`build.ps1` 会自动拷）。

---

## 4. 配置

优先级：`CoopData\mod-config.json` 的 `affixLoot` 段 → `Modules\AffixLoot\ModuleData\affix_config.txt` → 内置默认值。
第一次启动发现没有 `affix_config.txt` 会自动生成一份带注释的默认配置。

| 键 | 默认 | 说明 |
|---|---|---|
| `market_enabled` | true | 城镇商店投放总开关 |
| `market_affix_chance` | 0.35 | 货架单件物品被换成词缀物品的概率 |
| `market_target_low/mid/high` | 2/4/6 | 低（<2000）/中（<5000）/高繁荣城镇的目标件数 |
| `market_max` | 8 | 单城词缀物品硬上限 |
| `min_item_value` | 120 | 低于这个价值的物品不上词缀 |
| `battle_enabled` | true | 战利品投放总开关 |
| `battle_affix_chance` | 0.30 | 单件战利品上词缀概率 |
| `battle_max` | 6 | 一场战斗最多几件 |
| `loot_per_body_max` | 1 | 每具尸体的期望战利品件数（1 = 原版口径，2 = 翻倍） |
| `loot_restore_player_share` | true | 联机下服务端 `ContributionToBattle=0` 时按人数把玩家补回战利品名单（补的权重同样吃流氓习气加成），并给玩家份额**保底 1 件/具**；关掉就完全回到原版口径 |
| `loot_value_cap` | 0 | 单件战利品价值上限（0 = 不限） |
| `defeat_gold_ratio` | 0.05 | 战败掉钱比例 |
| `defeat_gold_cap` | 0 | 掉钱上限（0 = 不限） |
| `arena_enabled` | true | 竞技场奖品 |
| `craft_enabled` / `craft_affix_chance` | true / 0.25 | 锻造 |
| `enemy_equipment_enabled` / `enemy_affix_chance` | true / 0.25 | 敌人装备 |
| `campaign_models_enabled` | true | 战役数值（B 层）总开关 |
| `player_only` | true | 战役数值只对玩家队伍生效 |
| `enchant_enabled` | true | 城镇/城堡菜单里的「去附魔台」入口 |
| `enchant_cost_gems` | 2 | 附魔一次消耗几颗同档宝石 |
| `enchant_upgrade_ratio` | 3 | 几颗同档宝石合成 1 颗高一档（下限 2） |
| `enchant_disenchant_yield` | 1 | 拆一件词缀装备给几颗同档宝石 |
| `name_color_enabled` | true | 物品名按档位染色（关掉就只剩前缀文字没有颜色） |
| `tooltip_enabled` | true | tooltip 补词缀信息 + 数值行的「（+N）」标注 |
| `debug_log` | false | 诊断日志 |

### 改词缀内容

只改 `mods\AffixLoot\ModuleTemplate\ModuleData\affix_defs.xml`，然后重新构建。
**构建脚本会校验"这个字段该物品组表达得出来吗"**：护甲只有 `armor`、弓没有 `armor`、
箭矢没有攻速……写错的字段不会报错，只会变成「有名字但没效果」的空词缀（早期就出现过：
护甲上的「韧性」给了 `hit_points`，而护甲根本没有耐久）。现在这种写法会直接让构建失败。
**已发布的词缀 id 不能改名**：存档里只记 modifier id，改名等于让旧档的词缀变白板。
要停用某条词缀，把它的 `weight` 设 0 或从 `groups` 里删掉。

---

## 5. 日志

`Modules\AffixLoot\affix_loot.log`（多开测试服可用环境变量 `AFFIXLOOT_LOG_DIR` 分流）。

关键行：

```
词缀表已加载: 词缀 63 条 × 稀有度 4 档 → 预计 ItemModifier 844 条, 物品组 20 个
[market] 达努斯提卡 补了 2 件词缀物品（现有 2 / 目标 4 / 上限 8）
[loot] 原版事件: 队伍=张三的部队(玩家) 是玩家队伍=True 名单件数=12
[loot] 结果(原版事件): 上词缀 3 件 / 候选 12 / 预算 6 / 概率 0.3 / 幸运 0.12 | 词缀侧统计: …
[loot] 玩家份额保底 1 件/具: 1 支玩家队伍（归一化后不足 1，Coop 的 RoundRandomized 会取整成 0）
[enchant] 准备发送一键分解请求（联机）
[enchant] 服务端回执: ok=True 一键分解 5 件 → 宝石 5 颗（神话 2 / 传说 3）
[enchant] 服务端拒绝 kind=enchant.upgrade req=… 原因=只能操作自己的队伍。
[arena] 张三 的冠军奖品: 神话的竞技场长剑（狂暴/神话）
[enemy] imperial_recruit 穿上了带词缀的装备（本场第 1 个）
```

排错先看：`找不到词缀 ItemModifier:`（说明 `affix_modifiers.xml` 没加载 → 检查 `SubModule.xml` 的
`ItemModifiers` 节点和模块目录里的文件）。

---

## 6. 离线自检（不启动游戏）

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-affixloot.ps1
```

验证：DLL 能加载、`affix_defs.xml` 能解析（63 条/4 档/20 组）、按 defs **独立推算**出应有的
全部 id（单条 844 + 组合 9205）并与生成的 `affix_modifiers.xml` 逐条比对（不是只比数量）、
每条 `modifier_group` 都带 `ItemModifierGroup.` 前缀且组名在原版 `item_modifiers_groups.xml` 里、
组合的数值不超上限、`AffixIds` 单条/组合 id 往返一致、`AffixCatalog.GetPool` 的池顺序与 defs 一致、
队伍上限 tooltip/硬上限、4 颗宝石物品齐全。

第 11 节还钉住这次重构的结构约束（详见 §8）：主 DLL 的引用表里没有 `Common`/`0Harmony`/`protobuf-net`/`CoopSync`；
`CoopBridge` 九个中间层类型都在、模组自己的 `Log`/`CoopConfig`/`HarmonyBridge`/`CoopNet` 已不存在；
`CoopLootHook` 与 `mods\AffixLoot.Coop\` 卫星目录**必须不存在**；`Models\BattleModels.cs` 里有
「玩家份额不足 1 件就抬到 1」的护栏且能由 `loot_restore_player_share` 关掉；`EnchantLogic` 的
`TryDisenchant/TryDisenchantAll/TryUpgrade` 存在且 `EnchantBehavior` 没有自己那套 `TakeGems`；
`Core\EnchantSync.cs` 里有四个 Kind 常量、`SyncKernel.On/Send/ResolveHeroId`、两段归属校验、
`lock` 串行化与 `req.Reply` 回执，且 `EnchantBehavior` 的四个操作都调 `EnchantSync.*` 而不是旧卫星入口。

---

## 7. 已知限制（v0.2）

1. **锻造在联机下只有本机生效**：打造是客户端行为，改本地队伍 roster 不会回传到服务端。
   要做成服务端权威，得走 Coop 的服务端请求通道（v0.3）。
2. **敌人装备各客户端可能不同**：每个客户端本地生成自己的小兵，词缀是本地摇的。
   只影响观感与本地伤害，不影响服务端结算的声望/战利品/伤亡。
3. **染色只在客户端做，而且只对 `TextWidget` 生效**：物品名是构建期写进 `ItemModifier.name` 的
   「稀有的锋锐长剑」这种格式，所有界面都能看到稀有度前缀；颜色由
   `Client\ItemNameColorPatch.cs` 给每个 `TextWidget` **克隆一份 Brush** 再改 `FontColor`
   （原始 Brush 存在 `ConditionalWeakTable` 里，列表行复用、换回无词条时还原）。
   3D 物品栏图标、`ItemImageIdentifier` 这类非文本控件不染色。
   `affix_defs.xml` 里的 `color` 字段是同一套色值的来源。
4. **不做战场内数值**（暴击/吸血/溅射/破盾）：那些要改 agent 级伤害模型，联机下不同步，
   等 v0.3 再评估。
5. 战役数值有硬上限（代码里 `CampaignBonus.Capped()`）：例如队伍上限最多 +250、
   工资降低最多 50%、队伍移速最多 +35%，避免 12 个装备位叠成负数或离谱数字。
   队伍上限是**按档位写死**的（`party_size="1,5,10,25"`，不走 scale 曲线，因为
   档位倍率算不出这种阶梯）：一件装备给 1 / 5 / 10 / 25，一个人最多 6 个位置
   （5 个护甲位 + 马具），神话满配 6 件 = 150，离 250 的硬上限还有余量。

### 附魔台（v0.2 新增，联机为服务端权威）

> **联机下会走网络，而且只走 C 命令车道（四个 kind）**：客户端选完**只发命令、不改本地**，服务端校验归属后在
> `lock` 里一次性提交，再由 Coop 的 `ItemRoster` 同步广播；回执到达后客户端才刷新界面、弹提示。
> 客户端直接改 `ItemRoster` 是不行的——Coop 对已注册 roster 在客户端只改本机、不发网络
> （`Client changed managed AddToCounts`），会复制/回滚。
>
> - 程序集只有一个 `AffixLoot.dll`，**零 Coop 依赖**（不能引用 `Common.dll`：模块加载时的类型扫描
>   早于 Coop 的程序集解析器，一引用就 `Could not load file or assembly 'Common'` 整模块加载失败）。
>   跨端消息走全仓共用的 `CoopSync.SyncEnvelope`（`libs\CoopSync`，编成 `CoopSync.dll`，六个模组双端同装），
>   由 `SyncKernel` 在 `Common` 已加载后反射加载。**旧的 `mods\AffixLoot.Coop\` 卫星、
>   `Core\SatelliteBridge.cs`、`Core\AffixOp.cs`、`Core\NetLog.cs` 已删除**。
> - 四个 Kind 在 `Core\EnchantSync.cs`：`enchant.disenchant` / `enchant.disenchant_all` /
>   `enchant.upgrade` / `enchant.enchant`。消息体是同步内核的「长度:内容」二元组
>   （`SyncWriter` / `SyncReader`，`libs\CoopBridge\Sync\SyncValues.cs`），不是 protobuf。
> - **服务端不信客户端报的身份**：`SyncKernel.ResolveHeroId(req.Peer)` 拿 `NetPeer` 反查
>   `IPlayerManager.TryGetPlayer → player.HeroId`，再要求它等于请求里声明的队伍归属，最后验
>   英雄所在部队的队长（退回所有者）就是这个人——两段判定在 `EnchantSync.CheckActor` / `CheckPartyOwner`。
>   回执**单播**给发起人，不广播。
> - 单条消息最多带 **512 件**（`EnchantSync.MaxItemsPerRequest`）：要拆更多用「一键分解」，
>   那条命令**不带清单**，服务端自己扫背包。
> - 收发全部经 `SyncKernel`（`libs\CoopBridge\Sync\SyncKernel.cs`）：弱引用订阅、
>   `INetwork.SendAll` 在 0 个对端时静默丢弃、`INetwork` 每个会话重建，这三条坑在中间层统一挡掉。

- 入口是 `town` / `castle` 菜单里的一项「去附魔台」，点进去五项（分解词缀装备 / **一键分解全部** /
  合成宝石 / 附魔装备 / 离开），后续全走原版多选对话框与 `InformationManager.ShowInquiry` 确认框，
  **没有自绘 Gauntlet 页面**，也不依赖 UIExtenderEx。
- **一键分解全部**（2026-11-29）：把背包里**所有**带词缀的装备一次拆光（叠放的按件数算）。
  联机下走单独一条命令 `enchant.disenchant_all`：消息里**不带物品清单**，服务端自己扫玩家背包再执行，
  所以几百件也不会把消息撑大。原版多选弹窗只有一个底部按钮（另一个是右上角 X），
  塞不下并排的两个按钮，所以「一键」做成附魔台菜单里紧接着「分解词缀装备」的第二项（点一下 + 确认）。
- **列表不再截断**：分解列表和附魔选装备列表以前写死 `elements.Count < 60`，背包一多就只显示前 60 件
  （看起来像"东西没列全"）；现在整包都列，可选数量上限也放开到列表长度，两个列表都开了搜索框
  （`MultiSelectionInquiryData` 的 `isSeachAvailable`）。
- 列表里的**悬停预览**（`Core\ItemPreview.cs`）：原版多选框的每一行本来就有图标位
  （`InquiryElement.ImageIdentifier` → prefab 的 `ImageIdentifierWidget`）和悬停提示位
  （`InquiryElement.Hint` → `HintWidget`），所以把物品图标挂上、把「基础物品 + 类型 + 带词缀增量的
  数值 + 词缀列表 + 价值/重量 + 这一行要做什么」拼成多行文字塞进 Hint 就行，同样不用自绘控件。
  数值用 `EquipmentElement.GetModified*`，和人物界面同口径。
- **单机/联机只差一步 roster 适配**：分解、一键分解、合成宝石、附魔四件事的核心逻辑都在
  `Core\EnchantLogic.cs`（`TryDisenchant` / `TryDisenchantAll` / `TryUpgrade` / `Enchant`），
  `Behaviors\EnchantBehavior.cs` 只负责菜单、提示、以及"单机直接调 / 联机发命令"的分流
  （联机下它**不写本地**，等服务端回执才刷新界面，见 `Core\EnchantSync.cs`）。
  **每一条都是先全量校验、再一次性提交**：包里有一件已经卖掉、叠放数量不够、宝石不够，
  都会在动手之前返回错误文本，不会出现"拆到一半停下"的半成品状态（v0.2 早期的
  `Disenchant` 是边遍历边 `AddToCounts`，中途失败就只拆了一部分）。
- 没做"自命名词缀"：`ItemModifier.name` 是共享的静态字段，改名字会让双端所有同 id 物品一起变，
  而且两边名字还不一样。名字固定由构建期生成（「神话的坚固·护体·统御·疾行·生还」）。
- 护甲池只放 12 条（`pool="0"` 挡掉 12 条），所以附魔台做不出"节制/远望/练兵"这类词缀，
  它们只能靠掉落或升档拿到。

---

## 8. 同步层重设计（2026-12）

### 8.1 基础设施仍然只有 `libs\CoopBridge`

模组自己的基础设施全部删掉，改用源码级编进来的 `libs\CoopBridge`（同一份 DLL 里 `internal` 直接可用）：

| 旧文件（已删） | 现在用 |
|---|---|
| `Core\Log.cs` | `CoopBridge.Log`（`Log.Init("AffixLoot", Paths.LogFile("affix_loot.log", "AFFIXLOOT"), false)`） |
| `Core\CoopConfig.cs` | `CoopBridge.Cfg`（`Cfg.Load("affixLoot", ModuleData\affix_config.txt)`，段缺失自动退回文本配置） |
| `Harmony\HarmonyBridge.cs` | `CoopBridge.HarmonyHost`（`Ensure()` / `Create(id)` → `HarmonyHandle.Patch`） |
| `Core\CoopNet.cs` + `Core\SatelliteBridge.cs` + 卫星 `AffixLoot.Coop` | `libs\CoopBridge\Sync` 的 `SyncKernel`（消息是 `libs\CoopSync` 的 `CoopSync.SyncEnvelope`，反射加载） |
| `Log` 里的 `ModPaths` | `Core\ModPaths.cs`（`ModuleRoot` 取 `Paths.ModuleRoot`） |

### 8.2 卫星整条删除，附魔台改走 C 命令

删掉的（整目录/整文件，`tools\selftest-affixloot.ps1` 会用 `GetType` 与目录存在性反证它们真的没了）：

- `mods\AffixLoot.Coop\`（`CoopBridge.cs` / `TypeRegistration.cs` / `CoopProbe.cs` / `AffixLoot.Coop.csproj`）；
- `Core\SatelliteBridge.cs`、`Core\AffixOp.cs`、`Core\NetLog.cs`、`Behaviors\CoopLootHook.cs`。

替换它的是 `Core\EnchantSync.cs`：四个 Kind（`enchant.disenchant` / `enchant.disenchant_all` /
`enchant.upgrade` / `enchant.enchant`），客户端 `Behaviors\EnchantBehavior.cs` 只发命令、**不乐观写**，
回执到了才刷新界面；服务端在 `lock`（`CommitGate`）里**先全量校验、再一次性提交**，
归属由 `SyncKernel.ResolveHeroId(peer)` 解析后再比一次队伍队长。单次最多 512 件。

### 8.3 战利品回到唯一一条来源

`Behaviors\BattleLootBehavior.cs` 订阅原版 `CampaignEvents.OnCollectLootItems`，由
`MapEventResultsInterface.LootDefeatedPartyItems` 在 `:536` / `:540` 派发
（`reference\BannerlordCoop\source\GameInterface\Services\MapEvents\Interfaces\MapEventResultsInterface.cs`）。
旧的 `CoopLootHook` 给 `LootDefeatedPartyCasualties` 与 `LootDefeatedPartyItems` 各挂一个后置，
同一份 roster 会被**挂两遍词缀**（同一件装备上叠两层、数值翻倍），所以那条路整条删掉，
而不是留着「兜底」。

### 8.4 顺带留下的两个教训

1. **玩家战利品份额算成 0 件**：Coop 把 `GetLootCasualtyChances` 的返回值当「每具尸体给几件」用
   （`MBRandom.RoundRandomized(占比)`），而归一化后的占比通常 < 0.5 → 恒 0 件。
   `Models\BattleModels.cs` 里对每支玩家队伍做「不足 1 件就抬到 1」的保底（开关
   `loot_restore_player_share`）。
2. **附魔台以前有两套实现**：`Behaviors\EnchantBehavior.cs` 里的 `TakeGems`/`AddGems`/`CountGems`/
   `RarityOf` 私有副本与第二套 `ApplyEnchant` 全部删掉，统一走 `Core\EnchantLogic.cs` 的
   `TryDisenchant` / `TryDisenchantAll` / `TryUpgrade` / `Enchant`：**先只读校验全部，再一次性提交**，
   中途任何一件不合法都返回错误文本且 roster 不动。

---

## 9. Open Source Armory（OSA）可选兼容

OSA 是独立前置内容包，**不进 AffixLoot 的源码、stage 或 dist，也不复制它的模型/材质**。
`Core\OsaCompatibility.cs` 只读取 OSA 自己的 `SubModule.xml` 和它声明的 `Items` XML；
AffixLoot 不引用 OSA 程序集，`SubModule.xml` 也没有 OSA 硬依赖，没装 OSA 时原功能照常运行。

移植源包使用本地的 **OSA 2.1.0 三主包**，运行目标仍是 **Bannerlord 1.4.8 + Coop 0.1.7**。
作者只支持 1.5.x 是风险说明，不是回退移植的否决条件。三模块在客户端与服务器保持同版本、同数据，
加载顺序放在原版模块之后、AffixLoot 之前；首次接入使用新档，不要在线上存档上边玩边换 OSA 版本。

当前离线核查结果：实际存在的 Items / CraftingPieces XML 均通过 1.4.8 原版 XSD；物品类型、
武器类别、物品使用集等引用未发现旧版缺项，三主包 DLL 只有初始化提示逻辑。当前 Weaponry 包仍缺
它声明的物品合并、锻造模板与武器描述三个 XSLT，作者也说明 2.1.0 使用 1.5.0 原生资源。因此，
适配层只补这些实际缺失项并按加载结果处理资源依赖，**不重打 OSA 整包**；双端冒烟完成前不宣称已经可运行。

### 为什么不用逐件做适配表

`AffixCatalog.ResolveGroup` 先读物品自己的 `ItemModifierGroup`，没有已识别的组再按原生
`ItemObject.ItemTypeEnum` 回退。因此 OSA 的护甲、武器、盾牌、投掷物、马与马具都走现有词缀池，
**不需要把 OSA 物品 id 抄进 AffixLoot，也不需要新增同步消息**。

随机投放仍服从现有规则：`NotMerchandise` 与低于 `min_item_value` 的物品不会随机上词缀；
附魔台走 `TryGetPool`，不经过这两个随机投放门槛。OSA 默认只把物品投放到商店，不负责给 NPC 配装，
所以「兼容战斗战利品」是指 OSA 物品一旦进入战利品 roster 就能上词缀，**不是装上 OSA 后敌人就会掉它**。
要让敌人穿 OSA，另用兵种/装备投放模组；现有敌人装备补丁只给原装备加词缀。

### 启动审计

每次战役初始化完成后自动运行，无配置开关。日志按模块给出：版本、声明物品数、已加载数、
可随机上词缀数、非商品数、低于价值门槛数、无词缀组数，最后汇总词缀组分布：

```
[osa] OpenSourceArmory 版本=v2.1.0，Items 文件=…，声明物品=…，已加载=…，可随机上词缀=…，非商品=…，低于价值门槛=…，无词缀组=…
[osa] 已加载物品的词缀组分布: plate=…, sword=…, …
```

声明物品没进入 `MBObjectManager` 时会另写 warn 和最多 3 个示例 id，优先检查模块是否启用、
双端版本是否一致。缺物品 XML、XML 解析失败或审计自身异常只记日志，**不阻止战役启动**。
未安装 OSA 时只写一条 debug，不刷 warn。

`tools\selftest-affixloot.ps1` 会用临时虚拟模块验证 Items 路径、版本、重复 id 去重、缺文件与未安装分支，
并静态检查无 OSA 程序集引用、无硬依赖、初始化审计已接线。它不能替代真实 OSA 包的双端冒烟。
