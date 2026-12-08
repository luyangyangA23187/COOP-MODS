using System;
using System.Collections.Generic;
using CoopBridge;
using System.Globalization;
using System.IO;
using System.Text;

namespace CoopBattleImmersion
{
    /// <summary>
    /// 模块配置。读取顺序（CoopBridge.Cfg）：
    ///   1) CoopData\mod-config.json 的 "battleImmersion" 段（管理器「模组配置」写的就是它；
    ///      段存在且非空时**完全**以它为准，不合并下一层）；
    ///   2) 段缺失/为空时退回 Modules\CoopBattleImmersion\ModuleData\immersion_config.txt（key=value）；
    ///   3) 都没有就用本类的字段默认值。
    ///
    /// 为什么不用 MCM：MCM 要拖 ButterLib + UIExtenderEx + MBOptionScreen 三个依赖，
    /// 联机环境下多一层不确定性；本模块的开关也不多，沿用仓库里 fix_config.txt 的做法。
    /// </summary>
    internal sealed class Config
    {
        // ── 总开关 ────────────────────────────────────────────────
        public bool Enabled = true;

        // ── 我方号角 ──────────────────────────────────────────────
        public bool PlayerHorns = true;
        /// <summary>开战号角（部署阶段结束时对我方 + 友军各吹一次）。</summary>
        public bool BattleStartHorn = true;
        /// <summary>选中编队时让该编队队长喊一声兵种名（原版只有发令者喊）。</summary>
        public bool FormationSelectVoice = true;
        public int PlayerHornSmall = 50;
        public int PlayerHornLarge = 250;

        // ── 友军 AI / 敌方号角 ────────────────────────────────────
        public bool EnemyHorns = true;
        /// <summary>敌方 AI 只在战场 host 上跑，非 host 收不到事件；默认只在 host 播，避免"我听到你没听到"。</summary>
        public bool EnemyHornsHostOnly = true;
        public int EnemyHornSmall = 30;
        public int EnemyHornLarge = 150;
        /// <summary>敌方弓兵/弓骑兵不放号角（原 3.7.0 的「禁用敌方远程号角」）。</summary>
        public bool EnemyHornsSkipRanged = true;
        /// <summary>同一编队两次号角的最小间隔（秒），防止 AI 反复变阵刷屏。</summary>
        public float HornCooldown = 3f;
        /// <summary>被委派给 AI 的己方编队是否也播号角。</summary>
        public bool AiTeammateHorns = true;
        /// <summary>AI 编队号角的最小间隔（秒）。AI 会反复重下同一个命令，太短会像节拍器。</summary>
        public float AiHornCooldown = 15f;
        /// <summary>AI 编队冲锋/撤退时，以小队长名义弹一条战场报告（左侧小播报）。</summary>
        public bool CaptainReport = true;
        /// <summary>两条"小队长报告"之间的最小间隔（秒）。</summary>
        public float CaptainReportInterval = 2.5f;

        // ── 命令播报 ──────────────────────────────────────────────
        public bool Popup = true;
        public bool PopupOnlyHero = false;
        public int PopupFrequency = 25;

        // ── 冲锋呐喊 ──────────────────────────────────────────────
        public bool ChargeShout = true;
        public float ShoutDelayMin = 0.3f;
        public float ShoutDelayMax = 4f;
        public int ShoutMaxAgents = 20;
        /// <summary>骑马单位喊杀时用 Yell 而非 HorseRally（对应原 mod 的 MakeVoiceHorseRallyPatch，但我们不打补丁）。</summary>
        public bool MountedShoutYell = true;
        /// <summary>优先挑离玩家这个半径内的士兵喊杀（声音近、听得清），不够再随机补。</summary>
        public float ShoutPreferRadius = 60f;
        /// <summary>
        /// 第一声喊杀至少等这么久（秒）。玩家的口令语音是在下令那一刻播的，
        /// 起喊太快会把它盖掉/挤掉（实测 67 人编队挑 48 人喊，玩家自己反而听不见）。
        /// </summary>
        public float ShoutStartDelay = 0.9f;
        /// <summary>一次最多让编队的百分之多少喊（0.25 = 四分之一），再和 shout_max_agents 取小。</summary>
        public float ShoutMaxFraction = 0.25f;
        /// <summary>两次喊杀的全局冷却（秒）：连续点冲锋时不要一波未平一波又起。</summary>
        public float ShoutCooldown = 4f;

