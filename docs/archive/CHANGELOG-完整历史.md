# CHANGELOG 完整历史（归档）

> 这是 2026-11-30 文档重建时从 `coop-mods\CHANGELOG.md` 整体搬过来的全部历史条目，内容未改动。
> 现行的 `coop-mods\CHANGELOG.md` 只保留最近 2–3 个版本，**新条目写在那份里**。

> 阅读时注意：文中提到的路径/文件名/编译目标以当时的代码为准。例如「双目标 net6.0 / netstandard2.0」
> 在 2026-11-30 全仓重构后已统一为单目标 `netstandard2.0`（见 `docs\design\中间层规范.md`）。

---

# CHANGELOG

每个模组独立版本号，按模组分节。Tag：`<Mod>-vX.Y.Z`。

---

## AffixLoot

### 未发布 — 练兵经验 / 战利品数量 / 战利品品质上限放宽到 +200%

- `CampaignBonus.Capped()` 里这三项从 `1.00` 改成 `2.00`（其余字段不动）。满配 12 槽（4 件护甲 + 战旗）
  大约能堆到 +130%~+200%，旧的 +100% 会先撞顶。
- `+200%` 就是原值 **3 倍**（`ModelMath.Scale` 是 `result += result * percent`，战利品数量是 `result *= 1 + percent`）。
- 实测：`Capped()` 反射调用 9.0 → 2；`selftest-affixloot.ps1` 通过（它只锁了队伍上限 250）。

### 未发布 — 附魔台 / 组合词缀（模块版本仍是 0.2.0，要发版再 bump）

- **战旗可以附魔了**（原版 `Type="Banner"` 的东西）。以前它既不在投放面、也不在附魔列表里：
  原版 `banners.xml` 里战旗**没有 `modifier_group`**，`FallbackGroup` 返回 null，`CanAffix` 也把
  `Banner` 写在排除名单里。现在新增了一个逻辑组 `banner`：
  - 6 条**只出战役数值**的词缀：号令（士气 +3）/ 疾风（队伍移速 +3%）/ 劫掠（战利品数量 +6%）/
    操练（练兵经验 +6%）/ 军威（声望 +4%）/ 死战（兵员存活 +3%）。
    战旗不参与攻击/护甲/耐久计算，写 `damage`/`armor` 只会变成空词缀，所以
    `gen-modifiers.ps1` 里 `allowedStats['banner'] = @()` 会在构建期直接拦。
  - 战旗在武器的装备位上，所以这 6 条走 `AffixTotals` 的 B 层汇总，附完魔穿回去就生效。
  - **只手动附魔**：`CanAffix` 仍然挡掉 `Banner`，商店/战利品/锻造/敌人装备都不会往战旗上生词缀。
  - **不新增游戏数据**：战旗 modifier 的 `modifier_group` 引用原版那个没有任何物品在用的
    `ItemModifierGroup.companion`（`gen-modifiers.ps1` 的 `$groupAlias`，`selftest` 里有一份同样的表，
    两边必须一致）。这样不用往 ModuleData 里加 `ItemModifierGroups`，也就不存在"组没注册成功
    导致整张词缀表加载失败"的风险。
  - 全表 9969 → **10049** 条（63 条词缀 / 20 个物品组），老存档 id 不受影响。

- **附魔台加「一键分解全部」**：把背包里**所有**带词缀的装备一次拆光（叠放的按件数算），
  不用再一件一件勾。做法是新的操作码 `op=4`——消息里**不带物品清单**，客户端只发一句
  「把我的全拆了」，服务端 `EnchantLogic.DisenchantAll` 自己扫玩家背包再执行（Coop 的
  `ItemRosterPatch` 照常广播），所以几百件也不会把消息撑大、也不会漏。
  单机走同一份逻辑。点之前有一个 `InformationManager.ShowInquiry` 确认框（「全部拆掉」/「取消」），
  里面写明共多少件。
  位置：`town`/`castle` →「去附魔台」菜单里，「分解词缀装备」下面第二项。
  **为什么不做成弹窗里并排两个按钮**：原版 `MultiSelectionQueryPopUp.xml` 只有一个底部按钮
  （另一个是右上角那个 X，没文字位），要用并排按钮只能自绘 Gauntlet 页面，本模组一直刻意不做。

- **修：背包东西一多，分解/附魔列表只显示前 60 件**。`ShowDisenchant` 与 `ShowEnchant`
  的循环里写死了 `elements.Count < 60`，超出的词缀装备既不显示也选不到，看起来像"东西没列全"。
  现在整包都列；一次可选数量从 `Math.Min(30, n)` 放开到列表长度；两个列表都打开了原版搜索框
  （`MultiSelectionInquiryData` 最后一个参数 `isSeachAvailable`）。
  日志会打一行「列出 N 种词缀装备（整包扫描，M 个格子）」，方便对着看有没有漏。

- **档位倍率改成 1 / 1.5 / 3 / 5**（`affix_defs.xml` 的 `Rarity.scale`；原来是 1.0 / 1.7 / 2.8 / 4.5）。
  史诗略微回落（1.7→1.5），传说与神话抬上去，曲线更陡。售价倍率（1.3 / 1.9 / 3.1 / 5.0）没动。
  物品数值与战役数值都吃这条曲线，所以 `affix_modifiers.xml` 里的数值全部重算（id 不变，
  老存档里的词缀照旧，只是数值跟着变）。神话五条的极值随之变成
  伤害 +95 / 护甲 +75 / 耐久 +300 / 弹药 +70 / 攻速 +45 / 弹速 +40。

- **「统御」的队伍上限改成 1 / 5 / 10 / 25**（`affix_defs.xml` 的 `party_size` 写
  `"1,5,10,25"`，按档位取绝对值，**不走**档位倍率曲线——那条曲线算不出这种阶梯）。
  为此 `AffixDefinition` 新增 `PartySizeTiers` + `BonusAt(rarity)`：解析时见到逗号就按档位表处理，
  求和与 tooltip 都走 `BonusAt`，保证"看到的"和"生效的"是同一个数。
  `CampaignBonus.Capped()` 的队伍上限从 80 抬到 **250**（基础值 1 的时候 80 永远碰不到；
  现在一件神话是 25，五个甲位 + 马具全神话是 150，250 这条线暂时只是保险丝）。
  `selftest-affixloot.ps1` 第 7 节把四档 tooltip 文案与上限 500→250 钉住。

- **修：tooltip 里的战役数值没有按档位放大**。`AffixDefinition.BuildTooltipLines` 与
  `Client\ItemDescriptionPatch` 都直接读 `AffixDefinition.Bonus` 的**基础值**，所以神话装备的
  提示框里写「队伍上限 +1」、实际生效却是 `1 × 档位倍率`（四舍五入 5）。现在两处都改走
  `BonusAt(rarity)`，组合词缀也改成**先累加再取整**（以前逐条 AppendLines，
  两条同字段会出行两遍、各自四舍五入）。

- **附魔台对话框加了悬停预览**（新 `Core\ItemPreview.cs`）。以前列表里只有「稀有的练骑强化缠裹包头巾」
  这种词缀和本体拼起来的长名字，光看名字判断不出是什么东西。现在每一行：
  - **行首挂物品图标**：`InquiryElement.ImageIdentifier` 填 `ItemImageIdentifier(item)`——
    prefab（`MultiSelectionQueryPopUp.xml`）里本来就有 `ImageIdentifierWidget` 这个位置，不用自绘控件；
  - **鼠标悬停弹多行预览**：填 `InquiryElement.Hint`（prefab 里是 `HintWidget`）：
    基础物品名（去掉词缀前缀的本体）、类型、关键数值（护甲/挥砍/刺击/远程伤害/弹药，
    带词缀增量，例如「护甲(头) 26（+3）」）、词缀列表与每条的具体数值、基础价值与重量，
    最后一行写这一行要做什么（「拆成：稀有宝石 ×1」「可附魔词缀 8 条」）。
    数值全走 `EquipmentElement.GetModified*`（已含当前词缀），跟人物界面同一口径。
  - 分解 / 选装备 / 选宝石三处都换上了图标与预览；「选词缀」那处的提示也改成每条数值一行。

- **修：联机附魔台「客户端说已提交、服务端毫无反应」**。根因是把消息处理器写成**静态方法**再去
  `MessageBroker.Instance.Subscribe(...)`：Coop 的 `WeakDelegate` 用
  `new WeakReference(delegate.Target)` 存订阅者，而静态方法组的 `Target` 是 `null` →
  `IsAlive == false` → `Publish` 第一行就把这条当「死订阅」删掉（`Invoke` 也在 `Target == null` 时直接返回）。
  实测（拿部署的 `Common.dll` 直接验，不启动游戏）：静态订阅 `IsAlive=False`、回调不执行；
  实例订阅 `IsAlive=True`、回调正常。现在处理器改成 `Handlers` 的**实例方法**，
  再用静态字段 + `KeepAlive` 列表双重持有。顺带修掉三个隐患：
  - `Send` 之前把「`SendAll` 没抛异常」当成「发出去了」，而 Coop 的 `SendAll` 在 **0 个已连接对端**时
    是**静默丢弃**的 → 现在发送前先数 `NetManager.ConnectedPeerList`，0 就明确返回失败并写日志；
  - 缓存的 `INetwork` 永久不刷新 → Coop 每个会话重建容器（退出时 `ContainerProvider.Clear()`），
    重连后旧 `CoopClient` 是个已经 `Stop()` 的死对象；现在每次重解，对象换了会打一行日志；
  - 回执在**网络线程**上直接弹提示 → 现在走 `GameThread.RunSafe` 回游戏线程。
- **诊断探针修正**：`MessagePacket.Data` 是公开**字段**不是属性，之前用 `GetProperty("Data")` 取
  永远是 `null`，于是探针读不到 typeId、一律静默返回——看起来就像「包里从没出现我们的消息」，
  把整个排查带偏了。另外 Coop 的小消息走**聚合包**、不经过 `HandlePacket`；探针改为挂
  `MessagePacketHandler.PublishEvent`（聚合包和裸包都要过它），并保留 `SendAll` 的对端数观测。
