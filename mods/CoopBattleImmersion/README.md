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

本模块的**战场氛围零 Harmony 补丁**，氛围音画使用原版公开事件；大旗/小旗都只挑现成士兵、不新增 Agent，因此 Coop 的语音管线原样保留。颜色持久化另有一个不改结果的 `Clan.UpdateBannerColor` postfix，通过 `HarmonyHost` 反射安装，不引用或自带 0Harmony。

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
| 大旗 / 小旗 | **默认开**。两类旗都挑编队里现成的普通士兵：大旗把那人的武器换成单手剑 + 大旗（不新增 Agent、不减编制）；小旗背挂现有士兵；小旗数量只受比例控制，大旗另有每编队上限 |
| 旗帜颜色扩展 | 原 `CoopBannerColors` 已并入本模块；55 条新增颜色沿用 id 1000–1054，不覆盖 Native，不新增配置项 |
| 颜色跨存档保持 | 玩家家族确认颜色后记录到有界存档列表；读档完成时恢复，覆盖原版王国成员重刷；即时同步仍由 Coop 负责 |

音效全部来自原版音效库（`event:/ui/mission/horns/*`、`event:/alerts/horns/*`），
模块**不含任何音频文件**，不需要 `module_sounds.xml`。

## 联机语义（重要）

- 号角/呐喊/播报都是**本机音画**，不写任何同步状态，不产生网络流量。
- **队友听不到你下的号角**：Coop 没有玩家指令同步，你的命令只在你本地生效。
  队友自己的号角他自己听得到。要做到"队友也听到你的号角"必须新增网络消息，本模块不做。
- **敌方 AI 号角默认只有 host 播**（`enemy_horns_host_only = true`）：敌我 AI 只在 host 上模拟，
  非 host 收不到编队事件。想要"每台都播"可设 false，但各端会不一致。
- **自动卸马**改的是 agent 状态，非 host 执行别人看不见，所以默认关 + 只在 host 生效。
- **大旗旗手不再克隆**（2026-12-06 12:25 起）：host 直接挑编队里现成的普通士兵，把他的武器槽清空后换成
  单手剑 + 大旗。既不新增 Agent，也不减少原有编制；代价是这名士兵原本的武器（含盾牌）会被换掉，
  他就只剩一把剑和一面旗。
- **小旗**同样不新增 Agent：host 选定现有士兵并立即背挂，再把同一份计划交给服务端广播，其他端按 Coop Agent GUID 应用。
  大旗和小旗共用这一份计划（`cbi.small-banners`），按物品 id 区分，接收端两个方向都会应用。
- 旗帜物品和 `banner_icons` 颜色表已内置，不需要另外安装 RaiseYourBanner 或 BannerFix；本模块只接入旗帜必需的战场布料模拟和 tableau 材质处理，不引入它们的其它功能。
- **不再携带 RaiseYourBanner 的网格/贴图资源**（2026-12-06 12:25 删除）：物品 XML 的 `mesh` 已直接指向原版网格
  （大旗 `empire_tier_3_banner`、小旗 `battania_tier_1_banner`），所以 88 个 TPAC 与 65 个 `RuntimeDataCache`
  缓存文件全部删掉，模块从约 515MB 降到 200KB 量级。历史原因记在这里：RYB 的 `malfoy_*` 网格在武器槽里
  一个像素都不画（同一份网格做成静态实体却能画，见 `docs\research\战场旗帜不可见-排查记录.md`），
  而 `RuntimeDataCache` 又必须与 TPAC 成套，留着只是白白占体积。
- **不携带 BannerFix 的原生旗帜替换资源**：其中的 `a1_geo`、`spear_banners_mtl` 等包会在模块加载时覆盖原生
  `spear_banner_*`，关闭运行时旗帜功能也无法撤销，与原生双刃枪旗面消失直接相关。`build.ps1` 现在会检查
  `ModuleTemplate` 下不应再出现 `AssetPackages` / `RuntimeDataCache`，出现就直接报错。
