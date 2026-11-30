# 联机（Bannerlord Coop v0.1.7）大地图 AI：行为、因子与可改造面

> 状态：**参考**（针对游戏 v1.4.8 / Coop v0.1.7 的运行时事实记录，改动代码后不必同步本文）。
>
> 目的：在动"参考别的 mod 做自己的功能"之前，先把联机环境下大地图 AI 的运行时事实、
> 决策链路和可挂载点摸清楚。所有结论都来自 `reference\BannerlordDecompiled`（游戏 v1.4.8）
> 与 `reference\BannerlordCoop`（Coop v0.1.7）的源码，不是印象。
>
> 适用对象：MultipleFix / CoopFamily 这类"我们自己的模组 + Harmony 补丁"的接入方。
> 我们不改 Coop、不搬它的源码，所有改动都是我们自己的 DLL 在两端各跑一份。

---

## 1. 联机里 AI 到底跑在哪

| 事实 | 依据 | 对我们的意义 |
|---|---|---|
| **AI 只在服务端跑** | Coop 在客户端前缀短路 `Campaign.PartiesThink`（`PartiesThinkPatch`），客户端只让主队伍在 `EscortParty` 时 tick | 客户端上任何"改 AI 行为"的补丁都只影响本地显示，不影响世界 |
| **服务端分批 tick 队伍 AI** | `PartyAiBatchRunner`：每 100ms 取最多 100 个队伍（轮转），逐个 `MobilePartyAi.Tick(dt)`；连续失败 3 次的队伍隔离 10 轮 | 服务端 AI 的"反应粒度"是实时分批的，性能敏感；我们的补丁不能太重 |
| **客户端跳过了大量经济类战役行为** | `Patches\Disable\*` 里对 `RegisterEvents` 统一 `=> ModInformation.IsServer` | 服务端跑的仍是原版行为；客户端不跑这些，避免二次模拟 |
| **少数玩家向行为被 Coop 自己替换** | 如 `FoodConsumptionBehavior`（玩家队伍）、`RecruitmentCampaignBehavior`（玩家队伍）、战利品管线 | 别在客户端/服务端盲改这些，先看 Coop 有没有接管 |
| **服务端没有主队伍/主英雄** | Coop 设计前提（host 只有世界） | 所有补丁里 `MobileParty.MainParty` / `Hero.MainHero` / `PlayerEncounter` 必须判空 |
| **服务端强制所有队伍可见、已侦察** | `PartyVisibilityServerPatches`：`IsVisible/IsSpotted/IsInspected` 全部改真；客户端保留原版战争迷雾，加入后按主队伍位置重建（`PartyVisibilitySweep`） | "AI 看不见"在联机里不成立——AI 的情报是完整的；迷雾只骗玩家 |
| **时间是共享的** | `TimeControlInterface`：客户端请求、服务端套用，policy 限制（菜单/战斗/等待时不能解暂停） | 任何"某个玩家花 N 小时"的机制都会推进所有人的世界 |
| **存档只有服务端有** | 客户端不写档 | AI 相关状态（`MobilePartyAi`、自定义行为数据）必须能随服务端存档走 |

### 时间脉冲

- `Campaign.TickMapTime` 每帧把 `_dt` 按 `TimeControlMode` 写出来，`MapTimeTracker.Tick(4320 * dt)`。
- `Campaign.Tick` 里：`PartiesThink(_dt)`（每个队伍 `Ai.Tick`）→ `_campaignPeriodicEventManager` 的小时/日事件 → `TickPartialHourlyAi()`。
- `TickPartialHourlyAi()` 按队伍类别（商队/驻军/民兵/村民/自定义/巡逻/土匪/领主/无组件）各自的 ticker 分摊，**不是每帧全量**。
- `MobilePartyAi.Tick` 内部按 `AiCheckInterval`（默认 0.25 游戏小时 ±10% 随机）决定下一次"反应层"决策；逃跑时减半、围城时翻倍。

---

## 2. AI 的两层结构

### 2.1 意图层（"想干什么"，每小时级）

