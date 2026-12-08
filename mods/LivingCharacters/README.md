# LivingCharacters (MVP)

PM 核心模型的 Coop 移植：**服务端性格 + 成对记忆 + 目标评分 + 战术建议**，
客户端带百科「更鲜活的角色」区块（以及读档 `GameTexts` 兜底）。原 WarCouncil v0.1.0 已并入本模组，不再单独安装。
**对话层也在这里**（2026-11-27 从 CoopFamily 搬来）：统一入口 + 「门槛不满足就置灰并悬停提示」，
目前一条「提亲」，机制（婚姻规则 / barter）仍由 CoopFamily 提供。血仇留到 v2。

## 构建

```powershell
powershell -File tools\build-all.ps1
# 或
powershell -File mods\LivingCharacters\build.ps1
```

产物：`stage\LivingCharacters\`。

## 装到专用服务器

把 `stage\LivingCharacters` 整个目录复制到：

`DedicatedServer\engine\Modules\LivingCharacters\`

客户端要进服的话，再复制一份到 `Mount & Blade II Bannerlord\Modules\LivingCharacters\`。
两端模块 id + 版本必须一致。

单目标 `netstandard2.0`：**客户端与专用服务器是同一份 DLL**（两端装同一个文件即可），
运行时用 `CoopBridge.Env.IsServer` 分流（服务端不建客户端安装表）。
每个 `bin\Win64_Shipping_*` 里是**三个** DLL：

| 文件 | 作用 |
|---|---|
| `LivingCharacters.dll` | 主模块：性格/记忆/AI、百科区块、GameTexts 兜底。**不引用任何 Coop 类型** |
| `LivingCharacters.Ipc.dll` | **英雄事件 + 性格世界状态 + 性格行为播报**三类消息（`Ipc\HeroEventsMessages.cs` / `Ipc\EventsBridge.cs` / `Ipc\Transport.cs`）；收发只转调 `CoopBridge.Msg`。由主 DLL 在 Coop 的 `Common` 载入后 `Assembly.LoadFrom` |
| `CoopSync.dll` | 全仓共用的 `CoopSync.SyncEnvelope`（C 命令 / D 文档都走它，`libs\CoopSync`），六个模组双端装同一份文件 |

> 为什么还要拆 Ipc：专用服务器跑在 .NET 6，`TaleWorlds.Library.AssemblyLoader` 加载模块 DLL 后会按
> 文件名预加载它的引用并立刻 `Assembly.GetTypes()`；只要主 DLL 里有 `: Common.Messaging.IMessage`
> 这种类型，就会在 `Common` 还没载入时抛 `ReflectionTypeLoadException`，整个服务器起不来
> （2026-11-26 11:09 实测，详见方案文档 §9.6）。`CoopSync.dll` 同理：主 DLL 不引用它，
> `SyncKernel.Init` 在 `Common` 载入后才 `Assembly.LoadFrom`（`libs\CoopBridge\Sync\SyncKernel.cs`）。

## 战术建议（原 WarCouncil，已合并）

原独立 WarCouncil v0.1.0 的四条规则现在由 `Server\Tactics\` 提供，**不再需要安装或勾选 WarCouncil 模块**：

- `ai_tactics_no_chase`：常规候选中降低追明显更快敌队的分；
- `ai_tactics_caution`：按双方兵力比降低围城、劫掠、追击和强攻的分；
- `ai_tactics_defend`：本阵营聚落被敌方围城或劫掠意图盯上时，提高守备巡逻分；
- `ai_tactics_siege`：最近敌方要塞明显近于目标城时，降低远城围城分。

战术层只是**参谋建议**。`PersonalityDrivePatch` 仍可因复仇、忠诚、侠义等动机改变最终行动；这不是补丁意外绕过，而是允许人物做出非最优选择。追击宿敌和扑杀弱敌现在与战术层共用 `Situation.StrengthOf` / `SpeedOf` 的事实口径，并在日志里写出 `战术建议=…（本次由性格越权）`。真人保护、可达性、每小时额度与同部队 6 游戏小时冷却仍然生效。

配置已并入 `livingCharacters` 段，使用 `ai_tactics_*` 键。旧 `warCouncil` 段仍可读取；新段有对应键时优先。管理器首次打开会把旧值映射到新界面，保存后写入新段，旧段不删除。首页只保留核心开关与基础谨慎度，其余所有细则先收进唯一的“高级设置”总入口，再按类别折叠。

## 性格战报（按玩家势力过滤、彩色、无新增配置项）

性格驱动的关键行为会出现在原版大地图左下角消息区，与“谁被俘虏”使用同一类原生提示，不另做 UI。
服务端通过 `CharacterActionBroadcast` 只发送 `Kind + ActorId + TargetId + ExtraId + PlaceId`；客户端在游戏线程查本地英雄/聚落名字、拼中文并整句着色，**不在专用服务器上拼死中文名字，也不从服务端直接调用 UI**。

- **四档人格驱动**：追击宿敌、扑杀弱敌在最终 AI 行为被改写时播报；驰援友军、回防领地在移动令实际下达时播报。
- **第三方介入**：报恩增援、侠义相助、复仇攻击、背刺倒戈、趁火打劫，统一等订单“应验”且实际站队等于预期后播报。赶路、补令、无法站队、走偏、站错、夭折和战斗结束后才赶到都不播。
- **复仇立誓**：记忆达到门槛并真正写入 `revenge_oath` 时播报；同一对人物一生一次的记忆去重仍然生效。
- **间谍不播**：当前只有随机站队、+3 士气和一条记忆，没有情报/破坏/揭露链，不用史诗文案把它包装成不存在的机制；数值保持不变。
- **按本地玩家过滤**：发起者、目标、第三方或回防据点中，任意一方属于玩家本势力、交战势力或同盟势力就保留；纯中立势力之间的事件在去重与入队前丢弃。过滤在各客户端独立完成，联机玩家分属不同势力时互不影响。
- **颜色与限频**：驰援绿色、侠义暖金、攻击红橙、背刺/打劫紫色、立誓深红。客户端相同五字段事件 12 秒内去重，相关战报每 1.8 秒至多显示一条，待播队列最多 32 条；队列溢出只丢表现层提示，不影响机制。
- **开关**：跟随现有行为开关与 `enable`，没有新增管理器参数。旧 IPC 缺少新消息/方法时不会兼容混用，双端需一起更新本模组 DLL。

### 背刺的到场结算

背刺仍是“第三方背弃曾帮助自己的恩人、加入恩人的敌方”，不是已经参战后临阵换阵营。PM 原来的 −12（加入方）/ −15（被背刺方）士气数值不变，但现在与 `tp_betray` 记忆、复仇誓言、战报一起延迟到**确认实际到场且站队正确**后结算；没赶到就只保留订单诊断日志，不再提前扣士气或结仇。
正常 `OnPartyAddedToMapEvent` 与每小时核单兜底共用 `CompleteArrival`，订单结案后只执行一次。

## 性格世界种子（新档随机，旧档不变）

性格世界状态由 `PersonalityState.cs` 管理，**服务端权威、每战役一份、双端本地复算**：

| 场景 | 行为 |
|---|---|
| 新战役 | 服务端在 `OnNewGameCreated` 用 `RandomNumberGenerator` 生成一次非零 64 位种子，之后不再随机 |
| 旧存档 | 缺少新字段时明确进入 Legacy，仍用原始 `heroId` 做键材料，自定义特质与抖动和接入前一致 |
| 新档读档 / 重启 / 晚加入 | 恢复或接收同一个世界快照，双端各自算出相同结果 |
| 换服 / 换档 / 会话重置 | 清空旧快照并进入 pending，避免把上一战役的性格带进新战役 |

- **随机的范围**：原版五项特质、技能/persona 派生不变；只改原先由 `StringId` 决定的 2～4 个 `pm_*` 自定义特质及少量抖动。Legacy 键材料是原始 `heroId`，新档是 `LCPS1|<seed>|<heroId>`。
- **存档**：只保存 `LC_PersonalityMode`、`LC_PersonalitySeed`（16 位十六进制）、`LC_PersonalityVersion` 三个小字段，不逐英雄保存性格。世界状态尚未恢复时保存会写无效标记，不伪装成 Legacy。
- **同步**：客户端 pending 时每 2 秒限频发 `PersonalitySeedRequest`，服务端状态就绪后才按 peer 回答 `PersonalitySeedResponse`。网络回调只缓存，主 DLL 在游戏线程应用；换会话会清队列、缓存和请求冷却。
- **失败行为**：无效种子、未知模式或算法版本会被明确拒绝并保持 pending，不静默回退到另一套性格。服务端未恢复时丢弃请求，由客户端下一次重试。
- **表现与 AI**：等待期间百科和纯文本兜底显示「等待服务端同步…」，不先展示旧算法结果；服务端 AI 补丁也等状态就绪后再安装。无需逐英雄同步，管理器也不新增配置项。

## 配置

`CoopData\mod-config.json` 的 `livingCharacters` 段（可选）：

```jsonc
"livingCharacters": {
  "enable": true,
  "personality_enable": true,
  "memory_enable": true,
  "ai_enable": true,
  "ai_tactics": true,
  "ai_tactics_caution": 0.3,
  "ai_weight": 0.10,
  "personality_weight": 1.0,
  "ai_max_delta": 2.5,
  "ai_war": true,
  "ai_peace": true,
  "ai_join": true,
  "ai_relation": true,
  "ai_army_ban": false,
  "ai_alliance": true,
  "ai_trade": true,
  "ai_vote": true,
  "ai_battle": true,
  "ai_troop_growth": true,
  "ai_wage": true,
  "ai_size_limit": true,
  "ai_influence_cost": true,
  "ai_drive": true,
  "ai_drive_per_hour": 3,
  "ai_drive_move": true,
  "ai_drive_reinforce": true,
  "ai_drive_revenge": true,
  "revenge_oath": true,
  "ai_battle_stance": true,
  "ai_war_exhaustion": true,
  "ai_war_exhaustion_scale": 1.0,
  "max_records": 10000,
  "debug_log": false,
  "guard_game_texts": true,
  "encyclopedia_section": true,
  "encyclopedia_events": true,
  "show_numbers": true
}
```

- `guard_game_texts`（默认 `true`，仅客户端生效）：读档期的 `GameTexts` 兜底，
  见下面「读档崩溃兜底」一节。出问题可以直接关掉。
- `encyclopedia_section`（默认 `true`，仅客户端生效）：百科人物页显示「更鲜活的角色」区块
  （见下面「百科区块」一节）。关掉就退回旧的纯文本追加。
- `encyclopedia_events`（默认 `true`，仅客户端生效）：「近期事件」并进原版右侧的「事件记录」列表
  （`History`），日期 / 分隔线 / 名字跳转全用原版模板。数据优先用服务端分发的记忆（`IpcBridge`
  按需请求后缓存），没到之前用本机 `MemoryStore` 垫着；一条都没有时这一栏不显示。
  早期那个「自建可折叠分区」方案已于 2026-11-28 删除（和原版列表显示同一批数据，纯重复）。

- `personality_enable`（默认 `true`）：**只管「行军目标评分」里的性格项与百科分区**，不是全局总开关。
  关掉后 AI 目标评分里不再叠加性格项（好感/记忆项照旧），百科也不再显示「人格倾向」分区，
  纯文本兜底只留「近期事件」。**想关掉全部性格影响用 `ai_enable`**——宣战/议和/投票/关系/
  战斗/工资/带兵/影响力/补兵等域只认 `ai_enable`（2026-11-27 评审确认，原文案写的是「总开关」，与实现不符）。
- `ai_weight`（默认 `0.10`）：好感（记忆）对 AI 目标评分的强度。方向是**好感越高越不愿意动手**：
  `mod = (1 - ai_weight × 好感) × 性格项`，好感为负=怨恨时反而是提高。
  记忆层目前**只做记录**，目标评分是它唯一影响行为的地方；把 `ai_weight` 设 0 就彻底断开。
- `personality_weight`（默认 `1.0`）：性格项强度的总倍数，作用方式是
  `1 + (PM 系数 - 1) * weight`——等比缩偏离量，不改变 PM 的公式形状（0 = 全关）。
- `ai_max_delta`（默认 `2.5`）：**安全上限**，最终乘数收口在 `1 ± ai_max_delta`。
  PM 自己的 clamp 比这个紧（最宽的劫掠是 0.2~3.0），正常碰不到。
- `ai_war` / `ai_peace` / `ai_join` / `ai_relation`（默认全 `true`）：四个决策域各自开关，
  对应「宣战倾向 / 议和倾向 / 投靠王国 / 人际好感涨落」。
- `ai_army_ban`（默认 `false`）：**越线项**。开了之后，性格极不情愿拉军团的领主会被直接否决
  （bool 翻转，不是系数）。默认关，因为它违背「性格只影响评分、不决定结果」的原则。
- `ai_drive_revenge`（默认 `true`）：驱动里「追击宿敌」那一档 —— `pm_vengeful` 或 好战 > 0.45，且半径 50 内有「交战方 + 自己记过他仇」的领主就扑上去。判据是记忆层的积怨（`GetHarm`，只算负记录），不是原版那两条日志。
- `revenge_oath`（默认 `true`）：积怨到 0.35（输一仗 / 丢一座城 / 亲属被处决）就在百科事件里立一条「X 发誓要报复 Y」，每对只立一次；立过誓的人更容易被上面那档驱动。
- `ai_battle_stance`（默认 `true`）：战斗结束后按性格给双方统领设「战场主动性」
  （`party.Ai.SetInitiative`，24 游戏小时后原版自动恢复）。顺手改士气：`pm_ironwill +8` /
  `pm_veteran +4` / `pm_coward −6`。照搬 PM 的 `ApplyPersonalityBattleStance`。
- `ai_war_exhaustion`（默认 `true`）：**厌战**。按「受影响的国 → 对手」分桶累积 0~100，
  9 个事件源（战斗伤亡、掠村、领主被杀/被俘、丢城、商队被毁、围城）+ 每日每对交战 +2.5，
  每次累积乘该国统治者的性格系数（好战的积累慢、仁慈的积累快）。
  只影响两处评分：宣战分 `×(1 − 厌战/100 × 0.5)`、议和分 `×(1 + 厌战/100 × 0.8)`。
  存档键 `LC_WarExhaustion`。关掉就整层不动（连状态都不记）。
- `ai_war_exhaustion_scale`（默认 **`0.5`**）：厌战累积的整体缩放（PM 的 `WarExhaustionScale`；
  PM 默认 1.0、滑杆 0.2~3.0）。只改「涨多快」，不改效果。实测 1.0 ≈ 26 个游戏天到临界值 70，
  0.5 ≈ 52 天，0.2 ≈ 130 天。**管理器「模组配置」→「更鲜活的角色」里可以直接拖这个滑杆**；
  想更快看到议和就调大，`<= 0` 等于停用累积。
- `show_numbers`（默认 `true`）：百科里是否显示 10 维数值。关掉只留「性情 + 决策倾向」。

## 对话层（统一入口 + 置灰提示）

只客户端编（专用服务器没有会话界面）。**所有对话都从 `Dialogue\DialogueEntry.cs` 进**：
`Dialogue.Configure("lc")`（行 id 都是 `lc.*`）、统一标记 `◆ `（`Dialogue.Marker`，
每条玩家选项前面都有，一眼和原版选项分开）、`MeProvider`（Coop 下"我"走玩家表）。
加一条新对话 = 在 `Dialogue\` 下新建 `XxxDialogue.cs` + 在 `RegisterAll()` 里加一行；
`tools\selftest-lcwire.ps1` 会检查「定义了却忘了挂进入口」。

**门槛不满足不再把选项藏起来**（2026-11-27 用户要求）：

- `When(...)` 只用来筛「这压根不是该出现的地方」（同族、玩家、死了……）；
- 门槛写 `BlockedBy(...)`：返回一句话就**置灰**，鼠标悬停时原版把这句话当 tooltip 弹出来。

这不是自绘控件，走的是原版现成通道：`AddPlayerLine` 的可点条件委托 →
`ConversationSentence.IsClickable/HintText` → `ConversationItemVM.IsEnabled/OptionHint`，
原版 prefab `ConversationItem.xml` 里本来就有一个专门给禁用项用的 `HintWidget`。

```csharp
Dialogue.Define("marry")
    // 只挂外交子菜单（「我有件事想和你说说」后面）；不要再加 hero_main_options，
    // 那样选项会在领主主菜单里重复出现一次（2026-11-29 收敛）。
    .Anchors("lord_talk_speak_diplomacy_2")
    .Targets(ctx => CoopFamilyBridge.CanOffer(ctx.Me, ctx.Npc))        // false → 不出现
    .BlockedBy(ctx => CoopFamilyBridge.BlockReason(ctx.Me, ctx.Npc))   // 非空 → 置灰 + 悬停提示
    .PlayerSays("{=!}我想与你结为夫妻。")
    .Reply("{=!}既然如此……我愿意。")
    .OnReply(ctx => CoopFamilyBridge.StartBarter(ctx.Me, ctx.Npc))
    .Register();
