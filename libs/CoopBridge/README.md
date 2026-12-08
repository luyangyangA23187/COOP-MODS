# CoopBridge —— 模组与 Coop / 骑砍2 之间唯一的中间层

> 源码级共享库：**不产出独立程序集**，被各模组 `<Compile Include>` 编进自己的 DLL。
> 施工规范见 `..\..\docs\design\中间层规范.md`。

## 为什么存在

历史上每个模组各复制一份 `Log.cs` / `CoopEnv.cs` / `Config.cs` / `HarmonyBridge.cs`（同名文件 5~6 份、
内容全都不一样），结果是 Coop 一升级要改五处、同一件事有五种行为、bug 藏在复制品里。

这一层只回答三个问题：

1. **我现在在哪一端？** → `Env`
2. **怎么安全地和 Coop / 游戏内部打交道？** → `CoopReflect` / `CoopNet` / `Msg` / `HarmonyHost` / `PlayerProbe`
3. **日志、路径、配置、会话生命周期怎么统一？** → `Log` / `Paths` / `Cfg` / `Session`
4. **跨端同步怎么写？** → `Sync\SyncKernel`（命令 / 文档 / 归属 / epoch / rev / 回执）

Coop 或游戏更新时，**只改这里**，模组代码不动。

## 文件与职责

| 文件 | 职责 |
|---|---|
| `Env.cs` | 单/双端判定与时序（`Side` / `IsServer` / `IsClient` / `Mark` / `Refresh` / `IsCoopLoaded`） |
| `Log.cs` | 统一日志：`[S]/[C]` 角色标记、4MB 轮转、`Once` 降噪、目录不存在自动建 |
| `Paths.cs` | `ModuleDir` / `ModuleRoot` / `DataRoot`(CoopData，可 `COOPDATA_DIR` 覆盖) / `ConfigFile` / `LogFile`(可 `<PREFIX>_LOG_DIR` 覆盖) |
| `CoopReflect.cs` | 带缓存的反射入口（命中永久缓存、未命中 5 秒 TTL、`Invalidate()` 清空）；`CreateTransientEquipmentScope()` 隔离临时战场装备 |
| `CoopMissionAccess.cs` | 只读访问 Coop 战场实例与 Agent GUID 注册表：`InstanceId` / `TryGetAgentId` / `TryGetAgent` |
| `HarmonyHost.cs` | 反射 Coop 已加载的 0Harmony（**绝不自带**），统一记录补丁成败 |
| `CoopNet.cs` | 从 `GameInterface.ContainerProvider` 解析服务、广播 `IMessage` |
| `Msg.cs` | 订阅 / 广播 / 单播 + 强引用保活 + `Reset()` 退订 |
| `PlayerProbe.cs` | 玩家身份三态判定（`Player` / `NotPlayer` / `Unknown`），含 `Clan.PlayerClan` NRE 兜底 |
| `Cfg.cs` | 读 `CoopData\mod-config.json` 的一个段（JSONC 容错、按 mtime 缓存、带上下界） |
| `Session.cs` | 新开局 / 会话结束 / 重连的统一钩子 |
| `Sync\SyncKernel.cs` | 同步内核：订阅唯一的 `CoopSync.SyncEnvelope`、游戏线程队列、epoch / requestId 去重 / rev / 归属解析 / 超时 / `[sync]` 日志 |
| `Sync\SyncValues.cs` | `SyncWriter` / `SyncReader`：业务 payload 的编码（不用数组，一律字符串分隔，带损坏检测） |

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

## 同步层（`Sync\`）

跨端**只允许**有一种消息：`CoopSync.SyncEnvelope`（编在 `libs\CoopSync`，六个模组双端共装同一份
`CoopSync.dll`）。别再新增 `IMessage` 实现——Coop 的 `SerializableTypeMapper` 按类型全名登记 id，
类型越多越容易在「收到消息时还没注册」上翻车。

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

规矩：客户端**零乐观写**；服务端只在游戏线程应用；命令幂等（同 `RequestId` 10 分钟内只执行一次）；
文档 `Rev` 只增、只应用更新的；拒绝要给玩家看得懂的一句话。
细节与迁移状态见 `..\..\docs\design\同步层重设计.md`。

## 三条最容易踩的规矩

1. **订阅必须经 `Msg.Subscribe`**。Coop 的 `MessageBroker` 用弱引用存订阅者，静态方法组订阅等价于没订阅
   （`Delegate.Target == null` → 立刻被当死订阅删掉），症状是发送端一切正常、接收端一行日志都没有。
2. **`SendAll` 在 0 个对端时静默丢弃**，不抛异常也不返回错误。别把“没抛异常”当“发出去了”。
3. **`INetwork` 不能缓存**。Coop 每个会话重建容器（退出时 `ContainerProvider.Clear()`），重连后旧对象已经 `Stop()`。
   失败就 `CoopNet.Invalidate()` 再解析。

## 更新 Coop / 游戏版本时的检查顺序

1. `Env`：启动参数、进程名、`Common.ModInformation.IsServer` 还在不在；
2. `CoopNet`：`GameInterface.ContainerProvider.TryResolve<T>` 与 `INetwork.SendAll/Send` 形状；
3. `Msg`：`Common.Messaging.MessageBroker.Instance` / `Subscribe<T>` / `MessagePayload<T>.Who/What`；
4. `PlayerProbe`：`HeroExtensions.IsPlayerHero` / `ClanExtensions.IsPlayerClan` 的命名空间与方法名；
5. `HarmonyHost`：Coop 模块目录里 0Harmony 的 DLL 名；
6. 跑一遍 `tools\selftest-*.ps1`。

以上任何一项解析失败都**不会抛到游戏**：返回 `null`/`false` 并写一条 `Log.Error`，模组退回安全行为。
