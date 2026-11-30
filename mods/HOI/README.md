# HOI —— Hearts of Iron 风格的骑砍模组（Bannerlord Coop 兼容）

当前版本：**v0.2.0**（单目标 `netstandard2.0`，客户端与专用服务器**同一份 DLL**，公共基础设施走 `libs\CoopBridge`）。目前只做了一个小功能：

> **任意两个王国进入战争状态时，在大地图上的玩家客户端播放 HOI4 的宣战音效。**

音效取自 HOI4 安装目录 `sound\menu\player_declare_war_01.wav`
（`sound\gui\gui_sound_effects.asset` 里 `player_declare_war` 指向它，HOI4 里按 0.5 音量播放）。
本模组保留一份未缩放的 `declare_war_source.wav`，启动时按配置音量生成实际播放的 `declare_war.wav`。

## 行为细节

- **触发**：扫描所有 `Kingdom` 两两之间的 `IsAtWarWith`，发现新的一对进入战争就触发。
  - 玩家主动宣战、别国对玩家王国宣战、两个 AI 王国互宣，都用同一个音效。
  - 只统计**王国 vs 王国**；玩家以独立家族身份和王国开战、或和强盗/小派系开战，不会触发。
- **只在玩家大地图上播**：
  - 玩家在战场、城镇/村庄场景、竞技场等任何 `Mission` 里时不播，也不在回到大地图后补播；
  - 王国管理界面、物品栏等大地图上的界面里可以正常播；
  - 音效在**每个客户端本地播放**，专用服务器只写日志、不放音。
- **不补响历史战争**：客户端读档/加入服务器时第一帧只建立快照；
  如果 Coop 把早就存在的战争重新同步一遍，`StanceLink.WarStartDate` 是旧的，会被当成「旧战同步」跳过。
- 音效 5.54 秒，44.1kHz 立体声；一次宣战只播一次（同一对王国不会因为轮询重复播）。

## 音量 / 试听

- **管理器「模组配置 → HOI 宣战音效」**：一个开关 + 0-100 音量滑块，保存后**重启游戏/服务器**生效。
  面板底部有「▶ 试听当前音量」，直接按当前滑块音量播放原始 wav
  （需要先跑过 `tools\manager\apply.ps1`，它会把音频拷进管理器目录）。
- 配置写在 `CoopData\mod-config.json` 的 `hoi` 段：

  ```json
  "hoi": {
    "war_sound_enabled": true,
    "war_sound_volume": 70
  }
  ```

  读不到时退回 `Modules\HOI\ModuleData\hoi_config.txt`，再退回默认 70%。
- 实现方式：启动时读 `ModuleSounds\declare_war_source.wav`，按百分比缩放 PCM 样本后
  写成 `declare_war.wav`。这样实际音量是确定的，不依赖引擎有没有暴露 volume 参数。
- 音量配置是**每台机器本地**的：服务器端放不放音无所谓，客户端读自己机器上的配置。

## 安装

把 `HOI` 文件夹整个放到（**客户端和服务端都要装，版本必须一致**）：

```
客户端：...\steamapps\common\Mount & Blade II Bannerlord\Modules\HOI\
服务端：...\DedicatedServer\engine\Modules\HOI\
```

目录结构（不要多套一层 `HOI\HOI\`）：

```
Modules\HOI\SubModule.xml
Modules\HOI\bin\Win64_Shipping_Client\HOI.dll
Modules\HOI\bin\Win64_Shipping_Server\HOI.dll
Modules\HOI\ModuleData\project.mbproj
Modules\HOI\ModuleData\module_sounds.xml
Modules\HOI\ModuleData\hoi_config.txt
Modules\HOI\ModuleSounds\declare_war.wav          ← 启动时按音量重新生成
Modules\HOI\ModuleSounds\declare_war_source.wav   ← 未缩放原声
```

- 启动器「模组」页勾选 HOI；服务器端确认 `server-config.json` 的 `modules` 里有 `"HOI"`。
- Coop 会校验双端模块 id + 版本；只装一边进不去（`Wrong version of module`）。
- 管理器面板需要重跑一次 `tools\manager\apply.ps1`（会重新注入 schema/页面并拷入试听音频），
  然后**完全退出管理器再启动**，左侧「模组」里才会出现 HOI 段。
- 不需要开新档：进档后宣战就会响。

## 日志

`Modules\HOI\hoi.log`，包含：

- 模块加载、专用服务器判定、配置（开关/音量/来源）、音效源文件是否存在；
- 音量应用结果：`宣战音效音量已应用: 70%（declare_war_source.wav -> declare_war.wav）`；
- 初始快照（王国数、交战对数）；
- 每次新宣战：`[war] 新宣战 A vs B | 播放 HOI 宣战音效` / `... | 专用服务器，不播` /
  `... | 玩家不在大地图（战场/场景），跳过` / `... | 音效已在配置里关闭`；
- 真正播放时会额外写一行 `[war] 播放方式: MBSoundEvent.PlaySound ...`，用来确认走的是哪条兜底路径。

测试服务器多开时可用环境变量 `HOI_LOG_DIR` 把日志分到每个实例目录。

## 构建

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File mods\HOI\build.ps1
```

