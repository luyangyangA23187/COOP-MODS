# MultipleFix 功能文档

这些文档与 `Features` 源码目录一一对应，均按**现行实现**维护。
安装、完整配置示例、构建与通用排障见 [模组 README](../README.md)。

| 源码分类 | 功能 | 文档 |
|---|---|---|
| `Features\Progression` / `Client\CharacterScreen` | 技能经验、兵种经验、升级速度、最低学习效率、技能精通与角色界面提醒 | [成长](成长.md) |
| `Features\Items` | 物品与词缀的正版对象归一 | [物品](物品.md) |
| `Features\Clan` | 新建家族部队补兵、就近征兵、不捐兵、不被 NPC 军团征召 | [家族部队](家族部队.md) |
| `Features\Companion` | 跟同部队的家族成员对话，派人去别国招兵并按距离算往返时间 | [代征兵](代征兵.md) |
| `Features\Kingdom` | 雇佣兵建军团、围城中参与王国决策 | [王国](王国.md) |
| `Features\Battle` | 战场人数、原生 Agent 容量、坐骑预算、原生/托管性能优化与 host 无人马清理 | [战斗](战斗.md) |
| `Features\Equipment` | 队伍界面换装、COOP 基线修正与装备防吞 | [装备](装备.md) |
| `Features\ClanPanel` | 家族页改外观与洗点 | [家族界面](家族界面.md) |

文档中的源码路径相对 `mods\MultipleFix\`；`tools\` 与 `libs\` 路径相对仓库根目录。
物品归一和装备防吞是恒开的数据安全机制，其余玩家可选功能的配置键以 `Config.cs` 与管理器 schema 为准。
