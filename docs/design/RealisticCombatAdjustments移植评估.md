# Realistic Combat Adjustments 移植评估

## 结论

- **能一起用，但要拆成两半**：数据部分（`CoreParameters` 覆写）现成可用；代码部分（长杆刺击对盾/对兵器格挡的破防）要重写进 `CoopBattleImmersion`，原 DLL 不搬。
- **不需要新的同步消息**：伤害仍由攻击方客户端算、走 Coop 既有的 `BattleDamageData`。只有「被破防」这个状态不在消息里，受害方客户端的盾牌表现可能不一致。
- **与 RCM 叠加有真实冲突点**：RCM 的伤害分支只看 `AttackBlockedWithShield`，不看破防状态，破防后可能仍按盾牌吸收计算。两者同开必须先实测这一条。

## 对象

| 项 | 值 |
|---|---|
| 模块 id / 版本 | `RealisticCombatAdjustments` / `v1.2.5` |
| DLL | `RealisticCombatAdjustments.dll`（引用面只有 `0Harmony 2.4.2.0` + `TaleWorlds.MountAndBlade/Core/Library`） |
| 补丁 | 1 个：`MissionCombatMechanicsHelper.GetDefendCollisionResults` 后置，写 `crushedThrough` |
| 数据 | `Xmls` 只声明 1 项：`CoreParameters` → `realistic_managed_core_parameters.xml`（72 项里改 37 项） |
| 未使用 | `realistic_combat_parameters.xml` / `realistic_native_parameters.xml` / `realistic_axe_grip.xml` 都不在 `Xmls` 里，不参与加载 |

补丁逻辑：刺击（`StrikeType == 1`，定义在 `TaleWorlds.Core`）且碰撞结果是 `Blocked`（`CombatCollisionResult` 的 3）时，攻击方武器是长杆类（`WeaponClass` 9/10/11/23）就按 100% 破防（防御方盾是 29 类则 50%）；若防御方副手没有盾（兵器格挡）则**一律**破防。

核心参数代表值：挥砍速度上限 0.84→0.70、重击动量 1.15→1.85、非枪尖刺击伤害 0.15→1.15、手臂命中（挥）0.15→1.0、手臂命中（刺）0.15→0.02、防御方 stun 上限 0.8→1.2。

## 判据

| 编号 | 判据 | 依据 |
|---|---|---|
| C1 | 补丁目标在 1.5.7 存在且签名一致 | `MissionCombatMechanicsHelper.cs:239`，`internal static`，14 个参数（含 `ref bool crushedThrough, ref bool chamber`） |
| C2 | 该方法确实被执行 | 由 `[MBCallback(null, true)]` 的 `Mission.GetDefendCollisionResults`（`Mission.cs:6589`）转调；托管侧无调用者是正常的，原生按名字回调 |
| C3 | 不需要额外 Harmony 副本 | Coop 自带 `0Harmony.dll` 是 2.4.2.0，与本 DLL 的引用版本一致 |
| C4 | 服务端会加载它 | 无 `DedicatedServerType=none`；Coop v0.1.9 的 `ModuleValidator` 要求客户端模块在服务端清单里，故必须装服务端并写进 `modules` |
| C5 | `CoreParameters` 不撞车 | 我们 6 个模组与 RCM 都没声明该 id；同一时刻只能有一个模块覆写它 |
| C6 | 判定有随机性且两端各算一次 | 补丁用 `new Random()`；该方法在 `MeleeHitCallback` 之前、Coop 未做 gating → 攻击方与受害方客户端各掷一次，结论可能不同 |
| C7 | 破防状态不同步 | `BattleCollisionData`（`BattleDamageData.cs`）有 `AttackBlockedWithShield`、`CollisionResult`、`IsShieldBroken`，没有 `CrushThroughState` |

## 功能矩阵

| 功能 | 谁计算 | 迁移方式 | 备注 |
|---|---|---|---|
| 长杆刺击 vs 盾牌格挡 | 攻击方客户端 | 搬进 `CoopBattleImmersion`，新开关 | 100%（29 类盾 50%） |
| 长杆刺击 vs 兵器格挡 | 攻击方客户端 | 同上，单独开关，默认关 | 原版无此规则，很激进 |
| 37 项核心参数 | 全局数据 | 独立双端数据文件 | 影响挥速、动量、stun、气动摩擦、手臂伤害 |
| 其余 3 个 XML | — | 不迁 | 不参与加载 |

## 落地

1. **数据**：直接装 RCA 模块（双端同目录 `Modules\RealisticCombatAdjustments\`，`v1.2.5`，Id `RealisticCombatAdjustments`），
   服务的 `server-config.json` 的 `modules` 里也列它。它的 DLL 在服务端只多一个永不执行的 `GetDefendCollisionResults` 补丁。
   已冒烟：服务端带它与我们的 10 个模块加载到 `Server listening on UDP`，日志无加载错误。
   不把核心参数复制进 `CoopBattleImmersion`——那样会变成强制生效、没法按配置关。
2. **代码**：`mods\CoopBattleImmersion\Combat\SpearCrushFeature.cs`，`HarmonyHost` 挂 `GetDefendCollisionResults` 后置，
   默认关。键是 `spear_crush_enabled`、`spear_crush_vs_weapon_block`、`spear_crush_shield_chance`、
   `spear_crush_large_shield_chance`。`spear_crush_vs_weapon_block` 单独成键，是因为「打穿兵器格挡」比「打穿盾格挡」更容易出问题
   （本作有 `Parried`/`ChamberBlocked` 两条独立判定，格挡成功却穿透会让动作反馈对不上）。
3. **确定性**：掷点用 FNV-1a 哈希（双方 `Character.StringId` + 量化的 `attackProgress`），不用 `new Random()`，
   两端对同一击结论一致。
4. **同步**：没有加消息。`BattleCollisionData` 里没有破防字段，受害端只收伤害与盾牌损耗；破防的动作表现以攻击方客户端为准。
   待实测：破防时受害方动画、以及 RCM 同开时伤害有没有被盾牌分支吃掉。

## 风险

- RCM 的盾牌分支只看 `AttackBlockedWithShield`（`DamageCalculationPatch.cs:556` 起），破防后是否仍按吸收算没有验证过，破防效果可能被吃掉。
- 覆写 `CoreParameters` 会与将来任何同类模组互斥，先装者先赢（取决于加载顺序）。
- RCA 与 `CoopBattleImmersion` 都后置在同一个方法上；两边都改 `crushedThrough` 时后者（按加载顺序）说了算，只开一个即可。