```

**机制在 CoopFamily**：`mods\CoopFamily\DialogueApi.cs`（契约 v1：`LocalPlayer` / `CanOffer` /
`BlockReason` / `StartBarter` / `Describe`），本模组通过 `Dialogue\CoopFamilyBridge.cs`
反射调用。两个模组之间没有项目引用 —— CoopFamily 没装就只是没有提亲选项，不会崩；
对方版本低于 v1 会被版本敲门挡掉并写日志。

日志（`CoopData\LivingCharacters.log`）：

```
[dlg] 已接上 CoopFamily.DialogueApi v1
[dlg] 对话入口就绪：prefix=lc marker=「◆ 」 定义=1 CoopFamily=已接上
[dlg] CoopFamily.DialogueApi.BlockReason → …（置灰原因在 CoopFamily 侧也会打一行 [api] …）
```

## 百科区块（encyclopedia_section）

百科人物页（`EncyclopediaHeroPage`）在 1.4.8 是**生成式 prefab**，XML 和
`WidgetPrefab.LoadFrom` 都不参与，往 ViewModel 上挂假属性也读不到（生成式路径不查绑定表）。
所以走的是「加载之后插控件」：

```
[▸] 人格倾向 ─────────      ← 我们插的可折叠分区：性情 + 组合人格 + 决策倾向 + 10 维数值
（右侧「事件记录」里）      ← 近期事件直接并进原版那一栏，不再自建第二个框
```

「近期事件」为什么不自己开一个分区：原版右侧本来就是「事件记录」——
`@LastSeenText` + 分隔线 + `{History}` 列表，`History` 是
`MBBindingList<EncyclopediaHistoryEventVM>`，每个条目就是 `IEncyclopediaLog` 的包装
（`GetEncyclopediaText()` + `GameTime.ToString()`）。所以我们只后置
`EncyclopediaHeroPageVM.Refresh()`（它开头 `History.Clear()`、结尾填好原版条目），
把自己实现的 `IEncyclopediaLog`（三成员接口，纯显示层，**不进存档、不进 Coop 同步**）
按时间插进去，排版/日期/分隔线全由原版模板负责 → 样式自动一致。
细节见 `Client\EncyclopediaHistoryPatch.cs`。条目里的名字是**可点跳转**的：用 `{=!}{A.LINK}…` 模板 + `StringHelpers.SetCharacterProperties`，和原版日志（`{INSULTER.LINK}发誓要报复{INSULTEE.LINK}`）同一套机制。

> 早期的「自建可折叠分区」入口（`encyclopedia_events_section`）已于 2026-11-28 删除：
> 它和原版那一栏显示的是同一批数据，留着只会变成「两条路都要维护」的重复代码。

「人格倾向」里第一块是 **决策倾向**：直接显示服务端真正会乘的那几个系数
（`对战争 激进（+8%）`、`对议和 求和（+12%）`、`投靠王国…`、`人际好感…`），
让玩家能预判某个领主会不会宣战/议和/投靠，而不是只看到一堆没意义的数字。
系数用的是和服务器**同一个公式表** `PersonalityModifiers`（双端同算），
所以百科上写的 `+8%` 就是服务端实际乘的 `1.08`。

**UI 机制不在本模组里**：注入钩子、原版分区控件、折叠交互、布局探针、文本兜底都在
公共库 `libs\CoopUiExtender`（`Client\EncyclopediaSectionPatch.cs` 只剩「登记人格倾向分区 + 填行」）。
游戏或 Coop 更新导致 UI 内部变化时改那边，这里不用动 —— 详见 `libs\CoopUiExtender\README.md`。

- 分区控件是**反射创建**的原版 `EncyclopediaDividerButtonWidget`（箭头 `SPOptions.GameKeysgroup.ExpandIndicator`
  + 金色标题 `Encyclopedia.SubPage.Header.Text` + 横线 `SPOptions.CollapserLine`）；
  必须 `DoNotPassEventsToChildren = true`，否则点击被标题/横线吃掉、折叠按钮点不动（2026-11-26 实测）；
- 「人格倾向」的行照「信息」分区：标签 `Encyclopedia.Stat.DefinitionText`、
  数值 `Encyclopedia.Stat.ValueText`，一行「性情」+ 五行两列数值；
  「近期事件」的行同样用 `Encyclopedia.Stat.ValueText`（20 号琥珀，和数值列一致）；
- **整行文字（小标题 / 事件行 / 占位）默认左对齐**：这两支原版笔刷在
  `Modules\SandBox\GUI\Brushes\Encyclopedia.xml` 里是 `TextHorizontalAlignment="Center"`
  （原版拿它们画定宽数值列），直接用在整行上会整行居中、看起来像「缩进到第二列」。
  中间层会用 `Brush.Clone()` 造一支左对齐副本（不动共享笔刷），`UiTheme.LinesAreLeftAligned = false` 可退回；
- 插入 1.5 秒后中间层打**布局探针**（两个分区 + 两个列表的尺寸）；两次都不正常就回调
  `OnFallback` → 退回 `Client\EncyclopediaPatch.cs` 的纯文本追加。

### 近期事件的数据从哪来（服务端分发）

客户端那份 `MemoryStore` 只有**本机观察到**的事，所以"某人的全部事件"必须问服务端：

- 通道是 Coop 自己的消息总线：`HeroEventsRequest/Response`（`[ProtoContract]` + `IMessage`），
  契约在 `Ipc\HeroEventsMessages.cs`、收发在 `Ipc\EventsBridge.cs` → `Ipc\Transport.cs` → `CoopBridge.Msg`
  （主 DLL 侧经 `IpcBridge` 反射调用，卫星程序集里不自己碰 `MessageBroker`/`INetwork`）；
- 服务端 `IpcBridge.TickServer()` 每帧在游戏线程上 `DrainEventRequests()`，交给
  `HeroEventsLines.BuildLines(heroId, 20, out total)`（内部 `MemoryStore.GetRecent(hero, local: null, 400)`，
  不按"和我有关"过滤），去重后最多回 20 行；
- **句子在客户端拼**：服务端只发结构化行 `@1|kind|actorId|targetId|objectId|victimId|兜底`，
  客户端用**自己的语言**查名字再拼（`HeroEventText.cs`）。原因：专用服务器没有中文语言包，
  它拼出来的名字永远是英文（"Wusur of the Jawwal"），拼进字符串就没法再翻；
- 客户端 `Client\EncyclopediaHistoryPatch.cs`：打开英雄页时 `IpcBridge.Request(heroId)`（每英雄 10 秒一次），
  应答在 Coop 的 Poller 线程上**只写缓存**，游戏线程 tick 里 `IpcBridge.TryGet` 再刷 UI；
- 离线自检：`powershell -File tools\selftest-lcipc.ps1`（验证序列化、订阅/发布、wire id）。

> **这一层只补原版没有的事件**（2026-11-27 修）：原版日志表里本来就有
> `DefeatCharacterLogEntry`（谁击败了谁）、`CharacterMarriedLogEntry`（结婚）、
> `EndCaptivityLogEntry`（释放）、`ChangeSettlementOwnerLogEntry`（易主），
> 我们再显示一遍就是重复——实测一个人结婚，页面右边出现**三条结婚记录**（原版 1 条 + 我们两个方向各 1 条）。
> 所以 `HeroEventsLines.Resolve` 对 `battle` / `marriage` / `released` / `fief` 直接返回 false（**记忆照存、行为照用**，
> 只是不显示），`kin_executed` 在看凶手那一页时也不显示（原版已在凶手/死者两页写过）。
> 现在我们从这一层补的是：**掠村 / 亲属被处决 / 复仇誓言 / 第三方介入**。去重键也从原始的 observer/subject
> 改成「解出来的方向」，否则一条双向记录（战斗）或一条被记了 N 次的记录（每个亲属各一条）会在同一页出现多条同义句子。

> 部署要求：**双端都要是新 DLL**。服务端不重启就没有 `HeroEventsServer`，
> 这时百科只会显示本地记忆（不报错，日志里有 `[events] 事件请求没发出去` 或干脆没有回包）。

进游戏后看 `CoopData\LivingCharacters.log`：

```
[ipc] 已订阅 HeroEventsRequest（server）        ← 服务端
[ipc] 已订阅 HeroEventsResponse（client）       ← 客户端
[events] 收到 hero_xxx 的事件：5 条（服务端共 5 条）
[ui] 服务端事件已填进百科（hero_xxx，5 条，命中 1 个页面）
[ui] 区块探针 #1：attached=True visible=True traitsDivider=… traitsList=…（3 行）eventsDivider=… eventsList=…（5 行）
```

离线验证（不启动游戏，~3 秒）：

```powershell
powershell -File tools\selftest-lcsection.ps1   # 百科区块的两个钩子
powershell -File tools\selftest-lcipc.ps1       # 事件与世界状态消息、订阅/缓存/请求链路
powershell -File tools\selftest-lcseed.ps1      # 新旧档算法、双端同种子与读档恢复
```

前者验证 `GauntletLayer.LoadMovieAux` 上确实挂了我们的后置（并打印实际签名，
`dataSource` 是按名注入的）以及 `EncyclopediaHeroPageVM.Refresh` 上挂了后置；
`lcipc` 验证四类消息能 protobuf 往返、请求能排队、应答能进缓存，并打印双端一致的 wire id；
`lcseed` 验证 Legacy 材料不变、同/异种子行为、坏数据拒绝和生命周期接线。

如果出现 `分区两次探针都没渲染出来…，退回纯文本追加`，页面上会变成
`【更鲜活的角色】/【性情】/【性格】` 的老式文本（兜底链生效）；
如果出现「英雄页已打开 N 次，但区块一次都没注入」，说明钩子没命中或锚点变了。

## 家族界面「改外观 / 洗点」（已搬到 MultipleFix）

这两个按钮连同捏脸补丁、两条同步命令（`appearance.set` / `perk.reset`）在 **2026-12-05 整体搬到了
MultipleFix**（成因：它们是「小修」，而 `appearance_enable` / `perk_reset_enable` 两个开关一并搬到了
`mod-config.json` 的 `multipleFix` 段）。本模组不再拥有这两条命令，也不再插这两个按钮，
所以 `LivingCharacters.log` 里不会再有 `[appearance]` / `[perkreset]` 行。

- 现状与细节：`mods\MultipleFix\docs\家族界面.md`
  （入口 `mods\MultipleFix\Client\ClanPanelButtons.cs`、`AppearanceEditor.cs`、`AppearanceSync.cs`、
  `PerkResetSync.cs`、`Server\AppearanceServer.cs`、`Server\PerkResetServer.cs`）。
- 迁移必须双端同时换：两个模组都会收到全部 `SyncEnvelope` 并按 kind 分派，
  同一条命令在两边同时注册会各处理一次。
- 队伍界面换装同步与装备防吞也已搬到 MultipleFix；本模组只保留百科分区、对话、AI、`GameTexts` 兜底。

## 装备功能（已搬到 MultipleFix）

`equip.set`、装备编码、客户端提交、服务端归属校验和装备防吞统一在 `mods\MultipleFix`。
本模组不再注册装备命令，也不再安装装备补丁，避免双模组重复处理同一个 `SyncEnvelope`。
实现和目录说明见 `mods\MultipleFix\docs\装备.md`。

## 读档崩溃兜底（guard_game_texts）

2026-11-26 的崩溃取证结论（完整证据在 `docs\archive\联机UI扩展-百科性格-方案.md` §5）：
客户端读档结束、创建地图界面时，`GameTexts` 正好处于被 `Campaign.OnDestroy()` 清空
（`GameTexts.ClearInstance()`）还没补回来的窗口，原版 `CampaignUIHelper` 的静态构造
撞上第一个 `GameTexts.FindText("str_party_morale")` → `TypeInitializationException`
→ 顶层 `0xE0434352`。**和百科 UI 无关**，五次崩溃的 WER 签名完全一致。

`Client\GameTextsGuard.cs` 做四件事（双端同一份 DLL，`TryInstall()` 里 `Env.IsServer` 直接不装；
专用服务器本来也不加载 Gauntlet，四层都不依赖"是谁把文本表清空 / 没初始化"）：

1. `GameTexts.ClearInstance` **前缀返回 false**：直接拦掉清空（清了也没意义，下一次
   `Game.Initialize()` 会整个换掉），顺带打调用栈。风险是这条方法可能被内联，所以还有第 3 层；
2. `Campaign.OnDestroy` **前缀**打调用栈（前 5 次）+ **后置**检查：文本表不可用就立刻
   `new GameTextManager() + LoadGameTexts() + GameTexts.Initialize(...)` 重建
   （修状态而不是修调用点，不受 JIT 内联影响——Coop 自带的 `FindText` 前缀就栽在内联上）；
3. **看门狗（每 0.5 秒）**：健康判据是**真查一次文字**——
   `GameTexts.FindText("str_party_morale")` 既不抛异常、也不返回 `ERROR: Text with id …`；
   坏了就重建（失败 5 秒后再试，最多 6 次）并打状态快照；
4. `WarmupCampaignUIHelper()`：只在文本表**健康**时才提前跑 `CampaignUIHelper` 的静态构造
   （这个类型一旦静态构造失败就永久失败，主动去踩等于自己制造崩溃）。

预热时机有三处：`OnGameStart`（`Game.Initialize()` 刚建好文本表那一刻，最早）、
`OnSessionLaunched`、以及看门狗每次健康检查通过时。只要文本表有过健康的一瞬，
`CampaignUIHelper` 就建好了，之后文本表再坏也撞不到它。

最后还有一道不依赖时机的保险：前缀 `MapInfoVM..ctor`（无参构造）。它的第一行就是
`CampaignUIHelper.GetDenarTooltip()`，也就是真正触发静态构造的地方；前缀里先修文本表、
再预热，然后才交给原版逻辑。

另外 `GameTexts.Initialize` / `Game.Destroy` 各挂一条**只写日志**的补丁
（`Initialize` 那条会打调用栈和传入 manager 的文本条数），用来回答
"文本表什么时候初始化过、初始化成什么样、销毁 Game 时它是什么状态"。

> 两轮实测把"字段非空 = 健康"这个假设证伪了：
> 09:58 那一轮 `OnSessionLaunched` 时 `GameTexts` 已不可用且整轮没有 `Campaign.OnDestroy`；
> 10:10 那一轮 `GameTexts.Initialize` 明明在 10:10:11 被调用过（引擎日志里 16 次
> `GameText.xsd`），两秒半后 `CampaignUIHelper..cctor` 里的 `FindText` 仍然 NRE。
> 完整时间轴与证据在 `docs\archive\联机UI扩展-百科性格-方案.md` §5.5 / §5.6。

离线验证（不启动游戏，~3 秒）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-lcguard.ps1
```

