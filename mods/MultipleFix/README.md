# MultipleFix —— 一组带开关的小修补（Bannerlord Coop）

原 `XpMultiplier` 改名而来：从「只改经验倍率」扩成「一堆独立开关的小功能」，
每个功能都能在配置里单独关掉。目前有八个功能组（另有恒开的 `equip_trace` 换装诊断探针，只写日志）：

| 开关 | 作用 |
|---|---|
| `skill_xp` / `troop_xp` / `level_speed` / `player_only` | 经验与升级倍率（原 XpMultiplier，行为不变） |
| `clan_party_local_recruit` (+ 半径 / 门槛) | 玩家家族的 AI 部队人数没满时**就近征兵**，不再只往本国聚落跑 |
| `player_clan_no_garrison_donate` | 玩家家族的 AI 部队**不向驻军捐兵**（原版进城会按驻军缺口抽兵） |
| `npc_no_conscript_player_parties` | **NPC 军团不能征召玩家家族部队**（原版 AI 建军团会把同王国领主部队拉走） |
| `mercenary_can_create_army` | 做**雇佣兵时也能创建军团**、征召自己的家族部队 |
| `kingdom_decision_during_siege` | **围城中也能参与王国决策投票**（原版围城期间直接禁止） |
| `battle_size_override` + `battle_size` | **覆盖 Coop 的战场人数**（Coop 硬钳 200~1000，这里放宽到 200~2000） |
| （无开关，恒开）`item_identity` | **物品「冒名对象」归一**：Coop 反序列化出来的 `ItemModifier` 换回 `MBObjectManager` 里的正版，物品栏增删（附魔 / 换装扣还）不再因为引用对不上而静默失效。做法是 `ItemModifierSurrogate.op_Implicit` **前置**替换（后置在服务端恒空跑：构造器已把 `StringId` 写成 `Created_N`）+ `ItemRoster.AddToCounts` 前置归一；归一键带 `modifier_group`，同名词缀有歧义时**不归并** |

## 安装

1. 把 `MultipleFix` 文件夹整个放到：

   客户端：`...\steamapps\common\Mount & Blade II Bannerlord\Modules\`
   服务器：`...\DedicatedServer\engine\Modules\`

   解压完应该是：

   ```
   Modules\MultipleFix\SubModule.xml
   Modules\MultipleFix\bin\Win64_Shipping_Client\MultipleFix.dll
   Modules\MultipleFix\bin\Win64_Shipping_Server\MultipleFix.dll
   Modules\MultipleFix\ModuleData\fix_config.txt
   ```

   不要多套一层（`Modules\MultipleFix\MultipleFix\...` 是错的）。

2. 启动器「模组」页勾选 MultipleFix，顺序放在 Coop 之后；服务器端确认
   `server-config.json` 的 `modules` 里有 `"MultipleFix"`。

3. **两端必须是同一份 DLL**（Coop 的模块校验会比较模块 id 与版本），
   否则进不去，报 `Wrong version of module` / `Server does not support module`。

4. 进档即生效，不需要开新档。关掉某个开关后立刻失效的是补丁类功能（下次重启生效）。

## 配置

编辑 `Modules\MultipleFix\ModuleData\fix_config.txt`，
或者用「专用服务器管理器 → 模组配置」页（读写 `CoopData\mod-config.json` 的 `multipleFix` 段，
优先级高于文本配置；旧版的 `xpMultiplier` 段仍然认）。

```ini
# 经验倍率
skill_xp = 3.0
troop_xp = 3.0
level_speed = 3.0
player_only = false

# 家族部队就近征兵
clan_party_local_recruit = true
clan_recruit_radius_days = 1.5
clan_recruit_max_fill = 0.95

# 玩家家族部队保护
player_clan_no_garrison_donate = true
npc_no_conscript_player_parties = true

# 雇佣兵也能建军团
mercenary_can_create_army = true

