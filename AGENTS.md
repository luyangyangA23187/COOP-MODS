# AGENTS.md —— coop-mods-157（AI-Drive 入口）

目标环境：Bannerlord v1.5.7 + Bannerlord Coop v0.1.9。全仓模组遵循**服务端权威 + 客户端只做显示**，双端同份 `netstandard2.0` DLL。

## 1. 唯一命令入口（Windows / macOS / Linux 自动适配）

```bash
./coop doctor                    # 检查 OS、dotnet、PowerShell、game-refs
./coop list                      # 列出全部模组与自检项
./coop build [Mod]               # 构建全部或单个模组（支持 --verbose / --json）
./coop test [filter|--changed]   # 跑指定或 git 改动命中的自检（支持 --verbose / --json）
./coop pack [Mod] [--skip-build] # 打包发行包
./coop server [--check]          # 测试服环境预检或启动（Win 原生 / Mac Linux 容器）
```

Windows 下直接用 `coop ...`（调用根目录 `coop.cmd`）。

## 2. 五条硬性红线

1. **统一走中间层（`libs/CoopBridge`）**：模组内不重复写 `Log` / 配置解析 / `new Harmony(...)` / `Type.GetType`；跨端反射、Harmony 宿主、玩家身份（`PlayerProbe`）、会话清理（`Session`）一律放进 `CoopBridge`。
2. **唯一跨端消息（`libs/CoopSync` → `CoopSync.dll`）**：所有新跨端功能必须走 `SyncKernel`（`SyncEnvelope` + `SyncWriter`/`SyncReader`），禁止新增 `IMessage` 实现或按模组拆分卫星 IPC DLL。
3. **客户端零乐观写**：客户端发命令只做预览或等待服务端回执；服务端只在游戏线程应用，归属一律由服务端经 `SyncKernel.ResolveHeroId(req.Peer)` 校验，不信任客户端自报的 `Actor`。
4. **单目标与零编译期冲突依赖**：所有模组只编 `netstandard2.0`，共享 `Directory.Build.props`；主 DLL 禁止编译期引用 `0Harmony`、`Common.dll`、`protobuf-net`、`CoopSync`；不用 `#if NET6_0_OR_GREATER` 分端，运行时用 `Env.IsServer` / `Env.IsClient` / `Env.InCoopSession`。
5. **改完必验证**：改动后至少执行 `./coop build`（或对应模组）和 `./coop test --changed`，确认通过再提交。

## 3. 详细规范索引（按需阅读）

- 仓库总览与发布流程：`README.md`
- 中间层设计与 API：`docs/design/中间层规范.md`、`libs/CoopBridge/README.md`
- 同步层三车道与不变量：`docs/design/同步层重设计.md`、`libs/CoopSync/README.md`
- UI / 对话共享库：`libs/CoopUiExtender/README.md`、`libs/CoopDialogue/README.md`
- 注释与文档风格：`docs/注释与文档规范.md`
- 上游参考（工作区外只读）：`../../reference/BannerlordCoop`、`../../reference/BannerlordDecompiled`；无游戏安装时用 `../../reference/game-refs`，缺该目录时设 `BANNERLORD_DIR`
