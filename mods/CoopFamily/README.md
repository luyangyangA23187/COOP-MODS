# CoopFamily —— 联机用「家族 / 婚姻 / 生育」规则模组

给 Bannerlord Coop（v0.1.7 / 游戏 v1.4.8）专用服务器做的规则模组：同性/近亲婚姻、
快捷求婚、多配偶（后宫，第一个娶的是正妻、后面的是妾室）、抢婚、子女上限与入族、生育概率、快速成长。
服务端权威，客户端只做同规则的显示镜像。

- 当前版本：**1.1.2**（版本号在 `CoopFamily.csproj` 与 `ModuleTemplate\SubModule.xml`，两处必须一致）
- 面向玩家的说明书：[release-docs/安装说明.txt](release-docs/安装说明.txt)（会随构建拷进模块目录）
- 现行设计：[../../docs/design/家族婚姻-CoopFamily.md](../../docs/design/家族婚姻-CoopFamily.md)；调研与实测记录（归档）：[../../docs/archive/家族婚姻-调研与实施记录.md](../../docs/archive/家族婚姻-调研与实施记录.md)

## 构建

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File mods\CoopFamily\build.ps1
```

产物 `stage\CoopFamily\`（已 gitignore）：

```
stage\CoopFamily\SubModule.xml
stage\CoopFamily\安装说明.txt
stage\CoopFamily\bin\Win64_Shipping_Client\CoopFamily.dll
stage\CoopFamily\bin\Win64_Shipping_Server\CoopFamily.dll
```

单目标 `netstandard2.0`：**客户端与服务端装同一份 DLL**，运行期用
`CoopBridge.Env.IsServer / IsClient` 分流，不再有 `#if NET6_0_OR_GREATER`。
Harmony 走 `CoopBridge.HarmonyHost`（反射 Coop 已加载的那一份 0Harmony，自己不引用、不自带）。
日志 / 路径 / 配置 / 反射 / 网络 / 玩家探针都在源码级共享库 `libs\CoopBridge`（编进本 DLL，不是独立模块）。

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

模块目录下的 `CoopFamily.log`（`Modules\CoopFamily\CoopFamily.log`；测试/多开时用环境变量
`COOPFAMILY_LOG_DIR` 指定目录，两端各写自己那边的那一份），格式：

```
MM-dd HH:mm:ss [S|C][LEVEL] 正文
```

`S` = 专用服务器，`C` = 客户端。两端各写自己模块目录下的那一份；同机、或都设了同一个
`COOPFAMILY_LOG_DIR` 时会写进同一个文件，所以每行都必须带角色标记。
**求婚对话已经搬到 LivingCharacters**（见那边 `Dialogue\`），所以「选项为什么是灰的 / 为什么不出现」
的信息分两处：

- **门槛（置灰原因）在 LivingCharacters 的日志**：`[dlg] ...` + `CoopData\LivingCharacters.log`；
- **机制侧拒绝的原因在本模组**：`[api] 提亲选项置灰：好感不足 relation=12 | …`（同一个对象只在
  结论变化时打一行），以及 `InstantMarriagePatches` 服务端校验失败的行。

```
[api] 提亲选项置灰：好感不足 relation=12 | me=千早爱音 clan=嫖娼的娼 -> npc=xxx clan=yyy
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

客户端百科显示（正妻 / 妾室）另有一个不启动游戏的离线自检：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-coopfamily-client.ps1
```

它加载游戏 DLL + Coop 的 0Harmony + 本模组的 DLL（双端同一份），验证：两条百科 Harmony 补丁
（`EncyclopediaHeroPageVM.Refresh` / `ConversationHelper.GetHeroRelationToHeroTextShort`）挂得上；
`Hero.set_Spouse` 镜像补丁挂得上；三条原版对话条件补丁与调情台词选词规则四种组合都对；
服务端那两组补丁（`MarriageAction.Apply` + `DefaultMarriageModel` 六个成员）也能挂上
（离线进程里 `GameInterface` 没加载，Coop 内部两条补丁会跳过，属预期）；
外加 DialogueApi v1 契约与 LivingCharacters 反射桥。

## 代码地图

| 文件 | 管什么 |
|---|---|
| `SubModule.cs` | 入口：`Log.Init` / `Env.Refresh` / 读配置、替换 Pregnancy 模型、注册 behavior、挂补丁（客户端专属补丁一律 `if (Env.IsClient)` + try/catch） |
| `DialogueApi.cs` | **对话层的机制入口**（求婚对话在 LivingCharacters）：`LocalPlayer` / `CanOffer` / `BlockReason` / `StartBarter`。跨模组契约 v1，对方用反射调用 |
| `FamilyMarriagePatches.cs` | **补丁原版 `DefaultMarriageModel` 的六个成员**（年龄 / 配对判定 / 未婚判定 / 婚后家族 / NPC 概率）。不整模型替换，Coop 的 `PlayerMarriageModelPatches`（玩家↔玩家接管）因此仍然生效；那条 prefix 返回 false 时我们的 postfix 会原样保留它的结果 |
| `FamilyPregnancyModel.cs` | `PregnancyModel`：孕期/概率/双胞胎 + 每日怀孕判定 |
| `FamilyRules.cs` | 纯计算：玩家英雄识别、子女计数、生育容量（含按天缓存） |
| `FamilyBehavior.cs` | 出生改族、快速成长、多配偶每日修复 |
| `Polygamy.cs` / `PolygamyPatches.cs` | 多配偶的数据模型与 Harmony 补丁（第一个娶的是正妻，其余是妾室）。裸写配偶只有 `Polygamy.SetSpouseRaw` 一个入口；结婚补丁挂在 `MarriageAction.Apply`（客户端被 Coop 拦在 `Apply`，`ApplyInternal` 根本不会执行） |
| `InstantMarriagePatches.cs` | 服务端：放开恋爱等级校验、聘礼归零、接管"直接求婚"上下文 |
| `ClientPolygamyPatches.cs` | 客户端：放宽原版"玩家必须未婚"的对话条件、调情台词按「对面性别」选词（修同性配对冒异性台词）、聘礼归零 |
| `ClientPolygamyMirror.cs` | 客户端：把 Coop 同步来的"换配偶"消息改成同样规则（首妻留槽位，其余单向）。回放前比对服务端权威指针、收到清空（离婚/丧偶）就丢掉待修记录，不会把刚离掉的配偶又写回去 |
| `ClientEncyclopediaPatch.cs` | 客户端：百科家族栏列出妾室，关系显示「正妻 / 妾室」 |
| `CoopPlayerBridge.cs` | 反射访问 Coop 的 `IPlayerManager`，列出所有玩家英雄 |
| `Config.cs` | 配置模型：`Cfg.Load("familyRules")` 读段，默认值与 `Describe()` 都在这儿 |
| `PolygamySelfTest.cs` | 服务端自检（只在 `CoopData\CoopFamily.selftest` 存在时跑，正常游戏不会自动执行） |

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
