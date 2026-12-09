# LivingCharacters

PM 核心模型的 Coop 移植：服务端性格 + 成对记忆 + 目标评分 + 战术建议，客户端带百科「人格倾向」区块与读档 `GameTexts` 兜底。原 WarCouncil 已并入本模组。对话层（目前一条「提亲」）也在本模组，机制仍由 CoopFamily 提供。

## 构建与部署

```powershell
powershell -File tools\build-all.ps1
powershell -File mods\LivingCharacters\build.ps1
```

产物 `stage\LivingCharacters\`，整个目录复制到 `DedicatedServer\engine\Modules\LivingCharacters\`；客户端要进服再复制一份到 `Mount & Blade II Bannerlord\Modules\LivingCharacters\`。两端模块 id + 版本必须一致。单目标 `netstandard2.0`，**双端同一份 DLL**，运行时用 `CoopBridge.Env.IsServer` 分流（服务端不建客户端安装表）。每个 `bin\Win64_Shipping_*` 里三个 DLL：

| 文件 | 作用 |
|---|---|
| `LivingCharacters.dll` | 主模块。**不引用任何 Coop 类型**（也不引用 Common / protobuf-net / 0Harmony）；跨端一律经 `Sync\LcSync.cs` 调 `SyncKernel` |
| `CoopSync.dll` | 全仓共用的 `CoopSync.SyncEnvelope`（`libs\CoopSync`），六个模组双端装同一份 |

旧的 `LivingCharacters.Ipc` 卫星与 `IpcBridge` 反射桥已于 2026-12 删除：主 DLL 里只要有 `: Common.Messaging.IMessage`，就会在 Coop 的 `Common` 未载入时抛 `ReflectionTypeLoadException`，所以跨端改走 `SyncKernel` + `CoopSync.dll`，不再 `Assembly.LoadFrom`。

## 配置

`CoopData\mod-config.json` 的 `livingCharacters` 段（可选，缺键取默认值）：

```jsonc
"livingCharacters": {
  "enable": true, "personality_enable": true, "memory_enable": true, "ai_enable": true,
  "ai_tactics": true, "ai_tactics_caution": 0.3, "ai_weight": 0.10,
  "personality_weight": 1.0, "ai_max_delta": 2.5, "max_records": 10000, "debug_log": false, "legacy_save_rescue": false,
  "ai_war": true, "ai_peace": true, "ai_join": true, "ai_relation": true, "ai_army_ban": false,
  "ai_alliance": true, "ai_trade": true, "ai_vote": true, "ai_battle": true, "ai_troop_growth": true,
  "ai_wage": true, "ai_size_limit": true, "ai_influence_cost": true,
  "ai_drive": true, "ai_drive_per_hour": 3, "ai_drive_move": true,
  "ai_drive_reinforce": true, "ai_drive_revenge": true,
  "revenge_oath": true, "ai_battle_stance": true,
  "ai_war_exhaustion": true, "ai_war_exhaustion_scale": 0.5,
  "guard_game_texts": true, "guard_find_text": false, "encyclopedia_section": true, "encyclopedia_events": true, "show_numbers": true
}
```

同段还有 `ai_tactics_no_chase` / `ai_tactics_defend` / `ai_tactics_siege`、`ai_third_party`、`ai_third_party_radius`（PM 45）、`ai_third_party_max`（PM 6）、`ai_third_party_waves`（默认 1，PM 0）、`ai_third_party_skip_player_battle`、`max_war_exhaustion_buckets`（240）、`max_war_exhaustion_bytes`（20000）——后两个不在管理器 schema 里，需要时手改 json。`guard_find_text`（FindText 自愈钩）与 `legacy_save_rescue`（服务端老档溢出兜底）默认都关，只在排障时打开。旧 `warCouncil` 段仍可读取，新段有对应键时优先。键名与 `tools\manager\schema.json` 一一对应，改名会让管理器面板失效。

- `ai_enable` 是性格对 AI 的总开关（宣战/议和/投票/关系/战斗/工资/带兵/影响力/补兵）；`personality_enable` **不是**总开关，只管「行军目标评分」里的性格项与百科分区。
- `ai_weight`（0.10）：记忆好感对目标评分的强度，`mod = (1 - ai_weight × 好感) × 性格项`，设 0 断开这条系数链。`personality_weight`（1.0）：按 `1 + (PM 系数 - 1) × weight` 等比缩偏离量，0 = 全关，不改公式形状。`ai_max_delta`（2.5）：安全上限，最终乘数收口在 `1 ± ai_max_delta`，比 PM 最宽的劫掠档略紧。
- `ai_army_ban`（默认关）：越线项，性格不情愿的领主被直接否决拉军团（bool 翻转，不是系数）。`ai_drive`（默认开）是另一个越线项：替 AI 下命令。`ai_war_exhaustion_scale`（0.5）只改累积速度不改效果，`<= 0` 停用累积；`ai_war_exhaustion=false` 时连状态都不记。`guard_game_texts` / `guard_find_text` / `encyclopedia_section` / `encyclopedia_events` / `show_numbers` 仅客户端生效；`legacy_save_rescue` 仅服务端生效。

## 性格如何影响 NPC 行为

服务端专属（`Server\**` 每个入口先判 `Env.IsServer`），公式集中在 `PersonalityModifiers.cs`（双端共用，客户端拿它显示「决策倾向」）。**系数照抄 PersonalityMatters（PM）：每个方法的注释写了 PM 出处、公式与 clamp 区间**，改数值只改 `PersonalityModifiers` 里的常数。两层：10 维向量（`Personality.cs`）→ 各决策域乘数；组合人格（`PersonalityCombos.cs`，PM 的 `TraitCombinationSystem`）→ 15 种原型聚合成 `CombatBonus` / `DefenseBonus`（`1 + Σ`，clamp [0.5, 2]，只加不减）。

| 决策域 | 挂的原版方法 |
|---|---|
| 宣战 / 议和 / 投靠王国 / 人际好感 | `DiplomacyModel` 的 `GetScoreOfDeclaringWar` / `GetScoreOfDeclaringPeaceForClan` / `GetScoreOfClanToJoinKingdom` / `GetRelationIncreaseFactor` |
| 围城 / 劫掠 / 守城 / 巡逻 | `TargetScore...GetTargetScoreForFaction`（Besieger / Raider / Defender）、`CalculateOffensive|DefensivePatrollingScoreForSettlement` |
| 拉军团（越线） | `ArmyManagementCalculationModel.CanLordCreateArmy`（`< 0.7` 直接否决） |
| 结盟 / 盟友叫战 / 贸易协定 | `AllianceModel.GetSupportScoreOfStartingAllianceForClan` / `AllianceModel.GetScoreOfJoiningWar` / `TradeAgreementModel.GetScoreOfStartingTradeAgreement`——**加分**（±25 / ±18 / ±20 分），不是乘数 |
| 王国投票 | 所有 `KingdomDecision` 子类的 `DetermineSupport` |
| 自动战斗 | `CombatSimulationModel.GetBattleAdvantage`（攻方地形项用 `Ambush`、守方用 `SiegeCommand`） |
| AI 补兵 | `MobilePartyTrainingBehavior.OnDailyTickParty` |
| 工资 / 带兵上限 / 军团影响力（**双端**） | `PartyWageModel.GetTotalWage` / `PartySizeLimitModel.GetPartyMemberSizeLimit` / `ArmyManagementCalculationModel.CalculatePartyInfluenceCost` |

标「双端」的三个必须服务端和客户端都挂同一份代码（`ModelPostfixes.cs`），否则界面显示值和实际扣除对不上。

### 驱动：替 AI 下命令（`ai_drive`）

追击宿敌、扑杀弱敌改 AI 决策（后置 `MobilePartyAIModel.GetBestInitiativeBehavior`，`out AiBehavior` 换成 `EngageParty`；这两档原版拿活对象导航，不吃旧坐标）。驰援友军、回防老家在 `CampaignEvents.HourlyTickEvent` → `PersonalityDrivePatch.OnHourlyTick` 里自己下移动令，**不能**放决策后置：`MobilePartyAi.GetBehaviors` 在调模型之前就把 `bestTargetPoint = TargetPosition` 存成局部变量，它的 switch 没有 `GoToPoint` 分支、`GoToSettlement` 只在已在该城时刷新坐标，于是 `UpdateBehavior` 用旧坐标 `SetNavigationModePoint` 把 `SetMove*` 冲掉，部队原地卡住。

- 驰援友军：`pm_chivalrous` 或 忠诚 ≥ 0.5，半径 60 内有同阵营部队正在打 → `SetMoveGoToPoint`。PM 的 `Evaluate` 只要忠诚 > 0.35，但 `CanDrive` 还要求强度 ≥ 0.5（强度 = `max(侠义?0.8:0, 忠诚)`），所以不带侠义特质时真正门槛是忠诚 ≥ 0.5。
- 追击宿敌：`pm_vengeful` 或 好战 > 0.45，半径 50 内有「交战方 + 自己记过他仇」的领主 → `EngageParty`。判据是记忆层 `GetHarm`（只算负记录、只取衰减值）。
- 扑弱小：好战 > 0.50 或劫掠 > 0.40，半径 80（PM 是 45）内有战力 <70% 的敌队 → `EngageParty`。
- 回防老家：守成 > 0.45，老家是自家的、离家 > 30、**老家没被围** → `SetMoveGoToSettlement`。「离家 > 30」是触发条件，「老家被围」是排除条件。

三条防呆：同目标去重（已在朝那个城/点走就不重下，重下会重置路径）；同介质才下（1.4.8 有海战：陆上部队不往海上坐标下，海上部队只回有港口的城）；商队 / 村民 / 民兵 / 守军不驱动。限流照抄 PM：每游戏小时最多 `ai_drive_per_hour` 支，同一支部队 6 游戏小时只驱动一次。

### 第三方介入（`ai_third_party`）

PM `GrudgeBattleBehavior.ProcessThirdPartyInterventions` 的移植。战斗开场扫一次（主口 Harmony 后置 `MapEvent.Initialize`，兜底口 `CampaignEvents.MapEventStarted`，用 `BattleId` 去重），半径内的第三方部队逐支按性格掷一次态度，被选中的当场开进战场。命中顺序（先命中先生效，阈值与 PM 出处见 `PersonalityModifiers.DecideThirdParty` 的注释）：绕道而逃 → 背刺倒戈 → 复仇攻击 → 增援恩人 → 侠义相助 → 间谍渗透 → 趁火打劫 → 观望。

- 执行 = `SetMoveEngageParty(对面队长部队)` + `ApplyPersonalityStance` + 士气（增援 +8 / 侠义 +10 / 复仇 +6 / 间谍 +3 / 打劫 −5 下令时结算；倒戈 −12、被辜负方 −15 到场后结算，PM 原表数值不变）。每场最多 `ai_third_party_max` 支。
- 掷骰用「战斗 id + 部队 id」派生的确定性伪随机，不扰动 `MBRandom` 全局流（Coop 双端都在跑原版 AI）；下令前先问 `MapEvent.CanPartyJoinBattle`，站不上队直接跳过并记 `[tp] 无法站队`。
- Coop 里战斗期间时间照走，下令到进场隔着几个游戏小时，由「在飞订单」盯着：进场 `[tp] 应验`、移动令被 AI 换掉 `[tp] 补令`（最多 2 次）、48 小时没到 `[tp] 夭折`；战斗还活着又有部队进场时允许第二波补扫（`ai_third_party_waves`）。非背刺介入在下令时写记忆（`tp_reinforce` / `tp_chivalry` / `tp_revenge` / `tp_spy` / `tp_loot`），`tp_betray` 等实际到场后写入，被背刺者够分量才当场触发复仇誓言。

### 性格世界种子与战报

`PersonalityState.cs`：**服务端权威、每战役一份、双端本地复算**。新战役服务端在 `OnNewGameCreated` 用 `RandomNumberGenerator` 生成一次非零 64 位种子；旧存档缺字段时明确走 Legacy（键材料是原始 `heroId`，新档是 `LCPS1|<seed>|<heroId>`）。存档只写 `LC_PersonalityMode` / `LC_PersonalitySeed`（16 位十六进制）/ `LC_PersonalityVersion`。客户端 pending 时每 2 秒限频发 `PersonalitySeedRequest`，服务端就绪才按 peer 回 `PersonalitySeedResponse`；无效种子 / 未知模式 / 算法版本被明确拒绝并保持 pending，不静默回退。等待期间百科显示「等待服务端同步…」，服务端 AI 补丁也等状态就绪后再装。

性格驱动的关键行为走原版大地图左下角消息区。服务端 `CharacterActionBroadcast` 只发 `Kind + ActorId + TargetId + ExtraId + PlaceId`，客户端在游戏线程查本地名字、拼中文并整句着色。播报时机：追击宿敌 / 扑杀弱敌在 AI 行为被改写时；驰援 / 回防在移动令实际下达时；第三方介入统一等订单「应验」且实际站队等于预期后。按本地玩家势力过滤（发起者 / 目标 / 第三方 / 回防据点任一方属本势力、交战势力或同盟势力才保留），各客户端独立完成。相同五字段事件 12 秒去重，相关战报每 1.8 秒至多一条，待播队列 32 条，溢出只丢表现层提示。跟随现有行为开关与 `enable`，无新增配置项。

## 记忆库存储（外部存储）

**记忆库不写进存档**：原版存档每个条目的长度是 int16（`TaleWorlds.SaveSystem.ArchiveSerializer.SerializeEntry` 里的 `WriteShort((short)entry.Data.Length)`），单个条目 ≥ 32768 字节时长度写成负数，读档时 `BinaryReader.ReadBytes(负数)` 抛 `OverflowException`，整份存档读不开。存档里只留 `LC_MemRef`（`LCS1|<base64 campaignId>|<rev>|<sha256>|<条数>|<字节数>`），正文落在 `CoopData\LivingCharacters\store\<campaign>\<rev>.lcmem`（UTF-8，表头 8 行 + 一行一条记录）。`LC_STORE_DIR` 可把 store 指到别处。

- 写：每次存档写一个新修订（`.tmp` + `File.Move` 原子替换），每个战役只留最近 24 个。写失败立即重试一次；仍失败则沿用上一次成功的引用继续写存档。
- 读：按 `rev` 找文件后重新算 SHA-256，与引用不符就拒绝（`why=摘要不符`）；摘要对得上再校验表头条数 vs 正文行数，不一致只 WARN 并以正文为准重建索引。
- 降级顺序：引用不可用 → 存档里旧的 `LC_Memory`（WARN，下次存档自动迁走）→ 都没有就保留内存现有内容 + WARN。任何一步失败都是响亮的 WARN，不会静默挂到错误的时间线。
- 同一份 int16 上限也管着厌战分桶（`LC_WarExhaustion`）：`Export()` 按 `max_war_exhaustion_buckets` / `max_war_exhaustion_bytes` 双上限裁剪，超限丢掉厌战值最低的桶并 WARN，`Import` 也收口。
- 回滚 backup1/backup2：那两个存档引用为空，走旧 `LC_Memory`，靠**旧存档抢救补丁**（`Server\SaveLoadShim.cs`，给 `BinaryReader.ReadBytes(int)` 挂前缀、负数长度 `+65536` 还原、只对坏条目生效）读回来；这个补丁现在默认关（`legacy_save_rescue`），只有确实读不动老档时才打开。存档拷到别的机器而 store 目录没跟过去：游戏照常进，记忆库为空 + WARN，把 store 一起拷过去即可恢复。
## 读档崩溃兜底（`guard_game_texts`）

客户端读档结束、创建地图界面时，`GameTexts` 可能正处在被 `Campaign.OnDestroy()` 清空还没补回来的窗口，原版 `CampaignUIHelper` 的静态构造撞上第一个 `GameTexts.FindText("str_party_morale")` → `TypeInitializationException` → 顶层 `0xE0434352`；该类型一旦失败就永久失败（CLR 不重跑静态构造）。`Client\GameTextsGuard.cs`（`Env.IsServer` 直接不装）：

1. `GameTexts.ClearInstance` 前缀返回 false 拦掉清空（清了也没意义，下一次 `Game.Initialize()` 会整个换掉）；该方法可能被内联，所以还要靠第 3 层。`Campaign.OnDestroy` 前缀记快照（前 5 次）+ 后置检查，文本表不可用就立刻重建。
2. 看门狗（每 0.5 秒）：健康判据是**真查一次文字**——`GameTexts.FindText("str_party_morale")` 既不抛异常也不返回 `ERROR: Text with id …`；坏了就重建（失败 5 秒后再试，最多 6 次）并打状态快照。字段非空不等于查得到文字（manager 可能是空壳）。
3. `WarmupCampaignUIHelper()`：只在文本表健康**且战役已经起来**时才提前跑静态构造，失败过不再重试；时机是 `OnGameStart`、`OnSessionLaunched`、看门狗每次健康检查通过时。`MapInfoVM..ctor` 前缀是最后一道：它的第一行就是 `CampaignUIHelper.GetDenarTooltip()`，前缀里先修文本表再预热。

`FindText` 前缀是可选的最后一道保险（`guard_find_text`，默认关）：只在发现文本表已被置空时重建，历史日志里命中 0 次。

## 对话层

只客户端编。所有对话从 `Dialogue\DialogueEntry.cs` 进：`Configure("lc")`（行 id 都是 `lc.*`）、统一标记 `◆ `（`Dialogue.Marker`）、`MeProvider`（Coop 下「我」走玩家表）。加一条新对话 = 在 `Dialogue\` 下新建 `XxxDialogue.cs` + 在 `RegisterAll()` 加一行。门槛不满足不再藏选项：`Targets` 是硬条件（不满足才不出现），`BlockedBy` 返回一句话就置灰并由原版 `ConversationSentence.HintText` 通道弹 tooltip。

机制在 CoopFamily（`mods\CoopFamily\DialogueApi.cs`，契约 v1：`LocalPlayer` / `CanOffer` / `BlockReason` / `StartBarter` / `Describe`），经 `Dialogue\CoopFamilyBridge.cs` 反射调用；两个模组之间没有项目引用，CoopFamily 没装只是没有提亲选项，对方版本低于 v1 会被版本敲门挡掉。Coop 客户端 `MarriageAction` 会被硬拦，所以主路径发服务端命令，结局只显示中性的等待文案和服务端回执。

## 百科区块（`encyclopedia_section` / `encyclopedia_events`）

百科人物页在 1.4.8 是**生成式 prefab**，XML 与 `WidgetPrefab.LoadFrom` 都不参与，往 ViewModel 挂假属性也读不到，所以走「加载之后插控件」：`[▸] 人格倾向`（性情 + 组合人格 + 决策倾向 + 10 维数值）。「近期事件」不自己开分区，直接后置 `EncyclopediaHeroPageVM.Refresh()` 把自己实现的 `IEncyclopediaLog`（三成员接口，纯显示层，**不进存档、不进 Coop 同步**）按时间插进原版 `History`，排版 / 日期 / 分隔线 / 名字跳转全由原版模板负责（`Client\EncyclopediaHistoryPatch.cs`）。条目名字可点跳转用 `{=!}{A.LINK}…` + `StringHelpers.SetCharacterProperties`。注入钩子、原版分区控件、折叠交互、布局探针、文本兜底都在公共库 `libs\CoopUiExtender`（本模组只剩「登记分区 + 填行」），游戏或 Coop 更新导致 UI 内部变化时改那边；分区控件必须 `DoNotPassEventsToChildren = true`，否则点击被标题/横线吃掉。插入 1.5 秒后打布局探针，两次都不正常就退回 `Client\EncyclopediaPatch.cs` 的纯文本追加。

事件数据：客户端 `MemoryStore` 只有本机观察到的事，「某人的全部事件」必须问服务端。通道是 `SyncKernel` 的 C 车道（kind `lc.events.get`，实现 `Sync\LcSync.cs`）：客户端按英雄 10 秒节流发请求，服务端在游戏线程交给 `HeroEventsLines.BuildLines(heroId, 20, out total)` 去重后把整包行塞进回执负载。**句子在客户端拼**：服务端只发结构化行 `@1|kind|actorId|targetId|objectId|victimId|兜底`，客户端用自己的语言查名字再拼（专用服务器没有中文语言包，拼进去就翻不了）。回执在游戏线程解包后只写缓存，tick 里 `LcSync.TryGet` 再刷 UI。

这一层只补原版没有的事件：原版日志表里本来就有 `DefeatCharacterLogEntry` / `CharacterMarriedLogEntry` / `EndCaptivityLogEntry` / `ChangeSettlementOwnerLogEntry`，所以 `HeroEventsLines.Resolve` 对 `battle` / `marriage` / `released` / `fief` 直接返回 false（记忆照存、行为照用，只是不显示），`kin_executed` 在看凶手那一页时也不显示。现在补的是掠村 / 亲属被处决 / 复仇誓言 / 第三方介入；去重键用「解出来的方向」而不是原始 observer/subject。

## 已搬到 MultipleFix

家族界面「改外观 / 洗点」两个按钮连同捏脸补丁、`appearance.set` / `perk.reset` 两条命令，以及 `equip.set`、装备编码、客户端提交、服务端归属校验和装备防吞，统一在 `mods\MultipleFix`（`appearance_enable` / `perk_reset_enable` 也搬到 `mod-config.json` 的 `multipleFix` 段）。本模组不再注册这些命令、不再装对应补丁，避免双模组重复处理同一个 `SyncEnvelope`；`LivingCharacters.log` 里不会再有 `[appearance]` / `[perkreset]` 行。细节见 `mods\MultipleFix\docs\家族界面.md` 与 `mods\MultipleFix\docs\装备.md`。迁移必须双端同时换。

## 自检

- `tools\selftest-lctactics.ps1`（真实 `PartyThinkParams` 改分、四条战术规则与边界、旧配置迁移、人格驱动仍可明确越权）、`tools\selftest-lcai.ps1`（原版决策方法还在、返回类型没变；系数落在 PM 的 clamp 区间内、`personality_weight=0` 恒为 1.0；第三方介入 8 档动作与优先级）。
- `tools\selftest-lcwire.ps1`（`TryPatch` 点名的后置方法确实存在、tag 不重复、`Config` 键集合 == 管理器 schema 键集合）——**改任何 Harmony 目标名或配置键后跑一次**。
- `tools\selftest-lcsection.ps1`（`LoadMovieAux` 后置已挂、原版分区控件可反射解析、两个分区已登记）、`tools\selftest-lcipc.ps1`（主 DLL 无 Coop 依赖；消息可序列化，订阅→缓存→Drain 链路可用，行为包只消费一次，战报文案与势力过滤齐全）、`tools\selftest-lcseed.ps1`（旧档 StringId 结果不变、pending 不冒用旧算法、同种子双端一致、异种子隔离、读档恢复、坏数据拒绝）。
- `tools\selftest-lcguard.ps1`（GameTexts 兜底补丁挂在预期方法上，用 `powershell -NoProfile -ExecutionPolicy Bypass -File` 跑）、`tools\selftest-sync.ps1 -Module LivingCharacters`（双端 `CoopSync.dll` 同一份、`SyncEnvelope` 字段形状、往返、`SyncKernel` 入口齐全，见 `libs\CoopBridge\Sync\SyncKernel.cs`）。

进游戏：在 `CoopData` 放一个空文件 `LivingCharacters.selftest`，进战役后自动运行并改名为 `.done`。测试服（`tools\testserver`）默认把 `COOP_DATA_DIR` 指到用户 CoopData，需要显式覆盖：

```powershell
$env:LC_DATA_DIR = "<repo>\_build\testserver\data"
$env:LC_LOG_DIR  = "<repo>\_build\testserver\run"
```

日志 `CoopData\LivingCharacters.log`，标签前缀：`[ai]`（驱动与性格挂点）、`[tp]`（第三方介入）、`[ipc]` / `[events]`（消息通道）、`[ui]`（百科区块与探针）、`[dlg]` / `[api]`（对话层）、`[store]` / `[save]` / `[saveload]`（记忆库外部存储）、`[perf]`（性格计算计量）。

## 已知限制

- 双端必须一起更新本模组 DLL：旧 IPC 缺少新消息/方法时不会兼容混用；服务端不重启就没有 `HeroEventsServer`，这时百科只显示本地记忆（日志有 `[events] 事件请求没发出去` 或没有回包）。
- 唯一需要真人客户端复核的一处：玩家正在打的那场如果第三方半路杀进来，要靠 Coop 把新部队加进正在跑的 Mission；真出问题就打开 `ai_third_party_skip_player_battle`。
- 间谍渗透只有随机站队、+3 士气和一条记忆，没有情报/破坏/揭露链。
- 性格触发层的完整清单（PM 里我们还没搬的处决/释放战俘、劫掠型领主袭商队等）没有对照表。
- 不做：血仇、私仇、婚姻态度、Mission 内行为、服务端权威对话。
