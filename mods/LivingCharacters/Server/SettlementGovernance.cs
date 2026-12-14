using System;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;

namespace LivingCharacters
{
    /// <summary>照抄 PM SettlementGovernanceBehavior：每 21 天（PM 的一个月）按族长十维性格给每块封地选一项施政，最高分 ≥0.48 才执行。
    /// 只在服务端跑；上次结算月份只存本会话 static（PM 写 SyncData，我们不写存档），重启后第一次 tick 只记录月份。
    /// PM 的 DecisionCandidate 因子列表是同一套评分的第二份副本（只喂菜单与记录），这里不建，Score() 是唯一一份评分。
    /// PM 的事件记录与客户端播报未移植：LC 的 ActionBroadcast 只认客户端认识的 drive_*/tp_* 种类，放进去会被静默丢弃，这里只写日志。</summary>
    internal static class SettlementGovernance
    {
        // PM 值：周期、执行门槛、性格混合比例、四类数值上限、六项施政的金币与增量。
        private const float DaysPerMonth = 21f;
        private const float MinScore = 0.48f;
        private const float DimMin = -1f;
        private const float DimMax = 1f;
        private const float OwnerShare = 0.8f;
        private const float GovernorShare = 0.2f;
        private const float HearthCap = 1000f;
        private const float MilitiaCap = 1000f;
        private const float ProsperityCap = 10000f;
        private const float LoyaltyCap = 100f;
        private const float SecurityCap = 100f;
        private const int ReliefGold = 120;
        private const int MarketGold = 150;
        private const int MilitiaGold = 100;
        private const int MediationGold = 80;
        private const int LevyGold = 120;
        private const int ReserveRich = 80;
        private const int ReservePoor = 40;
        private const float ReliefHearth = 8f;
        private const float ReliefLoyalty = 1f;
        private const float MarketProsperity = 12f;
        private const float MarketLoyalty = 0.5f;
        private const float MilitiaGain = 12f;
        private const float LevyHearth = 6f;
        private const float LevyLoyalty = 0.5f;
        private const float MediationSecurity = 2f;
        private const float MediationLoyalty = 1f;

        private enum Kind
        {
            Relief,
            Market,
            Militia,
            Reserve,
            Levy,
            Mediation
        }

        /// <summary>PM 的月度索引，初值 -1：首次 tick 只记录，不结算。</summary>
        private static int _lastMonth = -1;

        public static void Clear()
        {
            _lastMonth = -1;
        }

        /// <summary>PM 挂在 CampaignEvents.DailyTickEvent 上的月度时钟；21 天为一月，索引变大才结算。</summary>
        public static void OnDailyTick()
        {
            if (!Env.IsServer)
            {
                return;
            }

            try
            {
                if (!Config.Current.Enable || !Config.Current.AiEnable || !Config.Current.AiGovernance)
                {
                    return;
                }

                int month = (int)(CampaignTime.Now.ToDays / DaysPerMonth);
                if (_lastMonth < 0)
                {
                    _lastMonth = month;
                    return;
                }

                // 读档/换档会让天数倒退：只重新记录月份，别让旧索引挡住后面的月度结算。
                if (month < _lastMonth)
                {
                    _lastMonth = month;
                    return;
                }

                if (month <= _lastMonth)
                {
                    return;
                }

                _lastMonth = month;

                int acted = 0;
                int idle = 0;
                foreach (Settlement settlement in Settlement.All)
                {
                    int result;
                    try
                    {
                        result = Settle(settlement, month);
                    }
                    catch (Exception e)
                    {
                        Log.Warn("[gov] 城=" + Place(settlement) + " 月=" + month + " 结算失败：" + e.Message);
                        continue;
                    }

                    if (result > 0)
                    {
                        acted++;
                    }
                    else if (result == 0)
                    {
                        idle++;
                    }
                }

                Log.Info("[gov] 月=" + month + " 结算完成 有施政=" + acted + " 无行动=" + idle);
            }
            catch (Exception e)
            {
                Log.Error("[gov] 月度结算失败", e);
            }
        }

