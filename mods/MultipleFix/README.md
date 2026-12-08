# MultipleFix —— 一组按功能分类的小修补（Bannerlord Coop）

原 `XpMultiplier` 改名而来：从「只改经验倍率」扩成经验、家族部队、王国、战斗、角色工具与数据安全修复。
玩家可选功能各有独立开关；**物品归一和装备防吞属于数据安全机制，恒开**。

## 功能与源码导航

详细原理、联机边界、日志与历史验证记录按 `Features` 分类维护。
完整索引见 [功能文档](docs/README.md)。

| 分类 | 功能 | 详细文档 |
|---|---|---|
| `Progression` | 技能/兵种经验与升级速度、全英雄最低学习效率、技能精通、技能保底位置与角色待分配提醒 | [成长](docs/成长.md) |
| `Items` | `item_identity`（恒开）：把 Coop 反序列化产生的物品/词缀对象归一为 `MBObjectManager` 中的正版对象 | [物品](docs/物品.md) |
| `Clan` | 新建家族部队按 AI 模板补兵、就近征兵、家族部队不自动捐兵、不被 NPC 军团征召 | [家族部队](docs/家族部队.md) |
| `Kingdom` | 雇佣兵建军团、围城中参与王国决策 | [王国](docs/王国.md) |
| `Battle` | 服务端战场人数覆盖（200~6750）、双端 Agent 容量与坐骑预算、客户端原生性能优化、默认关闭的托管查询/编队实验与 host 无人马清理 | [战斗](docs/战斗.md) |
| `Equipment` | `equip.set` 换装提交、COOP 旧装备基线修正、整包异常清槽拦截与真实槽位守恒；防吞恒开 | [装备](docs/装备.md) |
| `ClanPanel` | `appearance_enable` / `perk_reset_enable`：家族页改外观与洗点 | [家族界面](docs/家族界面.md) |

## 安装

1. 把 `MultipleFix` 文件夹整个放到：
   - 客户端：`...\steamapps\common\Mount & Blade II Bannerlord\Modules\`
   - 服务器：`...\DedicatedServer\engine\Modules\`

   解压后应该是：

   ```text
   Modules\MultipleFix\SubModule.xml
   Modules\MultipleFix\bin\Win64_Shipping_Client\MultipleFix.dll
   Modules\MultipleFix\bin\Win64_Shipping_Server\MultipleFix.dll
   Modules\MultipleFix\ModuleData\fix_config.txt
   Modules\MultipleFix\System\Limitless.Patcher.dll
   Modules\MultipleFix\System\Limitless.Injector.exe
   ```

   不要再安装独立 Limitless 模组；所需原生组件已随 MultipleFix 携带。
   不要多套一层（`Modules\MultipleFix\MultipleFix\...` 是错的）。

2. 启动器「模组」页勾选 MultipleFix，顺序放在 Coop 之后；服务器端确认
   `server-config.json` 的 `modules` 里有 `"MultipleFix"`。
3. **双端必须是同一个包**：Coop 会比较模块 id 与版本，不一致会报
   `Wrong version of module` / `Server does not support module`。
4. 进档即生效，不需要开新档。修改配置后重启游戏或服务器；不要依赖运行中即时卸载已安装的补丁。

## 配置

可编辑 `Modules\MultipleFix\ModuleData\fix_config.txt`，也可使用
「专用服务器管理器 → 模组配置」页。管理器读写 `CoopData\mod-config.json` 的 `multipleFix` 段，
优先级高于文本配置；旧版 `xpMultiplier` 段仍可用于兼容读取。

管理器页面按「成长 / 家族 / 王国 / 战斗 / 角色 / 排障」分成 6 个功能页签；
每页只显示常用项，征兵半径、动画间隔、实验缓存等细调收进当前页的高级设置。
页签和分组只改变展示，不改变下面的配置键与保存结构。管理器实现见 `tools\manager\README.md`。

```ini
# 经验与成长
skill_xp = 3.0
troop_xp = 3.0
level_speed = 3.0
player_only = false