它会在 .NET Framework 4.7.2 下把 `LivingCharacters.dll` + 游戏程序集 + Coop 的 `0Harmony`
加载起来，用 `Harmony.GetPatchInfo` 确认四个目标都挂上了（`Campaign.OnDestroy` 1 前缀 + 1 后置、
`GameTexts.ClearInstance` 1 前缀、`GameTexts.Initialize` 1 后置、`Game.Destroy` 1 前缀 + 1 后置），
并验证"文本表不健康时不碰 `CampaignUIHelper`"。

## 记忆库存储（外部存储，2026-11-28 起）

**记忆库不再写进存档。** 原因不是"存不下"，是原版存档格式有个硬雷：
每个存档条目的长度是 **int16**（`TaleWorlds.SaveSystem.ArchiveSerializer.SerializeEntry`
里 `WriteShort((short)entry.Data.Length)`），单个条目 ≥ 32768 字节时长度写成负数，
读档时 `TaleWorlds.Library.BinaryReader.ReadBytes(负数)` 抛 `OverflowException`，
**整份存档读不开**。2026-11-28 的事故就是这样：689 条记录 Export 成 64,532 字节的单字符串，
`(short)64532 = -1004`，从 ~340 条（约 23:01）之后的自动存档全部读不回来。

现在的分工：

