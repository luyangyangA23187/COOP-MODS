# 更鲜活的角色 — Coop MVP / PM 移植方案 v0.1

> **归档（2026-11-30）**：v1 的施工方案，已被实际实现覆盖（实际范围比这份大得多）。现行实现见 [../design/更鲜活的角色.md](../design/更鲜活的角色.md)。

> 目标：**2~3 周**内验证「性格 + 记忆 → 大地图 AI」在 Coop 服务端跑通。
> 客户端零功能（只保证模块能加载、能进服），对话 / UI / 血仇全部留接口，v2 再做。
> 参考：PersonalityMatters v7.7.1（**按行为重写，不复制反编译代码**）；Coop v0.1.7。

---

## 0. 一句话

不做"更鲜活的角色"全量，先做 **PM 的核心模型搬到 Coop 服务端**：
10 维性格、成对记忆、一个目标评分补丁。
玩家通过 AI 行为变化感知；暂时不做对话。

---

## 1. 为什么不直接加载 PM

| PM 的做法 | 在 Coop 上的问题 |
|---|---|
| 单机 mod，到处 `Hero.MainHero` | 专用服务器没有 MainHero，直接崩/无效 |
| MCM 配置 + Gauntlet 面板 | 服务端没有 UI 程序集 |
| 40+ CampaignBehavior、MissionBehavior | 大多数在服务端无意义或与 Coop 冲突 |
| 性格/记忆是本地内存状态 | Coop 必须服务端权威、可存档 |
| 只有 DLL，没有源码 | 不能直接引用/复制；只能按行为重写 |

结论：**移植模型，不搬运 DLL**。

---

## 2. MVP 范围

| 模块 | 做 | 不做 |
|---|---|---|
| 性格 | 10 维向量；稳定种子；8 个标签；6 个组合人格（只计算/日志） | 24 标签、漂移、玩家性格、自定义特质同步 |
| 记忆 | 6 类事件；观察者-对象-类型；45 天半衰期；上限 10k | 见证人、传播、多主体、家族血仇、私仇 |
| AI | 1 个目标评分补丁（±15%） | 关系/婚姻/俘虏/投票/军团 |
| 显示 | 服务端日志 + 控制台命令 | 客户端 UI、百科 tooltip、对话 |
| 客户端 | 空 SubModule（保证模块匹配、能进服） | 镜像、对话、UI |
| 配置 | 7 个键 | MCM、管理器 tab |
| 测试 | selftest + 30 天 A/B + 2 客户端进服 | 内容 QA、真人玩法验证 |

> 一句话：**服务端能跑、AI 有变化、客户端不崩**，就算 MVP 通过。

---

## 3. 工程结构

```
coop-mods/mods/LivingCharacters/
├─ LivingCharacters.csproj          # netstandard2.0 + net6.0
├─ SubModule.cs
├─ build.ps1 / install.ps1
├─ ModuleTemplate/SubModule.xml
├─ Core/
│  ├─ Config.cs
│  ├─ Log.cs
│  ├─ CoopEnv.cs                    # 先复制 CoopFamily 版
│  ├─ CoopPlayerBridge.cs
│  ├─ Interfaces.cs                 # 扩展入口
│  ├─ Personality/
│  │  ├─ PersonalityVector.cs
│  │  ├─ PersonalityCalculator.cs
│  │  └─ PersonalityTags.cs
│  └─ Memory/
│     ├─ MemoryEvent.cs
│     ├─ MemoryRecord.cs
│     ├─ Impression.cs
│     ├─ MemoryStore.cs
│     └─ MemorySave.cs
├─ Server/
│  ├─ LivingCharactersBehavior.cs   # SyncData + 事件订阅
│  ├─ ServerBootstrap.cs            # 运行时补丁
│  ├─ EventCollector.cs
│  ├─ TargetScorePatch.cs
│  └─ SelfTest.cs
├─ Client/
│  └─ ClientStub.cs                 # 空实现
└─ stage/LivingCharacters/          # 构建产物
```

双端构建与 CoopFamily 一致：`netstandard2.0` 客户端、`net6.0` 服务端；
服务端引用 Coop 的 `0Harmony`（`HarmonyBridge` 反射复用），客户端不装补丁。

---

## 4. 扩展入口（给以后留的口子）

