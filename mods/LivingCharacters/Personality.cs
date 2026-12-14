using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;

namespace LivingCharacters
{
    /// <summary>PM 的 10 维性格向量。</summary>
    public struct PersonalityVector
    {
        public float Aggression;
        public float Defensiveness;
        public float Raiding;
        public float Diplomacy;
        public float Economy;
        public float Social;
        public float Combat;
        public float RiskTaking;
        public float Loyalty;
        public float Mercy;

        public static PersonalityVector operator +(PersonalityVector a, PersonalityVector b)
        {
            PersonalityVector r;
            r.Aggression = a.Aggression + b.Aggression;
            r.Defensiveness = a.Defensiveness + b.Defensiveness;
            r.Raiding = a.Raiding + b.Raiding;
            r.Diplomacy = a.Diplomacy + b.Diplomacy;
            r.Economy = a.Economy + b.Economy;
            r.Social = a.Social + b.Social;
            r.Combat = a.Combat + b.Combat;
            r.RiskTaking = a.RiskTaking + b.RiskTaking;
            r.Loyalty = a.Loyalty + b.Loyalty;
            r.Mercy = a.Mercy + b.Mercy;
            return r;
        }

        public static PersonalityVector Scale(PersonalityVector v, float s)
        {
            PersonalityVector r;
            r.Aggression = v.Aggression * s;
            r.Defensiveness = v.Defensiveness * s;
            r.Raiding = v.Raiding * s;
            r.Diplomacy = v.Diplomacy * s;
            r.Economy = v.Economy * s;
            r.Social = v.Social * s;
            r.Combat = v.Combat * s;
            r.RiskTaking = v.RiskTaking * s;
            r.Loyalty = v.Loyalty * s;
            r.Mercy = v.Mercy * s;
            return r;
        }

        /// <summary>只兜底 NaN/Inf/离谱值，不能夹到 [-1,1]：PM TraitVectorSystem.CalculatePersonalityVector（:380-556）不截断，叠加后单维可到 ±1.8。
        /// 真正收口在各公式的 ClampRange；提前夹到 ±1 会系统性偏温和。</summary>
        public PersonalityVector Sanitized()
        {
            PersonalityVector r = this;
            r.Aggression = Sanitize(r.Aggression);
            r.Defensiveness = Sanitize(r.Defensiveness);
            r.Raiding = Sanitize(r.Raiding);
            r.Diplomacy = Sanitize(r.Diplomacy);
            r.Economy = Sanitize(r.Economy);
            r.Social = Sanitize(r.Social);
            r.Combat = Sanitize(r.Combat);
            r.RiskTaking = Sanitize(r.RiskTaking);
            r.Loyalty = Sanitize(r.Loyalty);
            r.Mercy = Sanitize(r.Mercy);
            return r;
        }

        public string Describe()
        {
            return "agg=" + F(Aggression) + " def=" + F(Defensiveness)
                + " raid=" + F(Raiding) + " dip=" + F(Diplomacy)
                + " eco=" + F(Economy) + " soc=" + F(Social)
                + " cmb=" + F(Combat) + " risk=" + F(RiskTaking)
                + " loy=" + F(Loyalty) + " mercy=" + F(Mercy);
        }

        private const float SanitizeLimit = 4f;

        private static float Sanitize(float v)
        {
            if (float.IsNaN(v)) return 0f;
            if (v < -SanitizeLimit) return -SanitizeLimit;
            if (v > SanitizeLimit) return SanitizeLimit;
            return v;
        }

        private static string F(float v)
        {
            return v.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }

    internal static class PersonalityCalculator
    {
        // 不能缓存：AgingCampaignBehavior.OnHeroReachesTeenAge、读档 CharacterData 反序列化和 Hero.OnDeath 都会重写特质；换档必须重算。
        private static long _calls;
        private static long _ticks;

        public static void TakeStats(out long calls, out double avgMicros)
        {
            long n = _calls;
            long t = _ticks;
            _calls = 0;
            _ticks = 0;
            calls = n;
            avgMicros = n == 0 ? 0d : (t * 1000000d / Stopwatch.Frequency) / n;
        }