        // ── 自动卸马（会改 agent 状态，默认关）────────────────────
        public bool AutoDismount = false;

        // ── 战场旗帜（大旗克隆，小旗背挂现有士兵；默认开）──────────
        public bool BannerEnabled = true;
        public int BannerMinTier = 6;
        /// <summary>每 N 名合格士兵生成 1 名大旗手；0 关闭大旗。</summary>
        public int BannerLargeRatio = 100;
        /// <summary>每 N 名合格士兵给 1 名现有士兵背挂小旗；0 关闭小旗。</summary>
        public int BannerSmallRatio = 50;
        /// <summary>每个编队的大旗手数量上限（大旗会克隆 Agent，所以要限）。小旗没有这个上限：
        /// 小旗只给现有士兵背挂、不新增 Agent，数量只由 banner_small_ratio 决定。</summary>
        public int BannerLargeMaxPerFormation = 1;
        public bool BannerIncludeEnemies = true;
        /// <summary>攻城部署场（`SiegeDeploymentMissionController`）也挂旗帜与沉浸逻辑。
        /// 2026-12-06 之前一律跳过攻城，实机连着几场都是攻城 → 一面旗都没生成（RYB 原版攻城里同样举旗）。</summary>
        public bool BannerAllowSiege = true;
        /// <summary>大旗整体缩放倍数（宽高一起缩放）。引擎的 WeaponData.ScaleFactor 直接乘在网格上。</summary>
        public float BannerLargeScale = 1.8f;
        /// <summary>小旗整体缩放倍数。小旗背在背上，默认 0.6。</summary>
        public float BannerSmallScale = 0.6f;

        // ── 大战场预设与无主旗帜清理（2026-12-06 用户要求）──────
        /// <summary>战场人数超过这个值就改用「大战场」那一套旗帜数量；0 表示始终用上面的常规配置。</summary>
        public int BannerBigThreshold = 1500;
        /// <summary>大战场预设的大旗比例（每 N 人一面）。</summary>
        public int BannerBigLargeRatio = 300;
        /// <summary>大战场预设的小旗比例（每 N 人一面）。</summary>
        public int BannerBigSmallRatio = 150;
        /// <summary>大战场预设的大旗每编队上限。</summary>
        public int BannerBigLargeMaxPerFormation = 1;
        /// <summary>掉在地上的无主旗帜多少秒后删掉（0 表示不删）。
        /// 引擎自己不会删：Mission.SpawnWeaponAux 里 hasLifeTime2 = !flag && hasLifeTime，
        /// 只要 weapon.IsBanner() 就一律拿 float.MaxValue 的删除计时。</summary>
        public float BannerGroundCleanupSeconds = 5f;

        /// <summary>
        /// 强制把本机当作战场 host（键 force_host）。**只给测试用**：
        /// Coop 的真实 host 是服务器挑的一个玩家客户端，判不出来时所有 host-only 表现都会静音，
        /// 离线/单机想验证号角与自动卸马就把这个打开。正式联机不要开，否则两台机器都会播敌方号角。
        /// </summary>
        public bool ForceHost = false;

        public bool DebugLog = false;

        // ─────────────────────────────────────────────────────────

