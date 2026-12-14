using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace LivingCharacters
{
    /// <summary>PM 1.0.4 的票权层（`WarPeaceDecisionInfluence`）：宣战/议和/王国政策不再缩放整票，
    /// 而是给 `DetermineSupport` 的结果加固定点数（±18 上限）。数值照抄 PM，取值（城镇治安、好感）留给调用方。</summary>
    internal static class VoteInfluence
    {
        /// <summary>PM 的 ±18：一票最多挪 18 点，原版票量级是几到几十。</summary>
        public const float Cap = 18f;

        /// <summary>主战立场：攻击/冒险/战意加分，防守/经济/仁慈减分；厌战与对敌好感都压向主和。</summary>
        public static float War(PersonalityVector v, float instability, float affinity)
        {
            float bias = v.Aggression * 0.20f - v.Defensiveness * 0.07f + v.Raiding * 0.08f
                + v.Diplomacy * 0.05f - v.Economy * 0.08f + v.Social * 0.03f
                + v.Combat * 0.13f + v.RiskTaking * 0.13f + v.Loyalty * 0.07f - v.Mercy * 0.12f;
            return Clamp(bias * 18f - instability * 3.5f - affinity * 3f);
        }

        /// <summary>主和立场：防守取向推和平，好战取向反之；厌战度与对敌好感的贡献是主战的 22 倍权重。</summary>
        public static float Peace(PersonalityVector v, float instability, float affinity)
        {
            float bias = v.Defensiveness * 0.07f - v.Raiding * 0.08f - v.Social * 0.03f
                - v.Combat * 0.13f - v.RiskTaking * 0.13f - v.Loyalty * 0.07f;
            float pull = instability * 0.16f + affinity * 0.14f;
            return Clamp(bias * 18f + pull * 22f);
        }

        /// <summary>票权拆解用的十项名字，顺序与 `WarTerms` / `PeaceTerms` 一致。</summary>
        public static readonly string[] TraitLabels =
        {
            "攻击", "防御", "劫掠", "外交", "经济", "社交", "战斗", "冒险", "忠诚", "仁慈",
        };

        /// <summary>宣战票里十项性格各自的贡献（未封顶、未乘权重），系数与 `War` 同一份；界面拆解用。</summary>
        public static float WarTraits(PersonalityVector v, float[] terms)
        {
            terms[0] = v.Aggression * 0.20f * 18f;
            terms[1] = -v.Defensiveness * 0.07f * 18f;
            terms[2] = v.Raiding * 0.08f * 18f;
            terms[3] = v.Diplomacy * 0.05f * 18f;
            terms[4] = -v.Economy * 0.08f * 18f;
            terms[5] = v.Social * 0.03f * 18f;
            terms[6] = v.Combat * 0.13f * 18f;
            terms[7] = v.RiskTaking * 0.13f * 18f;
            terms[8] = v.Loyalty * 0.07f * 18f;
            terms[9] = -v.Mercy * 0.12f * 18f;
            return Sum(terms);
        }

        /// <summary>议和票里的十项贡献，同上。</summary>
        public static float PeaceTraits(PersonalityVector v, float[] terms)
        {
            terms[0] = 0f;
            terms[1] = v.Defensiveness * 0.07f * 18f;
            terms[2] = -v.Raiding * 0.08f * 18f;
            terms[3] = 0f;
            terms[4] = 0f;
            terms[5] = -v.Social * 0.03f * 18f;
            terms[6] = -v.Combat * 0.13f * 18f;
            terms[7] = -v.RiskTaking * 0.13f * 18f;
            terms[8] = -v.Loyalty * 0.07f * 18f;
            terms[9] = 0f;
            return Sum(terms);
        }

        /// <summary>宣战票里的非性格项：封地治安/忠诚风险与对敌首领好感。</summary>
        public static float WarContext(float instability, float affinity)
        {
            return -instability * 3.5f - affinity * 3f;
        }

        /// <summary>议和票里的非性格项。</summary>
        public static float PeaceContext(float instability, float affinity)
        {
            return (instability * 0.16f + affinity * 0.14f) * 22f;
        }

        private static float Sum(float[] terms)
        {
            float sum = 0f;
            for (int i = 0; i < terms.Length; i++)
            {
                sum += terms[i];
            }
            return sum;
        }

        /// <summary>政策立场：平等/寡头/威权三派权重乘各自的性格取向，按权重绝对值之和归一。
        /// `inverted` 的议案（主张废除某政策）要反号。</summary>
        public static float Policy(PersonalityVector v, float egalitarian, float oligarchic, float authoritarian,
            bool enforced, bool inverted)
        {
            float egalitarianScore = v.Social * 0.55f + v.Mercy * 0.30f + v.Diplomacy * 0.15f;
            float oligarchicScore = v.Economy * 0.45f + v.Defensiveness * 0.35f - v.Social * 0.20f;
            float authoritarianScore = v.Aggression * 0.35f + v.Loyalty * 0.30f + v.Combat * 0.20f - v.Mercy * 0.15f;

            float sum = egalitarian * egalitarianScore
                + oligarchic * oligarchicScore
                + authoritarian * authoritarianScore;
            float norm = Math.Max(1f, Math.Abs(egalitarian) + Math.Abs(oligarchic) + Math.Abs(authoritarian));
            float sign = enforced != inverted ? 1f : -1f;
            return Clamp(sum / norm * sign * 18f);
        }

        /// <summary>单城的厌战度：治安占 55%、忠诚占 45%，都按 (100 - 值) / 100 折算。</summary>
        public static float TownStress(float security, float loyalty)
        {
            return (100f - ToHundred(security)) / 100f * 0.55f + (100f - ToHundred(loyalty)) / 100f * 0.45f;
        }

        /// <summary>投票者的城镇平均厌战度，收口到 [0, 1]。</summary>
        public static float Instability(float stressSum, int towns)
        {
            if (towns <= 0)
            {
                return 0f;
            }
            float average = stressSum / towns;
            if (average < 0f)
            {
                return 0f;
            }
            return average > 1f ? 1f : average;
        }

        /// <summary>投票者自家城镇的平均治安/忠诚风险（PM 的厌战代理）；客户端估算同一份，别另写一套。</summary>
        public static float InstabilityOf(Clan clan)
        {
            if (clan == null)
            {
                return 0f;
            }
            float sum = 0f;
            int towns = 0;
            foreach (Settlement settlement in Settlement.All)
            {
                Town town = settlement.Town;
                if (town == null || settlement.OwnerClan != clan)
                {
                    continue;
                }
                sum += TownStress(town.Security, town.Loyalty);
                towns++;
            }
            return Instability(sum, towns);
        }

        /// <summary>对敌方领袖的个人好感（记忆库镜像）；取不到就按 0，不推测。</summary>
        public static float AffinityOf(Hero actor, IFaction faction)
        {
            Hero leader = faction == null ? null : faction.Leader;
            if (leader == null || leader == actor)
            {
                return 0f;
            }
            return MemoryStore.Instance.GetImpression(actor, leader).Affinity;
        }

        private static float ToHundred(float value)
        {
            if (float.IsNaN(value))
            {
                return 100f;
            }
            if (value < 0f)
            {
                return 0f;
            }
            return value > 100f ? 100f : value;
        }

        private static float Clamp(float value)
        {
            if (float.IsNaN(value))
            {
                return 0f;
            }
            if (value < -Cap)
            {
                return -Cap;
            }
            return value > Cap ? Cap : value;
        }
    }
}
