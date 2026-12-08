# 测试服务器（testserver）

起一个**独立的** Bannerlord Coop 专用服务器，只加载我们的模组，用来跑冒烟测试。
不碰真实存档 / 真实 `CoopData`（独立 data-dir、独立端口、独立日志）。

要拿它做「模组有没有改动原版世界」的回归（快进一年、基线/候选对照），看
[`docs\design\测试服长跑回归.md`](../../docs/design/测试服长跑回归.md)。

## 快速开始

```powershell
# 默认用测试专用存档的副本（接近新档；源文件 CoopData\DedicatedServer\Game Saves\test专用.sav）
powershell -NoProfile -ExecutionPolicy Bypass -File tools\testserver\run-server.ps1 `
  -SaveSource "_build\testserver\saves\test_dedicated.sav"

# 换别的存档：.sav 和同名 .json 会一起拷进测试 data-dir（中文名经 -File 传参可能丢参数，先复制成 ASCII 名）
powershell ... -File tools\testserver\run-server.ps1 `
  -SaveSource "D:\File\Documents\Mount and Blade II Bannerlord\CoopData\DedicatedServer\Game Saves\嫖娼时代.sav"

# 指定端口 / 倍速
powershell ... -File tools\testserver\run-server.ps1 -PortBase 5000 -Speed 8

# 加/换模块要用 -Command（-File 不会拆数组参数，会把 A,B 当成一个模块名）
powershell -NoProfile -Command "& .\tools\testserver\run-server.ps1 -SaveSource '_build\testserver\saves\test_dedicated.sav' -Modules 'xxFemaleHead','MultipleFix','CoopFamily','XxxPolicy'"
```

运行期间（另开一个窗口）：

```powershell
# 看服务器控制台
Get-Content _build\testserver\run\console.log -Wait -Tail 20

# 发服务器命令（每行一条，写完自动执行）
Set-Content _build\testserver\run\cmd.txt 'coop.debug.players.list'

# 停服
New-Item _build\testserver\run\stop.txt -ItemType File
```

跑完会自动卸载 `KeepPlaying` 测试模块（`-KeepModules` 可保留）。

## 为什么需要 KeepPlaying：0 玩家时服务器不 tick

Coop 在**没有任何玩家连接**时会把战役锁在 Pause：

```
[Coop] Time control request Play_1x limited to Pause by "DisconnectedPlayersServerHandler.PlayersConnectedPolicy"
```

`coop.debug.set_time_mode Play_1x` 也会被同一条策略拦回去（实测返回 `Time control set to Pause`），
于是 AI 的每小时 tick 完全不跑，`AiVisitSettlementBehavior` 这类代码根本不会被调用，
冒烟测试看不到任何 AI 行为。

`KeepPlaying` 是测试专用模块（只装在测试服务器上），它做两件事：

1. 用 Harmony 给原版 `Campaign.TickMapTime` 挂 prefix 并跳过原方法，自己按
   `dt = 0.25 * realDt * 倍速` 推进 `_dt` 和 `MapTimeTracker`；
2. 每帧把 `Campaign._timeControlMode` 写成 `UnstoppablePlay` 并解除 `TimeControlModeLock`；
3. 每帧把 Coop 私有的 `GameInterface.Services.Heroes.Patches.TimePatches.CurrentMode` 也写成
   `UnstoppablePlay`（反射改字段，只在测试模块里做）。

第 3 条是必须的，否则世界会「看起来在跑、其实 AI 全是死的」：Coop 给 `Campaign.TimeControlMode`
的 getter 挂了**无条件覆盖**的 postfix（`__result = TimePatches.CurrentMode`），而这个字段只有玩家
改时间控制时才会被写，0 玩家时永远是 `Stop`（枚举值 0）。原版 `EncounterManager.HandleEncounters`
第一行就是 `if (Campaign.Current.TimeControlMode != 0)`，于是：

