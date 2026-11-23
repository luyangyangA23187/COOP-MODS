# coop-mods —— Bannerlord Coop 适配模组

给 **Bannerlord Coop v0.1.7（游戏 v1.4.8）** 专用服务器写的一组小模组。
每个模组都是「服务端权威 + 客户端只做显示」的结构，双端版本必须一致，
否则 Coop 会拒绝加入。

## 模组列表

| 模组 | 版本 | 作用 | 文档 |
|---|---|---|---|
| [CoopFamily](mods/CoopFamily) | 1.1.2 | 同性/近亲婚姻、快捷求婚、多配偶、抢婚、子女上限、生育概率、快速成长 | [README](mods/CoopFamily/README.md) · [安装说明](mods/CoopFamily/release-docs/安装说明.txt) · [设计与实测](docs/CoopFamily-设计与实测.md) |
| [XpMultiplier](mods/XpMultiplier) | 1.0.0 | 英雄技能经验 / 兵种经验 / 升级速度倍率 | [README](mods/XpMultiplier/README.md) |

## 目录结构

```
coop-mods\
├─ mods\
│  ├─ CoopFamily\          # 一个模组一个目录：源码 + csproj + ModuleTemplate + build/install 脚本
│  │  ├─ README.md         # 开发/安装/自检说明
│  │  ├─ release-docs\     # 随构建拷进模块目录的玩家说明书
│  │  ├─ ModuleTemplate\   # SubModule.xml（版本号在这里）
│  │  ├─ stage\            # 构建产物（gitignore）
│  │  └─ bin\ obj\         # 中间产物（gitignore）
│  └─ XpMultiplier\
├─ docs\                   # 跨模组的设计/实测长文
├─ tools\
│  ├─ find-dotnet.ps1      # 找一个真能用的 dotnet SDK（本机 PATH 那个是坏的）
│  ├─ build-all.ps1        # 依次构建 mods\ 下所有模组
│  ├─ package.ps1          # 打单个模组的发布 zip
│  ├─ package-all.ps1      # 打「全部模组」一体包（dist\bundle + coop-mods-<日期>.zip）
│  ├─ bump-version.ps1     # 改版本号（csproj + SubModule.xml 同步）
│  └─ manager\             # 管理器增强：新 tab（模组配置）+ 汉化「字典重放」
├─ dist\                   # 发布物（gitignore）：一体包 / 单模组包 / bundle 目录
├─ .gitignore
├─ CHANGELOG.md
└─ README.md
```

## 快速开始

```powershell
# 构建全部
powershell -NoProfile -ExecutionPolicy Bypass -File tools\build-all.ps1

# 只构建一个
powershell -NoProfile -ExecutionPolicy Bypass -File tools\build-all.ps1 -Only CoopFamily

# 装到本机（服务端 + 客户端）
powershell -NoProfile -ExecutionPolicy Bypass -File mods\CoopFamily\install.ps1
```

构建产物在各模组的 `stage\<ModName>\`，整个目录拷到 `Modules\`（客户端）或
`…\DedicatedServer\engine\Modules\`（服务器）即可。

## 打包（分发用）

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\package-all.ps1
```

产出（`dist\` 已 gitignore）：

```
dist\
├─ coop-mods-YYYYMMDD.zip        ← 一体包：客机解压到 Modules\ 就直接齐活
├─ bundle\                       ← 一体包解压后的目录（想直接拷文件夹也行）
├─ CoopFamily-v1.1.2-coop.zip    ← 单模组包（只更新一个模组时用）
└─ XpMultiplier-v1.0.0-coop.zip
```

一体包的结构**没有多余嵌套层**：zip 根就是各模组目录，外加 `安装说明.txt`、
`版本.txt`（每个模组的版本 + DLL 哈希）、各模组的 `install.ps1` / `uninstall.ps1`。

```
coop-mods-20261123.zip
├─ CoopFamily\        ← 解压后 = Modules\CoopFamily\
├─ XpMultiplier\
├─ 安装说明.txt       ← 客户端/服务端怎么装、升级、排错
├─ 版本.txt
├─ install.ps1
└─ uninstall.ps1
```

所以分发流程就是：把 `dist\coop-mods-<日期>.zip` 发给每个人 →
解压到 `…\Mount & Blade II Bannerlord\Modules\`（服务器是
`…\DedicatedServer\engine\Modules\`）→ 启动器勾选 → 进服。
双端必须用同一个包，否则 Coop 会以模块版本不一致拒绝加入。

### 只打一个模组

```powershell
# 只构建 + 打包 XpMultiplier；不碰 CoopFamily
powershell -NoProfile -ExecutionPolicy Bypass -File tools\package.ps1 -Mod XpMultiplier

# 已经构建过，只想重新压一次
powershell -NoProfile -ExecutionPolicy Bypass -File tools\package.ps1 -Mod XpMultiplier -SkipBuild
```

产物 `dist\<Mod>-v<版本>-coop.zip`，里面同样**没有多余嵌套层**
（解压到 `Modules\` 就是 `Modules\<Mod>\`）。单独包只适合"只更新一个模组"的场合；
发给新玩家时还是一体包更省事，免得漏装。

## 环境

- .NET SDK 6（`tools\find-dotnet.ps1` 会自动找：`COOP_DOTNET` → PATH → 工作区里的便携 SDK）
- 游戏：`D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord`
- 专用服务器：`D:\Games\steam\steamapps\workshop\content\261550\3770450698\DedicatedServer`

游戏目录默认写死本机路径，换机器用 MSBuild 属性覆盖（环境变量或 `-p:` 都行）：

```powershell
dotnet build mods\CoopFamily\CoopFamily.csproj -c Release `
  -p:BannerlordRoot="D:\...\Mount & Blade II Bannerlord" `
  -p:CoopServerRoot="D:\...\DedicatedServer"
