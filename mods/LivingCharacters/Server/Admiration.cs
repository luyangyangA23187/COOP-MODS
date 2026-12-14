using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace LivingCharacters
{
    /// <summary>
    /// 声望分（PM `AdmirationBehavior`）：记领主的战场胜仗、阵斩与竞技场胜场，
    /// 供别人对他的敬仰程度（`Score`）与后续界面读取。只在服务端累计，随存档写 `LC_Admiration`。
    /// </summary>
    internal static class Admiration
    {
        private const int MaxHeroes = 4000;
        private const int MaxSaved = 600;
        private const int MaxSaveBytes = 24000;
        private const int MaxSeen = 2000;

        private static readonly List<string> Ids = new List<string>();
        private static readonly List<int> Wins = new List<int>();
        private static readonly List<int> Kills = new List<int>();
        private static readonly Dictionary<string, int> Index = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly HashSet<string> SeenBattles = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> SeenDeaths = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, int> Tournament = new Dictionary<string, int>(StringComparer.Ordinal);
        private static int _tournamentDay = -1;

        public static bool Ready
        {
            get { return Env.IsServer && Config.Current.Enable && Config.Current.AiEnable && Config.Current.AiAdmiration; }
        }

        public static int Count
        {
            get { return Ids.Count; }
        }

        public static void OnMapEventEnded(MapEvent mapEvent)
        {
            if (!Ready || mapEvent == null) return;
            try
            {
                if (!mapEvent.HasWinner) return;
                string battleId = !string.IsNullOrEmpty(mapEvent.StringId)
                    ? mapEvent.StringId
                    : mapEvent.Id.ToString();
                if (!string.IsNullOrEmpty(battleId))
                {
                    if (!SeenBattles.Add(battleId)) return;
                    if (SeenBattles.Count > MaxSeen) SeenBattles.Clear();
                }

                HashSet<string> seenLeaders = new HashSet<string>(StringComparer.Ordinal);
                int counted = 0;
                foreach (PartyBase party in mapEvent.InvolvedParties)
                {
                    if (party == null || party.MapEventSide == null) continue;
                    if (party.MapEventSide.MissionSide != mapEvent.WinningSide) continue;
                    Hero leader = party.LeaderHero;
                    if (leader == null || !leader.IsAlive || !leader.IsLord) continue;
                    if (string.IsNullOrEmpty(leader.StringId) || !seenLeaders.Add(leader.StringId)) continue;
                    AddWin(leader);
                    if (++counted >= 100) break;
                }
            }
            catch (Exception e)
            {
                Log.Error("[admiration] battle record failed", e);
            }
        }

        public static void OnHeroKilled(Hero victim, Hero killer, KillCharacterAction.KillCharacterActionDetail detail, bool showNotification)
        {
            if (!Ready || victim == null || killer == null) return;
            try
            {
                if (!victim.IsLord || killer == victim) return;
                if (detail != KillCharacterAction.KillCharacterActionDetail.DiedInBattle) return;
                string deathId = victim.StringId;
                if (!string.IsNullOrEmpty(deathId))
                {
                    if (!SeenDeaths.Add(deathId)) return;
                    if (SeenDeaths.Count > MaxSeen) SeenDeaths.Clear();
                }
                AddKill(killer);
            }
            catch (Exception e)
            {
                Log.Error("[admiration] kill record failed", e);
            }
        }

        public static void OnDailyTick()
        {
            if (!Ready) return;
            RefreshTournament();
        }

        /// <summary>观察者对某人的敬仰 0~1（PM 公式：体魄/胜仗/斩将 + 魅力 + 家族等级 + 竞技场胜场）。</summary>
        public static float Score(Hero observer, Hero subject)
        {
            if (!Ready || observer == null || subject == null) return 0f;
            try
            {
                int slot = SlotOf(subject.StringId);
                int wins = slot >= 0 ? Wins[slot] : 0;
                int kills = slot >= 0 ? Kills[slot] : 0;

                float fitness = (subject.GetSkillValue(DefaultSkills.Athletics) / 200f + wins / 20f + kills / 3f) / 3f;
                fitness = Clamp(fitness, 0f, 1f);

                float charm = Clamp(subject.GetSkillValue(DefaultSkills.Charm) / 200f, 0f, 1f);
                int tier = subject.Clan == null ? 0 : subject.Clan.Tier;
                float tierScore = Math.Min(1f, tier / 6f);
                float tour = Math.Min(1f, TournamentWins(subject) / 5f);
                float valor = Clamp(observer.GetTraitLevel(DefaultTraits.Valor) * 0.05f, -0.1f, 0.1f);

                float score = fitness * (0.3f + valor) + charm * 0.25f + tierScore * 0.2f + tour * 0.25f;
                return Clamp(score, 0f, 1f);
            }
            catch (Exception e)
            {
                Log.Error("[admiration] score failed", e);
                return 0f;
            }
        }

        /// <summary>某领主竞技场胜场（PM `TournamentManager.GetLeaderboard` 缓存）；界面与求偶文案的输入。</summary>
        public static int TournamentWins(Hero hero)
        {
            if (hero == null) return 0;
            RefreshTournament();
            int wins;
            return Tournament.TryGetValue(hero.StringId, out wins) ? wins : 0;
        }

        private static void RefreshTournament()
        {
            int day = (int)CampaignTime.Now.ToDays;
            if (day == _tournamentDay) return;
            _tournamentDay = day;
            Tournament.Clear();
            try
            {
                if (Campaign.Current == null || Campaign.Current.TournamentManager == null) return;
                List<KeyValuePair<Hero, int>> board = Campaign.Current.TournamentManager.GetLeaderboard();
                if (board == null) return;
                for (int i = 0; i < board.Count; i++)
                {
                    Hero hero = board[i].Key;
                    if (hero == null || string.IsNullOrEmpty(hero.StringId)) continue;
                    Tournament[hero.StringId] = board[i].Value;
                }
            }
            catch (Exception e)
            {
                Log.Error("[admiration] tournament cache failed", e);
            }
        }

        private static void AddWin(Hero hero)
        {
            int slot = SlotOf(hero.StringId, true);
            if (slot < 0) return;
            if (Wins[slot] < 100000) Wins[slot]++;
        }

        private static void AddKill(Hero hero)
        {
            int slot = SlotOf(hero.StringId, true);
            if (slot < 0) return;
            if (Kills[slot] < 100000) Kills[slot]++;
        }

        private static int SlotOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            int slot;
            return Index.TryGetValue(id, out slot) ? slot : -1;
        }

        private static int SlotOf(string id, bool create)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            int slot;
            if (Index.TryGetValue(id, out slot)) return slot;
            if (!create || Ids.Count >= MaxHeroes) return -1;
            slot = Ids.Count;
            Ids.Add(id);
            Wins.Add(0);
            Kills.Add(0);
            Index.Add(id, slot);
            return slot;
        }

        public static string Serialize()
        {
            List<int> order = new List<int>();
            for (int i = 0; i < Ids.Count; i++)
            {
                if (Wins[i] > 0 || Kills[i] > 0) order.Add(i);
            }
            order.Sort(delegate(int x, int y)
            {
                int left = Wins[x] + Kills[x];
                int right = Wins[y] + Kills[y];
                return right.CompareTo(left);
            });

            StringBuilder sb = new StringBuilder();
            int count = 0;
            int bytes = 0;
            foreach (int i in order)
            {
                if (count >= MaxSaved) break;
                string line = Ids[i] + "|"
                    + Wins[i].ToString(CultureInfo.InvariantCulture) + "|"
                    + Kills[i].ToString(CultureInfo.InvariantCulture) + "\n";
                int lineBytes = Encoding.UTF8.GetByteCount(line);
                if (bytes + lineBytes > MaxSaveBytes)
                {
                    Log.Warn("[admiration] 存档裁剪：超过 " + MaxSaveBytes + " 字节上限，保留 " + count + "/" + order.Count + " 条");
                    break;
                }
                sb.Append(line);
                bytes += lineBytes;
                count++;
            }
            return sb.ToString();
        }

        public static void Load(string payload)
        {
            Clear();
            if (string.IsNullOrEmpty(payload)) return;
            string[] lines = payload.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                string[] parts = line.Split('|');
                if (parts.Length != 3) continue;
                int wins;
                int kills;
                if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out wins)) continue;
                if (!int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out kills)) continue;
                int slot = SlotOf(parts[0], true);
                if (slot < 0) continue;
                Wins[slot] = Math.Max(0, wins);
                Kills[slot] = Math.Max(0, kills);
            }
        }

        public static void Clear()
        {
            Ids.Clear();
            Wins.Clear();
            Kills.Clear();
            Index.Clear();
            SeenBattles.Clear();
            SeenDeaths.Clear();
            Tournament.Clear();
            _tournamentDay = -1;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