        public static Config ParseText(string text, out List<string> unknownKeys)
        {
            Config cfg = new Config();
            unknownKeys = null;

            if (string.IsNullOrEmpty(text))
            {
                return cfg;
            }

            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';' || line.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                int sep = line.IndexOfAny(new[] { '=', ':' });
                if (sep <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, sep).Trim().ToLowerInvariant();
                string value = line.Substring(sep + 1).Trim();
                if (value.Length == 0)
                {
                    continue;
                }

                if (!cfg.Apply(key, value))
                {
                    if (unknownKeys == null)
                    {
                        unknownKeys = new List<string>();
                    }
                    unknownKeys.Add(key + "=" + value);
                }
            }

            cfg.Clamp();
            return cfg;
        }

        private bool Apply(string key, string value)
        {
            switch (key)
            {
                case "enabled": return TryBool(value, ref Enabled);
                case "player_horns": return TryBool(value, ref PlayerHorns);
                case "battle_start_horn": return TryBool(value, ref BattleStartHorn);
                case "formation_select_voice": return TryBool(value, ref FormationSelectVoice);
                case "player_horn_small": return TryInt(value, ref PlayerHornSmall);
                case "player_horn_large": return TryInt(value, ref PlayerHornLarge);
                case "enemy_horns": return TryBool(value, ref EnemyHorns);
                case "enemy_horns_host_only": return TryBool(value, ref EnemyHornsHostOnly);
                case "enemy_horn_small": return TryInt(value, ref EnemyHornSmall);
                case "enemy_horn_large": return TryInt(value, ref EnemyHornLarge);
                case "enemy_horns_skip_ranged": return TryBool(value, ref EnemyHornsSkipRanged);
                case "horn_cooldown": return TryFloat(value, ref HornCooldown);
                case "ai_teammate_horns": return TryBool(value, ref AiTeammateHorns);
                case "ai_horn_cooldown": return TryFloat(value, ref AiHornCooldown);
                case "captain_report": return TryBool(value, ref CaptainReport);
                case "captain_report_interval": return TryFloat(value, ref CaptainReportInterval);
                case "popup": return TryBool(value, ref Popup);
                case "popup_only_hero": return TryBool(value, ref PopupOnlyHero);
                case "popup_frequency": return TryInt(value, ref PopupFrequency);
                case "charge_shout": return TryBool(value, ref ChargeShout);
                case "shout_delay_min": return TryFloat(value, ref ShoutDelayMin);
                case "shout_delay_max": return TryFloat(value, ref ShoutDelayMax);
                case "shout_max_agents": return TryInt(value, ref ShoutMaxAgents);
                case "mounted_shout_yell": return TryBool(value, ref MountedShoutYell);
                case "shout_prefer_radius": return TryFloat(value, ref ShoutPreferRadius);
                case "shout_start_delay": return TryFloat(value, ref ShoutStartDelay);
                case "shout_max_fraction": return TryFloat(value, ref ShoutMaxFraction);
                case "shout_cooldown": return TryFloat(value, ref ShoutCooldown);
                case "auto_dismount": return TryBool(value, ref AutoDismount);
                case "banner_enabled": return TryBool(value, ref BannerEnabled);
                case "banner_min_tier": return TryInt(value, ref BannerMinTier);
                case "banner_large_ratio": return TryInt(value, ref BannerLargeRatio);
                case "banner_small_ratio": return TryInt(value, ref BannerSmallRatio);
                case "banner_large_max_per_formation": return TryInt(value, ref BannerLargeMaxPerFormation);
                case "banner_include_enemies": return TryBool(value, ref BannerIncludeEnemies);
                case "banner_allow_siege": return TryBool(value, ref BannerAllowSiege);
                case "banner_large_scale": return TryFloat(value, ref BannerLargeScale);
                case "banner_small_scale": return TryFloat(value, ref BannerSmallScale);
                case "banner_big_threshold": return TryInt(value, ref BannerBigThreshold);
                case "banner_big_large_ratio": return TryInt(value, ref BannerBigLargeRatio);
                case "banner_big_small_ratio": return TryInt(value, ref BannerBigSmallRatio);
                case "banner_big_large_max_per_formation": return TryInt(value, ref BannerBigLargeMaxPerFormation);
                case "banner_ground_cleanup_seconds": return TryFloat(value, ref BannerGroundCleanupSeconds);
                case "force_host": return TryBool(value, ref ForceHost);
                case "debug_log": return TryBool(value, ref DebugLog);
                default: return false;
            }
        }

