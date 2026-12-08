using System;
using System.Globalization;
using System.IO;
using System.Text;
using CoopBridge;

namespace MultipleFix
{
    /// <summary>
    /// 本模组的配置：默认值写在代码里，取值走 CoopBridge.Cfg（mod-config.json 的 multipleFix 段），
    /// 段缺失时退回 ModuleData\fix_config.txt（首次自动生成）。
    ///
    /// 可配置项都是独立开关；物品归一与装备防吞属于数据安全修复，不提供关闭开关。
    ///
    /// 注意：键名是管理器 schema（tools\manager\schema.json）的契约，改名会让面板写不进来。
    /// </summary>
    internal sealed class Config
    {
        public const float DefaultMultiplier = 3f;

        /// <summary>段缺失时用的兜底文本配置（相对模块根目录）。</summary>
        internal const string FallbackRelativePath = "ModuleData\\fix_config.txt";

        // ── 经验倍率（原 XpMultiplier）──────────────────────────────
        public float SkillXpMultiplier = DefaultMultiplier;
        public float TroopXpMultiplier = DefaultMultiplier;
        public float LevelSpeedMultiplier = DefaultMultiplier;

        /// <summary>true 时只加速玩家所在家族，AI 领主/商队保持原版速度。</summary>
        public bool PlayerOnly = false;

        /// <summary>所有英雄的最低学习效率；默认 0.30，不受 PlayerOnly 限制，0 为原版。</summary>
        public float MinimumLearningRate = 0.3f;

        /// <summary>技能精通：取得二选一专长的另一分支。</summary>
        public bool MasteryEnable = true;
        public bool MasteryCompanions = true;
        public bool MasteryAiLords = true;
        public bool MasteryAutoCompanions = true;

        /// <summary>主角也自动取得精通专长（每日结算 + 角色界面刷新时）；false 时主角手动点击。</summary>
        public bool MasteryAutoPlayer = true;

        public int MasteryStartOffset = 0;
        public int MasteryLevelStep = 20;

        /// <summary>
        /// true 时关掉 330 级保护：精通跨度不再自动压缩，门槛可以超过 330。
        /// 超过软上限后仍要继续成长，得靠 minimum_learning_rate（默认 0.30）维持学习效率。
        /// </summary>
        public bool MasteryDisableSafeguards = false;

        /// <summary>角色界面的技能保底位置提示与英雄列表未分配提醒。</summary>
        public bool SkillLimitDisplay = true;
        public bool HeroListMarkers = true;

        // ── 家族部队新建与就近征兵 ──────────────────────────────────
        /// <summary>true 时玩家家族新建 AI 部队使用与 AI 领主相同的原版初始兵种模板。</summary>
        public bool ClanPartyInitialTroops = true;

        /// <summary>
        /// 玩家家族新建 AI 部队时额外加入的六阶精锐数量：随机挑一种主文化，
        /// 再从该文化的 Tier 6 兵里随机取一种，按这个数量加进新部队。0 = 不加。
        /// </summary>
        public int ClanPartyEliteTroops = 20;

        /// <summary>true 时玩家家族的 AI 部队在人数未满时，会考虑附近任何非交战势力的聚落。</summary>
        public bool ClanPartyLocalRecruit = true;

        /// <summary>搜索半径，单位「行军天数」（按领主部队平均速度折算）。</summary>
        public float ClanRecruitRadiusDays = 1.5f;

        /// <summary>填充率低于该值才算「人数没满」。</summary>
        public float ClanRecruitMaxFill = 0.95f;

        /// <summary>true 时把每个追加的候选聚落都写进日志（测试/调半径时用，日志量很大）。</summary>
        public bool ClanRecruitVerbose = false;

        // ── 玩家家族部队保护 ────────────────────────────────────────
        /// <summary>
        /// true 时玩家家族的 AI 部队进要塞不再把士兵捐给驻军
        /// （原版 GarrisonTroopsCampaignBehavior 会按驻军缺口抽领主部队的兵）。
        /// </summary>
        public bool PlayerClanNoGarrisonDonate = true;

        /// <summary>
        /// true 时 NPC 领主创建军团不会把玩家家族的部队征召进去
        /// （原版 AiPartyThinkBehavior 建军团时会把同王国领主部队拉进 Army.Gather 的名单）。
        /// </summary>
        public bool NpcNoConscriptPlayerParties = true;