- 只写 `_timeControlMode` 字段没用，getter 照样返回 `Stop`；
- 遭遇系统整个不跑 → 部队到了城门口不进城（`CurrentSettlement` 一直 null）、买不到粮、围不了城、
  军团建不起来、地图边界一动不动，只有每天都在掉人。

实测（同一存档、32x、43 天）：修之前全图只有 39 次进城、198 支领主部队 175 支饿到 7 人、
120 个要塞 109 个货架为空、0 次易主；修之后每天 250~300 次进城、0 支挨饿、要塞货架稳定、
19 天内就出现 2 次易主（`Garontor Castle`、`Husn Fulq`）。

实测效果：心跳行里 `mode=UnstoppablePlay coop=UnstoppablePlay`、`dt=0.12500`、`advanced`
持续增长，AI 每小时 tick 与遭遇系统都正常跑。

> 它绕过的是 Coop 的「无玩家就暂停」策略，只用于本地测试，**不要**放进正式安装。
> 正式联机只要有一个玩家在线，时间本来就会正常推进。

## 多开：一次跑 N 个测试服，交叉验证

```powershell
# 3 个实例：端口 5000/5001/5002，各自独立 data-dir 与日志
powershell ... -File tools\testserver\run-server.ps1 -ServerNum 3 `
  -SaveSource "...\saves\嫖娼时代.sav" -Speed 8 -RunSeconds 120

# 每个实例不同参数（半径 0.5 / 2.5 / 4 天）——交叉验证同一功能的不同取值
powershell ... -File tools\testserver\run-server.ps1 -ServerNum 3 -RadiusDays 0.5,2.5,4 `
  -SaveSource "...\saves\嫖娼时代.sav" -Speed 8 -RunSeconds 120
```

