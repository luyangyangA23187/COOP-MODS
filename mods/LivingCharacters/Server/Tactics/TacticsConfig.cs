using System.Globalization;

namespace LivingCharacters
{
    /// <summary>
    /// 战术建议的配置。新配置只认 livingCharacters 段的 ai_tactics_* 键；
    /// 旧独立 WarCouncil 模组的 warCouncil 段仍作为兼容输入读取，主段有同名语义时优先。
    /// 数值调参全部属于高级项，日常只需要「启用战术建议」和「基础谨慎度」。
    /// </summary>
    internal sealed class TacticsConfig
    {
        public static TacticsConfig Current = new TacticsConfig();

        public bool Enable = true;
        public bool NoChaseFaster = true;
        public float ChaseSpeedMargin = 0.05f;
        public float ChasePenalty = 0.25f;
        public float Caution = 0.3f;
        public float CautionMinMult = 0.1f;
        public bool DefendNearby = true;
        public float DefendNearbyBoost = 0.6f;
        public bool SiegeNoBypass = true;
        public float BypassRatio = 0.75f;
        public float BypassPenalty = 0.3f;
        public bool VerboseLog = false;

        public static TacticsConfig Load(CfgSection primary)
        {
            TacticsConfig cfg = new TacticsConfig();
            cfg.ApplyLegacy(Cfg.Load("warCouncil"));

            if (primary != null)
            {
                cfg.Enable = primary.GetBool("ai_tactics", cfg.Enable);
                cfg.NoChaseFaster = primary.GetBool("ai_tactics_no_chase", cfg.NoChaseFaster);
                cfg.ChaseSpeedMargin = primary.GetFloat("ai_tactics_chase_margin", cfg.ChaseSpeedMargin, 0f, 0.5f);
                cfg.ChasePenalty = primary.GetFloat("ai_tactics_chase_penalty", cfg.ChasePenalty, 0f, 1f);
                cfg.Caution = primary.GetFloat("ai_tactics_caution", cfg.Caution, 0f, 2f);
                cfg.CautionMinMult = primary.GetFloat("ai_tactics_caution_min", cfg.CautionMinMult, 0f, 1f);
                cfg.DefendNearby = primary.GetBool("ai_tactics_defend", cfg.DefendNearby);
                cfg.DefendNearbyBoost = primary.GetFloat("ai_tactics_defend_boost", cfg.DefendNearbyBoost, 0f, 3f);
                cfg.SiegeNoBypass = primary.GetBool("ai_tactics_siege", cfg.SiegeNoBypass);
                cfg.BypassRatio = primary.GetFloat("ai_tactics_bypass_ratio", cfg.BypassRatio, 0.1f, 1.5f);
                cfg.BypassPenalty = primary.GetFloat("ai_tactics_bypass_penalty", cfg.BypassPenalty, 0f, 1f);
                cfg.VerboseLog = primary.GetBool("ai_tactics_verbose_log", cfg.VerboseLog);
            }

            Current = cfg;
            Log.Info("[tac] 战术建议配置: " + cfg.Describe());
            return cfg;
        }

        private void ApplyLegacy(CfgSection legacy)
        {
            if (legacy == null || legacy.Count == 0)
            {
                return;
            }

            Enable = legacy.GetBool("enable", Enable);
            NoChaseFaster = legacy.GetBool("no_chase_faster", NoChaseFaster);
            ChaseSpeedMargin = legacy.GetFloat("chase_speed_margin", ChaseSpeedMargin, 0f, 0.5f);
            ChasePenalty = legacy.GetFloat("chase_penalty", ChasePenalty, 0f, 1f);
            Caution = legacy.GetFloat("caution", Caution, 0f, 2f);
            CautionMinMult = legacy.GetFloat("caution_min_mult", CautionMinMult, 0f, 1f);
            DefendNearby = legacy.GetBool("defend_nearby", DefendNearby);
            DefendNearbyBoost = legacy.GetFloat("defend_nearby_boost", DefendNearbyBoost, 0f, 3f);
            SiegeNoBypass = legacy.GetBool("siege_no_bypass", SiegeNoBypass);
            BypassRatio = legacy.GetFloat("bypass_ratio", BypassRatio, 0.1f, 1.5f);
            BypassPenalty = legacy.GetFloat("bypass_penalty", BypassPenalty, 0f, 1f);
            VerboseLog = legacy.GetBool("verbose_log", VerboseLog);
            Log.Info("[tac] 已兼容读取旧 warCouncil 配置段");
        }

        public string Describe()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "enable={0}, caution={1:0.##}, noChase={2}, defend={3}, noBypass={4}, verbose={5}",
                Enable, Caution, NoChaseFaster, DefendNearby, SiegeNoBypass, VerboseLog);
        }
    }
}
