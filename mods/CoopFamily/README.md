# CoopFamily —— 联机用「家族 / 婚姻 / 生育」规则模组

给 Bannerlord Coop（v0.1.7 / 游戏 v1.4.8）专用服务器做的规则模组：同性/近亲婚姻、快捷求婚、多配偶（后宫，第一个娶的是正妻、后面的是妾室）、抢婚、子女上限（家族上限 + 单人上限）与入族、生育概率、快速成长。
服务端权威：**婚姻判定只在服务端**（`FamilyRules.EvaluateMarriageRequest`），客户端不跑规则，只做对话可见性的粗筛，并应用服务端广播的配偶文档（`doc=spouse`）。

- 当前版本：**1.1.3**（版本号在 `CoopFamily.csproj` 与 `ModuleTemplate\SubModule.xml`，两处必须一致）
- 玩家说明书：[release-docs/安装说明.txt](release-docs/安装说明.txt)（会随构建拷进模块目录）
- 跨端约定见 [同步层重设计](../../docs/design/同步层重设计.md)；设计文档与调研记录查 git 历史。

## 构建

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File mods\CoopFamily\build.ps1
```

产物 `stage\CoopFamily\`（已 gitignore）：`SubModule.xml`、`安装说明.txt`、`bin\Win64_Shipping_Client\CoopFamily.dll`、`bin\Win64_Shipping_Client\CoopSync.dll`、`bin\Win64_Shipping_Server\CoopFamily.dll`、`bin\Win64_Shipping_Server\CoopSync.dll`。

单目标 `netstandard2.0`：**客户端与服务端装同一份 DLL**，运行期用 `CoopBridge.Env.IsServer / IsClient` 分流。Harmony 走 `CoopBridge.HarmonyHost`（反射 Coop 已加载的那份 0Harmony，自己不引用、不自带）。日志 / 路径 / 配置 / 反射 / 网络 / 玩家探针 / 同步内核都在源码级共享库 `libs\CoopBridge`（编进本 DLL，不是独立模块）。`CoopSync.dll` 是**唯一的跨端消息程序集**（`libs\CoopSync`，六个模组双端装同一个文件），`build.ps1` 会把它拷到双端 `bin`。主 DLL 不引用 `Common.dll` / protobuf-net / 0Harmony。

## 同步（一条通道：C 命令 + D 文档）

跨端只有 `CoopSync.SyncEnvelope` 一条通道（六个模组双端同装 `CoopSync.dll`，由 `SyncKernel.Init` 在 Common 载入后反射加载），本模组用其中两条车道 —— 完整规范见 [../../docs/design/同步层重设计.md](../../docs/design/同步层重设计.md)。

- **C 命令**（`MarryCommand.cs`）：客户端发 `marry.request` / `marry.seize`，只带目标英雄、槽位、聘礼；服务端先用 `SyncKernel.ResolveHeroId(peer)` 认出「你是哪个英雄」（客户端自称的 actor 不可信），再走 `FamilyRules.EvaluateMarriageRequest` 判定，通过才应用。同一条 `RequestId` 幂等，回执单播给发起者；**客户端零乐观写** —— 指针等 D 文档回来才动。
- **D 文档**（`SpouseSync.cs` + `SpouseGraph.cs`）：`docKey = "spouse"` 是**整图**，不是 per-hero。每条 `{heroId, 正妻, 妾室[], 已故[]}`；服务端在婚礼后、丧偶后整份 `PublishAll`，`Rev` 只增；客户端只应用更新的一份，应用时裸写 `_spouse` 字段（不走 `Hero.Spouse` setter —— 它会反向写对端、把旧配偶推进 `_exSpouses`），多出来的边清掉、缺的 `exSpouses` 用 `Polygamy.AddExSpouse` 补齐，最后刷新当前百科页。
- **M 变更**：真正动配偶关系的那一步只走 Coop 有补丁的入口 `MarriageAction.Apply`（多配偶补丁挂在这里），不裸写同步字段。

三个实现决定：

1. **整图而不是 per-hero key**：`SyncKernel.ReceiveDoc` 对未注册的 key 也会先记 rev，per-hero 拆分后新出现的 key 会永久丢 rev；一次婚姻同时改锚点、新妻、前妻、被抢前夫和两侧 `exSpouses`，必须原子。
2. **客户端不跑规则**：`ClientPolygamyPatches` 只保留「这个选项该不该显示」的粗筛，`DialogueApi.BlockReason` 只是置灰提示；`StartBarter` 先发命令给服务端，服务端说行才行动。
3. **每日 RepairAll 已删**：`FamilyBehavior` 的每日 tick 只打诊断 + `Polygamy.ResetGate()`；平时只在丧偶时修一次（`Polygamy.Repair`）。

## 安装 / 卸载

```powershell
# 装到本机的服务端 + 客户端（会检查 DLL 是否被占用）
powershell -NoProfile -ExecutionPolicy Bypass -File mods\CoopFamily\install.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File mods\CoopFamily\uninstall.ps1
```

`install.ps1` 会：拷模块 → 往 `server-config.json` 的 `modules` 加 `"CoopFamily"` → 在启动器 `LauncherData.xml` 里勾选。换机器用环境变量覆盖路径：`COOP_SERVER_ROOT` / `BANNERLORD_ROOT`。

## 配置

配置在 **`CoopData\mod-config.json` 的 `familyRules` 段**（管理器「模组配置」页写的就是它）。这一段**不随 Coop 同步**（`ModConfigData` 把它当未知键，`NetworkLoadModConfig` 只发 `modOptions`），所以：

- **服务端那份是权威的**：能不能结婚、子女上限、生育概率都由它决定；
- 客户端那份只影响**界面显示**；读不到时用 `Config.CreatePermissiveClientDefaults()` 的宽松默认值（关系门槛 0、同性/近亲允许、多配偶开），避免"只有主机能看到求婚"；
- `minRelationForMarriage` 只有**显式配置过**才生效（`RelationGateConfigured`）。
- `perHeroChildLimit`（默认 3）是**单人**上限：父母任一方自己活着的孩子达到这个数就不再怀；一夫多妻时按父母各自的孩子数分开算（`FamilyRules.CheckPerHeroChildLimit`），`0` = 关闭、只按家族上限（`playerMaxChildren` / `lordMaxChildren`）。

键的完整列表见 `Config.cs` 与说明书。

## 日志

`Modules\CoopFamily\CoopFamily.log`（测试/多开时用环境变量 `COOPFAMILY_LOG_DIR` 指定目录，两端各写自己那边的那一份），格式：

```
MM-dd HH:mm:ss [S|C][LEVEL] 正文
```

`S` = 专用服务器，`C` = 客户端；同机、或都设了同一个 `COOPFAMILY_LOG_DIR` 时会写进同一个文件，所以每行都必须带角色标记。**求婚对话在 LivingCharacters**（见那边 `Dialogue\`），所以「选项为什么是灰的 / 为什么不出现」分两处：

- **门槛（置灰原因）在 LivingCharacters 的日志**：`[dlg] ...` + `CoopData\LivingCharacters.log`；
- **机制侧拒绝的原因在本模组**：`[api] 提亲选项置灰：好感不足 relation=12 | …`（同一个对象只在结论变化时打一行），以及 `InstantMarriagePatches` 服务端校验失败的行。

## 服务端自检

在 `CoopData` 放一个 `CoopFamily.selftest`，内容决定跑什么（跑完自动改名 `.done`）。除 `players` / `report` / `list` 外都会改存档，务必对着存档副本跑。

| 内容 | 作用 |
|---|---|
| `players` | 打印玩家表 / 玩家英雄 / 玩家家族 / 多配偶状态，并跑一遍 `RepairAll`（一次性全量修复，不是每日纠偏） |
| `players:break` | 同上，但先清掉每个玩家英雄的正妻指针再修（验证修复覆盖面） |
| `report` / `report:名字` | 只报告某个英雄的配偶状态 |
| `list:关键词` | 按名字/id 列英雄 |
| `marry:Hero_A:lord_B` | 直接给两个英雄办结婚 |
| `名字:3` | 对指定英雄连娶到 3 个（**会改存档**，只能在副本上跑） |

客户端百科显示（正妻 / 妾室）另有不启动游戏的离线自检：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-coopfamily-client.ps1
```