```csharp
namespace LivingCharacters.Core
{
    // 1) 性格：以后对话/UI 都从这里取
    public interface IPersonalityProvider
    {
        PersonalityVector Get(Hero hero);
        IReadOnlyList<string> GetTags(Hero hero);
        string GetCombinedPersonality(Hero hero);   // 如"铁血屠夫"
    }

    // 2) 记忆：以后对话/血仇都从这里查
    public interface IMemoryStore
    {
        void Record(MemoryEvent e);
        Impression Get(Hero observer, Hero subject); // MVP 只返回 Affinity
        IReadOnlyList<MemoryRecord> GetTop(Hero observer, Hero subject, int max);
    }

    // 3) 事件翻译：新事件类型 = 加一个 translator，不改核心
    public interface IEventTranslator
    {
        string Kind { get; }                        // "marriage" / "kin_executed" ...
        bool TryTranslate(object gameEvent, out MemoryEvent e);
    }

    // 4) AI 影响：以后加关系/俘虏/婚姻，不改补丁入口
    public interface IAiInfluence
    {
        float ModifyTargetScore(Hero leader, Clan targetClan, float score);
    }

    // 5) 对话/显示占位：v2 再实现
    public interface IDialogueProvider { /* 空 */ }
    public interface IDisplayProvider  { /* 空 */ }
}
```

MVP 只实现 `IPersonalityProvider`、`IMemoryStore`、`IEventTranslator`、`IAiInfluence` 的最小版本；
`IDialogueProvider` / `IDisplayProvider` 只留空接口，不写实现。

注册方式（`ServerBootstrap`）：

```csharp
EventBus.Register(new MarriageTranslator());
EventBus.Register(new ExecutionTranslator());
EventBus.Register(new BattleTranslator());
EventBus.Register(new PrisonerReleasedTranslator());
EventBus.Register(new RaidTranslator());
EventBus.Register(new FiefGrantedTranslator());

AiInfluences.Add(new MemoryTargetScoreInfluence());
```

以后加"抢婚/子女出生/血仇"只需要新 translator + 新 influence，不改 `LivingCharactersBehavior`。

---

## 5. 最小数据模型

```csharp
struct PersonalityVector
{
    public float Aggression, Defensiveness, Raiding, Diplomacy, Economy, Social;
    public float Combat, RiskTaking, Loyalty, Mercy;
}

sealed class MemoryEvent
{
    public string Id;          // 去重
    public string Kind;        // marriage / kin_executed / battle / released / raid / fief
    public string ActorId;
    public string SubjectId;
    public float Valence;      // -1..1
    public float Salience;     // 0..1
    public double Day;
    public string Summary;     // 短句，≤80 字
}

sealed class MemoryRecord
{
    public string ObserverId, SubjectId, Kind;
    public float Strength;
    public int Count;
    public double LastDay;
    public string LastSummary;
}

struct Impression
{
    public float Affinity;     // -1..1；MVP 只用这个
}
```

- 键：`Hero.StringId`；空/临时英雄跳过。
- 上限：每人 256、每对 48、全局 10,000；超出淘汰 `|strength|` 最低。
- 衰减：`0.5^(days/45)`；低于 0.02 删除。
- 合并：同 observer-subject-kind 7 天内 `Count++`，不新增。

---

## 6. 六个事件（MVP）

| kind | 触发 | 观察者 | 效价 | 备注 |
|---|---|---|---|---|
| `marriage` | `MarriageAction.Apply` postfix | 双方 + 双方家族长 | +0.3 | 只记一次/对 |
| `kin_executed` | `HeroKilledEvent` detail=Executed | 死者亲属 + 家族长 | −0.9 | 只记亲属，不记全族 |
| `battle` | `MapEventEnded` | 双方领主 | 胜 +0.1 / 负 −0.2 | 只记 leader，不记士兵 |
| `released` | `HeroPrisonerReleased` | 被释放者 | +0.5 | 只记直接当事人 |
| `raid` | `MapEventEnded` 的 raid 分支 | 村庄 owner | −0.5 | 不记村民 |
| `fief` | `OnSettlementOwnerChangedEvent` | 新 owner + 旧 owner | ±0.4 | 只记城镇/城堡 |

约束：

- 只在服务端记录；客户端不参与；
- 观察者只到"当事人 + 家族长"，不做见证人/传播（MVP 省性能、省复杂度）；
- 事件 id 去重；`MapEventEnded` 与 `HeroKilledEvent` 不重复记同一场战斗的死亡；
- 所有 translator 包 try/catch，单条失败不影响游戏。

---

## 7. AI 影响（MVP 只做一处）

> **实现现状（2026-11-26，以代码为准）**：已经不止一处了。性格 → 决策的系数集中在
> `mods\LivingCharacters\PersonalityModifiers.cs`（双端共用），服务端挂点见
> `Server\PersonalityHooks.cs`：宣战 / 议和 / 投靠王国 / 人际好感 四个域 + 原有的
> `GetTargetScoreForFaction`。每处都是「后置 × 系数」，收口在 `1 ± ai_max_delta`（默认 0.15），
> 不再用下面这段「加法 + 固定 0.85/1.15」。记忆仍然只影响目标评分这一处（`ai_weight`）。
> 下面保留当年的设计草稿。

