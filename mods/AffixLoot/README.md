# AffixLoot —— 词缀战利品（Coop）

给 **Bannerlord v1.4.8 + Bannerlord Coop v0.1.7** 用的「词缀 + 真实战利品」模组。
商店货架、战斗战利品、竞技场奖品、打造装备、敌人装备都可能带词缀；词缀只加**数值**和**售价**。

- 版本 **0.2.1**；模块 id `AffixLoot`（客户端 `Modules\AffixLoot\`，服务端 `engine\Modules\AffixLoot\`）
- 单目标 `netstandard2.0`，**双端同一份 DLL**；Coop 校验模块 id + 版本，双端必须用同一个包
- 不引用 0Harmony / ButterLib / MCM：Harmony 走反射用 Coop 已加载的那一份
- 零 Coop 依赖（不能引用 `Common.dll`：模块加载早于 Coop 的程序集解析器，一引用就整模块加载失败）；跨端消息走 `libs\CoopSync` 的 `CoopSync.SyncEnvelope`

## 1. 功能

| 子系统 | 行为 |
|---|---|
| 词缀表 / 组合词缀 | `ModuleData\affix_defs.xml` 的词缀与稀有度，由 `gen-modifiers.ps1` 展开成静态 `ItemModifier`（`affix_modifiers.xml`）；组合词缀是构建期枚举的「多条词缀叠进同一个 modifier」静态条目，只由附魔台产出 |
| 附魔台 | 城镇/城堡菜单「去附魔台」：拆词缀装备换宝石 → 3 颗同档合 1 颗高一档 → 消耗宝石打组合词缀 |
| 物品数值 / 金额 | 伤害/攻速/弹速/护甲/耐久/弹药，马的速度/操控/冲锋/生命（倍率），全走原版 `ItemModifier`，零补丁；每档一个 `price_factor` 抬卖价，物品名自带前缀（构建期写进 `ItemModifier.name`） |
| 战役数值（B 层） | 19 项：队伍上限/俘虏上限/负重/士气/生命上限/队伍移速/工资降低/治疗/食物/视野/战利品数量/品质/声望/影响力/练兵/招降/攻城器械/兵员存活/招募费 |
| 城镇商店 | 每日给货架补词缀物品，目标数按繁荣度分档，单城有硬上限 |
| 战斗战利品 / 战场遗迹 | 赢家战利品名单按概率换词缀，只给玩家队伍；战斗订阅原版 `CampaignEvents.OnCollectLootItems`（Coop 的 `MapEventResultsInterface.LootDefeatedPartyItems` 照样派发），1.5.7 战场遗迹通过 `BattleWreckageCampaignBehavior.AddLootedItem` 前置复用同一套 `battle_*` 配置与幸运加成 |
| 竞技场奖品 | 玩家夺冠时奖品换成词缀版（替掉原版发奖，不会发两件） |
| 锻造 | 单机玩家打造的装备按概率换词缀版；联机跳过 |
| 敌人装备 | 敌方小兵按概率穿词缀装备（各客户端本地生成） |
| 真实战利品规则 | 每尸件数、单件价值上限、战败掉钱比例/上限；联机补全的玩家份额照样吃流氓习气加成 |
| 物品名染色 / tooltip | 按档位染色（稀有蓝/史诗紫/传说橙/神话红），无词条不染色；tooltip 数值行后标出词缀贡献「臂防 6（+4）」（原版 `ModifierBonusText` 通道），底部补 `[传说] 锋锐·沉重` 与战役数值 |

每个部位能出哪些词缀、每条词缀在四个档位各是多少：读 `ModuleData\affix_defs.xml`。

### 稀有度阶梯

| 档 | 名称 | 物品名颜色 | 数值缩放 | 售价倍率 | 相对权重 | 组合条数 `pick` |
|---|---|---|---|---|---|---|
| 0 | 无词条 | 不染色 | — | ×1 | — | — |
| 1 | 稀有 | 蓝 `#4A90FF` | 1.00 | 1.30 | 200 | 2 |
| 2 | 史诗 | 紫 `#A855F7` | 1.50 | 1.90 | 45 | 3 |
| 3 | 传说 | 橙 `#F59E0B` | 3.00 | 3.10 | 6 | 4 |
| 4 | 神话 | 红 `#EF4444` | 5.00 | 5.00 | 0.5 | 5 |

