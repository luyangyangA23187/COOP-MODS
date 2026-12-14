using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;

namespace LivingCharacters
{
    /// <summary>照抄 PM WarExhaustionBehavior：厌战按「受影响国→对手」累积 0~100，影响宣战 ×(1-厌战/100×0.5) 与议和 ×(1+厌战/100×0.8)。
    /// 仅在服务端累积并挂 LC_WarExhaustion 存档键；客户端无法复算，不做同步。</summary>
    internal static class WarExhaustion
    {
        /// <summary>PM 的 IsCritical 阈值：两国平均厌战 ≥ 70 就算"打不下去了"。</summary>
        public const float CriticalThreshold = 70f;

        private const float Max = 100f;

        private static readonly Dictionary<string, float> _exhaustion =
            new Dictionary<string, float>(StringComparer.Ordinal);

        public static int Count
        {
            get { return _exhaustion.Count; }
        }

        /// <summary>「受影响的一方 → 对手」这一桶的厌战值（PM GetExhaustionForKingdom）。</summary>
        public static float Get(Kingdom affected, Kingdom opponent)
        {
            if (affected == null || opponent == null)
            {
                return 0f;
            }
            float value;
            return _exhaustion.TryGetValue(Key(affected, opponent), out value) ? value : 0f;
        }

        /// <summary>两国的平均厌战（PM GetExhaustion）。</summary>
        public static float GetAverage(Kingdom a, Kingdom b)
        {
            if (a == null || b == null)
            {
                return 0f;
            }
            return (Get(a, b) + Get(b, a)) * 0.5f;
        }

        /// <summary>PM IsCritical。</summary>
        public static bool IsCritical(Kingdom a, Kingdom b)
        {
            return GetAverage(a, b) >= CriticalThreshold;
        }


        private static string Key(Kingdom affected, Kingdom opponent)
        {
            string a = affected == null ? "null" : (affected.StringId ?? "null");
            string b = opponent == null ? "null" : (opponent.StringId ?? "null");
            return a + "|" + b;
        }

        /// <summary>只给一方加（PM AddSideExhaustion；amount 里已经乘过系数）。</summary>
        private static void AddSide(Kingdom affected, Kingdom opponent, float amount)
        {
            if (affected == null || opponent == null || affected == opponent || amount <= 0f)
            {
                return;
            }
            // ai_war_exhaustion=false 必须同时停事件、累积和 Export；否则重开开关会让旧值复活，违反配置契约。
            if (!Config.Current.Enable || !Config.Current.AiEnable || !Config.Current.AiWarExhaustion)
            {
                return;
            }
            float scale = Config.Current.AiWarExhaustionScale;
            if (scale <= 0f)
            {
                return;
            }
            string key = Key(affected, opponent);
            float value;
            _exhaustion.TryGetValue(key, out value);
            value += amount * scale;
            if (value < 0f)
            {
                value = 0f;
            }
            else if (value > Max)
            {
                value = Max;
            }
            _exhaustion[key] = value;
        }

        /// <summary>给双方都加，各自乘自己的统治者系数（PM AddExhaustion）。</summary>
        private static void AddBoth(Kingdom a, Kingdom b, float amount)
        {
            if (a == null || b == null || a == b || amount <= 0f)
            {
                return;
            }
            AddSide(a, b, amount * RulerFactor(a));
            AddSide(b, a, amount * RulerFactor(b));
        }

        /// <summary>统治者性格系数：PM `RulerFactor`，clamp [0.5, 1.6]。爱打的积累慢，仁慈的积累快。</summary>
        private static float RulerFactor(Kingdom kingdom)
        {
            try
            {
                Hero ruler = null;
                if (kingdom == null)
                {
                    return 1f;
                }
                if (kingdom.RulingClan != null)
                {
                    ruler = kingdom.RulingClan.Leader;
                }
                if (ruler == null)
                {
                    ruler = kingdom.Leader;
                }
                if (ruler == null)
                {
                    return 1f;
                }
                return PersonalityModifiers.WarExhaustionRulerFactor(
                    PersonalityCalculator.Compute(ruler));
            }
            catch
            {
                return 1f;
            }
        }

        private static Kingdom KingdomOf(Hero hero)
        {
            try
            {
                return hero == null || hero.Clan == null ? null : hero.Clan.Kingdom;
            }
            catch
            {
                return null;
            }
        }

        // 事件源（PM 的 9 个挂点）