- 排查期使用的独立渲染探针、骨骼直挂、布料掩码重写和渲染器强制刷新不参与正式运行；正式路径只保留原生 WeaponData、装备前开启场景布料模拟及原生装备 API。
- 颜色表必须双端一致，所以服务端也会加载本模块；不再单独安装或勾选 `CoopBannerColors`。
- 颜色记录最多 256 个家族，同一家族只留最后一次；坏记录跳过。旧存档没有这份记录，安装后需重新确认一次颜色，不能找回已被旧读档覆盖的颜色。
- 色板和颜色持久化始终启用，不受 `enabled` 战场氛围总开关影响。
- host 判定：用 `CoopBridge.CoopReflect` 解析 Coop 的 `Missions.Battles.CoopBattleController`，
  再读它的 `Session.IsLocalHost`（属性走 `get_` 方法）。注意 host 是**服务器挑的一个玩家客户端**，不是专用服务器。
  任何一步失败（单机 / Coop 没挂这个行为 / 程序集或成员改名 / getter 抛异常）都会写一条
  `[host-probe] host 判定不可用（原因），按非 host 处理：敌方号角 / 自动卸马等 host-only 功能静音`，
  然后按非 host 处理，不报错。另一种是「判定可用、但本机不是 host」：controller 与 Session 都解析到了、
  `IsLocalHost=false`，此时会写一条带 `instanceId` 的日志，说明本机没被选为这场战斗的 host（或战斗实例还没开始），
  两者要分开看。测试时可用 `force_host = true` 强制按 host 跑（**只给测试用**，正式联机请改回 false）。

## 安装

1. 把 `CoopBattleImmersion` 整个目录拷到客户端 `Modules\` 和专用服务器 `Modules\`（**两边 id + 版本必须一致**）。
2. 服务端也加载本模块：双端需要相同的增量色板，玩家颜色记录随服务端权威存档保存。
3. 战场部分仍按 `Env.IsServer` 短路：服务器上不播音效、不订阅编队/命令事件、不执行自动卸马或生成大旗/选择小旗目标；
   服务端只接收并广播小旗计划（HornPlayer/ShoutPlayer 还有一层兜底守卫）。
4. 首次进游戏会在 `Modules\CoopBattleImmersion\ModuleData\immersion_config.txt` 生成默认配置。
5. 升级时删除或停用旧 `CoopBannerColors`；客户端启动器取消勾选，服务端 `server-config.json` 的 `modules` 也移除它。

## 配置

配置读取顺序（`Config.Load` 走 `CoopBridge.Cfg`）：

1. `CoopData\mod-config.json` 的 **`battleImmersion`** 段（管理器/手改都行，JSONC 允许注释与尾逗号）；
   段存在且非空时**完全以它为准**，不会和下面的文本文件合并；
2. 段不存在时读 `Modules\CoopBattleImmersion\ModuleData\immersion_config.txt`；
3. 都没有才用代码里的默认值，并顺手生成默认文本。

关键项（完整键与说明见 `ModuleData\immersion_config.txt` 或管理器「模组配置 → 战场沉浸」）：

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
banner_enabled = true          # 战场旗手总开关
banner_min_tier = 6            # 大旗/小旗目标士兵的最低阶数
banner_large_ratio = 100       # 大旗：每 100 名合格士兵一面；0 关闭
banner_small_ratio = 50        # 小旗：每 50 名合格士兵一面；0 关闭
banner_large_max_per_formation = 1   # 大旗：每编队上限，代码硬夹 0..1（0 关闭，1 每编队一面）
banner_include_enemies = true  # 敌方也生成；false 仅玩家方与友军
banner_allow_siege = true      # 攻城部署场也生成；false 只认野战（2026-12-06 17:30 之前代码里一律跳过攻城）
force_host = false             # 仅测试：强制按 host 处理（正式联机勿开）
debug_log = false
```

## 战场旗帜（大旗 / 小旗）

`banner_enabled = true` 为默认值。开启后，战场 host 在战斗进入 Battle 模式且开局 3 秒时，
按当时已经上场的编队**只处理一次**。非 host 不决定目标，后续增援、host 迁移和死亡都不会触发补刷。

`banner_allow_siege = true`（默认）让攻城部署场也走同一条路：`SiegeDeploymentMissionController`
继承自 `DeploymentMissionController`，字段与流程一致；关闭后只在野战举旗（2026-12-06 17:30 之前
代码里无条件排除攻城，实机连着几场都是攻城 `battania_castle_a`，所以一面旗都没生成过）。

- 每个编队分别统计达到 `banner_min_tier` 的普通士兵，英雄、坐骑、已有旗帜的 Agent 排除。
- **大旗：每个编队固定一面**（2026-12-06 17:12 用户口径「无论多少人都有且只有一面」）。`banner_large_ratio`
  已废弃、不再参与计算，`banner_large_max_per_formation` 只当开关用（`Config.Clamp` 硬夹 0..1）。
  编队里没有达到 `banner_min_tier` 的兵时会放宽到任意非英雄士兵，保证小编队也有旗。
