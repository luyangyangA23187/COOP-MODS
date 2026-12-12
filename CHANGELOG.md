# CHANGELOG

每个模组独立版本号，按模组分节。Tag：`<Mod>-vX.Y.Z`。

本文件只保留最近 2–3 个版本；更早的条目已从仓库删除，需要时查 git 历史。

---


## 1.5.7 迁移（进行中）

- **MultipleFix**：并入 1.4.8 用过的 `xxFemaleHead` 女性头部美化资源（`AssetPackages\pack0.tpac` +
  `ModuleData\skins.xslt`）。纯资源、无代码：`skins.xslt` 叠加到 `Native\ModuleData\skins.xml`，替换
  女性/女童的头部网格、眉毛与面部贴图；1.5.7 与 1.4.8 的 `skins.xml` 字节相同。**不要再单独安装
  `xxFemaleHead`**（重复资产）。版本 `2.4.1 → 2.4.2`。

- **MultipleFix**：新增「锻造零件研究速度」`smithing_part_learning_speed`（默认 `3.0`，`1` = 原版）。
  对 `DefaultSmithingModel` 的冶炼/锻造研究点收益做后置倍率，只放大收益、不改需求公式；
  版本 `2.3.1 → 2.4.0`。
- **MultipleFix**：移除「玩家家族部队不捐兵」「NPC 不征召玩家家族部队」两条补丁 —— 1.5.7 原版
  `GarrisonTroopsCampaignBehavior` 已默认不对玩家家族部队捐兵，军团征召也改由
  `PartyConfiguration.CanJoinArmy` / `CanDonateTroopsToGarrison` 按部队粒度在游戏内控制，比全局开关更细。
- **MultipleFix**：移除「雇佣兵也能创建军团」`mercenary_can_create_army`（prefix/finalizer 临时改写
  `IsUnderMercenaryService`）—— 该玩法由原版 `CanJoinArmy` 按部队粒度接管，保留它属于重复覆盖；
  版本 `2.4.0 → 2.4.1`。
- **LivingCharacters**：1.5.7 删除了 `DiplomacyModel.GetRelationIncreaseFactor`，改为
  `GetEffectiveRelationChange(hero, hero, int) -> int`；性格好感加成改成整数缩放 + 按英雄对的余量累积，
  且原版已内置 Honor 因子，这里只补 Mercy/Generosity，避免双重计算。
- **AffixLoot**：`AgentApplyDamageModel` 移到 `TaleWorlds.MountAndBlade.ComponentInterfaces`，
  被动伤害入口改为 `AttackInformation`；`PartySizeLimitModel.GetPartyMemberSizeLimit` 新增 `isCurrentlyAtSea` 参数。
- **1.5.7 不再兼容旧档**：删除 `Server\SaveLoadShim.cs` 与配置键 `legacy_save_rescue`、存档内 `LC_Memory`
  迁移分支、旧 `warCouncil` 配置段读取、MultipleFix 的旧段名 `xpMultiplier` 别名、
  CoopBattleImmersion 的 `banner_large_ratio` / `banner_big_large_ratio` 废弃键。
- 1.5.7 全量验证：`build-all` 6/6、13 个自检全过。

---

## 未发布 — 全仓审查与可靠性修复（2026-12-08）

- **版本与协议**：AffixLoot `0.2.1`、CoopBattleImmersion `0.4.1`、CoopFamily `1.1.3`、HOI `0.2.1`、
  LivingCharacters `0.1.1`、MultipleFix `2.3.1`。`Epoch` 校验与 `equip.auth` 文档形状不兼容旧包，
  双端必须一起使用同一新包，不能只替换其中一个同步模组。
- **CoopBridge / 同步**：服务端不再接受客户端自报身份作为回退凭据；命令与回执检查当前 Epoch，
  新会话立即结束旧 pending 并补登。文档按 Applied / Deferred / Rejected 确认 rev，暂时缺英雄或战役未就绪会
  保留最新文档并限频重试。统一各模组会话清理与消息重订，修复 0Harmony 晚加载、运行中日志轮转和恶意长度溢出。
- **MultipleFix**：换装补齐完整槽位、归属、原版槽位与真实卸下校验；原生整包和 `equip.auth` 独立发布，
  装备文档改为有界英雄整图，未解析词缀保槽、全拒绝回滚。修正洗点/精通权限、经验倍率、精通在途标记与阈值保护，
  清理跨战役模型、兵种、词缀和外观状态。
- **CoopFamily / LivingCharacters**：拒绝重复婚姻，聘礼改为服务端定价，配偶快照异常不发布、缺英雄延迟应用，
  前任配偶完整对账。修复跨存档记忆污染、空记忆库、第二战役 IPC、第三方重复介入、婚姻事件误记、记忆裁剪和
  默认快速战役孕期；性格配置范围与管理器保持一致。
- **AffixLoot**：多玩家战利品分配权重重新归一化，每尸件数独立处理；真人 Coop 竞技场奖品接入词缀替换，
  联机锻造暂停本地投放，附魔在任何扣物前检查宝石和旧词缀，战役模型开关不再误关战利品与编队光环。
- **CoopBattleImmersion / HOI**：长战旗词缀 ID 可正常同步，攻城开关、host 迁移、旗帜计划失败重试和
  真人玩家颜色记录修复；音效资源按成功/失败/退出路径释放。HOI 改用共享配置与双环境变量兼容。
- **构建与工具**：每次构建增量更新 CoopSync；主 DLL/同步 DLL 缺失或不一致时在打包前失败；测试服隔离每实例
  CoopData 和日志、手动运行不再隐式超时；管理器 preload 改为 ESM 动态导入，汉化缺目标非零退出。
- **工具清理**：删除三个没人调用的脚本（性格对照表生成器、PowerShell 编码统一、`_scratch` 备份清理）；
  `selftest-hoi` 补上「音效 XML 必须列进 `project.mbproj`」的断言，`selftest-lcwire` 文件头去掉过时的键数。
- **文档**：清理失效 AGENTS/参考源码路径与过时说明，补齐当前装备、婚姻、战利品、战斗与测试服边界。
  词缀数量不写死，以数据源和逐 ID 自检为准。仓库文档只保留中间层规范、同步层重设计与两份排查记录，
  其余设计、调研、归档与数据表已删除，指向它们的引用同步改写；需要旧内容时查 git 历史。
- **注释与文档精简**：按新增的 `docs/注释与文档规范.md` 压缩全仓注释与文档，只留约束、出处与判据，
  删掉历史、实测日志与对代码的复述。C# 注释 6288 → 1330 行，Markdown 5688 → 3274 行；
  空 `catch` 保留 `// ignore` 标记。CoopFamily 玩家说明书的版本号对齐到 1.1.3。
- **验证边界**：管理器 JavaScript 自测（含 Electron stub）、XML/JSON、文档链接、源码结构与跨文件契约检查已通过。
  新增 C# 构建和 PowerShell 自检尚未执行；真实管理器、双客户端换装/婚姻/战利品、第二战役及重连行为仍需
  Windows 游戏环境验收。
