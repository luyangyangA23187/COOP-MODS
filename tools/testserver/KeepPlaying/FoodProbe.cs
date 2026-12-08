using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace KeepPlaying
{
    /// <summary>
    /// 食物探针（测试专用，只读）：回答“AI 部队为什么饿到 7 人”。
    /// 每天写一行汇总 + 4 个城镇 + 6 支部队，落 $KEEPPLAYING_LOG_DIR\food_probe.log。
    /// </summary>
    internal static class FoodProbe
    {
        private static string _logPath;
        private static int _lastDay = -1;
        private static int _errors;
        private static int _tick;

        // “有没有真的进城”：每 16 帧扫一遍全场，记录当天/累计出现过 CurrentSettlement != null 的部队
        private static readonly HashSet<string> _lordInsideDay = new HashSet<string>();
        private static readonly HashSet<string> _lordInsideEver = new HashSet<string>();
        private static readonly HashSet<string> _villagerInsideDay = new HashSet<string>();
        private static readonly HashSet<string> _villagerInsideEver = new HashSet<string>();

        // 进城事件计数（由 KeepPlayingSubModule 的两个 Harmony 补丁调用，精确到每次调用）
        private static int _entrySetsDay;
        private static int _entrySetsEver;
        private static int _attemptsDay;
        private static int _attemptsEver;
        private static readonly HashSet<string> _entryPartiesEver = new HashSet<string>();

        internal static void NoteAttempt()
        {
            _attemptsDay++;
            _attemptsEver++;
        }

        internal static void NoteEntry(MobileParty party)
        {
            _entrySetsDay++;
            _entrySetsEver++;
            try
            {
                if (party?.StringId != null) _entryPartiesEver.Add(party.StringId);
            }
            catch { }
        }

        private static void SampleInside()
        {
            try
            {
                foreach (MobileParty p in MobileParty.All)
                {
                    if (p == null || p.CurrentSettlement == null) continue;
                    string id = p.StringId;
                    if (id == null) continue;
                    if (p.IsVillager)
                    {
                        _villagerInsideDay.Add(id);
                        _villagerInsideEver.Add(id);
                    }
                    else if (p.LeaderHero != null)
                    {
                        try { if (!p.LeaderHero.IsLord && !p.IsMainParty) continue; } catch { continue; }
                        _lordInsideDay.Add(id);
                        _lordInsideEver.Add(id);
                    }
                }
            }
            catch { }
        }

        private static string LogPath
        {
            get
            {
                if (_logPath != null) return _logPath;
                string dir = Environment.GetEnvironmentVariable("KEEPPLAYING_LOG_DIR");
                if (string.IsNullOrEmpty(dir)) dir = ".";
                try { Directory.CreateDirectory(dir); } catch { }
                _logPath = Path.Combine(dir, "food_probe.log");
                return _logPath;
            }
        }

        private static void Write(string line)
        {
            try { File.AppendAllText(LogPath, line + Environment.NewLine, new UTF8Encoding(false)); }
            catch { }
        }

        private static string Name(Settlement s)
        {
            try { return s == null ? "-" : (s.Name != null ? s.Name.ToString() : s.StringId); }
            catch { return "?"; }
        }

        internal static void Tick(Campaign campaign)
        {
            try
            {
                if (campaign == null || Campaign.Current == null) return;
                _tick++;
                if ((_tick & 15) == 0) SampleInside();
                int day = (int)CampaignTime.Now.ToDays;
                if (day == _lastDay) return;
                _lastDay = day;

                int forts = 0, fortsEmpty = 0, villages = 0, villagesEmpty = 0;
                float stockSum = 0f;
                int townCount = 0;

                foreach (Settlement s in Settlement.All)
                {
                    if (s == null) continue;
                    if (s.IsTown || s.IsCastle)
                    {
                        forts++;
                        bool empty = s.ItemRoster == null || s.ItemRoster.TotalFood <= 0;
                        if (empty) fortsEmpty++;
                        if (s.IsTown && s.Town != null)
                        {
                            stockSum += s.Town.FoodStocks;
                            townCount++;
                        }
                    }
                    else if (s.IsVillage)
                    {
                        villages++;
                        if (s.ItemRoster == null || s.ItemRoster.TotalFood <= 0) villagesEmpty++;
                    }
                }

                int lordParties = 0, lordStarving = 0, lordNoFood = 0;
                foreach (MobileParty p in MobileParty.All)
                {
                    if (p == null || p.LeaderHero == null) continue;
                    try
                    {
                        if (!p.LeaderHero.IsLord && !p.IsMainParty) continue;
                    }
                    catch { continue; }
                    lordParties++;
                    if (p.Party != null && p.Party.IsStarving) lordStarving++;
                    if (p.ItemRoster == null || p.ItemRoster.TotalFood <= 0) lordNoFood++;
                }

                int villagerParties = 0;
                foreach (MobileParty vp in MobileParty.All)
                {
                    if (vp != null && vp.IsVillager) villagerParties++;
                }

                Write(string.Format(
                    "[food] d={0:D3} {1} started={2} forts={3} fortsEmpty={4} villages={5} villagesEmpty={6} avgStock={7:F0} lordP={8} lordStarving={9} lordNoFood={10} villagers={11} lordInsideDay={12} lordInsideEver={13} villagerInsideDay={14} villagerInsideEver={15} attemptsDay={16} attemptsEver={17} entrySetsDay={18} entrySetsEver={19} entryPartiesEver={20}",
                    day, CampaignTime.Now, campaign.GameStarted, forts, fortsEmpty, villages, villagesEmpty,
                    townCount > 0 ? stockSum / townCount : 0f, lordParties, lordStarving, lordNoFood,
                    villagerParties, _lordInsideDay.Count, _lordInsideEver.Count, _villagerInsideDay.Count, _villagerInsideEver.Count,
                    _attemptsDay, _attemptsEver, _entrySetsDay, _entrySetsEver, _entryPartiesEver.Count));

                _attemptsDay = 0;
                _entrySetsDay = 0;
                _lordInsideDay.Clear();
                _villagerInsideDay.Clear();

                // 4 个固定城镇：按 StringId 排序，每天同一批
                List<Settlement> towns = Settlement.All
                    .Where(s => s != null && s.IsTown) // 只看城镇（有市场/繁荣度）
                    .OrderBy(s => s.StringId, StringComparer.Ordinal)
                    .Take(4)
                    .ToList();
                foreach (Settlement t in towns)
                {
                    string food = t.ItemRoster != null ? t.ItemRoster.TotalFood.ToString() : "null";
                    string stock = t.Town != null ? t.Town.FoodStocks.ToString("F0") : "null";
                    string pros = t.Town != null ? t.Town.Prosperity.ToString("F0") : "null";
                    Write(string.Format("[town] d={0:D3} {1} id={2} food={3} stock={4} prosperity={5}",
                        day, Name(t), t.StringId, food, stock, pros));
                }

                // 6 支领主部队（排除玩家主部队）
                List<MobileParty> parties = MobileParty.All
                    .Where(p => p != null && p.LeaderHero != null && p.LeaderHero.IsLord && !p.IsMainParty)
                    .OrderBy(p => p.StringId, StringComparer.Ordinal)
                    .Take(6)
                    .ToList();
                foreach (MobileParty p in parties)
                {
                    string name;
                    try { name = p.Name != null ? p.Name.ToString() : p.StringId; } catch { name = p.StringId; }
                    string food = p.ItemRoster != null ? p.ItemRoster.TotalFood.ToString() : "null";
                    string starving = p.Party != null ? p.Party.IsStarving.ToString() : "?";
                    string inS = Name(p.CurrentSettlement);
                    string target = Name(p.TargetSettlement);
                    string army = p.Army != null ? "yes" : "-";
                    Write(string.Format("[p] d={0:D3} {1} food={2} starving={3} in={4} target={5} army={6} gold={7} men={8}",
                        day, name, food, starving, inS, target, army, p.PartyTradeGold,
                        p.MemberRoster != null ? p.MemberRoster.TotalManCount : 0));
                }
            }
            catch (Exception e)
            {
                if (_errors++ < 5) Write("[error] " + e.GetType().Name + ": " + e.Message);
            }
        }
    }
}