        /// <summary>1=执行了施政，0=参与但本月无行动，-1=不参与（无族长/族长非领主/族长已死）。</summary>
        private static int Settle(Settlement settlement, int month)
        {
            if (settlement == null || settlement.Town == null)
            {
                return -1;
            }

            Clan clan = settlement.OwnerClan;
            if (clan == null || PlayerProbe.Of(clan) != PlayerKind.NotPlayer)
            {
                return -1;
            }
            Hero owner = clan.Leader;
            if (owner == null || !owner.IsLord || !owner.IsAlive)
            {
                return -1;
            }

            Snapshot s = Take(settlement, owner);
            bool anyEligible = false;
            float top = float.MinValue;
            Kind best = Kind.Relief;
            float bestScore = float.MinValue;
            for (int i = 0; i < 6; i++)
            {
                Kind kind = (Kind)i;
                if (!Eligible(kind, s))
                {
                    continue;
                }

                anyEligible = true;
                float score = Score(kind, s);
                if (score > top)
                {
                    top = score;
                }

                if (score < MinScore)
                {
                    continue;
                }

                // PM 用 OrderByDescending 稳定排序取第一个：并列时按 Relief→…→Mediation 的登记顺序取前者。
                if (score > bestScore)
                {
                    best = kind;
                    bestScore = score;
                }
            }

            if (bestScore < MinScore)
            {
                // PM 的两种「本月无行动」缘由：没有满足条件的方案 / 最高评分未达到门槛。
                string reason = anyEligible
                    ? "最高评分 " + Ratio(top) + " 未达到门槛"
                    : "没有满足条件的方案";
                Log.Info("[gov] 城=" + Place(settlement) + " 领主=" + Person(owner) + " 月=" + month
                    + " 施政=无 本月无行动（" + reason + "）");
                return 0;
            }

            string effect = Execute(best, s);
            Log.Info("[gov] 城=" + Place(settlement) + " 领主=" + Person(owner)
                + " 总督=" + (s.Governor == null ? "无" : Person(s.Governor)) + " 月=" + month
                + " 施政=" + Label(best) + " 分=" + Ratio(bestScore) + " 效果=" + effect);
            return 1;
        }

        private struct Snapshot
        {
            public Hero Owner;
            public Hero Governor;
            public Town Town;
            public Settlement Settlement;
            public Village Village;
            public PersonalityVector P;
            public float Prosperity;
            public float Militia;
            public int Gold;
        }

        private static Snapshot Take(Settlement settlement, Hero owner)
        {
            Town town = settlement.Town;
            Hero governor = town.Governor;
            if (governor != null && (governor == owner || !governor.IsAlive))
            {
                governor = null;
            }

            Snapshot s = new Snapshot();
            s.Owner = owner;
            s.Governor = governor;
            s.Town = town;
            s.Settlement = settlement;
            s.Village = Poorest(town);
            s.P = Mix(PersonalityCalculator.Compute(owner), governor);
            s.Prosperity = town.Prosperity;
            s.Militia = settlement.Militia;
            // PM 的 num11：评分用夹到 ≥0 的金币，报名条件仍用原值。
            s.Gold = Math.Max(0, owner.Gold);
            return s;
        }

        /// <summary>PM：Villages 里按 Hearth 升序取第一个；没有直属村庄时为 null。</summary>
        private static Village Poorest(Town town)
        {
            Village poorest = null;
            foreach (Village v in town.Villages)
            {
                if (v != null && (poorest == null || v.Hearth < poorest.Hearth))
                {
                    poorest = v;
                }
            }

            return poorest;
        }

        /// <summary>PM：族长每维先夹到 ±1；总督在世且不是族长时每维 clamp(0.8*族长 + 0.2*clamp(总督))。</summary>
        private static PersonalityVector Mix(PersonalityVector own, Hero governor)
        {
            PersonalityVector p = new PersonalityVector();
            p.Aggression = Clamp(own.Aggression);
            p.Defensiveness = Clamp(own.Defensiveness);
            p.Raiding = Clamp(own.Raiding);
            p.Diplomacy = Clamp(own.Diplomacy);
            p.Economy = Clamp(own.Economy);
            p.Social = Clamp(own.Social);
            p.Combat = Clamp(own.Combat);
            p.RiskTaking = Clamp(own.RiskTaking);
            p.Loyalty = Clamp(own.Loyalty);
            p.Mercy = Clamp(own.Mercy);
            if (governor == null)
            {
                return p;
            }

            PersonalityVector g = PersonalityCalculator.Compute(governor);
            p.Aggression = Blend(p.Aggression, g.Aggression);
            p.Defensiveness = Blend(p.Defensiveness, g.Defensiveness);
            p.Raiding = Blend(p.Raiding, g.Raiding);
            p.Diplomacy = Blend(p.Diplomacy, g.Diplomacy);
            p.Economy = Blend(p.Economy, g.Economy);
            p.Social = Blend(p.Social, g.Social);
            p.Combat = Blend(p.Combat, g.Combat);
            p.RiskTaking = Blend(p.RiskTaking, g.RiskTaking);
            p.Loyalty = Blend(p.Loyalty, g.Loyalty);
            p.Mercy = Blend(p.Mercy, g.Mercy);
            return p;
        }

        private static float Clamp(float v)
        {
            return Math.Max(DimMin, Math.Min(DimMax, v));
        }

        private static float Blend(float owner, float governor)
        {
            return Clamp(owner * OwnerShare + Clamp(governor) * GovernorShare);
        }