```

## 客户端 / 服务端差异

Coop 的模块清单校验要求两端装同一套模块（缺一个或版本不一致就进不去），
所以每个模组两边都要装。但"两边都装"不等于"两边二进制一样"：

| 模组 | 构建 | 客户端 | 服务端 |
|---|---|---|---|
| **CoopFamily** | 双目标 | `netstandard2.0`（约 56 KB）：对话选项与条件、直接求婚的 barter、放行原版"玩家必须未婚"条件、聘礼归零、替换婚姻/生育模型（让本机 UI 判定和服务端一致） | `net6.0`（约 83 KB）：替换模型 + 4 个 Harmony 补丁（恋爱/婚姻校验放行、聘礼归零、`MarriageAction` 婚后修复）、出生改族/快速成长/多配偶每日修复、直接求婚的服务端校验 |
| **XpMultiplier** | 单目标 | 同一份 DLL：仅为通过模块校验、界面数值一致 | 同一份 DLL：真正算倍率的地方（服务端权威） |

所以：

- CoopFamily 的模块目录里 `bin\Win64_Shipping_Client` 与 `bin\Win64_Shipping_Server`
  **是两个不同的 DLL**，装的时候别互换（包和脚本都已经放好了）；
- XpMultiplier 两边是同一份 `netstandard2.0` DLL，构建脚本会自动复制两份到两个 bin 目录；
- 判断"某个改动要不要动客户端"：改**判定/数值**通常只需服务端；改**对话/界面/提示**
  才需要客户端。两边共享的代码（规则、配置、日志）会同时进两个 DLL。

## 版本与发布

每个模组独立版本号，约定三处同步（`tools\bump-version.ps1` 会一起改）：

1. `mods\<Mod>\<Mod>.csproj` 的 `<Version>` / `<AssemblyVersion>` / `<FileVersion>`
2. `mods\<Mod>\ModuleTemplate\SubModule.xml` 的 `<Version value="vX.Y.Z"/>`
3. `CHANGELOG.md` 里对应模组的一节

Tag 规则：`<Mod>-vX.Y.Z`，例如 `CoopFamily-v1.1.2`、`XpMultiplier-v1.0.0`。

发布流程：

```powershell
powershell -File tools\bump-version.ps1 -Mod CoopFamily -Version 1.1.3
# 改 CHANGELOG.md、release-docs\安装说明.txt
powershell -File tools\package-all.ps1
git add -A; git commit -m "CoopFamily 1.1.3: ..."
git tag CoopFamily-v1.1.3
```

## 新增一个模组

1. `mods\<NewMod>\` 放源码 + `<NewMod>.csproj` + `ModuleTemplate\SubModule.xml`
2. 写一个 `build.ps1`：`$src = $PSScriptRoot`，用
   `& (Join-Path $src '..\..\tools\find-dotnet.ps1')` 取 dotnet，
   产物落到 `$src\stage\<NewMod>\`（`tools\build-all.ps1` 会自动发现）
3. 写 `README.md`（版本、构建、安装、配置、日志）
4. `CHANGELOG.md` 加一节
5. 提交并打 tag

`build-all.ps1` 只是遍历 `mods\` 下带 `build.ps1` 的目录，不需要注册。

## 不在这个仓库里的东西

以下内容留在工作区 `..\coop-zh\`，不进版本库（体积大 / 属于工具产物）：

- 反编译的 Coop / 原版源码（`_decomp\`）—— 排查问题时的参考资料
- 便携 .NET SDK（`_build\dotnet\`）、测试服务器沙盒（`_build\srvtest\`）
- 存档备份（`_backup\`）、发布 zip、管理器汉化/可视化补丁（`ui-patch\` 等）

如果以后想把启动器汉化补丁也纳入版本管理，可以新建 `patches\launcher-zh\`，
它和模组的构建方式不同（是对打包好的 JS/CSS 做替换 + 哈希清单），
建议单独一个目录、单独一套 apply/restore 脚本。

## 管理器增强（与模组解耦）

Coop 更新会换掉 `dist\assets\index-<哈希>.js`，所以旧的两套「直接替换 bundle」补丁必然失效。
`tools\manager\` 换了一种做法：**只追加、不改 Coop 页面代码**。

```powershell
# 在管理器左侧加一个「模组」tab（配置 familyRules / xpMultiplier）
powershell -File tools\manager\apply.ps1            # 注入（幂等；-Check 只检查、-Remove 还原）
# 汉化改成「字典重放」，更新后重新套一遍
powershell -File tools\manager\zh-apply.ps1 -Apply
```

- 注入点就三处固定文件名：`dist\index.html`（一行 script）、`dist-electron\index.mjs`（preload 桥）、
  `dist-electron\index.js`（我们的 IPC）；`-Remove` 能逐字节还原；
- tab 的字段来自 `tools\manager\schema.json`，读写 `CoopData\mod-config.json` 的
  `familyRules` / `xpMultiplier` 段（JSONC 安全，注释保留）；
- 汉化不再整份替换，按字典对当前 bundle 做 UI 文案替换 + 指令目录按 id 合并，
  未命中的词条列在 `tools\manager\out\`。详见 [tools/manager/README.md](tools/manager/README.md)。
