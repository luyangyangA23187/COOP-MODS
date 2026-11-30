# Coop Battle Immersion（战场沉浸）

把 **Immersive Battlefields v3.7.0** 的战场氛围按 Coop v0.1.7 的约束重写：**不装原 mod**，
本模块自带实现。设计取舍见 `coop-mods\docs\research\战场沉浸-移植评估.md`。

工程形态：单目标 `netstandard2.0`，与服务器**同一份 DLL**；公共基础设施（日志/路径/反射/配置）
来自源码级共享库 `libs\CoopBridge`（编进本 DLL，不额外带文件）。

## 为什么不用原 mod

原 mod 唯一的 Harmony 补丁挂在 `OrderController.PlayOrderGestures` 上并返回 false，
而 Coop 在同一方法上挂了 `OrderVoiceContextPatch`（prefix `Enter()` / finalizer `Exit()` 维护
`contextDepth`），`Agent.MakeVoice` 只有在 `IsActive`（即 `contextDepth > 0`）时才被 Coop 拦下来
复制给队友。prefix 返回 false 会**跳过 Coop 的 `Enter()`，但 finalizer 照跑**，`contextDepth` 掉到 -1，
之后整场口令语音同步全失效（连编队选择语音一起哑）。

本模块**零 Harmony 补丁**，只用原版公开事件，所以 Coop 的语音管线原样保留。

## 功能

| 功能 | 实现 |
|---|---|
| 开战号角 | `MissionBehavior.OnMissionModeChange`：部署阶段结束对我方队/友军队各吹一次 |
| 我方号角 | `OrderController.OnOrderIssued`，按参与编队总人数选大小号 |
| 编队选中语音 | `OrderController.OnSelectedFormationsChanged`：选中时让该编队队长喊兵种名（原版只有发令者喊） |
| 敌方/友军 AI 号角 | `Formation.OnBeforeMovementOrderApplied` + `OnAfterArrangementOrderApplied`，同编队有冷却 |
| 命令播报 | `MBInformationManager.AddQuickInformation`（带说话人头像的左侧弹窗，中文台词） |
| 冲锋呐喊 | 下单冲锋后先挑离玩家近的，最多 20 人、且不超过编队 25%；第一声等 0.9 秒让玩家口令先出来，整拨摊到 4 秒内陆续 `Agent.SetWantsToYell()`（骑马单位改 `MakeVoice(Yell)`）；有全局冷却 |
| 自动卸马 | 步兵/弓兵编队指挥官下马；**默认关**，且只在战场 host 上执行 |

音效全部来自原版音效库（`event:/ui/mission/horns/*`、`event:/alerts/horns/*`），
模块**不含任何音频文件**，不需要 `module_sounds.xml`。

## 联机语义（重要）

- 号角/呐喊/播报都是**本机音画**，不写任何同步状态，不产生网络流量。
- **队友听不到你下的号角**：Coop 没有玩家指令同步，你的命令只在你本地生效。
  队友自己的号角他自己听得到。要做到"队友也听到你的号角"必须新增网络消息，本模块不做。
- **敌方 AI 号角默认只有 host 播**（`enemy_horns_host_only = true`）：敌我 AI 只在 host 上模拟，
  非 host 收不到编队事件。想要"每台都播"可设 false，但各端会不一致。
- **自动卸马**改的是 agent 状态，非 host 执行别人看不见，所以默认关 + 只在 host 生效。
- host 判定：用 `CoopBridge.CoopReflect` 解析 Coop 的 `Missions.Battles.CoopBattleController`，
  再读它的 `Session.IsLocalHost`（属性走 `get_` 方法）。注意 host 是**服务器挑的一个玩家客户端**，不是专用服务器。
  任何一步失败（单机 / Coop 没挂这个行为 / 程序集或成员改名 / getter 抛异常）都会写一条
  `[host-probe] host 判定不可用（原因），按非 host 处理：敌方号角 / 自动卸马等 host-only 功能静音`，
  然后按非 host 处理，不报错。另一种是「判定可用、但本机不是 host」：controller 与 Session 都解析到了、
  `IsLocalHost=false`，此时会写一条带 `instanceId` 的日志，说明本机没被选为这场战斗的 host（或战斗实例还没开始），
  两者要分开看。测试时可用 `force_host = true` 强制按 host 跑（**只给测试用**，正式联机请改回 false）。

## 安装