| 位置 | 内容 |
|---|---|
| 存档里 | `LC_MemRef`：`LCS1\|<base64 campaignId>\|<rev>\|<sha256>\|<条数>\|<字节数>` |
| `CoopData\LivingCharacters\store\<campaign>\<rev>.lcmem` | 记忆库正文（UTF-8，表头 8 行 + 一行一条记录） |

- 写：每次存档写一个新修订（`.tmp` + `File.Move` 原子替换），每个战役只留最近 24 个修订。
  **写失败会立即重试一次**；仍失败则沿用**上一次成功的引用**继续写存档（内存里多出的几条下个存档再落盘），
  日志 `[store] 写外部存储第 1 次失败…` / `[save] 记忆库本次没写成功，沿用上一次的引用…`。
- 读：先按 `rev` 找文件，**重新算 SHA-256**，和引用里的摘要不符就拒绝（`why=摘要不符`）；
  摘要对得上还会校验**表头条数 vs 正文行数**，不一致只 WARN 并以正文为准重建索引（`[store] 修订 N 的条数与引用不一致…`）。
- 降级顺序：引用不可用 → 存档里旧的 `LC_Memory`（并 WARN，下次存档自动迁走）→ 都没有就**保留内存现有内容**、WARN，
  下次存档重试（2026-11-29 评审 P1：原来这里 `Clear()` 会让人格/恩怨全忘）。
  任何一步失败都是响亮的 WARN，**不会静默挂到错误的时间线**。