```
CampaignPeriodicEventManager.TickPartialHourlyAi()
  └─ CampaignEventDispatcher.TickPartialHourlyAi(party)
       └─ AiPartyThinkBehavior.PartyHourlyAiTick(party)      // TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors
            ├─ 跳过：Ai.IsDisabled / DoNotMakeNewDecisions / 主队伍 / 正在地图事件里(除掠夺/攻城)
            ├─ 决定本次间隔：默认 6h；军团长/行军途中/刚结束思考/攻城掠夺中 → 1h；军团长带附庸 → 3h
            ├─ thinkParams.Reset(); CampaignEventDispatcher.AiHourlyTick(party, thinkParams)
            │     └─ 每个 AiXxxBehavior 往 thinkParams 里 AddBehaviorScore((AIBehaviorData, score))
            ├─ 取最高分（+ 随机门：score > 0.03 / 0.1 区间里按 score 概率通过）
            ├─ 可能：建军团（CanLordCreateArmy + WillGatherArmy + 随机）/ 解散军团
            └─ SetPartyAiAction.GetActionFor...()  // 落到移动/目标
```

关键数据结构：

- `PartyThinkParams`：`MobilePartyOf`、`AIBehaviorScores`（`(AIBehaviorData, float)` 列表）、
  `WillGatherAnArmy`、`PossibleArmyMembersUponArmyCreation`、`DoNotChangeBehavior`、
  `CurrentObjectiveValue`、三种 `StrengthOfLords*` 预计算。
- `AIBehaviorData`：`Party`（Settlement 或 MobileParty）、`Position`、`AiBehavior`、
  `NavigationType`、`WillGatherArmy`、`IsFromPort`、`IsTargetingPort`。
- `AiBehavior` 枚举：`Hold / GoToSettlement / AssaultSettlement / RaidSettlement / BesiegeSettlement /
  EngageParty / JoinParty / GoAroundParty / GoToPoint / FleeToPoint / FleeToGate / FleeToParty /
  PatrolAroundPoint / EscortParty / DefendSettlement / DoOperation / MoveToNearestLandOrPort`。

> 注意：枚举是固定的，**不能新增行为类型**；能加的是"给已有行为配不同目标/分值"。

### 2.2 反应层（"现在怎么走"，0.25 小时级 + 每帧）

```
MobilePartyAi.Tick(dt)                      // 每帧，只是判断 _nextAiCheckTime
  └─ TickInternal()                         // 到点了才真算
       ├─ 地图事件中/未激活 → 返回
       ├─ 主队伍在 EngageParty 但目标不可见 → 原地 Hold
       ├─ Initiative 行为（AttackInitiative / AvoidInitiative / SetInitiative）
       ├─ 逃跑 / 追击 / 防守 / 围城 / 巡逻 / 跟随军团 / 进城
       └─ UpdateBehavior() → SetNavigationMode...
```

`DefaultMobilePartyAIModel` 是反应层的主要可替换模型：
`AiCheckInterval`、`FleeToNearbyPartyRadius`、`FleeToNearbySettlementRadius`、
`HideoutPatrolDistanceAsDays`、`Fortification/VillagePatrolDistanceAsDays`、
`NeededFoodsInDaysThresholdForSiege(=12)` / `ForRaid(=8)`、
`ShouldConsiderAttacking` / `ShouldConsiderAvoiding`、`GetBestInitiativeBehavior`。

---

## 3. 大地图上有哪些 AI 行为（按行为类）

### 3.1 领主/战争队伍（主角）

