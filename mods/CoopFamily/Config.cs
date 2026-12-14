using System;
using CoopBridge;

namespace CoopFamily
{
    internal sealed class Config
    {
        public static Config Current = new Config();

        public bool AllowSameGenderMarriage = false;
        public bool AllowRelatedMarriage = false;
        public int MinMarriageAgeMale = 18;
        public int MinMarriageAgeFemale = 18;

        public int MinRelationForMarriage = 50;

        /// <summary>familyRules 不同步且队友可能缺整段；未显式配置 minRelationForMarriage 时不得套用内置 50。</summary>
        public bool RelationGateConfigured;

        public bool ShouldApplyRelationGate
        {
            get { return RelationGateConfigured && MinRelationForMarriage > 0; }
        }

        /// <summary>客户端没有自己的 familyRules 时的宽松显示默认值：只影响界面是否显示，能不能结婚由服务端判定。</summary>
        public static Config CreatePermissiveClientDefaults()
        {
            Config c = new Config();
            c.AllowSameGenderMarriage = true;
            c.AllowRelatedMarriage = true;
            c.MinRelationForMarriage = 0;
            c.RelationGateConfigured = false;
            c.ApplyRelationGateToNpc = false;
            c.EnableDirectProposal = true;
            c.InstantMarriageFree = false;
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
            c.PerHeroChildLimit = 3;
            c.ChildJoinsMotherClan = true;
            return c;
        }

        /// <summary>兼容旧配置键；不参与判定。</summary>
        public bool ApplyRelationGateToNpc = false;

        public bool EnableDirectProposal = true;

        /// <summary>快捷求婚时把聘礼价格归零（否则 AI 会因为 -renown 直接拒绝）。</summary>
        public bool InstantMarriageFree = false;

        public bool SpouseAlwaysJoinPlayerClan = true;

        public bool AllowMultipleSpouses = false;
        public bool OnlyPlayerPolygamy = true;
        public bool AllowMarryMarriedTarget = false;

        public int ExHusbandRelationPenalty = -40;

        public bool EnableNpcMarriage = false;
        public float NpcDailyMarriageChance = 0.2f;
        public bool EnableNpcAgeDifferenceLimit = false;
        public int NpcMaxAgeDifference = 20;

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

        /// <summary>单人子女上限：父母任一方已有这么多孩子就不再怀；0 = 关闭，只按家族上限算。</summary>
        public int PerHeroChildLimit = 3;

        public bool ChildJoinsMotherClan = true;

        public bool EnableFastGrowth = false;
        public int GrowthDaysPerDay = 30;
        public int GrowthStopAge = 6;

        public static Config Load(out bool loaded)
        {
            Config c = new Config();
            CfgSection section = null;
            try
            {
                section = Cfg.Load("familyRules");
            }
            catch (Exception e)
            {
                Log.Error("[config] 读取 familyRules 段失败，使用内置默认值", e);
            }

            loaded = section != null && section.Count > 0;
            if (!loaded)
            {
                c.Clamp();
                return c;
            }

            c.AllowSameGenderMarriage = section.GetBool("allowSameGenderMarriage", c.AllowSameGenderMarriage);
            c.AllowRelatedMarriage = section.GetBool("allowRelatedMarriage", c.AllowRelatedMarriage);
            c.MinMarriageAgeMale = section.GetInt("minMarriageAgeMale", c.MinMarriageAgeMale, 12, 60);
            c.MinMarriageAgeFemale = section.GetInt("minMarriageAgeFemale", c.MinMarriageAgeFemale, 12, 60);
            c.MinRelationForMarriage = section.GetInt("minRelationForMarriage", c.MinRelationForMarriage, 0, 100);
            c.RelationGateConfigured = section.Has("minRelationForMarriage");
            c.ApplyRelationGateToNpc = section.GetBool("applyRelationGateToNpc", c.ApplyRelationGateToNpc);
            c.EnableDirectProposal = section.GetBool("enableDirectProposal", c.EnableDirectProposal);
            c.InstantMarriageFree = section.GetBool("instantMarriageFree", c.InstantMarriageFree);
            c.SpouseAlwaysJoinPlayerClan = section.GetBool("spouseAlwaysJoinPlayerClan", c.SpouseAlwaysJoinPlayerClan);
            c.AllowMultipleSpouses = section.GetBool("allowMultipleSpouses", c.AllowMultipleSpouses);
            c.OnlyPlayerPolygamy = section.GetBool("onlyPlayerPolygamy", c.OnlyPlayerPolygamy);
            c.AllowMarryMarriedTarget = section.GetBool("allowMarryMarriedTarget", c.AllowMarryMarriedTarget);
            c.ExHusbandRelationPenalty = section.GetInt("exHusbandRelationPenalty", c.ExHusbandRelationPenalty, -100, 0);
            c.EnableNpcMarriage = section.GetBool("enableNpcMarriage", c.EnableNpcMarriage);
            c.NpcDailyMarriageChance = section.GetFloat("npcDailyMarriageChance", c.NpcDailyMarriageChance, 0f, 100f);
            c.EnableNpcAgeDifferenceLimit = section.GetBool("enableNpcAgeDifferenceLimit", c.EnableNpcAgeDifferenceLimit);
            c.NpcMaxAgeDifference = section.GetInt("npcMaxAgeDifference", c.NpcMaxAgeDifference, 0, 100);

            c.EnableCustomPregnancy = section.GetBool("enableCustomPregnancy", c.EnableCustomPregnancy);
            c.ChanceMainHero = section.GetFloat("chanceMainHero", c.ChanceMainHero, 0f, 100f);
            c.ChancePlayerClan = section.GetFloat("chancePlayerClan", c.ChancePlayerClan, 0f, 100f);
            c.ChanceOthers = section.GetFloat("chanceOthers", c.ChanceOthers, 0f, 100f);
            c.MinPregnancyAge = section.GetInt("minPregnancyAge", c.MinPregnancyAge, 12, 60);
            c.MaxPregnancyAge = section.GetInt("maxPregnancyAge", c.MaxPregnancyAge, 12, 100);
            c.PregnancyDays = section.GetFloat("pregnancyDays", c.PregnancyDays, 1f, 100f);
            c.MaternalMortality = section.GetFloat("maternalMortality", c.MaternalMortality, 0f, 100f);
            c.Stillbirth = section.GetFloat("stillbirth", c.Stillbirth, 0f, 100f);
            c.FemaleOffspring = section.GetFloat("femaleOffspring", c.FemaleOffspring, 0f, 100f);
            c.Twins = section.GetFloat("twins", c.Twins, 0f, 100f);
            c.PlayerMaxChildren = section.GetInt("playerMaxChildren", c.PlayerMaxChildren, 0, 300);
            c.LordMaxChildren = section.GetInt("lordMaxChildren", c.LordMaxChildren, 0, 300);
            c.PerHeroChildLimit = section.GetInt("perHeroChildLimit", c.PerHeroChildLimit, 0, 300);
            c.ChildJoinsMotherClan = section.GetBool("childJoinsMotherClan", c.ChildJoinsMotherClan);

            c.EnableFastGrowth = section.GetBool("enableFastGrowth", c.EnableFastGrowth);
            c.GrowthDaysPerDay = section.GetInt("growthDaysPerDay", c.GrowthDaysPerDay, 0, 300);
            c.GrowthStopAge = section.GetInt("growthStopAge", c.GrowthStopAge, 1, 18);

            c.Clamp();
            return c;
        }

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
            PerHeroChildLimit = ClampInt(PerHeroChildLimit, 0, 300);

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
                + " perHeroChildren=" + PerHeroChildLimit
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