权重是「已经摇到词缀之后」再选档位的相对值（合计 251.5）：稀有 ≈80%、史诗 ≈18%、传说 ≈2.4%、神话 ≈0.2%。
档位/倍率/权重/颜色全在 `ModuleData\affix_defs.xml`，改完重新构建。

组合 id 形如 `al_c_<物品组>_r<档>_<词缀1>_<词缀2>…`，词缀顺序固定按 `affix_defs.xml` 里的先后排
（例 `al_c_sword_r3_sharp_swift_sturdy_heavy`）。组合数值 = 各词缀数值相加后乘档位倍率，不封顶；
调强弱改 `affix_defs.xml` 的基础值或档位 `scale`，不要在生成脚本里夹上限（夹了之后「多叠一条」看不出提升）。
护甲池用 `pool="0"` 压到 12 条（其余只能靠掉落/升档拿到）；各组池宽度见 `affix_defs.xml` 的 `pool` 属性。

### 战旗编队光环（C 层）

原版战旗在 `banners.xml` 里没有 `modifier_group`，所以 `FallbackGroup(Banner)` 返回自建的逻辑组 `banner`。
生成的战旗 modifier 挂在原版没人用的 `ItemModifierGroup.companion` 上；`gen-modifiers.ps1` 的 `$groupAlias`
与 `tools\selftest-affixloot.ps1` 里的同名表必须一致。

- 只认**队长**（`Formation.Captain`）自己的旗：原版编队旗只从队长的旗槽来（`GeneralsAndCaptainsAssignmentLogic:262`），普通成员背的旗不参与，小旗 `RYB_small_*` 更不参与；一个编队一条光环，不叠加。
- `Models\FormationBannerAffixes.cs` 读队长 `Hero.BattleEquipment[EquipmentIndex.ExtraWeaponSlot]`（英雄 spawn 时旗已被清出 `SpawnEquipment`，战役侧是唯一还带 `ItemModifier` 的副本），非英雄队长才退回 `SpawnEquipment`；判旗按原版 `IsBannerItem && BannerComponent != null`。不再依赖 CoopBattleImmersion：关掉视觉模组，光环照样生效。
- `Models\FormationBannerAffixes.cs` 汇成加成（0.5 秒缓存，`Dictionary<int,…>` + `lock (Gate)`，键 `team.TeamIndex * 64 + (int)FormationIndex`），再由 `Models\AffixAgentStatCalculateModel.cs` / `Models\AffixAgentApplyDamageModel.cs` 两个**追加**模型叠加给该编队；非空光环一旦算出就钉在编队上，直到编队覆灭。
- 键一律用 int：`Formation.GetHashCode()` 读 `Team.TeamIndex` 且无 `Equals` 覆盖，编队重建 / `Team` 析构时当键会踩坏状态。
- 七条光环：齐射（编队远程伤害 + 弓箭/弩熟练度）、疾行（编队移速 + 骑术熟练度）、补给（编队箭矢/弩矢）、投矛（编队投掷物 + 投掷熟练度）、军威（编队减伤）、死战（编队生命）、破阵（编队单手/双手/长杆熟练度）。基础值写在 `affix_defs.xml` 的 `formation_*` 属性上（不进 `ItemModifier`，装备上表达不了），实得 = 基础值 × 档位倍率。
- 数值全走原版 `ExplainedNumber`，语义与 `BannerHelper.AddBannerEffectToStat` 一致；熟练度加在 `GetEffectiveSkill`，并在 `GetWeaponDamageMultiplier` 里按 `DefaultSkillEffects` 补一次「熟练度→伤害」差值（原版内部用 base 调用，光环穿不进去）。
- 战旗挂在武器装备位上，所以吃 `AffixTotals` 的 B 层汇总，附完魔装回身上即生效；只能手动附魔——`CanAffix` 挡掉 `Banner`，商店/战利品/锻造/敌人装备都不往战旗上生词缀。