它加载游戏 DLL + Coop 的 0Harmony + 本模组的 DLL（双端同一份），验证：两条百科 Harmony 补丁（`EncyclopediaHeroPageVM.Refresh` / `ConversationHelper.GetHeroRelationToHeroTextShort`）挂得上；`Hero.get_Spouse` 闸门与 `MarriageAction.Apply` 补丁挂得上（**没有**挂 `ApplyInternal`）；三条原版对话条件补丁与调情台词选词规则四种组合都对；`SpouseSync` / `MarryCommand` 入口齐全；`SpouseGraph` 的文档编解码往返一致；`FamilyRules` 的纯规则（同性 / 近亲 / 子女上限）；服务端那两组补丁（`MarriageAction.Apply` + `DefaultMarriageModel` 六个成员）也能挂上（离线进程里 `GameInterface` 没加载，Coop 内部两条补丁会跳过，属预期）；外加 DialogueApi v1 契约与 LivingCharacters 反射桥。

## 代码地图

| 文件 | 管什么 |
|---|---|
| `SubModule.cs` | 入口：`Log.Init` / `Env.Refresh` / 读配置、替换 Pregnancy 模型、注册 behavior、`SpouseSync.Install()` / `MarryCommand.Install()`、挂补丁（客户端专属补丁一律 `if (Env.IsClient)` + try/catch） |
| `SpouseGraph.cs` | 配偶状态的**整图快照 + 编解码**：每条 `{heroId, 正妻, 妾室[], 已故/前任[]}`；`TrySnapshot()` 单次遍历 `Hero.AllAliveHeroes`，异常或超限返回 false，不发布半份图 |
| `SpouseSync.cs` | **D 文档**（`DocKey = "spouse"`）：服务端婚礼/丧偶后整份 `PublishAll`，客户端 `OnDoc` 应用并刷新当前百科页；服务端只发布、不应用 |
| `MarryCommand.cs` | **C 命令**（`marry.request` / `marry.seize`）：服务端 `ResolveHeroId` 认人 → `FamilyRules.EvaluateMarriageRequest` 判定 → `MarriageAction.Apply` → `SpouseSync.PublishAll`；客户端只有 `Request(...)` 一个发送入口 |
| `DialogueApi.cs` | **对话层的机制入口**（求婚对话在 LivingCharacters）：`LocalPlayer` / `CanOffer` / `BlockReason` / `StartBarter`。`BlockReason` 只是置灰提示，`StartBarter` 先发 `marry.request`、发不出去才退回原版聘礼对话；跨模组契约 v1，对方用反射调用 |
| `FamilyMarriagePatches.cs` | **补丁原版 `DefaultMarriageModel` 的六个成员**（年龄 / 配对判定 / 未婚判定 / 婚后家族 / NPC 概率）。不整模型替换，Coop 的 `PlayerMarriageModelPatches` 因此仍然生效。`BeginForcedPair` / `EndForcedPair` 给服务端命令提供玩家与 NPC 的强制配对通道；当前业务规则拒绝玩家↔玩家请求，不会翻过 Coop 的拒绝结果 |
| `FamilyPregnancyModel.cs` | `PregnancyModel`：孕期/概率/双胞胎 + 每日怀孕判定 |
| `FamilyRules.cs` | 纯计算（玩家英雄识别、子女计数、生育容量、各项 `CheckXxx`）+ **服务端唯一婚姻判定入口 `EvaluateMarriageRequest`**：按顺序调用各项检查，返回 null 表示通过，否则是给玩家看的中文原因 |
| `FamilyBehavior.cs` | 出生改族、快速成长、丧偶修复（`DetachDeadSpouse` → `Repair` → `ResetGate` → `SpouseSync.PublishAll`）；每日 tick 只打诊断 + `ResetGate` |
| `Polygamy.cs` / `PolygamyPatches.cs` | 多配偶的数据模型与 Harmony 补丁（第一个娶的是正妻，其余是妾室）。裸写配偶只有 `Polygamy.SetSpouseRaw` 一个入口；结婚补丁挂在 `MarriageAction.Apply`（客户端被 Coop 拦在 `Apply`，`ApplyInternal` 根本不会执行），配偶拓扑变了就 `SpouseSync.PublishAll` |
| `InstantMarriagePatches.cs` | **仅服务端**（客户端进来直接 return）：放开恋爱等级校验、按配置计算聘礼、接管"直接求婚"上下文 |
| `ClientPolygamyPatches.cs` | 客户端：原版求婚对话条件的**可见性粗筛** + 调情台词按「对面性别」选词（修同性配对冒异性台词）。**不判定能不能结婚** |
| `ClientEncyclopediaPatch.cs` | 客户端：百科家族栏列出妾室，关系显示「正妻 / 妾室」 |
| `CoopPlayerBridge.cs` | 反射访问 Coop 的 `IPlayerManager`，列出所有玩家英雄 |
| `Config.cs` | 配置模型：`Cfg.Load("familyRules")` 读段，默认值与 `Describe()` 都在这儿 |
| `PolygamySelfTest.cs` | 服务端自检（只在 `CoopData\CoopFamily.selftest` 存在时跑，正常游戏不会自动执行） |

