using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace KeepPlaying
{
    internal static class KingdomProbe
    {
        private static string _logPath;
        private static bool _started;
        private static int _startDay;
        private static int _lastDay = int.MinValue;
        private static int _errorCount;
        private static readonly Dictionary<string, string> _lastOwner = new Dictionary<string, string>();

        internal static void Tick(Campaign campaign)
        {
            try
            {
                if (campaign == null)
                {
                    return;
                }

                int day = (int)CampaignTime.Now.ToDays;
                if (!_started)
                {
                    _started = true;
                    _startDay = day;
                    Log("=== kingdom probe start " + CampaignTime.Now.ToString()
                        + " DaysInYear=" + CampaignTime.DaysInYear + " ===");
                    LogDay(day);
                    return;
                }

                if (day == _lastDay)
                {
                    return;
                }

                LogDay(day);
            }
            catch (Exception e)
            {
                if (_errorCount++ < 5)
                {
                    Log("[error] " + e.GetType().Name + ": " + e.Message);
                }
            }
        }

        private static void LogDay(int day)
        {
            _lastDay = day;
            int d = day - _startDay;
            Log("[day] d=" + d.ToString("D3") + " " + CampaignTime.Now.ToString());

            try
            {
                var kingdoms = Kingdom.All;
                for (int i = 0; i < kingdoms.Count; i++)
                {
                    Kingdom k = kingdoms[i];
                    if (k == null)
                    {
                        continue;
                    }

                    try
                    {
                        Log(KingdomLine(k, d));
                    }
                    catch (Exception e)
                    {
                        if (_errorCount++ < 5)
                        {
                            Log("[error] kingdom " + k.StringId + ": " + e.GetType().Name + ": " + e.Message);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                if (_errorCount++ < 5)
                {
                    Log("[error] kingdoms: " + e.GetType().Name + ": " + e.Message);
                }
            }

            LogTerritoryChanges(d);
        }

        private static string KingdomLine(Kingdom k, int d)
        {
            int fiefs = k.Fiefs.Count;
            int towns = k.Towns.Count;
            int castles = fiefs - towns;
            int clans = k.Clans.Count;
            float strength = k.CurrentTotalStrength;
            int armies = k.Armies.Count;
            int wars = k.FactionsAtWarWith.Count;
            int lords = k.AliveLords.Count;

            return "[k] d=" + d.ToString("D3")
                + " id=" + k.StringId
                + " name=" + SafeName(k)
                + " fiefs=" + fiefs
                + " towns=" + towns
                + " castles=" + castles
                + " villages=" + k.Villages.Count
                + " clans=" + clans
                + " lords=" + lords
                + " strength=" + strength.ToString("0")
                + " armies=" + armies
                + " wars=" + wars
                + " ruler=" + SafeName(k.Leader);
        }

        private static void LogTerritoryChanges(int d)
        {
            try
            {
                var all = Settlement.All;
                for (int i = 0; i < all.Count; i++)
                {
                    Settlement s = all[i];
                    if (s == null || (!s.IsTown && !s.IsCastle))
                    {
                        continue;
                    }

                    string owner;
                    try
                    {
                        Clan clan = s.OwnerClan;
                        IFaction faction = s.MapFaction;
                        owner = "kg=" + SafeName(faction) + " clan=" + SafeName(clan);
                    }
                    catch (Exception e)
                    {
                        if (_errorCount++ < 5)
                        {
                            Log("[error] settlement " + s.StringId + ": " + e.GetType().Name + ": " + e.Message);
                        }
                        continue;
                    }

                    string previous;
                    if (_lastOwner.TryGetValue(s.StringId, out previous))
                    {
                        if (!string.Equals(previous, owner, StringComparison.Ordinal))
                        {
                            Log("[flip] d=" + d.ToString("D3") + " " + s.StringId + " " + SafeName(s)
                                + " " + previous + " -> " + owner);
                        }
                    }

                    _lastOwner[s.StringId] = owner;
                }
            }
            catch (Exception e)
            {
                if (_errorCount++ < 5)
                {
                    Log("[error] territory: " + e.GetType().Name + ": " + e.Message);
                }
            }
        }

        private static string SafeName(Kingdom k)
        {
            try
            {
                return k == null || k.Name == null ? "?" : k.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }

        private static string SafeName(IFaction f)
        {
            try
            {
                return f == null || f.Name == null ? "-" : f.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }

        private static string SafeName(Clan c)
        {
            try
            {
                return c == null || c.Name == null ? "-" : c.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }

        private static string SafeName(Settlement s)
        {
            try
            {
                return s == null || s.Name == null ? "?" : s.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }

        private static string SafeName(Hero h)
        {
            try
            {
                return h == null || h.Name == null ? "-" : h.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }

        private static string LogFile()
        {
            try
            {
                string dir = Environment.GetEnvironmentVariable("KEEPPLAYING_LOG_DIR");
                if (!string.IsNullOrEmpty(dir))
                {
                    return Path.Combine(dir, "kingdom_probe.log");
                }
            }
            catch
            {
                // ignore
            }

            return Path.Combine(Environment.CurrentDirectory, "kingdom_probe.log");
        }

        private static void Log(string line)
        {
            try
            {
                File.AppendAllText(
                    _logPath ?? (_logPath = LogFile()),
                    DateTime.Now.ToString("HH:mm:ss.fff") + " " + line + Environment.NewLine,
                    new UTF8Encoding(false));
            }
            catch
            {
                // ignore：探针不能影响游戏。
            }
        }
    }
}