| 行为类 | 决策 | 主要因子 |
|---|---|---|
| `AiMilitaryBehavior` | 围攻 / 掠夺 / 防守聚落，必要时建军团 | 敌对势力列表、`PartyObjective`（Aggressive/Defensive）、军团凝聚力（低于 40 按比例降，<0.25 直接放弃）、粮食天数 vs 阈值、队伍人数比 vs 编制上限、己方城镇数、距离（按天）、目标分值模型、正在解散（×0.25）、海军/港口可达性 |
| `AiEngagePartyBehavior` | 追/避某支敌军 | 与己方聚落的距离（越近越敢打）、敌对状态、`Aggressiveness > 0.1`、双方 `EstimatedStrength`（自己+附近友军 vs 目标）、速度比的四次方、与目标领主关系、`PartyObjective`、王国 `StanceLink.BehaviorPriority`、目标是不是玩家（×1.2）、目标在要塞里（×0.25）、目标靠近其己方城镇（×0.25~1） |
| `AiVisitSettlementBehavior` | 进城：买粮、卖战利品、招志愿兵、卖俘虏、并队、驻留 | 人数比 vs 编制、粮食天数、`PartyTradeGold`、工资预算、可招志愿兵数与工资、俘虏数、距离（按天）、是否自己的城、军团凝聚力、港口/船只耐久、城镇 vs 城堡、攻城/掠夺需求（12 天/8 天粮食阈值） |
| `AiPatrollingBehavior` | 在己方聚落附近巡逻（防守）/ 海上进攻性巡逻 | 聚落 `NearbyLandThreatIntensity`/`NearbyLandAllyIntensity`、己方封地数、军团凝聚力、与城主的同族关系、小势力的周随机（0.2~1.8）、粮食 > 6 天 |
| `AiArmyMemberBehavior` | 跟随军团长 | 粮食天数、人数比 vs `AIMobilePartySizeRatioToCallToArmy`、距离（越远分越低）、军团长不可达 → 0.02475 |
| `AIMoveToNearestLandBehavior` | 海上漂着太久 → 回最近陆地 | `CampaignShipDamageModel.GetEstimatedSafeSailDuration`、是否还有陆战能力 |

### 3.2 其它队伍

- **军团本身**：`AiPartyThinkBehavior` 负责建/散军团（`Kingdom.CreateArmy`、`DisbandArmyAction`），
  `ArmyManagementCalculationModel` 决定谁能建、能拉谁。
- **土匪**：`AiLandBanditPatrollingBehavior`（老巢附近巡逻，随机分 0.5×）、`AiVisitSettlementBehavior`
  里的窝点分支（带战利品回窝）。
- **商队/村民/巡逻队**：主要是经济行为（`AiVisitSettlementBehavior` 对商队/村民不跑，另有各自行为），
  巡逻队由 `PatrolPartiesCampaignBehavior` 管（客户端已被 Coop 关掉，服务端照跑）。
- **驻军/民兵**：不移动，靠 `GarrisonPartyComponent` + 各类每日行为（训练、粮食、恢复）。
- **无 Leader 的队伍/待解散队伍**：`AiVisitSettlementBehavior` 里的"并队"分支。

### 3.3 非"队伍 AI"但同属世界 AI 的部分

- **战争与和平**：`DefaultDiplomacyModel` + `KingdomDecisionProposalBehavior`（开战/求和评分，
  用 `Clan.CurrentTotalStrength`、`EstimatedStrength`、`BehaviorPriority` 等）。
- **王国决策/选举**：`KingdomDecisionProposalBehavior` + `KingdomDecision` 家族。
- **聚落**：繁荣、粮食、忠诚、驻军训练、民兵征募、工坊/建筑（每日/每小时行为）。
- **家族/领主个人**：退役、叛变、加入王国、婚姻（CoopFamily 就在这一层）。
- **任务/事件/战斗生成**：`MapEvent` 生成、遭遇判定、加入战斗（`MapEvent.CanPartyJoinBattle`）。

---

## 4. 影响因子的分类（做功能时按这张表找挂点）

| 类别 | 具体因子 | 通常在哪读 |
|---|---|---|
| 战略/外交 | 是否交战、`StanceLink.BehaviorPriority`、势力总实力、封地数 | `DefaultDiplomacyModel`、`FactionHelper`、`Clan.CurrentTotalStrength` |
| 队伍战力 | `PartyBase.EstimatedStrength`（AI 用）、`GetCustomStrength`（战斗用）、人数比 vs 编制 | `PartyBase`、`MilitaryPowerModel` |
| 队伍状态 | 粮食天数、`PartyTradeGold`、士气、军团凝聚力、`Aggressiveness`、伤兵、俘虏、船 | `MobileParty`、`PartyBaseHelper` |
| 地理 | 按天数算的距离、陆/海导航、遭遇半径、巡逻半径、港口 | `AiHelper`、`MapDistanceModel`、`MobilePartyAIModel` |
| 人物 | 领主关系、性格/`Aggressiveness`、家族封地数、雇佣兵状态 | `Hero`、`Clan`、`DefaultArmyManagementCalculationModel` |
| 聚落 | 繁荣、粮食、城墙等级、驻军/民兵、是否被围、是否被劫 | `Settlement`、`Town`、`DefaultTargetScoreCalculatingModel` |
| 随机 | `MBRandom.RandomFloat` 门槛、`RandomFloatWithSeed`（按小时/周） | 各行为类内部 |

