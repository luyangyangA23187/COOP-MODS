# Coop 婚姻 / 生育模组 —— 需求梳理与可行性调研

> 目标环境：Bannerlord v1.4.8 + Coop v0.1.7 专用服务器（workshop 3770450698）
> 参考实现：`婚姻和生育【游戏版本1.4.6-1.4.8】`（MarriageFertility，已反编译，1.4MB 源码）
> 调研时间：2026-11-22

---

## 0. 一句话结论

**能做，但不是「装现成 mod」，而是要照它的手法自研一个 Coop 专用 mod，双端同版本安装。**

14 项需求里：

| 档位 | 数量 | 判定 |
|---|---|---|
| 🟢 低风险 | 11 项 | 纯 GameModel / CampaignBehavior 层，不碰 Coop 内部 |
| 🟡 中风险 | 3 项 | 需要 Harmony 到 Coop 内部（恋爱管线），Coop 升级即可能失效 |
| 🔴 高风险 | 0 项 | 「提亲」在 Coop 里已被婚姻交易（barter）取代，语义重新定义即可 |

MarriageFertility 本身**不能直接移植**（已确认：427 个类型、15 个 CampaignBehavior、29 处 Harmony、4 个 GameModel 替换），但它每一项的实现手法都可以照抄——**这是本次调研最大的收获**：它踩过的坑我们不用再踩。

---

## 1. 需求清单（14 项，含建议默认值）

默认值取自 MarriageFertility 的实测值，可作为我们的起点。

### A. 婚姻规则（9 项）

| # | 需求 | 参数 | 建议默认 |
|---|---|---|---|
| A1 | 同性结婚 | `allowSameGenderMarriage` | false |
| A2 | 多配偶 | `allowMultipleSpouses` / `onlyPlayerPolygamy` | true / true |
| A3 | 关系 ≥50 才能结婚或提亲 | `minRelationForMarriage` | 50 |
| A4 | 对已婚对象、关系 ≥50 也能结婚 | `allowMarryMarriedTarget` | false |
| A5 | 近亲婚姻 | `allowRelatedMarriage` | false |
| A6 | 入赘（母系）婚姻 | `enableMatrilocalMarriage` | false |
| A7 | 男 / 女最低结婚年龄分设 | `minMarriageAgeMale` / `minMarriageAgeFemale` | 18 / 18 |
| A8 | NPC 自主结婚：每日概率 + 年龄差上限 | `enableNpcMarriage` / `npcDailyMarriageChance` / `npcMaxAgeDifference` | false / 0.2% / 20 |
| A9 | 配偶婚后必定加入玩家家族 | `spouseAlwaysJoinPlayerClan` | true |

### B. 生育规则（5 项）

| # | 需求 | 参数 | 建议默认 |
|---|---|---|---|
| B1 | 三档每日怀孕概率（主角/配偶、玩家家族、其他英雄） | `enableCustomPregnancy` / `chanceMainHero` / `chancePlayerClan` / `chanceOthers` | false / 2% / 2% / 2% |
| B2 | 生育年龄上下限、孕期、分娩死亡、死产、女婴、双胞胎 | `minPregnancyAge` / `maxPregnancyAge` / `pregnancyDays` / `maternalMortality` / `stillbirth` / `femaleOffspring` / `twins` | 18 / 45 / 36 / 1.5% / 1% / 51% / 3% |
| B3 | 子女数量硬上限（玩家 / 领主分开，计入成年子女 + 在孕预留） | `playerMaxChildren` / `lordMaxChildren` | 30 / 30 |
| B4 | 孩子出生加入母亲家族 | `childJoinsMotherClan` | true |
| B5 | 孩子快速成长（每天 +N 岁天，到设定年龄封顶） | `enableFastGrowth` / `growthDaysPerDay` / `growthStopAge` | false / 30 / 6 |

**注意 B2 的默认值与官方完全一致**——MarriageFertility 的这组数就是从 `DefaultPregnancyModel` 抄的，所以「不改 = 原版手感」，只有开了 `enableCustomPregnancy` 才走自定义概率。

---

## 2. 参考模组（MarriageFertility）的实现手法

逐条对应，**这就是我们的施工图**：