- **剩余限制**：`equip.set` 没有可靠的交易前背包基线，当前不承诺识别所有伪造物品；
  来源校验需要后续使用服务端基线实现，不能用当前背包同时充当供给和余量。

## CoopBattleImmersion v0.4.0（2026-12-05）

- **整合旗帜颜色**：原 `CoopBannerColors` 的 55 条增量颜色与 `PaletteCheck` 并入本模块，id 1000–1054 保持不变；
  旧独立模块退出正式包，客户端与服务端都应停用它，避免重复加载。
- **修复读档回退**：Coop 继续负责编辑后的即时同步；新增 `Clan.UpdateBannerColor(uint,uint)` 只读 postfix，
  记录玩家家族确认的背景色/图标色。`BannerColorBehavior` 用固定键保存有界文本列表，读档完成时按统治家族优先、
  普通成员随后恢复，并同步王国字段、`ClanOriginalBanner` 与部队视觉脏标记。
- **存档安全**：同家族只留最后一次，上限 256 条，坏记录跳过；旧档无记录时按空表处理。旧档安装后需重新确认一次颜色，
  不能恢复已被旧读档覆盖掉的历史选择。色板和持久化不受战场氛围总开关影响。
- **双端加载调整**：移除 `DedicatedServerType=none`，服务端加载色板与颜色存档行为；号角、卸马、旗手等战场行为仍在
  `OnMissionBehaviorInitialize` 按 `Env.IsServer` 早退。战场氛围保持零 Harmony，新增 postfix 走 `HarmonyHost`，不引用 0Harmony。
- **大小旗流程分离**：只有大旗通过 `AgentBuildData + SpawnAgent` 克隆，显式继承母体队伍、编队、装备、马与马具；
  host 在生成返回后立即清武器、创建大旗实体并持旗，接收端在 Agent 激活后补建实体。小旗不再克隆，
  直接给现有士兵的 Extra 槽背挂，保留原武器且不显式持旗。
- **小旗跨端同步**：host 生成包含 Coop Agent GUID、物品 id 与 BannerCode 的计划，服务端保存并广播；
  其他端按 GUID 应用，目标未出现时保留待处理项，战场结束清理，不依赖本机 Agent.Index。
- **旗帜生成安全**：大旗从不存在的 `None` 效果改为物品 XML 加载前注册的 `CoopVisualOnly` 零增益效果。
  显式 `Equipment.Clone` 与 `SpawnAgent` 内部的再次克隆统一包进 Coop 临时装备作用域；接口缺失时跳过生成，
  不退回未隔离调用，也不抑制权威 Agent 的正常 spawn 广播。
- **旗手数量配置**：删除全场 32 名硬上限及 `banner_total_max` 配置项，数量只由大小旗比例和每编队上限控制。
- **验证**：`selftest-battleimmersion.ps1` 合并旧颜色自检，覆盖大小旗分离、host 大旗即时装备、小旗 GUID 同步、
  计划编解码与生命周期、零增益效果、无全场上限、颜色记录、XSD、双端加载与补丁签名检查。
  真人「改色 → 保存 → 重启 → 读档」仍待实机验证。

## WarCouncil v0.1.0（2026-12-04）

新模组：把「孙子兵法 / Art of War」的战术规则移植成联机可用的服务端 AI 评分层。

- **不装原版**：`DedicatedServerType=none`（服务端不加载它的逻辑，而客户端 AI 被 Coop 短路）、依赖 `Bannerlord.Harmony` + MCMv5、
  ConfuserEx 混淆、与 Coop 的 `PlayerArmyWaitBehavior` 补丁正面重叠。
- **做法**：只在 `PartyThinkParams.AddBehaviorScore` 挂一个 prefix（原版所有 AI 候选的唯一出口），
  给候选分乘系数。零状态、零同步消息、零存档字段、不新增 AI 行为类型；客户端装同一份 DLL 但 prefix 里判 `Env.IsServer` 直接返回。
- **四条规则**：追击修正（追不上就不追）、谨慎度（进攻要求兵力比）、就近守城（被盯上的城加权巡逻）、
  围城目标（路上有更近的敌方要塞就先打它）。逐条可关，见 `ModuleData\war_council.txt`。
- **LivingCharacters 兼容**：LC 在目标模型层乘性格/记忆系数，本模组随后在候选入队前乘战术系数；LC 的选后驱动层不变，三者不抢写入口。
  管理器 `warCouncil` 段的 schema、主进程与界面读写源码已接通。
- **自检**：`tools\selftest-warcouncil.ps1` —— 补丁归属、prefix 参数形状 `(PartyThinkParams, ref ValueTuple<AIBehaviorData,float>)`、
  端到端改分（假队伍 + 真 `PartyThinkParams`）、四条规则与边界；
  普通行军军团不算威胁，围城/劫掠军团才算，敌方港口进攻巡逻不吃守城加成。
- **规则修正**：军团目标先检查 `ArmyType`，避免把普通行军当攻击；守城加成只认本阵营聚落。
  聚落守军在围城时取原版防守方，非围城时退回聚落本体 + 本阵营驻守部队，避免空 `SiegeEvent` 把守军读成 0，也避免混入攻城方。
- **已知提示**：往旧存档里第一次加本模块时，Coop 会打一行
  `module mismatch: "WarCouncil" (ModuleAddedToGame). Forcing load anyway.`，属预期（模块列表变了，存档仍可加载）。

## CoopBannerColors v0.1.0（2026-12-04）

新模组：把「旗帜颜色扩展」的亮色调色板做成联机安全的增量模块。

- **原包不能用于 Coop**：它是覆盖 `Modules\Native` 两个文件的补丁包，且改了大批原版同 id 颜色的 hex；
  横幅只同步颜色 id（`Banner.Serialize()` 全是整数），两端 id→颜色 不一致时对方屏幕上就是另一种颜色，
  而且不报错、Coop 也不会拒绝加入。自带的 `BannerEditor.xml` 还是 1.2.x 的 prefab，装上会丢 `SwitchColorsButton`
  与手柄导航。
- **做法**：`mods\CoopBannerColors` 自带 `ModuleData\banner_icons.xml`（新增 55 条 `<Color>`，id 1000 起连续），
  靠 `SubModule.xml` 的 `<Xmls>` 声明让 `MBObjectManager.GetMergedXmlForManaged` 把它合并进原版调色板。
  不改任何原版 id / hex / flag，不覆盖 prefab，零 Harmony、零网络代码、无配置项。
- **服务端也必须装**：`SubModule.xml` 不设 `DedicatedServerType=none` —— 服务端没有新增颜色就会和客户端调色板不一致。
- **自检**：`tools\selftest-bannercolors.ps1`（XSD 校验、结构、id 段与原版不重叠、版本三处一致、DLL 引用面、
  `ShippedColorCount()` 能读到全部条目）；运行期在 `Modules\CoopBannerColors\banner_colors.log` 打一行 `调色板校验:`，
  命中 0 条报 Error，并反查原版「不可选」id 是否被覆盖包改成了可选。

