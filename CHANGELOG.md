# CHANGELOG

每个模组独立版本号，按模组分节。Tag：`<Mod>-vX.Y.Z`。

---

## CoopFamily

### 1.1.2 — 2026-11-23

整体 review 修掉 9 个 bug（服务端存档副本实测）。

**修复**

- 队友看不到「求婚」选项：`familyRules` 不随 Coop 同步（`ModConfigData.UnknownKeys`，
  `NetworkLoadModConfig` 只发 `modOptions`），客户端缺配置时用内置默认
  `minRelationForMarriage=50` 把选项挡掉了。现在客户端读不到自己的配置时使用
  「宽松显示默认值」，关系门槛只在显式配置过时生效，判定归服务端。
- 第二个玩家永远修不到多配偶指针：每日修复原来只修 `Hero.MainHero` + `Clan.PlayerClan`，
  而服务端上分别是 `Pacarios` / `Therycos`（实测）。改为按 Coop 玩家表遍历所有玩家英雄。
- 婚后家族归属、子女上限、「玩家家族」判断都改成按「这一对里的玩家方」推家族，
  不再用 `Clan.PlayerClan` 单点（否则玩家 B 结婚会把配偶搬进玩家 A 的家族）。
- 寡妇/鳏夫永远不能再婚：`IsSuitableForMarriage` 要求配偶 `IsAlive`，配偶已死但指针
  没清时直接判不合适；现在按丧偶处理。
- 客户端第一次结婚后原版求婚选项消失：客户端补丁原来按本机 `allowMultipleSpouses`
  决定装不装，配置缺失时就不装；现在恒装，条件里再判断。
- 配置来源会在同一进程内换文件（Coop 会改写 `BANNERLORD_USER_DIR` / `COOP_DATA_DIR`，
  实测加载前后指向不同目录）：第一次解析就把目录钉住。
- 日志只有 `HH:mm:ss`、服务端和客户端写同一个文件分不清：改成
  `MM-dd HH:mm:ss [S|C][LEVEL]`，求婚隐藏日志带双方名字与家族。
- 子女容量判定每天扫全部英雄上百万次：子女数按游戏日缓存。
- `VanillaChance` 在 `Clan == null` 时返回 0.1（每天 10%）改为 0；
  `Polygamy.Repair` 不再把"已改嫁"的正妻硬抢回来。

**诊断**

- 新增 `CoopFamily.selftest` 的 `players` / `players:break` 模式。
- 启动时打印 `playerState`（玩家表、玩家英雄、玩家家族、多配偶状态）。

### 1.1.1 — 2026-11-22

- 新增抢婚：`allowMarryMarriedTarget` 打开后可娶已婚女性，她搬进玩家家族，
  原配降级为前夫并按 `exHusbandRelationPenalty` 掉关系。
- 修复服务端"玩家英雄"识别（原来只认 `Hero.MainHero`）→ 查 Coop 玩家表 + 存档 json 兜底。
- 管理器「模组配置」新增"抢婚关系惩罚"。

### 1.1.0 — 2026-11-22

- 多配偶（后宫）可用：已婚玩家可继续求爱、求婚、结婚。
- 打通 Harmony：可补丁 Coop 自己的恋爱/婚姻校验（复用 Coop 已加载的 0Harmony）。
- 工程改双目标：服务器 `net6.0`（编译期引用 0Harmony），客户端 `netstandard2.0`（反射调用）。
- 新增求婚/抢婚自检（`CoopFamily.selftest`）。

### 1.0.0 — 2026-11-22

首个版本：同性/近亲婚姻开关、结婚年龄、好感度门槛、配偶入玩家家族、NPC 每日通婚、
子女上限与入族、生育年龄/孕期/死亡率/双胞胎/性别比、快速成长、模型替换式注入。

---

## XpMultiplier

### 1.0.0 — 2026-11-22

- 英雄技能经验、兵种经验、升级速度三个独立倍率。
- `player_only` 可只加速自己家族。
- 通过替换 `GameModel` 生效（无 Harmony 依赖），单 DLL 同时用于客户端/服务端。