# 围城中也能参与王国决策
kingdom_decision_during_siege = true

# 排障
debug_log = false
```

改完重启游戏 / 服务器生效。

## 家族部队就近征兵：它到底改了什么

### 原版为什么「只在本国征兵」

`AiVisitSettlementBehavior.FillSettlementsToVisitWithDistancesAsDays`（AI 每小时给部队挑
「要去哪个聚落」的候选名单）里有两条分支：

```csharp
if (mobileParty.LeaderHero != null && mobileParty.LeaderHero.MapFaction.IsKingdomFaction)
{
    // 只遍历「本国」聚落：mobileParty.MapFaction.Settlements
    // 只有当本国聚落平均距离 > 最大可接受距离 * 0.7 时，
    // 才顺手补几个「附近的外国村镇」（而且排除城堡）
}
else
{
    // 没有王国的部队（小派系、独立家族）：搜附近所有非交战聚落
}
```

关键就在 `IsKingdomFaction`：家族**加入王国做封臣**、或者**签雇佣兵合同**之后，
`Hero.MapFaction` 都变成那个王国 → 走第一条分支 → 候选名单里几乎没有外国村镇。

结果：玩家的家族部队在别国边境打仗，明明隔壁镇子就有志愿兵，它偏要跑回本国腹地补兵。

### 本模组的做法

给上面那个方法挂一个 **Harmony postfix**：等原版把候选名单算完，我们再往列表里
**追加**「附近任何非交战势力的村镇」，然后打分、排序、进城、征兵全部沿用原版逻辑。
不复制、不替换原版打分代码，所以版本升级或 Coop 改动都不容易把这里弄坏。

判定条件（全部满足才追加）：

- 是玩家家族（判定见下面「玩家家族怎么判定」）的 AI 部队，且不是玩家自己的队伍；
- 人数填充率 < `clan_recruit_max_fill`（默认 0.95，即「没满」）；
- 目标是非交战势力的村庄/城镇（城镇不在围城中，村庄没被劫掠、状态正常）；
- 行军距离在 `clan_recruit_radius_days` 天内（默认 1.5 天，海路绕远的不算）；
- 已经在原版候选名单里的聚落不会重复添加。

为什么能进外国城：原版 `RecruitmentCampaignBehavior.OnBeforeSettlementEntered` 只拦
**交战**势力的城镇（村庄连交战都不拦），和平状态下 AI 部队本来就会进外国聚落买粮、
卖俘虏，只是原版候选名单里根本没有它们。

### 「玩家家族」怎么判定

不能用 `Clan.PlayerClan` 一刀切：

- 专用服务器上没有「主英雄」，`Clan.PlayerClan` 可能是 `null`（Coop 自己的代码里就有这条备注）；
- 多人时每个玩家有自己的家族，`Clan.PlayerClan` 只指向其中一个。

所以判定统一走中间层 `libs\CoopBridge` 的 `PlayerProbe.Of(clan)`（三态），本模组里没有自己写的
`FindType` / `GetMethod` 反射：

1. 先调 Coop 的 `ClanExtensions.IsPlayerClan(clan)`（查 Coop 的受控对象表，服务端上能认出
   **每个**玩家的家族）；
2. Coop 缺席（单机）时兜底 `ReferenceEquals(Clan.PlayerClan, clan)`；`Clan.PlayerClan` 在专用
   服务器上会抛 NRE，`PlayerProbe` 内部已经包了 try/catch；
3. 返回 `PlayerKind.Player` → 是玩家家族；`NotPlayer` → 不是；
4. **`Unknown`（两条路都拿不到结论）时保守当成「是玩家家族」**，并用 `Log.Once` 记一条 WARN。
   理由：判成「不是」会让本模组反过来抽玩家家族的兵（捐给驻军 / 被 NPC 军团拉走），
   而判成「是」最多是少抽一支 NPC 部队。

启动日志会写一行 `[clan-recruit] 玩家家族判定来源: CoopBridge.PlayerProbe（…）`，
一眼能看出走的是哪条路；`Unknown` 那条 WARN 里带 `PlayerProbe.LastError`。
只调 Coop 的公开方法，不引用 `GameInterface.dll`，所以 Coop 缺席时不会加载失败。

### 联机（Coop）下的行为

- 战役 AI 只在**服务端**跑：客户端 `Campaign.PartiesThink` 被 Coop 的 prefix 短路，
  这个候选计算方法在客户端根本不会被调用，所以不会出现「两端各算一套」。
- 单机在本机跑，行为与联机服务端一致。
- 我们只追加候选、不碰 `Mission.AllowAiTicking` / 战场逻辑，不影响战斗。

## 玩家家族部队保护：不捐兵 / 不被 NPC 军团征召

### `player_clan_no_garrison_donate`（家族部队不捐兵）

原版 `GarrisonTroopsCampaignBehavior` 在领主部队或军团进入**同势力要塞**时，会按
「驻军缺口 + 各部队理想人数」把士兵抽出来捐给驻军
（`OnSettlementEntered` → `ManageGarrisonForParty` / `ManageGarrisonForArmy` → `LeaveTroopsToGarrison`）。
对 AI 领主无所谓，但玩家家族的 AI 部队被抽几次就废了，尤其联机里刚征满、准备拉去打架的部队。

做法：给最底层的 `LeaveTroopsToGarrison` 挂 prefix —— 队伍属于玩家家族就直接跳过这次捐兵。

- 军团里混编的玩家部队同样跳过（军团那条路径最后也走这个函数）；
- 「从驻军补兵」那条路径不动；
- 玩家自己在城门口手动捐兵走的是 `PartyScreenHelper`，不经过这个函数，不受影响。

### `npc_no_conscript_player_parties`（NPC 不能征召家族部队）

原版 AI 领主建军团时走
`Kingdom.CreateArmy(leader, target, type, PossibleArmyMembersUponArmyCreation)` →
`Army.Gather(..., partiesToCallToArmy)`，Gather 里对名单里每支队伍执行
`item.Army = this`（`Army.cs:631-644`）—— 等于 AI 国王可以直接把玩家家族的部队征召走。

做法：在 `Army.Gather` 之前把「玩家家族」的队伍从名单里就地剔掉，原方法照常跑。

- 玩家自己建军团走 `ArmyManagementVM`（不传名单、自己 `Party.Army = ...`）；
- 玩家主动加入 NPC 军团走 `GameMenuOverlay`；
  这两条都不经过被改的路径，不受影响。

两处都用 `CoopPlayerClan.IsPlayerClanParty` 判定（`ActualClan` 优先，退回队长英雄的家族），
玩家家族本身沿用 Coop 的受控对象表，**不是** `Clan.PlayerClan` / `Hero.MainHero`。

## 雇佣兵也能建军团：`mercenary_can_create_army`

### 原版为什么不行

`DefaultArmyManagementCalculationModel.CanPlayerCreateArmy` 是一串提前返回，第二条就是
「雇佣兵不能创建或管理军团」：

```csharp
if (Clan.PlayerClan.Kingdom == null)          // “You need to be a part of a kingdom to create an army.”
if (Clan.PlayerClan.IsUnderMercenaryService)  // “Mercenaries cannot create or manage armies.”   ← 卡在这条
if (MainParty 已经在带军团)                    // “You need to leave your current army to create a new one.”
if (在海上 / 被俘 / 木筏 / 任务中 / 遭遇中 / 围城中 / 战团中) ...
```

雇佣兵是「属于某个王国 + `IsUnderMercenaryService = true`」的状态，所以永远卡在第二条，
后面那些真正该拦的情况根本轮不到。结果就是做雇佣兵期间完全拉不了军团。

### 本模组的做法

给这个方法挂 **prefix + finalizer**：

- prefix：确认是「玩家家族 + 有王国 + 雇佣兵」之后，把 `IsUnderMercenaryService` 临时写成 `false`；
- 原版方法照常跑完 —— **后面所有检查全部保留**（在海上、被俘、已经在带军团、围城中…… 该拦的照样拦）；
- finalizer：不管原方法正常返回还是抛异常，都把雇佣兵标记写回 `true`。

等于只拿掉「雇佣兵」这一条，不复制、不重写任何原版判定。字段名
`<IsUnderMercenaryService>k__BackingField` 会在启用时校验，对不上就放弃这个功能并写日志
（游戏版本升级换了字段名时，不会把游戏搞坏，只是功能不生效）。

### 影响力：为什么雇佣兵拉得动

原版 `CalculatePartyInfluenceCost` 的第一条就是「同一个家族 → 0」：

```csharp
if (armyLeaderParty.LeaderHero != null && party.LeaderHero != null
    && armyLeaderParty.LeaderHero.Clan == party.LeaderHero.Clan)
    return 0;