| 需求 | MF 的落点 | 手法 |
|---|---|---|
| A1 同性 | `MfMarriageModel.IsCoupleSuitableForMarriage` | 替换 `MarriageModel` 实例，用自己的 `Helper.GenderSuitable()` 替代 `firstHero.IsFemale == secondHero.IsFemale` |
| A2 多配偶 | `Helper.CanMarrySpouse()` 扩展 + 覆写 `MarriageModel.IsSuitableForMarriage` | 让 `Hero.CanMarry()` 通过；婚姻 Postfix 里修 `ExSpouses`、把旧配偶的 `Spouse` 指针置空（`CleanupExSpousesHistory`） |
| A3 关系门槛 | 未做（MF 的 50 只用在 `HighestRelationSuitor` 找 NPC 求婚对象） | 需自行加到 `IsCoupleSuitableForMarriage` |
| A4 抢亲 | 未做 | 同 A3 的位置 |
| A5 近亲 | `IsCoupleSuitableForMarriage` 里的 `AreHeroesRelated(a,b,3)` 开关 | 一个 bool |
| A6 入赘 | 独立对话 + 战斗投降菜单（`MatrilocalRequest` / `MFReviveHer…` prefab） | 打赢领主时提供「入我族」选项，走 barter 结算 |
| A7 婚龄 | 覆写 `MinimumMarriageAgeMale/Female` | 两个 int |
| A8 NPC 结婚 | 覆写 `NpcCoupleMarriageChance` + `GetHeroMinMarriageAge` + 年龄差判定写进 `IsCoupleSuitableForMarriage` | 原版 `RomanceCampaignBehavior` 每天调用，返回概率即可 |
| A9 入族 | 覆写 `GetClanAfterMarriage`（`JoinPlayerClan`） | 一行判断 |
| B1 三档 | 覆写 `GetDailyChanceOfPregnancyForHero` | 按 `IsPlayer()` / `IsPlayerSpouse()` / `IsPlayerClan()` 三分支 |
| B2 生育参数 | 同一模型里的 7 个 override | 读 MCM 配置 |
| B3 上限 | `PregnancyLimitHelper`（新逻辑，非模型 override） | `GetLivingChildCount()` + `VanillaPregnancyBridge.GetReservedBirthSlots()`，在 3 个受孕入口统一 `HasCapacityForPregnancy()` |
| B4 入母族 | `PregnancyLimitHelper.GetChildClan()` | 出生后改 `Clan` |
| B5 快速成长 | `DailyTickHero` 加年龄 + `MfAgeModel` | 每天给未成年子女加 N 个「年龄天」，封顶 |

**MF 的坑（我们直接避开）**：
1. 它替换了 4 个 GameModel（Age/Marriage/PartySizeLimit/Pregnancy），其中 `PartySizeLimitModel` 只为修玩家部队 bug——我们不需要。
2. 它的 `MfPregnancyModel : DefaultPregnancyModel` 覆写了方法，导致 Coop 挂在这个类上的 patch **静默失效**（见 3.7），这在 Coop 下是隐患。
3. 它把 29 处 Harmony 全塞在 `OnBeforeInitialModuleScreenSetAsRoot` 里 `PatchAll()`，一处失败全崩。

---

## 3. Coop 侧现状（决定可行性的真正约束）

### 3.1 权威模型：服务端跑模拟，客户端只镜像

- `DisablePregnancyCampaignBehavior.RegisterEvents` → `return ModInformation.IsServer`
  即**客户端根本不注册每日怀孕 tick**，全部由服务端算，再下发 `ChangePregnant` / `NetworkUpdateChildrenList`。
- `DisableRomanceCampaignBehavior` → `DailyTick` / `DailyTickClan` 同样只在服务端跑。

👉 **推论**：所有「概率 / 上限 / 每日判定」类的改动，服务端是唯一真相源，客户端装了只是显示用。

### 3.2 婚姻入口是「交易」，不是原版提亲

- `DisableMarriageOfferCampaignBehavior` → `RegisterEvents` 直接 `return false`，**双端全禁**。
- 玩家结婚走 `MarriageBarterHandler` + `MarriageBarterPatch`：对话触发 → barter 界面 → 客户端向服务端申请授权 → 服务端校验并结算 → 客户端本地落地。

👉 **推论**：需求里的「提亲」在 Coop 里等价于「发起婚姻 barter」。要加门槛，加在 barter 可用性判定上，而不是去找提亲行为。

### 3.3 恋爱是 Coop 自研的，服务端权威

`GameInterface.Services.Heroes.RomanceFlow.RomanceAuthority`：

```csharp
// 服务端硬性拒绝
if (playerHero.Spouse != null || targetHero.Spouse != null)
    reason = "Both heroes must be unmarried.";
if (targetHero.IsPlayerHero())
    reason = "Player-to-player romance is not supported.";
```

👉 **A2/A4 的正面阻塞点就在这两行**。不改这里，玩家永远不可能多配偶。

### 3.4 出生是 Coop 自己实现的，孩子归属写死父亲家族

`PregnancyCampaignBehaviorInterface.DeliverOffSpring()`：

```csharp
if (mother.IsPlayerHero() && !father.IsPlayerHero())      child.SetClan(mother.Clan);
else if (!mother.IsPlayerHero() && father.IsPlayerHero()) child.SetClan(father.Clan);
else                                                     child.SetClan(father.Clan);  // 默认：父族
```