---

## 5. 改造面分级：一个 mod 能做到什么程度

### Tier 0：只读/展示（纯客户端，零风险）

- 名牌、tooltip、地图图标、UI 面板、通知。
- 数据客户端都有（兵力/物品/聚落状态都会同步），只是显示层随便改。
- 例：ScoutingFog 的兵力迷雾、提示框迷雾、聚落隐藏。
- 唯一注意：`Settlement.IsVisible` 之类属性客户端改了不进存档、不影响服务端；别在服务端做同样的事。

### Tier 1：改数值/评分（服务端，低风险）

- 后置/前置原版方法：`DefaultTargetScoreCalculatingModel.GetTargetScoreForFaction`、
  `DefaultMobilePartyAIModel.ShouldConsiderAttacking/Avoiding`、
  `AiVisitSettlementBehavior.FillSettlementsToVisitWithDistancesAsDays`（我们自己已在用）。
- 或替换 `GameModel`：`TargetScoreCalculatingModel`、`MobilePartyAIModel`、`MilitaryPowerModel`、
  `ArmyManagementCalculationModel`（通过 `CampaignGameStarter.AddModel` 或 `GameModels` setter）。
- 联机注意：必须服务端生效；同一份 DLL 两端都装；别依赖客户端 UI。

### Tier 2：增删候选行为（服务端，低风险）

- 监听 `CampaignEvents.AiHourlyTickEvent`，自己往 `PartyThinkParams` 里 `AddBehaviorScore`，
  给已有 `AiBehavior` 配新目标（ScoutingFog 的 `AITotalStrengthPatch` 其实是想这么干但挂错了函数）。
- 或者在 `AiPartyThinkBehavior` 选完分之后后置，改 `AIBehaviorData`/分数（需要 reflection 访问私有字段，脆）。
- 优点：不动原版逻辑，只加/减候选；冲突少。

### Tier 3：新行为/新战役行为（服务端，中风险）

- 注册自己的 `CampaignBehaviorBase`：监听 `AiHourlyTickEvent`、`TickPartialHourlyAiEvent`、
  `HourlyTickEvent`、`DailyTickPartyEvent`、`MapEventEnded` 等，直接做世界改动。
- 例：CoopFamily 的 `FamilyBehavior`（每日生育/成长）、我们未来的"AI 情报误差"。
- 注意：行为要在 `OnGameStart` 通过 `CampaignGameStarter.AddBehavior` 注册，且只在服务端做世界改动
  （客户端注册会双跑/覆盖同步结果）。

### Tier 4：改 AI 执行链（服务端，高风险）

- patch `MobilePartyAi.Tick` / `UpdateBehavior` / `GetBehaviors` / `SetPartyAiAction`。
- 能做的事最多（比如强制某队去某地、临时禁用 AI、改逃跑路径），但版本一升就容易断，
  且容易和 Coop 的分批 tick / 战斗流程打架。

### Tier 5：替换世界模型（服务端，影响全局）

- `MilitaryPowerModel`（所有战力计算）、`DiplomacyModel`（战争/和平）、`EncounterModel`（遭遇/投降）。
- 影响面最大，调平衡必须实测；适合"整局规则"型 mod，不适合小功能。

---

## 6. 具体功能 → 挂点对照（示例）

