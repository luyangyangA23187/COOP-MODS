# CHANGELOG

每个模组独立版本号，按模组分节。Tag：`<Mod>-vX.Y.Z`。

**完整历史**（截至本次重构之前的全部条目）已归档到
[`docs\archive\CHANGELOG-完整历史.md`](docs/archive/CHANGELOG-完整历史.md)，本文件只保留最近 2–3 个版本。

---

## 未发布 — 全仓重构（2026-11-30）

### 中间层 `libs\CoopBridge`

- 把每个模组各复制一份的 `Log` / `CoopEnv` / `CoopConfig` / `HarmonyBridge` / 反射工具抽成**源码级共享库**
  （`<Compile Include>` 编进各模组，不新增模块、不影响 Coop 双端校验）：`Env` / `Log` / `Paths` /
  `CoopReflect` / `HarmonyHost` / `CoopNet` / `Msg` / `PlayerProbe` / `Cfg` / `Session`。
- 统一 Bannerlord / Coop 路径与 7 条基础引用到 `Directory.Build.props`；各模组 csproj 只留自己的 UI/功能引用。
- 规范与边界见 `docs\design\中间层规范.md`。

### 六个模组单目标化

- 全部改为 `netstandard2.0`、**双端同一份 DLL**；删掉 `#if NET6_0_OR_GREATER` 与 `Server\**` / `Client\**`
  编译排除，端差异一律 `Env.IsServer` / `Env.IsClient` 运行时判定。
- 删掉模组内的 `Log.cs` / `CoopConfig.cs` / `HarmonyBridge.cs` / `HarmonyReflection.cs` 等复制品。

### 消息通道

- `Msg` 统一订阅/广播：**实例方法订阅 + 强引用委托**（`MessageBroker` 是弱引用，静态方法组订阅等于没订阅），
  修掉「客户端说已提交、服务端毫无反应」这一类静默失效。
- `SendAll` 前先数对端（0 对端时静默丢弃），`INetwork` 一律现取不缓存。

### UI 扩展 v2（`libs\CoopUiExtender`）

- 版面从散落的魔法像素改成「比例表 + 实测量」：标签列按实测文字宽自适应、值列对齐、左边缘统一。
- 新增 `ActionRow`：家族页「改外观」按钮插到已有按钮行末尾，不再压住关系文字、窄窗口不再溢出。
- 新增 `Layout.cs`，升级排查顺序见 `libs\CoopUiExtender\README.md`。

### 各模组 P0

- **CoopFamily**：迁 `CoopBridge`（`Cfg` 读 `familyRules`、`CoopPlayerBridge` 走 `PlayerProbe`、
  Harmony 走 `HarmonyHost`），修多配偶修复在 gate 内读 `Spouse` 恒为 null、postfix 未验互指。
- **LivingCharacters**：迁 `CoopBridge`（`Msg` 收发、`Log`、`Paths`），Ipc 卫星只保留消息契约；
  修事件缓存与订阅生命周期（会话重建后重新订阅）。
- **MultipleFix**：迁 `CoopBridge`；`Selftest` 断言改为按新结构检查（八条补丁仍全部验证）。
- **AffixLoot**：迁 `CoopBridge`（`CoopNet` 找容器、`Msg` 收发、`Cfg` 读配置），角色词缀与附魔台行为不变。
- **CoopBattleImmersion**：迁 `CoopBridge`（`Env.IsServer` 短路、`CoopReflect` 探 host）。
- **HOI**：迁 `CoopBridge`（`Cfg` 读音量、`Paths` 定位模块目录）。

---

## CoopFamily

### 1.1.2 — review 修九个 bug

- 队友看不到求婚选项：客户端读不到自己的 `familyRules` 时用宽松默认值（`Config.CreatePermissiveClientDefaults`），
  只放宽**界面显示**，判定仍在服务端。
- `Polygamy.RepairAll` 只修 `Hero.MainHero` / `Clan.PlayerClan`（专用服务器上两者都不是当前玩家）→ 改按 Coop 玩家表。
- 家族归属 / 子女上限 / 「玩家家族」一律按「这一对里的玩家方」判（`FamilyRules.IsPlayerClan`），
  不再让玩家 B 的配偶被搬进玩家 A 的家族。
- 配偶已死但指针没清时寡妇/鳏夫永远不能再婚 → 按丧偶处理。
- 客户端补丁改为恒装（原先按本机配置决定装不装，配置缺失时第一次结婚后求婚选项全消失）。
- `CoopConfig` 每次调用都重读环境变量（Coop 会改写 `BANNERLORD_USER_DIR`）→ 首次解析结果钉住。
- 日志加 `MM-dd` 与 `[S]/[C]` 角色标记；置灰原因带双方名字。
- 子女容量判定按游戏日缓存（原来每天扫全部英雄）。
- 修 `VanillaChance` 在 `Clan == null` 时凭空给 10% 生育概率；`Repair` 不再把已改嫁的正妻硬抢回来。

### 1.1.1 — 抢婚

- 新增 `allowMarryMarriedTarget`：可以对已婚对象求婚（原版直接禁掉）。
- 「玩家英雄」识别改走玩家表，不再依赖 `MainHero` / `PlayerClan`。
- 管理器新增「抢婚关系惩罚」。