        private static readonly PersonalityVector ValorPositive = new PersonalityVector
        {
            Aggression = 0.30f, RiskTaking = 0.25f, Combat = 0.10f, Defensiveness = -0.10f
        };
        private static readonly PersonalityVector ValorNegative = new PersonalityVector
        {
            Defensiveness = 0.30f, RiskTaking = -0.20f, Aggression = -0.10f
        };
        private static readonly PersonalityVector MercyPositive = new PersonalityVector
        {
            Mercy = 0.30f, Social = 0.20f, Raiding = -0.30f, Economy = -0.10f
        };
        private static readonly PersonalityVector MercyNegative = new PersonalityVector
        {
            Raiding = 0.30f, Mercy = -0.30f, Combat = 0.10f, Social = -0.10f
        };
        private static readonly PersonalityVector HonorPositive = new PersonalityVector
        {
            Loyalty = 0.30f, Social = 0.20f, Diplomacy = 0.15f, Raiding = -0.15f
        };
        private static readonly PersonalityVector HonorNegative = new PersonalityVector
        {
            Diplomacy = 0.20f, Loyalty = -0.30f, Raiding = 0.15f, Economy = 0.10f
        };
        private static readonly PersonalityVector GenerosityPositive = new PersonalityVector
        {
            Social = 0.30f, Loyalty = 0.20f, Aggression = 0.10f, Economy = -0.20f
        };
        private static readonly PersonalityVector GenerosityNegative = new PersonalityVector
        {
            Economy = 0.30f, Social = -0.20f, Loyalty = -0.10f, Aggression = -0.10f
        };
        private static readonly PersonalityVector CalculatingPositive = new PersonalityVector
        {
            Defensiveness = 0.20f, Economy = 0.20f, Diplomacy = 0.20f, RiskTaking = -0.20f
        };
        private static readonly PersonalityVector CalculatingNegative = new PersonalityVector
        {
            RiskTaking = 0.25f, Aggression = 0.15f, Economy = -0.10f, Diplomacy = -0.10f
        };

        public static PersonalityVector Compute(Hero hero)
        {
            long t0 = Stopwatch.GetTimestamp();
            try
            {
                return ComputeCore(hero);
            }
            finally
            {
                _ticks += Stopwatch.GetTimestamp() - t0;
                _calls++;
            }
        }

        private static PersonalityVector ComputeCore(Hero hero)
        {
            if (hero == null)
            {
                return new PersonalityVector();
            }

            string id = SafeId(hero);
            PersonalityVector v = new PersonalityVector();
            AddTrait(ref v, hero.GetTraitLevel(DefaultTraits.Valor), ValorPositive, ValorNegative);
            AddTrait(ref v, hero.GetTraitLevel(DefaultTraits.Mercy), MercyPositive, MercyNegative);
            AddTrait(ref v, hero.GetTraitLevel(DefaultTraits.Honor), HonorPositive, HonorNegative);
            AddTrait(ref v, hero.GetTraitLevel(DefaultTraits.Generosity), GenerosityPositive, GenerosityNegative);
            AddTrait(ref v, hero.GetTraitLevel(DefaultTraits.Calculating), CalculatingPositive, CalculatingNegative);

            // 以下 17 块逐条照抄 PM 的 `TraitVectorSystem.CalculatePersonalityVector`；必须补：原版 5 特质 × 等级 × 0.5 每维最高只有 ±0.30，
            // 而 PM 的公式（clamp [0.3, 2.5]、驱动阈值 0.45）是按 ±0.8~1.0 的输入调的，少了这一层所有乘数只发挥六成、驱动硬阈值永远到不了。
            AddFlat(ref v, hero, DefaultTraits.Commander, new PersonalityVector
            {
                Combat = 0.15f, Loyalty = 0.05f, Social = 0.05f
            });
            AddFlat(ref v, hero, DefaultTraits.Siegecraft, new PersonalityVector
            {
                Aggression = 0.10f, Defensiveness = 0.10f, Combat = 0.10f
            });
            AddFlat(ref v, hero, DefaultTraits.ScoutSkills, new PersonalityVector
            {
                Combat = 0.08f, RiskTaking = 0.08f, Raiding = 0.05f
            });
            AddFlat(ref v, hero, DefaultTraits.Surgery, new PersonalityVector
            {
                Mercy = 0.10f, Economy = 0.05f, Defensiveness = 0.05f
            });
            AddFlat(ref v, hero, DefaultTraits.RogueSkills, new PersonalityVector
            {
                Raiding = 0.10f, Diplomacy = 0.05f, Economy = 0.08f, Loyalty = -0.05f
            });
            AddFlat(ref v, hero, DefaultTraits.SergeantCommandSkills, new PersonalityVector
            {
                Combat = 0.10f, Loyalty = 0.08f, Defensiveness = 0.05f
            });
            AddFlat(ref v, hero, DefaultTraits.Trader, new PersonalityVector
            {
                Economy = 0.15f, Diplomacy = 0.08f, Social = 0.05f
            });
            AddFlat(ref v, hero, DefaultTraits.PersonaCurt, new PersonalityVector
            {
                Social = -0.20f, Diplomacy = -0.10f, Loyalty = 0.05f
            });
            AddFlat(ref v, hero, DefaultTraits.PersonaEarnest, new PersonalityVector
            {
                Loyalty = 0.10f, Social = 0.10f, Diplomacy = 0.05f
            });
            AddFlat(ref v, hero, DefaultTraits.PersonaIronic, new PersonalityVector
            {
                Diplomacy = 0.05f, Social = 0.05f, Loyalty = -0.05f
            });
            AddFlat(ref v, hero, DefaultTraits.PersonaSoftspoken, new PersonalityVector
            {
                Social = 0.15f, Mercy = 0.10f, Aggression = -0.05f
            });
            AddFlat(ref v, hero, DefaultTraits.Thug, new PersonalityVector
            {
                Aggression = 0.15f, Raiding = 0.10f, Mercy = -0.05f
            });
            AddFlat(ref v, hero, DefaultTraits.Smuggler, new PersonalityVector
            {
                Economy = 0.10f, Diplomacy = 0.05f, Loyalty = -0.05f
            });
            AddFlat(ref v, hero, DefaultTraits.NavalSoldier, new PersonalityVector
            {
                Combat = 0.05f, RiskTaking = 0.05f
            });
            AddFlat(ref v, hero, DefaultTraits.Egalitarian, new PersonalityVector
            {
                Social = 0.15f, Mercy = 0.10f, Loyalty = 0.05f, Economy = -0.05f
            });
            AddFlat(ref v, hero, DefaultTraits.Oligarchic, new PersonalityVector
            {
                Economy = 0.15f, Diplomacy = 0.08f, Social = -0.05f
            });
            AddFlat(ref v, hero, DefaultTraits.Authoritarian, new PersonalityVector
            {
                Aggression = 0.10f, Loyalty = 0.10f, Social = -0.10f, Mercy = -0.05f
            });

            // PM 的 28 个 pm_* 自定义特质；一人确定性抽 2~4 个。
            PersonalityTraits.AddTo(ref v, id);

            // PM 1.0.4 的联动特质（InternalLinkedTraitCatalog）：非儿童英雄 65% 再多一条。
            if (!hero.IsChild)
            {
                LinkedTraits.AddTo(ref v, id);
            }

            float j = Jitter(PersonalityState.Material(id));
            v.Aggression += j * 0.08f;
            v.Defensiveness -= j * 0.05f;
            v.RiskTaking += j * 0.06f;
            v.Mercy -= j * 0.04f;
            v.Loyalty += j * 0.03f;
            v = v.Sanitized();

            return v;
        }