```

所以**征召自己的家族部队本来就不消耗影响力**，进了王国之后也一样（这条是原版行为，本模组不用改）。
雇佣兵的影响力是 0，正好只够拉自己家族的部队：在军团界面里拉别家领主会因为「影响力不够」
被原版挡掉，这是预期行为。

### 已知限制

- 军团凝聚力（cohesion）照原版每天下降，雇佣兵影响力 0 点不了「+10 凝聚力」：
  `CalculateDailyCohesionChange` 默认 -2/天，再加人数/粮食/士气修正，大约 30 天左右自然解散。
  想长期维持需要一个「雇佣兵免影响力加凝聚力」的开关，目前没做。
- 雇佣兵合同结束、离开王国时，原版 `Clan.LeaveKingdomInternal` 会把自己部队的 `Army` 清空，
  军团自然散掉，不会留下「属于已经离开的王国」的僵尸军团。

## 围城中也能参与王国决策：`kingdom_decision_during_siege`

### 原版为什么不行

原版把所有「打开地图界面」的动作统一交给同一个判断
`CampaignUIHelper.GetMapScreenActionIsEnabledWithReason`，里面有两条围城判断：

```csharp
if (PlayerEncounter.Current != null)
    if (PlayerEncounter.EncounterSettlement.IsUnderSiege)   // 攻打方 / 被围方
        return false;
