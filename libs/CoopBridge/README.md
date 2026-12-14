# CoopBridge —— 模组与 Coop / 骑砍2 之间唯一的中间层

源码级共享库：不产出独立程序集，被各模组 `<Compile Include>` 编进自己的 DLL。施工规范见 `..\..\docs\design\中间层规范.md`。

这一层只回答四个问题：

1. 我现在在哪一端？→ `Env`
2. 怎么安全地和 Coop / 游戏内部打交道？→ `CoopReflect` / `CoopNet` / `Msg` / `HarmonyHost` / `PlayerProbe`
3. 日志、路径、配置、会话生命周期怎么统一？→ `Log` / `Paths` / `Cfg` / `Session`
4. 跨端同步怎么写？→ `Sync\SyncKernel`（命令 / 文档 / 归属 / epoch / rev / 回执）

Coop 或游戏更新时只改这里，模组代码不动。

## 文件与职责

| 文件 | 职责 |
|---|---|
| `Env.cs` | 单/双端判定与时序（`Side` / `IsServer` / `IsClient` / `Mark` / `Refresh` / `IsCoopLoaded`） |
| `Log.cs` | 统一日志：`[S]/[C]` 角色标记、4MB 轮转、`Once` 降噪、目录不存在自动建；等级默认 `Error`，本机用 `CoopData\mod_log_level.txt`（`off`/`error`/`warn`/`info`/`debug`）或环境变量 `COOP_MOD_LOG` 打开 |
| `Paths.cs` | `ModuleDir` / `ModuleRoot` / `DataRoot`（CoopData，可 `COOPDATA_DIR` 覆盖）/ `ConfigFile` / `LogFile`（可 `<PREFIX>_LOG_DIR` 覆盖） |
| `CoopReflect.cs` | 带缓存的反射入口（命中永久缓存、未命中 5 秒 TTL、`Invalidate()` 清空）；`CreateTransientEquipmentScope()` 隔离临时战场装备 |
| `CoopMissionAccess.cs` | 只读访问 Coop 战场实例与 Agent GUID 注册表：`InstanceId` / `TryGetAgentId` / `TryGetAgent` |
| `HarmonyHost.cs` | 反射 Coop 已加载的 0Harmony（绝不自带），统一记录补丁成败 |
| `TranspilerAdapter.cs` | 影子 `CodeInstruction` ↔ 真 `CodeInstruction` 的 Transpiler 适配器（运行时反射 `AssemblyBuilder` 生成，编译期不碰 0Harmony / `System.Reflection.Emit`） |
| `CoopNet.cs` | 从 `GameInterface.ContainerProvider` 解析服务、广播 `IMessage` |
| `Msg.cs` | 订阅 / 广播 / 单播 + 强引用保活 + `Reset()` 退订 |
| `PlayerProbe.cs` | 玩家身份三态判定（`Player` / `NotPlayer` / `Unknown`），含 `Clan.PlayerClan` NRE 兜底 |
| `Cfg.cs` | 读 `CoopData\mod-config.json` 的一个段（JSONC 容错、按 mtime 缓存、带上下界） |
| `Session.cs` | 新开局 / 会话结束 / 重连的统一钩子 |
| `CrashGuard.cs` | 崩溃守卫：捕获未处理异常、后台任务异常与本模组首次异常并落盘 |
| `HeroLookup.cs` | 英雄按 StringId 查找（兼容战役未就绪与未注册对象） |
| `Notify.cs` | 客户端屏幕提示（主菜单阶段安全忽略异常） |
| `Sync\SyncKernel.cs` | 同步内核：订阅唯一的 `CoopSync.SyncEnvelope`、游戏线程队列、epoch / requestId 去重 / rev / 归属解析 / 超时 / `[sync]` 日志 |
| `Sync\SyncValues.cs` | `SyncWriter` / `SyncReader`：业务 payload 的长度前缀编码，带损坏检测 |

## 最小接入

```xml
<ItemGroup>
  <Compile Include="..\..\libs\CoopBridge\**\*.cs" LinkBase="CoopBridge" />
</ItemGroup>
```

```csharp
protected override void OnSubModuleLoad()
{
    Log.Init("MyMod", Paths.LogFile("my_mod.log", "MYMOD"), false);
    Env.Refresh();
    Session.OnReset("MyMod", () => { /* 清掉自己缓存的 Coop 对象 */ });
}
```

## 日志开关

分发包默认 `Error`（不刷 INFO/DEBUG）。本机排查用 `CoopData\mod_log_level.txt` 写一行 `info` 或 `debug` 即可；
环境变量 `COOP_MOD_LOG` 优先于文件，取值 `off`/`error`/`warn`/`info`/`debug`。等级在 `Log.Init` 时读一次，
`SetDebug(true)`（各模组 `Config.DebugLog`）等价于 `debug`。

高频路径（每帧 / 每英雄）只写 `Debug`，或先判 `Log.InfoEnabled`；一次性提示用 `Log.Once`，别在循环里打 INFO。

