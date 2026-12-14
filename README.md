# coop-mods —— Bannerlord Coop 适配模组

给 Bannerlord Coop v0.1.7（游戏 v1.4.8）写的一组模组。全部是「服务端权威 + 客户端只做显示」，
双端模块 id 与版本必须完全一致，否则 Coop 会以版本不一致拒绝加入。

> 改共享代码前读 [中间层规范](docs/design/中间层规范.md) 与 [同步层设计](docs/design/同步层重设计.md)；
> 写注释和文档前读 [注释与文档规范](docs/注释与文档规范.md)；
> 两份排查记录：[战场旗帜不可见](docs/research/战场旗帜不可见-排查记录.md)、[装备异常](docs/research/若叶睦装备异常-排查记录.md)。

## 模组

| 模组 | 一句话 | 装服务器 | 文档 |
|---|---|---|---|
| [CoopFamily](mods/CoopFamily) | 联机用的家族/婚姻/生育规则：同性近亲、快捷求婚、多配偶、抢婚、子女上限、生育概率、NPC 通婚。只管机制，不管对话 | 是 | [README](mods/CoopFamily/README.md) · [安装说明](mods/CoopFamily/release-docs/安装说明.txt) |
| [LivingCharacters](mods/LivingCharacters) | 服务端性格 + 成对记忆 → 大地图 AI（含第三方介入）；内置原 WarCouncil 的战术建议评分层，人格驱动可有理由地越权；客户端百科分区、近期事件与对话 | 是 | [README](mods/LivingCharacters/README.md) |
| [MultipleFix](mods/MultipleFix) | 经验/升级倍率、战役修补、家族页改外观/洗点，以及队伍界面换装同步与装备防吞；功能源码按用途分类 | 是 | [README](mods/MultipleFix/README.md) |
| [AffixLoot](mods/AffixLoot) | 词缀战利品：商店/战利品/竞技场/锻造/敌人装备挂词缀，附魔台 | 是 | [README](mods/AffixLoot/README.md) |
| [CoopBattleImmersion](mods/CoopBattleImmersion) | 战场氛围、大小旗、增量旗帜色板与玩家颜色跨存档恢复；战场氛围不打 Harmony，与 Coop 的口令语音同步共存 | 是（色板与存档修复；战场音画不挂服务端） | [README](mods/CoopBattleImmersion/README.md) |
| [HOI](mods/HOI) | 任意两个王国开战时在玩家大地图客户端播 HOI4 宣战音效（战场里不播），音量与试听在管理器里 | 是（只记日志，不播音） | [README](mods/HOI/README.md) |
| [CoopRtsCamera](mods/CoopRtsCamera) | 战场自由相机（默认开）与命令指挥层（默认关）：划阵线、相对位置移动、队列、宽度、冲锋/防守/面朝敌/跟随、齐射、集火；命令全走 `PlayerOrderController`，零 Harmony，不用同步通道 | 是（只读配置，不装相机与指挥） | [README](mods/CoopRtsCamera/README.md) |

各模组版本号以 `mods\<Mod>\ModuleTemplate\SubModule.xml` 为准。

### 共享库（`libs\`，编进各模组，不是独立模块）

| 库 | 作用 |
|---|---|
| [CoopBridge](libs/CoopBridge) | 中间层：日志、路径、配置解析、Coop 反射、Harmony 宿主、网络与消息、玩家身份、会话重置、同步内核 `Sync\` |
| [CoopSync](libs/CoopSync) | 主同步消息 `SyncEnvelope`：编成 `CoopSync.dll`，各模组双端各装同一份；LC 旧 IPC 例外见同步层设计 |
| [CoopUiExtender](libs/CoopUiExtender) | 在既有 Gauntlet 页面里追加可折叠分区、追加按钮 |
| [CoopDialogue](libs/CoopDialogue) | 声明式对话：条件、置灰提示、选项与结果 |

各库都有 README，改之前先读。

## 构建

```powershell
# 构建全部
powershell -NoProfile -ExecutionPolicy Bypass -File tools\build-all.ps1

# 只构建一个
powershell -NoProfile -ExecutionPolicy Bypass -File tools\build-all.ps1 -Only CoopFamily

# 装到本机（客户端 + 服务端）
powershell -NoProfile -ExecutionPolicy Bypass -File mods\CoopFamily\install.ps1
```

产物在各模组的 `stage\<Mod>\`，把整个目录拷到 `Modules\`（客户端）或
`…\DedicatedServer\engine\Modules\`（服务器）即可。两端装同一份 DLL（单目标 `netstandard2.0`），
再加一份 `CoopSync.dll`（各模组共用，`build.ps1` 会一起拷；`package-all.ps1` 校验双端与跨模组同哈希）。

构建环境：`tools\find-dotnet.ps1` 自动找 SDK（`COOP_DOTNET` → PATH → 工作区便携 SDK）；
游戏与专用服务器路径在 `Directory.Build.props` 里，换机器用 `BANNERLORD_DIR` 或
`-p:BannerlordRoot=...` / `-p:CoopServerRoot=...` 覆盖（`CoopServerRoot` 只有默认路径和 MSBuild 属性）。

## 打包（分发用）

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\package-all.ps1   # 一体包 + 每个模组的单包
powershell -NoProfile -ExecutionPolicy Bypass -File tools\package.ps1 -Mod MultipleFix   # 只打一个
```