if (PlayerSiege.PlayerSiegeEvent != null)                    // MainParty.SiegeEvent
    return false;
```

王国决策的两个入口都撞在这上面：

- 点地图上的「投票」通知 → `KingdomVoteNotificationItemVM.OnInspect` 弹
  “You cannot participate in kingdom decisions right now.”；
- 决策面板 → `KingdomDecisionsVM.HandleDecision` 一开始就 `return`，界面根本不出来。

围城常常几十个游戏小时，而联机（Coop）的投票轮默认只有 60 秒
（`CoopData\mod-config.json` 的 `kingdomDecisionVoteTimeoutSeconds`），
所以围城中的人必然错过每一次决策——服务器日志里会看到
`resolving with 0/2 final clan votes`。

### 本模组的做法

- `KingdomVoteNotificationItemVM.OnInspect` 和 `KingdomDecisionsVM.HandleDecision`
  挂 prefix + finalizer，只在它们执行期间把内部标记 `_scope` 置上；
- 上面那条 gate 挂 prefix：仅当 `_scope > 0` **且**「唯一挡住你的原因就是围城」时，
  把返回值改写成 `true`（`OnlySiegeBlocks()` 会先排掉被俘、木筏、mission、地图战团、
  普通遭遇、劫掠村庄这些原因）；
- 其余调用方（谈心、家族部队调动、军团管理、退国、提议停战/宣战……）的 gate 结果不变。

等于只放开「王国决策」这两个入口，别的原版限制一条不动。

### 已知限制

- 只对客户端有意义：三个目标类型都在 `TaleWorlds.CampaignSystem.ViewModelCollection`，
  专用服务器不加载这个程序集，启动摘要会写 `kingdom_decision_during_siege=pending`，
  然后静默跳过（不是错误）。
- 投票窗口本身由 Coop 控制：60 秒内没投完照样按弃权结算。围城很长时建议把
  `kingdomDecisionVoteTimeoutSeconds` 调到 300~600。
- 界面是从围城菜单上面推出来的，原版没走过这条路；万一某次卡住，关掉本开关即可恢复原版行为。

## 战场人数覆盖：`battle_size_override`

Coop 自己把战场人数锁死了。`Missions\Battles\BattleSizeProvider`：

```csharp
internal const int MinimumBattleSize = 200;
internal const int MaximumBattleSize = 1000;   // ← 上限写死
int configured = modConfig.Data?.ModOptions?.BattleSize ?? 1000;
return Math.Max(200, Math.Min(1000, configured));   // ← 钳位
```

所以改成 `modOptions.battleSize = 1500` 也没用，Coop 会把它按回 1000。本功能在服务器上给
`BattleSizeProvider.GetBattleSize` 挂一个 postfix 替换返回值：

```ini
battle_size_override = true
battle_size = 1500
```

- **两侧都做 sanitize**：配置值先按 200~2000 钳一次（`battle_size = 5000` 会按 2000 处理并写
  WARN）。postfix 里不盲写：原返回值 `<= 0` 视为未初始化，本次直接放行（不把它抬成 200）；
  `> 0` 时把**原返回值**和**配置值**各自钳进 200~2000 再取配置值。所以 Coop 自己的 200~1000
  钳制仍在链路上生效，配置没开时行为与原版完全一致。
- **服务器权威**：服务器算出来的值随 `NetworkBattleTroopReserve` 下发给每个客户端，
  客户端 `CoopBattleMissionSpawnHandler` 用它算「两边初始上场人数」，
  所以只改服务器、所有客户端一起变。
- 值的含义是**两边初始上场兵力之和**（`ReinforcementFielder.RecoveryTargets.Calculate` 按两边兵力比例切分）。
- 上限 2000 的依据：Coop 认为引擎一次任务最多渲染 2000 个 agent（`BattleAgentBudget.MaxRenderedAgents`，BR-110），
  **坐骑也算一个 agent**。骑兵比例高时 2000 会有兵被压成「待补充」，所以默认建议 ≤1800。
- 超过 2000 的部分不会硬崩：Coop 的容量逻辑（`MissionSpawnCapacityPatch` / `CoopTroopSupplier`）
  把多出来的兵留在预备里当波次补充。

日志：

```
[battle-size] 补丁已安装: Missions.Battles.BattleSizeProvider.GetBattleSize
[battle-size] 战场人数覆盖: Coop 算出 1000 -> 1500
[battle-size] 目标方法返回 0（<=0，视为未初始化），本次不覆盖（后续同类信息不再记录）
```

注意：目标程序集是 Coop 的 `Missions.dll`，比本模块晚加载，所以这个功能是**延迟安装**的
（`WaitsForLateAssembly`，每 0.5 秒重试）。本机离线自检只能验两件事：`Missions.dll` 的元数据里
确实有 `BattleSizeProvider.GetBattleSize`，以及 `Clamp()` 的边界（150→200 / 2500→2000 / 1500→1500）；
装机验证要看专用服务器冒烟日志里那行「补丁已安装: …GetBattleSize」。
## 冒烟测试（专用服务器 + 测试存档）

专用服务器在 0 玩家时会被 Coop 强制 `Pause`（`DisconnectedPlayersServerPolicy`），AI 不 tick，
所以没法靠推进时间观察效果。验证方式是在真实存档上对 `FillSettlementsToVisitWithDistancesAsDays`
做 A/B：关掉开关调一次，打开再调一次，两次候选聚落的差值就是本模组追加的。

测试存档 `CoopFamily112Test`（2 个玩家、玩家王国「嫖娼帝国」）跑出来：

| 部队 | 势力 | 人数 | 原版候选 | 开启后候选 | 追加（全是外国势力） |
|---|---|---|---|---|---|
| Voleric's Party | Vlandia（88 聚落） | 13/109 | 76 | 94 | **+18**（斯特吉亚/北帝国村镇） |
| Sittacea's Party | 西帝国（7 聚落） | 21/160 | 2 | 34 | **+32**（巴旦尼亚/南帝国/瓦兰迪亚…） |
| Chechek's Party | 西帝国（7 聚落） | 14/106 | 2 | 34 | **+32** |

对照组（同样三支部队，但判定用真实玩家家族）追加数 **0**——非玩家家族的 AI 部队不受影响，
权限门有效。同时确认 Coop 的 `ClanExtensions.IsPlayerClan` 在专用服务器上对玩家家族返回
`true`（存档里共识别出 7 支玩家家族部队）。

这套 A/B 用的是一次性取证模块（`_build\smoke\hook`，不入库、不随包发布），
平时不需要它，正式安装里也没有这个模块。
## 日志

`Modules\MultipleFix\multiple_fix.log`（行格式 `<时间> [S|C] [MultipleFix] <级别> <内容>`；
`MULTIPLEFIX_LOG_DIR` 环境变量可改目录，测试服多开时用它分流）

```
23:07:53.744 [C] [MultipleFix] INFO  log start: tag=MultipleFix side=Client path=...\multiple_fix.log
23:07:53.768 [C] [MultipleFix] INFO  [harmony] 0Harmony 2.4.2.0 @ ...\Modules\Coop\bin\Win64_Shipping_Client\0Harmony.dll
23:07:54.098 [C] [MultipleFix] INFO  [clan-recruit] 补丁已安装: AiVisitSettlementBehavior.FillSettlementsToVisitWithDistancesAsDays
23:07:54.101 [C] [MultipleFix] INFO  [no-garrison-donate] 补丁已安装: GarrisonTroopsCampaignBehavior.LeaveTroopsToGarrison
23:07:54.104 [C] [MultipleFix] INFO  [no-npc-conscript] 补丁已安装: Army.Gather
23:07:54.116 [C] [MultipleFix] INFO  [mercenary-army] 补丁已安装: DefaultArmyManagementCalculationModel.CanPlayerCreateArmy（prefix 临时改标记 + finalizer 还原）
23:07:54.203 [C] [MultipleFix] INFO  [harmony] 补丁汇总: 成功 7，失败 0
23:07:54.205 [C] [MultipleFix] INFO  MultipleFix 2.0.0.0 loaded from ...\Modules\MultipleFix | config: ... | features: item_identity, xp, clan_party_local_recruit, ... battle_size_override=pending
```

两个部队保护功能生效时（`debug_log` 关掉时只有征召那条会写 INFO）：

```
[DEBUG] [no-garrison-donate] 跳过玩家家族部队捐兵: 某某
[DEBUG] [no-npc-conscript] 从 NPC 军团的征召名单剔除: 某某
[INFO] [no-npc-conscript] NPC 军团（某某）征召时剔除 2 支玩家家族部队
```

雇佣兵第一次点开军团界面时会写一行（每个进程只写一次，证明补丁真的被调到）：

```
[INFO] [mercenary-army] 雇佣兵创建军团：已按「非雇佣兵」评估（家族=xxx）
```

围城中打开王国决策界面时每 5 秒最多写一行：

```
[INFO] [siege-decision] 围城中放行王国决策界面（第 1 次）: 目标=某某堡, 阵营=Attacker
```

把 `debug_log` 设为 `true` 后，每次追加候选都会写一行：

```
[DEBUG] [clan-recruit] 某某的部队 追加候选: 某某村 (0.42 天, Land)
[DEBUG] [clan-recruit] 某某的部队 人数 63/120，共追加 7 个可就近征兵的聚落，当前目标=某村[某势力,FOREIGN]，行为=GoToSettlement
```

这行就是「功能真的在工作」的证据；完全没有输出说明这支部队不在玩家家族、已经满员，
或者 1.5 天半径内确实没有可去的村镇（可以把 `clan_recruit_radius_days` 调大）。

## 卸载

删掉 `Modules\MultipleFix`、启动器里取消勾选即可。模型/补丁都随进程退出消失。

## 构建

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File mods\MultipleFix\build.ps1
```