        // ── 军团 ───────────────────────────────────────────────────
        /// <summary>
        /// true 时玩家家族在雇佣兵服务期间也能创建/管理军团（原版这条被硬禁）。
        /// 征召自己的家族部队本来就不花影响力（原版同家族返回 0），
        /// 所以 0 影响力的雇佣兵正好能把自己的家族部队拉起来。
        /// </summary>
        public bool MercenaryCanCreateArmy = true;

        // ── 王国决策 ───────────────────────────────────────────────
        /// <summary>
        /// true 时围城中也能打开王国决策界面投票。原版在围城期间直接禁止参与王国决策
        /// （CampaignUIHelper.GetMapScreenActionIsEnabledWithReason 里的两条围城判断），
        /// 而围城常常要几十个游戏小时、联机投票轮又很短，等于每次决策都丢票。
        /// 只解除「围城」这一条：被俘、在战斗/任务里、在地图战团里仍然照原版拦。
        /// </summary>
        public bool KingdomDecisionDuringSiege = true;

        // ── 战场人数与性能 ─────────────────────────────────────────
        /// <summary>
        /// true 时由服务端覆盖 Coop 的战场人数，范围 200~6750。
        /// 客户端始终预留 6750 个 Agent 槽位（含坐骑），不依赖客户端读取到服务端配置。
        /// </summary>
        public bool BattleSizeOverride = false;

        /// <summary>期望的两边初始上场兵力之和；实际数量还会受总兵力和坐骑槽位约束。</summary>
        public int BattleSize = 1000;

        /// <summary>
        /// Coop 的 BattleAgentBudget 同屏上限（Coop 写死 2000）。0 = 自动取本机原生容量（6750）；
        /// 大于 0 时取 min(配置值, 原生容量)。它管的是 Coop 各生成路径的实时容量判断，
        /// 不改初始人数；两侧同时上场时不够大会把后落地的一侧直接压成 0。
        /// </summary>
        public int BattleMaxLiveAgents = 0;

        /// <summary>原生动画采样、Agent 查询、导航网格与目标惩罚优化；独立于人数开关。</summary>
        public bool BattlePerformance = true;

        /// <summary>远处动画采样间隔，仅 BattlePerformance 开启时使用。</summary>
        public float BattleAnimationIntervalMs = 350f;

        /// <summary>实验：只在 Coop 战斗 host 用托管空间网格替换附近/最近敌我查询；不管按索引查找。</summary>
        public bool BattleManagedQueryCache = false;

        /// <summary>实验：只在 Coop 战斗 host 合并编队伤亡的立即统计，保留事件并等待原版周期补算。</summary>
        public bool BattleFormationCasualtyCache = false;

        /// <summary>只在 Coop 战斗 host 客户端淡出闲置无人马；独立于原生性能开关。</summary>
        public bool BattleHorseCleanup = true;

        /// <summary>无人马闲置多久后可淡出；附近有人或正在上马时继续保护。</summary>
        public float BattleHorseCleanupDelaySeconds = 30f;

        // ── 家族界面按钮（客户端）────────────────────────────────
        /// <summary>
        /// 客户端专用：家族界面「成员详情」里加「改外观」按钮，点开原版捏脸界面。
        /// 真正的写入在服务端校验归属后执行再同步回来，客户端只发命令。
        /// </summary>
        public bool AppearanceEnable = true;

        /// <summary>
        /// 客户端专用：家族界面「成员详情」里再加一个「洗点」按钮：清空该成员已选的专长，
        /// 属性归 1、专精归 0，未分配点数按当前等级完整重建，技能等级与技能经验归零；角色等级不变。
        /// </summary>
        public bool PerkResetEnable = true;

        // ── 诊断 ───────────────────────────────────────────────────
        public bool DebugLog = false;