## 同步层（`Sync\`）

新跨端功能只允许使用 `CoopSync.SyncEnvelope`（编在 `libs\CoopSync`，六个模组双端共装同一份 `CoopSync.dll`）；`LivingCharacters` 的旧 IPC 已于 2026-12 迁入本内核（`SendEx` + `SyncReplyHandlerEx` 回执带负载），现无例外。别再新增 `IMessage` 实现——Coop 的 `SerializableTypeMapper` 按类型全名登记 id，类型越多越容易在「收到消息时还没注册」上翻车。

```csharp
// 服务端：一条命令
SyncKernel.On("equip.set", req =>
{
    var who = SyncKernel.ResolveHeroId(req.Peer);   // 归属一律服务端解析
    if (who != req.Target) { req.Reply(false, "这不是你队伍里的英雄。"); return; }
    var spec = req.Body.Str();                       // 业务自己的编码
    req.Reply(true, null, w => w.Add(result));
});

// 客户端：发命令 + 回执（零乐观写）
SyncKernel.Send("equip.set", heroId, w => w.Add(spec), (ok, reason) => Notify(ok, reason));

// 服务端：一份文档（整份状态 + rev）
SyncKernel.Publish("spouse", w => { w.Add(count); ... });

// 客户端：应用文档；界面打开时先 Hold，关闭再 Release
SyncKernel.Hold("spouse");
SyncKernel.OnDoc("spouse", doc => ApplyGraph(doc.Body));
```

规矩：客户端零乐观写；服务端只在游戏线程应用；命令幂等（同 `RequestId` 10 分钟内只执行一次）；文档 `Rev` 只增，handler 返回 `Applied / Deferred / Rejected`，只有已终结版本进入 resync known；Deferred 由内核保留最新文档并限频重试。拒绝要给玩家看得懂的一句话。细节与迁移状态见 `..\..\docs\design\同步层重设计.md`。

## Transpiler 补丁与影子指令类型

`Patch` 的 Transpiler 只能吃模组自己的「影子」`CodeInstruction`（另一个程序集里同样叫 `HarmonyLib.CodeInstruction`），因为主 DLL 不引用 0Harmony：

```csharp
HarmonyHost.Create("MyMod").Patch(
    target,
    transpiler: typeof(MyTranspiler).GetMethod("Transpile"),
    transpilerInstructionType: typeof(MyShadowCodeInstruction));

static IEnumerable<HarmonyLib.CodeInstruction> Transpile(IEnumerable<HarmonyLib.CodeInstruction> instructions) { ... }
```

影子类型契约：`public OpCode opcode; public object operand;` 两个 public 字段，加 `(OpCode, object)` 构造器；`Calls(...)` 之类的扩展方法模组自己写。适配器按 (transpiler, 影子类型) 缓存，生成的方法签名固定为 `IEnumerable<真CI>(IEnumerable<真CI>)`。

- 影子对象与真指令一一对应：Transpiler 就地改 `opcode`/`operand` 会写回原来那条真指令，`labels`/`blocks` 保留；只有它新建的指令才真的新建，没有 `labels`/`blocks`。
- 影子类型没有 `labels`/`blocks`。需要按 label 处理的 Transpiler 不支持。
- 运行期任何反射失败只写 `Log.Error` 并返回原指令列表（补丁算装上，但改写不生效），异常不会抛到 Harmony 外。`transpiler` 非空而 `transpilerInstructionType` 为空直接返回 `false`。

## 三条最容易踩的规矩

1. 订阅必须经 `Msg.Subscribe`。Coop 的 `MessageBroker` 用弱引用存订阅者，静态方法组订阅等价于没订阅（`Delegate.Target == null` → 立刻被当死订阅删掉），症状是发送端一切正常、接收端一行日志都没有。
2. `SendAll` 在 0 个对端时静默丢弃，不抛异常也不返回错误。别把「没抛异常」当「发出去了」。
3. `INetwork` 不能缓存。Coop 每个会话重建容器（退出时 `ContainerProvider.Clear()`），重连后旧对象已经 `Stop()`。失败就 `CoopNet.Invalidate()` 再解析。

## 更新 Coop / 游戏版本时的检查顺序

1. `Env`：启动参数、进程名、`Common.ModInformation.IsServer` 还在不在；
2. `CoopNet`：`GameInterface.ContainerProvider.TryResolve<T>` 与 `INetwork.SendAll/Send` 形状；
3. `Msg`：`Common.Messaging.MessageBroker.Instance` / `Subscribe<T>` / `MessagePayload<T>.Who/What`；
4. `PlayerProbe`：`HeroExtensions.IsPlayerHero` / `ClanExtensions.IsPlayerClan` 的命名空间与方法名；
5. `HarmonyHost`：Coop 模块目录里 0Harmony 的 DLL 名；
6. 跑一遍 `tools\selftest-*.ps1`。

以上任何一项解析失败都不会抛到游戏：返回 `null`/`false` 并写一条 `Log.Error`，模组退回安全行为。