# 全英雄最低学习效率（含 AI 领主；不受 player_only 限制，0 = 原版）
minimum_learning_rate = 0.30

# 技能精通：已选二选一专长的一支后，达到更高技能等级可取得另一支
mastery_enable = true
mastery_companions = true
mastery_ai_lords = true
mastery_auto_companions = true
mastery_auto_player = true
mastery_start_offset = 0
mastery_level_step = 20

# true = 关掉 330 级保护，精通门槛可以超过 330（要靠 minimum_learning_rate 继续成长）
mastery_disable_safeguards = false

# 角色界面：技能保底位置、未分配属性/专精点和待选专长提醒
skill_limit_display = true
hero_list_markers = true

# 新建家族部队按 AI 领主模板补初始兵（只影响新建部队，服务端执行）
clan_party_initial_troops = true

# 家族部队就近征兵
clan_party_local_recruit = true
clan_recruit_radius_days = 1.5
clan_recruit_max_fill = 0.95
clan_recruit_verbose = false

# 玩家家族部队保护
player_clan_no_garrison_donate = true
npc_no_conscript_player_parties = true

# 王国与战斗
mercenary_can_create_army = true
kingdom_decision_during_siege = true
battle_size_override = false
battle_size = 1000
battle_performance = true
battle_animation_interval_ms = 350
battle_managed_query_cache = false
battle_formation_casualty_cache = false
battle_horse_cleanup = true
battle_horse_cleanup_delay_seconds = 30

# 家族界面角色工具（客户端）
appearance_enable = true
perk_reset_enable = true

# 排障
debug_log = false
```

`item_identity`、`equipment-protection` 与客户端的 `equipment-sync` 没有配置开关。
各键的完整含义与边界见顶部对应功能文档；新增或改名配置键时必须同步 `Config.cs` 和
`tools\manager\schema.json`。

## 代码结构

```text
mods\MultipleFix\
├─ Features\
│  ├─ Progression\       # 经验、升级、学习效率保底与技能精通
│  ├─ Items\             # 物品与词缀对象归一
│  ├─ Clan\              # 就近征兵与部队保护
│  ├─ Kingdom\           # 雇佣兵军团与王国决策
│  ├─ Battle\            # 战场人数、原生容量、生成预算与性能
│  ├─ Equipment\         # 装备编码、功能入口与防吞
│  ├─ ClanPanel\         # 家族界面功能入口
│  └─ Feature.cs         # ModFeature 通用生命周期
├─ Client\               # 换装、外观、洗点、精通请求与角色界面提醒
├─ Server\               # 角色状态与精通命令的服务端入口、归属和资格复核
├─ Coop\                 # Coop 玩家家族判定适配
├─ Native\               # 构建期输入：Limitless 原生组件，发布到模块 System\
├─ docs\                 # 与 Features 对应的详细功能文档
└─ Config.cs / SubModule.cs
```

命名空间仍统一为 `MultipleFix`，按目录移动文件不改变公开契约。

`ModFeature` 统一提供安装、晚加载、战役回调与 `OnApplicationTick()`：
装备扫描等轻量每帧工作走这个通用入口，不在 SubModule 中增加功能专用循环。
SubModule 还负责每帧派发 `SyncKernel.Tick()`，并定时重试依赖晚加载程序集的功能。

## 自检

不启动游戏：

```powershell
# 功能补丁、装备基线与守恒、角色工具、配置与接线
powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-multiplefix.ps1