👉 **B4「加入母亲家族」不是改个配置就行，必须绕过或后置修正这段逻辑。**
**好消息**：可以在 `CampaignEventDispatcher.OnGivenBirth` 的 Postfix 里把新生儿改到母族——不用碰 Coop 内部代码。

### 3.5 同步字段清单（有没有 Spouse 很关键）

两套机制，别只看第一套：

- `HeroFieldPatches`（手写 Harmony transpiler）覆盖：生日、CharacterObject、HeroState、DefaultAge、Power、HomeSettlement、LastTimeStamp、Pregnant。
- `HeroSync`（AutoSync 框架，按属性/字段声明）覆盖得更多：**`Clan`、`Father`、`Mother`、`Spouse`、`_birthDay`、`_defaultAge`**、装备、技能、特长、Gold 等约 45 项。
- 集合同步：Children、Caravan、Workshop。

👉 **`Spouse` 和 `Clan` 都是自动同步的**（此前的结论只看 `HeroFieldPatches`，漏了 `HeroSync`，特此更正）。
这意味着：服务端改 `hero.Spouse` / `hero.Clan` / `hero.SetBirthDay(...)`，客户端会自动跟上，**不需要自己写网络消息**。

👉 但规则判定仍然必须双端一致：客户端要自己判断「能不能结婚」才会显示交易选项，服务端也要判断一次才落地。

### 3.6 模块校验：双向、同版本

`ModuleValidator.Validate()`：
- 服务端有的模块，客户端必须有，且 `Version.IsSame`；
- 客户端多出来的模块会被拒：`"Server does not support module X"`。

👉 **只能双端安装同一个 mod，版本号必须一字不差。**

### 3.7 被 Coop 占用的两个模型

| 模型 | Coop 的 patch | 影响 |
|---|---|---|
| `DefaultMarriageModel.IsCoupleSuitableForMarriage` | `PlayerMarriageModelPatches`：对**玩家↔玩家**强制拒绝同性、拒绝 3 代内近亲 | 如果我们**替换模型实例**，这个 patch 会失效（它只挂在 `DefaultMarriageModel` 上）→ Coop 的玩家间防护被我们顶掉 |
| `DefaultPregnancyModel.GetDailyChanceOfPregnancyForHero` | `DefaultPregnancyModelPatches`：Prefix 重算一遍原版公式（处理 `Spouse == null` 的 NRE） | 同样的：替换模型就顶掉它 |

👉 **技术选择建议**：用 **Harmony Postfix 改写结果**，而不是替换模型实例。这样 Coop 的 patch 仍然生效（提供兜底），我们只在其结果上叠加规则。

---

## 4. 逐条可行性判定

| # | 需求 | 落点 | 动 Coop 内部？ | 风险 | 备注 |
|---|---|---|---|---|---|
| A1 | 同性结婚 | `IsCoupleSuitableForMarriage` Postfix | 否 | 🟢 | 玩家↔玩家还需顶掉 `PlayerMarriageModelPatches` |
| A2 | 多配偶 | `IsSuitableForMarriage` + `RomanceAuthority.TryValidatePair` | **是** | 🟡 | 服务端那两行硬拒必须改；还要修 `ExSpouses` 一致性 |
| A3 | 关系 ≥50 | `IsCoupleSuitableForMarriage` | 否 | 🟢 | 双端同模型 → barter 自动不出现 |
| A4 | 娶已婚对象 | 同 A2 | **是** | 🟡 | 与 A2 同一处 |
| A5 | 近亲 | `IsCoupleSuitableForMarriage` | 否 | 🟢 | `AreHeroesRelated(a,b,3)` 开关 |
| A6 | 入赘/母系 | `GetClanAfterMarriage` + barter 方向参数 | 部分 | 🟡 | **玩家↔玩家 Coop 原生支持 matrilineal**（`PlayerMarriageRules.GetClanJoinUnavailableReason(..., matrilineal)`），可复用 |
| A7 | 男女婚龄 | `MinimumMarriageAgeMale/Female` | 否 | 🟢 | |
| A8 | NPC 自主结婚 | `NpcCoupleMarriageChance` | 否 | 🟢 | Coop 已让 NPC 通婚（`RomanceNpcMarriagePatches` 只禁止 NPC 娶进玩家家族） |
| A9 | 配偶入玩家族 | `GetClanAfterMarriage` | 否 | 🟢 | Coop 的 barter 结算会走这个 |
| B1 | 三档怀孕概率 | `GetDailyChanceOfPregnancyForHero` Postfix | 否 | 🟢 | 服务端权威 |
| B2 | 生育七参数 | 同一模型 7 个 override | 否 | 🟢 | 数值改动 |
| B3 | 子女硬上限 | 新增 `PregnancyLimitHelper` 逻辑 | 否 | 🟢 | 3 个受孕入口统一校验 |
| B4 | 入母族 | `OnGivenBirth` Postfix 改 Clan | 否 | 🟢 | 已在 3.4 验证可行 |
| B5 | 快速成长 | `DailyTickHero` + `AgeModel` | 否 | 🟢 | 年龄经 `NetworkBirthDayChanged` 同步，安全 |