- 同一份 int16 上限也管着**厌战分桶**（`LC_WarExhaustion`）：`Export()` 按
  `max_war_exhaustion_buckets`（默认 240）/ `max_war_exhaustion_bytes`（默认 20000）双上限裁剪，
  超限**丢掉厌战值最低的桶**并 WARN；读档 `Import` 也收口，防止旧存档带进超大集合。
- 回滚 backup1/backup2：那两个存档里引用为空，走旧 `LC_Memory`，靠下面的抢救补丁读回来。
- 存档被拷到别的机器但 store 目录没跟过去：游戏照常进，记忆库为空 + WARN
  （「外部存储不可用…存档里也没有旧 LC_Memory」）。把 `CoopData\LivingCharacters\store`
  一起拷过去即可恢复。
- 调试用 `LC_STORE_DIR` 可以把 store 指到别处；日志关键字 `[save] 记忆库`、`[store]`、`[saveload]`。

**旧存档抢救补丁**（`Server\SaveLoadShim.cs`）：给 `BinaryReader.ReadBytes(int)` 挂前缀，
负数长度 `+65536` 还原（超过剩余字节就按剩余读并 WARN）。只对坏条目生效，正常存档永远走不到。
装它就是为了让事故存档还能读出来 —— 读出来后新存法会把数据迁到外部存储，下一份存档就不再需要它。

