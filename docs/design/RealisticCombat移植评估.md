# Realistic Combat 移植评估

对象：Realistic Combat Mod v1.10.2（模块 id `RCM`，自带集成版 `RealisticBlood`），目标 1.5.7 线。

## 结论

- 搬：材质护甲伤害模型（整段替换 `ComputeBlowDamage`）、熟练度缩放、穿透、武器修正、冲锋与骑枪数值、真实盾牌 hitbox、护甲数值显示与 tooltip。
- 改后搬：震荡硬直、骑枪破盾击倒、集成血液粒子（改判定入口并去掉与 Coop 的重复表现）。
- 不搬：加载顺序弹窗与「独立 Realistic Blood」弹窗（服务端没有启动器界面）、DDG 材质吸收补丁（可选依赖，缺模块即跳过）、`RCMPenetrationBehavior`（只打日志，不改状态）。
- 先测：双端原样装 RCM，确认 Coop 的 0Harmony 与 RCM 补丁共存、服务端起服不因 UI 补丁失败。
- 已离线验证：27 个补丁类里 26 个能挂到 1.5.7 的目标方法上（在 0Harmony 2.4.2 与 2.4.3 下都是 26/26），跳过的是缺 DDG 盔甲模块的可选补丁。

## 对象

| 项 | 值 |
|---|---|
| 模块 | `RCM` v1.10.2；`bin` 只有 `RealisticCombatMod.dll`，不捆绑 0Harmony |
| 依赖 | 硬依赖 `Bannerlord.Harmony` + Native/SandBoxCore/Sandbox/CustomBattle/StoryMode v1.5.7；35 个可选盔甲/武器包，标 `LoadBeforeThis` |
| 补丁 | 27 个补丁类：`MissionCombatMechanicsHelper`（伤害公式、击倒击退、弹刀、骑枪削盾）、`Agent`（`HandleBlow`、护甲效果）、`Mission`（命中回调、命中粒子、导弹碰撞）、`SpawnedItemEntity`、`SandboxAgentStatCalculateModel`、`SPInventoryVM`/`ItemMenuVM` |
| 数据 | 45 组 Items：`ModuleData` 里是同名 `.xml` 存根配同名 `.xslt`，引擎在原版与其它模组的 Items 文档上做变换；DLL 内没有 XML 解析或 XSLT 代码 |
| 配置 | 数值全在 `Modules\Realistic Combat Mod\config\rcm_config.xml`（首次运行生成）：材质基础护甲、对材质伤害乘数、穿透、武器修正、穿透阈值、冲锋、盾击/拳/踢/柄击、震荡与弹刀、KO 概率 |

## 判据

| # | 约束 | 出处 |
|---|---|---|
| C1 | 伤害只在攻击方客户端算一次，随 Blow 发给受害方客户端应用 | `BannerlordCoop\source\Missions\Battles\BattleDamageRouter.cs:715`、`source\Missions\Agents\Patches\AgentDamagePatch.cs:14` |
| C2 | 非攻击方客户端不重跑命中回调；受害端只应用收到的 Blow | `AgentDamagePatch.cs:74`、`BattleDamageRouter.cs:695` |
| C3 | `KnockBack`/`KnockDown` 标志在命中回调之前由 `Mission.CreateMeleeBlow` 算进 Blow，因此击倒判定随 Blow 复制 | 1.5.7 `Mission.CreateMeleeBlow`（`tools\ilspy\ilspycmd.exe -t Mission "<游戏>\bin\Win64_Shipping_Client\TaleWorlds.MountAndBlade.dll"`） |
| C4 | 非本地 agent 的 `Agent.RegisterBlow` 被门禁挡回，攻击方替受害者调它的补丁会静默失效 | `AgentDamagePatch.cs:33`、`:40` |
| C5 | 服务端只有战役、没有 mission；mission 补丁必须按端短路 | `libs\CoopBridge\Env.cs`、`mods\CoopBattleImmersion\README.md:51` |
| C6 | 客户端多出的模块会被拒（`Server does not support module`）：RCM 和它要打的每个盔甲包都得登进服务端 `server-config.json` | Coop v0.1.9 `GameInterface.ModuleValidator` |
| C7 | 不引用 0Harmony：`HarmonyHost` 支持 Prefix/Postfix/Finalizer 与优先级，但只接受显式目标，不做 attribute 扫描 | `libs\CoopBridge\HarmonyHost.cs:328`、`:441` |
| C8 | 双端模块 id + 版本一致 | `AGENTS.md` §6 |

## 功能矩阵