产物在 `stage\MultipleFix\`（已 gitignore）。单目标 `netstandard2.0`：同一份 DLL
会复制到 Client / Server 两个 bin 目录。换机器时：

```powershell
dotnet build mods\MultipleFix\MultipleFix.csproj -c Release -p:BannerlordRoot="D:\...\Mount & Blade II Bannerlord"
```

## 实现说明

- **基础设施全部来自中间层 `libs\CoopBridge`**（源码级编进本模组，不是独立模块）：
  `Log` / `Env` / `Paths` / `Cfg` / `CoopReflect` / `HarmonyHost` / `PlayerProbe` / `Session`。
  对应 csproj 里的 `<Compile Include="..\..\libs\CoopBridge\**\*.cs" LinkBase="CoopBridge" />`；
  本模组自己的 `Log.cs` / `CoopConfig.cs` / `Harmony/HarmonyBridge.cs` / `Harmony/HarmonyReflect.cs`
  已经删掉，配置解析走 `Cfg.Load("multipleFix", ModuleData\fix_config.txt)`。
- **不引用 0Harmony**：`HarmonyHost.Create("MultipleFix.Xxx")` 反射使用 Coop 已经加载的那一份
  0Harmony（入口 `HarmonyHost.Ensure()`），避免自带副本和 Coop 的 MonoMod/Cecil 版本打架
  （CoopFamily 踩过这个坑）。补丁一律 `handle.Patch(...)` / `handle.PatchByNames(...)`，
  `OnSubModuleLoad` 末尾由 `HarmonyHost.Report()` 打一行「补丁汇总: 成功 N，失败 M」。
- **双端同一份 DLL**：没有任何 `#if` 或按端剔除编译项，服务端/客户端差异在运行时靠 `Env.IsServer`
  分流（本模组目前没有需要分流的地方，全部功能两端都装）。
