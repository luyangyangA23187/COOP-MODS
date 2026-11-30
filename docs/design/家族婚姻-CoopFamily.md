# 家族 / 婚姻 / 生育（CoopFamily）设计

> 状态：**现行**。代码：`mods\CoopFamily\`；逐键说明与代码地图见 `mods\CoopFamily\README.md`。
> 从调研到 v1.1.2 的完整实施记录（含实测日志、每个 bug 的根因）：
> `docs\archive\家族婚姻-调研与实施记录.md`。

## 1. 一句话

给 Coop 联机加一套「家族 / 婚姻 / 生育」规则：同性/近亲婚姻、快捷求婚、多配偶、抢婚、
子女上限与入族、生育概率、快速成长、NPC 自主通婚。

**本模组只管机制，不管对话**：求婚选项的锚点/台词/置灰提示在 `mods\LivingCharacters\Dialogue\`，
本模组对外的唯一入口是 `DialogueApi.cs`（契约 v1：`LocalPlayer` / `CanOffer` / `BlockReason` /
`StartBarter` / `Describe`），对方用**反射**调用，两个模组之间没有项目引用。别再往本模组加对话。

## 2. Coop 侧的四个约束（决定了实现方式）

| 约束 | 后果 |
|---|---|
| 婚姻入口是 **barter**（交易），不是原版提亲 | 求婚要「进 barter 上下文」而不是调原版 `MarriageAction` |
| 恋爱是 Coop 自研、服务端权威 | 恋爱等级/门槛校验要挂在 Coop 的判定点上，不能只改原版模型 |
| 玩家↔玩家婚姻由 Coop 的 `PlayerMarriageModelPatches` 接管（prefix 返回 false） | **不能整模型替换 `DefaultMarriageModel`**，否则 Coop 的补丁永远不执行 |
| 客户端在 `MarriageAction.Apply` 上被 Coop 拦掉 | 补丁必须挂 `Apply`，`ApplyInternal` 在客户端根本执行不到 |

因此：补丁原版 `DefaultMarriageModel` 的六个成员（`FamilyMarriagePatches.cs`），
玩家↔玩家直接沿用 Coop 的结果 —— 它的 prefix 返回 false 后我们的 postfix **仍会执行**，
必须原样保留 `__result`，不要覆盖。

## 3. 多配偶的数据模型

硬约束：`Hero.Spouse` 只有一个槽位，setter 会把旧配偶塞进 `_exSpouses` 并清空反向指针。
所以采用**正妻占槽位 + 其余单向指针**：

```
玩家.Spouse      = 正妻（第一个娶的，正常双向）
其他妻子.Spouse  = 玩家（裸写 _spouse，绕开 setter，不污染 exSpouses）
```

好处：每个妻子都能直接复用原版怀孕链路（`PregnancyCampaignBehavior` 只认 `hero.Spouse`），
孩子父亲快照、家族归属、新生儿通知都不需要额外处理。

裸写只有 `Polygamy.SetSpouseRaw` 一个入口（`PolygamyPatches` 与 `Polygamy.Repair` 都走它）。

### 踩过的四个点

1. **锚点不能按参数先后判**：barter 固定是「被求婚方在前」，抢婚时第一个参数是新娘。
   规则在 `Polygamy.ChooseAnchor`：玩家方 > 男性一侧 > 已有配偶的一侧。
2. **丧偶必须在 `HeroKilledEvent` 里先 `Polygamy.DetachDeadSpouse`**：
   `KillCharacterAction` 派发事件之后才 `victim.Spouse = null`，那条 setter 会反向清掉存活一方的槽位。
3. **婚后修复的判定要读裸值**：服务端婚姻 barter 期间 `SpouseGatePrefix` 让 `Hero.get_Spouse` 全返回 null，
   而 `Polygamy.Repair` 就在 gate 内被调用 —— `ChooseAnchor` / `WivesOf` / `Repair` 内部一律读 `GetSpouseRaw`。
4. **postfix 要先验「两人确实互相指着」**：`MarriageAction.ApplyInternal` 第一行校验不过会 return，
   但 postfix 照样跑；不验就会给没结成婚的 NPC 凭空挂指针。

## 4. 规则生效范围

- **同性婚姻只对玩家参与的配对付效**（`FamilyRules.AllowsSameGenderPair`），NPC 之间永远不允许；
- 近亲婚姻（`allowRelatedMarriage`）对 NPC 也生效；
- 「这是不是玩家」一律走 `FamilyRules.IsPlayerHero / IsPlayerClan / PlayerHeroes / LocalPlayerHero`，
  底层是 `CoopPlayerBridge` 的玩家表，离线时退到存档 json。
  **不要用 `Hero.MainHero` 或 `Clan.PlayerClan`**：专用服务器上实测两者指向不同的人/一个早就不用的家族。

## 5. 客户端

- `ClientEncyclopediaPatch.cs`：百科家族栏把妾室补进去，关系显示「正妻 / 妾室」；
- `ClientPolygamyMirror.cs`：把 Coop 同步来的换配偶消息改成同一规则。回放前先比对服务端权威指针
  （`GetSpouseRaw`），收到 null（离婚/丧偶）就丢掉相关待修记录 —— 否则会「离婚 2 秒后又复合」；
- `ClientPolygamyPatches.cs`：放宽原版「玩家必须未婚」的对话条件、调情台词按「对面性别」选词、聘礼归零。

双端是**同一份 DLL**（单目标 `netstandard2.0`），客户端专属代码用 `if (Env.IsClient)` + try/catch 包住。

## 6. 配置

`CoopData\mod-config.json` 的 `familyRules` 段（键的完整列表见 `Config.cs`）。**这一段不随 Coop 同步**
（`ModConfigData` 把它当未知键），所以：

- **服务端那份是权威的**：能不能结婚、子女上限、生育概率都由它决定；
- 客户端那份只影响界面显示，读不到时用 `Config.CreatePermissiveClientDefaults()` 的宽松默认值，
  避免「只有主机能看到求婚」；
- `minRelationForMarriage` 只有**显式配置过**才生效（`RelationGateConfigured`）。

## 7. 日志与自检

日志 `Modules\CoopFamily\CoopFamily.log`（`COOPFAMILY_LOG_DIR` 可分流），每行带 `[S]`/`[C]` 角色标记。
「选项为什么是灰的」在 LivingCharacters 的日志（`[dlg]`），「机制为什么拒绝」在本模组的 `[api]` / 补丁日志。

- 服务端自检：`CoopData\CoopFamily.selftest`（`players` / `players:break` / `report` / `list:` / `marry:` / `名字:3`），
  除只读模式外都会改存档，**只能对着副本跑**；
- 离线自检：`tools\selftest-coopfamily-client.ps1`（百科两条补丁、`Hero.set_Spouse` 镜像、对话条件三条、
  服务端两组补丁、`DialogueApi` v1 契约与反射桥）。

## 8. 已知限制 / 未验证

- 对话效果仍是**本地执行**：服务端权威效果通道（`[ProtoContract]` 消息）还没做；
- 服务端上 `Hero.MainHero` / `Clan.PlayerClan` 不代表「当前玩家」—— 所有玩家判定走玩家表；
- 生育诊断（`[preg]` 日志）只读、不参与判定，排查完记得删 `CoopData\CoopFamily.preglog`；
- 多玩家同时在线时 NPC 自主通婚、子女上限的实际观感：未见专门的实测记录，以代码与 `familyRules` 为准。
