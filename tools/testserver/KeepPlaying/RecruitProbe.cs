using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace KeepPlaying
{
    /// <summary>
    /// 测试专用探针（只在测试服务器加载，跑完随 KeepPlaying 一起卸载）：
    ///   · 给原版 RecruitmentCampaignBehavior.CheckRecruiting 挂 prefix/postfix，
    ///     把玩家家族部队进入聚落时的征兵门槛逐项打出来（哪个条件没过、之后人数有没有涨）；
    ///   · 给 EncounterManager.StartSettlementEncounter / EnterSettlementAction.ApplyForParty 挂 prefix，
    ///     看「到村口」和「真的进门」这两步到底有没有发生；
    ///   · 每个游戏小时把这些部队的人数/金币/位置/目标打一行。
    /// 只读（不改游戏状态），用来判断「没触发招人」还是「招了没招到」。
    /// </summary>
    internal static class RecruitProbe
    {
        private static string _logPath;
        private static Clan _playerClan;
        private static int _lastHourKey = int.MinValue;
        private static readonly Dictionary<string, string> _lastState = new Dictionary<string, string>();
        private static readonly List<string> _controlIds = new List<string>();
        private static readonly Dictionary<string, string> _lastFlags = new Dictionary<string, string>();
        private static readonly Dictionary<string, int> _counts = new Dictionary<string, int>();

        private static Clan PlayerClan()
        {
            if (_playerClan != null)
            {
                return _playerClan;
            }

            Clan vanilla = null;
            try
            {
                vanilla = Clan.PlayerClan;
            }
            catch
            {
                vanilla = null;
            }

            // 专用服务器上 Clan.PlayerClan 指向的不一定是真的玩家家族（实测可能落到 player_faction），
            // 所以优先按存档里的 StringId 找（这张存档里玩家家族是 Player）。
            Clan named = Clan.All.FirstOrDefault(c => c != null && c.StringId == "Player");
            _playerClan = named ?? vanilla;

            Log("probe: 玩家家族 = "
                + (_playerClan == null ? "null" : _playerClan.StringId + " / " + SafeName(_playerClan))
                + "（Clan.PlayerClan = " + (vanilla == null ? "null" : vanilla.StringId) + "）");

            return _playerClan;
        }

        internal static void TryInstall()
        {
            try
            {
                Type harmonyType = FindType("HarmonyLib.Harmony");
                Type hmType = FindType("HarmonyLib.HarmonyMethod");
                if (harmonyType == null || hmType == null)
                {
                    Log("probe: 0Harmony/HarmonyMethod 不可用");
                    return;
                }

                object harmony = Activator.CreateInstance(harmonyType, new object[] { "KeepPlaying.RecruitProbe" });
                MethodInfo patch = harmonyType.GetMethod("Patch", new[]
                {
                    typeof(MethodBase), hmType, hmType, hmType, hmType
                });

                PatchStatic(harmony, patch, hmType,
                    typeof(RecruitmentCampaignBehavior).GetMethod("CheckRecruiting", BindingFlags.Instance | BindingFlags.NonPublic),
                    "CheckRecruitingPrefix", "CheckRecruitingPostfix", "CheckRecruiting");

                PatchStatic(harmony, patch, hmType,
                    typeof(EncounterManager).GetMethod("StartSettlementEncounter", BindingFlags.Static | BindingFlags.Public),
                    "StartEncounterPrefix", null, "EncounterManager.StartSettlementEncounter");

                PatchStatic(harmony, patch, hmType,
                    typeof(EnterSettlementAction).GetMethod("ApplyForParty", BindingFlags.Static | BindingFlags.Public, null,
                        new[] { typeof(MobileParty), typeof(Settlement) }, null),
                    "ApplyForPartyPrefix", null, "EnterSettlementAction.ApplyForParty");
            }
            catch (Exception e)
            {
                Log("probe: 安装失败 " + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void PatchStatic(object harmony, MethodInfo patch, Type hmType, MethodInfo target,
            string prefixName, string postfixName, string label)
        {
            if (target == null)
            {
                Log("probe: 找不到 " + label);
                return;
            }

            try
            {
                MethodInfo prefix = prefixName == null
                    ? null
                    : typeof(RecruitProbe).GetMethod(prefixName, BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo postfix = postfixName == null
                    ? null
                    : typeof(RecruitProbe).GetMethod(postfixName, BindingFlags.Static | BindingFlags.NonPublic);

                object hmPrefix = prefix == null ? null : Activator.CreateInstance(hmType, new object[] { prefix });
                object hmPostfix = postfix == null ? null : Activator.CreateInstance(hmType, new object[] { postfix });

                patch.Invoke(harmony, new object[] { target, hmPrefix, hmPostfix, null, null });
                Log("probe: 已挂 " + label);
            }
            catch (Exception e)
            {
                Log("probe: 挂 " + label + " 失败 " + e.GetType().Name + ": " + e.Message);
            }
        }

        private static bool StartEncounterPrefix(MobileParty attackerParty, Settlement settlement)
        {
            try
            {
                Clan clan = PlayerClan();
                if (clan != null && attackerParty != null && attackerParty.ActualClan == clan)
                {
                    Log("[arrive] " + Name(attackerParty) + " 触发了聚落交互 @" + Name(settlement)
                        + " stb=" + attackerParty.ShortTermBehavior
                        + " stt=" + (attackerParty.ShortTermTargetSettlement == null ? "-" : Name(attackerParty.ShortTermTargetSettlement))
                        + " target=" + (attackerParty.TargetSettlement == null ? "-" : Name(attackerParty.TargetSettlement))
                        + " 村里状态=" + DescribeSettlement(settlement));
                }
            }
            catch
            {
                // 探针不能影响原方法
            }

            return true;
        }

        private static bool ApplyForPartyPrefix(MobileParty mobileParty, Settlement settlement)
        {
            try
            {
                Clan clan = PlayerClan();
                if (clan != null && mobileParty != null && mobileParty.ActualClan == clan)
                {
                    Log("[enter] " + Name(mobileParty) + " 进入 " + Name(settlement)
                        + " 人数=" + mobileParty.MemberRoster.TotalManCount + " 村里状态=" + DescribeSettlement(settlement));
                }
            }
            catch
            {
                // 探针不能影响原方法
            }

            return true;
        }

        private static string DescribeSettlement(Settlement settlement)
        {
            if (settlement == null)
            {
                return "-";
            }

            try
            {
                IFaction faction = settlement.MapFaction;
                string state = settlement.IsVillage
                    ? settlement.Village.VillageState.ToString()
                    : "town";
                return (faction == null ? "?" : faction.Name.ToString())
                    + "/" + state
                    + (settlement.IsUnderRaid ? "/RAID" : string.Empty)
                    + (settlement.IsUnderSiege ? "/SIEGE" : string.Empty)
                    + (settlement.Party?.MapEvent == null ? string.Empty : "/MAPEVENT");
            }
            catch
            {
                return "?";
            }
        }

        private static bool CheckRecruitingPrefix(MobileParty mobileParty, Settlement settlement, out int __state)
        {
            __state = 0;
            try
            {
                Clan clan = PlayerClan();
                if (clan == null || mobileParty == null || mobileParty.ActualClan != clan)
                {
                    return true;
                }

                __state = mobileParty.MemberRoster.TotalManCount;

                bool lordParty = mobileParty.IsLordParty;
                bool disbanding = mobileParty.IsDisbanding;
                Hero leader = mobileParty.LeaderHero;
                bool leaderAlive = leader != null && leader.IsAlive;
                bool starving = mobileParty.Party != null && mobileParty.Party.IsStarving;
                int gold = mobileParty.PartyTradeGold;
                float limit10 = leader == null ? -1f : HeroHelper.StartRecruitingMoneyLimit(leader);
                int clanGold = clan.Gold;
                float limit9 = leader == null ? -1f : HeroHelper.StartRecruitingMoneyLimitForClanLeader(leader);
                int men = mobileParty.MemberRoster.TotalManCount;
                int sizeLimit = mobileParty.Party.PartySizeLimit;
                bool wageExceeded = mobileParty.IsWageLimitExceeded();
                bool moneyOk = leaderAlive && (leader == clan.Leader || clanGold > limit9);
                bool pass = lordParty && !disbanding && leaderAlive && !starving
                    && gold > limit10
                    && moneyOk
                    && ((float)men + 0.5f) / sizeLimit <= 1f;

                Log("[recruit] " + Name(mobileParty) + " @ " + Name(settlement)
                    + " lord=" + lordParty + " disband=" + disbanding + " leaderAlive=" + leaderAlive
                    + " starving=" + starving + " gold=" + gold + " limit10=" + limit10.ToString("0")
                    + " clanGold=" + clanGold + " limit9=" + limit9.ToString("0")
                    + " men=" + men + "/" + sizeLimit + " wageExceeded=" + wageExceeded
                    + " => " + (pass ? "PASS" : "BLOCK"));
            }
            catch (Exception e)
            {
                if (LogCount("prefix-error") < 5)
                {
                    Log("[recruit] prefix 异常: " + e.GetType().Name + ": " + e.Message);
                }
            }

            return true;
        }

        private static void CheckRecruitingPostfix(MobileParty mobileParty, Settlement settlement, int __state)
        {
            try
            {
                Clan clan = PlayerClan();
                if (clan == null || mobileParty == null || mobileParty.ActualClan != clan)
                {
                    return;
                }

                int now = mobileParty.MemberRoster.TotalManCount;
                if (now != __state)
                {
                    Log("[recruit] " + Name(mobileParty) + " @ " + Name(settlement)
                        + " 人数 " + __state + " -> " + now);
                }
            }
            catch
            {
                // 探针不能影响原方法
            }
        }

        /// <summary>每个游戏小时打一次状态；行为/所在聚落一有变化就额外记一行。</summary>
        internal static void Tick(Campaign campaign)
        {
            try
            {
                if (campaign == null)
                {
                    return;
                }

                Clan clan = PlayerClan();
                if (clan == null)
                {
                    return;
                }

                int hourKey = (int)CampaignTime.Now.ToHours;
                if (hourKey == _lastHourKey)
                {
                    return;
                }
                _lastHourKey = hourKey;

                foreach (MobileParty party in MobileParty.AllLordParties)
                {
                    if (party == null || party.ActualClan != clan || party.Party == null)
                    {
                        continue;
                    }

                    int men = party.MemberRoster.TotalManCount;
                    int limit = party.Party.PartySizeLimit;
                    string state = Snapshot(party, men, limit);
                    string previous;
                    bool changed = !_lastState.TryGetValue(party.StringId, out previous) || previous != state;
                    _lastState[party.StringId] = state;

                    string flags = party.DefaultBehavior + "/" + party.ShortTermBehavior
                        + "/" + (party.CurrentSettlement == null ? "-" : party.CurrentSettlement.StringId);
                    string lastFlags;
                    if (!_lastFlags.TryGetValue(party.StringId, out lastFlags) || lastFlags != flags)
                    {
                        _lastFlags[party.StringId] = flags;
                        Log("[flags] " + Name(party) + " 行为 " + flags);
                    }

                    if (changed || limit <= 0 || (float)men / limit < 0.9f)
                    {
                        Log("[state] " + state);
                    }
                }

                LogControls(clan);
            }
            catch (Exception e)
            {
                if (LogCount("tick-error") < 5)
                {
                    Log("[state] 异常: " + e.GetType().Name + ": " + e.Message);
                }
            }
        }

        /// <summary>对照组：随便挑 3 支别的家族部队，用来看「是不是整个世界都不动」。</summary>
        private static void LogControls(Clan clan)
        {
            try
            {
                if (_controlIds.Count == 0)
                {
                    foreach (MobileParty party in MobileParty.AllLordParties)
                    {
                        if (party == null || party.Party == null || party.ActualClan == null || party.ActualClan == clan)
                        {
                            continue;
                        }

                        _controlIds.Add(party.StringId);
                        if (_controlIds.Count >= 3)
                        {
                            break;
                        }
                    }
                }

                foreach (string id in _controlIds)
                {
                    MobileParty party = MobileParty.AllLordParties.FirstOrDefault(p => p != null && p.StringId == id);
                    if (party == null || party.Party == null)
                    {
                        continue;
                    }

                    Log("[ctl] " + Snapshot(party, party.MemberRoster.TotalManCount, party.Party.PartySizeLimit));
                }
            }
            catch
            {
                // 对照组只是诊断用
            }
        }

        private static string Snapshot(MobileParty party, int men, int limit)
        {
            string current = party.CurrentSettlement == null ? "-" : Name(party.CurrentSettlement);
            string target = party.TargetSettlement == null ? "-" : Name(party.TargetSettlement);
            string shortTarget = party.ShortTermTargetSettlement == null ? "-" : Name(party.ShortTermTargetSettlement);
            string army = party.Army == null ? "-" : (party.Army.LeaderParty == party ? "leader" : "attached");
            float ratio = limit > 0 ? (float)men / limit : 0f;

            return Name(party)
                + " | pos=" + Pos(party)
                + " moving=" + party.IsMoving + " mode=" + party.PartyMoveMode
                + " men=" + men + "/" + limit + " (" + ratio.ToString("0.00") + ")"
                + " gold=" + party.PartyTradeGold
                + " clanGold=" + (party.ActualClan == null ? 0 : party.ActualClan.Gold)
                + " starving=" + party.Party.IsStarving
                + " wageExceeded=" + party.IsWageLimitExceeded()
                + " cur=" + current + " target=" + target
                + " stb=" + party.ShortTermBehavior + " stt=" + shortTarget
                + " army=" + army
                + " mapEvent=" + (party.MapEvent == null ? "-" : (party.MapEvent.IsSiegeAssault ? "siege" : "battle"))
                + " siege=" + (party.BesiegedSettlement == null ? "-" : Name(party.BesiegedSettlement));
        }

        private static string Pos(MobileParty party)
        {
            try
            {
                Vec2 position = party.Position.ToVec2();
                return position.X.ToString("0.0") + "," + position.Y.ToString("0.0");
            }
            catch
            {
                return "?";
            }
        }

        private static string Name(MobileParty party)
        {
            try
            {
                return party.Name == null ? party.StringId : party.Name.ToString();
            }
            catch
            {
                return party.StringId;
            }
        }

        private static string Name(Settlement settlement)
        {
            try
            {
                return settlement.Name == null ? settlement.StringId : settlement.Name.ToString();
            }
            catch
            {
                return settlement.StringId;
            }
        }

        private static string SafeName(Clan clan)
        {
            try
            {
                return clan.Name == null ? "?" : clan.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }

        private static int LogCount(string key)
        {
            int count;
            _counts.TryGetValue(key, out count);
            _counts[key] = count + 1;
            return count;
        }

        private static Type FindType(string fullName)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly == null)
                {
                    continue;
                }

                Type type = assembly.GetType(fullName, false);
                if (type != null)
                {
                    return type;
                }
            }

            return null;
        }

        private static string LogFile()
        {
            try
            {
                string dir = Environment.GetEnvironmentVariable("KEEPPLAYING_LOG_DIR");
                if (!string.IsNullOrEmpty(dir))
                {
                    return Path.Combine(dir, "recruit_probe.log");
                }
            }
            catch
            {
                // ignore
            }

            return Path.Combine(Environment.CurrentDirectory, "recruit_probe.log");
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
                // ignore
            }
        }
    }
}
