# 管理器增强（新 tab + 汉化重放）

目标：**Coop 更新后，我们的配置界面和汉化还能继续用，而且尽量不改人家的东西。**

早期做法（直接替换 `dist\assets\index-<哈希>.js` 等文件，已被本方案取代）
并用 SHA256 精确校验版本——Coop 一更新，文件名变了、校验也必然失败，只能等新补丁。
这套改成两个互相独立的部分：

| 部分 | 做法 | Coop 更新后 |
|---|---|---|
| **配置界面** | 在 `index.html` 加一行引我们自己的脚本，在导航里加一个**新 tab**，面板自己画；读写走我们自己的 IPC | 重跑一次 `apply.ps1`（幂等，只加/查那一行和两个追加块） |
| **汉化** | 不再整份替换，改成「字典 → 对当前构建做 UI 文案替换 + 指令目录按 id 合并」 | 跑一次 `zh-apply.ps1 -Apply`，未命中的词条会列清单 |

两部分都不改 Coop 的页面代码（React 组件、样式、路由）。`apply.ps1 -Remove` 可以把注入逐字节还原（`*.bak-coopmods` 备份）。

## 注入点（都靠固定文件名，不靠哈希/锚点）

```
resources\app\dist\index.html          末尾加两个 <script>（coop-mods-schema.js / coop-mods.js）
resources\app\dist-electron\index.mjs  末尾追加 preload 桥：window.coopMods
resources\app\dist-electron\index.js   末尾追加主进程 IPC：coopmods:load / save / openDir / log
```

- 主进程那段用 `(async function(){ ... })()` 包着，文件按 CJS 还是 ESM 解析都能跑，不依赖 top-level await；
- 注入失败只会 `console.error`，不会阻止管理器启动；
- 页面脚本找不到 bridge/schema 时静默退出，管理器照旧。

## 新 tab 做了什么

- 左侧导航追加「模组」（找不到导航就退化成右下角浮动按钮；React 重渲染把它冲掉会自动补回）；
- 面板按模组页签切换，页签使用短名称；字段来自 `schema.json`（`familyRules` / `multipleFix` / `affixLoot` / `livingCharacters` / `battleImmersion` / `hoi`）。原 `warCouncil` 已并入 `livingCharacters`，旧段只做兼容读取与首次值映射；
  MultipleFix 使用 `pages` 配置 6 个内部功能页签（成长 / 家族 / 王国 / 战斗 / 角色 / 排障），每组用 `page` 归属当前页；常用项直接展示，`advanced: true` 的组收进当前页独立的“高级设置（一般不用动）”，不再一页堆放全部配置。CoopFamily、AffixLoot、LivingCharacters 与 BattleImmersion 首页只显示核心玩法，高级项同样按类别折叠；HOI 只有开关和音量两项，直接展示；
- 读取/保存 `CoopData\mod-config.json` 的这几个段：
  - 我们自己的 IPC 直接读写文件，**不经过** Coop 的 `mod-config:save`（它只认 difficulty/modOptions，会把我们的段丢掉）；
  - 写入是 JSONC 安全的：注释保留、只替换/插入上面列出的模组配置段，写前自检 JSON 合法性；
  - 保存前自动备份 `mod-config.json.bak-coopmods`（仅第一次）；
  - 段清单是**写死**的：`main-append.js` 顶部的 `__CM_SECTIONS`（读/写）和 `coop-mods.js` 里 `loadInto()` 的
    `mergedValues(...)`（初次渲染）两处都要加，只加 schema 字段不会生效。
  - `hoi` 段额外有 `range` 滑块和「试听当前音量」按钮；`apply.ps1` 会把
    `mods\HOI\ModuleTemplate\ModuleSounds\declare_war_source.wav` 拷成
    `dist\hoi-declare-war.wav` 供页面直接播放。
  - **改了 `main-append.js` 必须 `-Remove` 再 `apply`**：注入是幂等的（认 `coop-mods:begin` 标记），
    已注入时不会重写主进程那段，只换 `dist\` 里的两个 js。

## 汉化重放

字典在 `zh/`：`renderer.json`（页面 434 条）、`main.json`（主进程 72 条）、
`commands.json`（作弊指令 400 条）、`categories.json`。

```powershell
powershell -File tools\manager\zh-apply.ps1            # 只检查
powershell -File tools\manager\zh-apply.ps1 -Apply     # 写入（备份 *.bak-zh）
powershell -File tools\manager\zh-apply.ps1 -Revert    # 还原
```

处理：

1. `dist\assets\index-*.js` —— 按字典替换界面文案；
2. `dist-electron\index.js` —— 主进程文案；
3. `dist\assets\index-*.css` —— 4 个 `--font-*` 变量补中文字体回退；
4. `resources\commands.json` —— 按命令 id 合并标题/说明/参数说明（新指令保持英文并列清单）。

### 安全策略（重要）

直接按字典全文替换会坏功能，实测踩到两处：

```
Del:`Delete`, 46:`Delete`      ← React 键盘映射表，被译成「删除」后按键识别失效
value:`Realistic`              ← 难度枚举的存储值，被译成「写实」后读不到原值
```

所以默认是 **safe 模式**：字面量前面必须是
`children:` / `label:` / `title:` / `placeholder:` / `description:` / `text:` /
`summary:` / `tooltip:` / `message:` / `caption:` / `hint:` / `note:` 这类 UI 属性才替换。
短词（<8 字符且无空格）尤其严格。代价是更新后可能有英文残留，`out\zh-missed-*.txt` 会列出没命中的词条。

`--aggressive` 模式允许长词出现在任意位置（覆盖更全，但上面那类风险自负）。

## 测试

```powershell
node tools\manager\selftest.js         # 替换器：UI 属性/枚举值/键盘映射/属性名/幂等
node tools\manager\selftest-jsonc.js   # JSONC 定位与写入（含对真实 mod-config.json 的只读演练）
```

已验证：

- 注入 → 语法检查（main/preload/页面脚本）→ `-Remove` → 三个文件与注入前**逐字节一致**；
- `replaceLiterals` 与配置分组共 11 组断言：枚举值、键盘映射、属性名不动，UI 文案替换，重复执行幂等；所有模组分组无遗漏、无重复，首页核心项数量受控，高级项默认折叠；MultipleFix 的 6 个功能页签、24 个字段归属、各页核心项数量与高级项归属均有断言，独立 WarCouncil 页已移除；
- JSONC 写入：已有段替换、缺段插入、注释保留、写后 JSON 合法、重复写幂等；
- 对当前已汉化的管理器副本跑一遍 safe 模式：**0 处改动**（不会把已汉化的内容再改坏）。

## Coop 更新后的操作

```powershell
# 1) 配置 tab（幂等）
powershell -File tools\manager\apply.ps1
# 2) 汉化（先 check，再 apply）
powershell -File tools\manager\zh-apply.ps1
powershell -File tools\manager\zh-apply.ps1 -Apply
# 3) 完全退出管理器再启动
```

## 已知限制

- safe 模式下，更新后新增/改写的短文案可能保持英文（清单在 `out\`）；
- `zh-renderer.json` 里的 `chunks`（组合式文案，如 `共 {N} 分钟`）暂未处理；
- 管理器若大改结构（换 React 版本/换导航布局），新 tab 的入口会退化成浮动按钮，但功能仍在；
- 想完全零注入，可改成启动器 `.cmd` 设 `NODE_OPTIONS=--require <hook>`（待验证 Electron 44 支持），
  这样 `index.html` 都不用动。