| 功能 | 结论 | 落地 |
|---|---|---|
| 材质分层护甲（Cloth…PlateThick）与 Cut/Pierce/Blunt 对材质乘数 | 搬 | 原公式整体搬进新模块的 `ComputeBlowDamage` 前缀 |
| 命中部位、肢体段、护甲覆盖、面部暴露指数、钝击创伤 | 搬 | 同上 |
| 熟练度缩放、穿透阈值与箭/弩/标枪系数、武器修正、偷袭 | 搬 | 同上 |
| 冲锋伤害（含马甲）、骑枪数值、无甲骑手加成 | 已落地（只搬倍率） | `mods\CoopBattleImmersion\Combat\ChargeDamageFeature.cs`：最终伤害乘 `charge_damage_multiplier`（默认 1），不区分战役、不乘马甲；材质与骑手加成等原公式不搬 |
| 真实盾牌 hitbox（改 `AgentDrivenProperties`） | 搬 | 逐客户端计算，两端配置必须一致 |
| 护甲数值显示、护甲 tooltip | 搬 | 客户端 UI，服务端跳过 |
| 物品数据 45 组 XSLT（价格、等级、重量、材质、改名） | 搬 | 双端同模块同加载顺序 |
| 钝击面部 KO、冲锋击倒/击退、骑枪击倒 | 搬 | 随 `Blow.BlowFlag` 复制，需实测 |
| 震荡硬直（在 `Agent.HandleBlow` 把 `InflictedDamage` 改成 1） | 已落地 | `mods\CoopBattleImmersion\Combat\StaggerFeature.cs`：只作用于本机主控身体，血量当场还原 |
| 骑枪破盾击倒（攻击方客户端替受害者 `RegisterBlow` + tick 里补击倒） | 已落地 | `mods\CoopBattleImmersion\Combat\CouchBreakFeature.cs`：改由受害端本地排队、下一帧自击倒，不需同步通道 |
| 集成血液粒子 | 改后搬 | 只保留受害者客户端本地表现，去掉与 Coop `PresentRoutedMeleeBlood` 的重复 |
| DDG 材质吸收补丁 | 不搬 | 可选依赖，缺模块即跳过 |
| 加载顺序 / 独立 Realistic Blood 弹窗 | 不搬 | 服务端无启动器界面 |
| `RCMPenetrationBehavior` 导弹穿透日志 | 不搬 | 只打日志，不改状态 |

## 落地

- 已落地：震荡硬直、骑枪破盾击倒、长杆刺击破防、冲撞伤害倍率都在 `mods\CoopBattleImmersion` 的 `Combat\`（不装 RCM，材质护甲与伤害模型不搬），
  双端同 DLL、服务端 `Env.IsServer` 短路、零同步通道；详见它的 `README.md`。
- 其余功能仍按上表推进，需要整段搬 `ComputeBlowDamage` 与 45 组 Items XSLT。
- 并入模块 `CoopBattleImmersion` 的 `Combat\`：双端同 DLL，服务端 `Env.IsServer` 短路；一期不新增 `IMessage`。
- 必改三处：`SubModule` 的 `PatchAll` 拆成逐补丁 try/catch 并按端分流（服务端没有 Gauntlet，UI 补丁直接跳过，否则第一个失败的补丁会中断后面全部）；全部挂点改 `HarmonyHost`；`rcm_config.xml` 随发布流程一起下发，避免两端数值不同。
- 原样试装不用改代码：`SubModule.xml` 不要设 `DedicatedServerType=none`（服务端要靠 SubModule 加载 45 组 Items XML），把它和所有盔甲包登进服务端 `modules`。
- 服务端没有战役权威的伤害校验：数值一致性全靠「所有客户端跑同一份 RCM + 同一份配置」，这是可接受的前提，不是可省的前提。

## 分期

| 阶段 | 内容 | 规模 |
|---|---|---|
| 1 | 伤害公式、穿透、修正、冲锋、盾牌 hitbox、护甲显示 | M |
| 2 | 物品数据与配置下发 | M |
| 3 | 击倒链改造（骑枪破盾、震荡硬直、血液去重） | M，依赖实测 |

## 先测两件事

1. 双端原样装 RCM（客户端 + `tools\testserver`），能否起服、Coop 是否报 0Harmony/MonoMod 冲突、RCM 补丁是否生效（`DebugMode` 打开看 `STAGGER`/`BOUNCE` 行与 `[harmony]` 行）。
2. 多人打一场：玩家受到的伤害是否等于攻击方算出的数字，受害方是否出现 `KnockBack`/`KnockDown` 动作。