## 2. 为什么词缀表必须构建期生成静态 XML

Coop 下运行时 `new ItemModifier()` 会三重失败：构造器补丁把服务端 new 出来的对象改成 `Created_<N>` 并挡住 `StringId` setter；客户端收到的是 `SkipConstructor` 副本，**不进 `MBObjectManager`**；库存/战利品/装备槽三条同步线全靠 `MBObjectManager.GetObject<ItemModifier>(id)` 反查，查不到就静默变白板，且 Coop 补登记 id 只扫 `ItemModifierGroup.ItemModifiers`。
所以词缀 modifier 全部由 `gen-modifiers.ps1` 从 `affix_defs.xml` 展开成 `ModuleData\affix_modifiers.xml`，游戏启动时按原版数据加载。组合词缀同理：附魔台只从预枚举的静态条目里挑，不现拼。

材料是真物品（`al_gem_1..4`）而不是 `CampaignBehavior` 字段：Coop 不同步第三方 behavior 的自定义字段，而 `ItemRoster` 的增删本来就由 Coop 同步，材料层不需要自定义网络代码。

## 3. 构建与安装

```powershell
# 构建（会先跑 gen-modifiers.ps1 展开词缀表）
powershell -NoProfile -ExecutionPolicy Bypass -File mods\AffixLoot\build.ps1

# 或构建全部模组
powershell -NoProfile -ExecutionPolicy Bypass -File tools\build-all.ps1
```

产物 `mods\AffixLoot\stage\AffixLoot\`，整目录拷到客户端 `...\Mount & Blade II Bannerlord\Modules\AffixLoot\` 或服务端 `...\DedicatedServer\engine\Modules\AffixLoot\`。
`bin\Win64_Shipping_Client` 与 `bin\Win64_Shipping_Server` 里各有两个 DLL：`AffixLoot.dll`（同一份）和全仓共用的 `CoopSync.dll`（`libs\CoopSync`，`build.ps1` 自动拷）。

## 4. 配置

优先级：`CoopData\mod-config.json` 的 `affixLoot` 段 → `Modules\AffixLoot\ModuleData\affix_config.txt` → 内置默认值；首次启动缺 `affix_config.txt` 会自动生成带注释的默认配置。

| 键 | 默认 | 说明 |
|---|---|---|
| `market_enabled` | true | 城镇商店投放总开关 |
| `market_affix_chance` | 0.35 | 货架单件换成词缀物品的概率 |
| `market_target_low` / `market_target_mid` / `market_target_high` | 2 / 4 / 6 | 低（<2000）/中（<5000）/高繁荣城镇的目标件数 |
| `market_max` | 8 | 单城词缀物品硬上限 |
| `min_item_value` | 120 | 低于这个价值的物品不上词缀 |
| `battle_enabled` / `battle_affix_chance` / `battle_max` | true / 0.30 / 6 | 战利品投放总开关 / 单件概率 / 一场最多几件 |
| `loot_per_body_max` | 1 | 玩家接收时每具尸体掉落的件数，由 `BattleLootCountPatch` 独立控制（1 = 原版口径） |
| `loot_restore_player_share` | true | 联机下服务端 `ContributionToBattle=0` 时按人数与流氓习气加成把玩家补回分配名单再归一化；关掉回到原版口径 |
| `loot_value_cap` | 0 | 单件战利品价值上限（0 = 不限） |
| `defeat_gold_ratio` / `defeat_gold_cap` | 0.05 / 0 | 战败掉钱比例 / 上限（0 = 不限） |
| `arena_enabled` / `craft_enabled` / `craft_affix_chance` / `enemy_equipment_enabled` / `enemy_affix_chance` | true / true / 0.25 / true / 0.25 | 竞技场奖品 / 锻造 / 敌人装备 |
| `campaign_models_enabled` / `player_only` | true / true | 战役数值（B 层）总开关 / 只对玩家队伍生效 |
| `enchant_enabled` | true | 城镇/城堡菜单里的「去附魔台」入口 |
| `enchant_cost_gems` | 2 | 附魔一次消耗几颗同档宝石 |
| `enchant_upgrade_ratio` | 3 | 几颗同档宝石合成 1 颗高一档（下限 2） |
| `enchant_disenchant_yield` | 1 | 拆一件词缀装备给几颗同档宝石 |
| `name_color_enabled` / `tooltip_enabled` / `debug_log` | true / true / false | 物品名按档位染色 / tooltip 补词缀信息与「（+N）」标注 / 诊断日志 |

改词缀内容只改 `mods\AffixLoot\ModuleTemplate\ModuleData\affix_defs.xml` 然后重新构建。构建脚本会校验字段该物品组能否表达（护甲只有 `armor`、弓没有 `armor`、箭矢没有攻速），写错直接构建失败。**已发布的词缀 id 不能改名**：存档只记 modifier id，改名等于旧档词缀变白板；要停用就把 `weight` 设 0 或从 `groups` 删掉。

## 5. 日志

`Modules\AffixLoot\affix_loot.log`（多开测试服用环境变量 `AFFIXLOOT_LOG_DIR` 分流）。
标签前缀：`[market]` 城镇补货、`[loot]` 战利品事件与结果、`[enchant]` 附魔台回执与拒绝、`[arena]` 竞技场奖品、`[enemy]` 敌人装备、`[banner-affix]` 编队光环 / 实测快照、`[osa]` OSA 审计、`[model]` 模型包装异常、`[patch]` 补丁挂载、`[ui]` tooltip、`[cfg]` 配置、`[totals]` 战役数值汇总、`[probe]` 静态表抽查、`[roster]` roster 替换、`[craft]` 锻造。

排错先看 `找不到词缀 ItemModifier:`（`affix_modifiers.xml` 没加载 → 检查 `SubModule.xml` 的 `ItemModifiers` 节点）。`[banner-affix]` 有光环时打 `编队光环 编队=N 来源=队长#索引(名字 战役装备) …`，没有时打 `编队 N 光环=空 编队无队长` / `队长#N(名字) 未装备旗` / `队长#N(名字) 的旗无词缀`。

