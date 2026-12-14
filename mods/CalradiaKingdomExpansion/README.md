# CalradiaKingdomExpansion（卡拉迪亚王国拓展）

将罗多克（`rhodok`）与亚马逊（`amazonian`）物理合并为单一模组，适配 Bannerlord v1.5.7（含 War Sails）与 Coop v0.1.9。

| 项 | 值 |
|---|---|
| 模块 ID / 版本 | `CalradiaKingdomExpansion` / `v0.1.0` |
| 目标框架 | `netstandard2.0`（双端同 DLL，通过 `CoopBridge.Env` 运行时分端） |
| 外部资产库 | `coop-assets\CalradiaKingdomExpansion\`（部署时挂目录联接，不进 `stage`） |

## 架构分层

```text
src/
├─ SubModule.cs                        # 入口：Log/Env/Session、分端装配与扩展点调度
├─ Client/
│  ├─ CkeSpriteLoader.cs               # 显式加载 Mod SpriteCategory（走反射，无客户端 DLL 硬引用）
│  ├─ CkeCharacterCreationBehavior.cs  # 罗多克 + 亚马逊创角文化与叙事选项
│  ├─ CkeCharacterCreationGuards.cs    # 创角马匹/装备空安全与非人模型生成防护
│  └─ CkeCustomBattlePatches.cs        # 陆战/海战自定义战斗阵营、指挥官、默认兵种与罗多克战船
├─ World/
│  ├─ CkeWorldBehavior.cs              # 单机/联机权威端：罗多克文化/要人/船体/商队/升级链 + 亚马逊同伴
│  └─ CkeRhodokPatches.cs              # 投石索归类修正 + 罗多克对话气氛回落
├─ Extensions/
│  └─ ICkeExtension.cs                 # 扩展接口（预留给原版兵种修改/新增兵种逻辑）
└─ Server/
   ├─ MapExtents.cs
   └─ ServerMapPatches.cs              # 服务端改读 Main_map_ds 并改写扩张地图边界
```

## 原版兵种修改与新增兵种扩展（`ModuleData\Expansions\VanillaTroops\`）

已按扩展槽位接入 YBKZ 兵种改动（均走空壳 XML + 同名 `.xslt` 差量变换，保留 1.5.7 战帆海军枝与 `Mariner` 技能）：
- `t6_noble`（+ `t6_noble_items` / `FLSQQ`）：7 个原版 T6 贵族兵装备替换
- `commoner_troops`（+ `commoner_items` / 6 武器 + `yddcjj`）：278 个原版普通兵装备/技能差量
- `new_spear_troops`（+ `new_spear_items` / `DGYZF`）：15 个新增持矛步兵（6 文化精英民兵 + 帝国长枪线 + 劫匪长枪线）
- `battania_noble_troops`：4 个巴旦名门骑手线
- `noble_troops`（+ `noble_new_items` / `HYYYD`）：12 个阿塞莱/库赛特/诺德/斯特吉亚贵族支线

后续再加其他子包时，数据放 `ModuleTemplate\ModuleData\Expansions\<子包名>\` 并挂进 `SubModule.xml`；配套代码实现 `ICkeExtension` 并在 `CkeExtensions.All` 登记。

## 构建、校验与部署

```powershell
$env:BANNERLORD_DIR = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord'
powershell -NoProfile -ExecutionPolicy Bypass -File 'mods\CalradiaKingdomExpansion\build.ps1'
powershell -NoProfile -ExecutionPolicy Bypass -File 'tools\selftest-cke-schema.ps1' -GameRoot $env:BANNERLORD_DIR
powershell -NoProfile -ExecutionPolicy Bypass -File 'mods\CalradiaKingdomExpansion\install.ps1' -Target both
```

## 约束与已知限制

- 客户端资产必须走 `AssetPackages\*.tpac`，**不得**挂 `AssetSources\` 或 `RuntimeDataCache\`。
- 服务端仅部署 `bin` + `ModuleData`（不含 `DistanceCaches`）+ `SceneObj`；带客户端资源目录或 `DistanceCaches` 会导致服务端原生崩溃。
- 亚马逊战帆海战部队/港口与上游罗多克战斗数值（长枪/神射手）尚未迁入，当前优先保障单机基础流程完整。
