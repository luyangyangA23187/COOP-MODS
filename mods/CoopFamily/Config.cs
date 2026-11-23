using System;

namespace CoopFamily
{
    /// <summary>
    /// 全部可调项。默认值取自 MarriageFertility 的实测默认值（它的生育参数就是官方
    /// DefaultPregnancyModel 的原值），所以「不改配置 = 原版手感」。
    /// </summary>
    internal sealed class Config
    {
        public static Config Current = new Config();

        // ── 婚姻规则 ───────────────────────────────────────────────
        public bool AllowSameGenderMarriage = false;
        public bool AllowRelatedMarriage = false;
        public int MinMarriageAgeMale = 18;
        public int MinMarriageAgeFemale = 18;

        /// <summary>
        /// 好感度达到这个值时，对话里出现"求婚"选项（对方直接答应）。
        /// 注意：它**不再是结婚门槛**——没到 50 也能走原版追求流程结婚。
        /// 0 = 不显示这个快捷求婚选项。
        /// </summary>
        public int MinRelationForMarriage = 50;

        /// <summary>
        /// `familyRules.minRelationForMarriage` 这个键有没有在配置文件里出现过。
        ///
        /// 这个 key 只存在于**本机**的 mod-config.json——Coop 只同步 modOptions，
        /// familyRules 会被丢进 ModConfigData.UnknownKeys 不上网。所以队友的机器上
        /// 很可能整段 familyRules 都不存在，那就别拿"内置默认 50"去挡人家的选项，
        /// 否则表现就是"只有主机能看到求婚"。没显式配置 = 不做关系门槛，
        /// 真正的判定交给服务端（服务端那份配置才是权威的）。
        /// </summary>
        public bool RelationGateConfigured;

        /// <summary>关系门槛是否真的生效（显式配置过 且 阈值 &gt; 0）。</summary>
        public bool ShouldApplyRelationGate
        {
            get { return RelationGateConfigured && MinRelationForMarriage > 0; }
        }

        /// <summary>
        /// 客户端没有自己的 familyRules 时用的"宽松显示"默认值：
        /// 只影响**界面是否显示**，能不能真的结婚由服务端判定。
        /// 这样客户端配置缺省/过期也不会把选项藏起来。
        /// </summary>
        public static Config CreatePermissiveClientDefaults()
        {
            Config c = new Config();
            c.AllowSameGenderMarriage = true;
            c.AllowRelatedMarriage = true;
            c.MinRelationForMarriage = 0;
            c.RelationGateConfigured = false;
            c.ApplyRelationGateToNpc = false;
            c.EnableDirectProposal = true;
            c.InstantMarriageFree = true;
            c.SpouseAlwaysJoinPlayerClan = true;
            c.AllowMultipleSpouses = true;
            c.OnlyPlayerPolygamy = true;
            c.AllowMarryMarriedTarget = true;
            c.ExHusbandRelationPenalty = -40;
            c.EnableNpcMarriage = false;
            c.NpcDailyMarriageChance = 0.2f;
            // 客户端不跑生育/成长，保持关闭，避免客户端算出和服务端不一样的东西
            c.EnableCustomPregnancy = false;
            c.EnableFastGrowth = false;
            c.PlayerMaxChildren = 30;
            c.LordMaxChildren = 30;
            c.ChildJoinsMotherClan = true;
            return c;
        }

        /// <summary>关系门槛是否也用于 NPC 之间（已废弃：现在只影响玩家对话，保留键位兼容旧配置）</summary>
        public bool ApplyRelationGateToNpc = false;

        /// <summary>开启"好感度达标的快捷求婚对话"。</summary>
        public bool EnableDirectProposal = true;

        /// <summary>快捷求婚时把聘礼价格归零（否则 AI 会因为 -renown 直接拒绝）。</summary>
        public bool InstantMarriageFree = true;

        public bool SpouseAlwaysJoinPlayerClan = true;

        public bool AllowMultipleSpouses = false;
        public bool OnlyPlayerPolygamy = true;
        public bool AllowMarryMarriedTarget = false;

        /// <summary>娶走别人的妻子时，与前夫的关系变化（默认 -40，0 = 不惩罚）。</summary>
        public int ExHusbandRelationPenalty = -40;

        public bool EnableNpcMarriage = false;
        public float NpcDailyMarriageChance = 0.2f;
        public bool EnableNpcAgeDifferenceLimit = false;
        public int NpcMaxAgeDifference = 20;