## 未发布 — 全仓重构（2026-11-30）

### 家族界面「改外观」偶发点击无反应：迁移时丢了 Tick（2026-12-06）

- **根因**：从 LivingCharacters 迁入 MultipleFix 时，`SubModule` 里
  `SafeTick("appearance-editor", AppearanceEditor.Tick)` 没有一起搬过来，`AppearanceEditor.Tick`
  在全仓没有任何调用点。点「完成」抓到外观后没人提交（`_capturedReady` 一直挂着），`_pendingHero`
  也永不清空；下一次点按钮直接命中 `Open()` 的「已经有一个捏脸界面在用」分支静默 return ——
  表现就是「第一次能开，之后按钮点了没反应」。取消、10 秒超时、预览补催也都在这个 Tick 里，一并失效。
- **修复**：`ClanPanelFeature` 重写 `OnApplicationTick`（客户端）驱动 `AppearanceEditor.Tick()`；
  `TryEnable()` 只在本机开着改外观时才要求 `AppearanceEditor.TryInstall()`，关掉改外观不再把整个
  Feature 卡在待装列表；`Open()` 里上次没收尾时给提示（界面还开着→提示直接操作；≤10 秒→提示稍等；
  >10 秒→清掉重新打开），不再静默；点击按钮先落一行 `[appearance] 点击「改外观」` 日志。
- **验证**：`selftest-multiplefix.ps1` 家族界面段新增 `Tick接线=True`（反射 `ClanPanelFeature.OnApplicationTick`
  并扫 IL 确认真的调用 `AppearanceEditor.Tick`）；实机效果待客户端重启后确认。

### 装备回退：逐槽同步失效修正（2026-12-06）

- **推翻旧结论**：Coop 的逐槽装备同步对 `Equipment._itemSlots`（`EquipmentElement` 结构体数组）不生效。
  `EquipmentCollectionPatches` 只替换 `stelem.ref`，而 `Equipment.set_Item(int, EquipmentElement)` 的槽位赋值
  编译成 `stelem.any`（0xA4），transpiler 永远不命中。`AddEquipmentToSlotWithoutAgent` 只改本地内存，不发网络消息。
- **真正原因**：整包 `UpdateEquipmentClients` 是唯一到客户端的装备通道，而服务端 `TradeHandler` 广播的是
  客户端原始数据（客户端本地缺 0～5 槽时就广播空包），所以每次开关队伍界面都会把空装备推给所有人；
  服务端账本完整、客户端永久空。原值重写补发只改服务端内存，客户端一条都收不到。
- **修复**：服务端在异常整包被拦截后（`kept > 0`）下一帧用反射构造 Coop 自己的 `UpdateEquipmentClients`，
  三套 `EquipmentData` 直接引用服务端 live `_itemSlots`，经 `CoopNet.TrySendAll` 广播，客户端由 Coop 自己的
  `Handle_UpdateEquipmentClients` 在 `AllowedThread` 下落盘。正常 `equip.set` 应用成功（`changed > 0`）也补发一条
  （来源 `equip.set`），否则合法换装同样到不了其他客户端。不新增消息类型、不直写客户端字段。
- **验证**：`selftest-multiplefix.ps1` 新增 `权威整包广播形状=True`（校验方法签名、`EquipmentData` /
  `UpdateEquipmentClients` 构造器、`IObjectManager.TryGetId`）；实机效果见
  `docs\research\若叶睦装备异常-排查记录.md` §6。
- **仍未知**：客户端本地为何恰好缺 0～5 槽（武器/箭/旗帜/头盔），留待后续日志继续追。

### 装备回退：原生整包上线后客户端仍空 → 增加 `equip.auth` 文档（2026-12-06）

- **实机结果**：服务端五次 `已向客户端广播权威整包 … 结果=已发送`，包统计也确有 `UpdateEquipmentClients` 上行，
  但客户端 3–6 秒后仍送回同样的空包；客户端 `Coop_client.log` 为 0 字节，拿不到 Coop 自己应用失败的任何证据。
- **修复**：新增 `Features\Equipment\EquipmentAuthoritySync.cs`（文档 key `equip.auth`），服务端随补发
  一起 `SyncKernel.Publish`（heroId + 3 套 × 12 槽的物品/词缀 StringId），客户端在游戏线程用
  `MBObjectManager` 解析后直接写 `_itemSlots` 并 `SetVisualAsDirty`，应用结果落
  `[equip] 客户端已应用权威装备：… 占用槽=… 变更=… 缺物品=…`。原生整包保留，两条通道并存；
  客户端本地非空时第 2 层守恒会挡掉后续空包。不新增消息类型、不做周期对账。
- **验证**：`selftest-multiplefix.ps1` 新增 `文档车道=True`（校验 `DocKey`、`Install`、`Publish`、`Tick` 签名）；
  测试服冒烟通过（`[equip] 服务端：权威装备文档只发布不应用`）。实机效果见排查记录 §7。
- **局限**：文档单 key 只留最后一次 payload，多英雄同时出问题时需改按 heroId 分 key；客户端若开着
  队伍界面，界面控件可能仍显示旧值，需关掉重开。
- **实机确认**：用户反馈「这个问题解决了」，装备回退闭环。

### 装备恢复链与同步模组隔离（2026-12-05）

- **若叶睦装备回归**：重构删除独立装备广播后，服务端前置虽能保住真实槽位，已经为空的客户端却没有旧装备可拦截，
  也没有后续写槽触发恢复。现在服务端实际拦到异常空包后，下一帧通过原版写入口原值重写当前占用槽，
  补发一次权威现状；不恢复客户端直写、独立装备消息或周期对账。
  （该条中的「复用 Coop 逐槽广播」已被上一条推翻；现在改为广播原生整包。）
- **同步串扰**：共享 `SyncEnvelope` 的线上 Kind 增加 `模组标签|` 前缀，hello、resync、doc、命令和回执统一在
  入队前过滤。修复不同模组 epoch 互相覆盖、清空 rev 及误收未注册命令的问题。
  MultipleFix、CoopBattleImmersion、AffixLoot、CoopFamily 必须一起更新，旧协议不再兼容。
- **验证**：装备专项、四个模组同步自检及 CBI / AffixLoot / CoopFamily 既有自检通过；实机效果待验证。

### LivingCharacters：性格战报与背刺到场结算（2026-12-05）

- 新增彩色战报：追击宿敌、扑杀弱敌、驰援友军、回防领地、报恩增援、侠义相助、复仇攻击、背刺倒戈、趁火打劫与复仇立誓。复用 `LivingCharacters.Ipc`，服务端只发行为和对象 ID，客户端本地查名、拼文案、着色；每个客户端只显示本势力、交战势力或同盟势力参与的事件，纯中立势力之间不播，不新增配置项。
- 第三方介入战报以「实际到场且站队正确」为准，赶路、补令、无法站队、走偏和夭折不播。正常入场事件与小时核单共用 `CompleteArrival`，避免双入口重复结算。
- 背刺保留 PM 的 −12 / −15 士气数值，但士气、`tp_betray` 记忆与复仇誓言改为实际到场后结算；间谍保持随机站队与 +3 士气原值，因没有完整渗透机制而不播。
- 离线回归：`selftest-lcai.ps1` 增加背刺双入口/延迟结算/间谍静默接线检查；`selftest-lcipc.ps1` 增加行为消息 protobuf、订阅 Drain、单次消费、十类文案、玩家势力范围过滤与间谍静默检查。

