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
    /// 每一项都是一个独立开关：填 1 / false 即等于关掉那一项功能，
    /// 全部关掉时本模块就是「什么都不做」。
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

        // ── 家族部队就近征兵 ────────────────────────────────────────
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

        // ── 战场人数 ───────────────────────────────────────────────
        /// <summary>
        /// true 时覆盖 Coop 的战场人数。Coop 的 BattleSizeProvider 把值硬钳在 200~1000，
        /// 这里放宽到 200~2000（2000 是 Coop 自己认为的引擎渲染上限，坐骑也算一个 agent）。
        /// 值由服务器决定、随战团预备消息下发给所有客户端，所以只要服务器生效即可。
        /// </summary>
        public bool BattleSizeOverride = false;

        /// <summary>覆盖后的战场人数：两边初始上场兵力之和（引擎按两边兵力比例切分）。</summary>
        public int BattleSize = 1000;

        // ── 诊断 ───────────────────────────────────────────────────
        public bool DebugLog = false;

        private const string DefaultText =
            "# Multiple Fix 配置文件\r\n" +
            "# 改完重启游戏 / 服务器生效。每一项都是独立开关，改成 1 / false 就是关掉那一项。\r\n" +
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
            "# ── 家族部队 ────────────────────────────────────────────────\r\n" +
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
            "# Coop 自己的规矩是 200~1000（mod-config.json 的 modOptions.battleSize），\r\n" +
            "# 打开下面这个开关就用本文件的值顶掉它，范围放宽到 200~2000。\r\n" +
            "# 说明：值是“两边初始上场兵力之和”，按两边兵力比例切分；\r\n" +
            "#       2000 是 Coop 认为的引擎渲染上限（坐骑也算一个 agent），\r\n" +
            "#       骑兵多时建议 ≤1800，否则多出来的兵会被压成待补充（打不进场）。\r\n" +
            "#       这是服务器权威值：服务器改了，所有客户端跟着变。\r\n" +
            "battle_size_override = false\r\n" +
            "battle_size = 1000\r\n" +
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
                    + "debug_log={14}",
                SkillXpMultiplier, TroopXpMultiplier, LevelSpeedMultiplier, PlayerOnly,
                ClanPartyLocalRecruit, ClanRecruitRadiusDays, ClanRecruitMaxFill, ClanRecruitVerbose,
                PlayerClanNoGarrisonDonate, NpcNoConscriptPlayerParties,
                MercenaryCanCreateArmy, KingdomDecisionDuringSiege,
                BattleSizeOverride, BattleSize, DebugLog);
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

            ClanPartyLocalRecruit = section.GetBool("clan_party_local_recruit", ClanPartyLocalRecruit);
            ClanRecruitRadiusDays = section.GetFloat("clan_recruit_radius_days", ClanRecruitRadiusDays, 0.2f, 6f);
            ClanRecruitMaxFill = section.GetFloat("clan_recruit_max_fill", ClanRecruitMaxFill, 0.3f, 1f);
            ClanRecruitVerbose = section.GetBool("clan_recruit_verbose", ClanRecruitVerbose);

            PlayerClanNoGarrisonDonate = section.GetBool("player_clan_no_garrison_donate", PlayerClanNoGarrisonDonate);
            NpcNoConscriptPlayerParties = section.GetBool("npc_no_conscript_player_parties", NpcNoConscriptPlayerParties);

            MercenaryCanCreateArmy = section.GetBool("mercenary_can_create_army", MercenaryCanCreateArmy);
            KingdomDecisionDuringSiege = section.GetBool("kingdom_decision_during_siege", KingdomDecisionDuringSiege);

            BattleSizeOverride = section.GetBool("battle_size_override", BattleSizeOverride);
            BattleSize = section.GetInt("battle_size", BattleSize, 200, 2000);

            DebugLog = section.GetBool("debug_log", DebugLog);
        }
    }
}