- **私有嵌套结构体**：候选条目类型是 `AiVisitSettlementBehavior+SettlementNavigationData`
  （私有 struct），构造器形状在启用时校验（对不上就放弃并写日志），字段读取用缓存的 `FieldInfo`；
  其余类型/方法一律走 `CoopReflect.FindType` / `CoopReflect.Method`，模组里没有 `Type.GetType` / `Assembly.Load`。
- **临时改状态一定有收尾**：雇佣兵军团那一条走「prefix 改标记 + finalizer 还原」。prefix 里先把
  原值记下来再改；还原时先 `GetValue` 校验当前值（等于原值就跳过，不盲写），失败写 `Log.Error`
  并**停用本功能**（`_disabled`，不再尝试改标记），战役初始化时再兜底还原一次，避免状态残留。
  围城投票那一条同理：`_scope` 的加减都靠 prefix + finalizer 成对执行。
- **晚加载的 UI 程序集**：围城投票的目标类型在 `TaleWorlds.CampaignSystem.ViewModelCollection`，
  比本模块晚加载，`ModFeature.WaitsForLateAssembly` 为 true 的功能由
  `SubModule.OnApplicationTick` 每 0.5 秒重试安装；专用服务器上等不到就静默跳过。
- **失败不影响游戏**：所有补丁安装、postfix 体、配置读取都包在 try/catch 里，
  出错只写日志。
