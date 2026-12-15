# LivingCharacters

PM 核心模型的 Coop 移植：服务端性格 + 成对记忆 + 目标评分 + 战术建议，客户端带百科「人格倾向」区块与读档 `GameTexts` 兜底。原 WarCouncil 已并入本模组。对话层（领主对话统一入口「我有件事和你谈谈」，下挂提亲与送礼）也在本模组，机制仍由 CoopFamily 提供。

## 构建与部署

```powershell
powershell -File tools\build-all.ps1
powershell -File mods\LivingCharacters\build.ps1
```

产物 `stage\LivingCharacters\`，整个目录复制到 `DedicatedServer\engine\Modules\LivingCharacters\`；客户端要进服再复制一份到 `Mount & Blade II Bannerlord\Modules\LivingCharacters\`。两端模块 id + 版本必须一致。单目标 `netstandard2.0`，**双端同一份 DLL**，运行时用 `CoopBridge.Env.IsServer` 分流（服务端不建客户端安装表）。每个 `bin\Win64_Shipping_*` 里三个 DLL（客户端 `Win64_Shipping_Client` 额外多一个 `LivingCharacters.ClientUi.dll`，见下节）：

| 文件 | 作用 |
|---|---|
| `LivingCharacters.dll` | 主模块。**不引用任何 Coop 类型**（也不引用 Common / protobuf-net / 0Harmony）；跨端一律经 `Sync\LcSync.cs` 调 `SyncKernel` |
| `CoopSync.dll` | 全仓共用的 `CoopSync.SyncEnvelope`（`libs\CoopSync`），六个模组双端装同一份 |

旧的 `LivingCharacters.Ipc` 卫星与 `IpcBridge` 反射桥已于 2026-12 删除：主 DLL 里只要有 `: Common.Messaging.IMessage`，就会在 Coop 的 `Common` 未载入时抛 `ReflectionTypeLoadException`，所以跨端改走 `SyncKernel` + `CoopSync.dll`，不再 `Assembly.LoadFrom`。

## 客户端 UI 卫星（`ClientUi\`）

需要 `Bannerlord.UIExtenderEx` / `Bannerlord.Harmony` 的 UI 代码放在 `ClientUi\LivingCharacters.ClientUi.csproj`，编出 `LivingCharacters.ClientUi.dll`，**只拷进客户端的 `bin\Win64_Shipping_Client`**。`SubModule.xml` 里它的 `<SubModule>` 条目标了 `<Tag key="DedicatedServerType" value="none"/>`；服务器目录里没有这个文件，加载器直接跳过（2026-12-12 实测：起服无报错、主 DLL 正常）。

主 DLL 因此永远不引用 UIExtenderEx——它只有 Client 版，一旦被主 DLL 引用，服务端加载整个模块都会失败。

## 配置

`CoopData\mod-config.json` 的 `livingCharacters` 段（可选，缺键取默认值）：

```jsonc
"livingCharacters": {
  "enable": true, "personality_enable": true, "memory_enable": true, "ai_enable": true,
  "ai_tactics": true, "ai_tactics_caution": 0.3, "ai_weight": 0.10,
  "personality_weight": 1.0, "ai_max_delta": 2.5, "max_records": 10000, "debug_log": false,
  "ai_war": true, "ai_peace": true, "ai_join": true, "ai_relation": true, "ai_army_ban": false,
  "ai_alliance": true, "ai_trade": true, "ai_vote": true, "ai_battle": true, "ai_troop_growth": true,
  "ai_wage": true, "ai_size_limit": true, "ai_influence_cost": true,
  "ai_drive": true, "ai_drive_per_hour": 3, "ai_drive_move": true,
  "ai_drive_reinforce": true, "ai_drive_revenge": true,
  "revenge_oath": true, "ai_battle_stance": true,
  "ai_war_exhaustion": true, "ai_war_exhaustion_scale": 1.0,
  "ai_track": true, "ai_world_initiative": true, "ai_governance": true, "ai_honor_debt": true, "ai_generosity_gift": true, "gift_offer": true, "ai_notify": false,
  "ai_social_bonds": true, "ai_natural_relations": true, "ai_natural_relation_points_per_year": 6, "ai_admiration": true,
  "guard_game_texts": true, "guard_find_text": false, "encyclopedia_section": true, "encyclopedia_events": true, "show_numbers": true
}
```

同段还有 `ai_tactics_no_chase` / `ai_tactics_defend` / `ai_tactics_siege`、`ai_third_party`、`ai_third_party_radius`（PM 45）、`ai_third_party_max`（PM 6）、`ai_third_party_waves`（默认 1，PM 0）、`ai_third_party_skip_player_battle`、`max_war_exhaustion_buckets`（240）、`max_war_exhaustion_bytes`（20000）——后两个不在管理器 schema 里，需要时手改 json。`guard_find_text`（FindText 自愈钩）默认关，只在排障时打开。键名与 `tools\manager\schema.json` 一一对应，改名会让管理器面板失效。

- `ai_enable` 是性格对 AI 的总开关（宣战/议和/投票/关系/战斗/工资/带兵/影响力/补兵）；`personality_enable` **不是**总开关，只管「行军目标评分」里的性格项与百科分区。
- `ai_weight`（0.10）：记忆好感对目标评分的强度，`mod = (1 - ai_weight × 好感) × 性格项`，设 0 断开这条系数链。`personality_weight`（1.0）：按 `1 + (PM 系数 - 1) × weight` 等比缩偏离量，0 = 全关，不改公式形状。`ai_max_delta`（2.5）：安全上限，最终乘数收口在 `1 ± ai_max_delta`，比 PM 最宽的劫掠档略紧。
- `ai_army_ban`（默认关）：越线项，性格不情愿的领主被直接否决拉军团（bool 翻转，不是系数）。`ai_drive`（默认开）是另一个越线项：替 AI 下命令。`ai_war_exhaustion_scale`（1.0，与 PM 相同）只改累积速度不改效果，`<= 0` 停用累积；`ai_war_exhaustion=false` 时连状态都不记。`guard_game_texts` / `guard_find_text` / `encyclopedia_section` / `encyclopedia_events` / `show_numbers` 仅客户端生效。

## 性格如何影响 NPC 行为

服务端专属（`Server\**` 每个入口先判 `Env.IsServer`），公式集中在 `PersonalityModifiers.cs`（双端共用，客户端拿它显示「决策倾向」）。**系数照抄 PersonalityMatters（PM）：每个方法的注释写了 PM 出处、公式与 clamp 区间**，改数值只改 `PersonalityModifiers` 里的常数。两层：10 维向量（`Personality.cs`）→ 各决策域乘数；组合人格（`PersonalityCombos.cs`，PM 的 `TraitCombinationSystem`）→ 15 种原型聚合成 `CombatBonus` / `DefenseBonus`（`1 + Σ`，clamp [0.5, 2]，只加不减）。性格特质是**虚拟的**：`PersonalityTraits.cs`（PM 的 28 个 `pm_*`，按稀有度抽 2~4 个）与 `LinkedTraits.cs`（PM 1.0.4 的 19 条联动特质，非儿童 65% 再多一条）都只累加向量、不写 `Hero`，抽取用世界种子 + `heroId` 的 FNV 哈希，双端各自复算一致。

与 PM 1.0.4 的数值同步点：劫掠档公式（`Raiding + Agg*0.2 + Risk*0.15 + Eco*0.1 - Mercy*0.85 - Dip*0.15 - Loyal*0.1`，灵敏度 0.9）、宣战/议和/政策投票的加性点数、`TargetScore` 的 0.35（Raider 且未入军团）与 0.6 下限、主英雄/军团/围城中部队不叠加性格目标分、扑弱小的半径 45 与 50% 战力线。

| 决策域 | 挂的原版方法 |
|---|---|
| 宣战 / 议和 / 投靠王国 / 人际好感 | `DiplomacyModel` 的 `GetScoreOfDeclaringWar` / `GetScoreOfDeclaringPeaceForClan` / `GetScoreOfClanToJoinKingdom` / `GetRelationIncreaseFactor` |
| 围城 / 劫掠 / 守城 / 巡逻 | `TargetScore...GetTargetScoreForFaction`（Besieger / Raider / Defender）、`CalculateOffensive|DefensivePatrollingScoreForSettlement` |
| 拉军团（越线） | `ArmyManagementCalculationModel.CanLordCreateArmy`（`< 0.7` 直接否决） |
| 结盟 / 盟友叫战 / 贸易协定 | `AllianceModel.GetSupportScoreOfStartingAllianceForClan` / `AllianceModel.GetScoreOfJoiningWar` / `TradeAgreementModel.GetScoreOfStartingTradeAgreement`——**加分**（±25 / ±18 / ±20 分），不是乘数 |
| 王国投票 | 所有 `KingdomDecision` 子类的 `DetermineSupport`——宣战/议和/王国政策照 PM 1.0.4 **加点数**（`VoteInfluence`，±18 封顶），其余决策仍是整票倍率 |
| 自动战斗 | `CombatSimulationModel.GetBattleAdvantage`（攻方地形项用 `Ambush`、守方用 `SiegeCommand`） |
| AI 补兵 | `MobilePartyTrainingBehavior.OnDailyTickParty` |
| 工资 / 带兵上限 / 军团影响力（**双端**） | `PartyWageModel.GetTotalWage` / `PartySizeLimitModel.GetPartyMemberSizeLimit` / `ArmyManagementCalculationModel.CalculatePartyInfluenceCost` |

标「双端」的三个必须服务端和客户端都挂同一份代码（`ModelPostfixes.cs`），否则界面显示值和实际扣除对不上。

### 驱动：替 AI 下命令（`ai_drive`）

追击宿敌、扑杀弱敌改 AI 决策（后置 `MobilePartyAIModel.GetBestInitiativeBehavior`，`out AiBehavior` 换成 `EngageParty`；这两档原版拿活对象导航，不吃旧坐标）。避战回城、驰援友军、回防老家在 `CampaignEvents.HourlyTickEvent` → `PersonalityDrivePatch.OnHourlyTick` 里自己下移动令，**不能**放决策后置：`MobilePartyAi.GetBehaviors` 在调模型之前就把 `bestTargetPoint = TargetPosition` 存成局部变量，它的 switch 没有 `GoToPoint` 分支、`GoToSettlement` 只在已在该城时刷新坐标，于是 `UpdateBehavior` 用旧坐标 `SetNavigationModePoint` 把 `SetMove*` 冲掉，部队原地卡住。

- 避战回城：`pm_coward` 或守成 ≥ 0.5，自家未被围城镇 25 内有健康人数 ≥ `max(30, 自己 × 1.6)` 的敌军 → `SetMoveGoToSettlement`。
- 驰援友军：`pm_chivalrous` 或 忠诚 ≥ 0.5，半径 60 内有同介质、同阵营部队正在打 → `SetMoveGoToPoint`。
- 追击宿敌：`pm_vengeful` 或 好战 > 0.45，半径 50 内有「交战方 + 自己记过他仇」的领主 → `EngageParty`。判据是记忆层 `GetHarm`（只算负记录、只取衰减值）。
- 扑弱小：`pm_ruthless` 或好战 > 0.50 或劫掠 > 0.40，自家健康人数 ≥ 30、半径 45 内有战力 <50% 的非强盗敌队 → `EngageParty`。
- 回防老家：`pm_coward` 或守成 > 0.45，老家是自家的、离家 > 30、**老家没被围** → `SetMoveGoToSettlement`。

三条防呆：同目标去重（已在朝那个城/点走就不重下，重下会重置路径）；同介质才下（陆上部队不往海上坐标下，海上部队只回有港口的城）；围城中 / 商队 / 村民 / 民兵 / 守军不驱动。限流照抄 PM：每游戏小时最多 `ai_drive_per_hour` 支，同一支部队 6 游戏小时只驱动一次。

### 决策透明层与四套主动系统

- 决策透明层（客户端，`Client\DecisionUiPatch.cs`）：宣战/议和界面追加「性格大修」说明段，悬停同意者头像显示他本人的性格加减分与理由；分数用本地性格向量与记忆好感现算，服务端不推送。
- 地图行动追踪（`ai_track`）：驱动与第三方下命令后按 24h（追击）/48h（驰援、回防）判定「抵达 / 反向 / 失联 / 仍在途」，只写 `[track]` 日志，不改行为。
- 诸侯主动（`ai_world_initiative`）：每 6 小时找被围要地或最近的敌对领主队，让族长按性格概率自建军团；每天逐家族按 PM 概率式判定请和（厌战度取本模组 `WarExhaustion`），家族/王国各 20 天冷却。
- 封地月度施政（`ai_governance`）：21 天一月，跳过玩家家族封地，每城按城主与总督性格选一项施政（抚恤 / 市集 / 民兵 / 积蓄 / 加税 / 安抚），金币走 `GiveGoldAction` 同步双端，结算炉火、繁荣、忠诚、治安、民兵；月度状态只在会话内保留。
- 恩情与救援（`ai_honor_debt`）：玩家放俘或救下的领主记恩（全体玩家阵营成员，近亲额外展开），欠恩领主在玩家被俘时按 PM 阈值驰援（地牢围城 / 押送追击，2 天冷却），存档键 `LC_HonorDebt`。

### 后台关系网（PM 的社交层）

- 交情账本（`Server\SocialBonds.cs`，`ai_social_bonds`）：同处一地的领主每天累积交情（0.25~1.25/天，随性格相似度浮动）、每周衰减 3%、上限 100；只在服务端记账，存档键 `LC_SocialBonds`（只存 ≥5 的对，≤900 对）。供关系演化与后续界面读取。
- 后台关系演化（`Server\NaturalRelations.cs`，`ai_natural_relations`，默认开）：每年 6 点配额，每小时最多处理 100 对族长、按本轮步长朝目标推进。目标 = 父母 +20、同向原版特质每条按较小绝对值 ×10、同文化 +10 / 异文化 −10、同王国 +5 / 异王国 −5 且交战再 −15、性格相似度 ×5、交情/20、记忆好感 ×2.5。写关系走 `Hero.SetPersonalRelation`，Coop 的关系补丁会把它同步到两端。
- 声望分（`Server\Admiration.cs`，`ai_admiration`）：记战场胜仗 / 阵斩 / 竞技场胜场，`Score(observer, subject)` 按 PM 公式给出 0~1 敬仰，存档键 `LC_Admiration`。目前只有数据层，界面还没有消费方。
- 慷慨赠金（`Server\GenerosityGift.cs`，`ai_generosity_gift`，受 `ai_enable` 约束）：有慷慨特质（或 `pm_benevolent / pm_heroic / pm_chivalrous / pm_grateful`）的领主每 3 天最多送一次钱给关系 ≥20、金币 <2 万、距离 55 内的在线玩家（按天轮转玩家起点），单次 ≤2000 且受其钱包 15% 上限，好感 +1。金币走 `GiveGoldAction`、关系走 `ChangeRelationAction`，两者在 Coop 都由服务端补丁广播；冷却存档键 `LC_GiftCooldown`。客户端只给收礼本机玩家弹【慷慨赠金】提示，同时写 `[ai] 慷慨赠金` 日志。
- AI 行动通知（`ai_notify`，默认关）：追击 / 驰援 / 回防 / 第三方介入 / 复仇立誓这些客户端弹窗由它控制，关闭时只留服务端日志，避免每小时刷屏；赠金提示不受它影响。

### 第三方介入（`ai_third_party`）

PM `GrudgeBattleBehavior.ProcessThirdPartyInterventions` 的移植。战斗开场扫一次（主口 Harmony 后置 `MapEvent.Initialize`，兜底口 `CampaignEvents.MapEventStarted`，用 `BattleId` 去重），半径内的第三方部队逐支按性格掷一次态度，被选中的当场开进战场。命中顺序（先命中先生效，阈值与 PM 出处见 `PersonalityModifiers.DecideThirdParty` 的注释）：绕道而逃 → 背刺倒戈 → 复仇攻击 → 增援恩人 → 侠义相助 → 间谍渗透 → 趁火打劫 → 观望。

- 执行 = `SetMoveEngageParty(对面队长部队)` + `ApplyPersonalityStance` + 士气（增援 +8 / 侠义 +10 / 复仇 +6 / 间谍 +3 / 打劫 −5 下令时结算；倒戈 −12、被辜负方 −15 到场后结算，PM 原表数值不变）。每场最多 `ai_third_party_max` 支。
- 掷骰用「战斗 id + 部队 id」派生的确定性伪随机，不扰动 `MBRandom` 全局流（Coop 双端都在跑原版 AI）；下令前先问 `MapEvent.CanPartyJoinBattle`，站不上队直接跳过并记 `[tp] 无法站队`。
- Coop 里战斗期间时间照走，下令到进场隔着几个游戏小时，由「在飞订单」盯着：进场 `[tp] 应验`、移动令被 AI 换掉 `[tp] 补令`（最多 2 次）、48 小时没到 `[tp] 夭折`；战斗还活着又有部队进场时允许第二波补扫（`ai_third_party_waves`）。非背刺介入在下令时写记忆（`tp_reinforce` / `tp_chivalry` / `tp_revenge` / `tp_spy` / `tp_loot`），`tp_betray` 等实际到场后写入，被背刺者够分量才当场触发复仇誓言。

### 性格世界种子与战报

`PersonalityState.cs`：**服务端权威、每战役一份、双端本地复算**。新战役或在读档时发现存档不含 `LC_PersonalityMode` 键（单人导入档 / 首次挂 LC 的档）时，服务端用 `RandomNumberGenerator` 生成一次非零 64 位种子；仅当存档显式存有 `LC_PersonalityMode=0` 时走 Legacy（键材料为原始 `heroId`，新档为 `LCPS1|<seed>|<heroId>`）。存档写 `LC_PersonalityMode` / `LC_PersonalitySeed`（16 位十六进制）/ `LC_PersonalityVersion`。客户端 pending 时每 2 秒限频发 `PersonalitySeedRequest`，服务端就绪才按 peer 回 `PersonalitySeedResponse`；无效种子 / 未知模式 / 算法版本被明确拒绝并保持 pending，不静默回退。等待期间百科显示「等待服务端同步…」，服务端 AI 补丁也等状态就绪后再装。

性格驱动的关键行为走原版大地图左下角消息区。服务端 `CharacterActionBroadcast` 只发 `Kind + ActorId + TargetId + ExtraId + PlaceId`，客户端在游戏线程查本地名字、拼中文并整句着色。播报时机：追击宿敌 / 进攻弱敌在 AI 行为被改写时；驰援 / 回防在移动令实际下达时；第三方介入统一等订单「应验」且实际站队等于预期后。按本地玩家势力过滤（发起者 / 目标 / 第三方 / 回防据点任一方属本势力、交战势力或同盟势力才保留），各客户端独立完成。相同五字段事件 12 秒去重，相关战报每 1.8 秒至多一条，待播队列 32 条，溢出只丢表现层提示。跟随现有行为开关与 `enable`，无新增配置项。文案用一句常用词写成的短句（谁对谁做了什么），不用生僻字、旧小说腔和感叹号；战报、百科历史、记忆摘要三处用同一套句式。

## 记忆库存储（外部存储）

**记忆库不写进存档**：原版存档每个条目的长度是 int16（`TaleWorlds.SaveSystem.ArchiveSerializer.SerializeEntry` 里的 `WriteShort((short)entry.Data.Length)`），单个条目 ≥ 32768 字节时长度写成负数，读档时 `BinaryReader.ReadBytes(负数)` 抛 `OverflowException`，整份存档读不开。存档里只留 `LC_MemRef`（`LCS1|<base64 campaignId>|<rev>|<sha256>|<条数>|<字节数>`），正文落在 `CoopData\LivingCharacters\store\<campaign>\<rev>.lcmem`（UTF-8，表头 8 行 + 一行一条记录）。`LC_STORE_DIR` 可把 store 指到别处。

- 写：每次存档写一个新修订（`.tmp` + `File.Move` 原子替换），每个战役只留最近 24 个。写失败立即重试一次；仍失败则沿用上一次成功的引用继续写存档。
- 读：按 `rev` 找文件后重新算 SHA-256，与引用不符就拒绝（`why=摘要不符`）；摘要对得上再校验表头条数 vs 正文行数，不一致只 WARN 并以正文为准重建索引。
- 降级顺序：引用不可用 → 保留内存现有内容 + WARN（1.5.7 起不再读写存档内的旧 `LC_Memory`）。任何一步失败都是响亮的 WARN，不会静默挂到错误的时间线。
- 同一份 int16 上限也管着所有内联存档键：`LC_WarExhaustion` 按 `max_war_exhaustion_buckets` / `max_war_exhaustion_bytes` 双上限裁剪，`LC_HonorDebt` / `LC_SocialBonds` / `LC_Admiration` / `LC_GiftCooldown` / `LC_GiftOffers` 均按 UTF-8 字节硬上限裁剪并落 WARN。
- 回滚 backup1/backup2：那两个存档引用为空，1.5.7 起不再兼容这种老档（记忆库从空开始）；存档拷到别的机器而 store 目录没跟过去：游戏照常进，记忆库为空 + WARN，把 store 一起拷过去即可恢复。
## 读档崩溃兜底（`guard_game_texts`）

客户端读档结束、创建地图界面时，`GameTexts` 可能正处在被 `Campaign.OnDestroy()` 清空还没补回来的窗口，原版 `CampaignUIHelper` 的静态构造撞上第一个 `GameTexts.FindText("str_party_morale")` → `TypeInitializationException` → 顶层 `0xE0434352`；该类型一旦失败就永久失败（CLR 不重跑静态构造）。`Client\GameTextsGuard.cs`（`Env.IsServer` 直接不装）：

1. `GameTexts.ClearInstance` 前缀返回 false 拦掉清空（清了也没意义，下一次 `Game.Initialize()` 会整个换掉）；该方法可能被内联，所以还要靠第 3 层。`Campaign.OnDestroy` 前缀记快照（前 5 次）+ 后置检查，文本表不可用就立刻重建。
2. 看门狗（每 0.5 秒）：健康判据是**真查一次文字**——`GameTexts.FindText("str_party_morale")` 既不抛异常也不返回 `ERROR: Text with id …`；坏了就重建（失败 5 秒后再试，最多 6 次）并打状态快照。字段非空不等于查得到文字（manager 可能是空壳）。
3. `WarmupCampaignUIHelper()`：只在文本表健康**且战役已经起来**时才提前跑静态构造，失败过不再重试；时机是 `OnGameStart`、`OnSessionLaunched`、看门狗每次健康检查通过时。`MapInfoVM..ctor` 前缀是最后一道：它的第一行就是 `CampaignUIHelper.GetDenarTooltip()`，前缀里先修文本表再预热。

`FindText` 前缀是可选的最后一道保险（`guard_find_text`，默认关）：只在发现文本表已被置空时重建，历史日志里命中 0 次。

## 对话层

只客户端编。所有对话从 `Dialogue\DialogueEntry.cs` 进：`Configure("lc")`（行 id 都是 `lc.*`）、`MeProvider`（Coop 下「我」走玩家表）。领主对话只有一条入口 `Dialogue\TalkDialogue.cs`（「我有件事和你谈谈。」），求婚/送礼等子项各自挂在 `TalkDialogue.Start` 上，`RegisterAll()` 里先 `Register` 再 `Commit`（`Dialogue.Register` 会校验节点引用）。加一条新子项 = 新建 `XxxDialogue.cs` + 在 `RegisterAll()` 里 `TalkDialogue.Commit()` 之前挂上去。入口文案全模组统一为「我有件事和你谈谈。」（MultipleFix 的代招兵同句，但对象是队内同伴、锚点 `hero_main_options`，`CoopDialogue` 的注册表按程序集隔离，所以统一的是文案而不是同一行菜单）。门槛不满足不再藏选项：选项 `When` 是硬条件（不满足才不出现），`Block` 返回一句话就置灰并由原版 `ConversationSentence.HintText` 通道弹 tooltip。

送礼（`gift_offer`）：统一入口下的「我想送你些薄礼」子项，四档 10k/50k/100k/200k 第纳尔。`Dialogue\GiftDialogue.cs` 只发命令 `lc.gift`，服务端 `Server\GiftService.cs` 校验开关、玩家身份（`PlayerProbe`）、双方非被俘且非交战、金币与 72 小时冷却，走 `GiveGoldAction` 扣钱、按领主性格算好感（`PersonalityModifiers.GiftRelation`：魅力 + 经济 + 慷慨/仁慈/荣誉，单次 1~20 点，关系 40 以上递减），再走 `ChangeRelationAction` 加关系；金币与关系的广播都来自 Coop 服务端补丁。冷却存档键 `LC_GiftOffers`，客户端本地也存一份只为置灰选项。

机制在 CoopFamily（`mods\CoopFamily\DialogueApi.cs`，契约 v1：`LocalPlayer` / `CanOffer` / `BlockReason` / `StartBarter` / `Describe`），经 `Dialogue\CoopFamilyBridge.cs` 反射调用；两个模组之间没有项目引用，CoopFamily 没装只是没有提亲选项，对方版本低于 v1 会被版本敲门挡掉。Coop 客户端 `MarriageAction` 会被硬拦，所以主路径发服务端命令，结局只显示中性的等待文案和服务端回执。

## 任务系统（CoopQuest）

LC 作为宿主接入 `libs\CoopQuest`：服务端把任务状态存到 `Paths.DataRoot\CoopQuest\store`，经 `coopquest.state` 文档同步到客户端，并显示在原版任务日志中；任务定义在 `Quest\LcQuests.cs`。控制台调试命令为 `coop.debug.quest.*`（`Quest\LcQuestCommands.cs`，`coop.debug.quest.help` 查看全部），读取类命令双端可用，写操作只在服务端生效；存储格式与完整命令说明见 `libs\CoopQuest\README.md`。

## 百科区块（`encyclopedia_section` / `encyclopedia_events`）

百科人物页在 1.4.8 是**生成式 prefab**，XML 与 `WidgetPrefab.LoadFrom` 都不参与，往 ViewModel 挂假属性也读不到，所以走「加载之后插控件」：`[▸] 人格倾向`（性情 + 组合人格 + 决策倾向 + 10 维数值）。「近期事件」不自己开分区，直接后置 `EncyclopediaHeroPageVM.Refresh()` 把自己实现的 `IEncyclopediaLog`（三成员接口，纯显示层，**不进存档、不进 Coop 同步**）按时间插进原版 `History`，排版 / 日期 / 分隔线 / 名字跳转全由原版模板负责（`Client\EncyclopediaHistoryPatch.cs`）。条目名字可点跳转用 `{=!}{A.LINK}…` + `StringHelpers.SetCharacterProperties`。注入钩子、原版分区控件、折叠交互、布局探针、文本兜底都在公共库 `libs\CoopUiExtender`（本模组只剩「登记分区 + 填行」），游戏或 Coop 更新导致 UI 内部变化时改那边；分区控件必须 `DoNotPassEventsToChildren = true`，否则点击被标题/横线吃掉。插入 1.5 秒后打布局探针，两次都不正常就退回 `Client\EncyclopediaPatch.cs` 的纯文本追加。

事件数据：客户端 `MemoryStore` 只有本机观察到的事，「某人的全部事件」必须问服务端。通道是 `SyncKernel` 的 C 车道（kind `lc.events.get`，实现 `Sync\LcSync.cs`）：客户端按英雄 10 秒节流发请求，服务端在游戏线程交给 `HeroEventsLines.BuildLines(heroId, 20, out total)` 去重后把整包行塞进回执负载。**句子在客户端拼**：服务端只发结构化行 `@1|kind|actorId|targetId|objectId|victimId|兜底`，客户端用自己的语言查名字再拼（专用服务器没有中文语言包，拼进去就翻不了）。回执在游戏线程解包后只写缓存，tick 里 `LcSync.TryGet` 再刷 UI。

这一层只补原版没有的事件：原版日志表里本来就有 `DefeatCharacterLogEntry` / `CharacterMarriedLogEntry` / `EndCaptivityLogEntry` / `ChangeSettlementOwnerLogEntry`，所以 `HeroEventsLines.Resolve` 对 `battle` / `marriage` / `released` / `fief` 直接返回 false（记忆照存、行为照用，只是不显示），`kin_executed` 在看凶手那一页时也不显示。现在补的是掠村 / 亲属被处决 / 复仇誓言 / 第三方介入；去重键用「解出来的方向」而不是原始 observer/subject。

## 已搬到 MultipleFix

家族界面「改外观 / 洗点」两个按钮连同捏脸补丁、`appearance.set` / `perk.reset` 两条命令，以及 `equip.set`、装备编码、客户端提交、服务端归属校验和装备防吞，统一在 `mods\MultipleFix`（`appearance_enable` / `perk_reset_enable` 也搬到 `mod-config.json` 的 `multipleFix` 段）。本模组不再注册这些命令、不再装对应补丁，避免双模组重复处理同一个 `SyncEnvelope`；`LivingCharacters.log` 里不会再有 `[appearance]` / `[perkreset]` 行。细节见 `mods\MultipleFix\docs\家族界面.md` 与 `mods\MultipleFix\docs\装备.md`。迁移必须双端同时换。

## 自检

- `tools\selftest-lctactics.ps1`（真实 `PartyThinkParams` 改分、四条战术规则与边界、旧配置迁移、人格驱动仍可明确越权）、`tools\selftest-lcai.ps1`（原版决策方法还在、返回类型没变；系数落在 PM 的 clamp 区间内、`personality_weight=0` 恒为 1.0；第三方介入 8 档动作与优先级；票权层的加性与 ±18 封顶、联动特质 65% 命中率与可复算）。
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
- 决策透明层与四套主动系统（地图行动追踪 / 诸侯主动 / 封地施政 / 恩情救援）只做了编译与静态核对，尚未在联机局里实测；恩情救援在专用服务器上识别不到「对话释放」，只剩 `ReleasedByChoice` 一支。
- 后台关系网三件套（交情账本 / 关系演化 / 声望分）同样只做了编译与静态核对；声望分暂无界面消费方，PM 的宴会加成、骑士、营地未移植。送礼两个方向都已移植：领主→玩家是 `ai_generosity_gift`，玩家→领主是 `gift_offer`（PM 没有这条，定价为本地设计）。
- 不做：血仇、私仇、婚姻态度、Mission 内行为、服务端权威对话。