**统计**：🟢 11 项、🟡 3 项（A2 / A4 / A6）、🔴 0 项。

> 勘下来只有 3 项要动 Coop 内部，且都集中在「玩家自己的婚姻」这一条线上；**NPC 侧和生育侧全部是干净的**。

---

## 5. 推荐架构

```
CoopFamily/
├─ SubModule.xml              # Module Id/Version 双端必须一致
├─ bin/.../CoopFamily.dll
└─ ModuleData/
   └─ (无配置，配置统一走 CoopData\mod-config.json 的 familyRules 段)

代码分三层：
1) Rules（服务端权威）
   - MarriageRules / PregnancyRules / ChildRules：纯逻辑，无 Coop 依赖
2) Mirror（客户端只读）
   - 只读配置 + 只跑判定类 patch，让 UI/对话显示正确可用性，不写状态
3) CoopAdapter（可开关的 Coop 适配层）
   - 只有 A2/A4 需要：[HarmonyPatch(typeof(RomanceAuthority))] TryValidatePair
   - 启动时校验 Coop 版本，版本不符 → 自动关闭该层，其余功能照常
```

**关键技术选择（已按实测修正）**：

> ⚠️ 原计划用 Harmony Postfix 叠加，实测**不可行**：这台专用服务器跑在 .NET 6 上，
> `0Harmony` 不在服务端模块加载器的搜索路径（只找 `engine\bin\Win64_Shipping_Server`），
> 不打包时模块直接崩服；打包一份进去后，MonoMod 的 `DMDEmit` 后端又报
> `MissingMethodException: ILGenerator.MarkSequencePoint`，12 个补丁全部失败。
>
> 因此改为**替换 GameModel 实例**（`FamilyMarriageModel : DefaultMarriageModel`、
> `FamilyPregnancyModel : DefaultPregnancyModel`），在 `OnGameStart` 换入、
> `OnGameInitializationFinished` 再绑一次。这正是 XpMultiplier 走通的路子，也更抗 Coop 升级。
>
> 代价：Coop 挂在 `DefaultMarriageModel` 上的 `PlayerMarriageModelPatches`
> （玩家↔玩家禁同性/禁近亲）对替换后的实例不再生效——这部分规则已在模组里重新实现。
- 配置读 `CoopData\mod-config.json` 新增 `familyRules` 段（和 XpMultiplier 一模一样的套路，已有成功先例）。
- 管理器可视化：直接复用我们已打好的补丁框架，再加一张可折叠卡片「家族与婚姻」，约 20 个控件分 5 组（婚配 / NPC / 怀孕 / 上限 / 成长）。

**隔离原则**：所有 Coop 内部 patch 集中在 `CoopAdapter`，一处失败不影响 P0 功能——这是 MF 最该改而没改的地方。

---

## 6. 工作量估计（单人，含双端联调）

| 里程碑 | 内容 | 估时 |
|---|---|---|
| M0 | 骨架：Module、配置读取、双端构建、Coop 检测 | 1–2 天 |
| M1（P0） | B1–B5 + A7 + A9 + A3 + A5（全绿项） | 3–4 天 |
| M2 | A8（NPC 自主结婚）+ A1（同性） | 2 天 |
| M3 | A2/A4（多配偶，含 `ExSpouses` 一致性 + `RomanceAuthority` patch） | 3–5 天 |
| M4 | A6（入赘，barter 方向 + 复用 Coop 原生 matrilineal） | 2–3 天 |
| M5 | 管理器 UI 卡片 | 1 天 |
| — | 双端联调 / 存档回滚 / 边界测试 | 3–5 天（贯穿） |

**合计约 2.5–3 周**，M1 结束（约 5 天）就能出一个真正能玩的版本。

---

## 7. 主要风险与对策

| 风险 | 影响 | 对策 |
|---|---|---|
| Coop 升级导致内部 patch 失效 | M3/M4 功能失灵 | 只 patch 2 个方法，且版本校验失败自动降级；P0 不受影响 |
| 多配偶的数据一致性 | 旧配偶 `Spouse` 指针悬空、`ExSpouses` 错乱、存档写坏 | 照 MF 的 `CleanupExSpousesHistory` 做法，在婚姻 Postfix 里修；上线前用副本存档压测 |
| 客户端预测与服务端权威不一致 | 一边显示已婚一边没结 | 规则一律双端同装；客户端只做判定不做写入 |
| 双端模块版本不一致 | 直接进不去服务器 | 版本号由构建脚本统一注入，发布包必须成对 |
| 每日 tick 性能 | 每月 8~10 次全英雄遍历 | 复用原版 tick，只加常数级判断，不新增遍历 |
| 与现有 mod 冲突 | — | XpMultiplier 无冲突；xxFemaleHead 无冲突；不要和 MarriageFertility 同装（会双替换模型） |