补丁：`TargetScoreCalculatingModel.GetTargetScoreForFaction` 后置。

```csharp
float mod = 1f;
mod += 0.10f * imp.Grievance;   // MVP 没有 Grievance，用 -Affinity 代替
mod -= 0.08f * imp.Affinity;
mod = Clamp(mod, 0.85f, 1.15f);
__result *= mod;
```

- 只在服务端；只对"目标聚落 owner 家族"有记忆时生效；
- 同一决策最多叠加 2 个因素；
- 每次打一行日志：`[ai] leader -> settlement x1.08`；
- 目标：30 天 A/B 能看出目标分布/开战/劫掠的差异；看不出就调权重或放弃。

**MVP 不做**：

- `ChangeRelationAction` 修正（覆盖不全，收益不明）；
- 婚姻态度（跨 CoopFamily，成本高）；
- 俘虏/投票/军团；
- 血仇/私仇。

---

## 8. 配置（7 个键）

`CoopData/mod-config.json` 的 `livingCharacters`：

| 键 | 默认 | 说明 |
|---|---|---|
| `enable` | true | 总开关 |
| `personality_enable` | true | 性格计算 |
| `memory_enable` | true | 记忆记录 |
| `ai_enable` | true | 目标评分补丁 |
| `ai_weight` | 0.10 | 修正强度 |
| `max_records` | 10000 | 全局上限 |
| `debug_log` | false | 详细日志 |

客户端读不到时用默认值（只影响日志/显示，不影响服务端）。

---

## 9. 验证

| 项 | 做法 | 通过标准 |
|---|---|---|
| 编译/加载 | 双端构建、进服 | 服务器日志 `LivingCharacters` 加载；客户端不报错 |
| 补丁 | `selftest` | `target patched: True` |
| 记忆 | selftest 写入/读档 | 记录数、affinity 正确 |
| AI | 测试服 30 天，A/B | 目标分布/开战/劫掠有可测差异 |
| 多人 | 2 客户端进服 10 分钟 | 无 desync、无崩溃、无 `MainHero` 空引用 |
| 性能 | 100 队 × 30 天 | 每小时额外 ≤ 2ms，每日 ≤ 20ms |

测试服命令沿用 `tools/testserver`；日志 `CoopData/LivingCharacters.log`（带 `[S]`/`[C]`）。

---

## 10. 任务拆分（约 15 个工作日）

| 阶段 | 内容 | 估时 |
|---|---|---|
| M0 | 工程骨架、双端构建、SubModule、空客户端 | 2 天 |
| M1 | 性格向量 + 8 标签 + 6 组合 + 缓存 + 单测 | 3 天 |
| M2 | 记忆 Store + 6 事件 + 存档 + selftest | 4 天 |
| M3 | 目标评分补丁 + 日志 + 开关 | 3 天 |
| M4 | 测试服 30 天 A/B + 2 客户端 + 调权 | 3 天 |

---

## 11. MVP 明确不做

- 对话（全部）；
- 客户端 UI / tooltip / 百科；
- 血仇、私仇、Vendetta；
- 婚姻态度、关系修正、俘虏、投票；
- 见证人、传闻、多主体事件；
- Mission 内任何行为；
- 玩家性格、性格漂移；
- MCM/管理器配置页；
- 文本目录/本地化。

这些都在旧的需求/详细设计里，作为 **v2 backlog**，不是 v1。

---

## 12. 以后怎么加（不改核心）

| 想加的功能 | 加什么 |
|---|---|
| 抢婚/子女出生/私奔 | 新增 `IEventTranslator` |
| 关系修正 | 新增 `IAiInfluence` + 一个补丁入口 |
| 婚姻态度 | `IMemoryStore` + CoopFamily 查询桥 |
| 对话回忆 | `IDialogueProvider` 读 `IMemoryStore` |
| 血仇/私仇 | 新状态机 + 新 translator + 新 influence |
| 客户端 tooltip | `IDisplayProvider`（先做技术预研） |

---

## 13. 待确认

| # | 问题 | 默认 |
|---|---|---|
| P1 | 8 个标签选哪 8 个？ | 家族至上、仁慈、冷酷、好战、谨慎、记仇、慷慨、野心 |
| P2 | 6 个事件够不够？ | 够 MVP；不够再加 translator |
| P3 | AI 权重 0.10 是否可感？ | 先跑 30 天 A/B，不行调到 0.15 |
| P4 | 要不要一个最便宜的客户端可见反馈？ | 暂不做；只靠 AI 行为变化 |
| P5 | 模块名？ | `LivingCharacters`（中文"更鲜活的角色"） |