### 同步层重设计（2026-12）

**一条通道**：跨端只剩一个消息类型 `CoopSync.SyncEnvelope`（`libs\CoopSync`，编成 `CoopSync.dll`，
六个模组双端装同一份），字段 `Kind` / `RequestId` / `Epoch` / `Actor` / `Target` / `Rev` / `DocKey` /
`Payload` / `Ok` / `Reason`。不再有每模组一个 `.Coop.dll` 卫星、不再新增 `IMessage` 实现。
Payload 是 `SyncWriter`/`SyncReader` 的「长度:内容」拼接（不是 protobuf）。
规范见 [`docs\design\同步层重设计.md`](docs/design/同步层重设计.md)。

**三条车道**（`libs\CoopBridge\Sync`）：

- **C 命令** `SyncKernel.Send` / `On`：客户端发命令带 `RequestId`，服务端用 `ResolveHeroId(peer)`
  解析归属（客户端自称的 actor 不可信）后再校验一次，回执单播给发起者；
- **M 变更**：改 Coop 已托管的状态只准走 Coop 有补丁的入口（`MarriageAction.Apply`、
  `Equipment.AddEquipmentToSlotWithoutAgent`、`ItemRoster.AddToCounts` …），不裸写同步字段；
- **D 文档** `SyncKernel.Publish` / `OnDoc`：Coop 不管的自有状态整份带 `Rev` 广播，客户端只应用更新的一份。

**内核**（`libs\CoopBridge\Sync\SyncKernel.cs`）：`Epoch` 是会话代际（服务端每次会话重置换新值，
客户端收到新代际的文档或 `sync.hello` 时采用它并清空已知 `Rev`，旧 rev 作废、由 `sync.resync` 补发）；
`RequestId` 去重（同一条 10 分钟内只执行一次，重复请求重发同一份回执）；服务端权威归属解析；
`Rev` 单调只增、过期文档直接丢；网络线程只拆包入队，应用统一在游戏线程 `Tick()` 里派发；
超时（`ReplyTimeoutSeconds`）只提示「服务端没有回执（可能没连上服务器）。」不重发。
命令与文档的收 / 回执 / 应用各落一行 `[sync]` 日志（kind、req、actor、target、result）。

**行为变化：客户端零乐观写**。命令发出后不改本地状态，等回执（失败才提示）；D 文档收到才应用。
删掉的全部是双写/回放/对账那套：装备影子基准 + 500ms 对账 + `CoopWriteGuard` 写窗口、
配偶的 2 秒静默镜像与每日 `RepairAll` 纠偏、附魔的本地乐观写。

**各模组迁移与删除**（路径以仓库为准，删除项可直接 `Test-Path` 反证）：

- **LivingCharacters**：删 `Client\EquipmentSync.cs`、`Client\EquipmentSnapshotSync.cs`、
  `Client\CoopWriteGuard.cs`、`Ipc\AppearanceBridge.cs`、`Ipc\AppearanceMessages.cs`、
  `Ipc\EquipmentBridge.cs`、`Ipc\EquipmentMessages.cs`；新增 `Server\EquipmentServer.cs`、
  `Server\AppearanceServer.cs`、`Server\SyncRules.cs`（纯 string/bool 的归属规则）、
  `Client\AppearanceSync.cs`、`Client\EquipmentHook.cs`、`Client\EquipmentCommands.cs`。
  装备只有 C 命令（服务端写 → Coop 补丁 → `SendAll(NetworkUpdateItemSlots)` → 客户端游戏线程写槽），
  不需要 D 文档；`appearance.set` 现在传全部 8 段面部 key（此前只传 6 段，改外观会抹掉第 7/8 段）。
  Ipc 卫星保留，但只承载英雄事件（`Ipc\EventsBridge.cs` / `HeroEventsMessages.cs` / `Transport.cs`）。
- **AffixLoot**：整个 `mods\AffixLoot.Coop\` 卫星删除（`CoopBridge.cs` / `TypeRegistration.cs` /
  `CoopProbe.cs` / csproj），同时删 `Core\SatelliteBridge.cs`、`Core\AffixOp.cs`、`Core\NetLog.cs`、
  `Behaviors\CoopLootHook.cs`；新增 `Core\EnchantSync.cs`（`enchant.disenchant` /
  `enchant.disenchant_all` / `enchant.upgrade` / `enchant.enchant`，服务端先全量校验再在 lock 内一次性提交）。
  战利品只保留 `BattleLootBehavior` 订阅原版 `CampaignEvents.OnCollectLootItems` —— 旧 `CoopLootHook` 的
  两个后置会把同一份 roster 挂两遍词缀，已整条删掉。
- **CoopFamily**：删 `ClientPolygamyMirror.cs`（推演 setter + 2 秒静默 + 回放比对的双权威）；
  新增 `SpouseGraph.cs`（整图快照 + 编解码）、`SpouseSync.cs`（D 文档 `doc=spouse`）、
  `MarryCommand.cs`（C 命令 `marry.request` / `marry.seize`）、`FamilyRules.EvaluateMarriageRequest`
  （服务端唯一判定入口）；`InstantMarriagePatches` 改为仅服务端；每日 `RepairAll` 删除（保留 `Repair`）。
- **其余三个模组**（MultipleFix / CoopBattleImmersion / HOI）：本轮同步用法以各自代码为准，
  但同样随包发同一份 `CoopSync.dll`（双端、跨模组同哈希）。

**新增 `tools\selftest-sync.ps1`**：不启动游戏，验六模组双端 12 份 `CoopSync.dll` 同哈希、
`SyncEnvelope` 字段形状、`SyncWriter`/`SyncReader` 往返、`SyncKernel` 入口齐全、客户端主 DLL 不引用
`Common` / protobuf-net / `CoopSync` / Harmony（`-Module <Mod>` 只验一个模组）。

### 中间层 `libs\CoopBridge`

- 把每个模组各复制一份的 `Log` / `CoopEnv` / `CoopConfig` / `HarmonyBridge` / 反射工具抽成源码级共享库
  （`<Compile Include>` 编进各模组，不新增模块、不影响 Coop 双端校验）：`Env` / `Log` / `Paths` /
  `CoopReflect` / `HarmonyHost` / `CoopNet` / `Msg` / `PlayerProbe` / `Cfg` / `Session`。
- 统一 Bannerlord / Coop 路径与 7 条基础引用到 `Directory.Build.props`；各模组 csproj 只留自己的 UI/功能引用。
- 规范与边界见 `docs\design\中间层规范.md`。

### 六个模组单目标化

- 全部改为 `netstandard2.0`、双端同一份 DLL；删掉 `#if NET6_0_OR_GREATER` 与 `Server\**` / `Client\**`
  编译排除，端差异一律 `Env.IsServer` / `Env.IsClient` 运行时判定。