        private void Clamp()
        {
            PlayerHornSmall = ClampInt(PlayerHornSmall, 0, 5000);
            PlayerHornLarge = ClampInt(PlayerHornLarge, 0, 5000);
            EnemyHornSmall = ClampInt(EnemyHornSmall, 0, 5000);
            EnemyHornLarge = ClampInt(EnemyHornLarge, 0, 5000);
            HornCooldown = ClampFloat(HornCooldown, 0f, 60f);
            AiHornCooldown = ClampFloat(AiHornCooldown, 1f, 120f);
            CaptainReportInterval = ClampFloat(CaptainReportInterval, 0.5f, 60f);
            PopupFrequency = ClampInt(PopupFrequency, 0, 100);
            ShoutDelayMin = ClampFloat(ShoutDelayMin, 0f, 10f);
            ShoutDelayMax = ClampFloat(ShoutDelayMax, 0f, 10f);
            if (ShoutDelayMax < ShoutDelayMin)
            {
                ShoutDelayMax = ShoutDelayMin;
            }
            ShoutMaxAgents = ClampInt(ShoutMaxAgents, 0, 200);
            ShoutPreferRadius = ClampFloat(ShoutPreferRadius, 0f, 500f);
            ShoutStartDelay = ClampFloat(ShoutStartDelay, 0f, 10f);
            ShoutMaxFraction = ClampFloat(ShoutMaxFraction, 0.05f, 1f);
            ShoutCooldown = ClampFloat(ShoutCooldown, 1f, 60f);
            BannerMinTier = ClampInt(BannerMinTier, 0, 11);
            BannerLargeRatio = ClampInt(BannerLargeRatio, 0, 10000);
            BannerSmallRatio = ClampInt(BannerSmallRatio, 0, 10000);
            // 每个编队最多一面大旗（2026-12-06 17:09 用户口径）：编队旗子光环只认扛大旗的那个人，
            // 一面以上会让「这个编队到底吃哪面旗的词缀」说不清，也会让被换掉武器的士兵翻倍。
            // 0 仍然表示关闭大旗。
            BannerLargeMaxPerFormation = ClampInt(BannerLargeMaxPerFormation, 0, 1);
            BannerLargeScale = ClampFloat(BannerLargeScale, 0.2f, 5f);
            BannerSmallScale = ClampFloat(BannerSmallScale, 0.1f, 3f);
            BannerBigThreshold = ClampInt(BannerBigThreshold, 0, 10000);
            BannerBigLargeRatio = ClampInt(BannerBigLargeRatio, 0, 10000);
            BannerBigSmallRatio = ClampInt(BannerBigSmallRatio, 0, 10000);
            // 大战场预设同样一个编队最多一面大旗。
            BannerBigLargeMaxPerFormation = ClampInt(BannerBigLargeMaxPerFormation, 0, 1);
            BannerGroundCleanupSeconds = ClampFloat(BannerGroundCleanupSeconds, 0f, 120f);
        }

        /// <summary>模组自带的兜底配置（CoopData\mod-config.json 里没有 battleImmersion 段时读它）。</summary>
        public static string TemplateFile
        {
            get { return Path.Combine(CoopBridge.Paths.ModuleRoot, "ModuleData", "immersion_config.txt"); }
        }