---

## 8. 实施进度

### M0 + M1 已完成（2026-11-22）

已交付 `CoopFamily v1.0.0`，源码在 `CoopFamily-src\`，发布包 `CoopFamily-v1.0.0-coop.zip`。

| 需求 | 状态 |
|---|---|
| A1 同性结婚 | ✅ 开关式，默认关 |
| A3 关系 ≥50 | ✅ 只作用于玩家相关婚姻，可切到 AI |
| A5 近亲 | ✅ 开关式，默认关 |
| A7 男女婚龄 | ✅ 分设 |
| A9 配偶入族 | ✅ 不搬运别家族长 |
| A8 NPC 自主结婚 | ✅ 概率 + 年龄差，默认关（关时纯原版） |
| B1 三档怀孕概率 | ✅ 默认关（关时走原版公式） |
| B2 生育七参数 | ✅ 默认值与官方一致 |
| B3 子女硬上限 | ✅ 玩家/领主分开，含成年子女 + 在孕预留 2 名额 |
| B4 出生入母族 | ✅ 在 `OnGivenBirth` 里改 `Hero.Clan`（自动同步） |
| B5 快速成长 | ✅ 每日 +N 年龄天，封顶 |
| A2/A4 多配偶 | ⏸ 模型层已就绪（`allowMultipleSpouses`），但 Coop 的 `RomanceAuthority` 仍拒已婚，需 M3 |
| A6 入赘 | ⏸ 配置项预留 |
| M5 管理器可视化 | ✅ 「模组配置」页新增可折叠卡片「家族与婚姻」，32 项分 6 组 |

**管理器界面（M5）实测**：在「战役规则」下面、经验倍率卡片之后新增第三张可折叠卡片，
默认折叠。DOM 实测卡片内含 **12 个开关 + 19 个数字输入框**（对应 32 个配置键中的
可编辑项），卡片宽度 1067、无横向溢出，与 app 原生卡片同一套标记与配色。
保存走与 XpMultiplier 相同的路由（`dsPath` → `["familyRules", key]`），
只改这一个 JSON 段，不碰 difficulty / modOptions。

**服务端实测**（用「伦敦战役」存档，1846 英雄 / 1505 部队 / 时间 Summer 13, 1087）：
- 模组正常加载，配置读到 32 个键
- `MarriageModel: replaced in place` / `PregnancyModel: replaced in place`
- 绑定后实测 `FamilyMarriageModel` / `FamilyPregnancyModel`，
  `marryAge=18/18`、`pregDays=36`、`twins=0.03`
- 战役加载完成、服务器监听 UDP 4200、无异常；存档文件时间戳未变化

**过程中发现并绕开的问题**（都已写进代码注释）：
1. 服务端模块加载器不会去 Coop 的 bin 找依赖 → 缺 `0Harmony` 时直接崩服。
2. 自带 `0Harmony` 后，MonoMod 的 IL emit 后端在这套 .NET 6 环境报
   `ILGenerator.MarkSequencePoint` 缺失 → 12 个 Harmony 补丁全失败。
   → 改为替换 GameModel 实例，问题消失。
3. `Common.ModInformation` 在 `OnSubModuleLoad` 阶段还没进 AppDomain，
   探测不到 → 加进程名兜底（服务端宿主是 `dotnet`，客户端是 `Bannerlord`）。
4. 管理器有守护进程，杀掉 `BannerlordCoopServer.exe` 后 `dotnet` + `Watchdog`
   仍持有 DLL，重装前必须一起停。
5. **`Clan.Heroes` 不含未成年子女**：实测 1833 个在世英雄里有 248 个孩子，
   但 `clan.Heroes` 一个都没装（`childInClanList=0`）。
   第一版子女计数按 `clan.Heroes` 写，结果上限永不触发；
   改为遍历 `Hero.AllAliveHeroes` 再按 `hero.Clan` 比对后，
   实测分布恢复为 median=4 / p90=8 / max=12（上限 30，达到上限的家族 0 个）。
   这也解释了为什么「照抄 MF 的写法」会失效——MF 用的是同一个错误前提。

---

## 9. 下一步

1. **M2 收尾**：双端联机实测（客户端进服 → 求婚/结婚/生育各跑一遍）。
2. ~~**M3 多配偶**~~ → v1.1.0 已完成（见下节）。
3. **M4 入赘**：复用 Coop 玩家间婚姻已有的 `matrilineal` 参数。
4. ~~**M5 管理器卡片**~~ → v1.0.0 已完成（32 个键已接进「模组配置」页）。

---

## 10. v1.1.0：Harmony 打通 + 多配偶落地

### 10.1 Harmony 复用的真相

v1.0.0 记录的「这台服务器 Harmony 不可用」是误判。真实原因是**同时存在两份
0Harmony**：我们自己 bundle 的那份在 `OnSubModuleLoad` 时被单独 `LoadFrom` 进来，
与 Coop 随后加载的那份在 MonoMod/Cecil 状态上冲突，于是生成 detour 时爆
`ILGenerator.MarkSequencePoint` 缺失。

改法：注册 `AppDomain.AssemblyResolve`，**优先返回 AppDomain 里已加载的同名程序集**，
只有在完全没加载时才退回 Coop 模块目录。全进程只剩一份 Harmony，一切正常。

实测（服务端日志）：

```
resolve 0Harmony -> file ...\Modules\Coop\bin\Win64_Shipping_Server\0Harmony.dll
0Harmony, Version=2.4.2.0
patch OK: TaleWorlds.CampaignSystem.Hero.get_Clan
result-override test: before=42 (expect 1)        ← prefix 能替换返回值
HIT Hero.get_Clan (prefix is running!)            ← 补丁真的执行（clanCalls=170241）
late: found type ...RomanceAuthority | public=False | internal=True
late: TryValidatePair is static=True private=True params=3
patch OK: ...RomanceAuthority.TryValidatePair     ← Coop 的 internal/private 方法也能 hook
```

顺带的坑：`0Harmony 2.4.2` 是 net6.0 编译的，`netstandard2.0` 工程直接引用会
`CS1705`。工程因此改成双目标：

| 目标 | 用途 | Harmony 接入方式 |
|---|---|---|
| `net6.0` | 专用服务器 | 编译期引用 Coop 的 0Harmony + AssemblyResolve 重定向 |
| `netstandard2.0` | 客户端（.NET Framework 4.7.2） | 纯反射调 `new Harmony(id)` / `HarmonyMethod(MethodInfo)` / `Patch(...)` |

### 10.2 多配偶的实现模型

硬约束：`Hero.Spouse` 只有一个槽位，且 setter 会把旧配偶塞进 `_exSpouses`
并把反向指针清空（`Hero.cs:827-850`）。因此采用**正妻占槽位 + 其余单向指针**：

```
玩家.Spouse      = 正妻（正常双向）
其他妻子.Spouse  = 玩家（反射写 _spouse，绕开 setter，不污染 exSpouses）
```

好处：每个妻子都能直接复用原版怀孕链路（`PregnancyCampaignBehavior` 只认
`hero.Spouse`），孩子父亲快照、家族归属、新生儿通知都不需要额外处理。

四个补丁（全部服务端）：

| 目标 | 作用 |
|---|---|
| `Hero.get_Spouse` | 校验入口压栈期间，玩家英雄对外读作「未婚」 |
| `RomanceAuthority.TryValidatePair` | 放行「玩家已婚 + 对象未婚」（Coop 原本硬拒） |
| `MarriageBarterHandler.TryResolveMarriageContext` | 用压栈法让里面 `Spouse == null` 判断通过 |
| `MarriageAction.ApplyInternal` | 结婚前记住旧正妻；结婚后恢复单向指针 + 清理 exSpouses |

外加兜底：`CampaignEvents.DailyTickEvent` / `HeroKilledEvent` 各修一次
（丧偶时 setter 会把两侧指针连锁清空），保证读档、死亡后状态仍合法。

客户端（`netstandard2.0`，Harmony 走反射）只改两个对话条件
`conversation_player_eligible_for_marriage_with_*_on_condition`：
原版要求 `Hero.MainHero.Spouse == null`，不放宽的话第一次结婚后求婚选项直接消失。

### 10.3 服务端自检与实测结果

在 `CoopData` 放一个 `CoopFamily.selftest` 空文件即可触发（跑完改名 `.done`），
自检会在存档副本上真娶三个 NPC 并逐项断言。实测：

```
[polygamy] patch OK: Hero.get_Spouse / MarriageAction.ApplyInternal
                       / RomanceAuthority.TryValidatePair
                       / MarriageBarterHandler.TryResolveMarriageContext