- 删掉模组内的 `Log.cs` / `CoopConfig.cs` / `HarmonyBridge.cs` / `HarmonyReflection.cs` 等复制品。

### 消息通道

- `Msg` 统一订阅/广播：实例方法订阅 + 强引用委托（`MessageBroker` 是弱引用，静态方法组订阅等于没订阅），
  修掉「客户端说已提交、服务端毫无反应」这一类静默失效。
- `SendAll` 前先数对端（0 对端时静默丢弃），`INetwork` 一律现取不缓存。

### UI 扩展 v2（`libs\CoopUiExtender`）

- 版面从散落的魔法像素改成「比例表 + 实测量」：标签列按实测文字宽自适应、值列对齐、左边缘统一。
- 新增 `ActionRow`：家族页「改外观」按钮插到已有按钮行末尾，不再压住关系文字、窄窗口不再溢出。
- 新增 `Layout.cs`，升级排查顺序见 `libs\CoopUiExtender\README.md`。

### 各模组 P0

- **CoopFamily**：迁 `CoopBridge`（`Cfg` 读 `familyRules`、`CoopPlayerBridge` 走 `PlayerProbe`、
  Harmony 走 `HarmonyHost`），修多配偶修复在 gate 内读 `Spouse` 恒为 null、postfix 未验互指。
- **LivingCharacters**：迁 `CoopBridge`（`Msg` 收发、`Log`、`Paths`），Ipc 卫星只保留消息契约；
  修事件缓存与订阅生命周期（会话重建后重新订阅）。
- **MultipleFix**：迁 `CoopBridge`；`Selftest` 断言改为按新结构检查（八条补丁仍全部验证）。
- **AffixLoot**：迁 `CoopBridge`（`CoopNet` 找容器、`Msg` 收发、`Cfg` 读配置），角色词缀与附魔台行为不变。
- **CoopBattleImmersion**：迁 `CoopBridge`（`Env.IsServer` 短路、`CoopReflect` 探 host）。
- **HOI**：迁 `CoopBridge`（`Cfg` 读音量、`Paths` 定位模块目录）。

---

## CoopFamily

### 1.1.2 — review 修九个 bug

- 队友看不到求婚选项：客户端读不到自己的 `familyRules` 时用宽松默认值（`Config.CreatePermissiveClientDefaults`），
  只放宽界面显示，判定仍在服务端。
- `Polygamy.RepairAll` 只修 `Hero.MainHero` / `Clan.PlayerClan`（专用服务器上两者都不是当前玩家）→ 改按 Coop 玩家表。
- 家族归属 / 子女上限 / 「玩家家族」一律按「这一对里的玩家方」判（`FamilyRules.IsPlayerClan`），
  不再让玩家 B 的配偶被搬进玩家 A 的家族。
- 配偶已死但指针没清时寡妇/鳏夫永远不能再婚 → 按丧偶处理。
- 客户端补丁改为恒装（原先按本机配置决定装不装，配置缺失时第一次结婚后求婚选项全消失）。
- `CoopConfig` 每次调用都重读环境变量（Coop 会改写 `BANNERLORD_USER_DIR`）→ 首次解析结果钉住。
- 日志加 `MM-dd` 与 `[S]/[C]` 角色标记；置灰原因带双方名字。
- 子女容量判定按游戏日缓存（原来每天扫全部英雄）。
- 修 `VanillaChance` 在 `Clan == null` 时凭空给 10% 生育概率；`Repair` 不再把已改嫁的正妻硬抢回来。

### 1.1.1 — 抢婚

- 新增 `allowMarryMarriedTarget`：可以对已婚对象求婚（原版直接禁掉）。
- 「玩家英雄」识别改走玩家表，不再依赖 `MainHero` / `PlayerClan`。
- 管理器新增「抢婚关系惩罚」。

### 1.1.0 — 多配偶打通

- Harmony 走反射 Coop 自带的那份；多配偶可用（正妻占 `Hero.Spouse` 槽位、妾室单向指针）。
- 新增 `tools\selftest-coopfamily-client.ps1` 离线自检。

## LivingCharacters

### 未发布 — 新战役使用服务端随机的性格世界种子（2026-12-05）

- 新战役由服务端在 `OnNewGameCreated` 用加密随机数生成一次非零 64 位世界种子，存档保存 `LC_PersonalityMode` / `LC_PersonalitySeed` / `LC_PersonalityVersion`。同一战役读档、重启和晚加入都复用这份状态，不逐英雄同步随机结果。
- 原版五项特质及技能/persona 派生不变；种子只改变原先由 `StringId` 决定的 2～4 个 `pm_*` 自定义特质和少量抖动。新档键材料为 `LCPS1|<seed>|<heroId>`。
- 旧档缺少三个字段时明确进入 Legacy，键材料仍是原始 `heroId`，因此原有自定义特质与抖动逐字不变；不会把旧档静默迁移成另一套性格。
- 客户端进入战役、换服或换档后先进入 pending，每 2 秒限频请求世界状态；服务端未恢复时不回答，无效种子、未知模式或算法版本会被拒绝并继续等待。网络回调只缓存，主 DLL 在游戏线程应用并刷新百科；服务端 AI 补丁也等状态就绪后再安装。管理器不新增配置项。
- 新增 `selftest-lcseed.ps1`，并扩展 `selftest-lcipc.ps1` 覆盖种子消息、请求排队与单次消费。尚未做真人双端的新档/旧档实机验收。

### 未发布 — 合并战术建议层与简化管理器（2026-12-05）

