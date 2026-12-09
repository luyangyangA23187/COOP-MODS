# CoopSync —— 全仓主同步消息

`CoopSync.dll` 里只有一个类型：`CoopSync.SyncEnvelope`（`[ProtoContract]`，实现 Coop 的 `Common.Messaging.IMessage`）。新跨端功能统一走它，不再新增按模组拆的卫星程序集。`LivingCharacters` 的旧 IPC 卫星已于 2026-12 删除并迁入 `SyncKernel`，见 `docs\design\同步层重设计.md` §4/§6。

## 为什么单独编一个 DLL

主 DLL 一旦编译期引用 `Common.dll`，模块加载期的类型扫描会因 Coop 尚未注册程序集解析器而整模块加载失败（`Could not load file or assembly 'Common'`）。所以把「必须引用 Common + protobuf-net」的这一个类型单独编成 `CoopSync.dll`，由 `SyncKernel.Init` 在运行时（Common 已加载之后）`Assembly.LoadFrom`。主 DLL 只经反射读写它，编译期零依赖（`selftest-sync.ps1` 会静态校验）。

## 为什么全仓只能用一份

Coop 的 `SerializableTypeMapper` 按类型全名登记 id，并在收到未知 id 时只重扫一次已加载程序集。同名类型来自不同程序集时，只有先注册的那份能反序列化——所以每个模组各编一份同名类型是行不通的。六个模组的 `build.ps1` 都把这个 DLL 拷到双端 `bin\`，`package-all.ps1` 与 `selftest-sync.ps1` 校验「双端同哈希 + 六个模组之间也同哈希」。

## 字段

| 字段 | 类型 | 用途 |
|---|---|---|
| `Kind` | string | 线上为 `模组标签|业务种类`，如 `multipleFix|equip.set`、`coopFamily|sync.hello` |
| `RequestId` | string | 命令必填，服务端 10 分钟内去重；文档为空 |
| `Epoch` | int | 各模组自己的服务端会话号；hello/doc 驱动本模组会话采用与 rev 重置 |
| `Actor` | string | 发起者 heroId（服务端复核归属用，不信任客户端） |
| `Target` | string | 目标对象 id |
| `Rev` | int | 文档版本，命令为 0 |
| `DocKey` | string | 文档键，如 `spouse` |
| `Payload` | string | 业务自己编码的数据（`SyncWriter` / `SyncReader`） |
| `Ok` / `Reason` | bool / string | 回执结果与给玩家看的一句话 |

业务数据不要加字段到信封里，编码进 `Payload`：加字段要两端同时升级，而 `Payload` 的格式由各功能自己演进。

用法与规矩见 `libs\CoopBridge\README.md` 的「同步层」段与 `coop-mods\docs\design\同步层重设计.md`。