## 性格如何影响 NPC 行为

服务端专属，客户端不挂（`CoopBridge.Env.IsServer` 门控；`Server\**` 的每个 TryInstall/Tick 入口都先判它）。公式集中在一处：
`PersonalityModifiers.cs`（双端共用，客户端拿它显示「决策倾向」）。

性格分**两层**，都只在服务端参与计算、客户端读同一份代码显示：

1. **10 维向量**（`Personality.cs`）→ 各决策域的乘数（宣战/议和/关系/巡逻/战斗/补兵/工资…）；
2. **组合人格**（`PersonalityCombos.cs`，PM 的 `TraitCombinationSystem`）→ 从原版特质的成对组合里
   认出 15 种原型（有勇有谋 / 铁血屠夫 / 战神 …），聚合成 `CombatBonus` / `DefenseBonus`
   （`1 + Σ`，clamp [0.5, 2]，只加不减），乘在**战斗指挥**与**进攻/守备档**上。
   百科里显示成 `组合人格：有勇有谋、铁血屠夫（战斗 ×1.35 · 守备 ×1.15）`。

**系数照抄 PersonalityMatters（PM）的公式和区间，不自己拍**——每个方法的注释里写了它在
PM 里的出处。改数值只改 `PersonalityModifiers` 里的常数。

| 决策域 | 挂的原版方法 | PM 的公式 | 区间 |
|---|---|---|---|
| 宣战 | `DiplomacyModel.GetScoreOfDeclaringWar` | `1+(好战+冒险*0.5-外交*0.5-仁慈*0.3)*0.6` | [0.3, 2.5] |
| 议和 | `DiplomacyModel.GetScoreOfDeclaringPeaceForClan` | `1+(外交+仁慈*0.5+经营*0.3-好战*0.3)*0.5` | [0.4, 2.0] |
| 投靠王国 | `DiplomacyModel.GetScoreOfClanToJoinKingdom` | `1+(忠诚*0.35+社交*0.15+外交*0.2+关系*0.2+好感*0.2)*0.08` | ≈[0.92, 1.08] |
| 人际好感 | `DiplomacyModel.GetRelationIncreaseFactor` | 双方 `1+(社交+仁慈*0.4+忠诚*0.3-劫掠*0.2)*0.3` 取平均，再 ×(1+相似度*0.3) | 单侧 [0.5, 1.8] |
| 围城 | `TargetScore...GetTargetScoreForFaction`（Besieger） | `1+(好战+冒险*0.3)*0.6` | [0.4, 2.5] |
| 劫掠 | 同上（Raider） | `1+(劫掠-仁慈*0.3)*0.7` | **[0.2, 3.0]** |
| 守城/巡逻 | 同上（Defender） | `1+(守成+忠诚*0.2)*0.6` | [0.4, 2.5] |
| 拉军团（越线） | `ArmyManagementCalculationModel.CanLordCreateArmy` | `1+(好战+忠诚*0.3+社交*0.2-经营*0.2)*0.5`，`< 0.7` 否决 | [0.3, 2.0] |
| 攻势巡逻 | `TargetScore...CalculateOffensivePatrollingScoreForSettlement` | 同围城档 | [0.4, 2.5] |
| 守势巡逻 | `...CalculateDefensivePatrollingScoreForSettlement` | 同守城档 | [0.4, 2.5] |
| 结盟 | `AllianceModel.GetSupportScoreOfStartingAllianceForClan` | **加分** `clamp((外交*0.34+忠诚*0.12+关系*0.12+好感*0.18)*100)` | ±25 分 |
| 盟友叫战 | `AllianceModel.GetScoreOfJoiningWar` | **加分** `clamp((忠诚*0.22+好战*0.18-仁慈*0.18+关系*0.12+好感*0.18)*70)` | ±18 分 |
| 贸易协定 | `TradeAgreementModel.GetScoreOfStartingTradeAgreement` | **加分** `clamp((外交*0.25+经营*0.2+关系*0.12+好感*0.18)*65)` | ±20 分 |
| 王国投票 | 所有 `KingdomDecision` 子类的 `DetermineSupport` | 好战>0.4 → ×1.15；外交或经营>0.4 → ×0.95；再 ×0.4 | ≈±6% |
| 自动战斗 | `CombatSimulationModel.GetBattleAdvantage` | `1+(指挥-1)*0.5+(攻城/守备-1)*0.3`，明细写「指挥官性格加成」 | 攻/守各一份 |
| AI 补兵 | `MobilePartyTrainingBehavior.OnDailyTickParty` | `1+武力*0.15+好战*0.08+经营*0.04`，直接加兵种经验 | [0.5, 1.5] |
| 工资（双端） | `PartyWageModel.GetTotalWage` | `1-经营*0.08-守成*0.03`，明细「性格持家」 | [0.7, 1.2] |
| 带兵上限（双端） | `PartySizeLimitModel.GetPartyMemberSizeLimit` | `1+(带兵-1)*0.5`（PM 的 0.5 权重），明细「性格带兵」 | [0.5, 2.0] |
| 军团影响力（双端） | `ArmyManagementCalculationModel.CalculatePartyInfluenceCost` | `getJoinArmyModifier` 当除数，围城军团再 ×0.6 | [0.4, 2.0] |

**双端**那三个必须服务端和客户端都挂同一份代码（`ModelPostfixes.cs`），否则界面显示值和实际扣除对不上。

### 驱动：替 AI 下命令（`ai_drive`，默认开）

前 13 个域都是「调分数」，AI 最后选谁还看它自己。这一处是**替 AI 下命令**，分两条路走：

- **改 AI 决策**（后置 `MobilePartyAIModel.GetBestInitiativeBehavior`，把 `out AiBehavior` 换成 `EngageParty`）：
  追击宿敌、扑杀弱敌。这两档原版拿**活的对象**导航（`SetNavigationModeParty`），不吃旧坐标，安全。
- **自己下移动令**（`CampaignEvents.HourlyTickEvent` → `PersonalityDrivePatch.OnHourlyTick`）：
  驰援友军、回防老家。**2026-11-29 从决策后置里搬出来的**，原因见下面。

| 档位 | 触发条件 | 动作 | 走哪条路 |
|---|---|---|---|
| 驰援友军 | `pm_chivalrous` 或 忠诚 ≥ 0.5，半径 60 内有同阵营部队正在打 | `SetMoveGoToPoint`（赶到它位置） | 小时巡 |
| 追击宿敌 | `pm_vengeful` 或 好战 > 0.45，半径 50 内有「交战方 + 自己记过他仇」的领主 | `EngageParty` | 决策后置 |
| 扑弱小 | 好战 > 0.50 或劫掠 > 0.40，附近有战力 <70% 的敌队 | `EngageParty` | 决策后置 |
| 回防老家 | 守成 > 0.45，老家是自家的、离家 > 30、**老家没被围** | `SetMoveGoToSettlement`（老家） | 小时巡 |

