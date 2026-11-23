# CoopFamily —— 联机用「家族 / 婚姻 / 生育」规则模组

给 Bannerlord Coop（v0.1.7 / 游戏 v1.4.8）专用服务器做的规则模组：同性/近亲婚姻、
快捷求婚、多配偶（后宫）、抢婚、子女上限与入族、生育概率、快速成长。
服务端权威，客户端只做同规则的显示镜像。

- 当前版本：**1.1.2**（版本号在 `CoopFamily.csproj` 与 `ModuleTemplate\SubModule.xml`，两处必须一致）
- 面向玩家的说明书：[release-docs/安装说明.txt](release-docs/安装说明.txt)（会随构建拷进模块目录）
- 设计与实测记录：[../../docs/CoopFamily-设计与实测.md](../../docs/CoopFamily-设计与实测.md)

## 构建

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File mods\CoopFamily\build.ps1
```

产物 `stage\CoopFamily\`（已 gitignore）：

```
stage\CoopFamily\SubModule.xml
stage\CoopFamily\安装说明.txt
stage\CoopFamily\bin\Win64_Shipping_Client\CoopFamily.dll   # netstandard2.0
stage\CoopFamily\bin\Win64_Shipping_Server\CoopFamily.dll   # net6.0 + Harmony 补丁
```

双目标的原因：专用服务器是 .NET 6（配合 Coop 自带的 0Harmony 做真补丁），
客户端是 .NET Framework 4.7.2（Harmony 只能走反射）。详见设计文档第 10 节。

## 安装 / 卸载

```powershell
# 装到本机的服务端 + 客户端（会检查 DLL 是否被占用）
powershell -NoProfile -ExecutionPolicy Bypass -File mods\CoopFamily\install.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File mods\CoopFamily\uninstall.ps1
```

`install.ps1` 会：拷模块 → 往 `server-config.json` 的 `modules` 加 `"CoopFamily"`
→ 在启动器 `LauncherData.xml` 里勾选。换机器用环境变量覆盖路径：
`COOP_SERVER_ROOT` / `BANNERLORD_ROOT`。

## 配置

配置在 **`CoopData\mod-config.json` 的 `familyRules` 段**（管理器「模组配置」页写的就是它）。
注意这一段**不随 Coop 同步**（`ModConfigData` 把它当未知键，`NetworkLoadModConfig`
只发 `modOptions`），所以：

- **服务端那份是权威的**：能不能结婚、子女上限、生育概率都由它决定；
- 客户端那份只影响**界面显示**；读不到时用 `Config.CreatePermissiveClientDefaults()`
  的宽松默认值（关系门槛 0、同性/近亲允许、多配偶开），避免"只有主机能看到求婚"；
- `minRelationForMarriage` 只有**显式配置过**才生效（`RelationGateConfigured`）。

键的完整列表见 `Config.cs` 与说明书。

## 日志

`CoopData\CoopFamily.log`，格式：

```
MM-dd HH:mm:ss [S|C][LEVEL] 正文
```

`S` = 专用服务器，`C` = 客户端（同机时两者写同一个文件，所以必须有角色标记）。
求婚选项被隐藏时会带双方名字：

```
[dialog] 求婚选项不显示：交战中 | me=千早爱音 clan=嫖娼的娼 -> npc=xxx clan=yyy
```

## 服务端自检

在 `CoopData` 放一个 `CoopFamily.selftest`，内容决定跑什么（跑完自动改名 `.done`）：

| 内容 | 作用 |
|---|---|
| `players` | 打印玩家表 / 玩家英雄 / 玩家家族 / 多配偶状态，并跑一遍 `RepairAll` |
| `players:break` | 同上，但先清掉每个玩家英雄的正妻指针再修（验证修复覆盖面） |
| `report` / `report:名字` | 只报告某个英雄的配偶状态 |
| `list:关键词` | 按名字/id 列英雄 |
| `marry:Hero_A:lord_B` | 直接给两个英雄办结婚 |
| `名字:3` | 对指定英雄连娶到 3 个（**会改存档**，只能在副本上跑） |

⚠ 除 `players` / `report` / `list` 外都会改存档，务必对着存档副本跑。

## 代码地图

| 文件 | 管什么 |
|---|---|
| `SubModule.cs` | 入口：读配置、替换 Marriage/Pregnancy 模型、注册 behavior、挂补丁 |
| `MarriageDialogBehavior.cs` | 「我想与你结为夫妻。」对话选项 + 婚姻 barter 入口 |
| `FamilyMarriageModel.cs` | `MarriageModel`：能否结婚、婚后家族归属、NPC 结婚概率 |
| `FamilyPregnancyModel.cs` | `PregnancyModel`：孕期/概率/双胞胎 + 每日怀孕判定 |
| `FamilyRules.cs` | 纯计算：玩家英雄识别、子女计数、生育容量（含按天缓存） |
| `FamilyBehavior.cs` | 出生改族、快速成长、多配偶每日修复 |
| `Polygamy.cs` / `PolygamyPatches.cs` | 多配偶的数据模型与四个服务端 Harmony 补丁 |
| `InstantMarriagePatches.cs` | 服务端：放开恋爱等级校验、聘礼归零、接管"直接求婚"上下文 |
| `ClientPolygamyPatches.cs` | 客户端：放宽原版"玩家必须未婚"的对话条件、聘礼归零 |
| `CoopPlayerBridge.cs` | 反射访问 Coop 的 `IPlayerManager`，列出所有玩家英雄 |
| `CoopConfig.cs` / `Config.cs` / `Log.cs` | 配置读取（含目录钉住）、配置模型、日志 |

### 给后来者（尤其是接手的 AI）

**不要用 `Hero.MainHero` 或 `Clan.PlayerClan` 当"玩家"的判断依据。**
专用服务器上实测 `MainHero = Pacarios`、`PlayerClan = Therycos`（一个早就不用的
家族），两个真玩家都识别不到。所有"这是不是玩家的"判断走
`FamilyRules.IsPlayerHero / IsPlayerClan / PlayerHeroes / LocalPlayerHero`
（底层是 `CoopPlayerBridge` 的玩家表，离线时退到存档 json）。

## 发布流程

1. `tools\bump-version.ps1 -Mod CoopFamily -Version X.Y.Z`
2. 更新 `release-docs\安装说明.txt` 与 `../../CHANGELOG.md`
3. `build.ps1` → 打 zip → `git commit` → `git tag CoopFamily-vX.Y.Z`