        public static List<string> GetTags(Hero hero)
        {
            List<string> tags = new List<string>();
            PersonalityVector v = Compute(hero);
            if (v.Mercy > 0.30f) tags.Add("benevolent");
            if (v.Mercy < -0.30f) tags.Add("ruthless");
            if (v.Aggression > 0.30f) tags.Add("aggressive");
            if (v.Defensiveness > 0.30f && v.RiskTaking < 0f) tags.Add("cautious");
            if (v.Aggression > 0.20f && v.Loyalty < -0.10f) tags.Add("vengeful");
            if (v.Economy < -0.20f && v.Social > 0.20f) tags.Add("generous");
            if (v.Aggression > 0.20f && v.Loyalty < -0.20f) tags.Add("ambitious");
            if (v.Loyalty > 0.30f) tags.Add("loyal");
            if (tags.Count > 2)
            {
                tags.RemoveRange(2, tags.Count - 2);
            }
            return tags;
        }

        /// <summary>PM TraitCombinationSystem 的 15 种原型；CombatBonus/DefenseBonus 与服务端共用。</summary>
        public static string GetCombined(Hero hero)
        {
            return PersonalityCombos.DescribeWithNumbers(hero);
        }

        private static void AddTrait(ref PersonalityVector v, int level,
            PersonalityVector positive, PersonalityVector negative)
        {
            if (level > 0)
            {
                v = v + PersonalityVector.Scale(positive, level * 0.5f);
            }
            else if (level < 0)
            {
                v = v + PersonalityVector.Scale(negative, -level * 0.5f);
            }
        }

        /// <summary>技能/性格倾向特质：只判「有没有」（等级 &gt; 0 加一次），不加权。照抄 PM 的 `if (hero.GetTraitLevel(DefaultTraits.X) &gt; 0) traitVector += {...}`。</summary>
        private static void AddFlat(ref PersonalityVector v, Hero hero,
            TraitObject trait, PersonalityVector delta)
        {
            if (hero == null || trait == null)
            {
                return;
            }
            try
            {
                if (hero.GetTraitLevel(trait) > 0)
                {
                    v = v + delta;
                }
            }
            catch
            {
                // 某个特质在这个版本不存在时跳过，不影响其它来源
            }
        }

        private static string SafeId(Hero hero)
        {
            try
            {
                return hero.StringId ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static float Jitter(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return 0f;
            }
            uint hash = 2166136261u;
            for (int i = 0; i < id.Length; i++)
            {
                hash ^= id[i];
                hash *= 16777619u;
            }
            return (hash % 2001u) / 1000f - 1f;
        }
    }
}
