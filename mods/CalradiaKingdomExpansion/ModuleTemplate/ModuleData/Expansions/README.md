# ModuleData 扩展槽位（Expansions）

本目录用于后续接入**原版兵种修改与原王国新增兵种**（例如旧版的 `t6_noble`、`commoner_troops`、`noble_troops`、`new_spear_troops`、`battania_noble_troops` 及其配套物品 XML/XSLT），与罗多克/亚马逊核心数据隔离。

## 接入约定

1. 数据文件放入 `ModuleTemplate\ModuleData\Expansions\<子包名>\`。
2. 在 `ModuleTemplate\SubModule.xml` 末尾的「扩展槽位」注释下追加 `<XmlNode>`，路径写 `Expansions/<子包名>/<无后缀文件名>`。
3. 修改原版兵种优先用 `.xslt` 差量变换（保留战帆海军升级树与 `Mariner` 技能），不要整行覆盖原版 `<NPCCharacter>`。
4. 如需配套运行时逻辑，实现 `src\Features\Extensions\ICkeExtension.cs` 并在 `CkeExtensions.All` 中登记。
5. 每次新增或修改后运行 `tools\selftest-cke-schema.ps1` 确认全量校验通过。
