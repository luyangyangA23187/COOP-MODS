# CoopQuest —— 通用任务中间层

源码级共享库，用法与 `libs\CoopDialogue` 相同：宿主模组在自己的 csproj 里
`<Compile Include="..\..\libs\CoopQuest\**\*.cs" LinkBase="CoopQuest" />`，不新增程序集、不改 Coop。

服务端保存完整任务状态并向客户端发布 `coopquest.state` 文档；客户端只把本地主英雄的任务镜像成
原版任务日志里的显示条目（`QuestBase` 子类），不执行游戏逻辑、不发奖励、不进入存档。当前只支持进行中任务，不支持旧任务历史。

## 接入

1. 宿主在 `OnGameStart` 的 `Session.NotifyNewGame(...)` 之后调用
   `QuestApi.SetLocalHeroProvider(() => 本地主英雄)`（客户端用）和 `QuestApi.Install(starter, "模组标签")`。
2. 在游戏线程上调用 `QuestApi.Register(new QuestDefinition(id, title, body, objective, maxProgress))` 注册任务模板。
3. 宿主 `OnApplicationTick` 每帧调用 `QuestApi.Tick()`。
4. 服务端调用 `QuestApi.Assign(heroId, questId, giverHeroId = null)` 派发任务；`SetProgress(heroId, questId, current)`
   更新进度；`Complete(heroId, questId)` 移除任务。`Has` / `Progress` 可查询服务端状态。

演示实现的宿主接入见 `mods\LivingCharacters\Quest\LcQuests.cs`。

## 调试控制台

当前宿主 LC 注册 `coop.debug.quest.*` 指令（`mods\LivingCharacters\Quest\LcQuestCommands.cs`），
安装任务层时调用 `CommandLineFunctionality.CollectCommandLineFunctions()` 使其在控制台可用。
读取类命令可在双端使用，写操作只在服务端控制台生效：

- `coop.debug.quest.help`：列出全部命令。
- `coop.debug.quest.defs`：列出已注册任务定义。
- `coop.debug.quest.list [heroId]`：列出服务端进行中的任务。
- `coop.debug.quest.heroes [filter]`：不带参数列出 `Player` 系英雄；带过滤词按 Id 或名字搜索存活英雄。
- `coop.debug.quest.give <heroId> <questId> [giverHeroId]`：派发任务。
- `coop.debug.quest.progress <heroId> <questId> <current>`：设置进度，自动限制到 `0..Max`。
- `coop.debug.quest.complete <heroId> <questId>` / `coop.debug.quest.cancel <heroId> <questId>`：移除任务。
- `coop.debug.quest.reload`：从磁盘重新读取当前战役的任务状态并发布。

示例：`coop.debug.quest.give Player coopquest.demo.letter`。
命令字属于宿主层；多个宿主嵌入本库时不要重复注册同名组，其他宿主需要自己的命令入口。

## 存储

服务端按 `Campaign.Current.UniqueGameId` 把状态保存到
`CoopBridge.Paths.DataRoot\CoopQuest\store\<campaignSlug>.cq`（可用环境变量 `COOP_QUEST_DIR` 覆盖根目录）。
文件是可读的转义行协议，格式见 `QuestStore.cs`；这样不需要改动旧存档即可注入或迁移任务状态。

## 限制

- 每个任务标题最多 120 字符，描述/目标最多 512 字符；每英雄最多 32 个任务、全局最多 256 个；进度上限 999。
- 目标只有一条进度条；任务完成/过期/失败的历史记录未实现。
- 仅服务端权威；客户端 `Assign`/`SetProgress`/`Complete` 返回 `false`，不会改本地状态。
- 需要宿主已初始化 `libs\CoopBridge` 的日志/环境；本库调用 `SyncKernel.Init(宿主标签)`，复用宿主的 `SyncKernel.Tick()` 主循环。