- **稀有度压回 4 档**：稀有(蓝 #4A90FF) / 史诗(紫 #A855F7) / 传说(橙 #F59E0B) / 神话(红 #EF4444)，
  数值缩放 1.0 / 1.5 / 3.0 / 5.0（2026-11-29 又调过一次，见上），售价 1.3 / 1.9 / 3.1 / 5.0，权重 200 / 45 / 6 / 0.5。
  无词条不染色。物品名前缀从「蓝色的」这类色名改成档位词（「稀有的锋锐长剑」）。
- **表反而变大了**：稀有度减半省下的空间用来扩内容——新增 7 条词缀（弓弩/箭矢/投掷/盾各补到 5 条），
  护甲附魔池从 8 条放宽到 12 条，`pick` 改为 2/3/4/5。
  合计 **820 条单条 + 9149 条组合 = 9969 条静态 `ItemModifier`**（约 3.1 MB，原 1.5 MB）。
- **组合词缀**：`affix_defs.xml` 新增 `Rarity.pick`（该档叠几条）和 `Affix.pool`
  （`pool="0"` = 不进附魔池），`gen-modifiers.ps1` 在此基础上**枚举出全部组合**写进静态表：
  id `al_c_<物品组>_r<档>_<词缀1>_<词缀2>…`，词缀顺序固定按 defs 里的先后。
  为什么枚举而不是运行时拼：见 0.2.0 那条「运行时绝不 new ItemModifier」。
  护甲 5 个组各 24 条词缀，`C(24,5)=42504` 会爆表，所以护甲池用 `pool="0"` 压到 12 条
  （其余 12 条只能靠掉落/升档拿到）。
- **组合数值封顶**：各词缀数值相加后乘档位倍率，再按字段封顶（伤害 50 / 攻速 12 / 弹速 20 /
  护甲 25 / 耐久 250 / 弹药 20，马的四项倍率封 1.60）——不封顶的话神话 5 条叠起来是 +100 伤害。
- **运行时**：`AffixIds` 增加组合 id 的拼装/解析（`BuildCombo` / `TryParseCombo` / `IsCombo`，
  单条 `TryParse` 显式拒绝组合 id）；`AffixCatalog` 增加 `GetPool` / `GetComboModifier` /
  `TryAffixCombo` / `TryIdentifyAll`；`AffixTotals` 现在会把组合里的**每一条**词缀的战役数值
  各按档位缩放后累加。
- **附魔台**（新 `EnchantBehavior`）：`town`/`castle` 菜单多一项「去附魔台」→ 四个选项
  （分解词缀装备 / 合成宝石 / 附魔装备 / 离开），一律走原版多选对话框，不做自绘 Gauntlet 页面。
  - 分解：勾带词缀的装备 → 拆成同档宝石（每件 `enchant_disenchant_yield` 颗）。
  - 合成：每 `enchant_upgrade_ratio`（默认 3）颗同档宝石合 1 颗高一档，一次把够数的都合掉。
  - 附魔：选装备 → 选宝石档 → 从该组附魔池里选 `pick` 条词缀 → 换掉 modifier（覆盖旧词缀）。
- **材料是 4 个真物品**：`ModuleData\affix_items.xml` 的 `al_gem_1..4`（`Type="Goods"`）。
  材料放 `CampaignBehavior` 字段里 Coop 不会同步，放物品栏则天然走 roster delta，
  所以拆解/合成/附魔全是 `ItemRoster` 增删，**零自定义网络代码**。
- **启动抽查**：`AffixCatalog.ProbeRuntime()` 在战役初始化后查一遍 4 颗宝石和 19 个组最高档的组合
  modifier，日志 `[probe] 静态表抽查：宝石物品 4/4，最高档组合 modifier 19/19`。
- **配置**新增 `enchant_enabled` / `enchant_cost_gems`(2) / `enchant_upgrade_ratio`(3) /
  `enchant_disenchant_yield`(1)，管理器 schema 的 `affixLoot` 段同步加了这 4 项（29 项）。
- **自检**：`tools\selftest-affixloot.ps1` 改成按 defs **独立推算**应有 id 集合再逐条比对
  （不是只比数量），并校验组合 id 解析、数值上限、`GetPool` 顺序、4 颗宝石。
- **去掉组合数值封顶**。之前 5 条词缀叠加会按字段夹到伤害 50 / 护甲 25 / 耐久 250 等，导致
  "多叠一条看不出提升"。现在就是单纯相加 × 档位倍率，不再夹。当前极值（神话五条）：
  伤害 +95（剑）、护甲 +75（板甲）、耐久 +300（盾）、弹药 +70（箭）、攻速 +45（剑）、弹速 +40（弓）
  （倍率改成 1/1.5/3/5 之后重算过）。
  要调强弱请改 `affix_defs.xml` 的基础值或档位 `scale`，别在生成脚本里加暗杠。
- **联机补份额也吃流氓习气**。原版把「战利品份额」的加成放在 `GetLootItemChancesForWinnerParties`
  里（`RogueryLootBonus` 每点 +0.25%、`RogueExtraordinaire` 史诗特长、`KnowHow` 打商队/村民 ×(1+特长)），
  而 Coop 下玩家 `ContributionToBattle=0` 时我们走的是"按人数补份额"的分支，绕过了那个方法，
  等于这份加成凭空消失。现在补的权重会乘上同一个系数（直接调原版 `SkillHelper` / `PerkHelper`，
  不自己重算公式）；读取失败退回 1.0，不影响原版路径。
- **联机附魔台改为服务端权威**。实测确认客户端直接改 `MobileParty.ItemRoster` 不会被 Coop 同步
  （`ItemRosterPatch` 对已注册 roster 在客户端只改本机、postfix 直接 return，日志是
  `Client changed managed AddToCounts`），会出现"附魔完多一件一模一样的装备"。
  现在改成：客户端选完只发一条请求消息，**服务端执行**删旧/加新/扣宝石，
  再由 Coop 自己的 `ItemRosterPatch` 广播给所有人；服务端执行完回一条结果消息。
  - 新增卫星程序集 **`AffixLoot.Coop.dll`**（唯一引用 Coop `Common.dll` 的地方）。
    主 `AffixLoot.dll` **不能**引用 `Common`：实测模块加载时的类型扫描发生在 Coop 的
    程序集解析器生效之前，一引用就 `Could not load file or assembly 'Common'` 整模块加载失败。
    主 DLL 通过反射桥 `CoopNet` 在"确认 Common 已加载"后 `Assembly.LoadFrom` 卫星，绑定的就是
    Coop 自己那一份 Common。
  - 消息用 `[ProtoContract]` + 实现 `Common.Messaging.IMessage`：Coop 的 `SerializableTypeMapper`
    按类型全名做 FNV-1a 哈希生成 wire id，双端同一份 DLL 全名一致 → id 一致。
    字段刻意**不用数组**（protobuf 的 repeated 要运行时找 provider，部分宿主会因程序集版本冲突抛异常），
    分解清单编码成 `物品id|modifierId;…` 字符串。
  - 服务端校验：只能操作自己的队伍（`IsPlayerParty`）、物品组与词缀必须匹配、宝石数量够。
- 实测：专用服务器冒烟 `[net] 已加载 Coop 卫星程序集` + `[net] 附魔台请求通道已就绪`，
  无加载错误。**客户端整条链路（选装备 → 请求 → 服务端执行 → 同步回来）还没真人点过。**
- **修：护甲上的空词条**。`韧性`/`轻便`/`护体` 原来给的是 `hit_points`（耐久），但护甲类物品根本
  没有耐久这个属性，于是「史诗的韧性头巾」看起来有词条、实际什么都没加。现在护甲 5 条基础词缀
  全部只用 `armor`（轻便 1 / 坚固 2 / 韧性 3 / 重甲 4 / 护体 5）。
- **构建期校验**：`gen-modifiers.ps1` 新增「物品组 → 能表达哪些字段」白名单（护甲只有 `armor`、
  弓没有 `armor`、箭矢没有攻速、马只有四项倍率…），词缀写了该组表达不出来的字段就直接构建失败，
  不再产出「有名字没效果」的词缀。
- **修：说明栏标题染色**。只在 `SetDataSource` 里染一次不够——标题文字随当前物品变，换物品后颜色
  会掉回默认。现在同时挂 `RefreshDataSource_datasource_Root_ItemMenu*` 与
  `HandleViewModelPropertyChangeOf_datasource_Root_ItemMenu*`。
- 实测：专用服务器冒烟（5 模组 + KeepPlaying，16x，90s / 1748 扫描行）→ `SERVING`，
  `[enchant] 附魔台菜单已注册`、`[probe] 4/4 + 19/19`，无 ERROR/WARN。
  **仍未验**：真人客户端点开附魔台、选装备/宝石/词缀、扣宝石换 modifier 这条链路
  （以及客户端改 roster 是否被 Coop 正常广播）。

- **物品名染色**（新 `Client\ItemNameColorPatch.cs`）：背包/战利品列表的物品名按档位染色
  （稀有蓝/史诗紫/传说橙/神话红，无词条保持原色），tooltip 标题同色。
  做法是**给每个 TextWidget 克隆一份 Brush 再改 FontColor**，原始 Brush 存在 `ConditionalWeakTable`
  里、换回无词条时还原（列表行复用，不还原会串色）。挂的是 Gauntlet 自动生成的 prefab 类，
  运行时按名字扫，不硬编码完整类名。
- **tooltip 数值增量**（新 `Client\ItemStatBonusPatch.cs`）：在数值行后面标出词缀贡献，
  例如「臂防 6（+4）」。用的是原版自带的 `ItemMenuTooltipPropertyVM.ModifierBonusText` +
  `IsModifierBeneficial`（prefab `InventoryTooltipInnerContent.xml` 本来就有这个 TextWidget，
  Positive/Negative 两种颜色），没有自绘控件。
- `Client\ItemDescriptionPatch.cs` 适配组合词缀：描述底部会列出全部组成词缀（「[传说] 锋锐·沉重」）
  和它们的战役数值。
### 0.2.0 — 词缀战利品第一个可跑版本

- **新模组**：`mods\AffixLoot`，模块 id `AffixLoot`，单目标 `netstandard2.0`、双端同一份 DLL。
  给商店/战利品/竞技场/锻造/敌人装备挂「只加数值和售价」的词缀，不做卡拉狄亚那套战场技能。
- **词缀表构建期生成**：`ModuleData\affix_defs.xml`（50 条词缀 × 8 档稀有度）由
  `gen-modifiers.ps1` 展开成 `ModuleData\affix_modifiers.xml`（1528 个静态 `ItemModifier`），
  游戏启动时按原版数据加载。**运行时绝不 new ItemModifier**——Coop 会给它改名成 `Created_N`
  并且不进 `MBObjectManager`，库存/战利品/装备槽三条同步线都会静默变白板。
- 稀有度 8 档：蓝色/稀有/紫色/史诗/橙色/传说/红色/神话，数值缩放 1.0→7.0、售价倍率 1.25→7.2。
- 投放面：城镇每日补货（繁荣度分档 2/4/6，单城上限 8）、战斗战利品（`OnCollectLootsItemsEvent`，
  服务端逐玩家触发，打包前改 roster）、竞技场奖品（Prefix 替掉原版发奖）、锻造、敌人装备
  （`Mission.SpawnAgent` 前缀改 AgentBuildData 的装备）。
- 战役数值（B 层）13 个 GameModel 包装：队伍上限/俘虏上限/移速/工资/士气/治疗/兵员存活/食物/
  负重/视野/生命上限/练兵经验/招降/攻城器械/声望/影响力/战利品数量/招募费。全部按
  「玩家队伍」判定（反射 Coop 的 `HeroExtensions.IsPlayerHero`），不是 `MainParty`。
- 真实战利品规则移植：`GetLootCasualtyChances`（每具尸体期望件数）、`GetLootedItemFromTroop`
  （单件价值上限）、`CalculateGoldLossAfterDefeat`（战败掉钱比例/上限）——全是 Model 覆盖，零 Harmony。
- tooltip：给物品描述补「[紫色] 统御 + 队伍上限 4」这类 ItemModifier 显示不出来的战役数值。
- 配置：`CoopData\mod-config.json` 的 `affixLoot` 段，读不到退回 `ModuleData\affix_config.txt`
  （首次启动自动生成带注释的默认配置）。
- 离线自检：`tools\selftest-affixloot.ps1`（词缀表解析 / 条目数 / id 约定往返 / 物品组引用 /
  `loot_drop_score=0` / DLL 加载）。
- 已知限制：锻造在联机下只有本机生效；敌人装备各客户端本地生成、观感可能不同；
  没有物品名染色（只做 tooltip 补充）；不做战场内 agent 级数值。
---

## CoopBattleImmersion

### 0.1.2 — 战吼盖掉玩家自己的口令：起喊延后、人数按比例、加冷却

- **现象**：0.1.1 之后玩家自己下令时"人物不发声了"。日志：
  `[shout] 排队 48 人（67人编队）` —— 67 人的编队挑 48 人（72%）在下令后 0.3~5 秒内一起喊，
  把玩家自己在同一时刻播的口令语音（原版 + Coop 语音管线，我们**从没碰过**）盖掉/挤掉了。
  `呐喊 queued=144 played=99` 也说明同一场里叠了三波。
- **改法**：
  - `shout_start_delay`（默认 0.9 秒）：**第一声至少等 0.9 秒**，给玩家口令留出干净窗口；
  - `shout_max_fraction`（默认 0.25）+ `shout_max_agents`（20）：人数 = min(20, 编队人数 × 25%)，
    67 人编队 → 17 人（原来 48），175 人 → 20 人；
  - `shout_cooldown`（默认 4 秒）：连续点冲锋不再叠加第二、第三波；
  - `shout_delay_max` 默认 4 秒（原来 5）。
- 若想彻底确认"是不是被盖掉"：把 `charge_shout = false` 打一场，玩家口令语音应该立刻回来。
- 版本 0.1.1 → 0.1.2；DLL 41984 字节 / `B1B839DEFE71FC6F`，双端一致；自检 56 项全过。
### 0.1.1 — 战吼听不见：一次喊 48 人、优先近处、AI 冲锋也喊

- **现象**：`[stats] 呐喊 queued=24 played=24` 说明确实喊了，但一冲锋只有 12 个人喊、0.3~2 秒就结束，
  而且是从整编队里**随机**挑人 —— 经常挑到离玩家几十米外的，听感就是"几乎没声"。
- **改法**：
  - `shout_max_agents` 默认 12 → **48**，`shout_delay_max` 默认 2 → **5 秒**（一波喊杀摊开，像一片吼声）；
  - 新增 `shout_prefer_radius`（默认 60 米）：**先挑玩家 60 米内的士兵**，不够再从剩下的随机补；
  - **友军/敌方 AI 编队冲锋时也喊**（跟着号角走，受 `ai_horn_cooldown` 15 秒约束），不再只有玩家下令才喊。
- 自检 56 项全过（新增「打包默认配置与 `Config.DefaultText` 键一致」）；DLL 40960 字节 / `2CC81A5F8EA74B38`。
- **版本 0.1.0 → 0.1.1**：因为 0.1.0 的包已经发出去了，DLL 变了必须抬版本，否则同名不同内容更难排查。
### 未发布 — 实测反馈修正：小队长报告 / AI 号角节拍器 / 快进静音

- **新增「小队长报告」**（`captain_report` / `captain_report_interval`，默认开 / 2.5 秒）：
  AI 编队冲锋、撤退、变阵时，以该编队队长的名义弹一条左侧播报（`MBInformationManager.AddQuickInformation`，
  用 `Agent.Character` 当发言人，所以有头像和名字）。之前只有"你自己下的命令"会弹（25% 概率），
  AI/队长下令完全不弹 → 看起来"小队长没有战场报告"。队长为空时退回取中位士兵。
- **AI 号角不再像节拍器**（`ai_horn_cooldown`，默认 15 秒）：实测日志里
  `[horn:ai-ally:Move] 137人` / `[horn:enemy:Move] 71人` 每 3 秒一条 —— AI 会反复重下 Move/Follow/Stand。
  现在 AI 侧只对**冲锋 / 撤退 / 变阵**吹号（`OrderCatalog.IsAiHornWorthy`），且同一编队 15 秒冷却。
- **委托/收回指挥不再吹号**：`AiOn` / `AiOff` 只是操作，之前会播 `move` 号角（日志里 `[horn:player] AiOff 386人`），已静音。
- **编队选中语音去掉快进静音**：`OnSelectedFormationsChanged` 也照抄了 `IsFastForward` 判断，
  快进时队长喊话全被吞掉；现在只有玩家号角那处需要判的才判。
- **选中语音/队长为空会写原因**：`[select-voice] 跳过 …：没有队长（Captain=null）`，不再静默。
- 自检 55 项仍全过；DLL 39424 字节 / `63BF8F8BF360059F`，双端一致。
### 未发布 — 修：Coop 野战永远挂不上（类型名匹配错误）

- **现象**：客户端日志只有两行 `CoopBattleImmersion 0.1.0.0 loaded …`，进战斗没有任何 `[mission]` / `已挂载`
  行，游戏里完全没感觉。
- **根因**：`MissionEligibility` 原来用 `logic.GetType().Name == "DeploymentMissionController"` 判断野战，
  但 Coop 的野战在 `Missions\Battles\CoopFieldBattleLauncher` 里自建 mission，部署控制器是
  `CoopBattleDeploymentMissionController : BattleDeploymentMissionController : DeploymentMissionController`，
  `Name` 分别是 `CoopBattleDeploymentMissionController` / `BattleDeploymentMissionController` ——
  **永远匹配不上**，于是模块一声不响地不干活。
- **修法**：改用 `is DeploymentMissionController`（命中子类）、`is SallyOutMissionController` /
  `is SiegeDeploymentMissionController` 排除；并把「挂载判定」从 `OnMissionBehaviorInitialize`
  （那时 `mission.Mode` 还没定）挪到行为的 `AfterStart`。
- **诊断增强**：SubModule 对任何 `CombatType == Combat` 的非海战 mission 都先挂候选行为并写
  `[mission] 挂上战场沉浸候选行为: scene=… | combat=Combat`；`AfterStart` 判不过就写
  `[mission] 跳过（原因）: mode=…, combat=…, teamCount=…, logics[n]=…`（原来这些是 Debug，看不到）。
- 自检仍 55 项全过；DLL 36864 字节 / `B1F1AC33D618E880`，双端一致。
### 0.1.0 — 「战场沉浸」按 Coop 约束重写（不装 Immersive Battlefields）

- **新模组**：`mods\CoopBattleImmersion`，模块 id `CoopBattleImmersion`，单目标 `netstandard2.0`、
  双端同一份 DLL；`SubModule.xml` 带 `DedicatedServerType = none`（服务器只放文件供 Coop 校验版本，不加载）。
  评估与取舍见 `docs\research\战场沉浸-移植评估.md`。
- **为什么不装原 mod**：Immersive Battlefields v3.6.2 唯一的 Harmony 补丁在
  `OrderController.PlayOrderGestures` 上返回 false，而 Coop 的 `OrderVoiceContextPatch` 在同一方法上
  用 prefix `Enter()` / finalizer `Exit()` 维护 `contextDepth`、`AgentVoicePatch` 只在
  `IsActive`（`contextDepth > 0`）时拦截 `Agent.MakeVoice` 复制口令语音。prefix 返回 false 会跳过
  Coop 的 `Enter()` 但 finalizer 照跑，`contextDepth` 掉到 −1 → 之后整场口令语音同步失效。
- **本模块零 Harmony 补丁**，只用原版公开事件：我方下令 `OrderController.OnOrderIssued`；
  AI/敌方 `Formation.OnBeforeMovementOrderApplied` + `OnAfterArrangementOrderApplied`；
  援军编队 `Team.OnFormationsChanged`。离线自检直接断言程序集**不引用 HarmonyLib/0Harmony、
  不引用 Coop 程序集**。
- 功能：我方号角（按参与编队总人数选大小号：`>= 50` 小号、`>= 250` 大号）、敌方/友军 AI 号角
  （同编队 3 秒冷却）、命令播报（`MBInformationManager.AddQuickInformation`，中文台词带说话人头像）、
  冲锋呐喊（下单后 0.3~2 秒内随机 12 个士兵 `MakeVoice(Charge)`）、自动卸马（步兵/弓兵队长，
  **默认关**，且只在战场 host 上执行）。
- **音效全部来自原版音效库**：`event:/ui/mission/horns/attack|move|retreat`、
  `event:/alerts/horns/attack|move|retreat`。reference 那份 Immersive Battlefields 包里**没有音效库**
  （只有 bin + 语言文件），它引用的 `StartHorn_default` 等 event id 在游戏音效数据里一个都查不到，
  所以不复刻它的自定义音色；本模块不带任何音频文件、不需要 `module_sounds.xml`。
- **Coop 语义**：号角/呐喊/播报是本机音画，不写同步状态、不产生网络流量；队友听不到你下的号角
  （Coop 没有玩家指令同步）；敌方 AI 只在 host 上模拟，`enemy_horns_host_only = true` 默认只让 host 播；
  host 判定只读反射 `Missions.Battles.CoopBattleController.Session.IsLocalHost`，探不到就当非 host。
- 挂载条件照原 mod：`MissionMode.Battle` + 非海战 + 有 `DeploymentMissionController` +
  没有 `SallyOutMissionController`/`SiegeDeploymentMissionController`（只做野战）。
  编队选择语音不重复实现——原版 `PlayFormationSelectedGesture` 本来就会喊兵种名。
- **对齐 N 网 v3.7.0（2026-11-12 版，reference 里已补包）**：新增
  `MakeVoiceHorseRallyPatch`（`Agent.MakeVoice` prefix）我们不打——改为对骑马单位直接
  `MakeVoice(Yell)`；冲锋呐喊照 v3.7.0 改用原版战吼通道 `Agent.SetWantsToYell()`；
  补上开战号角（`battle_start_horn`）、编队选中语音（`formation_select_voice`）、
  「禁用敌方远程号角」（`enemy_horns_skip_ranged`）；播报默认频率对齐 25%。
  同时复核：v3.7.0 的号角 event id（`StartHorn_default` 等）在游戏音效数据里查不到、
  包里也没有音频文件，原 mod 除冲锋号外实际静音；我们统一用 vanilla 的 7 个 horn 事件。
- 配置：`ModuleData\immersion_config.txt`（首次运行自动生成带注释的默认配置，23 个键）。
- 日志：`Modules\CoopBattleImmersion\battle_immersion.log`，`BATTLEIMMERSION_LOG_DIR` 可分流。
- 离线自检：`tools\selftest-battleimmersion.ps1`（55 项：程序集依赖 / 配置解析与钳制 / 命令映射 /
  号角阈值边界 / 台词 / 无 Mission 时安全降级 / SubModule 形状）。
- 已知限制：真人双客户端未实测；队友听不到你的号角；非 host 听不到敌方 AI 号角（可关 host-only 但会不一致）；
  攻城/突围/海战/竞技场/藏身处不挂。
## CoopFamily

### 未发布 — 重构：迁到中间层 CoopBridge，双端同一份 DLL（单目标 netstandard2.0）

- **构建形态**：`CoopFamily.csproj` 只构建 `netstandard2.0`，`build.ps1` 把同一份 `CoopFamily.dll` 拷到 `stage\CoopFamily\bin\Win64_Shipping_Client` 与 `...\Win64_Shipping_Server`，并校验两端 SHA256 相同（不同就报错退出）。不再有 `#if NET6_0_OR_GREATER`、不再按端 `<Compile Remove>`，运行时按 `Env.IsServer` / `Env.IsClient` 分流。
- **删掉模组内重复基建**：`Log.cs`、`CoopEnv.cs`、`CoopConfig.cs`、`HarmonyBridge.cs`、`HarmonyReflection.cs`、`HarmonyProbe.cs`，改用 `libs\CoopBridge`（`Log` / `Env` / `Paths` / `Cfg` / `Session` / `CoopReflect` / `HarmonyHost`）。配置段仍是 `CoopData\mod-config.json` 的 `familyRules`，解析走 `Cfg.Load("familyRules")`。
- **客户端专属逻辑**（百科、配偶镜像、barter 条件）现在和服务端编在同一份 DLL：初始化统一 `if (Env.IsClient)` + try/catch，服务端不会因为缺 UI 程序集而崩。
- `PolygamySelfTest` 保留（`CoopData\CoopFamily.selftest` 存在才跑），不再在正常游戏里自动跑。

**修掉的 5 个 bug**：

1. **离婚后约 2 秒又「复合」**（`ClientPolygamyMirror.cs`）。Coop 同步的换配偶消息回放时不看权威状态，把已经清空的槽位又写回去。现在 setter 收到 `null`（离婚/丧偶）就丢掉相关待修记录；回放前先比对 `GetSpouseRaw(anchor)`，只写「为空/不同」的指针，写前 `ReferenceEquals` 判等。
2. **整模型替换让 Coop 的 `PlayerMarriageModelPatches` 失效**（原 `FamilyMarriageModel.cs`，已删除）。Coop 的 prefix 挂在原版 `DefaultMarriageModel` 上，换掉实例就再也不执行。改成 `FamilyMarriagePatches.cs` 补丁原版六个成员；玩家↔玩家直接沿用 Coop 的结果（它的 prefix 返回 false 后我们的 postfix 仍会跑，必须原样保留 `__result`）。
3. **指向 Coop 私有静态方法的探针补丁**（原 `HarmonyProbe.cs`，已删除）。Coop 改名就静默失效，而且探针混在生产代码里。现在「桥接是否可用」就是启动时一行 `Log.Once`（`CoopReflect.FindAssembly("GameInterface")`）。
4. **多配偶逻辑在客户端不执行**。补丁挂的是 `MarriageAction.ApplyInternal`，而 Coop 客户端在 `MarriageAction.Apply` 上 prefix 返回 false，`ApplyInternal` 根本执行不到。现在统一挂 `Apply`，两端同一入口。
5. **裸写 `_spouse` 三处规则不一致**。`PolygamyPatches` 前后缀与 `Polygamy.Repair` 统一走 `Polygamy.SetSpouseRaw`。

- 附带修：服务端婚姻 barter 期间 `SpouseGatePrefix` 让 `Hero.get_Spouse` 全返回 `null`，而 `Polygamy.Repair` 就在 gate 内被调用，读属性会拿到空妻子列表直接返回、婚后修复失效。`Polygamy.ChooseAnchor` / `WivesOf` / `Repair` 内部改读 `GetSpouseRaw`。
- 自检：`tools\selftest-coopfamily-client.ps1` 改为加载 `CoopBridge.Log`（`COOPDATA_DIR` / `COOPFAMILY_LOG_DIR`），并新增服务端两组补丁断言（`MarriageAction.Apply` 已挂、`ApplyInternal` 没有、`DefaultMarriageModel` 六条全挂）；全部 PASS。

### 未发布 — 修：自定义生育概率吞掉「儿孙满堂」天赋

**症状**（2026-11-28）：配偶有「儿孙满堂」（`DefaultPerks.Charm.Virile`，+30%），
但 `enableCustomPregnancy=true` 时这个天赋完全不生效，日志里模型概率始终是配置的那个数。

**根因**：`FamilyPregnancyModel.GetDailyChanceOfPregnancyForHero` 的自定义分支直接
`return percent / 100`，而原版是把天赋当 `ExplainedNumber.AddFactor` 加在**最终概率**上的
（`DefaultPregnancyModel`：`hero.GetPerkValue(Virile) || hero.Spouse.GetPerkValue(Virile)` → +30%）。
自定义档位只该替换"基础概率从哪来"（我们不用原版那套子女数/家族规模公式），
不该把玩家的天赋收益一起丢掉。

**修法**：新增 `VirileMultiplier(bool 母有, bool 父有)`（纯函数，读
`DefaultPerks.Charm.Virile.PrimaryBonus`，读不到退回 0.3），自定义分支和原版分支
都过同一套加成；父母任一方有都算，双方都有不叠加（与原版一致）。
服务端 `[preg]` 日志新增 `天赋=母(...)/父(...)` 字段，重启后能直接看到
`模型概率=6.5%`（5% × 1.3）。

**自检**：`selftest-coopfamily-client.ps1` 新增 `VirileMultiplier` 四条断言
（无天赋 1.0 / 母有 1.3 / 父有 1.3 / 双方有 1.3，不叠加）。

### 未发布 — 生育诊断：`[preg]` 日志（只读）

排「玩家配偶一直不怀孕」时没有可看的数据：原版每天只对**有配偶的存活女性**跑一次
`RefreshSpouseVisit`，而它先过 `CheckAreNearby`（`&&` 短路），不通过连
`PregnancyModel.GetDailyChanceOfPregnancyForHero` 都不会被调用；专用服务器上
`CheckAreNearby` 还被 Coop 换成它自己的实现。所以要在日志里看到的是"她在哪 / 算不算在一起 /
是不是有人在打仗 / 模型给几 %"，而不是概率本身。

- 服务端读档后打一次：`[preg] init 母亲=科林(...) 年龄= 怀孕= 状态= | 父亲=... | 同聚落= 同队伍= |
  母亲位置=队伍/聚落/寄住 父亲位置=... | 占用=母(闲)/父(会战) | 母亲家族是玩家家族= 有生育容量= 模型概率= 距离内概率=`
- `CoopData\CoopFamily.preglog` 存在时，每个游戏日再打一行（`[preg] daily`）；删掉文件即停。
- 只看不改：不动任何状态、不参与判定。`CoopData` 根目录下的这个标记文件由排查时手工创建。
- 顺带把 `OnDailyTick` 的门改成先判服务端：以前 `!AllowMultipleSpouses` 会把整段提前 return，
  现在生育诊断与多配偶修复互不影响。

### 未发布 — 修：同性配对的原版调情台词按「对面性别」选词

**症状**（2026-11-28）：玩家女 × NPC 女（`allowSameGenderMarriage` 打开）时，
跟领主交谈的调情选项显示「大人，我注意到你还没有娶妻。」

**根因**：这是**原版**台词，不是我们写的。`RomanceCampaignBehavior` 里那条
`lord_special_request_flirt` 是 `AddPlayerLine`（玩家自己说的话），选词只看
`Hero.MainHero.IsFemale`——玩家女 → `bjJs0eeB`「…you have not yet taken a wife.」，
玩家男 → `v1hC6Aem`「…I wish to profess myself your most ardent admirer.」。
原版 `DefaultMarriageModel.IsCoupleSuitableForMarriage` 硬拒同性，所以
"玩家女 ⇒ 对面男"恒成立；我们放行「玩家参与」的同性配对之后这个前提没了，
于是女女对话拿到男性视角的句子（对称的坑：男玩家 × 男 NPC 会把对面叫成「女士」）。

**修法**：`ClientPolygamyPatches` 给 `conversation_player_can_open_courtship_on_condition`
挂 postfix，按 `Hero.OneToOneConversationHero.IsFemale` 重设 `FLIRTATION_LINE`；
「再给一次机会」分支（`2WnhUBMM` / `4iTaEZKg`）同样处理。四句全部复用原版词条，
异性场景（= 原版的全部场景）逐字不变，中文不需要新增翻译。
纯客户端界面文案，不动任何状态，服务端权威判定不受影响。

**自检**：`tools\selftest-coopfamily-client.ps1` 新增 `ClientPolygamyPatches.Install()`
的「三条补丁挂上了」断言，以及 `PickFlirtationLine` 四种组合的选词断言
（女女 → `v1hC6Aem`、男女 → `bjJs0eeB`、再试分支各一条）。

### 未发布 — 对话层搬去 LivingCharacters（本模组只留机制）

- **迁移**：求婚对话（`Dialogues\FamilyDialogues.cs`）整块搬到 `mods\LivingCharacters\Dialogue\`，
  本模组不再编 `libs\CoopDialogue`、`SubModule` 也不再 `Dialogue.Install`。
  理由：对话属于「更鲜活的角色」；而且一个模组只能有一个对话宿主，
  否则两边都往 `hero_main_options` 里塞选项，会出现重复条目。
- **新增 `DialogueApi`（跨模组契约 v1）**：`LocalPlayer()` / `CanOffer(me,npc)` /
  `BlockReason(me,npc)` / `StartBarter(me,npc)` / `Describe()`。公开静态、供对方**反射**调用，
  两个模组之间没有项目引用——LivingCharacters 单独装也能跑（只是没有提亲选项）。
- **判定拆成两层**：`CanOffer` = 硬条件（活着、非玩家、非同族、不是已经娶到的正妻），
  不满足就**不出现**；`BlockReason` = 可解释的门槛（好感不足 / 交战 / 在押 / 跨玩家家族 /
  婚姻模型不允许），返回一句话给界面做「置灰 + 悬停提示」。
  原来 `When(...)` 一不满足就把整条选项抹掉，玩家只会以为「这 mod 没做」。
- 门槛仍然只有一个数：`familyRules.minRelationForMarriage` + `ShouldApplyRelationGate`，
  与服务端 `InstantMarriagePatches` 共用同一份配置，不会再出现「客户端能点、服务端拒绝」。
- `CoopFamily.selftest` 的 `dialogs` 模式改成打印 `DialogueApi.Describe()`
  （对话定义已经不在本模组）。
- 已知限制不变：对话效果仍只在本地执行；`familyRules` 不随 Coop 同步，客户端缺这段配置时
  仍按「宽松显示」处理（门槛不生效、置灰提示也不出现），真正的判定在服务端。

### 未发布 — 第一个娶的是正妻，后面的算妾室

- **行为变化**：多配偶下，`Hero.Spouse` 槽位固定留给**第一个娶的妻子**（正妻），
  后面娶的都是「妾室」，只保留单向指针。之前是后娶的那位占槽位（原版
  `MarriageAction` 的 setter 级联所致），百科里也跟着把最后娶的显示成「正妻」。
- **行为变化**：`allowSameGenderMarriage` 改成只对**玩家参与**的配对生效
  （玩家↔同性 NPC、玩家↔玩家）；普通 NPC 之间永远不允许，避免 AI 每日通婚
  自己配出同性夫妻。玩家一律按 Coop 玩家表判定（`FamilyRules.IsPlayerHero`），
  不是 `Hero.MainHero`。新增 `FamilyRules.AllowsSameGenderPair` 作为唯一判据，
  自检加了「同性 NPC 配对必须被拒」的用例。
- `PolygamyPatches.AfterMarriagePostfix` 用裸写把旧正妻写回槽位、新妻降级为单向；
  `BeforeMarriagePrefix` 只把「活着且还双向指着锚点」的那位当正妻。
- `Polygamy.Repair` 修正妻槽位也改成裸写（`Hero.Spouse` 的 setter 换非空配偶时
  会把刚写进去的值再级联清掉，用它只会把状态修坏）。
- 客户端新增 `ClientEncyclopediaPatch.cs`（只编 netstandard2.0）：
  - 百科英雄页的「家族」栏把妾室也列出来（原版只认 `Hero.Spouse` 一个槽位）；
  - 关系称呼改成「正妻 / 妾室」（男性配偶为「正夫 / 侧夫」），
    不再掉到原版那个「亲戚」兜底；一夫一妻时仍显示「配偶」。
- 客户端新增 `ClientPolygamyMirror.cs`（只编 netstandard2.0）：Coop 只按
  `Hero.Spouse` 的 setter 消息同步，而服务端的多配偶是裸写字段，客户端回放 setter
  会自己把旧正妻挤成前配偶、把新娶的写成正妻（百科跟着反）。这里拦下那两条
  setter 消息（"已婚的人又被安排新配偶" 和紧接着的级联清空），按服务端规则
  保住正妻槽位、把新人写成单向指针；丧偶（配偶已死）照原版清。
- 修 `CoopEnv` 的服务端识别顺序：`Common.ModInformation.IsServer` 在
  `OnSubModuleLoad` 阶段两端都还是默认 false，之前专用服务器被当成客户端
  （日志全带 `[C]`，`OnGivenBirth` / 每日多配偶修复 / 快速成长这些
  `IsServer` 门全都不执行）。现在先看进程名（`BannerlordCoopServer` / `Bannerlord`），
  再看 `/server`、`/client`，最后才看 `ModInformation`。
- 自检新增断言：首妻仍是正妻、抢婚对象降级为妾室。
- **代码 review 后修的坑**：
  - 婚事被 `IsCoupleSuitableForMarriage` 拒绝时（`MarriageAction.ApplyInternal` 第一行
    直接 return），postfix 原来仍会写指针/扣关系；现在先验「两边确实互相指着」才修，
    否则只清 pending 并打日志。
  - `KillCharacterAction` 先派发 `HeroKilledEvent`、**之后**才执行 `victim.Spouse = null`，
    那条 setter 会反向清掉存活一方的槽位（妾室死会清正妻槽、正妻死会把刚提上来的新正妻
    再清掉）。现在在事件里先 `Polygamy.DetachDeadSpouse` 把死者指针裸清，原版那句变成
    no-op，再由 `Repair` 提正妻；并且只对「玩家相关 / 配偶是多妻主」的死亡做修复，
    不会每个英雄死亡都全量扫一遍。
  - 锚点判断不再按参数先后：barter 路径固定 `MarriageAction.Apply(被求婚方, 求婚方)`，
    抢婚时 firstHero 是新娘；改用 `Polygamy.ChooseAnchor`（玩家 > 男性一侧 > 已有配偶的一侧）。
  - `Repair` 在正妻槽位为空时改走公开 setter，让这次「提正妻」被 Coop 广播（客户端能学到）。
  - 玩家↔玩家不做多配偶：任一方已有在世配偶时在 `FamilyMarriageModel` 直接拒绝，
    避免 Coop 的 `PlayerMarriageRules` 先跑 MarriageAction 再复核留下的半成品状态。
  - `PolygamyPatches.Install` 先校验 `Hero._spouse` / `_exSpouses` 字段能解析，对不上就不启用。
  - 客户端镜像重写：不再拦截/吞掉 setter 消息（避免误吞丧偶、离婚这类清空），改成
    「观察 + 静默 2 秒后一次性裸写」；锚点同样走 `Polygamy.ChooseAnchor`。
  - 百科的 `RelationPrefix` 加 try/catch；兜底分支先判 `member.Spouse == owner` 再扫全英雄。
  - `GetClanAfterMarriage` 在「这一对没有玩家参与」时直接保持原版归属，不再退回
    `Clan.PlayerClan`（服务端它可能是旧家族，会把无关的 NPC 妻子搬进去）。
  - 自检：新增丧偶回归（妾室死 / 正妻死各一条）、结婚改用真实 barter 的「新娘在前」顺序、
    `has N spouses` 在已有更多妻子时不再误报。

### 未发布 — 对话框架抽取

- 新增 `libs\CoopDialogue`（源码级共享库，编进各 mod，不是独立模块）：
  对话的锚点/目标/条件/台词/回应/结局/效果统一注册，新 mod 加一行
  `Compile Include` 即可复用。
- 求婚对话从 `MarriageDialogBehavior.cs` 迁到 `Dialogues\FamilyDialogues.cs`，
  行为、文案、优先级、barter 流程保持不变；`SubModule` 改为
  `FamilyDialogues.RegisterAll()` + `Dialogue.Install(starter)`。
- `CoopFamily.selftest` 新增 `dialogs` 模式，打印已注册的对话定义。
- 已知限制：效果目前只在本地执行；服务端权威效果通道（`[ProtoContract]` 消息）
  是下一步，尚未实现。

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

## MultipleFix

原名 XpMultiplier。从「一个倍率模组」改成「一组各带开关的小修补」，
功能之间互不影响，配置里关掉哪一项就不执行那段代码。
模块 Id 变了（`XpMultiplier` → `MultipleFix`），**不兼容旧模块目录**：删掉旧目录、
两端同时换新模块，`server-config.json` 的 `modules` 里也要改名。

### 未发布 — 全仓中间层迁移：改用 `libs\CoopBridge`，并修三处会改坏运行状态的实现

- **基础设施换成 CoopBridge**（源码级编入：`MultipleFix.csproj` 里 `<Compile Include="..\..\libs\CoopBridge\**\*.cs" LinkBase="CoopBridge" />`）。
  本模组自己的 `Log.cs` / `ModPaths` / `CoopConfig.cs` / `Harmony\HarmonyBridge.cs` / `Harmony\HarmonyReflect.cs`
  全部删除，`Configuration.cs` 之外不再有第二份配置解析逻辑。
  - 日志：`Log.Init("MultipleFix", Paths.LogFile("multiple_fix.log", "MULTIPLEFIX"), false)` 在
    `OnSubModuleLoad` 最前面（`SubModule.cs:54`），之后再 `Log.SetDebug(Cfg.DebugLog)`；行格式变成
    `<时间> [S|C] [MultipleFix] <级别> <内容>`，目录仍可用 `MULTIPLEFIX_LOG_DIR` 分流。
  - 配置：`Config.Load(out bool)` → `Cfg.Load("multipleFix", ModuleData\fix_config.txt)`，
    段缺失时退回文本文件；旧段名 `xpMultiplier` 仍认（`Config.cs:216-229`）。
  - 补丁：全部改 `HarmonyHost.Create("MultipleFix.Xxx")` + `handle.Patch(...)` / `handle.PatchByNames(...)`，
    `OnSubModuleLoad` 末尾 `HarmonyHost.Report()` 打一行「`[harmony] 补丁汇总: 成功 N，失败 M`」；
    旧的 `HarmonyReflect.IsPatched` 验证分支随之删除（`Patch` 返回 true 即成功）。
  - 会话：`Env.Refresh()` + `Session.OnReset("MultipleFix", ...)`（新档 / 退档时清静态状态，
    并让 `CoopReflect` 的解析缓存失效）。
  - 双端仍然是**同一份 DLL**：没有任何 `#if`，也不需要按端剔编译项。

- **修：雇佣兵标记可能被永久改成「非雇佣兵」**（`Features\MercenaryArmyFeature.cs`）。
  旧版 prefix 先 `SetValue(false)` 再记家族，中间任何异常都会留下「家族记着、标记没还原」的残局；
  还原函数完全不看原值、直接写 `true`，于是 `OnGameInitializationFinished` 的兜底还原还会把本来就
  是 `false` 的家族改成 `true`。现在：prefix 先记 `_originalFlag` 再改字段（:196）；`RestorePending()`
  先 `GetValue` 校验当前值，等于原值就跳过、绝不盲写；`SetValue` 失败时
  `Log.Error("[mercenary-army] 还原雇佣兵状态失败，已停用本功能（…）")` + `_disabled = true`（:269-270），
  之后 prefix 直接返回，不再二次改字段。

- **裸反射清零**：模组内的 `Assembly.GetType` / `.GetMethod(` / `Type.GetType` 全部改成 `CoopReflect.FindType` /
  `CoopReflect.Method`（命中永久缓存，未命中 5 秒后重试，`Session` 重置时整体失效）。只剩两处保留 `FieldInfo`：
  `Clan.<IsUnderMercenaryService>k__BackingField`（要 `SetValue`，`selftest` 也读这个字段）与候选条目的
  私有嵌套 struct 字段——这两处希望中间层以后补 `CoopReflect.InstanceField(Type, name)`。

- **修：战场人数 postfix 把 Coop 自己的 200~1000 钳制顶掉了**（`Features\BattleSizeFeature.cs:171`）。
  旧版无条件 `__result = _overrideValue`，配置值非法（或 Coop 返回 0）时会把结果抬成 200 或垃圾值。
  现在：原返回值 `<= 0` 视为未初始化，本次放行；`> 0` 时把**原返回值**和**配置值**各自
  `Clamp` 进 200~2000 再取配置值，越界各写一条日志（`_loggedFrom` / `_loggedTo` 节流，不刷屏）；
  `Clamp`（:232）仍是配置钳制与 postfix 兜底共用的同一份实现。

- **改：玩家家族判定走 `PlayerProbe`**（`Coop\CoopPlayerClan.cs:74-77`）。删掉自己写的
  `AppDomain` 遍历 + `GetType`/`GetMethod` 解析（旧 `EnsureResolved`），改调
  `CoopBridge.PlayerProbe.Of(clan)`：三态 `Player` / `NotPlayer` / `Unknown`，
  **`Unknown` 保守当成「是玩家家族」**并 `Log.Once` 记一条 WARN —— 判成 `NotPlayer` 会让本模组
  反过来抽玩家家族部队的兵（捐驻军 / 被 NPC 军团拉走）。`TestPlayerClanOverride` 自检钩子保留。

- 自检：`tools\selftest-multiplefix.ps1` 跟改 `Log.Init`（3 参）与 `Config.Load`（`out bool`；
  改用 `COOPDATA_DIR` + 临时 `mod-config.json`，不碰真实 CoopData）两处；八条补丁、「Clan 雇佣兵字段」、
  `IsMercenaryClan` 三态、`Clamp` 边界、`OnlySiegeBlocks()` 空战役、两条部队保护前缀的逻辑用例
  全部通过，`exit 0`。构建 `mods\MultipleFix\build.ps1` 0 error，同一份 DLL 复制到 Client/Server 两个 bin
  （SHA256 `0C0F19C9…305D`）。
### 未发布 — 物品「冒名对象」归一：附魔/物品栏增删不再静默失效

- **症状**：附魔台服务端回执"成功"，客户端背包里那件装备还是旧词缀；服务端把换下来的装备还回背包、
  把换上去的从背包扣掉，客户端数量一点没动；英雄装备槽对了但背包里那件东西还在。
- **原因**：`ItemRoster.FindIndexOfElement` 用 `EquipmentElement.IsEqualTo` 找行，比的是
  `ItemModifier` **对象引用**。Coop 的 `ItemModifierSurrogate` 反序列化时不带 StringId，
  直接 `new ItemModifier()` 再逐字段赋值（`GameInterface/Surrogates/ItemModifierSurrogate.cs:87-108`），
  接收端因此拿到"同名同数值但不是同一个对象"的冒名 modifier（还会被自动注册成 `ItemModifier_Created_N`）。
  之后 `AddToCounts(元素, -1)` 找不到行 → 原版 `return -1`，什么都不会发生；`+1` 那半会新开一行。
  宝石合成之所以正常，是因为宝石没有 modifier。
- **做法**（`Features\ItemIdentityFeature.cs`，默认开、无配置键，两端都挂）：
  - `ItemModifierSurrogate.op_Implicit(surrogate) → ItemModifier` 后置：按「名字 + 全部数值」在
    `MBObjectManager` 里找回正版并替换返回值，冒名对象不再进注册表；
  - `ItemRoster.AddToCounts(EquipmentElement, int)` 前置：兜底把参数里的 item / modifier 归一成正版
    （StringId 能查到就按 id，查不到按名字+数值），让引用比较对得上。
- 归一失败原样放行；日志 `[identity] 已归一 N 次`，`selftest-multiplefix.ps1` 验两条补丁都挂上。

### 未发布 — 上一版回归修正（2026-11-29 子代理评审）：服务端其实一条都没生效，且会张冠李戴

- **补丁 1 在服务端恒定空跑**：原来做的是**后置** + 「`StringId` 非空就跳过」。而 `ItemModifier`
  的无参构造器被 Coop 的自动注册挂了钩子（`ItemModifierRegistry`），**返回前**就把 `StringId`
  写成 `Created_N`，所以后置里那句判断在服务端每次命中，恰好是最需要归一的那一端；
  客户端因为不注册反而能生效。（日志实测：服务端 `multiple_fix.log` 里从来没有 `[identity]`。）
  → 改成**前置**：先按值找正版，找到就把它作为返回值、`return false` 跳过原方法，
  根本不 `new`，也就不会注册出 `Created_N` 幽灵。
- **会张冠李戴**：原来的归一键是「显示名 + 全部数值」，**不含 `modifier_group`**。
  AffixLoot 的词缀是「同名词缀 × 多个物品组」（`al_sharp_r1_sword` / `al_sharp_r1_axe` 名字、
  数值完全一样），实测 `affix_modifiers.xml` 里 10049 条只有 2324 个唯一键 —— 77% 的归一
  会挑到**另一个物品组**的同名词缀。→ 分两级：① 带组的精确键（`ItemModifierGroup` 反向索引）；
  ② 不带组但**全局只有一个候选**时才用；有歧义就**不归并**（原样放行，等于没打这个补丁，
  也不会把剑的词缀换成斧的）。日志会写「有歧义 N 条不归并」。
- **装了一半就永久收口**：两个补丁点原来用 `patchedAny` 算成功，`_installed=true` 之后
  SubModule 不再重试，于是 `GameInterface` 晚加载时补丁 1 永久缺席。→ 现在两个点各自记标记，
  全部挂上才算装完，并 `WaitsForLateAssembly = true` 让 SubModule 继续重试。
- `AddToCounts` 归一时顺带保留 `CosmeticItem` / `IsQuestItem`（原来重建
  `EquipmentElement` 会把它们丢掉）。

### 未发布 — 部署修正：服务端一直是 11-27 的旧 DLL

- 评审时核对文件：服务端 `engine\Modules\MultipleFix\bin\Win64_Shipping_Server\MultipleFix.dll`
  还是 **62,976 B / 2026-11-27 15:40**（那版里没有 `item_identity`），而客户端是 11-29 的新构建。
  模块 id + 版本号两边一样，所以 Coop 的版本校验不会拦，**服务端等于一条都没跑**。
  现已两端统一为 76,288 B `/` `0C4EEF53E65306DC`（单目标模组两端哈希必须相同）。
  → 以后改这个模组：`build.ps1` 后**三个**目录都要覆盖（客户端 Modules、
  服务端 `engine\Modules` 的 `Win64_Shipping_Client` 与 `Win64_Shipping_Server`）。


### 未发布 — 战场人数覆盖：`battle_size_override`

- **新增开关**：`battle_size_override`（默认 false）+ `battle_size`（默认 1000，范围 200~2000）。
  Coop 的 `Missions\Battles\BattleSizeProvider` 把值硬钳在 `Math.Max(200, Math.Min(1000, x))`，
  所以 `mod-config.json` 的 `modOptions.battleSize` 改成 1500 也会被按回 1000。
  本功能在服务器上给 `BattleSizeProvider.GetBattleSize` 挂 **postfix** 顶掉返回值：
  `__result = Clamp(battle_size)`，只改「服务器算出来的那个数」。
- **为什么只改服务器就够**：这个值由服务器随 `NetworkBattleTroopReserve` 下发给每个客户端，
  客户端 `CoopBattleMissionSpawnHandler` 用它算每边初始上场人数
  （`ReinforcementFielder.RecoveryTargets.Calculate` 按两边兵力比例切 battleSize），
  所以服务器改了、所有客户端一致。
- **上限 2000 的依据**：Coop 认为引擎一次任务最多渲染 2000 个 agent
  （`BattleAgentBudget.MaxRenderedAgents`，BR-110，**坐骑也算一个**），
  超过的兵会被 `MissionSpawnCapacityPatch` / `CoopTroopSupplier` 压成待补充波次。
  骑兵多时建议 ≤1800（`BattleSizeFeature.ComfortableMaximum` 会写提示日志）。
- **延迟安装**：目标程序集 `Missions.dll` 由 Coop 在战役前加载，比本模块晚 →
  `WaitsForLateAssembly`（每 0.5 秒重试）。因此离线自检里这一项显示 SKIP，
  装机证据看专用服务器 `multiple_fix.log`：
  `[battle-size] 补丁已安装并验证通过: Missions.Battles.BattleSizeProvider.GetBattleSize`。
- 自检新增：`Clamp(150)=200 / Clamp(2500)=2000 / Clamp(1500)=1500`、配置解析边界、
  `AllFeatures` 注册、`Missions.dll` 元数据里目标类型/方法存在。
- 管理器 schema `multipleFix` 从 13 项 → **15 项**（新增「覆盖战场人数」「战场人数」两项，中文标签）。
### 未发布 — 玩家家族部队保护：不捐兵 / 不被 NPC 军团征召

**新增：`player_clan_no_garrison_donate`**（玩家家族部队不捐兵）

- 原版 `GarrisonTroopsCampaignBehavior` 在领主部队/军团进入同势力要塞时，会按
  「驻军缺口 + 各部队理想人数」抽兵捐给驻军
  （`OnSettlementEntered` → `ManageGarrisonForParty/Army` → `LeaveTroopsToGarrison`）。
  玩家家族的 AI 部队被抽几次就废了，联机里尤其明显。
- 做法：给 `LeaveTroopsToGarrison(MobileParty, Settlement, int, bool)` 挂 prefix，
  队伍属于玩家家族就直接跳过；军团混编的玩家部队同样跳过。
  「从驻军补兵」不动；玩家手动在城门口捐兵走 `PartyScreenHelper`，不受影响。

**新增：`npc_no_conscript_player_parties`**（NPC 不能征召玩家家族部队）

- 原版 AI 领主建军团走 `Kingdom.CreateArmy(..., PossibleArmyMembersUponArmyCreation)` →
  `Army.Gather(..., partiesToCallToArmy)`，Gather 对名单里每支队伍执行
  `item.Army = this`（`Army.cs:631-644`）——AI 国王可以直接把玩家家族部队征召走。
- 做法：给 `Army.Gather(Settlement, MBReadOnlyList<MobileParty>)` 挂 prefix，
  在名单里就地剔掉玩家家族队伍（原方法照跑）。玩家自己建军团
  （`ArmyManagementVM`）和主动加入 NPC 军团（`GameMenuOverlay`）走别的路径，不受影响。
- 两处的「玩家家族」判定统一走 `CoopPlayerClan.IsPlayerClanParty`
  （`ActualClan` 优先、退回队长英雄家族；底层仍是 Coop 受控对象表，不是 `Clan.PlayerClan`）。
- 自检：`selftest-multiplefix.ps1` 新增两条补丁验证 + 逻辑用例
  （假 `Clan`/`MobileParty` + `TestPlayerClanOverride` 钩子：玩家家族队伍被捐兵前缀拦下、
  被征收名单剔掉；非玩家家族不受影响），用完立即清空钩子。
- 已知限制：真人联机里的正向路径（玩家家族部队真的进城/被 AI 建军团）还没实测，
  0 玩家测试服上玩家家族判定恒为 false，只能验证补丁与逻辑。

### 未发布 — 围城中也能参与王国决策

**新增：`kingdom_decision_during_siege`**（原版围城期间直接禁止参与王国决策）

- 原版 `CampaignUIHelper.GetMapScreenActionIsEnabledWithReason` 里两条围城判断
  （`PlayerEncounter.EncounterSettlement.IsUnderSiege`、`PlayerSiege.PlayerSiegeEvent != null`）
  会让「点投票通知」弹 “You cannot participate in kingdom decisions right now.”、
  `KingdomDecisionsVM.HandleDecision` 直接 return（决策面板根本不出来）。
  围城常常几十个游戏小时，联机投票轮只有几十秒，等于每次都丢票。
- 实现：只在这两个入口（`KingdomVoteNotificationItemVM.OnInspect`、
  `KingdomDecisionsVM.HandleDecision`）执行期间把 `_scope` 置上；那条 gate 的 prefix
  只在 `_scope > 0` 且「唯一阻塞原因就是围城」时把结果改写成 true。被俘、在
  mission/战斗里、在地图战团里、普通遭遇、劫掠村庄仍然照原版拦；其余调用方
  （谈心、军团、退国……）不受影响。
- 目标类型都在 `TaleWorlds.CampaignSystem.ViewModelCollection`（客户端 UI 程序集），
  专用服务器不加载：`TryEnable` 返回 false，`SubModule.OnApplicationTick` 每 0.5 秒重试，
  服务器上永远等不到就静默跳过（启动摘要显示 `=pending`）。
- 验证：`tools\selftest-multiplefix.ps1` 在 .NET Framework 4.7.2 下加载 UI 程序集，
  验证三条补丁都真挂上了，并确认 `OnlySiegeBlocks()` 在没有战役时安静返回 false。
  真实客户端「围城中点开决策面板投票」这一步需要真人实测。

### 未发布 — 雇佣兵也能建军团

**新增：`mercenary_can_create_army`**（原版硬禁的「雇佣兵不能创建/管理军团」）

- 原版 `DefaultArmyManagementCalculationModel.CanPlayerCreateArmy` 第 2 条就是
  `if (Clan.PlayerClan.IsUnderMercenaryService)` → “Mercenaries cannot create or manage armies.”。
  雇佣兵必然是「属于某个王国 + 雇佣兵服务中」，所以永远卡在这一条，后面「已经在带军团 /
  在海上 / 被俘 / 围城」等真正该拦的限制根本没机会生效。
- 实现：prefix 把玩家家族的 `IsUnderMercenaryService` 临时改成 `false`，让原版方法把后面
  所有检查照常跑完；finalizer（正常返回、抛异常都会执行）再改回 `true`。只拿掉「雇佣兵」
  这一条，不复制、不重写原版判定。字段 `<IsUnderMercenaryService>k__BackingField`
  在启用时校验，对不上就跳过该功能并写日志（游戏升级换字段名不会把游戏搞坏）。
- 影响力不用改：原版 `CalculatePartyInfluenceCost` 同家族直接返回 0，所以「征召自己的
  家族部队不消耗影响力」本来就是原版行为（做雇佣兵、进王国都一样）；雇佣兵影响力是 0，
  正好只够拉自己家族的部队，拉别家领主会被原版影响力校验挡掉（预期）。
- 验证：`tools\selftest-multiplefix.ps1` 现在同时验证 `CanPlayerCreateArmy` 补丁已挂上、
  `Clan` 雇佣兵字段能解析、`IsMercenaryClan` 判定（雇佣兵 true / 非雇佣兵 false / null false）；
  专用服务器 0 玩家冒烟（端口 5000、8x、100 秒）确认模块加载、两条补丁都验证通过、
  日志无 WARN/ERROR，时间推进 3723 tick（115 次征兵扫描）。真实联机的客户端 UI 还没点过
  （需要真人玩家在雇佣兵状态打开军团界面）。
- 已知限制：雇佣兵影响力 0 → 点不了「+10 凝聚力」，凝聚力照原版每天 -2 起（再加人数/
  粮食/士气修正），约 30 天自然解散；要长期维持需要再加一个「雇佣兵免影响力加凝聚力」的开关。

### 2.0.0 — 2026-11-23

**新增：家族部队就近征兵**（`clan_party_local_recruit`）

- 原版 `AiVisitSettlementBehavior.FillSettlementsToVisitWithDistancesAsDays` 只要部队首领的
  `MapFaction` 是王国（封臣或雇佣兵都算），候选聚落就只取本国聚落，附近的外国村镇根本不进名单；
  玩家的家族部队因此经常跑回本国腹地补兵。
- 现在给它挂一个 Harmony postfix：原版算完候选后，追加「附近任何非交战势力的村镇」
  （半径 `clan_recruit_radius_days` 天、填充率低于 `clan_recruit_max_fill` 时生效），
  打分、排序、进城、`CheckRecruiting` 全部沿用原版，不复制打分代码。
- 只作用于玩家家族的 AI 部队，玩家自己的队伍不变。"玩家家族"先比 `Clan.PlayerClan`，
  再反射问 Coop 的 `ClanExtensions.IsPlayerClan`（专用服务器上 `Clan.PlayerClan` 可能是 null，
  多人时也只指向其中一个玩家），没装 Coop 时只用前者。
- 专用服务器冒烟验证（测试存档 `CoopFamily112Test`，端口 4001）：服务端正常加载模块、装补丁、
  读配置，Coop 玩家家族判定对玩家王国返回 true；对三支满员率 0.12~0.13 的王国部队做 A/B，
  原版候选 76/2/2 → 开启后 94/34/34（追加 18/32/32，全部为外国势力村镇）；
  同样的部队用真实玩家家族判定时追加 0，权限门有效。
- 不引用 0Harmony：和 CoopFamily 一样走反射用 Coop 已加载的那一份，
  `tools\selftest-multiplefix.ps1` 可离线验证补丁真的装上了。

**工程**

- 模块改名 `XpMultiplier` → `MultipleFix`：命名空间、日志（`multiple_fix.log`）、
  配置（`ModuleData\fix_config.txt`）、管理器段名（`multipleFix`）一起改。
- 引入功能开关框架（`ModFeature`）：每个功能自己判断配置、自己安装、失败只写日志。
- `tools\selftest-multiplefix.ps1`：在 .NET Framework 4.7.2 运行时下加载游戏程序集 +
  Coop 的 0Harmony + 本模块，验证 postfix 真的挂到了目标方法上。
- 新增 `clan_recruit_verbose`（默认 false）：默认每支部队每小时只写一行汇总，
  打开后才逐个聚落记录。加速跑测试时日志量能小两个数量级。
- 新增 `tools\testserver\`：独立 data-dir / 独立端口的测试服务器，含 `KeepPlaying`
  测试模块（0 玩家时也推进时间，让 AI 真 tick，`-Speed 8` 约 7.5 秒一天）。
- 管理器「模组配置」段 `xpMultiplier` → `multipleFix`（新增 4 个字段）；
  旧段名仍能读（`CoopConfig` 回落），迁移脚本已把现有 `mod-config.json` 改好。

### 1.0.0 — 2026-11-22（原 XpMultiplier）

- 英雄技能经验、兵种经验、升级速度三个独立倍率。
- `player_only` 可只加速自己家族。
- 通过替换 `GameModel` 生效（无 Harmony 依赖），单 DLL 同时用于客户端/服务端。

---

## LivingCharacters

### 未发布 — 装备回滚点补丁：关界面那一帧就把装备套回去

- **症状**：点「完成」后装备短暂回到"打开界面时"的样子（有时正好被看到，像是"没穿上"）。
- **原因**：原版 `InventoryLogic.ResetLogic` → `PartyEquipment.ResetEquipment()` 会把**打开界面那一刻**
  的装备快照写回英雄；Coop 点完成时也会走这条回滚（`RestoreInventoryBackup` + `Reset(true)`），
  只有服务端回声才把改动带回来。之前我们是在回滚**之后**异步补（`Enforce` 500ms 轮询），
  中间那一小段窗口仍然可见。
- **做法**：`InventoryLogic.Reset` 后置里同步把记住的装备重套一遍并重新提交（`EquipmentSync.HandleRollback`）；
  另挂 `InventoryScreenHelper.CloseScreen(bool fromCancel)` 记「取消」窗口期，取消时**接受**回滚结果
  并把基准改成回滚后的样子（不会把玩家主动放弃的改动套回去，也不会在取消时把快照提交上去）。
- **补丁（2026-11-29 19:00 实测反馈"脱下来的装备又回到手上"）**：
  - 基准改成**关界面时以现场为准**：`InventoryLogic.Reset` **前置**（回滚写下去之前）把队伍里每个英雄
    当前的三套装备抄成基准。不再依赖 `TransferItem` 抓到每一次改动——右键卸下、批量换装、别的模组直接改装备
    都能覆盖；后置再按这份基准重套 + 提交。以前只靠 TransferItem 抓快照，漏掉的卸下会被自愈当成"外部改动"补回去。
  - 自愈加时间窗（`RepairWindowMs = 10000`）：只有"我们刚写完就被覆盖"才恢复；窗口外还对不上就
    **接受现状并推给服务端**（认定是玩家/游戏自己改的），否则又会变成装备自己长回来。
- **补丁（2026-11-29 19:44「服务器又把装备吞了」）** —— 这一轮是根治：
  - **服务端权威审计**（`EquipmentServer.Remembered` + `Audit`，每 3 秒一轮，在 `TickServer` 里）：
    我们每次应用成功都记下"实际写进去的样子"；之后不管谁写英雄装备——Coop 的整包回声、
    原版 `Hero.ResetEquipments()`（移出同伴时重置，装备直接消失）、还是别的路径——只要对不上就
    按记录还原并 `SendAll(EquipmentApplied)` 广播。日志：`[equip] 服务端审计：… 被外部改动（现 N 件 / 记录 M 件），按记录还原`。
  - **解析不到的槽位不再擦除**：`EquipmentSpec.Parse(spec, out bool[] resolved)` 标出"写了 id 但本机查不到"
    的槽位（典型：运行时打造的单手剑，带的是客户端的 `Created_N`），服务端**原样保留**这一槽、
    不做物品栏增减，日志写 `保留槽=N`。以前是当空槽擦掉 → 就是"服务器把剑吞了"。
  - **关界面时即使没漂移也提交**：服务端审计需要一份"最后已知良好"的基准，客户端重启后内存是空的，
    所以关界面时把队伍里每个英雄都推一次（服务端 changed=0 也无妨，只为建档）。
  - **客户端自愈判据**：**不在装备界面里一律修复**（只有界面开着、且不是 Coop 写入时才采纳玩家的改动），
    采纳时打日志（`采纳外部改动 … 原 N 件 → 现 M 件`）；另外 Coop 每次写装备会打一行
    `Coop 写入英雄装备 N 次`，方便对时间点。

### 未发布 — 装备同步：队伍界面换装绕开 Coop 丢数据的那条路

- **症状**：某个英雄在队伍界面换装，界面里穿上了，点「完成」再打开就回退；背包里的装备也没少；
  服务端 `coop.debug.inventory.hero_equipment` 查它确实没有这件。别的英雄正常。
- **原因**：Coop 的装备同步在 `InventoryLogic.DoneLogic` 前置里拼 `CharacterIdEquipmentsData`
  发给服务端，而 `AddHeroEquipmentData` 对"不是英雄 / 拿不到 Hero 网络 id"的英雄是**静默跳过**的；
  同时点完成时 Coop 会把本地回滚（`RestoreInventoryBackup` + `Reset(true)` → `PartyEquipment.ResetEquipment`），
  只有服务端回声能把改动带回来。那条消息里没有她的槽位，就成了"穿上→回退→服务端没有"。
- **做法**（新文件 `Client\EquipmentHook.cs`、`Client\EquipmentSync.cs`、`Server\EquipmentServer.cs`、
  `EquipmentSpec.cs`、`Ipc\EquipmentMessages.cs`、`Ipc\EquipmentBridge.cs`）：
  - `InventoryLogic.TransferItem` 前置/后置抓该角色三套装备快照，`DoneLogic` 后置把快照发给服务端；
  - 服务端按**和当前装备的差集**写英雄并修正队伍物品栏（换上的扣、换下的还），差集为空即幂等，
    对 Coop 那条路正常的英雄不会重复扣物品；
  - 装备槽不是 Coop 自动同步的字段，服务端写完 `SendAll(EquipmentApplied)` 广播，客户端本地套用。
- 自检：`selftest-lcipc.ps1`、`selftest-lcwire.ps1`、`selftest-lcsection.ps1` 均通过（离线）；
  新通道未加进离线自检（它依赖 Coop 的消息类型，只在真机跑）。

### 未发布 — 装备同步第二轮评审修正（2026-11-29，子代理对抗性审查）
两个子代理（一个通读本模组 + Coop/原版调用链，一个专门穷举「装备能怎么丢」）各查出几条硬伤。
**最要命的一条推翻了原来的设计前提**：

- **①客户端写装备槽根本写不进去（P0）**：Coop 用 transpiler 把 `Equipment` 里所有
  `_itemSlots[i] = x` 换成了 `GenericPatches.ArrayAssignIntercept`，函数第一句是
  `if (CallOriginalPolicy.IsOriginalAllowed())` 才真的写，否则在客户端分支里只打一行
  `Client updated unmanaged` 就 `return`。而 `AllowedThread` 只在 Coop 处理网络消息时开。
  于是我们所有本机写入（服务端广播套用、关界面回滚后重套、自愈）**全是空写**，
  日志里的 `slots=3` 是假的（`changed++` 写在调用之后无条件自增；实测连续两次都是 `slots=3`，
  真写进去的话第二次应该是 0）。→ 新增 `Client\CoopWriteGuard.cs`：反射调
  `Common.Util.AllowedThread.AllowThisThread / RevokeThisThread`（引用计数、可嵌套）把写入包起来。
- **②自愈会把玩家自己的改动改回去（P0）**：`TransferItem` 是**递归**的（换装先把旧件转进背包），
  内层后置先跑并清掉了「当前角色」标记，外层后置直接 return；而「卸下」真正的清空发生在
  `OnAfterTransfer` 派发的 UI 回调里（比后置还晚）。所以后置抓到的永远是**操作前**的样子，
  再叠加 `Enforce` 里 `|| ScreenOpen`（界面开着就一律恢复），玩家刚卸下的装备 0.5 秒内被写回手上。
  → 快照改成「前置只记英雄 id，**下一帧**读终态」（`EquipmentHook.FlushDirty`），
  并从自愈判据里删掉 `ScreenOpen`（界面里玩家的改动本来就在 `LastGood` 里）。
- **③服务端不该动物品栏（P0）**：Coop 处理 `TradeAttempted` 时，两个人物的 roster 是**无条件**
  `UpdateRosterWithData` 的（`TradeHandler.cs:208-209`），只有装备数据会按英雄静默跳过。
  也就是说「Coop 没生效」的那个场景里，背包**已经**扣过/还过了；我们再按差集扣/还一次就是双倍记账：
  换上一件背包多扣一件、换下一件白还一件。物品真正丢的形态是「背包扣了、槽位没写」，
  所以我们只补写槽位正好补回来，一个字都不用动。
  → `EquipmentServer.Apply` 删掉整段 roster 修正；`AuditHero` 复用同一条路径，还原时也不再记账。
- **④审计会把「合法重置」当漂移（P0）**：原版只有一处 `Hero.ResetEquipments()`（`RemoveCompanionAction`
  解雇漫游者同伴），它把三套装备换成模板、旧物品**既不进背包也不进队伍**。审计 3 秒后会还原成
  玩家原来的装备（还按差集把模板装备塞进背包）——既不是玩家要的，也是白送一套装备。
  → 两端都挂 `Hero.ResetEquipments` 前置清基准（`EquipmentSync.Forget` / `EquipmentServer.Forget`）；
  审计额外跳过「不在任何队伍里 / 已经成了俘虏 / 已死亡」的英雄，并顺手把这些记录删掉。
- **⑤词缀解析不到就洗掉附魔（P0）**：`EquipmentSpec.Parse` 只要**物品**在就把槽标成「已解析」，
  `ResolveModifier` 失败返回 null 照样写 → 服务端把客户端的 `Created_N` 词缀洗成无词缀，
  而且写入后的样子还被记成新基线（永久丢失）。→ 词缀解析不到也算「未解析」，整槽原样保留。
- **⑥广播的是请求原文而不是实际落地的样子（P1）**：服务端「保留槽」时把服务端没有的 id 转给所有人，
  别人本机按空槽写掉。→ 广播改由 `EquipmentServer.Apply` 自己发，发的是 `Remembered` 里那份**实际**结果；
  `EquipmentBridge.ApplyPending` 不再发。
- **⑦界面状态灯会卡死（P1）**：`_screenOpen` 只在 `CloseScreen` / `Reset` 里清，任何一次非正常关界面
  （任务、场景切换、弹栈）之后就永远是 true，之后服务端再也收不到装备。→ 每 250ms 用
  `GameStateManager.ActiveState is InventoryState` 自校正。
- **⑧其余**：`ApplyLocal` 加 `IsDead` 保护（死人的 `BattleEquipment` 是全局共享的
  `DeadBattleEquipment`，写它会改所有死者）；`NoticeCoopWrite` 改成按英雄打点（原来一个全局时间戳
  会让任何人关一次背包就给全队打开 2.5 秒窗口）；`Hero.ResetEquipments` 之外的
  `EquipmentHandler`/`AdjustCompanions` 路径仍不在覆盖范围（写入 README 的已知限制）；
  `TickServer` 里 `Audit` 提到 `Available` 判断之前（Ipc 卫星没加载时兜底不能跟着消失）；
  `Remembered` 在新战役/读档时清空；`EquipmentBridge` 客户端订阅改成各自标记（原来 `A && B`
  失败时会重复订阅、同一条广播排队两份）；删掉已死的 `DoneLogic` 后置提交与 `Snapshots`。
- 已知限制（补丁改不了的，写进 README）：**运行时打造物品**在服务端没有对象，只能「保留原槽」，重开后仍会消失
  （根治要把打造改成服务端权威发放）；**非本队英雄**（俘虏、别的队伍）的界面换装不覆盖。

### 未发布 — 物品账本：丢东西以后不回档也能补回来

- **为什么做这个**：Coop 有几条静默路径（`Hero.ResetEquipments`、`UpdateEquipmentWithData` 整包覆写、
  `TakeGained` 把槽写成 `EquipmentElement.Invalid`）会把装备/物品吞掉，不进背包、不留日志。
  补丁能防以后，**已经丢的**得有办法还。
- **做法**（`Server\ItemLedger.cs`，只读/只写文件，不依赖 IPC）：
  - 每次进入战役自动导出 `CoopData\LivingCharacters\item-dump-<时间>.txt`：
    `PARTY` / `ITEM`（部队物品栏，含件数）/ `HERO` / `SLOT`（英雄三套装备）；
  - `item-dump.request` 存在 → 运行中再导一份；`item-dump-all.request` → 不分玩家/AI，导出全部有东西的部队
    （测试服没有玩家连接时认不出「玩家部队」，只能这样找）；
  - `item-restore.txt` 存在 → 3 秒内执行：`EQUIP heroId kind slot itemId modifierId` 直接补到英雄装备槽，
    `ITEM partyId itemId modifierId count` 补到部队物品栏；执行完改名 `.done-<时:分秒>`。
    补完装备会调 `EquipmentServer.Acknowledge` 重建审计基准，否则服务端审计会当成漂移再还原回去。
  - 标记要在战役**真正加载完**才处理（`OnApplicationTick` 从菜单就跑，那时 `MobileParty.All` 还是空的，
    实测会把请求标记吃掉并导出 0 行）。
  - `LC_LEDGER_DIR` / `LC_DATA_DIR` 可把目录改到别处（测试服分流）。
- **实操（2026-11-29）**：用 `tools\testserver\run-server.ps1 -SaveSource <档>.sav -Modules xxFemaleHead,LivingCharacters`
  分别加载 `邦多利牛逼.backup1/backup2/当前` 三代存档导出，确认若叶睦的三套装备在**三代存档里都已经只剩模板衣服**
  （`Hero.ResetEquipments` 的签名：武器全空、衣服换成 `battania_dress_a` 那套），也就是说丢的时间早于所有现存存档，
  只能按 `multiple_fix.log` 的 `[equiptrace]` 记录手工补。
- 注意：运行时打造的物品（`crafted_item_N`）**没了就没法按 id 复活**（对象只存在于当时那一局的内存/存档引用里），
  补回只能用同档次的普通武器代替，或者现场重新打造一把。



### 未发布 — 家族界面「改外观」：复用原版捏脸（客户端 UI + 服务端权威同步）

- **入口**：家族界面（`ClanManagementVM`）右侧「成员详情」里，名字下面多一个「改外观」。
  做法是钩 `GauntletLayer.LoadMovieAux` 后置、认到 `ClanManagementVM` 之后**运行时插控件**
  （`ButtonWidget` + `TextWidget`，插在 `HeroNameParent` 后面），不覆写
  `SandBox\GUI\Prefabs\Clan\ClanMembers.xml`——新按钮要绑 `@IsVisible` /
  `Command.Click="ExecuteChangeAppearance"`，而 `ClanLordItemVM` 是原版类型，运行期加不了成员，
  prefab 绑定会直接找不到目标。实现在 `Client\ClanAppearanceButton.cs`。
  两个只有联机才暴露的点（2026-11-29 实测修）：
  - 数据源要**按基类判**：Coop 的 `ClanManagementVMPatches.CreateDataSourcePrefix` 把数据源换成
    `CoopClanManagementVM : ClanManagementVM`，按「类型全名相等」判永远认不到（按钮不出现）；
  - 按钮尺寸**必须写死**（120×32）：第一版用 `CoverChildren`，在那个竖排 `ListPanel` 里只量到
    一个字宽，「改外观」竖着排、压在名字和关系文字上，而且命中面积≈0 → 点了没反应。
- **编辑器**：推原版 `BarberState`，由原版 `GauntletBarberScreen` 负责布局/场景/缩放
  （先试过自己写 `ScreenBase` 推 `BodyGeneratorView`：界面塌成一团、取景也不对，
  因为 GauntletLayer 的尺寸/焦点是 GameState 那条路替它弄好的）。
  `GauntletBarberScreen` 把角色写死成 `Hero.MainHero.CharacterObject`（`BarberState.Character` 被忽略），
  所以补两条 Harmony：`BodyGeneratorView` 构造函数前缀（把 `character` 换成目标英雄）+
  `BodyGenerator.SaveCurrentCharacter` 前缀（抓 `CurrentBodyProperties`，下一帧提交）。
  实现在 `Client\AppearanceEditor.cs`；自检 `selftest-lcsection.ps1` 验两条补丁真挂上
  （owner=`LivingCharacters.AppearanceBarber`）。**注意**：那个自检现在会把
  `Modules\Native\bin` 也加进程序集搜索路径，否则 `TaleWorlds.MountAndBlade.GauntletUI.dll` 根本加载不到。
- **写回**：`Hero.StaticBodyProperties / Weight / Build` 三个属性；**不用**
  `CharacterObject.UpdatePlayerCharacterBodyProperties`——那个方法外层判
  `IsPlayerCharacter`（`CharacterObject.cs:474`），对 NPC 是空操作，点完成什么都不会变。
  写完刷 `Party.SetVisualAsDirty()`、战场里的 agent、主英雄的事件。
- **只放脸相关阶段**：`Face / Eyes / Nose / Mouth / Hair / Taint`，**不放出 `Body`**
  （种族/性别/年龄都在那一段，改了会牵动婚姻、怀孕、装备和 Coop 的英雄同步）。
  发型/胡须候选照原版理发师的做法，从 `BodyPropertiesModel.GetHairIndicesForCulture` /
  `GetBeardIndicesForCulture` 取所有文化的并集。
- **配置**：`livingCharacters.appearance_enable`（默认 `true`），管理器「模组配置」已同步；
  改完要重跑 `apply.ps1` 并重启管理器才显示。
- **联机（服务端权威）**：客户端**不自己写**这三个属性——Coop 的 hero 自动同步是服务端权威的
  （setter 前缀：服务端改就广播，客户端改只在 Coop 客户端日志里留一条 `Client updated managed ...`
  然后不广播）。流程：`Client\AppearanceSync.cs` 发 `AppearanceRequest`（HeroId + 8 个 face key +
  weight/build，8 个标量字段，不用 protobuf repeated）→ `IpcBridge.TickServer` 在游戏线程取队列 →
  `Server\AppearanceServer.Apply` 写 `StaticBodyProperties / Weight / Build` + `Party.SetVisualAsDirty()`
  → 回 `AppearanceResponse`；Coop 的自动同步把外观广播给所有客户端，回包到达后客户端再刷家族成员列表。
  单机（没装 Coop）仍直接本地写。
  消息/通道：`Ipc\AppearanceMessages.cs`、`Ipc\AppearanceBridge.cs`；自检 `selftest-lcipc.ps1`
  新增三段（protobuf 往返 / 客户端订阅回包 / 服务端 `ApplyPending` 调 applier），并打印两个新消息的
  wire id。
- 自检：`selftest-lcwire.ps1` 的「Config 键 ↔ schema 键」比对已包含新键。
- **预览"要拖一下才出来"**：原版建好 `AgentVisuals` 后资源没进队列，界面刚开时 3D 预览常常是空的、
  随便拖个滑条才出现。现在打开约 1.2 秒后若 `_visualToShow` 还是 null，就自动催一次
  （把 `_visualsBeingPrepared` 里的 entity 走 `CheckResources(true, true)` 入队，再
  `IFaceGeneratorHandler.RefreshCharacterEntity()` 重建），玩家不用再手动拖。
  排查用的周期日志（`[appearance] 界面现场`）与点击日志已删，只留接线/打开/写回/失败这几条。

### 未发布 — 删掉百科「近期事件」自建分区（旧方案）

- **删的东西**：`Client\EncyclopediaSectionPatch.cs` 里的 `living.events` 分区（`BuildEvents` 约 40 行 +
  登记块 + 常量）、`RefreshArrivedEvents` 里那次 `UiExt.Rebuild`、配置项 `encyclopedia_events_section`
  （`Config.cs`）、管理器 schema 的对应字段、`selftest-lcsection.ps1` 里「期望 >= 2 个分区」的断言。
- **为什么能删**：它和 `Client\EncyclopediaHistoryPatch.cs`（把事件插进原版右侧「事件记录」列表）
  显示的是同一批数据，而后者**自带** `IpcBridge.Request(heroId)` + `HeroEventsLines.BuildLines`
  本地兜底（`EncyclopediaHistoryPatch.cs:229-247`），所以删掉分区不会让事件断源。
- **行为不变**：默认配置下本来就没开它（`encyclopedia_events_section = false`）；现在客户端事件
  只剩一条路——原版 History 列表，服务端分发照旧。
- 自检同步：`selftest-lcsection.ps1` 现在要求「分区数 >= 1（人格倾向）」，事件相关的校验
  （文本解析、原版 History 注入）保持不变。

### 未发布 — 记忆库搬出存档 + 旧存档抢救（2026-11-28 读档事故）

- **事故**：`LC_Memory` 把整份记忆库当**一个字符串**存进存档。原版存档格式每个条目的长度是
  int16（`TaleWorlds.SaveSystem.ArchiveSerializer.SerializeEntry` 里
  `WriteShort((short)entry.Data.Length)`），条目 ≥ 32768 字节时长度写成负数，读档时
  `TaleWorlds.Library.BinaryReader.ReadBytes(负数)` 抛 `OverflowException`，**整份存档读不开**。
  00:14:35 的存档里 689 条记录导出 64,532 字节，`(short)64532 = -1004`，就是这一条；
  按 ~94 字节/条推算，**记录数过 340（约 23:01）之后的自动存档全部中招**。
  表现为：服务器 `loading... state=<none>` 永不 `serving`，客户端无限 `ConnectionFailed`。
- **存储外置**：新增 `Server\MemoryArchive.cs`。正文落
  `CoopData\LivingCharacters\store\<campaign>\<rev>.lcmem`（UTF-8、带表头），存档里只写
  `LC_MemRef`（rev + SHA-256 摘要 + 条数 + 字节数）。读回来**重算摘要**，不符就拒绝；
  写盘走 `.tmp` + `File.Move` 原子替换；每个战役只留最近 24 个修订。
- **读档优先级**：引用 → 外部存储；不可用时回退存档里旧的 `LC_Memory` 并打 WARN
  （下次存档自动迁走）；两者都没有才清空。任何一步失败都是**响亮的 WARN**，不静默挂错数据。
- **旧存档抢救**：新增 `Server\SaveLoadShim.cs`，给 `BinaryReader.ReadBytes(int)` 挂前缀，
  负数长度 `+65536` 还原（超过剩余字节时按剩余读并 WARN）。只对坏条目生效，
  正常存档永远走不到 —— 装它的目的就是让这次事故的存档还能读出来。
- **回滚兼容**：backup1/backup2 里引用为空 → 走旧 `LC_Memory` + 抢救补丁，仍能读。
- **顺带上界自检**：厌战分桶（还在存档里）超过 24000 字符会打 WARN，别让它无声长大。
- **实测**（测试服 + 真存档副本）：
  `[saveload] 修复溢出条目长度 -1004 -> 64532` →
  `[save] 外部存储不可用（引用为空），改用存档内旧 LC_Memory：689 条 / 57406 字节` →
  存出 `rev=20261127-165659-4fb763`；再读 `[save] 记忆库 ← 外部存储 rev=… records=689 bytes=64528 → 689 条`，
  且第二次读**没有触发任何长度修复**（证明新存档已经没有超大条目）。
- 服务端 DLL 133632 → 139264 字节；客户端不变（改动全在 net6 分支）。

### 未发布 — 对话层：统一入口 + 置灰提示（求婚从 CoopFamily 搬来）

- 新增 `Dialogue\DialogueEntry.cs`：**本模组所有对话的唯一入口**。
  `Dialogue.Configure("lc")`（行 id 都是 `lc.*`）、统一标记 `◆ `（每条玩家选项前都有，
  一眼和原版选项区分）、`MeProvider` 接 Coop 玩家表。加新对话 = 新建 `XxxDialogue.cs`
  + 在 `RegisterAll()` 里加一行；`tools\selftest-lcwire.ps1` 会检查「定义了却没挂进入口」。
- 新增 `Dialogue\MarriageDialogue.cs`：求婚对话从 CoopFamily 搬来，**不再藏选项**——
  门槛不满足时选项照常显示但**置灰**，鼠标悬停弹出原因（例：「好感度不足：当前 12，需要 50。」）。
  走的是原版现成通道，没有自绘控件：`AddPlayerLine` 的 `OnClickableConditionDelegate` →
  `ConversationSentence.IsClickable/HintText` → `ConversationItemVM.IsEnabled/OptionHint`，
  原版 prefab `ConversationItem.xml` 里本来就有给禁用项用的 `HintWidget`。
- 新增 `Dialogue\CoopFamilyBridge.cs`：反射桥（无项目引用、懒重试、带契约版本敲门的）。
  CoopFamily 没装 / 版本旧 → 只少一条对话，不会崩。
- `libs\CoopDialogue` 相应升级：`DialogueDefinition.Block`（返回非空 = 置灰 + 悬停提示）、
  `DialogueBuilder.BlockedBy(...)`、`Dialogue.Marker` / `Marked(...)`（标记插在 `{=!}` 之后，
  否则前半段会被 `TextObject` 当成待查的本地化词条）。
- 客户端 DLL 123392 → 137216 字节；服务端不变（对话代码只编 netstandard2.0）。

### 未发布 — 补上 PM 的「组合人格」层（第二层性格加乘）

PM 在 10 维性格向量之外还有一层 `PersonalityMatters.Traits.TraitCombinationSystem`：从原版 5 个特质的
**成对/三连组合**里认出 15 种有名字的人格原型（有勇有谋 / 铁血屠夫 / 仁义之师 / 阴谋家 / 守财奴 /
热血莽夫 / 忠诚卫士 / 野心叛徒 / 征服者 / 明君 / 暴君 / 圣人 / 战神 / 兵法大师 / 天选之人），
再聚合成两个乘数。这一层之前完全没搬——它是 PM 战斗数值里最大的单一杠杆（最高 ×2）。

- 新增 `PersonalityCombos.cs`（双端共用，纯函数）：`Detect(...)` → `CombatBonus` / `DefenseBonus`，
  `1 + Σ` 再 clamp [0.5, 2]。**所有加项都 ≥ 0，只加不减**，实际范围 [1.0, 2.0]。
- 接线三处（与 PM 一致，都是「乘完再夹」）：
  - `CombatCommand`（战斗指挥）`× GetCombatBonus` → 自动结算的攻守两侧；
  - `Target` 的进攻档 `× GetCombatBonus`、守备档 `× GetDefenseBonus`（劫掠档 PM 没有，不加）；
  - `PatrolOffensive` / `PatrolDefensive` 同样各乘一个。
- 百科：`性情` 改为只显示从维度反推的词，新增一行 `组合人格`，形如
  `有勇有谋、铁血屠夫（战斗 ×1.35 · 守备 ×1.15）`——和服务端真正会乘的两个数是同一份代码。
  `Personality.GetCombined` 原来是自己写的 6 个原型、**只取第一个命中**、不含数值，现在改成走
  `PersonalityCombos`（全部命中项都算、带乘数）。
- 证据：`selftest-lcai.ps1` 新增 3b 节，8 组输入 + 满配上限 + 「乘完再夹」顺序共 10 项断言。
  满配（Valor2/Mercy-1/Honor-1/Gen-1/Calc1 + legend/ironwill/tactician/strategist/defender）
  战斗 `×2.00`（clamp 顶住）、守备 `×1.65`；`CombatCommand` 传 `×2` 时从 1.675 顶到 2.2 上限。

> 已知取舍：PM 的领主实际只能抽到前 8 个 `pm_*` 标签（它自己的越界 bug），所以
> 「战神」「天选之人」「征服者」「暴君」在 PM 里对领主几乎不触发。我们是按 PM **源码公式**搬的，
> 没有复刻那个 bug，所以这几个原型在我们这儿会真的出现——相当于比 PM 更"活"。

### 未发布 — 全量代码评审后的四批修复（数值保真 / 第三方正确性 / 静默失效 / 架构）

四路只读评审（缺陷与联机同步、PM 公式保真、架构、第三方介入深挖）后按 P0→P2 修的。
所有结论都回到 `reference\BannerlordDecompiled` 与 `_build\pm-decompiled` 复核过行号。

**P0：数值保真（会让「看起来在跑、结果不对」）**

- **性格向量不再夹到 [-1,1]**（`Personality.cs`）。PM 的 `TraitVectorSystem` 完全不截断
  （叠加 5 个原版特质 + 17 个平铺特质 + 28 个 pm_* 向量后单维可到 ±1.8），我们把每维夹到 ±1
  等于「越极端的性格削得越狠」：手算的「好战征服者」宣战分 PM 2.209 / 我们 1.896（−14%）、
  带兵上限 −9.6%。现在只做 NaN 与 ±4 兜底（`Sanitized()`），真正的收口交给各公式自己的 ClampRange。
- **自动战斗的攻/守档位装反了**（`PersonalityModifiers.BattleAdvantage`）。PM 是
  攻方 `GetAmbushModifier`、守方 `GetSiegeModifier`，我们写成攻方 `SiegeCommand`、守方
  `PatrolDefensive`；漏了 `1+(1-伤亡减免)*0.3` 这一乘子。原注释还写着「我们没有对应系统，跳过」——
  三个都是纯特质公式（`ExtendedTraitInfluenceService.cs:102-120`），不存在「没有系统」。
  新增 `Ambush()` / `CasualtyReduction()`，权重改为逐个因子缩放（与 PM 的
  `GlobalInfluenceMultiplier*CombatWeight` 位置一致，不再用 `Blend`）。
- **好感改成 PM 的累积口径**（`Memory.GetImpression`）。PM 是
  `sum / max(1, 权重和*0.35)`，背叛/亲属遇害记 1.5 倍权重；我们原来是算术平均 `sum/n`，
  于是「1 条」和「3 条同向」给同一个数（0.28 vs PM 的 0.80）。所有吃 affinity 的门槛
  （结盟 ≥0.12、投靠、增援、攻击偏向）原来被系统压到约 1/3。
- **关系增益补上原版特质乘子**（`RelationGain` / `VanillaRelationModifier`）。PM 每人
  再乘 0.68~1.38（Mercy≥1 ×1.2、Generosity≥1 ×1.15、Honor≤-1 ×0.8、Generosity≤-1 ×0.85），
  成对最高 ×1.9。原注释写「原版已经算过一遍」是错的——`DefaultDiplomacyModel` 只加 Charm，
  这三个乘子是 PM 自己外加的。仁厚领主之间好感涨落原来只有 PM 的一半。
  顺带修了 `b == null` 时拿自己跟自己比出 ×1.3 的问题。

**P1：第三方介入的正确性**

- **跨阵营会站到敌人那边**（`ThirdPartyIntervention.Execute`）。原版到场时
  `EncounterManager:79-88`：同阵营 → 站被追者同侧；跨阵营 → `StartBattleAction` 加入
  **被追者的对面**（`:25-30`）。所以追「想加入那一方」的队长只有同王国才碰巧对，
  同盟/中立/另一王国会站到敌人那边，而日志写「→ 增援恩人 站 守方」。
  现在追**对面那一方的队长**，两条分支都落到想要的边；「应验」日志会打
  「期望站 X，实际 Y ← 站错了！」并在不符时打 Warn。
- **收单要撤移动令**（`ReleaseOrder`）。原来只删字典，部队带着 `EngageParty` 继续追旧目标，
  战斗结束后会追出新的遭遇战。现在夭折/战斗结束都会 `SetMoveModeHold()`
  （只在它还追着我们指定的目标时撤，AI 自己换了令就不动它）。
- **`BattleId` 改为一见就分配**（`ConditionalWeakTable` + 序号）。原来每次用
  「攻方队长 > 守方队长 @ 坐标」现算，而 `MapEventSide.LeaderParty` 是 `internal set`、
  队长中途离场会被改写 → `OnMapEventEnded` 算出的 id 与开场不同，三张记账表漏删、
  `CloseOrders` 收不到、订单只能等 48 小时按「夭折」收场。
- **玩家部队保护改用 Coop 的权威判定**。`Hero.IsHumanPlayerCharacter` 是 `this == MainHero`、
  `Clan.PlayerClan` 是 `PlayerDefaultFaction`，在专用服务器上对连进来的真人恒为否，
  于是真人玩家的部队会被当第三方拉走、还会被改士气。现在反射
  `GameInterface.Services.MobileParties.Extensions.MobilePartyExtensions.IsPlayerParty`
  （有则用，解析不到退回本地兜底并在启动日志里写 `玩家判定=coop|fallback`）。
- 顺手：`Run` 抛异常时回滚 `Handled`（原来这场永久跳过）；补令前判目标 `IsActive`；
  记账表 2000 上限时把 `Handled`/`WavesLeft` 也清掉。

**P1：静默失效**

- **端判定改成编译目标**（`CoopEnv`）。原来靠进程名 / userDir / 命令行 / `ModInformation`
  四路启发式并首访问即永久缓存。实机日志：服务端 `modInfo=False` 只靠 userDir 命中，
  客户端进程名 `TaleWorlds.MountAndBlade.Launcher` 不含 "Bannerlord"（那条分支是死码）。
  现在 net6 → 永远权威端；客户端 DLL → 只有没装 Coop 的单机才当权威端。
- **一次性失败不再固化成永久失效**：`HarmonyReflection`、`IpcBridge`、`CoopUiExtender.HarmonyHook`
  的 `_failed` 改成 5 秒退避重试，只有「文件确实不存在 / 方法形状对不上」才算硬失败。
  原来一次瞬时失败会让百科分区、History 注入、恩怨对话、客户端模型补丁、事件 IPC 整局静默关闭。
- **事件缓存不再只取一次**（`EventsBridge.Request`）。删掉「Cache 里有就直接 return false」，
  只保留 10 秒冷却。原来每个英雄的「近期事件」会冻结在第一次打开那版，直到重启客户端。
- **换档不再串记忆**：服务端订阅 `CampaignEvents.OnNewGameCreatedEvent` 清
  `MemoryStore` + `WarExhaustion`（原来 `Clear()` 只有 `Import()` 调）；客户端在
  `OnSessionLaunched` 清本地镜像（它本来就不落盘）。
- **`ServerBootstrap` 收口**：原来 `targetOk || hooksOk` 就算装完，drive/marriage/tp
  一旦失败永不重试；`ai_enable=false` 时 IPC 安装失败也会被 `Installed=true` 封死。
  现在要求所有启用项都就绪才收口，状态变化才打日志。配套：`PersonalityHooks` 用
  `PatchedSet` 保证重试幂等（不会把同一个后置挂两遍、系数乘两次），`FailedTags`
  区分「配置关掉」与「真的失败」。
- **同进程第二个战役不再丢客户端播报**：删掉 `_loggedClient` 静态标记。
- **`ai_war_exhaustion=false` 真的不再累积**（原来只停效果不停累积，状态照涨照存盘）。
- schema 里 `personality_enable` 的文案改成与实现一致（它只管目标评分与百科，
  不是「性格系统总开关」）。

**P2：架构与工具**

- 删两处死代码：`Client\CoopEncyclopediaUi.cs`、`Client\LivingCharactersUiExtension.cs`
  （两个 DLL 里都编不进去：csproj 排除 + 首行 `#if` 双重排除，共 ~540 行；后者还
  `using` 了未引用的 `Bannerlord.UIExtenderEx`）。`MemoryEvent.Record(e, …)` 重载不再丢
  `ObjectId`/`VictimId`。
- 管理器 schema 从 23 个键补到 **43 个**（与 `Config` 读的键完全一致），
  包括四个核心域开关与 `ai_third_party_skip_player_battle` 这个应急开关。
- 新增 `tools\selftest-lcwire.ps1`（21 项）：验证 `TryPatch` 点名的 14 个后置方法真的存在
  （按名字反射改名是静默失效）、tag 不重复、Config 键集合 == schema 键集合、
  `ai_war_exhaustion` 真的拦累积。改任何 Harmony 目标名或配置键后跑一次。

### 未发布 — 「近期事件」不再重复显示原版已有的记录

**症状**（2026-11-27 截图）：一个刚结婚的人，百科右侧出现**三条结婚记录**——
「塞因和科林结婚了。」（原版）+「科林与塞因成婚。」+「塞因与科林成婚。」（我们，两个方向各一条）。

**根因**：原版日志表本来就覆盖了这几类事件，我们又从记忆流里各显示了一遍：
| 我们的 kind | 原版已有的日志 | 谁记的 |
|---|---|---|
| `battle` | `DefeatCharacterLogEntry` | `CommentOnDefeatCharacterBehavior`（`CharacterDefeated` 每条都记） |
| `marriage` | `CharacterMarriedLogEntry` | `DefaultLogsCampaignBehavior` |
| `released` | `EndCaptivityLogEntry` | 同上 |
| `fief` | `ChangeSettlementOwnerLogEntry` | `CommentOnChangeSettlementOwnerBehavior` |

**改法**：`HeroEventsLines` 拆成 `Resolve()`（判该不该显示 + 定方向）和 `StructuredLine()`（拼结构化行）：

- `battle` / `marriage` / `released` / `fief` 在显示层直接跳过（**记忆照存、行为照用**：
  好感/积怨/报恩判定都还在用这些记录，只是不再往百科里叠一条）；
- `kin_executed` 在看**凶手**那一页时不显示（原版 `CharacterKilledLogEntry` 已在凶手/死者两页都写过），
  在亲属那一页照旧显示（那是原版没有视角）；
- 去重键从「原始 observer/subject」改成「解出来的方向」——原来双向记录（战斗）和一对多记录
  （每个亲属各记一条）会在同一个人的页面上出现多条同义句子。
- 这一层现在只补**原版没有的**：掠村 / 亲属被处决 / 复仇誓言 / 第三方介入。

### 未发布 — 第三方介入：战斗期间时间照走（在飞订单 + 第二波）

**Coop 特有的问题**：单机里玩家进战斗时地图时间是暂停的，所以 PM「开场扫一次、下完令就不管」
没有副作用；Coop 里战斗期间时间照走，于是 ① 我们让部队「去战场」之后要**好几个游戏小时**才走到，
这段路正是「领主中途加入」的窗口，也最容易被冲掉（部队每小时自己的 AI 决策、被拉去打别的仗、
军团重组、被解散）；② 一场仗打很久，中途还会有别的部队自己进场，PM 只在开场判一次。

- **在飞订单**（无开关）：下单时记 `Party / Target / BattleId / IssuedHour / Deadline(+48h) / Retries`。
  `CampaignEvents.OnPartyAddedToMapEventEvent`（`MapEvent.AddInvolvedPartyInternal` 最后一行派发，
  每次有部队加入战斗都会响，**包括中途加入**）认出来是我们派的那支就打
  `[tp] 应验 … 已杀进战场 <id>（<动作>，路上 N 游戏小时，补令 M 次）`；
  `CampaignEvents.HourlyTickEvent` 每小时核一次——移动令被换掉（`TargetParty` 不对或
  `DefaultBehavior != EngageParty`）就**补令**（≤2 次），超 48 小时记 `[tp] 夭折`，
  战斗结束打「还有 N 支在赶路（没赶上）」。
- **第二波补扫**（`ai_third_party_waves`，默认 1；PM 是 0）：战斗还活着又有部队进场时再判一次附近，
  仍受每场 6 支总上限约束，只加人、从不踢人；设 0 退回 PM 行为。
- `selftest-lcai.ps1` 增加 4 条形状断言（`OnPartyAddedToMapEventEvent` / `HourlyTickEvent` /
  `MobileParty.TargetParty` / `MobileParty.DefaultBehavior`）。
- 新增配置键：`ai_third_party_waves`（默认 1，暂只在配置文件里）。

### 未发布 — 第三方介入：第三支军队杀进来（PM 8 档动作）

PM `GrudgeBattleBehavior.ProcessThirdPartyInterventions` 的完整移植，也是「驰援」这个词真正的出处。

- **挂点**：战斗开场一次，两个口都接（`BattleId` 去重，谁先到谁处理）：主口是 Harmony 后置
  `MapEvent.Initialize`，兜底口是 `CampaignEvents.MapEventStarted`。
  排查记录：先只接事件口，冒烟 10 分钟一次日志都没有，差点误判成「事件在专用服务器上不回调」；
  加了 `Initialize` 后置 + 前 5 次开场探针才看清**那段时间根本没有新战斗**（存档里带着 9 场进行中的战斗，
  开局 20 秒内全部结束——读档恢复的那种不会再 `Initialize`，诊断行会打 `曾收到开场=否`）。
  跑出第一场新战斗后两个口都正常触发。另外 `AccessTools.Method(type,"Initialize")` 会命中基类
  `MBObjectBase.Initialize()` 被 Harmony 拒绝，得按「前两个参数是 `PartyBase` + 声明类型是 `MapEvent`」精确定位。
  扫 `StartFindingLocatablesAroundPosition(战场, ai_third_party_radius=45)` 内的第三方部队
  （PM 是遍历全局 `MobileParty.All` 数到 120 就 break），跳过已在战斗 / 在聚落 / 无首领 /
  玩家的队伍 / 军团非军团长成员 / 事件双方队长。
- **决策**：`PersonalityModifiers.DecideThirdParty`（纯函数）逐行照搬 PM 的优先级链——
  绕道而逃(0.7) → 背刺倒戈(叛徒 0.6 / 荣誉≤−1 时 0.25，×0.7) → 复仇攻击(0.5) →
  增援恩人(慷慨档 +0.2/−0.15) → 侠义相助(0.6+0.15+0.15) → 间谍渗透(0.4) →
  趁火打劫(0.35+0.15+0.1) → 观望。先命中先生效。
- **执行**：`SetMoveEngageParty(那一方的队长部队)` + `ApplyPersonalityStance` +
  士气（+8 / +10 / +6 / −12 且被辜负方再 −15 / +3 / −5，PM 原表）。每场最多 6 支。
- **两处工程差异（不改概率）**：
  1. 掷骰换成「战斗 StringId + 部队 StringId」派生的确定性伪随机，不碰 `MBRandom` 全局流
     （Coop 双端都在跑原版 AI，服务端多抽随机数会让两边随机流错位）；
  2. 下移动令前先问 `MapEvent.CanPartyJoinBattle`（原版：与加入方所有人不交战、与对面所有人交战）。
     PM 不问，于是经常「部队走过去 → 站不上队 → 被 `ResetUnsuitablePartiesThatWereTargetingThisMapEvent`
     按成 SetMoveModeHold」白跑一趟；我们直接跳过并记 `[tp] 无法站队`。
- **记忆层**：新增 `MemoryStore.GetGratitude` / `HasHelp`（只算正记录，对应 PM `HasHelpRecord`），
  与 `GetHarm` 对称，供「报恩 / 倒戈」判定。
- **事件**：每次介入写一条 `tp_reinforce` / `tp_chivalry` / `tp_revenge` / `tp_betray` /
  `tp_spy` / `tp_loot`，走已有 IPC 通道进百科「近期事件」和原版右侧事件列表；
  被背刺是重梁子（−0.7×0.8），够分量当场触发复仇誓言。
- **配置**：`ai_third_party`（默认开）、`ai_third_party_radius`（45）、`ai_third_party_max`（6）
  已进管理器面板；`ai_third_party_events` / `ai_third_party_morale` /
  `ai_third_party_skip_player_battle` 只在配置文件里。
- **自检**：`selftest-lcai.ps1` 新增 11 条原版成员形状检查 + 16 组决策断言
  （8 档动作各一组 + 4 组优先级 + 2 组边界：掷不中、null 掷骰）。
- **干跑**（`ThirdPartyIntervention.DryRun`，由 `LivingCharacters.selftest` 触发）：拿真实英雄当攻/守
  统领，把地图上各部队逐个判一遍、只打日志不动手，用来验证「特质 + pm_ 标签 + 恩怨记录 → 8 档」这条
  数据链在活对象上通不通。实测输出：地图上 208 支有首领的部队，判了 10 支——
  观望 ×2、趁火打劫 ×4（狡诈/残忍性格）、侠义相助 ×3（荣誉性格 / 英雄气概 ×2）、绕道而逃 ×1（胆小特质）。
- 对照表「行为触发」sheet 的「第三方介入」从「未搬」改成「已搬」。

### 未发布 — 恩怨机制：复仇誓言 + 追击宿敌 + 对话解释

先弄清原版有什么：`LogEntry.AsReasonForEnmity(h1, h2)` 让日志「说明两人为什么敌对」，
但**全游戏只有两个类实现它**——`CharacterKilledLogEntry`（被杀/处决）和
`CharacterInsultedLogEntry`（侮辱，11 种 `ActionNotes`，含复仇）；而且**唯一消费方**是
`LordConversationsCampaignBehavior.GetReasonForEnmity(lord1, lord2, talkTroop)`
——对话里挑一条历史评论解释恩怨（找不到就 `I'm not sure why`），**没喂给 AI 决策**。
（截图里那三条「发誓要报复」还是 `BackstoryCampaignBehavior` 写死的 1080 年前史。）

我们补的是原版缺的那几条：

1. **积怨判据** `MemoryStore.GetHarm(observer, subject)`：只算**负记录**的衰减值（不和好感平均，
   好事冲不淡）。配套 `HasHarm` / `HasKind` / `GetStrongerHarm`，对应原版 `AsReasonForEnmity` /
   PM `HasHarmRecord` 那个概念。
2. **复仇誓言**（新事件 `revenge_oath`，配置 `revenge_oath` 默认开）：输仗 / 丢城 / 村子被烧 /
   亲属被处决使积怨到 **0.35** 时立一条「{A.LINK}发誓要报复{B.LINK}。」——措辞照原版
   `{INSULTER.LINK}发誓要报复{INSULTEE.LINK}。`（`std_action_strings` id `8Klpa7Xa`），
   **带百科链接**，每对只立一次。
3. **追击宿敌**（补上 PM 四档里一直缺的那档，配置 `ai_drive_revenge` 默认开）：
   `pm_vengeful` 或 好战 > 0.45，且半径 50 内有「交战方 + 自己记过他仇」的领主 → `EngageParty`。
   档位顺序对齐 PM：驰援 → **宿敌** → 扑杀 → 回防。
4. **对话解释**（`Client\EnmityDialoguePatch.cs`）：后置 `GetReasonForEnmity`，
   **只在原版只能给「I'm not sure why」时**，用积怨补一句「{A.LINK}对{B.LINK}怀恨在心。」，
   原版自己的理由优先。

- `selftest-lcsection` 增加断言：`GetReasonForEnmity` 上有 1 个后置。
- 对照表「行为触发」sheet 的「追击宿敌」从「未搬」改成「已搬」，说明里写了判据来源。

### 未发布 — 厌战倍率默认改 0.5，并接到管理器的「模组配置」面板

- `ai_war_exhaustion_scale` 默认从 `1.0` 改成 **`0.5`**（= 约 52 个游戏天到 PM 的临界值 70；
  1.0 是 26 天，一场中等长度的战争就吃满）。
- `ai_drive`（替 AI 改行动，越线项）默认从 `false` 改成 **`true`**（2026-11-26 按用户要求）：
  新装的服务器开箱就有「驰援友军 / 扑杀弱敌 / 回防老家」，不用先去配置里找开关。
  代码默认（`Config.cs`）与面板默认（`schema.json`）同时改，避免"面板显示开、实际关"。
  已有配置里显式写了这个键的仍以文件为准。
- `tools\manager` 新增 **`livingCharacters` 段**（15 项），管理器里可直接调：
  `enable` / `ai_enable` / `personality_weight` / `ai_weight` / `ai_max_delta` /
  `ai_war_exhaustion_scale` / `ai_war_exhaustion` / `ai_battle_stance` /
  `ai_drive` / `ai_drive_per_hour` / `ai_wage` / `ai_size_limit` / `ai_influence_cost` /
  `memory_enable` / `show_numbers`。
  厌战倍率按 PM 的滑杆说明给了 0.1~3.0（PM 自己是 0.2~3.0），步长 0.05。
- **修一个会丢配置的 bug**（面板第一次上线就踩到）：原来保存是**整段覆盖**，
  面板里没列出的键会被删掉。实测用户那份 `livingCharacters` 里有 `ai_drive_move` / `debug_log`，
  当时不在 schema 里 → 点一次保存就悄悄退回代码默认值。现在 `__cmApplySections` 改成
  **按已有值合并**（`Object.assign({}, existing, incoming)`），面板只覆盖它认识的键；
  `selftest-jsonc.js` 的第 6 组断言从「已有段应被替换」改成「未列出的键保留」钉住这个行为。
- 面板字段从 15 项补到 **18 项**（补 `ai_drive_move` / `ai_drive_reinforce` / `debug_log`）。
- 段清单是**写死**的，两处都要改：`main-append.js` 的 `__CM_SECTIONS`（读/写）和
  `coop-mods.js` 的 `loadInto()`（初次渲染）。只加 schema 字段面板会是空白。
- 因为注入是幂等的（认 `coop-mods:begin` 标记），改过 `main-append.js` 必须
  `apply.ps1 -Remove` 再 `apply`，否则主进程那段不会更新（这次确认过：
  只跑 apply 时 `__CM_SECTIONS` 仍是旧的两段）。
- 核对：注入后 `dist-electron\index.js` 里是
  `__CM_SECTIONS = ['familyRules','multipleFix','livingCharacters']`，
  `dist\coop-mods-schema.js` 的段是 `{familyRules:34, multipleFix:11, livingCharacters:15}`；
  `selftest-jsonc.js`（真实配置演练，定位到 3 个段）与 `selftest.js`（8 组断言）都通过。

### 未发布 — 「近期事件」改走原版右侧的事件记录列表（不再自建折叠框）

原版人物页右侧那块本来就是「事件记录」：
`@LastSeenText`（上次出现在…）+ 一条分隔线 + `{History}` 列表（带日期的条目）。
`History` 是 `EncyclopediaHeroPageVM.History`（`MBBindingList<EncyclopediaHistoryEventVM>`），
每个条目只是一个 `IEncyclopediaLog` 的包装：`HistoryEventText = log.GetEncyclopediaText()`、
`HistoryEventTimeText = log.GameTime.ToString()`。

- 新增 `Client\EncyclopediaHistoryPatch.cs`：后置 `EncyclopediaHeroPageVM.Refresh()`
  （它开头 `History.Clear()`、结尾填好原版条目），把我们自己实现的 `IEncyclopediaLog`
  （三成员接口，纯显示层，**不进存档、不进 Coop 同步**）按时间插进这个列表。
  排版、日期、分隔线全部由原版 `EncyclopediaSubPageHistoryElement` 负责 → 样式自动一致。
- 顺序：反射读原版条目背后的 `_log.GameTime`（`ToDays`）做时间归并；字段名对不上就退化成插到最前面。
- 自建的「近期事件」分区改成**默认关**：新配置 `encyclopedia_events_section`（默认 `false`）；
  `encyclopedia_events` 仍是总开关，现在指的是"注入原版列表"。
- 协议补 `day` 字段：`@1|kind|actor|target|object|victim|day|兜底`，解析兼容老的 7 段格式。
- `selftest-lcsection` 增加断言「原版 History 注入」，确认 `HeroPageVM.Refresh` 上有 1 个后置。
- **条目里的名字改成可点跳转**（和原版一致）：原版那栏的 `RichTextWidget` 带
  `Command.LinkClick="ExecuteLink"`，只要文本里是 `HyperlinkTexts` 生成的链接标记就能点进百科
  —— 原版 `{INSULTER.LINK}发誓要报复{INSULTEE.LINK}。`（`std_action_strings` id `8Klpa7Xa`）
  就是这么来的。我们改用同一套写法：`{=!}{A.LINK}击败了{B.LINK}。` +
  `StringHelpers.SetCharacterProperties` / `SetSettlementProperties`，拿不到人时退回纯文本。
- **修文案**：「尼丰劫掠了泰伊思」读起来像人劫掠了人。原因是老记录没有 `ObjectId`（村子），
  退回时直接用了村子主人的人名。现在没村子名就说「…劫掠了{B}的村子。」，
  新记录带 `ObjectId` → 直接报村名。
- ⚠️ 这次只改了「我们插入的条目」；原版条目（发誓要报复 / 被俘 / 对某人的死负有责任）本来就是
  原版日志，不动。

### 未发布 — 修百科区块的左对齐 + 「近期事件」本地化

**1. 决策倾向 / 性格维度没靠左（截图实测）**

根因不是布局代码写错，而是**笔刷**：原版 `Encyclopedia.Stat.DefinitionText` 和
`Encyclopedia.Stat.ValueText` 在 `Modules\SandBox\GUI\Brushes\Encyclopedia.xml` 里都是
`TextHorizontalAlignment="Center"`（原版拿它们画定宽数值列，居中才对）。
我们把这些笔刷用在 `StretchToParent` 的整行文字上，于是**整行被居中**，看起来像「缩进到第二列」。

- 修法：`libs\CoopUiExtender\SectionRenderer.NewLine` 改用 `Brush.Clone()` + 左对齐的**副本**，
  不修改共享笔刷（原版界面不受影响）；`UiTheme.LinesAreLeftAligned` 可一键退回。
- 枚举 `TextHorizontalAlignment` 在 `TaleWorlds.TwoDimension` 里，共享库刻意不引用游戏程序集，
  所以走反射设值（`Enum.Parse(propType, "Left")`）；属性缺失/克隆失败都只降级不回退崩溃。
- `selftest-lcsection` 增加事件文本解析/兜底的断言。

**2. 「近期事件」半中半英（`Wusur of the Jawwal 释放了 Hashan。`）**

根因：句子是**服务端**拼的，服务端是专用服务器、没有中文语言包，`Hero.Name.ToString()`
出来就是英文；名字一旦拼进字符串，客户端再也翻不回来。

- 协议改成「只传 id」：`HeroEventsLines` 现在产出结构化行
  `@1|kind|actorId|targetId|objectId|victimId|兜底文本`，客户端用**自己的语言**
  把名字查回来再拼句子（`HeroEventText`，新增）。
- 记忆记录新增两列：`ObjectId`（掠村/围城的聚落）、`VictimId`（被处决者），
  存档格式 7 列 → 9 列（**老存档读 7 列仍可用**，缺的按空处理）。
- 措辞对齐官方简体中文（`Modules\Native\ModuleData\Languages\CNs\std_*_zho-CN.xml`）：
  处决用官方的被动式 `{HERO}已被{KILLER}处决。`、占领用「占领了」、释放用「释放了」、成婚用「成婚」，
  并按中文习惯**不加空格**。
- 兜底：查不到人（已死/不在对象表）就退回服务端那句话，不会显示 `@1|...` 原始串。
- **双端必须同时更新**：老客户端收到 `@1|...` 会原样显示；老服务端发的英文句子新客户端能照显（只是没翻）。

### 未发布 — 搬 PM 的算分层 + 「驰援友军 / 战场主动性」（第一批）

**新搬的公式（全部照抄 PM，出处与 clamp 写在注释里）**

`PersonalityModifiers` 新增 9 条：

| 方法 | PM 出处 | clamp |
|---|---|---|
| `TargetAttackBias` | `GrudgeSystem.GetAttackBias` | 0.5 ~ 1.8 |
| `TargetReinforceBias` | `GrudgeSystem.GetReinforcementBias` | 0.1 ~ 2.5 |
| `WeiZhaoBias` | `StratagemSystem.GetWeiZhaoBias` | 固定 1.35 |
| `BorrowSwordBias` | `StratagemSystem.GetBorrowSwordBias` | 1 + 0.3/0.35/0.2 |
| `BetrayalChance` | `BetrayalSystem.GetBetrayalChance` | 0 ~ 0.7 |
| `EmptyCityBluff` | `StratagemSystem.GetEmptyCityBluff` | 0 ~ 0.5 |
| `WarExhaustionRulerFactor` | `WarExhaustionBehavior.RulerFactor` | 0.5 ~ 1.6 |
| `WarScoreByExhaustion` / `PeaceScoreByExhaustion` | `DeclareWarScorePatch` / `DeclarePeaceScorePatch` | — |

接线：

- **行军目标分**（`TargetScorePatch`）：好感 × 性格档 × 恩怨偏向（围城/劫掠用攻击偏向、守城用回防偏向）× 围魏，
  合成后**先钳 0.6~1.6，再对「自己正在围攻的那座城」×1.4** —— 顺序和 PM 一致（钳在里面、1.4 在外面）。
- **宣战分**：再乘借刀（`(bias−1) × 0.5 权重`）× 厌战系数。
- **议和分**：乘厌战系数。
- **自动战斗优势**：攻守双方各 `−背叛率 × 0.3`；守方再 `+空城计 × 0.5`（攻方多疑/犹豫反而帮守方）。
- 新增 `Server\WarExhaustion.cs`：按「受影响的国 → 对手」分桶累积 0~100，**9 个事件源**
  （战斗结束按伤亡/掠村 +8/领主被杀 +12/被俘 +8/丢城 +18/商队被毁 +7/围城 攻+4 守+8/每日每对 +2.5/议和清零），
  每次累积乘该国统治者的性格系数。存档键 `LC_WarExhaustion`。
- **战场主动性**：战斗结束后给双方统领 `party.Ai.SetInitiative(1+好战*0.3+冒险*0.2, 避战项, 24 小时)`，
  外加 `pm_ironwill +8` / `pm_veteran +4` / `pm_coward −6` 士气（PM `ApplyPersonalityBattleStance`）。
- 驱动补丁新增 **驰援友军**档，三档顺序改成 PM 的 驰援 → 扑杀 → 回防；
  **回防条件改成 PM 的「自家老家 + 离家 > 30，且老家没被围」**（原来用 `IsThreatened`，把排除条件当成了触发条件，方向反了）。
- 找目标改用原版空间索引 `MobileParty.StartFindingLocatablesAroundPosition`，不再全表扫 `MobileParty.All`。
- `PersonalityTraits.HasTag`：定长缓冲，给公式表用；`GetIds` 与它共用同一实现，**输出逐位不变**。
- 新配置项：`ai_battle_stance` / `ai_war_exhaustion` / `ai_war_exhaustion_scale` / `ai_drive_reinforce`。

**对照表更正**（`docs\性格输入源-对照表.xlsx` 的「行为触发」sheet 已用脚本重新生成）

- 怯战撤退：触发时机是 `MapEventStarted`（不是 Ended），而且 PM **只打日志**，没有移除队伍
  （原版 `MapEventSide` 只有 `Surrender()`，没有「退出战斗」的公开方法）→ 状态改「半可做（只能搬成日志）」。
- 袭商队：突袭概率是 **0.12**，0.04 是同一段里侠义护送那支。
- 回防老家：「离家 > 30」是**触发**条件、「老家被围」是**排除**条件；我上一版说明把这一条说反过一次，已改回。

**这一批没做**

- 停战 / NAP：不是搬公式，要新写「条约状态 + 每周撮合 + 撕约惩罚」，而且状态要不要跨端同步没有现成答案 → 单独排期。
- 追击宿敌：缺「按 Kind 查恩怨」的入口（`MemoryStore` 存了 Kind，但只暴露了混合后的 `Affinity`）。
- 处决/释放俘虏、第三方介入、袭商队、统治风格：下一批（会改世界状态，要先实测）。

**验证**

- 四个离线自检全过；`selftest-lcai` 的 12 个数值与改动前**逐位相同**
  （1.518 / 0.600 / 25.0 / −25.0 / 1.780 / 0.400 / 1.910 / 3.500）。
- 构建：client 100864 B（SHA256 前 16 位 `21EB16E02BAF0849`）、server 97280 B（`4A0DC61FF0441B87`）。

**实测（专用服务器 8x，同一存档跑两轮：480 s + 300 s）**

| 指标 | 第一轮（≈4 个游戏月） | 第二轮（≈34 游戏天） |
|---|---|---|
| 目标评分调用 | 26810 次 | — |
| 恩怨偏向 ≠1 的比例 | 16025 / 26810 = 60% | — |
| 总乘数被 PM 上限 1.6 钳住 | 9971 / 26810 = 37% | — |
| 总乘数被下限 0.6 钳住 | 514 / 26810 = 2% | — |
| 驱动命中：扑杀 / 回防 / 驰援 | 1339 / **382** / 1 | 747 / **149** / 1 |
| 战场主动性（`Ai.SetInitiative`） | 6 次 | 5 次 |
| 厌战桶数 / 最高值 | — | 12 桶，`aserai|khuzait` 26 天涨到 74.3（≈2.85/天） |
| ERROR | 0 | 0 |

- **回防从「几乎不触发」变成真在动**：旧实现用 `IsThreatened`，两轮下来一次都没命中；改成 PM 的
  「自家老家 + 离家 > 30」之后，同一个存档一轮就 382 次（占驱动命中 22%）。这是这批改动里最容易看见的差别。
- **驰援只命中 1 次/轮**：条件（同阵营 + 正在打 + 半径 60）本来就罕见，属正常；
  `drive 检查` 行里 `驰援条件=N 有友军=0` 能区分「没资格」和「没目标」。
- **37% 的评估被 1.6 钳住**：恩怨偏向自己在 PM 里就能到 1.8（关系 <−10 就开始线性加，`|rel|×0.025`），
  叠上性格档很容易顶到上限。这是 PM 的原样行为，但意味着**敌对国家之间的目标选择会被压平**。
  想缓一档就调小 `personality_weight`（0.6 左右），或单独加 `ai_grudge_weight`。
- **厌战涨得比想象快**：每日 +2.5，两次乘统治者系数，实测 ≈2.85/天，26 个游戏天就到 74（PM 的
  `IsCritical` 阈值 70）。也就是说一场持续一个月的战争就会把宣战分压到 ×0.5、议和分抬到 ×1.8。
  嫌快就调 `ai_war_exhaustion_scale`（0.2 会变成 ~5 个月到 70）。
- 唯一一条 WARN 是启动期的 `target-score patch not ready: campaign/models null`，读档后正常重试（老问题）。


### 未发布 — 去掉性格缓存（实测成本 ≈ 单核 1.5%）

- **问题**：`PersonalityCalculator` 原来有一张 `Dictionary<string, PersonalityVector>` 缓存，键只有 `StringId`，
  而它的输入会变：`AgingCampaignBehavior.OnHeroReachesTeenAge`（NPC 成年时重写 `DefaultTraits.Personality`
  的 5 个特质）、读档时 `CharacterData` 反序列化重写特质（`StringId` 是 `lord_1_1` 这种，跨存档稳定）、
  `Hero.OnDeath` 把 `_heroTraits` 置 null。而 `ClearCache()` **全仓零调用者**——第一次算完就永久冻结：
  同一进程里换档会串值，百科先看过少年页的人成年后不再更新。
- **改法**：整张缓存删掉（连带 `ClearCache()`）。`Compute` 拆成 `Compute`（计量外壳，`try/finally` 记时间）
  + `ComputeCore`（纯计算，逻辑没有任何改动）。
- **实测成本**（专用服务器 8x、2210 个活英雄、跑 10 分钟）：

  | 指标 | 数值 |
  |---|---|
  | 单次 `Compute` | 2.0–2.5 µs |
  | 一次全表重算（2210 人，含指纹哈希） | 5.7–7.2 ms |
  | 峰值调用量 | 40.1 万次/分钟 |
  | 峰值 CPU | **937 ms/分钟 ≈ 单核 1.6%** |
  | 稳定后调用量 | 8–17 万次/分钟（0.3–0.5%） |
  | 10 分钟累计 | 201.8 万次 |

  缓存能省下的就是这部分（命中约 0.1 µs/次），即峰值约 1.5% 单核。
- **确定性验证**：新增开局全表指纹 `[perf] 全表重算 … digest=0x… days=…`——FNV-1a 64，
  按 `StringId` 排序后折入每个英雄的 10 个 float 位模式，与遍历顺序无关。
  两个独立进程同时从同一存档开局，指纹完全一致：`0xD67F20A57D26F7BD` / `heroes=2210` / `days=91887.07`。
- **行为变化**：`Hero.OnDeath` 会清空 `_heroTraits`，所以百科里**已故英雄现在只剩 id 派生那部分性格**
  （`pm_*` 标签 + 抖动），原版 22 个特质读到的都是 0。以前是靠缓存留着生前那份值——待决定是否保留。
- 新增临时计量 `[perf] 性格计算 N 次/分钟 平均 X µs …`（`LivingCharactersBehavior.OnTick`，每分钟一行），
  结论定了可以连同 `TakeStats` 一起删。

### 未发布 — 盘清 PM「性格 → 触发行为」那一层（新增「行为触发」表）

- **先纠正一个说法**：之前汇报里讲的「56 个 tick 行为」不准确。56 是 PM 的 `CampaignBehavior` 总数
  （57 个，去掉基类），不是「会触发行为的东西」的个数。把 `PersonalityMatters.Gameplay` /
  `.Reinforcement` / `.AdviceSystem` 全部文件逐个看下来，这 57 个的真实分布是：
  - 真正会**改变大地图队伍走向**的：**4 个**——性格驱动系统、第三方介入（`GrudgeBattleBehavior`）、
    劫掠型领主袭商队（`NonWarPersonalityBehavior`）、玩家下令的剿匪/巡逻（属于玩家功能）。
    前两个才是「性格触发行为」。
  - 只改世界数值（繁荣/忠诚/治安/关系/婚姻/金钱）：约 12 个。
  - 只改算分（目标分/宣战分/战斗优势/厌战）：8 个，全是 Harmony 乘数，不改行为类型。
  - 纯玩家体验（送礼/复仇给钱/锦标赛/间谍/雇佣兵声望/玩家特质成长/事件面板）：约 15 个，
    全部以 `Hero.MainHero` 为存在前提，专用服务器上等于空转。
  - 纯记录/账本/记忆/日志/UI：约 18 个，不改变任何世界状态。
  结论：PM 的「成熟」主要在**算分层**（乘数覆盖广、数值调得细），**触发层**其实只有 2~3 个入口做得深。
- **驱动系统（`PersonalityDrivePatch`，全 PM 唯一改写 `ref AiBehavior` 的补丁）有 4 种冲动，我们只搬了 2 种**：

  | 冲动 | 性格条件（PM 原文） | 动作 | 半径 | 我们 |
  |---|---|---|---|---|
  | 驰援友军 `ReinforceAlly` | `pm_chivalrous` 或 忠诚 > 0.35 | `SetMoveGoToPoint`（同阵营正在打的那支） | 60 | ✅（2026-11-26，见上一条） |
  | 追击宿敌 `RevengeRival` | `pm_vengeful` 或 好战 > 0.45 | `SetMoveEngageParty`（需先有恩怨记录） | 50 | ❌ 未搬（缺按 Kind 查恩怨） |
  | 扑杀弱敌 `HuntWeakParty` | `pm_ruthless` 或 劫掠 > 0.4 | `SetMoveEngageParty`（敌方 < 自己一半） | 45 | ✅ |
  | 回防老家 `DefendHomeland` | `pm_coward` 或 守成 > 0.45 | `SetMoveGoToSettlement`（老家） | — | ✅（条件已对齐） |

  四者共用：强度须 ≥ 0.5、每队 6 游戏小时冷却、全球每 tick 最多 3 队；
  命中后把主动性分数直接写成 `1.5f`，正好越过原版 `bestInitiativeBehaviorScore > 1f` 的采纳门槛。
- 新增 `docs\性格输入源-对照表.xlsx` 的 **「行为触发」sheet（29 行）**，按四层分类：
  A 改队伍（10 条）/ B 改数值（11 条）/ C 只算分（5 条）/ D 玩家·UI（3 条），
  每行给出「触发时机 / 性格条件（原文阈值）/ PM 执行的动作 / 频率·上限 / 大地图可见 / 我们状态 / 说明」。
  `汇总` sheet 同步补了「两层结构」与「我们与 PM 的差距」两节。
- 顺带修掉生成脚本的一个老 bug：`widths` 多了一个元素，导致「说明」列实际只有 16 宽（上一版表格说明列一直被挤）。
  现在按列数生成，并给每个 sheet 按内容算行高（openpyxl 不会自动撑高）。

### 未发布 — 补上 PM 的性格输入源（17 块特质）

- **问题**：`PersonalityCalculator` 只有原版 5 特质 × 等级 × 0.5，单维理论最高 ±0.30（+抖动 ±0.08）。
  而 PM 的 clamp（[0.3,2.5]）和驱动阈值（0.45）是按 ±0.8~1.0 的输入调的。
  结果：15 个域的乘数只发挥约六成，驱动的硬阈值**物理上到不了**
  （2026-11-26 冒烟实测：`drive 检查=74/小时，回防条件=0 扑击条件=0 命中=0`）。
- **改法**：照抄 PM `TraitVectorSystem.CalculatePersonalityVector` 里的 17 个条件块，数值一位不改：
  技能类 10 块（`Commander` / `Siegecraft` / `ScoutSkills` / `Surgery` / `RogueSkills` /
  `SergeantCommandSkills` / `Trader` / `Thug` / `Smuggler` / `NavalSoldier`）、
  Persona 4 块、政体 3 块。全部是「`GetTraitLevel > 0` 加一次」的平坦加成。
  新增 `PersonalityCalculator.AddFlat` 承载这些块（带 try/catch，特质缺失就跳过）。
- **28 个 `pm_*` 自定义特质也一并做了**（新增 `PersonalityTraits.cs`）：
  数值逐条照抄 PM 的 `CustomVectors`；**分配方式不同**——PM 随机抽完存自己的存档（还能被事件增删），
  我们用 `Hero.StringId` 的 FNV-1a 哈希**确定性抽取**，同一英雄永远同一组，
  双端一致、不占存档、不需要网络同步。一人 2~4 个（基准 2，再按哈希掷两次）。
  百科「人格倾向」新增一行 `特质  狂战士、守将`；纯文本兜底也加了 `【特质】`。
- 实测（离线 800 个 id + 单实例 150 s）：仅特质层单维最大绝对值 **中位 0.40 / p90 0.60 / 最大 0.85**；
  目标评分乘数从 `p90≈1.17` 抬到 **中位 1.046 / p90 1.332 / 最大 1.556**；
  驱动从 **0 命中变成 613 次**（`[ai] 驱动 Aeron → 扑向 Voleric（好战=0.65 劫掠=0.23）`）。
- 只补 17 块时的中间实测（单实例 180 s）：`pers=x1.024 ~ x1.230`，维度多在 0.15~0.35，
  驱动仍是 0 命中 —— 说明技能块只加"宽度"（每块 +0.05~0.15，一个人通常只带 1~2 个），
  真正的高度来自下面那 28 个 `pm_*`。
- 新增 `docs\性格输入源-对照表.xlsx`（脚本 `tools\make-personality-sources-xlsx.py`）：
  57 行，逐条列出 PM 的全部输入源、触发条件、10 维数值、我们的实现状态。

### 未发布 — 把 PM 剩下能搬的都搬了（+8 个域 / +3 个双端数字 / +驱动）

按「43 个 patch 逐个过一遍」的结论，这一批补完 A 组（NPC 行为决策）和 G 组（界面可见的部队运营）：

- **A 组剩余 8 个**（服务端，纯乘数或加分）：
  | 域 | 挂点 | 配置 |
  |---|---|---|
  | 攻势巡逻 | `CalculateOffensivePatrollingScoreForSettlement` | 跟 `ai_enable` |
  | 守势巡逻 | `CalculateDefensivePatrollingScoreForSettlement` | 跟 `ai_enable` |
  | 结盟 | `AllianceModel.GetSupportScoreOfStartingAllianceForClan`（±25 分） | `ai_alliance` |
  | 盟友叫战 | `AllianceModel.GetScoreOfJoiningWar`（±18 分） | `ai_alliance` |
  | 贸易协定 | `TradeAgreementModel.GetScoreOfStartingTradeAgreement`（±20 分） | `ai_trade` |
  | 王国投票 | 反射枚举所有 `KingdomDecision` 子类的 `DetermineSupport`（≈±6%） | `ai_vote` |
  | 自动战斗 | `CombatSimulationModel.GetBattleAdvantage`（明细「指挥官性格加成」） | `ai_battle` |
  | AI 补兵 | `MobilePartyTrainingBehavior.OnDailyTickParty`（排玩家队伍） | `ai_troop_growth` |
- **G 组 3 个（双端）**：工资 / 带兵上限 / 军团影响力成本。
  这三个**界面会显示**，只改服务端会出现「显示 120 实际扣 90」，所以抽出共享的
  `ModelPostfixes.cs`：服务端由 `PersonalityHooks` 挂，客户端由新的
  `Client\LocalModelPatches.cs` 用反射版 Harmony 挂，公式同一份。
  开关 `ai_wage` / `ai_size_limit` / `ai_influence_cost`。
- **H：驱动（`Server\PersonalityDrivePatch.cs`）**：后置 `GetBestInitiativeBehavior`，
  直接改 `out AiBehavior`——这是整包里唯一「替 AI 下命令」的地方。先做两档
  （守成>0.45 回防老家；好战>0.5 或劫掠>0.4 扑附近弱队），限流 3/h、每队 6h 冷却，
  `ai_drive` 默认**关**，`ai_drive_move` 控制是否顺带 `SetMove*`。
  PM 的另两档（救友军 / 追宿敌）需要恩怨系统，等记忆层讨论后接。
- `tools\selftest-lcai.ps1` 扩到 14 个原版方法形状检查 + 第二批公式区间。
  实测：`TroopGrowth 1.270/0.730`、`Wage 0.890/1.110`、`Recruitment 1.680/0.500`、
  `VoteSupport 1.037/1.000`、`BattleAdvantage 1.518/0.600`、`AllianceSupport +25.0/-25.0`，PASS。
- 客户端 DLL 从 83456 → 90112 B，服务端 56832 → 73728 B（服务端仍待重启后部署）。

### 未发布 — 幅度改为照抄 PersonalityMatters

- `PersonalityModifiers` 重写：不再自己拍权重，**公式和 clamp 区间全部照搬 PM**
  （来源逐条写在方法注释里），只去掉两样 PM 专有的东西：
  `ApplyPlayerPersonality`（玩家性格修正，服务端没有玩家单例）和
  `TraitCombinationSystem.GetCombatBonus/GetDefenseBonus`（依赖 PM 的 15 种组合人格表）。
  | 域 | PM 公式 | 区间 | 旧值 |
  |---|---|---|---|
  | 宣战 | `1+(好战+冒险*0.5-外交*0.5-仁慈*0.3)*0.6` | [0.3, 2.5] | ±0.15 |
  | 议和 | `1+(外交+仁慈*0.5+经营*0.3-好战*0.3)*0.5` | [0.4, 2.0] | ±0.15 |
  | 围城 | `1+(好战+冒险*0.3)*0.6` | [0.4, 2.5] | ±0.15 |
  | 劫掠 | `1+(劫掠-仁慈*0.3)*0.7` | **[0.2, 3.0]** | ±0.15 |
  | 守城/巡逻 | `1+(守成+忠诚*0.2)*0.6` | [0.4, 2.5] | ±0.15 |
  | 投靠 | `1+(忠诚*0.35+社交*0.15+外交*0.2+关系*0.2+好感*0.2)*0.08` | ≈[0.92,1.08] | ±0.15 |
  | 好感 | 双方 `1+(社交+仁慈*0.4+忠诚*0.3-劫掠*0.2)*0.3` 取平均 ×(1+相似度*0.3) | 单侧[0.5,1.8] | ±0.15 |
  | 拉军团 | `1+(好战+忠诚*0.3+社交*0.2-经营*0.2)*0.5`，`<0.7` 否决 | [0.3, 2.0] | 无 |
- 新增 `PersonalityModifiers.Similarity`（10 维余弦）与 `RelationSide`，对齐 PM 的
  「关系涨落看双方相似度」。投靠/好感两个后置相应改成读双方（关系、好感、相似度）。
- `personality_weight` 语义改为「等比缩偏离量」：`1 + (PM系数 - 1) * weight`
  （weight=1 = PM 原值，0 = 全关），不再扭曲公式。
- `ai_max_delta` 默认值 `0.15 → 2.5`，降级为**安全上限**（PM 自己的 clamp 更紧）。
- 百科「决策倾向」跟着变：中立项判定放宽到 ±10%，百分比显示的是 PM 的真实幅度
  （例如劫掠可能显示 `激进（+91%）`）。
- `tools\selftest-lcai.ps1` 改为校验 PM 的区间。实测：
  `War 1.420/0.580`、`Peace 1.750/0.400`、`Join 1.056/0.944`、
  `RelationSide 1.450/0.550`、`CreateArmy 1.650/0.350`，
  `Target(好战向量) 围城 1.780 / 守城 0.400 / 劫掠 1.910`，`SafetyClamp(5,2.5)=3.5`，PASS。

### 未发布 — 性格真正参与决策（5 个域）+ 百科「决策倾向」

- **公式集中**：新增 `PersonalityModifiers.cs`（**双端共用**，不带 `#if`），所有「性格 → 决策系数」
  的公式只在这里。约定：返回乘数、`1.0` = 不改、raw ∈ [-1,1]、收口在 `1 ± ai_max_delta`。
  双端共用是为了让客户端显示的「决策倾向」就是服务端真正乘的那个数。
- **服务端挂点**：新增 `Server\PersonalityHooks.cs`（只在服务端），四个新域：
  | 域 | 原版方法 | 配置 |
  |---|---|---|
  | 宣战 | `DiplomacyModel.GetScoreOfDeclaringWar` | `ai_war` |
  | 议和 | `DiplomacyModel.GetScoreOfDeclaringPeaceForClan` | `ai_peace` |
  | 投靠王国 | `DiplomacyModel.GetScoreOfClanToJoinKingdom` | `ai_join` |
  | 人际好感 | `DiplomacyModel.GetRelationIncreaseFactor` | `ai_relation` |
  外加越线项 `CanLordCreateArmy`（`ai_army_ban`，**默认关**，开了会硬否决拉军团）。
  每处都是「后置 × 系数」，不改结果；参数一律用 `object[] __args` 取，
  原版改名/改参数名不会让绑定失败。启动日志：
  `[ai] 性格挂点 : war,peace,join,relation  maxDelta=0.150 weight=1.000`。
- **目标评分改用同一套公式**：`Server\TargetScorePatch.cs` 里原来硬编码的 `ArmyTypes` 分档搬到
  `PersonalityModifiers.Target`，并把伤害/性格两项都做成乘数后统一收口
  （`mod = (1 - ai_weight × 好感) × 性格项`）。旧版的 `0.85/1.15` 硬编码换成 `ai_max_delta`。
- **百科「决策倾向」**：`人格倾向` 分区新增一小块，显示 `对战争 激进（+8%）` 这样的
  一行两列（宣战/议和、投靠/好感），跟着各域开关走——服务端没挂那个域就不显示。
  行由 `PersonalityFormat.Tendency` 把系数翻成「词（百分比）」。
  数值那五行改由 `show_numbers` 控制（默认仍显示，行为不变）。
- **公共库**（`libs\CoopUiExtender`）：新增通用能力 `TextStyle.SubHeader` +
  `SectionContext.SubHeader(text)` + `UiTheme.SubHeaderBrush` / `SubHeaderMarginTop`，
  业务侧不再自己拼「小标题」控件。
- **新自检** `tools\selftest-lcai.ps1`：反射确认原版五个决策方法还在、返回类型没变
  （游戏更新改名先红灯）；直接调公式表验证系数都在 `1±ai_max_delta` 内、
  `personality_weight=0` 恒为 1.0、极端向量能顶到上限。
  当前输出：`War 极端=1.150 温和=0.850 weight=0 -> 1.000`，PASS。
- 记忆层**仍然只做记录**：除「好感 → 行军目标分」这一处外没有记忆驱动的行为；
  `ai_weight=0` 可彻底断开。记忆如何影响行为（俘虏处置、婚姻接受度）留待单独讨论。
- 对话/PM 的「建议 → AI」闭环按讨论结论**不移植**。

### 未发布 — 好感方向修正 + `personality_enable` 真正生效

- 修 `Server\TargetScorePatch.cs`：好感对 AI 目标评分的作用方向**写反了**。原来是
  `mod = 1 + ai_weight × 好感 + 性格项`（好感越高越爱去打人家），现在是
  `mod = 1 - ai_weight × 好感 + 性格项`，与需求文档 §5.7、MVP 方案 §7 一致
  （好感高 → 降低攻击/劫掠分；怨恨 → 提高）。
  验证：反编译 stage 里的服务端 DLL，`Postfix` 里确认是 `1f - aiWeight * Affinity + num`。
- `personality_enable` 从死开关变成真开关（之前只在默认值/日志里出现，全库没有判定点）。
  为 `false` 时：① AI 目标评分不再叠加性格项（记忆/好感项照旧）；
  ② 百科不登记「人格倾向」分区；③ 纯文本兜底只写「近期事件」。
  验证：`selftest-lcsection.ps1` 默认仍 PASS（2 个分区）；把同一份自检改成
  `PersonalityEnable=false` 再跑 → 1 个分区，日志多一行
  `[ui] personality_enable = false，不登记「人格倾向」分区`。
- README 补 `personality_enable` / `ai_weight` / `personality_weight` 三条说明，
  把「好感方向」写清楚，避免以后再搞反。

### 未发布 — UI 层抽到公共库 libs\CoopUiExtender

- 新增源码级共享库 `libs\CoopUiExtender`（`Api.cs` / `CoopUiExtender.cs` / `SectionRenderer.cs` /
  `HarmonyHook.cs` + `README.md`）：把「往原版 Gauntlet 页面插原版样式的可折叠分区」从本模组抽出来。
  业务只提供 `SectionSpec`（标题 + `Build(ctx)` 里加行），不碰控件、不碰页面 ViewModel、不写 Harmony。
  和 `libs\CoopDialogue` 一样编进各模组，**不新增模块**（不动 Coop 双端校验）。
- 本模组 `Client\EncyclopediaSectionPatch.cs` 从 938 行降到约 250 行，只登记
  `living.traits`（人格倾向）与 `living.events`（近期事件）两个分区；注入、折叠交互、布局探针、
  兜底（`OnFallback` → `EncyclopediaPatch.Render`）全部走公共层。
- 抗升级措施：`EncyclopediaDividerButtonWidget` 改为**反射创建**（类型名在 `UiTheme.DividerTypeName`），
  页面 VM 按**类型全名**惰性匹配。本模组不再引用
  `TaleWorlds.MountAndBlade.GauntletUI.Widgets`（构建后二进制里已搜不到该程序集名），
  该程序集换名/挪窝不会让 DLL 加载失败，只会让 `Install` 返回 false 并退回纯文本。
  游戏/Coop 更新时的改动顺序：`UiTheme` → `CoopUiExtender.cs` → `SectionRenderer.cs`，业务代码不动。
- 行为变化（同一批）：不再后置 `EncyclopediaHeroPageVM.Refresh`（内容改由业务 Tick 里的
  `Rebuild` 驱动）；分区标题「更鲜活的角色」→「人格倾向」；事件行笔刷改用
  `Encyclopedia.Stat.ValueText`；无事件时占位 `· 暂无相关事件`。
- `tools\selftest-lcsection.ps1` 改为验证「`LoadMovieAux` 上有后置 + 原版分区控件可反射解析 +
  两个分区已登记」。
- 插入位置改为「信息」和「好友」之间（`InfoContainer` 之后 / `AlliesDivider` 之前）：
  `AnchorSpec` 新增 `AfterWidgetIds` / `BeforeWidgetIds` 两种精确锚点，四级退让
  （精确控件 → 笔刷 → 容器末尾）。原版换 Id 只会让位置退化，不会让分区消失。
- 修分区顺序：两个分区锚点相同，第二个原本会插到第一个前面（「近期事件」跑到「人格倾向」上面）；
  现在插入时会跳过同容器里本库已插的控件再落位，保证 `Order` 顺序。
- 注：下面那条是抽取前的记录，其中「更鲜活的角色」标题与「后置 `Refresh`」两点已被上一条取代。

### 未发布 — 百科区块（方案 A）+ 读档 GameTexts 兜底

**百科**

- 新增 `Client\EncyclopediaSectionPatch.cs`：后置 `GauntletLayer.LoadMovieAux`，在
  `EncyclopediaHeroPage` 的 `RightSideList` 里、人物简介之后插入「更鲜活的角色」区块
  （标题 + 性情 + 两行 10 维数值 + 可选近期观察）；后置 `EncyclopediaHeroPageVM.Refresh`
  在页面重刷时更新文本。
  为什么不用 prefab/绑定：英雄页在 1.4.8 是生成式 prefab，XML 与 `WidgetPrefab.LoadFrom`
  都不参与，生成式路径也不查 ViewModel 绑定表（详见 `docs\archive\联机UI扩展-百科性格-方案.md`）。
- 新增 `Client\PersonalityFormat.cs`：区块与文本兜底共用的标签/数值格式。
- `SubModule` 客户端 tick 改为「先装区块，装不上才退回 `EncyclopediaPatch` 的纯文本追加」；
  `EncyclopediaSectionPatch.Tick()` 在「英雄页开了但区块一次没注入」时报警并自动回落。
- 新配置：`encyclopedia_section`（默认 true）、`encyclopedia_events`（默认 false）。
- `IsInformationHidden` 的英雄（没见过的人）不注入区块，避免性格变成免费情报。
- 区块结构：**标题 + 正文两个 `RichTextWidget`**（标题「更鲜活的角色」暖金 24 号），
  都是 `RightSideList` 里那个 ListPanel 的直接子控件、不包容器。
  第一版包 `ListPanel` 插入是"日志成功、屏幕上看不见"；改成直接插 RichTextWidget 后才显示出来
  （实测证据见方案文档 §8.5：简介 `y=352` 高 52，区块 `y=431` 高 104，宽度 932 与右栏一致）。
- 新增**「近期事件」可折叠分区**：直接 new 原版
  `EncyclopediaDividerButtonWidget`（箭头 `SPOptions.GameKeysgroup.ExpandIndicator` +
  金色标题 `Encyclopedia.SubPage.Header.Text` + 横线 `SPOptions.CollapserLine`），
  点一下收起/展开，外观和「信息 / 好友 / 敌人 / 家族」一致；列表每个事件一个 `RichTextWidget`。
  没有事件时整个分区不显示（该控件自己按 `ItemListWidget.ChildCount > 0` 判可见性）。
  `encyclopedia_events` 改为默认 **true**。
- 新增**「近期事件」服务端分发**：客户端那份 `MemoryStore` 只有本机观察到的事件，所以
  「某人的全部事件」走 Coop 的消息总线——`HeroEventsRequest/Response`（`[ProtoContract]` +
  `IMessage`），收发用 `MessageBroker.Instance` + `INetwork`（`Shared\{HeroEventsMessages,CoopIpc}.cs`）。
  服务端 `Server\HeroEventsServer.cs` 用 `MemoryStore.GetRecent(hero, local: null, 400)`
  取全量、去重后最多回 20 行；客户端 `Client\HeroEventsClient.cs` 打开英雄页时请求、
  应答在 Poller 线程只写缓存、游戏线程 tick 里刷 UI。
- 样式与交互按实测反馈修正：
  - 「更鲜活的角色」正文改用「信息」分区那两支笔刷（`Encyclopedia.Stat.DefinitionText` /
    `Encyclopedia.Stat.ValueText`），一行「性情」+ 五行两列数值；
  - 折叠按钮补 `DoNotPassEventsToChildren = true`（漏了它会被标题/横线吃掉点击）+
    `ExtendCursorArea*`，现在点标题/箭头/横线都能收起；
  - `HeroEventsLines.BuildLines` 保证非空：记忆记录（不按观察者过滤）+ 最多 6 行履历
    （出身、身份/年龄、配偶、子嗣），都没有就写「暂无记录」——避免分区被
    `ItemListWidget.ChildCount > 0` 自动隐藏成"没有这个模块"。
- 样式改成**两个原版样式的可折叠分区**（`EncyclopediaDividerButtonWidget` + 原版三支笔刷），
  和「信息 / 好友 / 敌人 / 家族」一致；空列表自动隐藏。
- 另加"布局探针"：插入 1.5 秒后检查两个分区/列表尺寸，两次都不正常就自动退回
  `EncyclopediaPatch.Render()` 的纯文本追加，保证"要么看到新块、要么看到老文本"。
- `csproj` 客户端/服务端各自新增 `Common` / `protobuf-net` / `protobuf-net.Core` 引用
  （只调用 Coop 公开类型，不引用 Coop.Core）。
- **IPC 拆成独立程序集 `LivingCharacters.Ipc.dll`**：服务端 .NET 6 的模块加载器会按文件名预加载
  被引用程序集并立刻 `Assembly.GetTypes()`，主 DLL 里只要有 `: Common.Messaging.IMessage`
  就会在 `Common` 未载入时抛 `ReflectionTypeLoadException`、服务器起不来（11:09 实测）。
  现在主 DLL 零 Coop 依赖，`IpcBridge` 等 Coop 的 `Common` 就绪后动态 `Assembly.LoadFrom` IPC 程序集；
  `build.ps1` 同时构建两个项目、stage 下两份 DLL。测试服冒烟：`Serving True`，
  `[ipc] 已加载 LivingCharacters.Ipc.dll` + `[events] 服务端已订阅事件请求`。
- `tools\selftest-lcipc.ps1` 改为直接测 IPC 程序集：protobuf 往返、
  `EventsBridge.StartClient` → `MessageBroker.Publish` → `DrainUpdatedHeroes`/`TryGet` 全链路，
  并断言主 DLL 不再引用 `Common`/`protobuf-net`。


**崩溃兜底**

- 新增 `Client\GameTextsGuard.cs`，四层，都不依赖"是谁清空的"：
  `GameTexts.ClearInstance` 前缀拦截（返回 false，不让文本表被清空）、`Campaign.OnDestroy`
  前缀探针 + 后置重建、0.5 秒看门狗、`WarmupCampaignUIHelper` 只在文本表健康时才预热
  `CampaignUIHelper`。另加 `GameTexts.Initialize` / `Game.Destroy` 两条只写日志的补丁做取证。
  新配置 `guard_game_texts`（默认 true，仅客户端）。
  崩溃根因是读档期 `GameTexts` 不可用后撞上 `CampaignUIHelper` 的静态构造
  （该类型一旦失败就永久失败），和百科 UI 无关（WER 故障桶一致）。
- 健康判据是**真查一次文字**（`FindText("str_party_morale")` 不抛异常且不是占位文本），
  不是看 `_gameTextManager` 是否为空：两轮实测证明字段非空时 `FindText` 仍可能 NRE。
- 预热时机改成 `OnGameStart` + 每 tick 健康即预热 + `OnSessionLaunched`：只要文本表有过
  健康的一瞬，`CampaignUIHelper` 就已经建好，之后文本表再坏也撞不到它。
- 崩溃点前最后一道保险：前缀 `MapInfoVM..ctor`（它的第一行就是
  `CampaignUIHelper.GetDenarTooltip()`，即触发静态构造的地方），前缀里先修文本表再预热。
- 新增 `tools\selftest-lcguard.ps1`：离线验证四层补丁真的挂上了，并验证
  "文本表不健康时不碰 `CampaignUIHelper`"、重建路径的异常被兜住。



**工程**

- `csproj` 客户端侧新增 `TaleWorlds.GauntletUI` / `TaleWorlds.GauntletUI.Data` /
  `TaleWorlds.Engine.GauntletUI` / `TaleWorlds.ScreenSystem` 引用，服务端 DLL 仍不含任何 UI 代码。
- 新增 `tools\selftest-lcsection.ps1`：离线验证两个后置真的挂在
  `LoadMovieAux` / `EncyclopediaHeroPageVM.Refresh` 上，并打印 `LoadMovieAux` 的实际签名
  （确认 `dataSource` 按名注入的前提）。
- 已知未验：真人客户端打开百科英雄页的实际显示效果。

## HOI

### 0.1.0 — 2026-11-27

- 新增模组 `mods\HOI`（单目标 `netstandard2.0`，客户端/服务端同一份 DLL）：
  任意两个王国进入战争状态时，在大地图上的客户端播放 HOI4 的 `player_declare_war_01`；
  战场/城镇等 Mission 内不播、不补播；专用服务器只记日志不放音。
- 战争检测用 250ms 轮询 `Kingdom.All` 的 `IsAtWarWith` 建快照 + 差集：
  首帧只建快照，避免读档/加入服务器时补响历史战争；再用 `StanceLink.WarStartDate`
  把「旧战同步」当回放跳过。
- 新增 `ModuleData\module_sounds.xml` + `ModuleData\project.mbproj` + `ModuleSounds\declare_war.wav`。
  **`project.mbproj` 必须列 `module_sounds.xml`**，否则 1.4.8 引擎不会加载非 Native 的
  module_sounds（实测服务器控制台只出现 Native 那一份）。
- 新增 `tools\selftest-hoi.ps1`：离线验证 DLL 加载、XML/音效文件、wav 格式、游戏 API 形状、
  `IsOnMap` 无战役安全、WarPair 差集、`OnSubModuleLoad` 不抛异常。
- 专用服务器冒烟（9 王国 / 6 交战对）：启动日志 `音效查询 'hoi/declare_war' -> id=1806`；
  测试触发器执行 `DeclareWarAction.ApplyByDefault(Northern Empire, Khuzait)` 后
  `[war] 新宣战 ... | 专用服务器，不播`。
- 音量控制：管理器「模组配置」新增 `hoi` 段（开关 + 0-100 `range` 滑块 + 「试听当前音量」按钮）。
  配置写 `CoopData\mod-config.json` 的 `hoi`；读不到退回 `ModuleData\hoi_config.txt`，默认 70%。
  模组启动时按百分比缩放 `declare_war_source.wav` 的 PCM 样本生成 `declare_war.wav`
  （不依赖引擎 volume 参数）；`apply.ps1` 会把原声拷成管理器的 `hoi-declare-war.wav` 供试听。
- `tools\selftest-hoi.ps1` 增加：未缩放源文件存在、`WavVolume.Apply(50%)` 峰值比 ~0.5、
  `HoiConfig` 能从 `mod-config.json` 读 `war_sound_enabled=false, war_sound_volume=35`。
- 已安装到本机客户端 `Modules\HOI` 与专用服务器 `engine\Modules\HOI`，服务器
  `server-config.json` 的 `modules` 加了 `"HOI"`，启动器 `LauncherData.xml` 已勾选 HOI。
- **播放 API 修复（2026-11-28）**：客户端日志里 21:58 的一次大地图尝试 `PlaySound2D` 返回 false，
  rgl_log 是 `Failed: getEventBySystemID 0` / `Could not start_oneshot_event_2d:1806`；
  1.4.8 的 `PlaySound2D` 播不了自定义 `module_sound`。改为依次尝试
  `MBSoundEvent.PlaySound` → `CreateEventFromString + Play` → `PlaySound2D` → `StartOneShotEvent`，
  成功即停，并在日志写 `[war] 播放方式: ...`。
- 已知未验：真人客户端在大地图听到音效、在战场里确认不播。