| 想做的效果 | 建议挂点 | 级别 |
|---|---|---|
| 让 AI 更重视/忽视某类聚落（边境、富城、产粮地） | `TargetScoreCalculatingModel.GetTargetScoreForFaction` 后置 | 1 |
| 让 AI 更敢打/更谨慎 | `MobilePartyAIModel.ShouldConsiderAttacking`、`ShouldConsiderAvoiding` | 1 |
| 让 AI 军团更容易/更难集结 | `ArmyManagementCalculationModel` 或 `AiMilitaryBehavior` 的 `WillGatherArmy` 分支 | 1/4 |
| AI 追击距离/放弃追击的判断 | `MobilePartyAIModel.GetBestInitiativeBehavior`、`AiEngagePartyBehavior` 的分值 | 1/2 |
| AI 去外国村镇补给/征兵 | `AiVisitSettlementBehavior.FillSettlementsToVisitWithDistancesAsDays` 后置（已在做） | 1 |
| AI 对玩家的战力评估失真（欺骗/情报） | `PartyBase.EstimatedStrength` 后置（慎：AI 也读自己） | 1/5 |
| 给 AI 加一种"新目标"（比如护送商队、巡逻新区域） | `AiHourlyTickEvent` 里给已有 `AiBehavior` 加候选 | 2 |
| AI 行为日志/观测（不改行为） | 各行为类后置，只打日志 | 0/1 |
| 纯显示层迷雾 | 名牌 / tooltip / `Settlement.IsVisible` | 0 |

---

## 7. 联机特有限制清单（写代码前逐条过）

1. **服务端无 `MobileParty.MainParty` / `Hero.MainHero` / `PlayerEncounter`**：所有补丁判空；
   需要"当前玩家"时走 Coop 的玩家表（`IPlayerManager`，我们已有反射封装 `CoopPlayerClan`）。
2. **客户端不能改世界**：客户端上的世界改动不会同步，还可能被服务端下一次同步覆盖 → 只做显示。
3. **"每个玩家各自影响 AI"不成立**：AI 只有一套世界模型。要么全局化（共享情报），
   要么把玩家状态送到服务端（目前没有第三方消息通道）。
4. **性能**：服务端 AI 是 100 队/100ms 分批跑；我们在 `AiHourlyTick` 里做 O(队伍数²) 的搜索会直接拖慢世界时钟。
5. **模块两端一致**：Coop 对社区模块做双向精确匹配，不能只在客户端装。
6. **存档**：新增持久状态要么进 `SyncData`（服务端），要么明确"不存档、可重算"。
7. **别碰玩家向的 Coop 接管点**：食物消耗、玩家招募、战利品结算这些 Coop 已经改过，
   先读 `Patches\Disable\*` 和对应的 `*Interface`。
8. **客户端 UI 的类在专用服务器上不存在**（如 `TaleWorlds.CampaignSystem.ViewModelCollection`），
   服务端补丁要晚装+跳过（参考 `SiegeDecisionFeature` 的 `WaitsForLateAssembly`）。

---

## 8. 怎么验证（不用真人也能验 AI）

- **测试服 + KeepPlaying**：0 玩家时世界照跑（绕过 Coop 的"无玩家暂停"），AI 全量 tick。
  这是做 AI 类功能最划算的验证方式：A/B 两个配置各跑 N 天，对比模块日志里的"当前目标"、
  "行为类型"、军团创建次数、开战次数。
- **日志**：每个功能一个日志文件（`MULTIPLEFIX_LOG_DIR` 分流），只记录"决策前/后"的关键字段，
  不要每帧打（会拖慢）。
- **对照表**：testserver 已有多实例对照表（Serving/扫描行/FOREIGN 数量），AI 类功能再加一列
  "目标分布"即可做 A/B。
- **真人联机**：只验证"客户端表现"和"服务端行为是否按预期同步"，不要用它做统计。

---

## 9. 结论

- 大地图 AI 在联机里是**单一服务端权威**的：意图层（每小时）+ 反应层（每 0.25 小时）两层，
  加起来大约 8 个 `AiXxxBehavior` 类 + 若干战役行为/模型。
- 真正影响 AI 行为的数值是 **`EstimatedStrength` / `GetCustomStrength` / `TargetScore` / 各阈值**，
  不是 `CalculateCurrentStrength`（它只进少数玩家向判定）。
- 做 mod 的性价比排序：Tier 0/1（显示 + 评分/阈值）> Tier 2（加候选）> Tier 3（新行为）>
  Tier 4/5（改执行链/世界模型）。
- "让 AI 被迷雾/欺骗影响"在联机里只能做**共享版本**（或把玩家状态送到服务端），
  做不到"每个玩家各有一套 AI 认知"。