### 1.1.0 — 多配偶打通

- Harmony 走反射 Coop 自带的那份；多配偶可用（正妻占 `Hero.Spouse` 槽位、妾室单向指针）。
- 新增 `tools\selftest-coopfamily-client.ps1` 离线自检。

## LivingCharacters

### 0.1.0 — 首版范围（未单独发版，逐条历史见归档）

- 服务端：10 维性格 + 8 标签 + 组合人格 → 乘到原版决策模型；成对记忆（婚姻/处决亲属/战斗胜负/
  俘虏/掠夺/封地易主）；AI 驱动与第三方介入（8 档态度）。
- 客户端：百科人物页「更鲜活的角色」区块、近期事件走原版事件列表、家族页「改外观」按钮。
- 记忆库外置到 `CoopData\LivingCharacters\store`（存档只留 `LC_MemRef`，绕开存档单条 int16 上限）。
- 读档 `GameTexts` 兜底补丁；队伍界面换装同步（给 Coop 的丢数据兜底）。
- 五个离线自检：`selftest-lcai` / `lcwire` / `lcsection` / `lcipc` / `lcguard`。

## MultipleFix

### 2.0.0 — 从 XpMultiplier 改名并扩成多组开关

- 家族 AI 部队就近征兵（`AiVisitSettlementBehavior.FillSettlementsToVisitWithDistancesAsDays` 后置，
  可去外国村镇）：A/B 实测同存档 76/2/2 → 94/34/34（村镇/城堡/城镇目标数）。
- `ModFeature` 框架 + `tools\selftest-multiplefix.ps1`（不启动游戏验证补丁真挂上）。
- 新增 `tools\testserver`（单开/多开、时间加速、结果对照表）与 `KeepPlaying`（0 玩家也让世界跑）。
- 管理器段名 `xpMultiplier` → `multipleFix`（旧段名仍可读）。

### 1.0.0 — 首版倍率

- `skill_xp` / `troop_xp` / `level_speed` / `player_only`：替换 `GenericXpModel` / `CharacterDevelopmentModel` /
  `PartyTrainingModel`。

## AffixLoot

### 0.2.0 — 词缀战利品（2026-11-27）

- 新模组：给商店/战利品/竞技场/锻造/敌人装备挂只加数值与售价的词缀（四档稀有度，历史条目里的「8 档」是早期值）。
- 词缀表**构建期**生成成静态 `ItemModifier` XML；运行时绝不 `new ItemModifier()`（Coop 会改 id、
  库存/战利品/装备槽三条同步线反查失败 → 静默变白板）。
- 附魔台（分解 / 合成宝石 / 附魔 / 组合词缀），全走原版 `ShowMultiSelectionInquiry`，不自绘 Gauntlet。
- 联机服务端权威：客户端发 `AffixRequest`，服务端改 roster 由 Coop 的 `ItemRosterPatch` 广播；
  主 DLL 不引用 `Common`，消息拆到 `AffixLoot.Coop` 卫星程序集。
- 战役数值 13 个 GameModel 包装（按「玩家队伍」判定）+ 三条真实战利品 Model 覆盖。
- 客户端：物品名档位前缀、名称染色（克隆 Brush）、tooltip 标数值加成。

## CoopBattleImmersion

### 0.2.0 — 小队长报告与静音

- 新增小队长报告与 AI 号角冷却；`AiOn` / `AiOff` 支持静音；选中编队语音去掉快进静音。
- 修 Coop 野战挂不上：原按 `Type.Name == "DeploymentMissionController"` 匹配，Coop 的子类叫
  `CoopBattleDeploymentMissionController`，改用 `is DeploymentMissionController`；挂载判定挪到 `AfterStart`。

### 0.1.2 — 呐喊节流

- 首声延迟 0.9 秒、人数取 `min(20, 编队 25%)`、冷却 4 秒、整拨摊到 4 秒内。
  （症状：战吼盖掉玩家自己的口令。）

### 0.1.1 — 呐喊扩容

- 人数上限 12 → 48、60 米内优先、AI 冲锋也喊。

### 0.1.0 — 首版

- 零 Harmony 补丁，只用原版公开事件（`OnOrderIssued` / `OnSelectedFormationsChanged` /
  `OnBeforeMovementOrderApplied` / `OnMissionModeChange` 等）；音效全部用原版 horn 事件，模块不含音频。
- 本机音画、不写同步状态；`DedicatedServerType=none`（服务器只放文件供 Coop 校验版本）。

## HOI

### 0.2.0 — 宣战音效

- 任意两个王国新进入战争时，在玩家大地图客户端播 HOI4 宣战音效；每个客户端本地播。
- 250ms 轮询 `Kingdom.All` + 快照差集；用 `WarStartDate` 跳过读档回放。
- 音频走 `ModuleData\module_sounds.xml` + `project.mbproj`（**必须把 xml 列进 `<file>`**，否则不加载）；
  构建时按配置音量把 `declare_war_source.wav` 缩放成 `declare_war.wav`。
- 播放兜底 `MBSoundEvent.PlaySound` → `CreateEventFromString + Play` → `PlaySound2D` → `StartOneShotEvent`
  （1.4.8 的 `PlaySound2D` 播不了自定义 module_sound）。
