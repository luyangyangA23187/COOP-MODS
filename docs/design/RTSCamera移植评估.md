# RTSCamera 移植评估

对象：RTS Camera v5.5.5（`RTSCamera` + `RTSCamera.CommandSystem`），目标 1.5.7 线。

## 结论

- 搬：自由视角、观战跟随、隐藏 HUD、相机选项。纯客户端本地。
- 改后搬：指挥层（拖拽下令、相对位置锁定、宽度、队列、齐射、集火），只对本机权威部队生效。
- 不搬：接管他人/士兵、切阵营、无敌、Naval 船只、面板重做、transpiler、改 AI 模拟的补丁。
- 先测：客户端本地下令是否真的改变部队行为。它决定指挥层做不做。

## 对象

| 项 | 值 |
|---|---|
| 模块 | `RTSCamera`、`RTSCamera.CommandSystem`，v5.5.5；另有运行时组件 `RTSCameraAgentComponent` |
| 依赖 | 硬依赖 `Native`/`SandBoxCore`/`Sandbox`/`CustomBattle`/`StoryMode` v1.5.7；`DedicatedServerType=none`；自带 `0Harmony.dll` 与 Gauntlet 资源包 |
| 补丁 | 跨战役、mission、Gauntlet 三层大量挂点，含 transpiler（`Patch_OrderController`、Naval 两处）；补丁签名直接用 `Harmony`/`CodeInstruction` |
| 配置 | 一整套选项菜单，写 `Configs\RTSCamera\` 与 `Configs\MissionLibrary\` |

## 判据

| # | 约束 | 出处 |
|---|---|---|
| C1 | 相机与 HUD 是逐客户端本地状态，不参与同步 | 现有模块无相机同步代码 |
| C2 | 战斗由一个玩家客户端当 host | `mods\CoopBattleImmersion\Battle\BattleHostProbe.cs:8` |
| C3 | 没有玩家指令同步；AI 只在 host 模拟 | `mods\CoopBattleImmersion\README.md:33`、`:34` |
| C4 | 服务端不建 Gauntlet，mission 相关补丁按端短路 | `libs\CoopUiExtender\README.md` |
| C5 | 双端模块 id + 版本必须一致，不能只装客户端 | `AGENTS.md` §6 |
| C6 | 不引用 0Harmony；`HarmonyHost` 没有 transpiler | `libs\CoopBridge\HarmonyHost.cs:315` |

## 功能矩阵

| 功能 | 结论 | 落地 |
|---|---|---|
| 自由视角、相机移动/旋转/升降、相机选项 | 搬 | 新模块的 `MissionView` |
| 抬升相机、跟随编队、观战跟随 | 搬 | 只跟随，不改控制权 |
| 隐藏 HUD | 搬 | 热键 |
| 点选士兵、兵牌选编队 | 搬 | 仅选择 |
| 阵亡后接管士兵/队友 | 不搬 | 观战替代 |
| 自由视角下英雄交 AI | 待实测 | 降级为英雄 Hold |
| 时间流速：暂停/慢动作/快进/藏身处自动快进 | 改造 | host 权威 + `SyncEnvelope` 广播 |
| 侦察与战术等级决定相机距离、反向加经验 | 改造 | 经验走命令到服务端执行 |
| 拖拽移动/朝向、相对位置锁定、宽度拖拽 | 搬 | 走原版 `OrderController` 公共 API；transpiler 部分放弃，个别边缘行为退化 |
| 指令队列 | 搬 | 纯本地状态，单端推进 |
| 齐射、防守姿态 | 待实测 | 改本机 agent 的 AI 输入标志 |
| 中键集火、面朝敌方编队 | 搬 | 目标编队是 puppet，观感可能与他端不同 |
| 方阵/圆阵/四角朝向/间距修正 | 谨慎 | 收敛到玩家队，否则他端看到的阵型不一致 |
| 兵牌与指示器增强 | 搬 | 增量 Gauntlet 控件 |
| 指挥面板重做（VisualOrder / Order UI） | 不搬 | 与 Coop、我们的 UI 冲突面太大 |
| Advance 落点修正（含 AI）、编队速度同步 | 不搬 | 改的是模拟层 |
| Naval 船只 RTS | 不搬 | 船只控制权同样是授权问题 |
| 切阵营、全体无敌 | 不搬 | 战果权威 |
| 指挥这场战斗（主角不参战） | 待评估 | 需服务端裁决玩家是否入场 |

## 落地

- 独立模块 `CoopRtsCamera`：双端同 DLL，服务端 `Env.IsServer` 短路；一期不新增 `IMessage`。
- 移植时必改三处：`OnSubModuleLoad` 的大 try 拆成逐个 try 并按端分流（服务端缺 ViewModelCollection，第一个 UI 补丁 JIT 失败会中断后面全部）；挂点全改 `HarmonyHost`；无门禁的 `Formation` 全局补丁收敛到玩家队。
- 不想加新模块的话，可先在 `CoopBattleImmersion` 里做原型再拆。

## 分期

| 阶段 | 内容 | 规模 |
|---|---|---|
| 1 | 相机、观战、隐藏 HUD、相机配置 | M |
| 2 | 指挥层，丢掉 transpiler 与面板重做 | L |
| 3 | 时间流速、侦察经验、指挥这场战斗 | M，依赖实测 |

## 先测两件事

1. 客户端对自己的编队下令后，部队是否真的走位（host 是否跟随），还是只有本机预览变化。
2. 非 host 是否本地模拟自己部队的 AI；本地改 `Scene.TimeSpeed` / `MissionState.Paused` 是否被 host 覆盖或造成位置分歧。