**为什么搬（2026-11-29 实测事故）**：`MobilePartyAi.GetBehaviors` 在调模型**之前**就把
`bestTargetPoint = TargetPosition` 存成局部变量（`MobilePartyAi.cs:480`）；决策后置把 `out AiBehavior`
换成 `GoToPoint` / `GoToSettlement` 之后，它那个 switch 里**没有 `GoToPoint` 分支**、
`GoToSettlement` 也只在「已经在该城」时才刷新坐标（`:571-577`），于是 `SetAiBehavior` 拿到的是**旧坐标**，
`UpdateBehavior` 再 `SetNavigationModePoint(旧坐标)`（`:1424-1427`）—— 部队被导航回自己脚下/上一个点。
6 游戏小时冷却一到又重下同一道令，大地图上就是「原地卡住不动」。实测：Raganvad 两小时被下
83 次「回防 Balgard」一次没走到，`ai_drive` 关掉后立刻恢复移动。
现在这两档改在小时事件里直接 `SetMove*`：写进去的 `DefaultBehavior` / `TargetSettlement` /
`TargetPosition` 是配对一致的，原版下一次决策读到的就是我们要的那个点。

三条防呆：**同目标去重**（已经在朝那个城/点走了就不再下，重下只会重置路径）、
**同介质才下**（1.4.8 有海战：陆上部队不往海上坐标下，海上部队只回有港口的城）、
**商队 / 村民 / 民兵 / 守军不驱动**。

PM 原版是 **4 档**，顺序 驰援 → 宿敌 → 扑杀 → 回防（先命中先生效）：

| PM 档位 | PM 的性格条件 | PM 的动作 | 半径 | 我们 |
|---|---|---|---|---|
| 驰援友军 `ReinforceAlly` | `pm_chivalrous` 或 忠诚 > 0.35 | `GoToPoint`（赶到正在交战的同阵营队伍） | 60 | ✅（2026-11-26；2026-11-29 改走小时巡） |
| 追击宿敌 `RevengeRival` | `pm_vengeful` 或 好战 > 0.45 | `EngageParty`（需先有恩怨记录 `HasHarmRecord`） | 50 | ✅（2026-11-26，判据=`GetHarm`） |
| 扑杀弱敌 `HuntWeakParty` | `pm_ruthless` 或 劫掠 > 0.4 | `EngageParty`（敌方健康人数 < 自己一半） | 45 | ✅（半径放宽到 80） |
| 回防老家 `DefendHomeland` | `pm_coward` 或 守成 > 0.45 | `GoToSettlement`（老家，且老家未被围） | — | ✅（条件已对齐；2026-11-29 改走小时巡） |

两点要记牢：

1. **驰援的隐藏门槛**：PM 的 `Evaluate` 只要 忠诚 > 0.35，但 `CanDrive` 还要求「强度 ≥ 0.5」，
   而强度 = `max(侠义?0.8:0, 忠诚)` —— 所以不带侠义特质时真正的门槛是 **忠诚 ≥ 0.5**。
2. **回防的两个条件是反的**：「离家 > 30」是**触发**条件，「老家正在被围」是**排除**条件。
   我们最早写成了 `IsThreatened(老家)`（要老家真在挨打才回），方向正好相反，触发率远低于 PM。

「追宿敌」用的恩怨查询 2026-11-26 补上了（`MemoryStore.GetHarm` / `HasHarm`，只算负面、只取衰减值），
所以四档现在都活着。找目标用原版空间索引 `MobileParty.StartFindingLocatablesAroundPosition`（PM 也是），
不做全表扫；小时巡那一层按 `MobileParty.All` 走一遍（约 200 支），过滤后才算性格。

### 第三方介入（`ai_third_party`，默认开）

PM `GrudgeBattleBehavior.ProcessThirdPartyInterventions` 的移植。**「驰援」这个词真正的出处**：
不只救友军，还会背刺和趁火打劫。

触发在战斗开场一次（两个口都接、`BattleId` 去重：主口是 Harmony 后置 `MapEvent.Initialize`，
兜底口是 `CampaignEvents.MapEventStarted`），扫战场半径 45（`ai_third_party_radius`）内的
第三方部队，逐支按性格掷一次态度，被选中的当场开进战场：

| 优先级 | 动作 | 条件 | 站队 |
|---|---|---|---|
| 1 | 绕道而逃 | `pm_coward` 或 勇气 ≤ −1，掷 < 0.7 | 不站队 |
| 2 | 背刺倒戈 | `pm_traitor`(0.6) 或 荣誉 ≤ −1(0.25) | 攻 / 守（看谁帮过他） |
| 3 | 复仇攻击 | 被某方害过 + `pm_vengeful` 或掷 < 0.5 | 帮对面 |
| 4 | 增援恩人 | 被某方帮过 + `pm_grateful` / 报恩判定 / 掷 < 慷慨档 | 帮恩人 |
| 5 | 侠义相助 | `pm_chivalrous` / 荣誉≥1 / 仁慈≥1，掷 < 0.6~0.9；`pm_heroic` 另 0.5 档 | 帮守方 |
| 6 | 间谍渗透 | `pm_spymaster` 且掷 < 0.4 | 随机一边 |
| 7 | 趁火打劫 | `pm_schemer` / `pm_ruthless` / 荣誉≤−1 / 仁慈≤−1，掷 < 0.35~0.6 | 随机一边 |
| 8 | 观望 | 都没中 | 不站队 |

- 执行 = `SetMoveEngageParty(对面队长部队)` + `ApplyPersonalityStance` + 士气
  （增援 +8 / 侠义 +10 / 复仇 +6 / 间谍 +3 / 打劫 −5 在下令时结算；倒戈 −12、被辜负方 −15 **到场后结算**，PM 原表数值不变）。
  每场最多 6 支（`ai_third_party_max`）。
- **和 PM 的两处工程差异（不改概率）**：掷骰换成「战斗 id + 部队 id」派生的确定性伪随机
  （不扰动 `MBRandom` 全局流，Coop 双端都在跑原版 AI）；下移动令前先问
  `MapEvent.CanPartyJoinBattle`（原版：与加入方所有人不交战、与对面所有人交战），
  站不上队的直接跳过并记 `[tp] 无法站队`，不让部队白跑一趟。
- 非背刺介入在下令时写一条记忆（`tp_reinforce` / `tp_chivalry` / `tp_revenge` / `tp_spy` / `tp_loot`），
  进百科「近期事件」和原版右侧事件列表；`tp_betray` 则等实际到场后写入，被背刺者够分量才会当场触发复仇誓言。
  战报的触发时机与范围见上面「性格战报」。
- **Coop 特有的一段（战斗期间时间照走）**：下完令到部队真的杀进战场隔着好几个游戏小时，
  这一段有「在飞订单」盯着——部队进场时打 `[tp] 应验`，移动令被 AI 换掉就打 `[tp] 补令`（最多 2 次），
  48 小时没到就记 `[tp] 夭折`，战斗结束时报「还有 N 支在赶路」。
  另外战斗还活着又有部队进场时允许「第二波」补扫（`ai_third_party_waves`，默认 1；设 0 = PM 那样只扫一次），
  仍受每场 6 支的总上限约束。