        private static bool Eligible(Kind kind, Snapshot s)
        {
            switch (kind)
            {
                case Kind.Relief:
                    return s.Village != null && s.Village.Hearth < 500f && s.Owner.Gold >= ReliefGold;
                case Kind.Market:
                    return s.Prosperity < 9000f && s.Owner.Gold >= MarketGold;
                case Kind.Militia:
                    return s.Militia < 500f && s.Owner.Gold >= MilitiaGold;
                case Kind.Reserve:
                    return true;
                case Kind.Levy:
                    return s.Village != null && s.Village.Hearth > 80f;
                default:
                    return s.Owner.Gold >= MediationGold
                        && (s.Town.Security < 90f || s.Town.Loyalty < 90f);
            }
        }

        /// <summary>PM 的方案评分（各项相加）。</summary>
        private static float Score(Kind kind, Snapshot s)
        {
            PersonalityVector p = s.P;
            switch (kind)
            {
                case Kind.Relief:
                    // PM 值：0.12 + 0.38*仁慈 + 0.20*社交 + 0.16*忠诚 - 0.16*掠夺 +（村庄繁荣&lt;350 ? 0.28 : 0）
                    return 0.12f + 0.38f * p.Mercy + 0.2f * p.Social + 0.16f * p.Loyalty - 0.16f * p.Raiding
                        + (s.Village != null && s.Village.Hearth < 350f ? 0.28f : 0f);
                case Kind.Market:
                    // PM 值：0.15 + 0.32*经济 + 0.20*外交 + 0.12*社交 + 0.12*忠诚 - 0.12*进取 +（繁荣&lt;5000 ? 0.22 : 0）
                    return 0.15f + 0.32f * p.Economy + 0.2f * p.Diplomacy + 0.12f * p.Social
                        + 0.12f * p.Loyalty - 0.12f * p.Aggression
                        + (s.Prosperity < 5000f ? 0.22f : 0f);
                case Kind.Militia:
                    // PM 值：0.12 + 0.28*战斗 + 0.20*守成 + 0.16*忠诚 + 0.16*冒险 + 0.12*进取 - 0.12*仁慈 +（民兵&lt;180 ? 0.24 : 0）
                    return 0.12f + 0.28f * p.Combat + 0.2f * p.Defensiveness + 0.16f * p.Loyalty
                        + 0.16f * p.RiskTaking + 0.12f * p.Aggression - 0.12f * p.Mercy
                        + (s.Militia < 180f ? 0.24f : 0f);
                case Kind.Reserve:
                    // PM 值：0.16 + 0.34*守成 + 0.28*经济 - 0.16*冒险 - 0.10*进取 +（金币&lt;500 ? 0.18 : 0）
                    return 0.16f + 0.34f * p.Defensiveness + 0.28f * p.Economy - 0.16f * p.RiskTaking
                        - 0.1f * p.Aggression + (s.Gold < 500 ? 0.18f : 0f);
                case Kind.Levy:
                    // PM 值：0.08 + 0.34*掠夺 + 0.22*进取 + 0.16*经济 - 0.18*仁慈 - 0.12*忠诚
                    return 0.08f + 0.34f * p.Raiding + 0.22f * p.Aggression + 0.16f * p.Economy
                        - 0.18f * p.Mercy - 0.12f * p.Loyalty;
                default:
                    // PM 值：0.12 + 0.34*外交 + 0.18*社交 + 0.18*仁慈 + 0.16*忠诚 - 0.12*进取
                    return 0.12f + 0.34f * p.Diplomacy + 0.18f * p.Social + 0.18f * p.Mercy
                        + 0.16f * p.Loyalty - 0.12f * p.Aggression;
            }
        }

        /// <summary>走原版 GiveGoldAction 改金币，保证 Coop 服务端补丁把变更同步到客户端。</summary>
        private static void ApplyGold(Hero owner, int delta)
        {
            if (owner == null || delta == 0)
            {
                return;
            }
            if (delta > 0)
            {
                GiveGoldAction.ApplyBetweenCharacters(null, owner, delta, true);
            }
            else
            {
                GiveGoldAction.ApplyBetweenCharacters(owner, null, -delta, true);
            }
        }

