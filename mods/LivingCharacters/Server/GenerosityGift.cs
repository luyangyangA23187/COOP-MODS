using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace LivingCharacters
{
    /// <summary>PM 慷慨赠金（GenerosityGiftBehavior）：慷慨领主每天给缺钱的玩家塞钱。只在服务端结算，金币/关系由 Coop 的补丁广播。</summary>
    internal static class GenerosityGift
    {
        // 全部是 PM 的 PMConfig.xml 默认值，改数值先对那边。
        private const int GoldThreshold = 20000;
        private const int MaxGift = 2000;
        private const float BaseChance = 0.3f;
        private const float RelationRequirement = 20f;
        private const float GlobalIntervalDays = 3f;
        private const float LordCooldownDays = 14f;
        private const float MaxDistance = 55f;
        private const int MaxCooldowns = 1500;
        private const int MaxSaveBytes = 24000;

        private static readonly Dictionary<string, float> Cooldowns =
            new Dictionary<string, float>(StringComparer.Ordinal);

        private static float _lastGlobalDay = float.NaN;

        internal static int Count
        {
            get { return Cooldowns.Count; }
        }

        public static void OnDailyTick()
        {
            if (!Env.IsServer || !Config.Current.Enable || !Config.Current.AiEnable || !Config.Current.AiGenerosityGift)
            {
                return;
            }
            if (Campaign.Current == null || Hero.AllAliveHeroes == null)
            {
                return;
            }
            try
            {
                Hero[] players = Players();
                if (players.Length == 0)
                {
                    return;
                }
                float now = NowDays();
                if (!float.IsNaN(_lastGlobalDay) && now - _lastGlobalDay < GlobalIntervalDays)
                {
                    return;
                }
                // 按天轮转玩家起点，避免首个玩家长期垄断全局冷却。
                int playerOffset = ((int)Math.Floor(now)) % players.Length;
                if (playerOffset < 0) playerOffset = 0;
                for (int i = 0; i < Hero.AllAliveHeroes.Count; i++)
                {
                    Hero giver = Hero.AllAliveHeroes[i];
                    if (!CanGive(giver))
                    {
                        continue;
                    }
                    for (int p = 0; p < players.Length; p++)
                    {
                        Hero receiver = players[(p + playerOffset) % players.Length];
                        if (!CanReceive(giver, receiver, now))
                        {
                            continue;
                        }
                        if (TryGive(giver, receiver, now))
                        {
                            _lastGlobalDay = now;
                            return;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[ai] 慷慨赠金失败", e);
            }
        }

        private static bool CanGive(Hero giver)
        {
            if (giver == null || giver.Clan == null || giver.Clan.IsEliminated || !giver.IsLord)
            {
                return false;
            }
            if (PlayerProbe.IsPlayer(giver))
            {
                return false;
            }
            try
            {
                if (giver.GetTraitLevel(DefaultTraits.Generosity) >= 1)
                {
                    return true;
                }
                string id = giver.StringId;
                return PersonalityTraits.HasTag(id, "pm_benevolent")
                    || PersonalityTraits.HasTag(id, "pm_heroic")
                    || PersonalityTraits.HasTag(id, "pm_chivalrous")
                    || PersonalityTraits.HasTag(id, "pm_grateful");
            }
            catch
            {
                return false;
            }
        }

        private static bool CanReceive(Hero giver, Hero player, float now)
        {
            if (player == null || player == giver || player.Gold >= GoldThreshold * 3)
            {
                return false;
            }
            int relation;
            try
            {
                relation = giver.GetRelation(player);
            }
            catch
            {
                return false;
            }
            if (relation < RelationRequirement)
            {
                return false;
            }
            IFaction giverFaction = giver.MapFaction;
            IFaction playerFaction = player.MapFaction;
            if (giverFaction == null || playerFaction == null)
            {
                return false;
            }
            if (giverFaction.IsAtWarWith(playerFaction))
            {
                return false;
            }
            if (giverFaction != playerFaction && relation < 30)
            {
                return false;
            }
            if (!WithinDistance(giver, player))
            {
                return false;
            }
            float last;
            if (!string.IsNullOrEmpty(giver.StringId) && Cooldowns.TryGetValue(giver.StringId, out last)
                && now - last < LordCooldownDays)
            {
                return false;
            }
            return Wallet(giver) >= 500 && (int)(Wallet(giver) * 0.15f) >= 100;
        }

        private static bool TryGive(Hero giver, Hero player, float now)
        {
            try
            {
                int traitLevel = giver.GetTraitLevel(DefaultTraits.Generosity);
                string id = giver.StringId;
                bool softTrait = PersonalityTraits.HasTag(id, "pm_benevolent")
                    || PersonalityTraits.HasTag(id, "pm_heroic")
                    || PersonalityTraits.HasTag(id, "pm_chivalrous")
                    || PersonalityTraits.HasTag(id, "pm_grateful");
                int relation = giver.GetRelation(player);

                float chance = BaseChance;
                if (traitLevel >= 2)
                {
                    chance += 0.15f;
                }
                if (traitLevel >= 3)
                {
                    chance += 0.1f;
                }
                if (relation >= 30)
                {
                    chance += 0.1f;
                }
                if (relation >= 60)
                {
                    chance += 0.1f;
                }
                if (softTrait)
                {
                    chance += 0.1f;
                }
                if (MBRandom.RandomFloat >= Math.Min(chance, 1f))
                {
                    return false;
                }

                int wallet = Wallet(giver);
                int cap = (int)(wallet * 0.15f);
                int gold = player.Gold;
                float poorFactor = gold >= GoldThreshold
                    ? Math.Max(0.3f, 1f - (float)(gold - GoldThreshold) / (GoldThreshold * 2))
                    : 1f + (1f - (float)gold / GoldThreshold) * 0.5f;
                int amount = (int)(MaxGift * poorFactor);
                amount = (int)(amount * (0.6f + traitLevel * 0.2f));
                amount = Math.Min(Math.Max(amount, 100), cap);
                if (amount < 100)
                {
                    return false;
                }

                int before = giver.Gold;
                if (before >= amount)
                {
                    GiveGoldAction.ApplyBetweenCharacters(giver, player, amount, false);
                }
                else if (giver.PartyBelongedTo != null && giver.PartyBelongedTo.PartyTradeGold >= amount)
                {
                    GiveGoldAction.ApplyForPartyToCharacter(giver.PartyBelongedTo.Party, player, amount, false);
                }
                else
                {
                    return false;
                }

                if (player.Gold - gold < amount)
                {
                    Log.Warn("[ai] 慷慨赠金转账未到账：giver=" + id + " 金额=" + amount);
                    return false;
                }

                try
                {
                    ChangeRelationAction.ApplyRelationChangeBetweenHeroes(giver, player, 1, false);
                }
                catch
                {
                }

                if (!string.IsNullOrEmpty(id))
                {
                    if (Cooldowns.Count >= MaxCooldowns)
                    {
                        Cooldowns.Clear();
                    }
                    Cooldowns[id] = now;
                }

                ActionBroadcast.PublishIds("gift", id, player.StringId,
                    amount.ToString(CultureInfo.InvariantCulture), null);
                Log.Info("[ai] 慷慨赠金 " + Name(giver) + " → " + Name(player) + " " + amount
                    + " 第纳尔（关系 " + relation + "，货币 " + wallet + "）");
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[ai] 慷慨赠金结算失败", e);
                return false;
            }
        }

        private static Hero[] Players()
        {
            List<Hero> found = null;
            for (int i = 0; i < Hero.AllAliveHeroes.Count; i++)
            {
                Hero hero = Hero.AllAliveHeroes[i];
                if (hero != null && PlayerProbe.IsPlayer(hero))
                {
                    (found ?? (found = new List<Hero>())).Add(hero);
                }
            }
            return found == null ? new Hero[0] : found.ToArray();
        }

        private static int Wallet(Hero giver)
        {
            int heroGold = Math.Max(0, giver.Gold);
            int tradeGold = giver.PartyBelongedTo == null
                ? 0
                : Math.Max(0, giver.PartyBelongedTo.PartyTradeGold);
            return Math.Max(heroGold, tradeGold);
        }

        private static bool WithinDistance(Hero a, Hero b)
        {
            Vec2? pa = Position(a);
            Vec2? pb = Position(b);
            if (!pa.HasValue || !pb.HasValue)
            {
                return true;
            }
            return pa.Value.Distance(pb.Value) <= MaxDistance;
        }

        private static Vec2? Position(Hero hero)
        {
            try
            {
                if (hero.PartyBelongedTo != null && hero.PartyBelongedTo.IsActive)
                {
                    return hero.PartyBelongedTo.GetPosition2D;
                }
                if (hero.CurrentSettlement != null)
                {
                    return hero.CurrentSettlement.GetPosition2D;
                }
                if (hero.StayingInSettlement != null)
                {
                    return hero.StayingInSettlement.GetPosition2D;
                }
                if (hero.HomeSettlement != null)
                {
                    return hero.HomeSettlement.GetPosition2D;
                }
            }
            catch
            {
            }
            return null;
        }

        private static float NowDays()
        {
            return (float)CampaignTime.Now.ToDays;
        }

        private static string Name(Hero hero)
        {
            try
            {
                return hero == null || hero.Name == null ? "某人" : hero.Name.ToString();
            }
            catch
            {
                return "某人";
            }
        }

        internal static string Serialize()
        {
            if (Cooldowns.Count == 0)
            {
                return string.Empty;
            }
            StringBuilder text = new StringBuilder();
            int bytes = 0;
            int kept = 0;
            foreach (KeyValuePair<string, float> pair in Cooldowns)
            {
                if (string.IsNullOrEmpty(pair.Key))
                {
                    continue;
                }
                string line = pair.Key + "|"
                    + pair.Value.ToString("0.00", CultureInfo.InvariantCulture) + "\n";
                int lineBytes = Encoding.UTF8.GetByteCount(line);
                if (bytes + lineBytes > MaxSaveBytes)
                {
                    Log.Warn("[ai] 慷慨赠金冷却存档超过 " + MaxSaveBytes + " 字节上限，保留 " + kept + "/" + Cooldowns.Count + " 条");
                    break;
                }
                text.Append(line);
                bytes += lineBytes;
                kept++;
            }
            return text.ToString();
        }

        internal static void Load(string text)
        {
            Cooldowns.Clear();
            _lastGlobalDay = float.NaN;
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length && Cooldowns.Count < MaxCooldowns; i++)
            {
                string line = lines[i];
                if (line.Length == 0)
                {
                    continue;
                }
                int split = line.IndexOf('|');
                if (split <= 0)
                {
                    continue;
                }
                float day;
                if (float.TryParse(line.Substring(split + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out day))
                {
                    Cooldowns[line.Substring(0, split)] = day;
                }
            }
        }

        internal static void Clear()
        {
            Cooldowns.Clear();
            _lastGlobalDay = float.NaN;
        }

        internal static string GlobalSerialize()
        {
            return _lastGlobalDay.ToString("0.00", CultureInfo.InvariantCulture);
        }

        internal static void GlobalLoad(string text)
        {
            float day;
            _lastGlobalDay = float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out day)
                ? day
                : float.NaN;
        }
    }
}
