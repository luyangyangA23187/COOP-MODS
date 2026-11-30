using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace LivingCharacters
{
    /// <summary>
    /// MVP 配置：只读 CoopData\mod-config.json 里的 "livingCharacters" 段。
    /// 服务端/客户端都可以读；读不到就用内置默认值。
    /// </summary>
    internal sealed class Config
    {
        public static Config Current = new Config();
        public static string ResolvedPath;

        public bool Enable = true;
        public bool PersonalityEnable = true;
        public bool MemoryEnable = true;
        public bool AiEnable = true;
        public float AiWeight = 0.10f;
        public float PersonalityWeight = 1.0f;

        /// <summary>每个决策域单独开关（对应 PersonalityModifiers 里的一个方法）。</summary>
        public bool AiWar = true;
        public bool AiPeace = true;
        public bool AiJoin = true;
        public bool AiRelation = true;

        /// <summary>第二批：联盟 / 贸易协定 / 王国投票 / 自动战斗 / AI 补兵。</summary>
        public bool AiAlliance = true;
        public bool AiTrade = true;
        public bool AiVote = true;
        public bool AiBattle = true;
        public bool AiTroopGrowth = true;

        /// <summary>第三批（**双端都要打**，否则界面显示和实际不一致）：工资 / 带兵上限 / 军团影响力成本。</summary>
        public bool AiWage = true;
        public bool AiSizeLimit = true;
        public bool AiInfluenceCost = true;

        /// <summary>
        /// 越线项，**默认开**（2026-11-26 按用户要求改）：直接替 AI 下命令。
        /// 分两条路：**追击宿敌 / 扑杀弱敌** 改 AI 决策（后置 `GetBestInitiativeBehavior`）；
        /// **驰援友军 / 回防老家** 在 `HourlyTickEvent` 里直接下移动令
        /// （2026-11-29 从决策后置搬出来，见 `Server\PersonalityDrivePatch.cs` 的 `OnHourlyTick`）。
        /// </summary>
        public bool AiDrive = true;

        /// <summary>驱动限流：每**游戏**小时最多驱动几支部队（PM 用 3；游戏时间加速时实时间隔会成比例变短）。</summary>
        public int AiDrivePerHour = 3;

        /// <summary>
        /// 「驰援友军 / 回防老家」是否真的下移动令（默认 true）。关掉 = 这两档整档停跑
        /// （它们本来就靠移动令实现）；「追击宿敌 / 扑杀弱敌」仍然只改 AI 选的行为，不受这个键影响。
        /// </summary>
        public bool AiDriveMove = true;

        /// <summary>驱动里「驰援被围友军」那一档（PM 的 ReinforceAlly；半径 60；走小时巡）。</summary>
        public bool AiDriveReinforce = true;

        /// <summary>驱动里「追击宿敌」那一档（PM 的 RevengeRival；半径 50，要求有恩怨记录）。</summary>
        public bool AiDriveRevenge = true;

        /// <summary>
        /// 恩怨够了就立一次「复仇誓言」（「X 发誓要报复 Y」，进百科事件记录）。
        /// 对应原版 `CharacterInsultedLogEntry` 的复仇类记录，但原版那几条是写死的前史，我们这条是真被惹到才发。
        /// </summary>
        public bool RevengeOath = true;

        /// <summary>
        /// 战斗结束后按性格给双方统领设「战场主动性」（PM `ApplyPersonalityBattleStance`）。
        /// 只改 `party.Ai.SetInitiative` 的三个数，24 游戏小时后自动恢复。
        /// </summary>
        public bool AiBattleStance = true;

        /// <summary>
        /// 厌战：按「受影响的国 → 对手」累积 0~100，只影响宣战/议和两处评分。
        /// 见 <c>Server\WarExhaustion.cs</c>（PM `WarExhaustionBehavior` 的公式层）。
        /// </summary>
        public bool AiWarExhaustion = true;

        /// <summary>
        /// 厌战累积的整体缩放（PM 的 `WarExhaustionScale`，它默认 1.0、滑杆 0.2~3.0）。
        /// 我们默认 **0.5**：实测 1.0 时约 26 个游戏天就吃到临界值 70（一场中等长度的战争就吃满），
        /// 0.5 约 52 天，更像"打久了才想收手"。管理器「模组配置」里可直接调。
        /// `&lt;= 0` 等于停用累积。
        /// </summary>
        public float AiWarExhaustionScale = 0.5f;

        /// <summary>越线项，默认关：性格极端时直接否决「拉军团」。开了会让 AI 行为出现硬翻转。</summary>
        public bool AiArmyBan = false;

        /// <summary>
        /// 第三方介入（PM `GrudgeBattleBehavior.ProcessThirdPartyInterventions`）：
        /// 每场战斗开场扫半径内的第三方部队，各按性格选一个态度——观望 / 绕道 / 增援 / 侠义相助 /
        /// 复仇 / 背刺倒戈 / 间谍 / 趁火打劫，被选中的会当场开进战场。见 <c>Server\ThirdPartyIntervention.cs</c>。
        /// </summary>
        public bool AiThirdParty = true;

        /// <summary>扫第三方的半径（PM 就是 45）。战场周围 45 大概是「一天脚程」。</summary>
        public float AiThirdPartyRadius = 45f;

        /// <summary>一场战斗最多让几支第三方真的介入（PM 也是 6）。</summary>
        public int AiThirdPartyMax = 6;

        /// <summary>
        /// 每场允许几次「第二波」补扫（默认 1）。PM 是 0——它只在开场扫一次；
        /// 但 Coop 里战斗期间时间照走、一场仗能打好几个游戏小时，中途还会有部队进场，
        /// 所以战斗「还热」时允许再判一次（仍受 `ai_third_party_max` 总上限约束）。
        /// </summary>
        public int AiThirdPartyWaves = 1;

        /// <summary>介入要不要进「近期事件」（百科 + 原版事件列表）。</summary>
        public bool AiThirdPartyEvents = true;

        /// <summary>介入要不要同时改士气（PM 的 `ApplyMoraleEffect`：增援 +8 / 侠义 +10 / 复仇 +6 / 倒戈 −12、被辜负方 −15 / 间谍 +3 / 打劫 −5）。</summary>
        public bool AiThirdPartyMorale = true;

        /// <summary>
        /// 玩家参战的战斗是否跳过第三方介入（默认不跳）。**这是唯一需要真人客户端复核的一处**：
        /// AI 对 AI 是自动结算，安全；玩家在打的那场如果第三方半路杀进来，要靠 Coop 把新部队
        /// 加进正在跑的 Mission。真出问题就把这个开关打开。
        /// </summary>
        public bool AiThirdPartySkipPlayerBattle = false;

        /// <summary>每处决策的修正上限（±），默认 0.15。</summary>
        public float AiMaxDelta = PersonalityModifiers.DefaultMaxDelta;

        /// <summary>百科里是否显示 10 维数值（关掉只留「性情 + 决策倾向」）。</summary>
        public bool ShowNumbers = true;
        public int MaxRecords = 10000;
        public bool DebugLog = false;

        /// <summary>联机读档期 GameTexts 兜底（Campaign.OnDestroy 之后重建文本表）+ CampaignUIHelper 预热。</summary>
        public bool GuardGameTexts = true;

        /// <summary>百科人物页「更鲜活的角色」区块（往控件树里插）；关掉则退回纯文本追加。</summary>
        public bool EncyclopediaSection = true;

        /// <summary>
        /// 「近期事件」进**原版右侧的事件记录列表**（`History`）——默认方式，视觉与原版一致。
        /// 见 <c>Client\EncyclopediaHistoryPatch.cs</c>。
        /// </summary>
        public bool EncyclopediaEvents = true;

        /// <summary>
        /// 家族界面「成员详情」里的「改外观」按钮（客户端捏脸）。关掉就不往家族界面插控件。
        /// 见 <c>Client\ClanAppearanceButton.cs</c> 与 <c>Client\AppearanceEditor.cs</c>。
        /// </summary>
        public bool AppearanceEnable = true;

        /// <summary>
        /// 单条目进存档的集合上限（int16 上限 32767 字节，见 AGENTS.md 第 6 节第 11 条）。
        /// 这两个键**不在管理器 schema 里**（schema 归 tools\manager 维护），
        /// 需要时直接手改 mod-config.json 的 livingCharacters 段即可。
        /// </summary>
        public static int MaxWarExhaustionBuckets = 240;

        /// <summary>厌战导出串的字节上限（默认 20000，留 1/3 余量给存档序列化开销）。</summary>
        public static int MaxWarExhaustionBytes = 20000;

        /// <summary>
        /// 读配置：解析交给 CoopBridge.Cfg（JSONC 容错、按 mtime 缓存、段缺失退回 ModuleData\living_characters.txt）。
        /// 本类只保留默认值与 Describe()；42 个键名与 tools\manager\schema.json 一一对应，改名会让管理器面板失效。
        /// </summary>
        public static void Load()
        {
            Config cfg = new Config();
            EnsureDataRoot();

            string fallback = Path.Combine(Paths.ModuleRoot, "ModuleData", "living_characters.txt");
            CfgSection section = Cfg.Load("livingCharacters", fallback);
            ResolvedPath = Cfg.FilePath + "#livingCharacters";
            if (section.Count == 0)
            {
                Log.Warn("[cfg] 没读到 livingCharacters 段（" + ResolvedPath + "），全部用内置默认值");
            }
            else if (!string.IsNullOrEmpty(section.FallbackFile) && File.Exists(section.FallbackFile))
            {
                ResolvedPath = ResolvedPath + "（段缺失，用 " + section.FallbackFile + "）";
            }

            ApplyValues(section, cfg);
            if (section.Has("max_war_exhaustion_buckets"))
            {
                MaxWarExhaustionBuckets = section.GetInt("max_war_exhaustion_buckets", MaxWarExhaustionBuckets, 16, 2000);
            }
            if (section.Has("max_war_exhaustion_bytes"))
            {
                MaxWarExhaustionBytes = section.GetInt("max_war_exhaustion_bytes", MaxWarExhaustionBytes, 2000, 30000);
            }
            Current = cfg;
        }

        /// <summary>
        /// CoopBridge 的 Paths.DataRoot 只认 COOPDATA_DIR / 默认文档目录，
        /// 但本模组历史上还认 LC_DATA_DIR / TEST_DATA_DIR / BANNERLORD_USER_DIR（测试服就是这套）。
        /// 默认路径不存在而在老路径找到 mod-config.json 时，把 COOPDATA_DIR 指过去，
        /// 让 Cfg / Paths 都读到同一份文件；默认路径存在时什么都不做。
        /// </summary>
        private static void EnsureDataRoot()
        {
            try
            {
                if (File.Exists(Paths.ConfigFile))
                {
                    return;
                }
                string dir = ResolveCoopDataDir();
                if (string.IsNullOrEmpty(dir) || !File.Exists(Path.Combine(dir, "mod-config.json")))
                {
                    return;
                }
                Environment.SetEnvironmentVariable("COOPDATA_DIR", dir);
                Cfg.Invalidate();
                Log.Info("[cfg] COOPDATA_DIR → " + dir + "（LC_DATA_DIR/TEST_DATA_DIR 老路径兜底）");
            }
            catch (Exception e)
            {
                Log.Warn("[cfg] 解析数据目录失败：" + e.Message);
            }
        }

        /// <summary>42 个键逐条落到字段上（不认识的键忽略，缺键保留默认值）。</summary>
        private static void ApplyValues(CfgSection s, Config cfg)
        {
            foreach (string key in s.Keys)
            {
                switch (key)
                {
                    case "enable": cfg.Enable = s.GetBool(key, cfg.Enable); break;
                    case "personality_enable": cfg.PersonalityEnable = s.GetBool(key, cfg.PersonalityEnable); break;
                    case "memory_enable": cfg.MemoryEnable = s.GetBool(key, cfg.MemoryEnable); break;
                    case "ai_enable": cfg.AiEnable = s.GetBool(key, cfg.AiEnable); break;
                    case "ai_weight": cfg.AiWeight = s.GetFloat(key, cfg.AiWeight, 0f, 1f); break;
                    case "personality_weight": cfg.PersonalityWeight = s.GetFloat(key, cfg.PersonalityWeight, 0f, 1f); break;
                    case "ai_war": cfg.AiWar = s.GetBool(key, cfg.AiWar); break;
                    case "ai_peace": cfg.AiPeace = s.GetBool(key, cfg.AiPeace); break;
                    case "ai_join": cfg.AiJoin = s.GetBool(key, cfg.AiJoin); break;
                    case "ai_relation": cfg.AiRelation = s.GetBool(key, cfg.AiRelation); break;
                    case "ai_army_ban": cfg.AiArmyBan = s.GetBool(key, cfg.AiArmyBan); break;
                    case "ai_alliance": cfg.AiAlliance = s.GetBool(key, cfg.AiAlliance); break;
                    case "ai_trade": cfg.AiTrade = s.GetBool(key, cfg.AiTrade); break;
                    case "ai_vote": cfg.AiVote = s.GetBool(key, cfg.AiVote); break;
                    case "ai_battle": cfg.AiBattle = s.GetBool(key, cfg.AiBattle); break;
                    case "ai_troop_growth": cfg.AiTroopGrowth = s.GetBool(key, cfg.AiTroopGrowth); break;
                    case "ai_wage": cfg.AiWage = s.GetBool(key, cfg.AiWage); break;
                    case "ai_size_limit": cfg.AiSizeLimit = s.GetBool(key, cfg.AiSizeLimit); break;
                    case "ai_influence_cost": cfg.AiInfluenceCost = s.GetBool(key, cfg.AiInfluenceCost); break;
                    case "ai_drive": cfg.AiDrive = s.GetBool(key, cfg.AiDrive); break;
                    case "ai_drive_per_hour": cfg.AiDrivePerHour = s.GetInt(key, cfg.AiDrivePerHour, 0, 50); break;
                    case "ai_drive_move": cfg.AiDriveMove = s.GetBool(key, cfg.AiDriveMove); break;
                    case "ai_drive_reinforce": cfg.AiDriveReinforce = s.GetBool(key, cfg.AiDriveReinforce); break;
                    case "ai_drive_revenge": cfg.AiDriveRevenge = s.GetBool(key, cfg.AiDriveRevenge); break;
                    case "revenge_oath": cfg.RevengeOath = s.GetBool(key, cfg.RevengeOath); break;
                    case "ai_battle_stance": cfg.AiBattleStance = s.GetBool(key, cfg.AiBattleStance); break;
                    case "ai_war_exhaustion": cfg.AiWarExhaustion = s.GetBool(key, cfg.AiWarExhaustion); break;
                    case "ai_war_exhaustion_scale": cfg.AiWarExhaustionScale = s.GetFloat(key, cfg.AiWarExhaustionScale, 0f, 3f); break;
                    case "ai_third_party": cfg.AiThirdParty = s.GetBool(key, cfg.AiThirdParty); break;
                    case "ai_third_party_radius": cfg.AiThirdPartyRadius = s.GetFloat(key, cfg.AiThirdPartyRadius, 0f, 300f); break;
                    case "ai_third_party_max": cfg.AiThirdPartyMax = s.GetInt(key, cfg.AiThirdPartyMax, 0, 50); break;
                    case "ai_third_party_waves": cfg.AiThirdPartyWaves = s.GetInt(key, cfg.AiThirdPartyWaves, 0, 10); break;
                    case "ai_third_party_events": cfg.AiThirdPartyEvents = s.GetBool(key, cfg.AiThirdPartyEvents); break;
                    case "ai_third_party_morale": cfg.AiThirdPartyMorale = s.GetBool(key, cfg.AiThirdPartyMorale); break;
                    case "ai_third_party_skip_player_battle": cfg.AiThirdPartySkipPlayerBattle = s.GetBool(key, cfg.AiThirdPartySkipPlayerBattle); break;
                    case "ai_max_delta": cfg.AiMaxDelta = s.GetFloat(key, cfg.AiMaxDelta, 0f, 1f); break;
                    case "show_numbers": cfg.ShowNumbers = s.GetBool(key, cfg.ShowNumbers); break;
                    case "max_records": cfg.MaxRecords = s.GetInt(key, cfg.MaxRecords, 100, 200000); break;
                    case "debug_log": cfg.DebugLog = s.GetBool(key, cfg.DebugLog); break;
                    case "guard_game_texts": cfg.GuardGameTexts = s.GetBool(key, cfg.GuardGameTexts); break;
                    case "encyclopedia_section": cfg.EncyclopediaSection = s.GetBool(key, cfg.EncyclopediaSection); break;
                    case "encyclopedia_events": cfg.EncyclopediaEvents = s.GetBool(key, cfg.EncyclopediaEvents); break;
                    case "appearance_enable": cfg.AppearanceEnable = s.GetBool(key, cfg.AppearanceEnable); break;
                }
            }
        }

        public string Describe()
        {
            return "enable=" + Enable
                + " personality=" + PersonalityEnable
                + " memory=" + MemoryEnable
                + " ai=" + (AiEnable ? "on" : "off")
                + " aiWeight=" + AiWeight.ToString("0.00", CultureInfo.InvariantCulture)
                + " personalityWeight=" + PersonalityWeight.ToString("0.00", CultureInfo.InvariantCulture)
                + " domains[war=" + B(AiWar) + " peace=" + B(AiPeace) + " join=" + B(AiJoin)
                + " rel=" + B(AiRelation) + " armyBan=" + B(AiArmyBan)
                + " alliance=" + B(AiAlliance) + " trade=" + B(AiTrade) + " vote=" + B(AiVote)
                + " battle=" + B(AiBattle) + " growth=" + B(AiTroopGrowth)
                + " wage=" + B(AiWage) + " size=" + B(AiSizeLimit) + " infl=" + B(AiInfluenceCost)
                + " drive=" + B(AiDrive) + " stance=" + B(AiBattleStance)
                + " exh=" + B(AiWarExhaustion) + "]"
                + " tp=" + B(AiThirdParty) + "(" + AiThirdPartyRadius.ToString("0", CultureInfo.InvariantCulture)
                + "/" + AiThirdPartyMax + "/波" + AiThirdPartyWaves + ")"
                + " maxDelta=" + AiMaxDelta.ToString("0.00", CultureInfo.InvariantCulture)
                + " showNumbers=" + B(ShowNumbers)
                + " maxRecords=" + MaxRecords
                + " debug=" + DebugLog
                + " guard=" + GuardGameTexts
                + " uiSection=" + EncyclopediaSection
                + " uiEvents=" + EncyclopediaEvents
                + " appearance=" + B(AppearanceEnable);
        }

        /// <summary>配置摘要里用的 on/off。</summary>
        private static string B(bool value)
        {
            return value ? "on" : "off";
        }

        /// <summary>CoopData 目录；日志/自检文件都放这里。</summary>
        public static string ResolveCoopDataDir()
        {
            string env = SafeEnv("LC_DATA_DIR");
            if (!string.IsNullOrEmpty(env) && Directory.Exists(env))
            {
                return env;
            }

            env = SafeEnv("COOP_DATA_DIR");
            if (!string.IsNullOrEmpty(env) && Directory.Exists(env))
            {
                return env;
            }

            // 测试服：TEST_DATA_DIR 指向 <inst>\DedicatedServer，配置在父目录。
            env = SafeEnv("TEST_DATA_DIR");
            if (!string.IsNullOrEmpty(env))
            {
                string parent = SafeParent(env);
                if (!string.IsNullOrEmpty(parent) && File.Exists(Path.Combine(parent, "mod-config.json")))
                {
                    return parent;
                }
                if (Directory.Exists(env))
                {
                    return env;
                }
            }

            env = SafeEnv("BANNERLORD_USER_DIR");
            if (!string.IsNullOrEmpty(env))
            {
                string parent = SafeParent(env);
                if (!string.IsNullOrEmpty(parent) && File.Exists(Path.Combine(parent, "mod-config.json")))
                {
                    return parent;
                }
                if (Directory.Exists(env))
                {
                    return env;
                }
            }

            try
            {
                string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (!string.IsNullOrEmpty(documents))
                {
                    string guess = Path.Combine(documents, "Mount and Blade II Bannerlord", "CoopData");
                    if (Directory.Exists(guess))
                    {
                        return guess;
                    }
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        private static string SafeEnv(string name)
        {
            try
            {
                return Environment.GetEnvironmentVariable(name);
            }
            catch
            {
                return null;
            }
        }

        private static string SafeParent(string path)
        {
            try
            {
                return Directory.GetParent(path)?.FullName;
            }
            catch
            {
                return null;
            }
        }
    }
}