## 6. 离线自检（不启动游戏）

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-affixloot.ps1
```

验证 DLL 能加载、`affix_defs.xml` 能解析、按 defs 独立推算全部单条与组合 id 并与 `affix_modifiers.xml` 逐条比对、每条 `modifier_group` 带 `ItemModifierGroup.` 前缀且组名在原版 `item_modifiers_groups.xml` 里、组合数值不超上限、`AffixIds` 单条/组合 id 往返一致、`AffixCatalog.GetPool` 池顺序与 defs 一致、队伍上限 tooltip/硬上限、4 颗宝石物品齐全。

## 7. 已知限制

1. **联机跳过锻造词缀**：Coop 服务端给实际打造者发白板，客户端本地替换无法可靠回传；恢复联机投放前必须接服务端权威打造结果。
2. **敌人装备各客户端可能不同**：只影响观感与本地伤害，不影响服务端结算的声望/战利品/伤亡。
3. **染色只在客户端、只对 `TextWidget` 生效**：`Client\ItemNameColorPatch.cs` 给每个 `TextWidget` 克隆一份 Brush 再改 `FontColor`（原 Brush 存 `ConditionalWeakTable`，列表行复用、换回无词条时还原）；3D 物品栏图标、`ItemImageIdentifier` 这类非文本控件不染色。
4. **不做战场内数值**（暴击/吸血/溅射/破盾）：要改 agent 级伤害模型，联机不同步。
5. **战役数值有硬上限**（`CampaignBonus.Capped()`）：队伍上限最多 +250、工资降低最多 50%、队伍移速最多 +35%。队伍上限按档位写死（`party_size="1,5,10,25"`，不走 scale 曲线），一个人最多 6 个位置（5 护甲位 + 马具），神话满配 6 件 = 150。
6. **不做自命名词缀**：`ItemModifier.name` 是共享静态字段，改名会让双端所有同 id 物品一起变。
7. **护甲池只放 12 条**（`pool="0"`），附魔台做不出被挡掉的那些词缀，只能靠掉落或升档拿到。
8. **附魔台不自绘 Gauntlet**：全走原版多选对话框与 `InformationManager.ShowInquiry`，不依赖 UIExtenderEx；一键分解做成菜单第二项，因为原版多选弹窗只有一个底部按钮。

### 附魔台同步（联机服务端权威）

- 四个 Kind 在 `Core\EnchantSync.cs`：`enchant.disenchant` / `enchant.disenchant_all` / `enchant.upgrade` / `enchant.enchant`；消息体是同步内核的「长度:内容」二元组（`SyncWriter` / `SyncReader`，`libs\CoopBridge\Sync\SyncValues.cs`），不是 protobuf；收发全部经 `SyncKernel`（`libs\CoopBridge\Sync\SyncKernel.cs`）。
- 客户端只发命令、**不写本地**：Coop 对已注册 roster 在客户端只改本机、不发网络，客户端自己改会复制/回滚。服务端在 `lock (CommitGate)` 里先全量校验再一次性提交，回执单播给发起人。
- 服务端不信客户端报的身份：`SyncKernel.ResolveHeroId(req.Peer)` 反查英雄，要求它等于请求声明的 `HeroId`，再验物品栏所属部队的队长（退回所有者）就是这个人（`EnchantSync.CheckActor` / `CheckPartyOwner`）。
- 单条消息最多 **512 件**（`EnchantSync.MaxItemsPerRequest`）；要拆更多用 `enchant.disenchant_all`，那条命令不带清单，服务端自己扫背包。
- 核心逻辑（`TryDisenchant` / `TryDisenchantAll` / `TryUpgrade` / `Enchant`）都在 `Core\EnchantLogic.cs`，每一条都先全量校验再一次性提交，中途不合法就返回错误文本且 roster 不动；`Behaviors\EnchantBehavior.cs` 只做菜单、提示与单机/联机分流。
- 悬停预览见 `Core\ItemPreview.cs`：用原版 `InquiryElement.ImageIdentifier`（图标）与 `InquiryElement.Hint`（提示），数值走 `EquipmentElement.GetModified*`。分配权重与件数分离：`GetLootCasualtyChances` 只归一化权重，`BattleLootCountPatch` 在原版与 Coop 的 `LootCasualtyCharacter` 入口单独设置每尸件数。

## 8. Open Source Armory（OSA）可选兼容

OSA 是独立前置内容包，不进 AffixLoot 的源码、stage 或 dist，也不复制它的模型/材质。`Core\OsaCompatibility.cs` 只读 OSA 自己的 `SubModule.xml` 与它声明的 `Items` XML；不引用 OSA 程序集，`SubModule.xml` 无 OSA 硬依赖，没装 OSA 时原功能照常运行。三模块在客户端与服务器保持同版本、同数据，加载顺序放在原版模块之后、AffixLoot 之前；首次接入用新档，不要在线上存档上边玩边换 OSA 版本。
`AffixCatalog.ResolveGroup` 先读物品自己的 `ItemModifierGroup`，没有已识别的组再按原生 `ItemObject.ItemTypeEnum` 回退，所以 OSA 物品不需要逐件适配表，也不需要新增同步消息。随机投放仍服从现有规则：`NotMerchandise` 与低于 `min_item_value` 的物品不会随机上词缀；附魔台走 `TryGetPool`，不经过这两个门槛。OSA 默认只把物品投放到商店，所以「兼容战斗战利品」是指 OSA 物品一旦进入战利品 roster 就能上词缀，**不是装上 OSA 后敌人就会掉它**；要让敌人穿 OSA 另用兵种/装备投放模组。
每次战役初始化完成后自动跑一次审计（无配置开关），按模块写版本、声明物品数、已加载数、可随机上词缀数、非商品数、低于价值门槛数、无词缀组数与词缀组分布；声明物品没进 `MBObjectManager` 时另写 warn 和最多 3 个示例 id。缺物品 XML、解析失败或审计自身异常只记日志，**不阻止战役启动**；未安装 OSA 只写一条 debug。