        private const string DefaultText =
            "# Multiple Fix 配置文件\r\n" +
            "# 改完重启游戏 / 服务器生效。可配置项各自独立；物品归一与装备防吞恒开。\r\n" +
            "# 倍率允许范围 0.1 ~ 100；倍率只影响“获得速度”，不会追溯修改已有经验。\r\n" +
            "\r\n" +
            "# ── 经验倍率 ────────────────────────────────────────────────\r\n" +
            "\r\n" +
            "# 英雄技能经验倍率（战斗、医疗、锻造、劝说、跑商…… 所有技能经验来源）\r\n" +
            "skill_xp = 3.0\r\n" +
            "\r\n" +
            "# 兵种经验倍率（战斗结算、每日训练、队长共享经验）\r\n" +
            "troop_xp = 3.0\r\n" +
            "\r\n" +
            "# 角色等级升级速度（等级所需经验按此倍数下调）\r\n" +
            "level_speed = 3.0\r\n" +
            "\r\n" +
            "# true = 只加速玩家家族（自己和同伴）；false = 全场所有领主一起加速。\r\n" +
            "# 注意：设为 false 时敌方领主和 AI 队伍也会同步变强，等于抵消了优势。\r\n" +
            "player_only = false\r\n" +
            "\r\n" +
            "# 所有英雄（含 AI 领主）的最低学习效率；0 = 原版，默认 0.30，不受 player_only 限制。\r\n" +
            "minimum_learning_rate = 0.30\r\n" +
            "\r\n" +
            "# 技能精通：已选二选一专长的一支后，达到更高技能等级可取得另一支。\r\n" +
            "mastery_enable = true\r\n" +
            "mastery_companions = true\r\n" +
            "mastery_ai_lords = true\r\n" +
            "# 同伴 / AI 领主每日自动精通；true = 主角也每日自动精通（角色界面刷新时也会立即取得）。\r\n" +
            "mastery_auto_companions = true\r\n" +
            "mastery_auto_player = true\r\n" +
            "\r\n" +
            "# 精通要求 = 该技能最高原版专长等级 + 起始偏移 + 阶层 × 每阶跨度。\r\n" +
            "# 默认开启 330 级保护：自动压缩跨度，让最后阶层不超过 330。\r\n" +
            "mastery_start_offset = 0\r\n" +
            "mastery_level_step = 20\r\n" +
            "# true = 关掉 330 保护：跨度不再压缩，门槛可以超过 330。\r\n" +
            "# 门槛超过软上限后，需要 minimum_learning_rate > 0（默认 0.30）才能继续练上去。\r\n" +
            "mastery_disable_safeguards = false\r\n" +
            "\r\n" +
            "# 角色界面：技能保底位置提示、英雄列表未分配点/待选专长提醒。\r\n" +
            "skill_limit_display = true\r\n" +
            "hero_list_markers = true\r\n" +
            "\r\n" +
            "# ── 家族部队 ────────────────────────────────────────────────\r\n" +
            "\r\n" +
            "# true = 玩家家族新建 AI 部队时，按 AI 领主同款家族模板生成初始士兵。\r\n" +
            "# 只影响新建部队；玩家主队、已有部队与 AI 家族不变。服务端权威执行。\r\n" +
            "clan_party_initial_troops = true\r\n" +
            "\r\n" +
            "# 玩家家族新建 AI 部队时额外加入的六阶精锐数量：随机挑一种主文化，\r\n" +
            "# 从该文化的 Tier 6 兵里随机取一种，按这里的数量加进新部队。0 = 不加。\r\n" +
            "clan_party_elite_troops = 20\r\n" +
            "\r\n" +
            "# true = 玩家家族的 AI 部队在人数没满时就近征兵，可以去任何非交战势力的村镇。\r\n" +
            "# 原版：家族加入王国（或做雇佣兵）后，这些部队只会往本国聚落跑，附近明明有村镇也不去。\r\n" +
            "clan_party_local_recruit = true\r\n" +
            "\r\n" +
            "# 就近征兵的搜索半径，单位「行军天数」。1.5 ≈ 领主部队走一天半能到的地方。\r\n" +
            "clan_recruit_radius_days = 1.5\r\n" +
            "\r\n" +
            "# 填充率（现有人数 / 上限）低于该值才算没满。0.95 = 差 5% 以上才去征兵。\r\n" +
            "clan_recruit_max_fill = 0.95\r\n" +
            "\r\n" +
            "# true = 把每个追加的候选聚落都写进日志（调半径时用；日志量很大）。\r\n" +
            "clan_recruit_verbose = false\r\n" +
            "\r\n" +
            "# ── 玩家家族部队保护 ────────────────────────────────────────\r\n" +
            "\r\n" +
            "# true = 玩家家族的 AI 部队进同势力要塞时，不把士兵捐给驻军。\r\n" +
            "# 原版按驻军缺口从领主部队里抽兵捐出去，玩家家族的部队被抽几次就废了。\r\n" +
            "# 只拦 AI 捐兵：玩家自己在城门口手动捐兵、以及「从驻军补兵」都不受影响。\r\n" +
            "player_clan_no_garrison_donate = true\r\n" +
            "\r\n" +
            "# true = NPC 领主创建军团时，不把玩家家族的部队征召进去。\r\n" +
            "# 原版 AI 军团可以把同王国的领主部队直接拉进军团；联机里等于玩家的部队被 NPC 扣住。\r\n" +
            "# 玩家自己建军团、主动加入 NPC 军团都不受影响（走的是另外的路径）。\r\n" +
            "npc_no_conscript_player_parties = true\r\n" +
            "\r\n" +
            "# ── 军团 ────────────────────────────────────────────────────\r\n" +
            "\r\n" +
            "# true = 做雇佣兵时也能创建军团、征召自己的家族部队。\r\n" +
            "# 原版：雇佣兵不能创建/管理军团（提示 “Mercenaries cannot create or manage armies.”）。\r\n" +
            "# 征召自己的家族部队本来就不消耗影响力（原版同家族返回 0），雇佣兵影响力是 0，\r\n" +
            "# 所以只要拉的是自己家族的部队，就不会被影响力卡住。\r\n" +
            "mercenary_can_create_army = true\r\n" +
            "\r\n" +
            "# ── 王国决策 ────────────────────────────────────────────────\r\n" +
            "\r\n" +
            "# true = 围城中也能打开王国决策界面投票。\r\n" +
            "# 原版围城期间直接禁止参与王国决策（提示 “You cannot participate in kingdom decisions right now.”），\r\n" +
            "# 而围城常常要几十个游戏小时，联机的投票轮又很短，等于每次决策都丢票。\r\n" +
            "# 只解除「围城」这一条：被俘、在战斗/任务里、在地图战团里仍然照原版拦。\r\n" +
            "kingdom_decision_during_siege = true\r\n" +
            "\r\n" +
            "# ── 战场人数 ────────────────────────────────────────────────\r\n" +
            "\r\n" +
            "# Coop 原配置的上限是 1000；这里由服务端覆盖，范围 200~6750。\r\n" +
            "# 值是期望的双方初始上场兵力之和，实际还受总兵力和坐骑槽位约束。\r\n" +
            "# 双端都预留 6750 个 Agent 槽位（含坐骑），客户端无需读取服务端的人数配置。\r\n" +
            "battle_size_override = false\r\n" +
            "battle_size = 1000\r\n" +
            "\r\n" +
            "# Coop 自己的同屏 Agent 上限写死 2000，会把后落地的一侧压成 0；0 = 自动用本机原生容量（6750）。\r\n" +
            "battle_max_live_agents = 0\r\n" +
            "\r\n" +
            "# 原生性能优化：远处动画采样、Agent 查询、导航网格与目标惩罚。\r\n" +
            "# 不改变 AI 命令、不改网络状态；修改后重启游戏生效。\r\n" +
            "battle_performance = true\r\n" +
            "battle_animation_interval_ms = 350\r\n" +
            "\r\n" +
            "# 实验优化（默认关闭）：只在 Coop 战斗 host 生效，其它端与异常调用保持原版。\r\n" +
            "# 空间网格不管按索引查找；编队缓存保留事件与查询失效，统计由原版周期刷新补算。\r\n" +
            "battle_managed_query_cache = false\r\n" +
            "battle_formation_casualty_cache = false\r\n" +
            "\r\n" +
            "# 无人马清理：只在 Coop 战斗的 host 客户端执行，其它客户端与服务器不删 Agent。\r\n" +
            "# 活着、无骑手且闲置达到延迟的马才会淡出；附近有人或正在上马时跳过。\r\n" +
            "# 注意：玩家长时间离开并弃置的马也可能被清理；不需要可独立关闭。\r\n" +
            "battle_horse_cleanup = true\r\n" +
            "battle_horse_cleanup_delay_seconds = 30\r\n" +
            "\r\n" +
            "# ── 家族界面按钮（客户端）───────────────────────────────────\r\n" +
            "\r\n" +
            "# true = 家族界面「成员详情」里加「改外观」按钮，点开原版捏脸界面。\r\n" +
            "# 服务端权威：改完由服务器应用并同步给所有人，客户端只发请求。\r\n" +
            "appearance_enable = true\r\n" +
            "\r\n" +
            "# true = 在「改外观」旁边加「洗点」按钮：清空已选专长，属性归 1、专精归 0，\r\n" +
            "# 未分配属性点和专精点按当前等级完整重建，技能等级与技能经验归零（角色等级不变）。\r\n" +
            "# 洗完按 C 打开角色界面重新点。\r\n" +
            "perk_reset_enable = true\r\n" +
            "\r\n" +
            "# ── 诊断 ────────────────────────────────────────────────────\r\n" +
            "\r\n" +
            "# true = 把补丁安装结果、每次注入的候选聚落写进 multiple_fix.log（排障用，平时关掉）。\r\n" +
            "debug_log = false\r\n";