- 端口默认从 `-PortBase 5000` 起（避开真实服务器的 4200），`-ServerNum 3` 就是 5000/5001/5002
- 每个实例一套目录：`_build\testserver\data\s1|s2|s3\`、`_build\testserver\run\s1|s2|s3\`
  （`console.log`、`cmd.txt`、`stop.txt`、`multiple_fix.log`、`keep_playing.log` 都在里面）
- `MultipleFix` / `KeepPlaying` 的日志通过 `MULTIPLEFIX_LOG_DIR` / `KEEPPLAYING_LOG_DIR`
  写进各实例的 run 目录，不会互相串
- `-RunSeconds N` 到点自动停服；不填就等你给每个实例建 `stop.txt`
- 全部退出后打一张对照表（Serving、扫描行数、FOREIGN/own 目标数、最后时间）
- 多开吃 CPU：2 个实例时帧率会掉（实测 dt 从 0.0625 变 0.2667），建议 `-Speed 8` 或 `-Speed 4`；
  1 个实例再上 16x

实测（2 实例，`-RadiusDays 0.5,2.5`，50 秒）：

```
Instance Port Serving 扫描行 目标FOREIGN 目标own
s1       5000    True  19         8     3
s2       5001    True  24        13     2
```

半径 0.5 天的实例追加 5 个候选、2.5 天的追加 32 个，FOREIGN 目标数也随之变化——
同一份存档、同一时刻，两个参数下的行为差异一眼能对比出来。

## 加速度：几倍速跑，多久能看到效果

`-Speed N` 直接乘在 `dt` 上（`dt = 0.25 * realDt * N`），游戏内 1 天 ≈ **80 / N 秒**：

| `-Speed` | 游戏内 1 天约 | 一年（84 天） | 说明 |
|---|---|---|---|
| `1` | 80 秒 | 112 分钟 | 真实节奏，最接近联机手感 |
| `4` | 20 秒 | 28 分钟 | 看 AI 行为够快，日志量小 |
| `8`（默认） | 10 秒 | 14 分钟 | 冒烟测试推荐 |
| `16` | 5 秒 | 7 分钟 | 已验证：45 秒走了 9 天 |
| `32` | 2.5 秒 | 3.5 分钟 | 长跑回归推荐 |
| `64` | ~1.25 秒 | 1.8 分钟 | 名义值，只适合看「会不会崩」，AI 会明显滞后 |

（早前 1x/4x/8x 三行按 60/N 估过，实测是 80/N：8x 的 21 个游戏天用了 210 秒，正好 10 秒/天。）

加速只影响**游戏时间**，不影响服务器帧率；上面 16x 实测仍是 ~64 fps。
注意日志会按小时 tick 增长：`debug_log=true` 时每支玩家家族部队每小时 1 行；
`clan_recruit_verbose=true` 时每个候选聚落再加 1 行，高速下会涨到每分钟几十 MB，
所以高速长跑前把它关掉。

## 目录与产物

```
_build\testserver\
├─ data\DedicatedServer\            # 测试服 data-dir（存档 / server-config.json / logs）
├─ data\mod-config.json            # 从真实配置复制，debug_log=true、radius=2.5
├─ run\console.log                  # 服务器控制台
├─ run\cmd.txt  run\stop.txt        # 命令通道
└─ KeepPlaying\out\                 # 测试模块构建产物
```

## 常用场景

| 想验证什么 | 怎么看 |
|---|---|
| MultipleFix 家族部队就近征兵 | `engine\Modules\MultipleFix\multiple_fix.log` 里的 `[clan-recruit] ... 共追加 N 个可就近征兵的聚落`；`-Speed 8` 时几分钟能看到多支部队反复扫 |
| MultipleFix 雇佣兵建军团 | 0 玩家服务器**只能验证补丁装上了**（`[mercenary-army] 补丁已安装并验证通过: ...CanPlayerCreateArmy`）；真正点界面需要真人客户端，见 `mods\MultipleFix\docs\王国.md` 的「已知限制」 |
| 经验倍率 | 服务端日志 `[xp] live models bound: ...=True`；界面数值要客户端 |
| CoopFamily 每日规则（婚姻/生育） | `engine\Modules\CoopFamily\CoopFamily.log`（重构后日志跟着模块走，可用 `COOPFAMILY_LOG_DIR` 改），配合 `coop.debug.hero.list` / `coop.debug.clan.info` |
| 部队行为 / 权限 | `coop.debug.mobileparty.list`、`coop.debug.mobileparty.verify_ai_authority` |
| 手动推进时间 | `coop.debug.advance_time`（只跳时钟、不跑 tick；要看 AI 用 KeepPlaying） |
| 模组有没有改动原版世界（长跑回归） | 快进一年、基线/候选对照，指标与判读见 `docs\design\测试服长跑回归.md` |

## 参数

| 参数 | 默认 | 说明 |
|---|---|---|
| `-ServerRoot` | `D:\Games\steam\...\DedicatedServer` | 专用服务器安装目录 |
| `-DataRoot` | `<repo>\_build\testserver\data` | 测试 data 根（其下 `DedicatedServer` 给服务器） |
| `-Port` | `0`（用 `-PortBase`） | 指定单个实例的 UDP 端口；多开时不要用 |
| `-SaveName` | 从 `-SaveSource` 推断 | data-dir 里的存档名（不含扩展名） |
| `-SaveSource` | 空 | 要拷进 data-dir 的 `.sav`；同名 `.json` 一起拷 |
| `-Modules` | `xxFemaleHead,MultipleFix,CoopFamily` | 服务器模块列表。`-File` 传 `-Modules A,B` 会被当成一个字符串（报 `module "A,B" is not installed`），要加模块请用 `powershell -Command` 调用或改脚本默认列表 |
| `-Speed` | `8` | KeepPlaying 时间倍速（1~64） |
| `-NoKeepPlaying` | off | 不装 KeepPlaying（0 玩家不 tick，只适合测启动/加载） |
| `-KeepModules` | off | 结束后保留 KeepPlaying 模块目录 |
| `-Clean` | off | 先清空 data 与 run 目录 |