- `banner_small_ratio = 50` 表示每 50 名合格士兵一面小旗，向下取整，0 关闭；小旗只背挂现有士兵、不新增 Agent，
  所以没有每编队上限。两者都没有全场硬上限。
- 同一类型在同一编队按正面横向等间隔取样（`PickSpreadAgents`），大旗与小旗不重复占用同一个人。
- 同时兼容原生 `PartyAgentOrigin` 和 Coop 的 `CoopAgentOrigin`（通过公开 `Party` 属性取所属部队）。
- **大旗不新增 Agent**：选中的士兵先被清空 0..4 全部武器槽（旗帜带 `DropOnWeaponChange`，留着长柄武器时
  AI 一换武器旗就掉地），再补一把 `vlandia_sword_1_t2`，最后 `EquipWeaponWithNewEntity(ExtraWeaponSlot)`
  + `TryToWieldWeaponInSlot`。旗帜物品自带 `CoopVisualOnly` 零增益效果，不影响战力数值。
- 大旗手的位置就是那名士兵原本在编队里的位置，不会再被编队重排挤到后排，也不需要 `SwitchUnitLocations`
  之类跟编队较劲的手段（那一整套代码 12:25 已删除）。
- 内置 18 种大旗和 9 种短杆小旗，使用阵营 tableau；带长杆武器的士兵另有 9 个对应的 `r` 背挂变体。
- 小旗不经过 `EquipLargeBanner`。host 直接对现有士兵调用 `EquipWeaponWithNewEntity(ExtraWeaponSlot)`，保留全部原装备且不显式持旗；
  同时生成包含 Coop Agent GUID、物品 id 和阵营 BannerCode 的计划，由服务端保存并广播。其他端按 GUID 找同一个士兵背挂，
  目标尚未出现时保留待处理项，战场结束清理；不依赖各端可能不同的 Agent.Index。
- 战场 `AfterStart` 会先开启场景布料模拟；大小旗的 WeaponData 都走原生完整回调，小旗额外给 `spear_banner` 网格复制材质并写入阵营 tableau。这些来自原 Mod 必需的 BannerFix 环节，不能绕过原生 WeaponData 或自行拼一套旗帜数据；但 BannerFix 替换原生网格/材质的 TPAC 不属于自定义旗帜依赖，不得打进本模块。
- 当前形态：大旗 = 帝国第三档横杆吊旗网格 `empire_tier_3_banner`（`standard_of_discipline_t3`），
  按 `banner_large_scale`（默认 1.8）缩放；小旗 = `battania_tier_1_banner`（`standard_of_fury_t1`），
  按 `banner_small_scale`（默认 0.6）缩放。两个倍数都能在管理器里改。

处理结束会写一条汇总日志：`[banner] 初始旗帜处理完成：largeClones=..., smallAttached=..., failed=..., largeIndices=[...], smallIndices=[...]`。

## 旗帜颜色与读档恢复

`PaletteCheck` 会在游戏初始化后检查 55 条新增 id 是否全部进入调色板，并检测 Native 是否被旧覆盖包修改。
`BannerColorPersistence` 只给 `Clan.UpdateBannerColor(uint,uint)` 加 postfix：本机编辑器确认和 Coop 服务端接收都会经过该入口，
因此不需要新增网络消息。`BannerColorBehavior.SyncData` 使用固定键 `CBI_BannerColorRecords` 保存文本记录。

原版 `Clan.PreAfterLoad()` 会把王国成员的 Banner 重刷成王国色。本模块在 `OnGameLoadFinishedEvent` 恢复已确认的记录：
先恢复统治家族及 `Kingdom.PrimaryBannerColor/SecondaryBannerColor`，再恢复普通成员；同时处理 `ClanOriginalBanner` 并标脏部队视觉。
未记录自定义颜色的家族不做额外处理。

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
- 真人双客户端「改色 → 保存 → 重启 → 读档」仍待实测；离线自检（`tools\selftest-battleimmersion.ps1`）验映射表、
  配置、大小旗流程、小旗 GUID 计划编解码与同步生命周期、CoopBridge 与服务器守卫，以及色板 XSD/id、
  颜色记录编解码/去重/上限和 Harmony 目标形状，不启动游戏。
- 日志 `battle_immersion.log` 的行格式由 `CoopBridge.Log` 统一：`HH:mm:ss.fff [C|S] [CoopBattleImmersion] LEVEL 内容`。