        /// <summary>
        /// 走 CoopBridge.Cfg 读配置：mod-config.json 的 battleImmersion 段优先，
        /// 段缺失时退回 ModuleData\immersion_config.txt，都读不到就用字段默认值。
        /// created=true 表示两层都没有、这次写出了默认模板（方便玩家照着改）。
        /// </summary>
        public static Config Load(out bool created)
        {
            created = false;
            try
            {
                CoopBridge.CfgSection section = CoopBridge.Cfg.Load("battleImmersion", TemplateFile);
                if (section.Count == 0)
                {
                    created = true;
                    WriteTemplate();
                    return new Config();
                }

                // 统一转成 key=value 文本再走 ParseText：默认值、未知键、钳制只有一份实现，
                // JSON 里的 bool/数字由 CfgSection.Get 转成字符串（true/50/2.5）。
                StringBuilder text = new StringBuilder();
                foreach (string key in section.Keys)
                {
                    string value = section.Get(key, null);
                    if (string.IsNullOrEmpty(value))
                    {
                        continue;
                    }
                    text.Append(key).Append('=').Append(value).Append('\n');
                }

                List<string> unknown;
                Config cfg = ParseText(text.ToString(), out unknown);
                if (unknown != null && unknown.Count > 0)
                {
                    Log.Warn("配置里有 " + unknown.Count + " 个不认识的键（已忽略）: " + string.Join(", ", unknown.ToArray()));
                }
                return cfg;
            }
            catch (Exception e)
            {
                Log.Warn("读取配置失败，使用默认值: " + e.Message);
            }

            return new Config();
        }

        private static void WriteTemplate()
        {
            try
            {
                string path = TemplateFile;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(path, DefaultText, new UTF8Encoding(false));
                Log.Info("已生成默认配置模板: " + path);
            }
            catch (Exception e)
            {
                Log.Warn("写默认配置模板失败: " + e.Message);
            }
        }