        /// <summary>执行 PM 的 Execute，返回效果串（旧值→新值，口径与 PM 的报告一致）。</summary>
        private static string Execute(Kind kind, Snapshot s)
        {
            Hero owner = s.Owner;
            switch (kind)
            {
                case Kind.Relief:
                {
                    int gold = owner.Gold;
                    float hearth = s.Village.Hearth;
                    float loyalty = s.Town.Loyalty;
                    ApplyGold(owner, -ReliefGold);
                    s.Village.Hearth = Math.Min(HearthCap, hearth + ReliefHearth);
                    s.Town.Loyalty = Math.Min(LoyaltyCap, loyalty + ReliefLoyalty);
                    return "金币" + gold + "→" + owner.Gold + " " + Place(s.Village) + "繁荣"
                        + Whole(hearth) + "→" + Whole(s.Village.Hearth) + " 忠诚"
                        + Num(loyalty) + "→" + Num(s.Town.Loyalty);
                }

                case Kind.Market:
                {
                    int gold = owner.Gold;
                    float prosperity = s.Town.Prosperity;
                    float loyalty = s.Town.Loyalty;
                    ApplyGold(owner, -MarketGold);
                    s.Town.Prosperity = Math.Min(ProsperityCap, prosperity + MarketProsperity);
                    s.Town.Loyalty = Math.Min(LoyaltyCap, loyalty + MarketLoyalty);
                    return "金币" + gold + "→" + owner.Gold + " 繁荣" + Whole(prosperity) + "→"
                        + Whole(s.Town.Prosperity) + " 忠诚" + Num(loyalty) + "→" + Num(s.Town.Loyalty);
                }

                case Kind.Militia:
                {
                    int gold = owner.Gold;
                    float militia = s.Settlement.Militia;
                    ApplyGold(owner, -MilitiaGold);
                    // Settlement.Militia 的 setter 不只是改数字：差额超过 1 会把 ready militia 搬进民兵部队（没有就新建一支）。
                    s.Settlement.Militia = Math.Min(MilitiaCap, militia + MilitiaGain);
                    return "金币" + gold + "→" + owner.Gold + " 民兵" + Whole(militia) + "→"
                        + Whole(s.Settlement.Militia);
                }

                case Kind.Reserve:
                {
                    int gold = owner.Gold;
                    int gain = s.Prosperity >= 4000f ? ReserveRich : ReservePoor;
                    ApplyGold(owner, gain);
                    return "金币" + gold + "→" + owner.Gold + "（封地月度结余+" + gain + "，未动繁荣与民兵）";
                }

                case Kind.Levy:
                {
                    int gold = owner.Gold;
                    float hearth = s.Village.Hearth;
                    float loyalty = s.Town.Loyalty;
                    ApplyGold(owner, LevyGold);
                    s.Village.Hearth = Math.Max(0f, hearth - LevyHearth);
                    s.Town.Loyalty = Math.Max(0f, loyalty - LevyLoyalty);
                    return "金币" + gold + "→" + owner.Gold + " " + Place(s.Village) + "繁荣"
                        + Whole(hearth) + "→" + Whole(s.Village.Hearth) + " 忠诚"
                        + Num(loyalty) + "→" + Num(s.Town.Loyalty);
                }

                default:
                {
                    int gold = owner.Gold;
                    float security = s.Town.Security;
                    float loyalty = s.Town.Loyalty;
                    ApplyGold(owner, -MediationGold);
                    s.Town.Security = Math.Min(SecurityCap, security + MediationSecurity);
                    s.Town.Loyalty = Math.Min(LoyaltyCap, loyalty + MediationLoyalty);
                    return "金币" + gold + "→" + owner.Gold + " 治安" + Num(security) + "→"
                        + Num(s.Town.Security) + " 忠诚" + Num(loyalty) + "→" + Num(s.Town.Loyalty);
                }
            }
        }

        private static string Label(Kind kind)
        {
            switch (kind)
            {
                case Kind.Relief:
                    return "抚恤受损村庄";
                case Kind.Market:
                    return "扶持市集";
                case Kind.Militia:
                    return "整备民兵";
                case Kind.Reserve:
                    return "积蓄公用金";
                case Kind.Levy:
                    return "加征封地税粮";
                default:
                    return "安抚城中人心";
            }
        }

        private static string Person(Hero hero)
        {
            if (hero == null)
            {
                return "?";
            }

            return hero.Name == null ? hero.StringId : hero.Name.ToString();
        }

        private static string Place(Settlement settlement)
        {
            if (settlement == null)
            {
                return "?";
            }

            return settlement.Name == null ? settlement.StringId : settlement.Name.ToString();
        }

        private static string Place(Village village)
        {
            if (village == null)
            {
                return "?";
            }

            return village.Name == null ? village.StringId : village.Name.ToString();
        }

        /// <summary>0.0 精度，与 PM 报告里的繁荣/忠诚/治安一致。</summary>
        private static string Num(float v)
        {
            return v.ToString("0.0", CultureInfo.InvariantCulture);
        }

        /// <summary>整数精度，与 PM 报告里的金币/繁荣值/民兵一致。</summary>
        private static string Whole(float v)
        {
            return v.ToString("0", CultureInfo.InvariantCulture);
        }

        /// <summary>0.00 精度，只用于评分与门槛。</summary>
        private static string Ratio(float v)
        {
            return v.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }
}