**不要用 `Hero.MainHero` 或 `Clan.PlayerClan` 当"玩家"的判断依据。** 专用服务器上 `MainHero` / `PlayerClan` 只指向其中一个玩家（后者甚至是个早就不用的旧家族），所有"这是不是玩家的"判断走 `FamilyRules.IsPlayerHero / IsPlayerClan / PlayerHeroes / LocalPlayerHero`（底层是 `CoopPlayerBridge` 的玩家表，离线时退到存档 json）。

## 已知限制与必须真机验证

- **服务端必须装同一份模组**：命令 30 秒收不到回执会回调 `ok=false`，提示「服务端没有回执（可能没连上服务器）。」，改动不落地；配偶文档同理（收不到就还是旧拓扑）。超时不会自动重发。细节以 `libs\CoopBridge\Sync\SyncKernel.cs` 为准。
- **显示和判定可能不一致**：`familyRules` 配置段不随 Coop 同步（见上面「配置」），客户端拿的是自己的宽松默认值，所以「对话里能点」不代表服务端一定放行 —— 最终以回执为准。
- **整图有人数上限**：`SpouseGraph.MaxEntries` 超限时拒绝发布（宁可不发也不发半份），大后期存档出现这条日志说明该换成分片方案了。
- **这些路径必须真机验证**（离线自检覆盖不到）：玩家与 NPC 的同性/近亲配对、玩家↔玩家请求被拒绝、抢婚（`marry.seize`）后对方原配偶的 `exSpouses` 与百科显示。都对着存档副本的两个客户端跑。

## 发布流程

1. `tools\bump-version.ps1 -Mod CoopFamily -Version X.Y.Z`
2. 更新 `release-docs\安装说明.txt`
3. `build.ps1` → 打 zip → `git commit` → `git tag CoopFamily-vX.Y.Z`