# 本模组双端 CoopSync 一致性与同步内核契约
powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-sync.ps1 -Module MultipleFix
```

`selftest-multiplefix.ps1` 会用真实 Harmony 验证装备基线、战场人数/容量与生成补丁，
并覆盖装备归属、守恒规则、坐骑槽位预算、五个空间查询入口与编队伤亡补丁；同时确认索引查找未被接管。
成长部分还检查最低学习效率默认值与模型重写、技能精通阈值、`perk.mastery` 服务端权限和角色界面补丁目标。
LivingCharacters 的 `selftest-lcipc.ps1` 只验事件链，同时确认旧装备类型已迁出。
各功能的专项日志与实机观察点见对应文档。

## 日志与排障

默认日志为 `Modules\MultipleFix\multiple_fix.log`；服务器位于对应的
`DedicatedServer\engine\Modules\MultipleFix\` 下。`MULTIPLEFIX_LOG_DIR` 可覆盖目录，
测试服多开时用它分流。

行格式：`<时间> [S|C] [MultipleFix] <级别> <内容>`。启动时重点看：

```text
[harmony] 补丁汇总: 成功 N，失败 M
MultipleFix <版本> loaded from <模块目录> | config: <配置来源> | features: <各功能状态>
```

`features` 中 `on` 表示已启用，`pending` 表示仍在等待晚加载程序集，`off` 表示未启用。

| 日志标记 | 对应功能 |
|---|---|
| `[xp]` | 经验、升级与最低学习效率模型注入和绑定 |
| `[mastery]` | 技能精通注册、每日自动授予与授予结果 |
| `[character-ui]` | 客户端技能保底、角色提醒与精通界面接线 |
| `[identity]` | 物品与词缀对象归一 |
| `[clan-initial-troops]` | 新建玩家家族 AI 部队的原版模板补兵 |
| `[clan-recruit]` | 就近征兵与玩家家族判定 |
| `[no-garrison-donate]` / `[no-npc-conscript]` | 家族部队保护 |
| `[mercenary-army]` / `[siege-decision]` | 王国功能 |
| `[battle-size]` / `[battle-native]` / `[battle-horses]` | 战场人数、Agent 容量、生成预算与无人马清理 |
| `[battle-query-cache]` / `[battle-formation-cache]` / `[battle-authority]` | 默认关闭的托管性能实验与 host 时间片判定 |
| `[appearance]` / `[perkreset]` | 家族页角色工具 |
| `[sync]` | `equip.set` / `appearance.set` / `perk.reset` / `perk.mastery` 的命令、回执与归属结果 |

`debug_log=true` 会增加诊断输出；`clan_recruit_verbose=true` 会记录每个征兵候选，
只适合调半径或短期测试。

## 构建

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File mods\MultipleFix\build.ps1
```

产物在 `stage\MultipleFix\`（已 gitignore）。项目为单目标 `netstandard2.0`，
同一份 DLL 会复制到 Client / Server 两个 bin 目录。换机器时：

```powershell
dotnet build mods\MultipleFix\MultipleFix.csproj -c Release -p:BannerlordRoot="D:\...\Mount & Blade II Bannerlord"
```

工作区便携 SDK 的查找顺序与完整构建方式见仓库根 `README.md`。

## 实现约定

- **基础设施全部来自 `libs\CoopBridge`**：`Log` / `Env` / `Paths` / `Cfg` / `CoopReflect` /
  `HarmonyHost` / `PlayerProbe` / `Session`，通过源码级 `<Compile Include>` 编进本模组。
- **不引用 0Harmony**：`HarmonyHost` 反射使用 Coop 已加载的实例，避免与 Coop 的 MonoMod/Cecil 冲突。
- **双端同一份 DLL**：不使用编译期分端；服务端与客户端差异由 `Env.IsServer` / `Env.IsClient` 运行时判断。
- **同步只走公共通道**：角色状态与精通命令使用 `CoopSync.SyncEnvelope`，服务端复核归属、资格并在游戏线程应用。
- **失败不影响启动**：功能安装与回调包在异常处理内，出错写日志；临时改状态必须有 finalizer 或会话级还原。

## 卸载

删掉 `Modules\MultipleFix`、启动器里取消勾选即可。模型与补丁随进程退出消失。