- 原 WarCouncil v0.1.0 不再作为独立模块构建或打包；四条战术评分规则迁到 `Server\Tactics\`，由 `ServerBootstrap` 与同一套配置、日志、会话清理和自检管理。双端只保留 LivingCharacters。
- 人格驱动没有被战术层禁止：战术分是参谋建议，复仇、忠诚、侠义等仍可改变最终行动。追击宿敌和扑杀弱敌复用 `Situation` 的兵力与速度口径，日志明确标记 `本次由性格越权`；补充海陆介质检查。
- 战术配置并入 `livingCharacters` 的 `ai_tactics_*` 键；旧 `warCouncil` 段继续兼容读取，新段优先。管理器首次打开会把旧值映射到新键。
- 管理器改为模组页签；LC 配置键全部保留且分组无遗漏，首页只保留 7 个核心选项，其余先收进唯一的「高级设置」总入口，再按类别折叠。独立 WarCouncil 配置页移除。
- 同一套核心/高级视图推广到其余模组；页签改用短名称，MultipleFix 保持既有布局不变。
- `selftest-warcouncil.ps1` 迁移为 `selftest-lctactics.ps1`，直接验证 LivingCharacters.dll；`selftest-lcwire.ps1` 同时检查战术子配置与管理器 schema 的键契约。
- 回归结果：`lctactics`、`lcwire`、`lcai`、`lcsection`、`lcipc`、`lcguard`、`sync` 及管理器语法、JSONC 自检均通过；一体包不再含 WarCouncil。
  管理器重启后的目视与真人双端联机仍待验收。

### 未发布 — 装备链迁到 MultipleFix（2026-12-05）

- `equip.set`、装备编码、客户端提交、服务端归属校验与装备防吞整体迁到 MultipleFix；
  本模组不再注册装备命令、安装装备补丁或为装备启动同步内核。
- `selftest-lcipc.ps1` 只保留英雄事件消息与订阅/缓存链路验证，并确认旧装备类型已迁出；
  装备、改外观和洗点统一由 `selftest-multiplefix.ps1` 覆盖。

### 未发布 — 家族界面「改外观 / 洗点」搬去 MultipleFix（2026-12-05）

- 「改外观」（`appearance_enable`）与「洗点」（`perk_reset_enable`）两个按钮、两条 C 命令
  （`appearance.set` / `perk.reset`）、捏脸补丁与归属规则整体迁到 MultipleFix，
  配置键移到 `mod-config.json` 的 `multipleFix` 段；本模组只保留队伍界面换装同步（`equip.set`）。
- 迁移原因：这两件事都是「小修」，而 LC 的主体是性格/记忆/AI。两个模组都会收到全部
  `SyncEnvelope` 并按 kind 分派，所以必须双端同时换，否则同一条命令会被处理两次。
- 自检也跟着分家：`selftest-lcipc.ps1` 只验 `equip.set`，`selftest-lcsection.ps1` 只验百科侧，
  按钮与命令改由 `selftest-multiplefix.ps1` 覆盖。

### 0.1.0 — 首版范围

- 服务端：10 维性格 + 8 标签 + 组合人格 → 乘到原版决策模型；成对记忆（婚姻/处决亲属/战斗胜负/
  俘虏/掠夺/封地易主）；AI 驱动与第三方介入（8 档态度）。
- 客户端：百科人物页「更鲜活的角色」区块、近期事件走原版事件列表、家族页「改外观」按钮。
- 记忆库外置到 `CoopData\LivingCharacters\store`（存档只留 `LC_MemRef`，绕开存档单条 int16 上限）。
- 读档 `GameTexts` 兜底补丁；队伍界面换装同步（给 Coop 的丢数据兜底）。
- 五个离线自检：`selftest-lcai` / `lcwire` / `lcsection` / `lcipc` / `lcguard`。

## MultipleFix

### 未发布 — 技能精通补同步主角自动精通与 330 保护开关（2026-12-06）

- 对照 `reference\SkillMasteryRedux` 补齐两个遗漏开关：`mastery_auto_player` 让主角也走每日自动精通
  （角色界面刷新时也会立即提交），关闭后回到手动点击候选分支；`mastery_disable_safeguards` 关掉 330 级保护，
  精通跨度不再压缩，门槛可以超过 330。
- 越过软上限后的成长由默认 `minimum_learning_rate = 0.30` 保证；保护关闭时门槛按
  「技能最高专长等级 + 起始偏移 + 阶层 × 跨度」直算，不再压到 330 以内。
- 双端读同一份 `mod-config.json`；服务端每日 `CampaignEvents.DailyTickHeroEvent` 走 `MasteryServer.Apply`，
  客户端仍只提交 `perk.mastery`，不新增消息类型或存档字段。
- 自检新增两个键的默认值与解析、关掉保护后的阈值（250→450），以及 IL 接线检查
  （`IsAutoAssign` 必须读 `MasteryAutoPlayer`、`RequiredLevel` 必须读 `MasteryDisableSafeguards`）。

### 未发布 — 修复跨端供兵时战场人数被压小（2026-12-06）

- 现场：一场总兵力 1047（本机 497 + 队友 482 + 守方 68）的战斗只放了 532 个初始名额，
  攻方初始 252；队友随后掉线，其 285 个 agent 变成无主孤儿。
- 根因一：`BattleSlotBudget` 的成本表按本机 reserve 截短（497），而 Coop 按整侧总兵力（979）定尺寸；
  候选人数超过表尾时被当成越界不可行，battleSize 从 1047 收缩到 532。
- 根因二：vanilla `InitWithSinglePhase` 再按 532 切初始数（35 / 497），Coop 的 `ClampPhasesToOwnedShare`
  又按侧内所有权把 497 分成本机 252 / 队友 245，双方各只上一半，剩余兵力永远等不到增援。
- 修复：本机兵力少于计划数时用本机带马比例外推成本表（`ScaledCompositionCosts`）；`FindBattleSize` 上界取
  `min(空闲槽位, 双方总兵力)`；成本表越界按一人一马 2 槽续算，不再当不可行。
- 自检新增「跨端供兵」用例：979→1047、截短成本表→1047（回归旧崩溃）、容量 600→500、外推成本[979]=1176。
- 队友掉线导致 agent 失主属 Coop 行为，不在本次修复范围。

### 未发布 — 修复打开角色界面时集合重入崩溃（2026-12-05）

- 修复 `HeroListMarkers` 在 `Skills.ListChanged` 回调内退订并重新订阅同一事件的问题；该操作会修改
  `MBBindingList` 正在遍历的事件处理器列表，首次添加技能即抛出 `Collection was modified`，随后角色界面每帧空引用。
- 现在新增/删除只更新对应技能项，列表重置只重建技能项订阅，不在回调内改动 `ListChanged` 处理器列表。
- `selftest-multiplefix.ps1` 新增真实 `MBBindingList` 的连续 Add、Clear、Clear 后 Add 重放；崩溃版本稳定复现异常，
  修复版本通过。仍需实机打开角色界面确认。

### 2.3.0 — 新建玩家家族部队按 AI 规则带初始士兵（2026-12-05）

- 新增默认开启的 `clan_party_initial_troops`：定位到原版 `LordPartyComponent.InitializationArgs.InitializeLordPartyProperties`
  对玩家家族特意跳过 `DefaultPartyTemplate`，导致新建 AI 部队只有带队英雄；现仅替换这条新建分支，
  直接复用 AI 领主的家族模板、初始编队与船只模型，并保留粮食、出生位置和进城目标。
- 只在服务端执行；玩家主队、已有部队、普通 AI 家族不变。玩家身份或家族身份为 Unknown、模板缺失时不接管，
  避免误改 NPC；不新增网络消息或存档字段。
- 管理器、默认配置、功能文档与自检同步；自检覆盖真实 Harmony 挂载、全部身份/主队/模板边界和配置读取。
- MultipleFix 管理器改为成长 / 家族 / 王国 / 战斗 / 角色 / 排障 6 个内部页签；常用项直接展示，
  细调项按功能收进各页高级设置，配置键与 `mod-config.json` 保存结构完全不变。
- 版本升至 2.3.0；尚未做真人联机新建部队验收。

### 2.2.0 — 增加 Coop host 无人马清理与托管性能实验（2026-12-05）

- 将 Limitless 的 `HorseCleanupLogic` 适配为独立可选功能：`battle_horse_cleanup=true`、
  `battle_horse_cleanup_delay_seconds=30`（范围 5~300），不依赖原生性能开关。
- 只淡出活着、无骑手且达到闲置延迟的坐骑；主 Agent 或附近人类正在交互、玩家控制、上马/下马时跳过。
  淡出前解除 AI 预定骑手关系，每秒最多检查 128 个候选、淡出 32 匹。
- 不沿用 Limitless 的原生多人守卫；通过 `CoopBattleController.Session.IsLocalHost` 每次扫描重新确认 host，
  非 host 和专用服务器不修改 Agent，支持 host 迁移。玩家长时间弃置的马也可能被清理，文档已明确提示。
- 自检新增候选真值表、配置边界、Mission 挂载与 host 判定接线；完整实机效果仍需在 Coop 战场验收。
- 新增默认关闭的 `battle_managed_query_cache`：host 每时间片空间网格只替换附近列表、数量与最近敌我五类查询，
  明确不接管 `FindAgentWithIndex`；桶溢出、异常、非 host 与专用服务器退回原版。
- 新增默认关闭的 `battle_formation_casualty_cache`：保留阵型命令、查询失效与单位数量事件，跳过重复立即统计，
  由原版周期刷新补算；文档明确同帧快照、统计延迟与等距目标顺序等兼容性边界。
- `BattleAuthority.IsLocalHostForTick` 按 Mission 时间片缓存 host 判定，避免每次 Agent 查询反射；host 迁移随时间片复核。
- 离线自检真实安装新增 6 条 Harmony 补丁；未启动真实大战场，也没有实测帧率提升。

### 2.1.0 — 移植 Limitless 大战场扩容与原生性能优化（2026-12-05）

- 旧 `battle_size_override` 只改 Coop 的 `GetBattleSize` 数值，且把配置钳在 2000；现扩展为
  服务端人数覆盖、客户端 6750 Agent 总槽位、原版初始/增援生成预算三层，不再用数值替换日志代替生成链路验证。
- 随模块携带 Limitless 原生 patcher/injector 到 `System\`，初始主菜单一次性初始化并读回校验；
  所有客户端固定预留容量，不要求客户端读取服务端的 `battle_size`，也无需再安装独立 Limitless 模组。
- 新增 `BattleSpawnBudget` / `BattleSlotBudget`：初始分配按双方兵力与真实空闲槽位计算，
  带坐骑士兵占 2 槽，增援超容量时暂缓；不替换 Coop supplier，不改 AI 或 Agent 生命周期。
- 新增 `battle_performance`（默认 true）和 `battle_animation_interval_ms`（默认 350）：
  启用原生远处动画采样、Agent 查询、导航网格与目标惩罚优化。清马、无限尸体、冲锋替换与单机查询缓存不移植。
- `battle_size` 范围改为 200~6750；MultipleFix 版本升至 2.1.0，管理器 schema、默认配置和打包脚本同步更新。
- 自检新增预算算法、5000 配置读取、三个真实生成补丁及人数/容量 getter 挂载验证；
  原生注入和真人双端大战场仍需实机验收。

### 未发布 — 接收装备链并按功能整理目录（2026-12-05）

- 从 LivingCharacters 接收完整装备链：`equip.set`、三套装备编码、客户端差异提交、服务端归属校验与装备防吞；
  实现位于 `Features\Equipment`、`Client\Equipment*` 与 `Server\EquipmentServer.cs` / `SyncRules.cs`。
- 防吞收敛为两层：修正 `RestoreInventoryBackup` 的旧装备基线；服务端只恢复
  「非空 → 空，且旧物未回部队背包」的真实槽位。正常卸装与非空替换不触发恢复，旧的整包劫持、
  客户端直写、额外广播、延迟复核与装备诊断探针不再保留。
- `Features` 按成长、物品、家族、王国、战斗、装备、家族界面分类；`ModFeature` 增加通用
  `OnApplicationTick()`，装备扫描不再占用 SubModule 的专用分支。
- 管理器 `multipleFix` 页按五组展示，配置键与保存结构不变；物品归一与装备防吞标明为恒开的数据安全机制。
- `selftest-multiplefix.ps1` 覆盖装备基线补丁的真实 Harmony 挂载、归属与守恒规则；
  管理器分组由 `tools\manager\selftest.js` 覆盖。
- MultipleFix 的详细说明按 `Features` 七类拆到 `mods\MultipleFix\docs\`；主 README 只保留功能导航、
  安装配置、代码结构、自检、日志与构建，其他模组中的旧章节指引同步改到对应功能文档。

### 未发布 — 接收家族界面「改外观 / 洗点」（2026-12-05）

- 从 LivingCharacters 整体接收两个家族界面按钮：改外观（`appearance_enable`）与洗点
  （`perk_reset_enable`，默认都开），连同 `appearance.set` / `perk.reset` 两条命令、
  捏脸补丁（`BodyGeneratorView` 构造前缀 + `SaveCurrentCharacter` 前缀）、
  归属规则（`AppearanceRules.CanEdit` / `PerkResetRules.CanReset`）和 `HeroLookup`。
- 新增 `Features\ClanPanelFeature.cs`（客户端、等待 UI 程序集）与 `libs\CoopBridge\HeroLookup.cs`、
  `libs\CoopBridge\Notify.cs`（统一的左下角提示封装，主菜单阶段自动忽略异常）。
- `tools\selftest-multiplefix.ps1` 增加「家族界面按钮」一节：类型、命令名、入口形状、等级点数公式、
  归属规则、配置键、功能注册七项。
- 修复洗点继承旧未分配池缺口、永久加成专长清理顺序不正确的问题：先清专长，属性归 1、专精归 0，
  再按当前等级和本局成长模型精确重建未分配属性/专精池；点数不符的角色即使其他状态已归初始也可再洗修复。

### 2.0.0 — 从 XpMultiplier 改名并扩成多组开关

- 家族 AI 部队就近征兵（`AiVisitSettlementBehavior.FillSettlementsToVisitWithDistancesAsDays` 后置，
  可去外国村镇）。
- `ModFeature` 框架 + `tools\selftest-multiplefix.ps1`（不启动游戏验证补丁真挂上）。
- 新增 `tools\testserver`（单开/多开、时间加速、结果对照表）与 `KeepPlaying`（0 玩家也让世界跑）。
- 管理器段名 `xpMultiplier` → `multipleFix`（旧段名仍可读）。

### 1.0.0 — 首版倍率

- `skill_xp` / `troop_xp` / `level_speed` / `player_only`：替换 `GenericXpModel` / `CharacterDevelopmentModel` /
  `PartyTrainingModel`。

## AffixLoot

### 0.2.0 — 词缀战利品（2026-11-27）

- 新模组：给商店/战利品/竞技场/锻造/敌人装备挂只加数值与售价的词缀（四档稀有度，历史条目里的「8 档」是早期值）。
- 词缀表构建期生成成静态 `ItemModifier` XML；运行时绝不 `new ItemModifier()`（Coop 会改 id、
  库存/战利品/装备槽三条同步线反查失败 → 静默变白板）。
- 附魔台（分解 / 合成宝石 / 附魔 / 组合词缀），全走原版 `ShowMultiSelectionInquiry`，不自绘 Gauntlet。
- 联机服务端权威：客户端发 `AffixRequest`，服务端改 roster 由 Coop 的 `ItemRosterPatch` 广播；
  主 DLL 不引用 `Common`，消息拆到 `AffixLoot.Coop` 卫星程序集。
- 战役数值 13 个 GameModel 包装（按「玩家队伍」判定）+ 三条真实战利品 Model 覆盖。
- 客户端：物品名档位前缀、名称染色（克隆 Brush）、tooltip 标数值加成。

## CoopBattleImmersion

### 0.2.0 — 小队长报告与静音

- 新增小队长报告与 AI 号角冷却；`AiOn` / `AiOff` 支持静音；选中编队语音去掉快进静音。
- 修 Coop 野战挂不上：原按 `Type.Name == "DeploymentMissionController"` 匹配，Coop 的子类叫
  `CoopBattleDeploymentMissionController`，改用 `is DeploymentMissionController`；挂载判定挪到 `AfterStart`。

### 0.1.2 — 呐喊节流

- 首声延迟 0.9 秒、人数取 `min(20, 编队 25%)`、冷却 4 秒、整拨摊到 4 秒内（症状：战吼盖掉玩家自己的口令）。

### 0.1.1 — 呐喊扩容

- 人数上限 12 → 48、60 米内优先、AI 冲锋也喊。

### 0.1.0 — 首版

- 零 Harmony 补丁，只用原版公开事件（`OnOrderIssued` / `OnSelectedFormationsChanged` /
  `OnBeforeMovementOrderApplied` / `OnMissionModeChange` 等）；音效全部用原版 horn 事件，模块不含音频。
- 本机音画、不写同步状态；`DedicatedServerType=none`（服务器只放文件供 Coop 校验版本）。

## HOI

### 0.2.0 — 宣战音效

- 任意两个王国新进入战争时，在玩家大地图客户端播 HOI4 宣战音效；每个客户端本地播。
- 250ms 轮询 `Kingdom.All` + 快照差集；用 `WarStartDate` 跳过读档回放。
- 音频走 `ModuleData\module_sounds.xml` + `project.mbproj`（必须把 xml 列进 `<file>`，否则不加载）；
  构建时按配置音量把 `declare_war_source.wav` 缩放成 `declare_war.wav`。
- 播放兜底 `MBSoundEvent.PlaySound` → `CreateEventFromString + Play` → `PlaySound2D` → `StartOneShotEvent`
  （1.4.8 的 `PlaySound2D` 播不了自定义 module_sound）。
## 未发布 — 只走 LC 对话入口（2026-12-09）
- **CoopFamily `1.1.4`**：删除 `ClientPolygamyPatches`——客户端不再接管原版求婚对话条件（`conversation_player_eligible_for_marriage_*`）与调情台词改写；
  结婚入口只走 LivingCharacters 的对话宿主（`DialogueApi` → 服务端 `FamilyRules` 判定）。聘礼价格归零拆成 `MarriageBarterPricePatch`，
  否则 barter 的「同意」按钮点不动。
- **自检 / 文档**：`selftest-coopfamily-client` 断言改为「旧补丁类型已移除 + 聘礼补丁已装」，README 同步。

## 未发布 — 通道统一与兜底收口（2026-12-09）

- **LivingCharacters `0.1.2`**：删除 `LivingCharacters.Ipc` 卫星程序集与 `IpcBridge` 反射桥，英雄事件、性格世界状态、
  性格行为播报全部迁入 `Sync\LcSync.cs`——事件 `lc.events.get`、种子 `lc.seed.get` 走 C 车道（回执带负载），
  播报走 `lc.action` 文档（序号 + 队列快照，客户端只应用新行）。主 DLL 不再 `Assembly.LoadFrom`，
  也不再需要 `LivingCharacters.Ipc.dll`（部署目录里那份可以删）。
- **CoopBridge**：`SyncKernel` 新增 `SendEx(kind, target, fill, SyncReplyHandlerEx)`，回执、超时、会话切换、
  发送失败四条路径都会把负载交回回调；`Send` 与它共用 `SendCore`。
- **读档溢出兜底默认关**：`Server\SaveLoadShim.cs` 只为 1.4.8 之前写出的老档保留，键 `legacy_save_rescue`；
  正常启动不再给 `BinaryReader.ReadBytes` 挂钩（历史 34 次启动命中 0 次）。
- **GameTextsGuard 瘦身**：删掉 `GameTexts.Initialize` / `Game.Destroy` 两条只写日志的取证补丁；
  `ClearInstance` / `FindText` 日志不再打调用栈；`FindText` 自愈钩改为 `guard_find_text`（默认关）。
- **自检**：`selftest-lcipc` 重写（依赖面 / LcSync 入口 / 旧 IPC 归零 / 内核 `SendEx` / 调用点接线）；
  `selftest-lcguard` 去掉 Initialize 与 Game.Destroy 断言；新增两个配置键已进 `tools\manager\schema.json`。

## 未发布 — 战旗词缀与视觉解耦（2026-12-09）

- **AffixLoot `0.2.2`**：编队光环改回原版语义，只读 `formation.Captain` 的旗帜槽——英雄优先
  `Hero.BattleEquipment[ExtraWeaponSlot]`（spawn 时旗已被清出装备，战役侧才带 `ItemModifier`），非英雄退回
  `SpawnEquipment`；判旗补 `IsBannerItem && BannerComponent != null`。不再扫描编队成员、不再认 `RYB_malfoy_banner_*`、
  不再向 CoopBattleImmersion 注入词缀，`Models\BannerAffixSource.cs` 删除。普通成员背的附魔旗不再产生光环；
  `Locked` 延续语义不变。**关闭 CoopBattleImmersion 时光环照样生效。**
- **CoopBridge**：删除跨 DLL 反射桥 `BannerAffixBridge.cs`（源码级共享库的静态字段本就不跨 DLL）。
- **CoopBattleImmersion `0.4.2`**：只做视觉，造旗与传输不再携带 `ItemModifier`，`SmallBannerEntry` 由 4 字段减到 3 字段。
  同步帧格式变了，**双端必须同时换新包**（旧端解码 `AtEnd=false` 会整份 `Rejected`），故版本号升到 `0.4.2`。
- **自检 / 文档**：`selftest-affixloot` 断言光环只从队长旗槽取、桥与注入文件已删除；`selftest-battleimmersion`
  断言造旗不取词缀、计划无 `ModifierId`、两端传 `null`。AffixLoot README、注释规范里的桥示例与排查记录同步更新。
