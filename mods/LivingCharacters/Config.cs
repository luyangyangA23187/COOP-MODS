using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace LivingCharacters
{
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

        public bool AiWar = true;
        public bool AiPeace = true;
        public bool AiJoin = true;
        public bool AiRelation = true;

        public bool AiAlliance = true;
        public bool AiTrade = true;
        public bool AiVote = true;
        public bool AiBattle = true;
        public bool AiTroopGrowth = true;

        /// <summary>工资 / 带兵上限 / 军团影响力成本。双端都要打，否则界面显示和实际不一致。</summary>
        public bool AiWage = true;
        public bool AiSizeLimit = true;
        public bool AiInfluenceCost = true;

        public bool AiDrive = true;

        /// <summary>每游戏小时驱动上限；PM 默认 3，实时限频会随游戏加速。</summary>
        public int AiDrivePerHour = 3;

        public bool AiDriveMove = true;

        /// <summary>驱动里「驰援被围友军」那一档（PM 的 ReinforceAlly；半径 60；走小时巡）。</summary>
        public bool AiDriveReinforce = true;

        /// <summary>驱动里「追击宿敌」那一档（PM 的 RevengeRival；半径 50，要求有恩怨记录）。</summary>
        public bool AiDriveRevenge = true;

        public bool RevengeOath = true;

        /// <summary>战斗结束后按性格给双方统领设「战场主动性」（PM `ApplyPersonalityBattleStance`）：只改 `party.Ai.SetInitiative` 的三个数，24 游戏小时后自动恢复。</summary>
        public bool AiBattleStance = true;

        public bool AiWarExhaustion = true;

        /// <summary>PM WarExhaustionScale 默认 1.0、范围 0.2~3.0，这里同样默认 1.0；&lt;=0 禁用累积。</summary>
        public float AiWarExhaustionScale = 1f;

        public bool AiArmyBan = false;

        /// <summary>PM WorldInitiativeBehavior：诸侯自建军团救援被围要地、久战家族主动请和。只在服务端判定并执行。</summary>
        public bool AiWorldInitiative = true;

        /// <summary>PM SettlementGovernanceBehavior：每 21 天按领主性格给封地选一项施政（抚恤/市集/民兵/积蓄/加税/安抚）。</summary>
        public bool AiGovernance = true;

        /// <summary>PM HonorDebtBehavior：报恩（被救或被释放过的领主带兵来救）与恩情记账。</summary>
    public bool AiHonorDebt = true;
    /// <summary>PM GenerosityGiftBehavior：慷慨领主每天给缺钱的玩家送钱。</summary>
    public bool AiGenerosityGift = true;
    /// <summary>对话送礼：向领主赠送 10k/50k/100k/200k 第纳尔换好感，同一领主三天冷却。服务端权威，客户端只置灰选项。</summary>
    public bool GiftOffer = true;
    /// <summary>客户端是否把 AI 行动（追击/驰援/回防/第三方介入/复仇立誓）弹成左侧通知；默认只写日志。</summary>
    public bool AiNotify;

        /// <summary>PM MapActionTrackingBehavior：给驱动下达的行军指令记账，并在小时巡里核对结果。</summary>
        public bool AiTrack = true;

        /// <summary>PM SocialBondBehavior：同处一地的领主每天累积交情、每周衰减 3%，供关系演化与界面读取。</summary>
        public bool AiSocialBonds = true;

        /// <summary>PM NaturalRelationsBehavior：每小时把成对领主的关系朝性格/文化/家族/记忆推出的目标值推进 1 点。PM 默认关，本模组默认开。</summary>
        public bool AiNaturalRelations = true;

        /// <summary>PM NaturalRelationPointsPerYear 默认 6。</summary>
        public int AiNaturalRelationPointsPerYear = 6;

        /// <summary>PM AdmirationBehavior：记战场胜仗/阵斩/竞技场胜场，算出别人对领主的敬仰 0~1。</summary>
        public bool AiAdmiration = true;

        /// <summary>PM GrudgeBattleBehavior.ProcessThirdPartyInterventions。</summary>
        public bool AiThirdParty = true;

        /// <summary>PM 原值 45。</summary>
        public float AiThirdPartyRadius = 45f;

        /// <summary>一场战斗最多让几支第三方真的介入（PM 也是 6）。</summary>
        public int AiThirdPartyMax = 6;

        /// <summary>默认 1 波，PM 为 0；Coop 战斗期间时间照走，需补扫中途进场部队，仍受 ai_third_party_max 限制。</summary>
        public int AiThirdPartyWaves = 1;

        public bool AiThirdPartyEvents = true;

        /// <summary>介入要不要同时改士气（PM 原值：增援 +8 / 侠义 +10 / 复仇 +6 / 间谍 +3 / 打劫 −5 在下令时结算；倒戈 −12、被辜负方 −15 等实际到场后结算）。</summary>
        public bool AiThirdPartyMorale = true;

        /// <summary>玩家战斗中介入需 Coop 把新部队加入运行中的 Mission；异常时启用此开关跳过。</summary>
        public bool AiThirdPartySkipPlayerBattle = false;

        /// <summary>管理器允许 0.5~3，默认 ±2.5。</summary>
        public float AiMaxDelta = PersonalityModifiers.DefaultMaxDelta;

        public bool ShowNumbers = true;
        public int MaxRecords = 10000;
        public bool DebugLog = false;

        public bool GuardGameTexts = true;

        /// <summary>FindText 自愈钩（默认关）：只覆盖「别的环节已把文本表弄成 null」的残余窗口，历史日志里命中 0 次。</summary>
        public bool GuardFindText = false;

        public bool EncyclopediaSection = true;

        public bool EncyclopediaEvents = true;


        /// <summary>存档单条目 int16 上限 32767；这两个键不在管理器 schema，需手改配置。</summary>
        public static int MaxWarExhaustionBuckets = 240;

        public static int MaxWarExhaustionBytes = 20000;

        /// <summary>键名必须与 tools/manager/schema.json 一致，否则管理器失效；战术键由 TacticsConfig 读取并纳入 selftest-lcwire 契约。</summary>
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
            TacticsConfig.Load(section);
            Log.Info("[tac] 战术建议已并入 LivingCharacters（ai_tactics_*）");
        }

        /// <summary>CoopBridge.Paths.DataRoot 只认 COOPDATA_DIR / 默认文档目录，本模组还认 LC_DATA_DIR / TEST_DATA_DIR / BANNERLORD_USER_DIR。
        /// 默认路径不存在而在老路径找到 mod-config.json 时，把 `COOPDATA_DIR` 指过去，让 Cfg / Paths 读同一份文件；默认路径存在时什么都不做。</summary>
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
                    case "personality_weight": cfg.PersonalityWeight = s.GetFloat(key, cfg.PersonalityWeight, 0f, 2f); break;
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
                    case "ai_world_initiative": cfg.AiWorldInitiative = s.GetBool(key, cfg.AiWorldInitiative); break;
                    case "ai_governance": cfg.AiGovernance = s.GetBool(key, cfg.AiGovernance); break;
            case "ai_honor_debt": cfg.AiHonorDebt = s.GetBool(key, cfg.AiHonorDebt); break;
            case "ai_generosity_gift": cfg.AiGenerosityGift = s.GetBool(key, cfg.AiGenerosityGift); break;
            case "gift_offer": cfg.GiftOffer = s.GetBool(key, cfg.GiftOffer); break;
            case "ai_notify": cfg.AiNotify = s.GetBool(key, cfg.AiNotify); break;
                    case "ai_track": cfg.AiTrack = s.GetBool(key, cfg.AiTrack); break;
                    case "ai_social_bonds": cfg.AiSocialBonds = s.GetBool(key, cfg.AiSocialBonds); break;
                    case "ai_natural_relations": cfg.AiNaturalRelations = s.GetBool(key, cfg.AiNaturalRelations); break;
                    case "ai_natural_relation_points_per_year": cfg.AiNaturalRelationPointsPerYear = s.GetInt(key, cfg.AiNaturalRelationPointsPerYear, 0, 60); break;
                    case "ai_admiration": cfg.AiAdmiration = s.GetBool(key, cfg.AiAdmiration); break;
                    case "ai_third_party": cfg.AiThirdParty = s.GetBool(key, cfg.AiThirdParty); break;
                    case "ai_third_party_radius": cfg.AiThirdPartyRadius = s.GetFloat(key, cfg.AiThirdPartyRadius, 0f, 300f); break;
                    case "ai_third_party_max": cfg.AiThirdPartyMax = s.GetInt(key, cfg.AiThirdPartyMax, 0, 50); break;
                    case "ai_third_party_waves": cfg.AiThirdPartyWaves = s.GetInt(key, cfg.AiThirdPartyWaves, 0, 10); break;
                    case "ai_third_party_events": cfg.AiThirdPartyEvents = s.GetBool(key, cfg.AiThirdPartyEvents); break;
                    case "ai_third_party_morale": cfg.AiThirdPartyMorale = s.GetBool(key, cfg.AiThirdPartyMorale); break;
                    case "ai_third_party_skip_player_battle": cfg.AiThirdPartySkipPlayerBattle = s.GetBool(key, cfg.AiThirdPartySkipPlayerBattle); break;
                    case "ai_max_delta": cfg.AiMaxDelta = s.GetFloat(key, cfg.AiMaxDelta, 0.5f, 3f); break;
                    case "show_numbers": cfg.ShowNumbers = s.GetBool(key, cfg.ShowNumbers); break;
                    case "max_records": cfg.MaxRecords = s.GetInt(key, cfg.MaxRecords, 100, 200000); break;
                    case "debug_log": cfg.DebugLog = s.GetBool(key, cfg.DebugLog); break;
                    case "guard_game_texts": cfg.GuardGameTexts = s.GetBool(key, cfg.GuardGameTexts); break;
                    case "guard_find_text": cfg.GuardFindText = s.GetBool(key, cfg.GuardFindText); break;
                    case "encyclopedia_section": cfg.EncyclopediaSection = s.GetBool(key, cfg.EncyclopediaSection); break;
                    case "encyclopedia_events": cfg.EncyclopediaEvents = s.GetBool(key, cfg.EncyclopediaEvents); break;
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
                + " findText=" + B(GuardFindText)
                + " uiSection=" + EncyclopediaSection
                + " uiEvents=" + EncyclopediaEvents;
        }

        private static string B(bool value)
        {
            return value ? "on" : "off";
        }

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