1. 把 `CoopBattleImmersion` 整个目录拷到客户端 `Modules\` 和专用服务器 `Modules\`（**两边 id + 版本必须一致**）。
2. `SubModule.xml` 里 `DedicatedServerType = none`：**专用服务器不加载本模块**，文件放在服务器上只用于
   Coop 校验模块 id + 版本（两边不一致会被拒入）。
3. 即使误在服务器进程里加载，代码也会在挂载行为前用 `Env.IsServer` 短路：服务器上不播任何音效、
   不订阅编队/命令事件、不执行自动卸马（HornPlayer/ShoutPlayer 还有一层兜底守卫）。
4. 首次进游戏会在 `Modules\CoopBattleImmersion\ModuleData\immersion_config.txt` 生成默认配置。

## 配置

配置读取顺序（`Config.Load` 走 `CoopBridge.Cfg`）：

1. `CoopData\mod-config.json` 的 **`battleImmersion`** 段（管理器/手改都行，JSONC 允许注释与尾逗号）；
   段存在且非空时**完全以它为准**，不会和下面的文本文件合并；
2. 段不存在时读 `Modules\CoopBattleImmersion\ModuleData\immersion_config.txt`；
3. 都没有才用代码里的默认值，并顺手生成默认文本。

关键项（`ModuleData\immersion_config.txt` 里的注释有全部 31 个键）：

```ini
enabled = true
player_horns = true            # 我方号角
player_horn_small = 50         # 小号人数阈值
player_horn_large = 250        # 大号人数阈值
battle_start_horn = true       # 部署结束吹开战号角
formation_select_voice = true  # 选中编队时队长喊兵种名
enemy_horns = true
enemy_horns_host_only = true   # 敌方号角只在 host 播
enemy_horns_skip_ranged = true # 敌方弓兵/弓骑兵不放号角（对齐原 mod 的「禁用敌方远程号角」）
horn_cooldown = 3              # 同编队号角冷却（秒）
popup = true                   # 命令播报（默认 25% 概率，对齐原 mod）
popup_frequency = 25
charge_shout = true            # 冲锋呐喊
mounted_shout_yell = true      # 骑马喊杀用 Yell（替代原 mod 的 MakeVoice 补丁）
auto_dismount = false          # 自动卸马（仅 host，会改 agent 状态）
force_host = false             # 仅测试：强制按 host 处理（正式联机勿开）
debug_log = false
```

## 日志

`Modules\CoopBattleImmersion\battle_immersion.log`（测试服可用 `BATTLEIMMERSION_LOG_DIR` 改目录）。
`debug_log = true` 时会有：

```
[horn:player] Charge 320人 -> event:/ui/mission/horns/attack (x,y,z)
[horn:enemy:Charge] 180人 -> event:/alerts/horns/attack
[shout] 排队 20 人（320人编队，上限 20 / 25%）
[dismount] Infantry 队长下马: ...
[stats] 号角 3d=12, 2d=0, fail=0 | 呐喊 queued=12 played=12 | 编队=8 | coop-battle-controller: Missions | host=True
```

## 与 N 网 v3.7.0 对齐（2026-11-27 复核）

N 网最新包 `Immersive Battlefields 4633 V3.7.0`（2026-11-12）与之前参考的 3.6.2 对比后的处理：

| N 网 v3.7.0 | 我们 |
|---|---|
| **两个** Harmony 补丁：`OrderController.PlayOrderGestures`（prefix 返回 false 整体替换）+ 新增 `Agent.MakeVoice`（把骑马单位的 HorseRally 换成 Yell） | 两个都不打：前者会踩掉 Coop 的口令语音上下文（见上），后者与 Coop 的 `AgentVoicePatch` 抢同一个方法。改为对骑马单位直接 `MakeVoice(Yell)`，效果等价、零冲突 |
| 冲锋呐喊走 `Agent.SetWantsToYell()`（不是 `MakeVoice(Charge)`），并把喊的时间摊开 | 同样用 `SetWantsToYell()`，用我们自己的延迟队列摊到 `shout_delay_min..shout_delay_max` |
| 开战号角：部署阶段结束，我方队 + 友军队各吹一次 | 已实现（`battle_start_horn`） |
| 编队选中语音：让该编队队长喊兵种名 | 已实现（`formation_select_voice`） |
| 「禁用敌方远程号角」：敌方弓兵/弓骑兵不放号角 | 已实现（`enemy_horns_skip_ranged`） |
| 命令播报默认频率 25% | 默认 `popup_frequency = 25` |
| 号角 event id：`StartHorn_default` / `MoveHorn_default` / `ArrangementHorn_default` / `RetreatHorn_default` / `FollowHorn_default` / `FireHorn_default` / `HoldFireHorn_default` / `ChargeHorn_default_*` | **这些 id 在游戏音效数据里不存在**（`Modules\Native\ModuleData\sound_event_data.gen.xml` 只有 7 个 vanilla horn 事件），N 网包里也没有 `module_sounds.xml` 或音频文件 → 原 mod 除冲锋号外的号角实际是静音的。我们改用 vanilla 那 7 个事件，保证每个命令都能出声 |
| MCM 设置页（`Immersive Battlefields MCM.dll`，依赖 ButterLib + MCM + UIExtenderEx） | 不引入 MCM：配置是 `ModuleData\immersion_config.txt`，键名与 MCM 选项一一对应、注释全中文；游戏内播报也是中文。**没有未翻译的 UI** |

## 已知限制

- 队友听不到你的号角（见上）。
- 非 host 听不到敌方 AI 号角（除非关掉 `enemy_horns_host_only`）。
- 攻/突围/海战/竞技场/藏身处不挂（只做野战，同原 mod 的条件）。
- 音色用的是原版 7 个号角事件，不是 Immersive Battlefields 那套自定义音库（它自己也没有音效资源，那些 id 是静音的）。
- 真人双客户端实测未做；离线自检（`tools\selftest-battleimmersion.ps1`，74 项）只验映射表、
  配置解析、CoopBridge 接入、host 判定的降级与 `force_host` 开关、服务器守卫写在源码里，不启动游戏。
- 日志 `battle_immersion.log` 的行格式由 `CoopBridge.Log` 统一：`HH:mm:ss.fff [C|S] [CoopBattleImmersion] LEVEL 内容`。