        public string Describe()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "skill_xp={0:0.##}, troop_xp={1:0.##}, level_speed={2:0.##}, player_only={3}, "
                    + "clan_party_local_recruit={4}, clan_recruit_radius_days={5:0.##}, clan_recruit_max_fill={6:0.##}, "
                    + "clan_recruit_verbose={7}, player_clan_no_garrison_donate={8}, "
                    + "npc_no_conscript_player_parties={9}, mercenary_can_create_army={10}, "
                    + "kingdom_decision_during_siege={11}, battle_size_override={12}, battle_size={13}, "
                    + "battle_performance={14}, battle_animation_interval_ms={15:0.###}, "
                    + "battle_horse_cleanup={16}, battle_horse_cleanup_delay_seconds={17:0.#}, "
                    + "battle_managed_query_cache={18}, battle_formation_casualty_cache={19}, debug_log={20}, "
                    + "appearance={21}, perk_reset={22}, clan_party_initial_troops={23}, clan_party_elite_troops={24}",
                SkillXpMultiplier, TroopXpMultiplier, LevelSpeedMultiplier, PlayerOnly,
                ClanPartyLocalRecruit, ClanRecruitRadiusDays, ClanRecruitMaxFill, ClanRecruitVerbose,
                PlayerClanNoGarrisonDonate, NpcNoConscriptPlayerParties,
                MercenaryCanCreateArmy, KingdomDecisionDuringSiege,
                BattleSizeOverride, BattleSize, BattlePerformance, BattleAnimationIntervalMs,
                BattleHorseCleanup, BattleHorseCleanupDelaySeconds,
                BattleManagedQueryCache, BattleFormationCasualtyCache, DebugLog,
                AppearanceEnable, PerkResetEnable, ClanPartyInitialTroops, ClanPartyEliteTroops)
                + string.Format(CultureInfo.InvariantCulture,
                    ", minimum_learning_rate={0:0.##}, mastery={1}, mastery_companions={2}, "
                        + "mastery_ai_lords={3}, mastery_auto_companions={4}, mastery_auto_player={5}, "
                        + "mastery_start_offset={6}, mastery_level_step={7}, mastery_disable_safeguards={8}, "
                        + "skill_limit_display={9}, hero_list_markers={10}",
                    MinimumLearningRate, MasteryEnable, MasteryCompanions, MasteryAiLords,
                    MasteryAutoCompanions, MasteryAutoPlayer, MasteryStartOffset, MasteryLevelStep,
                    MasteryDisableSafeguards, SkillLimitDisplay, HeroListMarkers);
        }

        /// <summary>
        /// 从 mod-config.json 的 multipleFix 段读取；段缺失时（旧配置可能还在用 xpMultiplier 段名）
        /// 退回 ModuleData\fix_config.txt，文件不存在就按代码里的默认值写一份出来。
        /// </summary>
        public static Config Load(out bool createdDefaultFile)
        {
            createdDefaultFile = false;
            Config config = new Config();

            string fallback = Path.Combine(Paths.ModuleRoot, FallbackRelativePath);
            try
            {
                if (!File.Exists(fallback))
                {
                    string dir = Path.GetDirectoryName(fallback);
                    if (!string.IsNullOrEmpty(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                    File.WriteAllText(fallback, DefaultText, new UTF8Encoding(false));
                    createdDefaultFile = true;
                }
            }
            catch (Exception e)
            {
                Log.Error("写默认配置文件失败（仍用代码默认值）: " + e.Message);
            }

            try
            {
                CfgSection section = Cfg.Load("multipleFix");
                string source = "mod-config.json 的 multipleFix 段（管理器可调）";
                if (section.Count == 0)
                {
                    // 旧段名兼容：早期版本用的是 xpMultiplier
                    CfgSection legacy = Cfg.Load("xpMultiplier");
                    if (legacy.Count > 0)
                    {
                        section = legacy;
                        source = "mod-config.json 的旧段名 xpMultiplier（建议改名 multipleFix）";
                    }
                    else
                    {
                        section = Cfg.Load("multipleFix", fallback);
                        source = FallbackRelativePath + "（模块自带默认配置）";
                    }
                }

                config.Apply(section);
                Log.Info("配置来源: " + source);
            }
            catch (Exception e)
            {
                Log.Error("读取配置失败，使用默认值: " + e.Message);
            }

            Log.SetDebug(config.DebugLog);
            return config;
        }

        /// <summary>把一个配置段套到本对象上；范围钳制由 CfgSection.Get* 负责。</summary>
        private void Apply(CfgSection section)
        {
            SkillXpMultiplier = section.GetFloat("skill_xp", SkillXpMultiplier, 0.1f, 100f);
            TroopXpMultiplier = section.GetFloat("troop_xp", TroopXpMultiplier, 0.1f, 100f);
            LevelSpeedMultiplier = section.GetFloat("level_speed", LevelSpeedMultiplier, 0.1f, 100f);
            PlayerOnly = section.GetBool("player_only", PlayerOnly);
            MinimumLearningRate = section.GetFloat("minimum_learning_rate", MinimumLearningRate, 0f, 1f);
            MasteryEnable = section.GetBool("mastery_enable", MasteryEnable);
            MasteryCompanions = section.GetBool("mastery_companions", MasteryCompanions);
            MasteryAiLords = section.GetBool("mastery_ai_lords", MasteryAiLords);
            MasteryAutoCompanions = section.GetBool("mastery_auto_companions", MasteryAutoCompanions);
            MasteryAutoPlayer = section.GetBool("mastery_auto_player", MasteryAutoPlayer);
            MasteryStartOffset = section.GetInt("mastery_start_offset", MasteryStartOffset, 0, 100);
            MasteryLevelStep = section.GetInt("mastery_level_step", MasteryLevelStep, 1, 100);
            MasteryDisableSafeguards = section.GetBool("mastery_disable_safeguards", MasteryDisableSafeguards);
            SkillLimitDisplay = section.GetBool("skill_limit_display", SkillLimitDisplay);
            HeroListMarkers = section.GetBool("hero_list_markers", HeroListMarkers);

            ClanPartyInitialTroops = section.GetBool("clan_party_initial_troops", ClanPartyInitialTroops);
            ClanPartyEliteTroops = section.GetInt("clan_party_elite_troops", ClanPartyEliteTroops, 0, 100);
            ClanPartyLocalRecruit = section.GetBool("clan_party_local_recruit", ClanPartyLocalRecruit);
            ClanRecruitRadiusDays = section.GetFloat("clan_recruit_radius_days", ClanRecruitRadiusDays, 0.2f, 6f);
            ClanRecruitMaxFill = section.GetFloat("clan_recruit_max_fill", ClanRecruitMaxFill, 0.3f, 1f);
            ClanRecruitVerbose = section.GetBool("clan_recruit_verbose", ClanRecruitVerbose);

            PlayerClanNoGarrisonDonate = section.GetBool("player_clan_no_garrison_donate", PlayerClanNoGarrisonDonate);
            NpcNoConscriptPlayerParties = section.GetBool("npc_no_conscript_player_parties", NpcNoConscriptPlayerParties);

            MercenaryCanCreateArmy = section.GetBool("mercenary_can_create_army", MercenaryCanCreateArmy);
            KingdomDecisionDuringSiege = section.GetBool("kingdom_decision_during_siege", KingdomDecisionDuringSiege);

            BattleSizeOverride = section.GetBool("battle_size_override", BattleSizeOverride);
            BattleSize = section.GetInt("battle_size", BattleSize, BattleSizeFeature.Minimum, BattleSizeFeature.Maximum);
            BattleMaxLiveAgents = section.GetInt("battle_max_live_agents", BattleMaxLiveAgents, 0, 20000);
            BattlePerformance = section.GetBool("battle_performance", BattlePerformance);
            BattleAnimationIntervalMs = section.GetFloat("battle_animation_interval_ms", BattleAnimationIntervalMs, 50f, 1000f);
            BattleManagedQueryCache = section.GetBool("battle_managed_query_cache", BattleManagedQueryCache);
            BattleFormationCasualtyCache = section.GetBool("battle_formation_casualty_cache", BattleFormationCasualtyCache);
            BattleHorseCleanup = section.GetBool("battle_horse_cleanup", BattleHorseCleanup);
            BattleHorseCleanupDelaySeconds = section.GetFloat(
                "battle_horse_cleanup_delay_seconds", BattleHorseCleanupDelaySeconds, 5f, 300f);

            AppearanceEnable = section.GetBool("appearance_enable", AppearanceEnable);
            PerkResetEnable = section.GetBool("perk_reset_enable", PerkResetEnable);

            DebugLog = section.GetBool("debug_log", DebugLog);
        }
    }
}