        /// <summary>PM：按双方伤亡给吃亏方加厌战，攻城额外 +2。</summary>
        public static void OnMapEventEnded(MapEvent mapEvent)
        {
            try
            {
                if (mapEvent == null)
                {
                    return;
                }
                MapEventSide[] sides = { mapEvent.AttackerSide, mapEvent.DefenderSide };
                for (int s = 0; s < sides.Length; s++)
                {
                    MapEventSide side = sides[s];
                    MapEventSide other = sides[1 - s];
                    if (side == null || other == null)
                    {
                        continue;
                    }

                    List<Kingdom> opponents = new List<Kingdom>();
                    for (int i = 0; i < other.Parties.Count; i++)
                    {
                        Kingdom k = null;
                        try
                        {
                            MobileParty mp = other.Parties[i].Party == null ? null : other.Parties[i].Party.MobileParty;
                            k = mp == null ? null : mp.MapFaction as Kingdom;
                        }
                        catch
                        {
                            k = null;
                        }
                        if (k != null && !opponents.Contains(k))
                        {
                            opponents.Add(k);
                        }
                    }
                    if (opponents.Count == 0)
                    {
                        continue;
                    }

                    for (int i = 0; i < side.Parties.Count; i++)
                    {
                        MapEventParty party = side.Parties[i];
                        Kingdom kingdom = null;
                        try
                        {
                            MobileParty mp = party.Party == null ? null : party.Party.MobileParty;
                            kingdom = mp == null ? null : mp.MapFaction as Kingdom;
                        }
                        catch
                        {
                            kingdom = null;
                        }
                        if (kingdom == null)
                        {
                            continue;
                        }

                        int casualties = 0;
                        float ratio = 0f;
                        try
                        {
                            casualties = party.DiedInBattle.TotalManCount + party.WoundedInBattle.TotalManCount;
                            if (party.HealthyManCountAtStart > 0)
                            {
                                ratio = (float)casualties / party.HealthyManCountAtStart;
                            }
                        }
                        catch
                        {
                            continue;
                        }

                        float amount = 1.5f + Math.Min(15f, casualties * 0.04f + ratio * 8f);
                        if (mapEvent.IsSiegeAssault)
                        {
                            amount += 2f;
                        }
                        float factor = RulerFactor(kingdom);
                        for (int k = 0; k < opponents.Count; k++)
                        {
                            if (opponents[k] != kingdom)
                            {
                                AddSide(kingdom, opponents[k],
                                    amount * factor / Math.Max(1, opponents.Count));
                            }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[exh] 战斗结束累积失败", e);
            }
        }

        /// <summary>PM：掠村给所属国 +8（对每个交战方）。</summary>
        public static void OnVillageLooted(Village village)
        {
            try
            {
                Kingdom owner = village == null || village.Settlement == null
                    || village.Settlement.OwnerClan == null
                    ? null
                    : village.Settlement.OwnerClan.Kingdom;
                if (owner == null)
                {
                    return;
                }
                float factor = RulerFactor(owner);
                foreach (Kingdom k in Kingdom.All)
                {
                    if (k != null && k != owner && k.IsAtWarWith(owner))
                    {
                        AddSide(owner, k, 8f * factor);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[exh] 掠村累积失败", e);
            }
        }

        /// <summary>PM：领主被杀给被杀方 +12。</summary>
        public static void OnHeroKilled(Hero victim, Hero killer,
            KillCharacterAction.KillCharacterActionDetail detail, bool showNotification)
        {
            try
            {
                if (victim == null || !victim.IsLord)
                {
                    return;
                }
                Kingdom victimKingdom = KingdomOf(victim);
                Kingdom killerKingdom = KingdomOf(killer);
                if (victimKingdom == null || killerKingdom == null || killerKingdom == victimKingdom)
                {
                    return;
                }
                if (victimKingdom.IsAtWarWith(killerKingdom))
                {
                    AddSide(victimKingdom, killerKingdom, 12f * RulerFactor(victimKingdom));
                }
            }
            catch (Exception e)
            {
                Log.Error("[exh] 领主被杀累积失败", e);
            }
        }

        /// <summary>PM：领主被俘给被俘方 +8。</summary>
        public static void OnHeroPrisonerTaken(PartyBase capturer, Hero prisoner)
        {
            try
            {
                Kingdom prisonerKingdom = KingdomOf(prisoner);
                MobileParty capturerParty = capturer == null ? null : capturer.MobileParty;
                Kingdom capturerKingdom = capturerParty == null ? null : capturerParty.MapFaction as Kingdom;
                if (prisonerKingdom == null || capturerKingdom == null || capturerKingdom == prisonerKingdom)
                {
                    return;
                }
                if (prisonerKingdom.IsAtWarWith(capturerKingdom))
                {
                    AddSide(prisonerKingdom, capturerKingdom, 8f * RulerFactor(prisonerKingdom));
                }
            }
            catch (Exception e)
            {
                Log.Error("[exh] 领主被俘累积失败", e);
            }
        }

        /// <summary>PM：丢城给原主 +18。</summary>
        public static void OnSettlementOwnerChanged(Settlement settlement, bool openToClaim,
            Hero newOwner, Hero previousOwner, Hero captor,
            ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            try
            {
                Kingdom previous = KingdomOf(previousOwner);
                Kingdom next = KingdomOf(newOwner);
                if (next == null)
                {
                    next = KingdomOf(captor);
                }
                if (previous == null || next == null || previous == next)
                {
                    return;
                }
                if (previous.IsAtWarWith(next))
                {
                    AddSide(previous, next, 18f * RulerFactor(previous));
                }
            }
            catch (Exception e)
            {
                Log.Error("[exh] 丢城累积失败", e);
            }
        }

        /// <summary>PM：商队被毁给所属国 +7，只算商队。</summary>
        public static void OnMobilePartyDestroyed(MobileParty mobileParty, PartyBase destroyerParty)
        {
            try
            {
                if (mobileParty == null || !mobileParty.IsCaravan)
                {
                    return;
                }
                Kingdom owner = mobileParty.MapFaction as Kingdom;
                MobileParty destroyer = destroyerParty == null ? null : destroyerParty.MobileParty;
                Kingdom attacker = destroyer == null ? null : destroyer.MapFaction as Kingdom;
                if (owner == null || attacker == null || owner == attacker)
                {
                    return;
                }
                if (owner.IsAtWarWith(attacker))
                {
                    AddSide(owner, attacker, 7f * RulerFactor(owner));
                }
            }
            catch (Exception e)
            {
                Log.Error("[exh] 商队被毁累积失败", e);
            }
        }

        /// <summary>PM：围城开始攻方 +4、守方 +8。</summary>
        public static void OnSiegeStarted(SiegeEvent siegeEvent)
        {
            try
            {
                if (siegeEvent == null)
                {
                    return;
                }
                Kingdom defender = siegeEvent.BesiegedSettlement == null
                    || siegeEvent.BesiegedSettlement.OwnerClan == null
                    ? null
                    : siegeEvent.BesiegedSettlement.OwnerClan.Kingdom;
                MobileParty besieger = siegeEvent.BesiegerCamp == null
                    ? null
                    : siegeEvent.BesiegerCamp.LeaderParty;
                Kingdom attacker = null;
                if (besieger != null)
                {
                    if (besieger.LeaderHero != null && besieger.LeaderHero.Clan != null)
                    {
                        attacker = besieger.LeaderHero.Clan.Kingdom;
                    }
                    if (attacker == null)
                    {
                        attacker = besieger.MapFaction as Kingdom;
                    }
                }
                if (attacker == null || defender == null || attacker == defender)
                {
                    return;
                }
                AddSide(attacker, defender, 4f * RulerFactor(attacker));
                AddSide(defender, attacker, 8f * RulerFactor(defender));
            }
            catch (Exception e)
            {
                Log.Error("[exh] 围城累积失败", e);
            }
        }

        /// <summary>PM：每日每对交战国 +2.5，双方各乘统治者系数。</summary>
        public static void OnDailyTick()
        {
            try
            {
                foreach (Kingdom a in Kingdom.All)
                {
                    if (a == null)
                    {
                        continue;
                    }
                    foreach (Kingdom b in Kingdom.All)
                    {
                        if (b == null || a == b)
                        {
                            continue;
                        }
                        // 每对只算一次：按 StringId 排序取字典序小的那一边发起。
                        if (string.CompareOrdinal(a.StringId ?? string.Empty, b.StringId ?? string.Empty) > 0)
                        {
                            continue;
                        }
                        if (a.IsAtWarWith(b))
                        {
                            AddBoth(a, b, 2.5f);
                        }
                    }
                }

                if (Config.Current.DebugLog)
                {
                    LogDailySummary();
                }
            }
            catch (Exception e)
            {
                Log.Error("[exh] 每日累积失败", e);
            }
        }

        /// <summary>议和：清掉这一对的两桶（PM OnPeace）。</summary>
        public static void OnPeace(IFaction first, IFaction second,
            MakePeaceAction.MakePeaceDetail detail)
        {
            try
            {
                Kingdom a = first as Kingdom;
                Kingdom b = second as Kingdom;
                if (a == null || b == null)
                {
                    return;
                }
                _exhaustion.Remove(Key(a, b));
                _exhaustion.Remove(Key(b, a));
            }
            catch (Exception e)
            {
                Log.Error("[exh] 议和清理失败", e);
            }
        }

        private static void LogDailySummary()
        {
            try
            {
                string topKey = null;
                float top = 0f;
                foreach (KeyValuePair<string, float> pair in _exhaustion)
                {
                    if (pair.Value > top)
                    {
                        top = pair.Value;
                        topKey = pair.Key;
                    }
                }
                if (topKey == null)
                {
                    Log.Info("[exh] 厌战 0 桶（当前没有交战中的国）");
                    return;
                }
                Log.Info("[exh] 厌战 " + _exhaustion.Count + " 桶 最高=" + topKey
                    + " " + top.ToString("0.0", CultureInfo.InvariantCulture));
            }
            catch (Exception e)
            {
                Log.Error("[exh] 摘要失败", e);
            }
        }


        /// <summary>原版存档条目 int16 上限 32767；Export 必须按桶数和 UTF-8 字节双上限裁剪，超限会毁档。
        /// 优先保留高厌战桶，裁剪落 WARN；上限见 Config.MaxWarExhaustionBuckets / MaxWarExhaustionBytes。</summary>
        public static string Export()
        {
            if (!Config.Current.AiWarExhaustion)
            {
                return string.Empty;
            }
            int maxBuckets = Config.MaxWarExhaustionBuckets;
            int maxBytes = Config.MaxWarExhaustionBytes;
            if (maxBuckets < 1) maxBuckets = 1;
            if (maxBytes < 256) maxBytes = 256;

            List<KeyValuePair<string, float>> items = new List<KeyValuePair<string, float>>(_exhaustion);
            // 值高的优先保留；值相同按 key 排序，保证同样的字典导出同样的串（便于比对存档）。
            items.Sort(delegate (KeyValuePair<string, float> a, KeyValuePair<string, float> b)
            {
                int cmp = b.Value.CompareTo(a.Value);
                return cmp != 0 ? cmp : string.CompareOrdinal(a.Key, b.Key);
            });

            StringBuilder sb = new StringBuilder();
            int kept = 0;
            int dropped = 0;
            long bytes = 0;
            for (int i = 0; i < items.Count; i++)
            {
                string line = items[i].Key + "|"
                    + items[i].Value.ToString("R", CultureInfo.InvariantCulture) + "\n";
                int lineBytes = Encoding.UTF8.GetByteCount(line);
                if (kept >= maxBuckets || bytes + lineBytes > maxBytes)
                {
                    dropped++;
                    continue;
                }
                sb.Append(line);
                bytes += lineBytes;
                kept++;
            }

            if (dropped > 0)
            {
                Log.Warn("[exh] 厌战分桶超上限（现有 " + _exhaustion.Count + " 桶，上限 "
                    + maxBuckets + " 桶 / " + maxBytes + " 字节）：本次导出丢弃 " + dropped
                    + " 个最不重要的桶（厌战值最低），其余 " + kept + " 桶 " + bytes + " 字节");
            }
            return sb.ToString();
        }

        public static void Import(string blob)
        {
            _exhaustion.Clear();
            if (string.IsNullOrEmpty(blob))
            {
                return;
            }
            string[] lines = blob.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (string.IsNullOrEmpty(lines[i]))
                {
                    continue;
                }
                // 键本身含 '|'，所以从右往左切最后一个。
                int cut = lines[i].LastIndexOf('|');
                if (cut <= 0 || cut >= lines[i].Length - 1)
                {
                    continue;
                }
                string key = lines[i].Substring(0, cut);
                float value;
                if (!float.TryParse(lines[i].Substring(cut + 1),
                    NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                {
                    continue;
                }
                if (value < 0f) value = 0f;
                if (value > Max) value = Max;
                _exhaustion[key] = value;
            }

            // 读入外部/旧存档后也必须收口，否则下次保存仍会写出超长条目。
            int maxBuckets = Config.MaxWarExhaustionBuckets;
            if (maxBuckets > 0 && _exhaustion.Count > maxBuckets)
            {
                List<KeyValuePair<string, float>> items = new List<KeyValuePair<string, float>>(_exhaustion);
                items.Sort(delegate (KeyValuePair<string, float> a, KeyValuePair<string, float> b)
                {
                    int cmp = b.Value.CompareTo(a.Value);
                    return cmp != 0 ? cmp : string.CompareOrdinal(a.Key, b.Key);
                });
                _exhaustion.Clear();
                for (int i = 0; i < maxBuckets && i < items.Count; i++)
                {
                    _exhaustion[items[i].Key] = items[i].Value;
                }
                Log.Warn("[exh] 读档的厌战分桶超过上限 " + maxBuckets + "，已丢弃 "
                    + (items.Count - _exhaustion.Count) + " 个最不重要的桶");
            }
        }

        public static void Clear()
        {
            _exhaustion.Clear();
        }
    }
}