产物在 `dist\`（已 gitignore）：`coop-mods-<日期>.zip` 一体包 + `bundle\` 解压后目录 +
每个模组的 `<Mod>-v<版本>-coop.zip`。包内没有多余嵌套层，zip 根就是各模组目录；
`安装说明.txt` 按实际打进去的模组动态生成，`版本.txt` 记录各模组版本。
分发：把一体包发给每个人 → 解压到 `Modules\`（服务器是 `…\DedicatedServer\engine\Modules\`）→ 启动器勾选 → 进服。
双端必须是同一个包。

## 测试

```powershell
# 离线自检（不启动游戏）；同步层、会话生命周期与打包一致性用 selftest-sync
powershell -File tools\selftest-multiplefix.ps1
powershell -File tools\selftest-sync.ps1

# 独立 data-dir 的测试服务器（端口从 5000 起，避开线上 4200）
powershell -File tools\testserver\run-server.ps1 -SaveSource "...\某存档.sav"
```

0 玩家时 Coop 会把战役锁在 Pause，AI 不会 tick；`tools\testserver\KeepPlaying` 是测试专用模块，
跳过原版 `Campaign.TickMapTime` 自己推进时间（不要装进正式环境）。
自检清单见各 `tools\selftest-*.ps1` 的文件头；测试服与多开加速见 [测试服说明](tools/testserver/README.md)。

## 版本与发布

每个模组独立版本号，发布时同步两处，`tools\bump-version.ps1` 自动改：

1. `mods\<Mod>\<Mod>.csproj` 的 `<Version>` / `<AssemblyVersion>` / `<FileVersion>`
2. `mods\<Mod>\ModuleTemplate\SubModule.xml` 的 `<Version value="vX.Y.Z"/>`

Tag 规则：`<Mod>-vX.Y.Z`。发布流程：`bump-version.ps1` → 改 `release-docs\安装说明.txt`
→ `package-all.ps1` → commit + tag。

## 新增一个模组

1. `mods\<NewMod>\` 放源码 + csproj + `ModuleTemplate\`；
2. csproj 里 `<Compile Include="..\..\libs\CoopBridge\**\*.cs" />`（不要自己写 Log/配置解析/Harmony 宿主）；
   跨端消息只走 `libs\CoopSync` 的 `SyncKernel`，不要新建消息类型或卫星程序集（见[中间层规范](docs/design/中间层规范.md)）；
3. 写 `build.ps1`（`find-dotnet.ps1` 取 SDK，产物落 `stage\<NewMod>\`），`build-all` 会自动发现；
4. 写 `README.md`、需要配置就加 `tools\manager\schema.json`；
5. 提交并打 tag。

## 管理器增强（与模组解耦）

Coop 更新会换掉管理器前端的 `index-<哈希>.js`，所以「直接替换 bundle」的补丁必然失效；`tools\manager\` 只追加、不改 Coop 页面代码：

```powershell
powershell -File tools\manager\apply.ps1        # 注入「模组配置」tab（幂等；-Check 只检查，-Remove 还原）
powershell -File tools\manager\zh-apply.ps1 -Apply   # 汉化改成「字典重放」，更新后重套一遍
```

字段来自 `tools\manager\schema.json`，读写 `CoopData\mod-config.json` 的自定义段（JSONC 安全，注释保留）。
详见 [tools/manager/README.md](tools/manager/README.md)。

## 目录

```
coop-mods\
├─ mods\              # 每个模组：源码 + csproj + ModuleTemplate\ + build/install 脚本 + README
├─ libs\              # 共享源码库：CoopBridge / CoopSync / CoopUiExtender / CoopDialogue
├─ tools\             # 构建、打包、版本、自检、测试服务器、管理器增强
├─ docs\              # design\（中间层与同步层设计） research\（两份排查记录） + 注释与文档规范.md
├─ Directory.Build.props   # 目标框架、基础引用、游戏/Coop 路径（唯一来源）
└─ README.md
```

工作区里还有（不在本仓库，均只读）：[Coop 参考源码](../reference/BannerlordCoop)、
[游戏 DLL 与反编译源码](../reference/BannerlordDecompiled)、[参考模组](../reference)、
便携 SDK 与反编译器（`tools\dotnet`、`tools\ilspy`，由 `tools\find-dotnet.ps1` 找到）。