产物：`mods\HOI\stage\HOI\`。单目标 `netstandard2.0`，客户端/服务端同一份 DLL。

## 已知限制 / 后续

- 只触发王国之间的战争；家族战争、叛乱建立王国的战争目前都不触发（要的话加过滤条件即可）。
- 音效固定 5.54 秒完整播放，没有做「玩家离得远就小声」之类的距离衰减（本来就是 2D UI 音）。
- 以后做 HOI 的宣战界面 / 战争目标 / 外交系统时，这个监听层可以继续复用。

## 实现备注：`project.mbproj` 不能省

`ModuleSounds\declare_war.wav` 本身不会自动注册，必须同时有：

- `ModuleData\module_sounds.xml` 里的 `<module_sound name="hoi/declare_war" ... path="declare_war.wav" />`；
- `ModuleData\project.mbproj` 里把 `ModuleData/module_sounds.xml` 按 `type="module_sound"` 列进 `<file>`。

实测 1.4.8 专用服务器启动时只会读 `project.mbproj` 里列出的 XML；把 `module_sounds.xml`
单独放进 `ModuleData`（没有 `project.mbproj`）不会加载，控制台里只有 Native 的那一份。
补上 `project.mbproj` 后启动日志出现：

```
file: ModuleData/module_sounds.xml
Loading xml file: $BASE/Modules/HOI/ModuleData/module_sounds.xml.
```

## 实测记录（2026-11-27）

- 专用服务器（`BannerlordCoopServer.exe` + 测试存档，9 个王国）加载 HOI：
  - `[war] 初始快照: 王国=9 交战对=6`
  - `[war] 音效查询 'hoi/declare_war' -> id=1806` —— 说明 `module_sounds.xml` 已被引擎注册。
- 用一个只装在测试服的触发器在服务器上执行 `DeclareWarAction.ApplyByDefault`（Northern Empire vs Khuzait）：
  - HOI 日志：`[war] 新宣战 Northern Empire[empire] vs Khuzait[khuzait] | 专用服务器，不播`
  - 说明「新战争检测 → 过滤旧战 → 服务器不放音」这条链路是通的。
- 音量功能离线自检：
  - `WavVolume.Apply(50%)` 通过，缩放后峰值比 `~0.50`；
  - `HoiConfig` 能从 `mod-config.json` 的 `hoi` 段读到 `war_sound_enabled=false, war_sound_volume=35`。
- **2026-11-28 00:30 修复播放 API**：客户端 21:58 的一次大地图宣战尝试里
  `PlaySound2D` 返回 false，rgl_log 同时出现 `Failed: getEventBySystemID 0` /
  `Could not start_oneshot_event_2d:1806`。说明 1.4.8 的 `PlaySound2D` 不能直接播自定义
  `module_sound`。现在按 `MBSoundEvent.PlaySound` → `CreateEventFromString + Play` →
  `PlaySound2D` → `StartOneShotEvent` 依次兜底，日志写 `[war] 播放方式: ...`。
- **还没做真人客户端实测**：在战场/城镇里宣战不播、在大地图上播这两个行为需要进游戏听一次确认。
  第一次实测请盯 `hoi.log` 里的 `| 播放 HOI 宣战音效` / `[war] 播放方式` / `| 玩家不在大地图` 两行。