[selftest] coop gate: TryValidatePair(married player, Sora) -> result=True reason=<null>
[polygamy] before marriage: previous primary wife = Zoana
[polygamy] restored one-way pointer: Zoana -> Pacarios
final: spouses=3 [Zoana, Sora, Adrichea] primary=Adrichea exSpouses=0
RESULT: ALL PASS（13 项断言）
```

已知取舍：玩家自己百科页的「家族」栏只显示正妻（原版单槽）；
其他妻子的页面显示「配偶：你」。要显示全部需要再补 `EncyclopediaHeroPageVM`
的 postfix（客户端 Harmony 已具备，属可选增强）。

---

## 12. v1.1.1：抢婚（可娶已婚对象）

v1.1.0 里 `allowMarryMarriedTarget` 只是个空开关（`ShouldBypassUnmarriedCheck`
要求对方未婚）。v1.1.1 把它坐实，语义上是**夺妻/私奔**——原版没有离婚动作，
所以只能靠 `Hero.Spouse` 的 setter 级联来完成解绑。

### 12.1 改动点

| 位置 | 改动 |
|---|---|
| `Polygamy.ShouldBypassUnmarriedCheck` | 对方已婚时额外放行（需开关 + 对方不是族长） |
| `FamilyMarriageModel.IsSuitableForMarriage` | 已婚 NPC 在开关打开时也算"可嫁娶"；已婚族长一律不合格 |
| `PolygamyPatches.SpouseGatePrefix` | 校验入口压栈期间，**所有**英雄的配偶都读作 null（原来只处理玩家） |
| `PolygamyPatches.BeforeMarriagePrefix` | 额外记录"被抢对象的原配" |
| `PolygamyPatches.ApplyExHusbandPenalty` | 婚后按 `exHusbandRelationPenalty`（默认 -40）扣关系，并兜底清前夫配偶指针 |

### 12.2 语义与代价

- 她被搬进玩家家族（`HandleClanChangeAfterMarriageForHero` 会退队/解散她的部队）
- 原配的 `Spouse` 被 setter 连锁清空 → 成为"前夫"；双方 `_exSpouses` 会各记一笔
  （语义正确：确实是前配偶；模块只清理"现任却被误记成前任"的错误条目）
- 她的孩子留在前夫家族（血缘父亲仍是前夫）
- 已婚**族长**不会被抢（防无主家族）

### 12.3 实测（同一份存档副本，连娶 4 人后抢婚）

```
[selftest] target=Zerosica (married to Lucon) age=55.3 clan=Osticos | relation to ex-husband=65
[selftest] coop gate: TryValidatePair(married player, married Zerosica) -> result=True reason=<null>
[polygamy] before marriage: Zerosica is married to Lucon (stealing)
[polygamy] ex-husband Lucon: relation 100 -> 60 (penalty -40)
[selftest] PASS - stolen woman is now a wife / points at player / in player clan
[selftest] PASS - ex-husband has no spouse
[selftest] PASS - penalty applied (delta -40, want -40)
[selftest] steal checks: PASS | player: spouses=4 [Zerosica, Zoana, Sora, Adrichea]
```

注意 `relation 65 -> 100` 那一段：原版婚姻流程会顺带抬高关系，
我们的 -40 是在那之后施加的，所以最终 100-40=60。

---

## 13. 调研产物

- 反编译 MarriageFertility：`_modcheck\mf-decomp\MarriageFertility.decompiled.cs`
- 反编译 Coop 关键类型：`_modcheck\coop\`（RomanceAuthority、PregnancyCampaignBehaviorInterface、MarriageBarterHandler、ModuleValidator、HeroSync 等）
- 反编译 Coop 全量：`_modcheck\coop-full\`（GameInterface 3768 个文件，含 AutoSync 模板）
- 反编译原版：`_modcheck\vanilla-cs\`（CampaignSystem）、`_modcheck\vanilla-vm\`（ViewModelCollection）
- 反编译原版对照：`_modcheck\vanilla-pregnancy.cs`、`_modcheck\vanilla-marriage-model.cs`
- 生育率模拟脚本：`_modcheck\sim-fertility.ps1`
- 模组源码：`CoopFamily-src\`（v1.1.1）
- 发布包：`CoopFamily-v1.1.1-coop.zip`

---

## 14. v1.1.2：整体 review 修掉的 bug

触发点：用户反馈「如果不是 main hero 就看不到我们 mod 的求婚」。顺着这条线把婚姻/生育
整块代码过了一遍，找到 9 个真 bug 并全部修掉（服务端存档副本实测）。

### 14.1 求婚选项消失（根因不是 main hero）

对话条件跑在**客户端**，而 `familyRules` 这一段**不随 Coop 同步**：

- `ModConfigData` 只认识 `difficulty` / `modOptions` / `voice`，其余键进
  `[JsonExtensionData] UnknownKeys`；
- `NetworkLoadModConfig` 里只装 `ModOptions`，`LoadModConfigHandler` 也只
  `LoadModConfig(ModOptions)`；
- 管理器的「模组配置」写的是**服务端**那份（`dsPath` → `["familyRules", key]`）。

所以队友机器上 `CoopData\mod-config.json` 里往往整段 `familyRules` 都不存在，
`Config` 落到内置默认 `minRelationForMarriage = 50` —— 客户端拿 50 去挡选项，
表现就是"只有主机看得到求婚"。实测本机那份是 1（日志里 `relationGate=1`）。

修法：

1. 客户端读不到自己的 `familyRules` → 用 `Config.CreatePermissiveClientDefaults()`
   （同性/近亲允许、门槛 0、多配偶开），**只放宽界面显示**，判定仍归服务端；
2. `minRelationForMarriage` 只有显式配置过才生效（`RelationGateConfigured`），
   没配 = 不挡；
3. 客户端不再自己拦关系，服务端 `ResolveContextPrefix` / `ValidateMarriagePrefix`
   用权威配置判定。

### 14.2 其余 8 个

| # | 问题 | 修法 |
|---|---|---|
| 1 | `Polygamy.RepairAll` 只修 `Hero.MainHero` + `Clan.PlayerClan`；服务端上 MainHero=Pacarios、PlayerClan=Therycos（实测），**第二个玩家永远修不到** | 按 Coop 玩家表列全部玩家英雄 + 各自家族成员逐个修 |
| 2 | `GetClanAfterMarriage` / 子女上限 / 「玩家家族」都用 `Clan.PlayerClan` 单点判断 → 玩家 B 结婚时配偶可能被搬进玩家 A 的家族 | 新增 `FamilyRules.IsPlayerClan` / `PlayerHeroes` / `LocalPlayerHero`，按"这一对里的玩家方"推家族 |
| 3 | `IsSuitableForMarriage` 要求配偶 `IsAlive`，配偶已死但指针没清时寡妇/鳏夫**永远不能再婚** | 按丧偶处理 |
| 4 | ~~女女夫妻会生孩子~~ → **复核后确认这就是原版行为**（只给"有配偶的女性"掷骰、父亲取她的配偶；男男没有女性，本就进不来），不属于 bug | 不改动（中途加过的 `allowSameSexPregnancy` 开关已撤掉） |
| 5 | 客户端补丁按本机 `allowMultipleSpouses` 决定装不装，配置缺失时第一次结婚后原版求婚选项全消失 | 恒装补丁，条件里再判断 |
| 6 | `CoopConfig` 每次调用都重新看环境变量；Coop 会改写 `BANNERLORD_USER_DIR`/`COOP_DATA_DIR`（实测加载前后指向不同目录）→ 配置、日志、自检标记漂移 | 第一次解析结果钉住，已解析路径优先 |
| 7 | 日志只有 `HH:mm:ss`，服务端与本机客户端写同一个文件，跨天/双写无法区分 | 加 `MM-dd` + `[S]/[C]` 角色标记；隐藏原因带双方名字 |
| 8 | 子女容量判定每天扫全部英雄上百万次 | 子女数按 `CampaignTime.Now`（游戏日）缓存 |

顺带：`VanillaChance` 在 `Clan == null` 时返回 `0.1f`（每天 10%，凭空生孩子）改成 0；
`Polygamy.Repair` 正妻指针指向"已改嫁他人"时不再硬抢回来。

### 14.3 实测（存档副本 `CoopFamily112Test`，端口 4201）

```
playerState: mainHero=Pacarios playerDefaultClan=Therycos(isPlayerClan=False)
             playerHeroes=2 [千早爱音(clan=嫖娼的娼 isPlayerClan=True spouses=3 primary=Mavea)
                             | 嫖姐(clan=女的也嫖 isPlayerClan=True spouses=1 primary=Zoana)]
clanChildStats: playerClans: 嫖娼的娼=11, 女的也嫖=6

# selftest = players:break （先破坏正妻指针，再让 RepairAll 修）
[selftest] broke primary pointer of 千早爱音 (wives were 3)
[selftest] broke primary pointer of 嫖姐 (wives were 1)
playerState: ... 千早爱音 primary=<none> | 嫖姐 primary=<none>
[polygamy] repair(selftest): Azina, Corein, Mavea primary=Azina primaryFixed=True
[polygamy] repair(selftest): Zoana primary=Zoana primaryFixed=True
playerState: ... 千早爱音 primary=Azina | 嫖姐 primary=Zoana
```

改之前 `RepairAll` 只会碰 Pacarios / Therycos，嫖姐那一条必然修不回来 —— 这条日志就是
新旧行为的分水岭。

### 14.4 新增诊断

`CoopData\CoopFamily.selftest` 内容写：

- `players` —— 打印玩家表 / 玩家英雄 / 玩家家族 / 多配偶状态，并跑一遍 `RepairAll`
- `players:break` —— 先把每个玩家英雄的正妻指针清掉再修，用来验证修复覆盖面

日志格式：`MM-dd HH:mm:ss [S|C][LEVEL] 正文`。
