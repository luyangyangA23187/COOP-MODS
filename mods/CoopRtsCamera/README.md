# CoopRtsCamera

把 RTS Camera 的两块能力搬进 Coop 1.5.7：战场自由相机与命令指挥层。两者都只在客户端安装，
服务端加载同一份 DLL 但只读配置；参数表见 `Config.cs`、`Camera/`、`Command/` 的 `*Config.cs`。

## 装在哪

| 端 | 位置 |
| --- | --- |
| 客户端 | `<游戏>\Modules\CoopRtsCamera\` |
| 服务端 | `COOP 1.5.7\DedicatedServer-v019\engine\Modules\CoopRtsCamera\` |

双端必须是同一份 DLL、同一份 `SubModule.xml`（Id `CoopRtsCamera`、Version `v0.1.0`），
否则 Coop 拒绝加入。`tools\selftest-rtscamera.ps1` 会校验双端哈希与版本。

服务端放哪一份都行：

- `stage\CoopRtsCamera\`（整套，和客户端一样）：已实测可跑，`SubModule.xml` 带 `IsNoRenderModeElement = false`，
  专用服务器（NoRenderMode）会按该标签跳过子模块加载，相机与指挥都不装，服务器照常 `SERVING`。
- `stage\CoopRtsCamera.Server\`：`SubModule.xml` 里没有 `<SubModules>`，把「不加载 DLL」写成显式，
  日志里不会出现跳过子模块的痕迹。想要确定行为就用这一份。

两种都保留同 Id 同版本，Coop 的模块校验只看这两项。

服务端不运行本模块的子模块（相机与指挥都在客户端），首次把它加进 `server-config.json` 的 `modules` 后，
仍按既有约束用两步开新档。

## 相机（默认开）

`camera_enabled = true` 时战场里即可用，不改任何同步字段，也不发网络消息。

| 键 | 作用 |
| --- | --- |
| `camera_toggle_key`（F10） | 进出自由视角 |
| `camera_hud_key`（F11） | 隐藏/恢复 HUD |
| `camera_follow_agent_key`（F9） | 跟随/取消跟随自己的英雄 |
| `camera_follow_formation_key`（F8） | 跟随/取消跟随编队（优先英雄所在编队，否则最近的己方编队） |

自由视角期间：`WASD` 平移（水平方向归一化，斜向不加速、俯仰不影响速度）、`Q/E` 升降、
滚轮默认压/抬相机高度（按住左 `Ctrl` 才改视场角，范围 `camera_min/max_view_angle`）、
右 `Ctrl` + `↑`/`↓` 以 1.25/0.8 倍调速、右 `Ctrl` + 中键复位。
高度被夹在 `camera_min_height`/`camera_max_height`，位置被夹在战场边界内。
水平速度随高度最多放大 30 倍、升降最多 20 倍，`camera_move_speed` 是总倍率；
进视角时沿视线抬高 `camera_raised_height`（默认 10 米，视线太平时按向下 0.75 重算）。

转视角有三条路径——RTS 模式下光标可见，`GetMouseMove*` 恒为 0，只读原始增量会完全不动：
按住右键拖拽（拖过整屏宽约 172°）、光标贴边持续转（左右两侧全高、上下只认中间竖带，避开角落面板）、
光标隐藏时用原始鼠标增量；摇杆在鼠标不活跃时优先，任何路径都不需要手柄以外的前提。
`camera_rotate_sensitivity` 对三者同时生效，实际转速再乘屏幕当前视场角与游戏内鼠标灵敏度。

原版按 `F` 从英雄视角接管士兵（`Mission.CanTakeControlOfAgent`）会破坏 Coop 的主控记账，
自由视角开启期间由前缀直接返回 false（`Camera/CameraTakeoverGuard.cs`），退出时摘掉。

进入自由视角时按 `camera_hero_control` 处理英雄：
- `none`（默认）**不改 `Agent.Controller`**，只停原版主控输入（`MissionMainAgentController.Disable()` + 每帧 `IsDisabled`），
  并挂前缀让原版准心不再显示；退出时恢复 HUD、准心与输入。
- `ai` 把本机英雄的控制器置为 `AgentControllerType.AI`，退出时还原（只在英雄仍是 `Mission.MainAgent` 时写回）。
- `player` 只换相机，WASD 与鼠标仍驱动英雄（观察与操作会打架，只用于排查）。

进入自由视角时默认**不隐藏 HUD**：原 mod 用 `MBDebug.DisableAllUI` 一把藏掉整个界面，但它自己重做了命令面板。
`camera_hide_hud_on_enter = true` 可恢复原版行为，`F11` 随时切换（藏的是整个界面，包括编队面板）。

部署结束开战时按 `camera_exit_on_battle_start`（默认 `true`）自动退出并把控制权交还英雄，
否则英雄会在整场战斗里站桩。拍照模式与战斗结束（`Mission.State` 为 `EndingNextFrame`/`Over`）也会退出。

`camera_give_hero_to_ai = true` 等价于 `ai`（老键保留；与 `camera_hero_control` 同时出现时一律以 `camera_hero_control` 为准）。
`ai` 会改本机 `Agent.Controller`，Coop 仍把该英雄当玩家单位；若控制器被网络侧改回，
日志打 `[camera] 英雄控制器被外部改回`。攻城器械/拍照模式（`CustomCamera`）下按 F10 直接拒绝，避免冻住英雄。

## 指挥层（默认关）

`command_enabled = false` 是默认值：命令只作用于本机名下编队，但「本机下令能否让联机里所有人看到部队移动」
尚未实测，确认后再打开。打开后按住 `command_key_modifier`（默认 `LeftAlt`）触发：

| 操作 | 行为 |
| --- | --- |
| 修饰键 + 左键点地 | 移动（`command_formation_lock = true` 时保持各编队相对位置） |
| 修饰键 + 左键拖过 `command_drag_threshold` | 沿拖出的线段列阵并转向 |
| 修饰键 + 队列键 + 左键 | 追加一条移动指令，到位后自动执行下一条 |
| 修饰键 + 宽度键 + 左键横拖 | 改编队宽度（夹在编队自身最小/最大宽度内） |
| 修饰键 + 左键点己方编队 | 选中/取消选中（原版一次性下令作用于全部选中编队） |
| 修饰键 + `C` / `B` / `G` / `H` | 冲锋 / 防守（含盾墙 + 停火）/ 面朝敌 / 跟随我 |
| 修饰键 + `V` | 齐射：先压火 `command_volley_hold_seconds`，再自由射击 `command_volley_fire_seconds`，循环 |
| 修饰键 + 中键点敌方编队 | 让选中编队冲锋该编队 |
| 修饰键 + `A` / `D` | 全选 / 清除选择 |

队列在本模块的 `MissionBehavior` 里推进，不 patch `Formation.Tick`；下发一律走
`team.PlayerOrderController` 或逐编队的 `Formation.SetMovementOrder`，即原版下令通道。

门禁（`Command/CommandGate.cs`）：目标必须是 `Mission.PlayerTeam` 的编队、`!formation.IsAIControlled`、
将军或本人是 `formation.PlayerOwner`、编队里有能动的人；任一条不满足整条命令被拒并落一行日志。
修饰键按住期间用 `OrderTroopPlacer.SuspendTroopPlacer` 压住原版左键下令，松开立刻还回去。

## 命令面板（默认开）

自由视角下原版编队面板照常可用。原 mod 的做法是给面板打一组行为补丁，这里只搬行为，不改 UI 外观：

| 键 | 作用 |
| --- | --- |
| `orderui_enabled` | 总开关；关掉后完全走原版 |
| `orderui_open_in_free_camera` | 自由视角下允许打开面板；队伍里没有你手下的兵时仍按原版拒绝并提示 |
| `orderui_keep_panel_open` | 执行命令后不收起面板；`Esc` 仍然能用（有选中命令集时先取消选中，再按一次关闭面板） |
| `orderui_drag_anchor` | 拖拽下令的起点固定为按下时的鼠标位置，相机移动不再拉偏线列 |

补丁点：`MissionOrderVM.CheckCanBeOpened`（自由视角下绕过「主英雄不在控制中」）、`OnEscape`（放行给原版，同时记下
「这次是玩家主动关」）、`TryCloseToggleOrder` 后置（只有非玩家主动的关闭才立刻重开，例如下令后原版自动收起）、
`ViewOrders`（玩家自己按开关键时放行，面板才会真的收起）、`OrderTroopPlacer.GetScreenPoint`（拖拽起点用按下时的鼠标位置）、
`UpdateFormationDrawing`（光标可见时清掉「0.3 秒内短按」判定）、`GauntletOrderUIHandler.OnMissionScreenTick`（面板开着时让光标可见）。
任一目标方法在 1.5.7 里找不到时只落一行 `[orderui] 1.5.7 里找不到目标方法，跳过补丁：…`，不影响其它补丁。

面板开着时不再隐藏光标（原版面板要用鼠标点命令条），也不阻止相机继续移动，和原 mod 在这一点上不同。

## 没搬的东西

- 阵亡后接管士兵或队友、切阵营、全体无敌、Naval 船只与 `F5` 开船。
- 时间流速、侦察与战术决定相机距离、以及按侦察反向加经验。
- 兵牌显示当前指令（原 mod 靠让 `MoveVisualOrder.IsTargeted()` 返回 `true`，把移动令塞进原版兵牌图标；
  评估见 `_scratch\rts_audit\ui_badge.md`，需要时再加）。
- 命令面板打开时让出相机输入（原版 `SwitchFreeCameraLogic` 会暂停视角，本模块不暂停）。
- 慢动作/快进、鼠标选人、观战 UI、被俘后视角。
- 原 mod 靠 transpiler 的效果：两处 `OrderController` 修正、`MissionState` 快进、编队宽度与间距的
  AI 全局修正。`HarmonyHost` 支持 transpiler（`TranspilerAdapter` 影子指令适配），这几条没搬是因为
  `MissionState` 快进与时间同步冲突、编队全局补丁会改到 AI 编队。
- 原 mod 逐 agent 改 AI 输入实现的齐射与防守姿态：客户端改了不复制、服务端不认，这里退化成公开的开火令与姿态令。

## 验证

离线：`tools\selftest-rtscamera.ps1`（依赖面、`[DefaultView]` 挂载契约、配置键与模板一致、双端同哈希）。

联机看日志 `rts_camera.log`：

- 相机：`[camera] 视图就绪` → `[camera] 进入自由视角` → `[camera] 退出自由视角`。
  没有「视图就绪」说明 `[DefaultView]` 没被 `ViewCreatorManager` 收进（换模块清单或首启后重开游戏）。
- 指挥：`[command] 指挥层就绪`；下令被拦时是 `[command] 拒绝下令：…`，队列是 `[command] 入队移动指令` 与
  `[command] 队列出队: 移动 N 个编队`。
- 若整条命令一律被拒且日志是「编队当前由 AI 接管」，先看 `coop.debug.battle.formation_control_state`
  里 `ai=`/`playerOwner=`：这表示 Coop 把本方编队标成了 AI，本模块会正确地不下令。
