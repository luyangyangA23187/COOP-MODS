# CoopDialogue — 共享对话库（源码级）

给 Coop 模组用的「声明式对话」小库。**不是独立模块**：源码直接编进各 mod 的 DLL，
玩家侧零额外文件、零模块校验、零加载顺序问题。

## 为什么是源码而不是 DLL / 模块

Coop 的加入校验要求服务端和客户端模块 ID + 版本完全一致（`ModuleValidator`），
多一个模块就多一份版本绑定。把库编进模组自己的 DLL，就没有这个成本；
代价是修库要重编所有使用它的 mod —— 对自用模组完全可接受。

## 接入一个 mod

1. 在 `SubModule.OnSubModuleLoad` 里注册定义（静态，一次）：

```csharp
Dialogue.Configure("coop_family");
Dialogue.MeProvider = FamilyRules.LocalPlayerHero;   // 必须设置
Dialogue.Info = Log.Info;
Dialogue.Warn = Log.Warn;
Dialogue.Error = Log.Error;

Dialogue.Define("propose")
    .Anchors("hero_main_options", "lord_talk_speak_diplomacy_2")
    .Targets(DialogueTarget.Lord)
    .BlockedBy(ctx => CanPropose(ctx) ? null : "他还不想谈这个。")  // 置灰 + 悬停提示
    .PlayerSays("{=!}我想与你结为夫妻。")
    .Priority(200)
    .Reply("{=!}既然如此……我愿意。")
    .OnReply(ctx => StartBarter(ctx))
    .Outcome("{=!}愿上天保佑我们。", () => BarterSucceeded(), 200)
    .Outcome("{=!}看来今天不是时候。", () => BarterFailed(), 199)
    .Register();
```

2. 在 `OnGameStart` 里挂一次：

```csharp
Dialogue.Install(starter);
```

3. `.csproj` 加一行（相对路径按 mod 目录算）：

```xml
<ItemGroup>
  <Compile Include="..\..\libs\CoopDialogue\**\*.cs" LinkBase="CoopDialogue" />
</ItemGroup>
```

> 全仓统一成 netstandard2.0 单目标、双端同一份 DLL 之后，这条不再需要 `Condition`。
> 本库只在有对话界面的客户端有实际作用；服务器上没人调 `Install` 就不会注册任何行为。

## 定义语义

| 成员 | 含义 |
|---|---|
| `Anchors(...)` | 挂到哪些对话状态（`hero_main_options` 等），可多个 |
| `Targets(predicate)` | 目标筛选（`DialogueTarget.Lord/Wanderer/Notable/PlayerCompanion/Custom`） |
| `Visible(...)` / `When(...)` | **显示条件**：不满足时选项根本不出现 |
| `Block(...)` / `BlockedBy(...)` | **可点条件**：返回一句话 = 置灰 + 鼠标悬停提示这句话；返回 null = 可点 |
| `PlayerSays(...)` | 玩家台词（自动加统一标记 `◆ `，插在 `{=!}` 之后） |
| `Priority(...)` | 同锚点排序，默认 200（原版选项一般 100） |
| `Reply(...)` | 领主回应；省略 = 点击后直接执行效果并结束 |
| `OnReply(...)` | 效果：玩家点击（有回应时是领主回应那句）时执行 |
| `Outcome(text, when, priority)` | 结局台词，按 `when` 决定出现；`priority` 大的排前面 |

### 两种「不满足」必须分清（踩过的 UX 坑）

| 你想表达 | 用哪个 | 玩家看到 |
|---|---|---|
| 这个选项**不该出现在这里**（不是该对话的人、条件根本不成立） | `Visible(...)` / `When(...)` | 选项消失，无提示 |
| 选项**该出现但暂时不能点**（钱不够、关系不够、正在打仗） | `BlockedBy(...)`，返回一句原因 | 置灰，鼠标悬停显示原因 |

`BlockedBy` 走的是原版现成通道，不需要自绘控件：

- 库在 `starter.AddPlayerLine(..., clickableConditionDelegate)` 的第 8 个参数挂可点条件；
- 原版把它落到 `ConversationSentence.IsClickable` / `HintText`，
  再到 `ConversationItemVM.IsEnabled` / `OptionHint`；
- 原版 prefab `ConversationItem.xml` 本来就有给禁用项用的 `HintWidget`，所以悬停提示天然可用。

**`AddPlayerLine` 必须传可点条件**：本库对所有对话行都传 `MakeClickable(definition)`，
而且它**永不返回 null** —— 没写 `Block` 时返回一个恒 `true` 的委托（传 null 等于没传条件，
「每行都有可点条件」这条约定就落空了；`out explanation` 里必须清空，否则上一行的悬停文案会串过来）。

## 当前限制（v1）

- **效果只在本地执行**。改世界状态（关系、物品、金钱……）要等服务端权威通道；
  目前能安全做的是：弹提示、开 barter、改本地 UI 状态，以及「服务端本来就会自己跑」的逻辑。
- **只支持 NPC 对话**：玩家对玩家的交互走 Coop 自己的 `PlayerPartyInteraction`，不是 `ConversationManager`。
- 有 `Outcome` 时，至少要有一个条件恒真（通常是成功/失败互补），否则对话会停在空状态。
- 对话行 id / token 都带 `Configure` 的前缀+id，新 mod 用不同前缀即可共存。
- 一个模组只能有一个对话宿主；宿主负责统一标记与 `MeProvider`（当前是 `LivingCharacters` 的
  `Dialogue\DialogueEntry.cs`，`Configure("lc")` + `◆ `）。

## 排查

- `Dialogue.Describe()` 打印所有定义；`LivingCharacters.selftest` 里写 `dialogs` 可直接看。
- 启动日志里应出现 `[dialog] registered ...`（模块加载）和
  `[dialog] installed ...` / `[dialog] session registration done ...`（进战役后）。
- 条件不满足时不会报错，只会隐藏选项；条件里的日志由各 mod 自己打
  （`LivingCharacters` 的求婚会打印「求婚选项不显示：原因 | me=... -> npc=...」）。
- 选项出现了但点不动 → 看 `BlockedBy` 返回的文案是不是空字符串（空字符串 = 可点，但悬停无提示）。