        public string Describe()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("enabled=").Append(Enabled ? "true" : "false");
            sb.Append(", player_horns=").Append(PlayerHorns ? "true" : "false")
              .Append('(').Append(PlayerHornSmall).Append('/').Append(PlayerHornLarge).Append(')');
            sb.Append(", enemy_horns=").Append(EnemyHorns ? "true" : "false")
              .Append(EnemyHornsHostOnly ? "[host-only]" : "[all]")
              .Append('(').Append(EnemyHornSmall).Append('/').Append(EnemyHornLarge).Append(')');
            sb.Append(", ai_teammate_horns=").Append(AiTeammateHorns ? "true" : "false");
            sb.Append(", ai_cooldown=").Append(AiHornCooldown.ToString("0.0", CultureInfo.InvariantCulture));
            sb.Append(", captain_report=").Append(CaptainReport ? "true" : "false");
            sb.Append(", start_horn=").Append(BattleStartHorn ? "true" : "false");
            sb.Append(", select_voice=").Append(FormationSelectVoice ? "true" : "false");
            sb.Append(", enemy_skip_ranged=").Append(EnemyHornsSkipRanged ? "true" : "false");
            sb.Append(", cooldown=").Append(HornCooldown.ToString("0.0", CultureInfo.InvariantCulture));
            sb.Append(", popup=").Append(Popup ? "true" : "false").Append('(').Append(PopupFrequency).Append("%)");
            sb.Append(", shout=").Append(ChargeShout ? "true" : "false")
              .Append('(').Append(ShoutDelayMin.ToString("0.0", CultureInfo.InvariantCulture)).Append('-')
              .Append(ShoutDelayMax.ToString("0.0", CultureInfo.InvariantCulture)).Append("s x")
              .Append(ShoutMaxAgents).Append(')');
            sb.Append(", auto_dismount=").Append(AutoDismount ? "true" : "false");
            sb.Append(", banners=").Append(BannerEnabled ? "true" : "false")
              .Append("(tier>=").Append(BannerMinTier)
              .Append(", large=1/").Append(BannerLargeRatio)
              .Append(" max ").Append(BannerLargeMaxPerFormation)
              .Append(", small=1/").Append(BannerSmallRatio)
              .Append(", scale=").Append(BannerLargeScale.ToString("0.0", CultureInfo.InvariantCulture))
              .Append('/').Append(BannerSmallScale.ToString("0.0", CultureInfo.InvariantCulture))
              .Append(", enemies=").Append(BannerIncludeEnemies ? "true" : "false")
              .Append(", siege=").Append(BannerAllowSiege ? "true" : "false")
              .Append(", big=1/").Append(BannerBigLargeRatio)
              .Append(" max ").Append(BannerBigLargeMaxPerFormation)
              .Append(", big-small=1/").Append(BannerBigSmallRatio)
              .Append(" over ").Append(BannerBigThreshold)
              .Append(", ground=").Append(BannerGroundCleanupSeconds.ToString("0.0", CultureInfo.InvariantCulture)).Append("s")
              .Append(')');
            sb.Append(", force_host=").Append(ForceHost ? "true" : "false");
            sb.Append(", debug=").Append(DebugLog ? "true" : "false");
            return sb.ToString();
        }

        public static string DefaultText
        {
            get
            {
                return
@"# CoopBattleImmersion（战场沉浸）配置
# 重新进战斗生效；改完不用重启游戏，下一场战斗读这里的值。
# 所有音效都用原版音效库（event:/ui/mission/horns/*、event:/alerts/horns/*），不自带音频文件。

# 总开关
enabled = true

# ── 我方号角 ─────────────────────────────────────────────────
# 下令时按参与编队的总人数选大小号：>= player_horn_large 用大号，>= player_horn_small 用小号
player_horns = true
# 部署结束时的开战号角（我方 + 友军各一次）
battle_start_horn = true
# 选中编队时让该编队队长喊一声兵种名
formation_select_voice = true
player_horn_small = 50
player_horn_large = 250

# ── 敌方 / 友军 AI 号角 ──────────────────────────────────────
# 联机注意：敌方 AI 只在战场 host 上模拟，非 host 收不到 AI 事件；
# 默认只让 host 播，避免“我听到你没听到”。单人/单机可设 false 放开。
enemy_horns = true
enemy_horns_host_only = true
enemy_horn_small = 30
enemy_horn_large = 150
# 敌方弓兵/弓骑兵不放号角（对应原 mod 的「禁用敌方远程号角」）
enemy_horns_skip_ranged = true
# 同一编队两次号角的最小间隔（秒）
horn_cooldown = 3
# AI 编队号角的最小间隔（秒）：AI 会反复重下同一条命令，太短会像节拍器
ai_horn_cooldown = 15
# AI 编队冲锋/撤退时，以小队长名义弹一条战场报告
captain_report = true
captain_report_interval = 2.5
# 被委派给 AI 的己方编队是否也播号角
ai_teammate_horns = true

# ── 命令播报（屏幕左侧的小弹窗，带说话人头像）───────────────
popup = true
popup_only_hero = false
popup_frequency = 25

# ── 冲锋呐喊（士兵喊杀，纯本地音效）──────────────────────────
charge_shout = true
# 第一声喊杀至少等多久（秒）：给玩家自己的口令语音留出窗口，否则会把主天使的声音盖掉
shout_start_delay = 0.9
shout_delay_min = 0.3
shout_delay_max = 4
# 一次最多几个人喊（再乘 shout_max_fraction 取小）
shout_max_agents = 20
shout_max_fraction = 0.25
# 优先挑离玩家这个半径内的士兵喊杀，不够再随机补（远处的声音听不清）
shout_prefer_radius = 60
# 两次喊杀的全局冷却（秒），连续点冲锋不会叠起来
shout_cooldown = 4
# 骑马单位喊杀用 Yell（原 mod 用 MakeVoice 补丁把 HorseRally 换成 Yell；我们不打补丁，直接换语音）
mounted_shout_yell = true

# ── 自动卸马 ─────────────────────────────────────────────────
# 唯一会改 agent 状态的逻辑：步兵/弓兵编队指挥官骑马时自动下马。
# 联机里非 host 执行别人看不到，所以默认关；要开请确认自己是 host。
auto_dismount = false

# ── 战场旗帜（大旗克隆，小旗背挂现有士兵；默认开）────────────────
# 仅战场 host 在野战开始 3 秒后按当时编队处理一次；大旗克隆继承马匹，小旗不新增 Agent。
# 旗帜没有增益；大旗克隆死亡/受伤不写回真实部队。跨端接收仍待真人验证。
banner_enabled = true
# 只有达到该兵种阶数的普通士兵可作为大旗母体或小旗背挂目标；0 表示不限阶。
banner_min_tier = 6
# 大旗：每个编队**固定一面**（不再按比例，2026-12-06 17:12 用户口径）；banner_large_ratio 已废弃，只留兼容。
# 小旗每 N 名合格士兵背挂 1 面，向下取整，0 表示关闭小旗。
banner_large_ratio = 100
banner_small_ratio = 50
# 大旗每个编队的数量上限，代码里硬夹在 0..1：0 表示关闭大旗，1 表示每编队最多一面。
# 为什么只许一面：编队旗子光环只认扛大旗的那个人，多面会让「吃哪面旗的词缀」说不清。
# 小旗没有每编队上限：只给现有士兵背挂、不新增 Agent，数量完全由 banner_small_ratio 决定。
banner_large_max_per_formation = 1
# false 时只给玩家方与友军生成，不给敌方生成。
banner_include_enemies = true
# 攻城部署场（SiegeDeploymentMissionController）也生成旗帜；false 则只在野战生成。
# 攻城和野战共用 DeploymentMissionController 这条部署路径，RYB 原版攻城同样举旗。
banner_allow_siege = true
# 大旗/小旗的整体缩放倍数（宽高一起缩放）：大旗默认 1.8，小旗默认 0.6。
# 想让大旗更高更大就调大 banner_large_scale（上限 5），小旗改 banner_small_scale（上限 3）。
banner_large_scale = 1.8
banner_small_scale = 0.6

# ── 大战场预设（战场人数超过阈值时改用另一套旗帜数量）──────
# banner_big_threshold = 0 表示关闭这套预设，永远用上面的常规配置。
# 大战场预设里大旗同样是每编队固定一面，banner_big_large_ratio 已废弃。
banner_big_threshold = 1500
banner_big_large_ratio = 300
banner_big_small_ratio = 150
banner_big_large_max_per_formation = 1
# 掉在地上的无主旗帜多少秒后删掉（引擎自己不会删旗帜）；0 表示不删。
banner_ground_cleanup_seconds = 5

# 强制把本机当作战场 host（**只给测试用**）。
# Coop 的 host 是服务器挑的一个玩家客户端，判定不出来时 host-only 的表现（敌方号角、自动卸马）会静音；
# 单机/离线想验证就设 true。正式联机保持 false，否则每台机器都会播敌方号角。
force_host = false

# 诊断日志（写 battle_immersion.log）
debug_log = false
";
            }
        }

        // ── 解析小工具 ────────────────────────────────────────────
        private static bool TryBool(string value, ref bool target)
        {
            switch (value.ToLowerInvariant())
            {
                case "true":
                case "1":
                case "yes":
                case "on":
                    target = true;
                    return true;
                case "false":
                case "0":
                case "no":
                case "off":
                    target = false;
                    return true;
                default:
                    return false;
            }
        }

        private static bool TryInt(string value, ref int target)
        {
            int parsed;
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                target = parsed;
                return true;
            }
            return false;
        }

        private static bool TryFloat(string value, ref float target)
        {
            float parsed;
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                target = parsed;
                return true;
            }
            return false;
        }

        private static int ClampInt(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        private static float ClampFloat(float value, float min, float max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