- 唯一需要真人复核的：**玩家正在打的那场**如果第三方半路杀进来，要靠 Coop 把新部队加进正在跑的
  Mission。真出问题就打开配置键 `ai_third_party_skip_player_battle`。

性格在 PM 里其实分**两层**：上面 13 个域 + 驱动 + 第三方介入是「算分层」和「触发层」；
触发层的完整清单（含我们还没搬的处决/释放战俘、劫掠型领主袭商队等 29 条）
见 `docs\性格输入源-对照表.xlsx` 的「行为触发」sheet。
限流照抄 PM：每游戏小时最多 `ai_drive_per_hour` 支（默认 3），同一支部队 6 游戏小时只驱动一次；
命中后主动性分数直接写 `1.5f`，正好越过原版 `bestInitiativeBehaviorScore > 1f` 的采纳门槛。
`ai_drive_move`（默认 true）控制「驰援 / 回防」是否真的下移动令 —— 关掉这两档就整档停跑
（它们本来就是靠移动令实现的）；「追击宿敌 / 扑杀弱敌」仍然只改 AI 选的行为，不受它影响。
日志：`[ai] 驱动 <人> → 驰援/回防/扑向/追击宿敌 …` 每次一行，`[ai] drive 巡 部队=… 驰援=… 回防=…`
和 `[ai] drive 检查=… 命中=…` 每游戏小时各一行。

配置开关：`ai_war` / `ai_peace` / `ai_join` / `ai_relation` / `ai_enable`（目标评分）/
`ai_army_ban`（默认**关**）。

`personality_weight`（默认 1.0）按 `1 + (PM系数 - 1) * weight` 等比缩放偏离量——
weight=1 就是 PM 原值，0 就是全关，不改变公式形状。
`ai_max_delta`（默认 2.5）只是**安全上限**，比 PM 最宽的劫掠档略紧，正常碰不到。

默认只调分不直接改结果；两个**越线项**是 `ai_drive`（默认开，替 AI 下命令）和 `ai_army_ban`（默认关，直接否决拉军团）。

要从 PM 搬下一个域：在 `PersonalityModifiers` 加一个方法（连同出处注释和 clamp 区间）→
在 `Server\PersonalityHooks.cs` 的 `Install()` 里加一行 `TryPatch(...)` + 一个后置。
不用碰别的地方。

调试：`debug_log=true` 时每次命中打一行
`[ai] 宣战 <领主名> x1.082`；启动时打一行
`[ai] 性格挂点 : war,peace,join,relation  maxDelta=0.150 weight=1.000`。

**记忆层目前只做记录**：除了「好感 → 行军目标分」这一处（`ai_weight`，设 0 即断开），
记忆不驱动任何行为。记忆怎么影响行为（俘虏处置、婚姻接受度、关系涨落）以后单独讨论。

## 自检

离线（不启动游戏）：

| 脚本 | 验什么 |
|---|---|
| `tools\selftest-lctactics.ps1` | 原 WarCouncil 自检的合并版：真实 `PartyThinkParams` 改分、四条战术规则与边界、旧配置迁移界面、独立模块已移除、人格驱动仍可明确越权 |
| `tools\selftest-lcai.ps1` | 原版五个决策方法还在、返回类型没变；`PersonalityModifiers` 的系数都落在 PM 的 clamp 区间内、`personality_weight=0` 恒为 1.0；第三方介入的 8 档动作与优先级顺序；背刺士气/记忆只在正常入场或小时核单的共同完成口结算，间谍无到站播报 |
| `tools\selftest-lcwire.ps1` | 接线自检：`TryPatch` 点名的后置方法是否真的存在（按名反射，改名 = 静默失效）、tag 不重复、`Config` 的键集合 == 管理器 schema 的键集合（两侧逐键比对，见 `Config.cs`）、`ai_war_exhaustion` 是否真的拦住累积。**改任何 Harmony 目标名或配置键后跑一次** |
| `tools\selftest-lcsection.ps1` | `LoadMovieAux` 后置已挂、原版分区控件可反射解析、两个分区已登记（家族界面两个按钮已搬到 MultipleFix，由 `selftest-multiplefix.ps1` 验） |
| `tools\selftest-lcipc.ps1` | 主 DLL 无 Coop 依赖；英雄事件、性格世界状态与行为播报消息可序列化，订阅→缓存→Drain 链路可用，行为包只消费一次，十类战报文案齐全、玩家势力范围过滤完整且间谍不播；种子请求按 peer 排队且应答只消费一次；旧外观/装备桥已删除。三条角色状态写命令均由 `selftest-multiplefix.ps1` 验证 |
| `tools\selftest-lcseed.ps1` | 旧档 StringId 结果不变、pending 不冒用旧算法、同种子双端复算一致、异种子隔离、读档恢复、真随机生成、坏数据拒绝与生命周期接线 |
| `tools\selftest-lcguard.ps1` | GameTexts 兜底补丁挂在预期方法上 |
| `tools\selftest-sync.ps1 -Module LivingCharacters` | 双端 `CoopSync.dll` 同一份、`SyncEnvelope` 字段形状、`SyncWriter/SyncReader` 往返、`SyncKernel` 入口齐全、主 DLL 不引用 Common/protobuf/CoopSync/Harmony（见 `libs\CoopBridge\Sync\SyncKernel.cs`） |

进游戏：

在 `CoopData` 放一个空文件 `LivingCharacters.selftest`，进战役后自动运行并改名为 `.done`。
日志：`CoopData\LivingCharacters.log`。

测试服（`tools\testserver`）默认会把 `COOP_DATA_DIR` 指到用户 CoopData，
所以要显式覆盖：

```powershell
$env:LC_DATA_DIR = "<repo>\_build\testserver\data"
$env:LC_LOG_DIR  = "<repo>\_build\testserver\run"
```

## MVP 范围

- 性格：10 维（vanilla 5 特质派生）、8 标签、6 组合人格；
- 记忆：婚姻 / 处决亲属 / 战斗胜负 / 释放俘虏 / 掠夺村庄 / 封地易主；
- AI：`TargetScoreForFaction` ±15%；
- 客户端播报：启动提示、本地玩家相关的处决/释放/战斗消息，以及服务端实际发生的性格驱动、第三方到场与复仇立誓彩色战报（间谍除外）；
- 百科页：人物页「信息」下面有「更鲜活的角色」区块（性情 + 10 维数值，可选近期观察），
  见「百科区块」一节；区块装不上时退回纯文本追加；
- 不做：服务端权威对话、血仇、私仇、婚姻态度、Mission。

## 冒烟结果（2026-11-25）

- 双端 `dotnet build` 通过；
- `tools\testserver` 50 秒：`Serving True`；
- 日志确认 `MarriageAction.Apply patched`、`target-score patched: DefaultTargetScoreCalculatingModel`；
- selftest：`target method=True patched=True marriage=True`，
  性格向量正常、`affinity 0.000 -> 0.320`、`records=1`。