        /// <summary>入赘/母系婚姻（M4 启用，现在只占位）。</summary>
        public bool EnableMatrilocalMarriage = false;

        // ── 生育规则 ───────────────────────────────────────────────
        public bool EnableCustomPregnancy = false;
        public float ChanceMainHero = 2f;
        public float ChancePlayerClan = 2f;
        public float ChanceOthers = 2f;

        public int MinPregnancyAge = 18;
        public int MaxPregnancyAge = 45;
        public float PregnancyDays = 36f;
        public float MaternalMortality = 1.5f;
        public float Stillbirth = 1f;
        public float FemaleOffspring = 51f;
        public float Twins = 3f;

        public int PlayerMaxChildren = 30;
        public int LordMaxChildren = 30;
        public bool ChildJoinsMotherClan = true;

        // ── 成长 ───────────────────────────────────────────────────
        public bool EnableFastGrowth = false;
        public int GrowthDaysPerDay = 30;
        public int GrowthStopAge = 6;

        public void Clamp()
        {
            MinMarriageAgeMale = ClampInt(MinMarriageAgeMale, 12, 60);
            MinMarriageAgeFemale = ClampInt(MinMarriageAgeFemale, 12, 60);
            MinRelationForMarriage = ClampInt(MinRelationForMarriage, 0, 100);

            NpcDailyMarriageChance = ClampFloat(NpcDailyMarriageChance, 0f, 100f);
            NpcMaxAgeDifference = ClampInt(NpcMaxAgeDifference, 0, 100);

            ChanceMainHero = ClampFloat(ChanceMainHero, 0f, 100f);
            ChancePlayerClan = ClampFloat(ChancePlayerClan, 0f, 100f);
            ChanceOthers = ClampFloat(ChanceOthers, 0f, 100f);

            MinPregnancyAge = ClampInt(MinPregnancyAge, 12, 60);
            MaxPregnancyAge = ClampInt(MaxPregnancyAge, 12, 100);
            if (MaxPregnancyAge < MinPregnancyAge)
            {
                MaxPregnancyAge = MinPregnancyAge;
            }

            PregnancyDays = ClampFloat(PregnancyDays, 1f, 100f);
            MaternalMortality = ClampFloat(MaternalMortality, 0f, 100f);
            Stillbirth = ClampFloat(Stillbirth, 0f, 100f);
            FemaleOffspring = ClampFloat(FemaleOffspring, 0f, 100f);
            Twins = ClampFloat(Twins, 0f, 100f);

            PlayerMaxChildren = ClampInt(PlayerMaxChildren, 0, 300);
            LordMaxChildren = ClampInt(LordMaxChildren, 0, 300);

            ExHusbandRelationPenalty = ClampInt(ExHusbandRelationPenalty, -100, 0);

            GrowthDaysPerDay = ClampInt(GrowthDaysPerDay, 0, 300);
            GrowthStopAge = ClampInt(GrowthStopAge, 1, 18);
        }

        public string Describe()
        {
            return "sameSex=" + AllowSameGenderMarriage
                + " related=" + AllowRelatedMarriage
                + " marryAge=" + MinMarriageAgeMale + "/" + MinMarriageAgeFemale
                + " relationGate=" + MinRelationForMarriage
                + (RelationGateConfigured ? "" : "(默认,未配置)")
                + " directProposal=" + EnableDirectProposal + "(free=" + InstantMarriageFree + ")"
                + " polygamy=" + AllowMultipleSpouses
                + " marryMarried=" + AllowMarryMarriedTarget + "(" + ExHusbandRelationPenalty + ")"
                + " npcMarry=" + EnableNpcMarriage
                + " customPreg=" + EnableCustomPregnancy + "(" + ChanceMainHero + "/" + ChancePlayerClan + "/" + ChanceOthers + ")"
                + " pregAge=" + MinPregnancyAge + "-" + MaxPregnancyAge
                + " pregDays=" + PregnancyDays
                + " children=" + PlayerMaxChildren + "/" + LordMaxChildren
                + " motherClan=" + ChildJoinsMotherClan
                + " fastGrowth=" + EnableFastGrowth;
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min)
            {
                return min;
            }
            return value > max ? max : value;
        }

        private static float ClampFloat(float value, float min, float max)
        {
            if (float.IsNaN(value))
            {
                return min;
            }
            if (value < min)
            {
                return min;
            }
            return value > max ? max : value;
        }
    }
}
