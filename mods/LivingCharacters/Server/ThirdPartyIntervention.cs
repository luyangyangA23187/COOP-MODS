using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace LivingCharacters
{
    /// <summary>仅在服务端改部队行动与 MapEvent 士气；客户端同 DLL 不能重复执行。
    /// 下令前必须过原版 MapEvent.CanPartyJoinBattle；PM 不问会被 ResetUnsuitablePartiesThatWereTargetingThisMapEvent 拉回 Hold。</summary>
    internal static class ThirdPartyIntervention
    {
        /// <summary>PM 原值 45；配置 `ai_third_party_radius` 可调。</summary>
        private const float DefaultRadius = 45f;

        /// <summary>PM 全局扫描 120 支即 break；本仓按半径搜索后另设上限。</summary>
        private const int ScanCap = 240;

        /// <summary>PM 观测半径 30。</summary>
        private const float WatchRadius = 30f;

        /// <summary>重入锁：`MapEventStarted` 有可能在别的处理里被同步触发。</summary>
        private static bool _busy;

        private static readonly HashSet<string> Handled = new HashSet<string>(StringComparer.Ordinal);

        private static bool _installed;
        private static string _lastError = string.Empty;

        /// <summary>PM 每场最多介入 6 支。</summary>
        private static readonly Dictionary<string, int> DoneByBattle =
            new Dictionary<string, int>(StringComparer.Ordinal);

        private static readonly Dictionary<string, Dictionary<string, string>> RolesByBattle =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        /// <summary>Coop 战斗期间时间照走，移动令可能被 AI/其它战斗/军团重组冲掉；订单必须每小时核单、补令并超时结案。</summary>
        private static readonly Dictionary<string, PendingOrder> Pending =
            new Dictionary<string, PendingOrder>(StringComparer.Ordinal);

        private static readonly Dictionary<string, int> WavesLeft =
            new Dictionary<string, int>(StringComparer.Ordinal);

        private const float OrderLifetimeHours = 48f;

        private sealed class PendingOrder
        {
            public MobileParty Party;
            public MobileParty Target;
            public string BattleId;

            public BattleSideEnum ExpectedSide;

            public string HeroName;
            public string Action;
            public PersonalityModifiers.ThirdPartyAction ActionKind;
            public Hero Third;
            public Hero JoinedLeader;
            public Hero Attacker;
            public Hero Defender;
            public float IssuedHour;
            public float DeadlineHour;
            public int Retries;
        }

        private static int _battles;
        private static int _skippedBusy;
        private static int _skippedNoParty;
        private static int _skippedPlayerBattle;
        private static int _scanned;
        private static int _skippedPlayer;
        private static int _watch;
        private static int _flee;
        private static int _cannotJoin;
        private static int _executed;
        private static int _totalExecuted;
        private static int _entered;
        private static int _endedProbe;
        private static int _arrived;
        private static int _fizzled;
        private static int _reissued;
        private static long _heartbeatBucket = -1;

        public static bool Ready
        {
            get
            {
                return Config.Current.Enable && Config.Current.AiEnable
                    && Config.Current.AiThirdParty && Env.IsServer;
            }
        }

        public static int TotalExecuted
        {
            get { return _totalExecuted; }
        }

        internal static void ResetSession()
        {
            // 不在旧战役对象上补令或撤令；只丢弃跨会话运行状态，Harmony 补丁保持安装。
            Pending.Clear();
            Handled.Clear();
            DoneByBattle.Clear();
            RolesByBattle.Clear();
            WavesLeft.Clear();
            _busy = false;
            _battles = 0;
            _skippedBusy = 0;
            _skippedNoParty = 0;
            _skippedPlayerBattle = 0;
            _scanned = 0;
            _skippedPlayer = 0;
            _watch = 0;
            _flee = 0;
            _cannotJoin = 0;
            _executed = 0;
            _entered = 0;
            _endedProbe = 0;
            _arrived = 0;
            _fizzled = 0;
            _reissued = 0;
            _heartbeatBucket = -1;
        }


        /// <summary>装触发口：主口 Harmony 后置 `MapEvent.Initialize`，兜底口 `CampaignEvents.MapEventStarted`，用 <see cref="BattleId"/> 去重。
        /// 两个都留：`Initialize` 末尾本来就会派发那个事件（`MapEvent.cs:852`），但读档恢复的进行中战斗不会再 `Initialize`。</summary>
        public static bool Install()
        {
            if (_installed)
            {
                return true;
            }
            if (!Ready)
            {
                _lastError = "ai_third_party = false";
                Log.Info("[tp] 第三方介入已关闭（ai_third_party）");
                return false;
            }

            try
            {
                Type type = typeof(MapEvent);
                // 不能用 `CoopReflect.Method(type, "Initialize")`：它会先找到基类 `MBObjectBase.Initialize()`，Harmony 会拒绝。
                // 这里按「名字 + 第 1、2 个参数是 PartyBase」精确定位那个 internal 的 4 参重载。
                MethodInfo target = FindInitialize(type);
                if (target == null)
                {
                    _lastError = "MapEvent.Initialize(PartyBase,PartyBase,...) not found";
                    Log.Warn("[tp] 装不上：" + _lastError);
                    return false;
                }
                MethodInfo postfix = typeof(ThirdPartyIntervention).GetMethod(
                    nameof(InitializePostfix), BindingFlags.Static | BindingFlags.NonPublic);
                HarmonyHandle harmony = HarmonyHost.Create("LivingCharacters.ThirdPartyIntervention");
                if (postfix == null || harmony == null)
                {
                    _lastError = "harmony/postfix not ready";
                    Log.Warn("[tp] 装不上：" + _lastError);
                    return false;
                }

                if (!harmony.Patch(target, postfix: postfix))
                {
                    _lastError = "Harmony.Patch returned false";
                    Log.Warn("[tp] 装不上：" + _lastError);
                    return false;
                }
                _installed = true;
                _lastError = string.Empty;
                Log.Info("[tp] 已挂 tp -> MapEvent." + target.Name + "(" + ParameterList(target) + ")"
                    + " 半径=" + Config.Current.AiThirdPartyRadius.ToString("0", CultureInfo.InvariantCulture)
                    + " 每场上限=" + Config.Current.AiThirdPartyMax
                    + " 事件=" + (Config.Current.AiThirdPartyEvents ? "on" : "off")
                    + " 士气=" + (Config.Current.AiThirdPartyMorale ? "on" : "off")
                    + " 玩家判定=" + PlayerProbeStatus);
                if (PlayerProbeStatus != "coop")
                {
                    Log.Warn("[tp] 没解析到 Coop 的 MobilePartyExtensions.IsPlayerParty，"
                        + "玩家部队保护退回 MainHero/PlayerClan 兜底 —— 专用服务器上这条对真人基本不成立");
                }
                return true;
            }
            catch (Exception e)
            {
                _lastError = e.GetType().Name + ": " + e.Message;
                Log.Error("[tp] 安装失败", e);
                return false;
            }
        }

        /// <summary>找 `MapEvent.Initialize(PartyBase, PartyBase, MapEventComponent, BattleTypes)`，不引用它的两个可选参数类型。</summary>
        private static MethodInfo FindInitialize(Type type)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            MethodInfo[] methods = type.GetMethods(flags);
            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo m = methods[i];
                if (!string.Equals(m.Name, "Initialize", StringComparison.Ordinal))
                {
                    continue;
                }
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length < 2
                    || ps[0].ParameterType != typeof(PartyBase)
                    || ps[1].ParameterType != typeof(PartyBase))
                {
                    continue;
                }
                if (m.DeclaringType != type)
                {
                    continue;
                }
                return m;
            }
            return null;
        }

        private static string ParameterList(MethodBase method)
        {
            ParameterInfo[] ps = method.GetParameters();
            string text = string.Empty;
            for (int i = 0; i < ps.Length; i++)
            {
                if (i > 0)
                {
                    text += ", ";
                }
                text += ps[i].ParameterType.Name;
            }
            return text;
        }

        public static string LastError
        {
            get { return _lastError; }
        }

        private static void InitializePostfix(MapEvent __instance, PartyBase attackerParty, PartyBase defenderParty)
        {
            Handle(__instance, "Initialize");
        }

        public static void OnMapEventStarted(MapEvent battle, PartyBase attackerParty, PartyBase defenderParty)
        {
            Handle(battle, "MapEventStarted");
        }

        private static void Handle(MapEvent battle, string via)
        {
            if (battle == null || !Ready)
            {
                return;
            }
            if (_busy)
            {
                _skippedBusy++;
                return;
            }

            string battleId;
            try
            {
                battleId = BattleId(battle);
                if (!Handled.Add(battleId))
                {
                    return;
                }
                int waves = Config.Current.AiThirdPartyWaves;
                WavesLeft[battleId] = waves > 0 ? waves : 0;
            }
            catch
            {
                return;
            }

            _busy = true;
            try
            {
                if (_entered < 5)
                {
                    _entered++;
                    Log.Info("[tp] 收到战斗开场 #" + _entered + " via=" + via + " " + battleId);
                }
                Run(battle);
            }
            catch (Exception e)
            {
                // `Handled` 必须在 `Run` 成功后才落账，否则 `Run` 抛异常后这场永久跳过（兜底事件口也会被 `Handled.Add` 挡住）。
                Handled.Remove(battleId);
                WavesLeft.Remove(battleId);
                Log.Error("[tp] 第三方介入失败", e);
            }
            finally
            {
                _busy = false;
            }
        }

        public static void OnMapEventEnded(MapEvent battle)
        {
            if (battle == null)
            {
                return;
            }
            try
            {
                string id = BattleId(battle);

                if (_endedProbe < 3)
                {
                    _endedProbe++;
                    Log.Info("[tp] 诊断 战斗结束 " + id + " 类型=" + TypeName(battle)
                        + " 曾收到开场=" + (Handled.Contains(id) ? "是" : "否")
                        + " 累计开场=" + _entered + " 累计介入=" + _totalExecuted);
                }

                Dictionary<string, string> roles;
                if (Config.Current.DebugLog && RolesByBattle.TryGetValue(id, out roles) && roles.Count > 0)
                {
                    string line = string.Empty;
                    foreach (KeyValuePair<string, string> pair in roles)
                    {
                        if (line.Length > 0)
                        {
                            line += ", ";
                        }
                        line += pair.Key + "=" + pair.Value;
                    }
                    Log.Info("[tp] 战斗 " + id + " 角色：" + line);
                }

                DoneByBattle.Remove(id);
                RolesByBattle.Remove(id);
                Handled.Remove(id);
                WavesLeft.Remove(id);
                CloseOrders(id);
            }
            catch
            {
                // ignore
            }
        }


        private static void Remember(MobileParty party, MobileParty target, string battleId,
            Hero third, PersonalityModifiers.ThirdPartyDecision decision, BattleSideEnum side,
            Hero joinedLeader, Hero attacker, Hero defender)
        {
            try
            {
                float now = (float)CampaignTime.Now.ToHours;
                Pending[PartyId(party)] = new PendingOrder
                {
                    Party = party,
                    Target = target,
                    BattleId = battleId,
                    ExpectedSide = side,
                    HeroName = Name(third),
                    Action = PersonalityModifiers.ActionName(decision.Action),
                    ActionKind = decision.Action,
                    Third = third,
                    JoinedLeader = joinedLeader,
                    Attacker = attacker,
                    Defender = defender,
                    IssuedHour = now,
                    DeadlineHour = now + OrderLifetimeHours
                };
            }
            catch (Exception e)
            {
                Log.Warn("[tp] 记订单失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        public static void OnPartyAddedToMapEvent(PartyBase partyBase)
        {
            if (!Ready || partyBase == null)
            {
                return;
            }
            try
            {
                MobileParty party = partyBase.MobileParty;
                if (party == null)
                {
                    return;
                }

                MapEvent battle = party.MapEvent;
                if (battle == null)
                {
                    return;
                }
                string battleId = BattleId(battle);

                PendingOrder order;
                if (Pending.TryGetValue(PartyId(party), out order))
                {
                    Pending.Remove(PartyId(party));
                    if (string.Equals(order.BattleId, battleId, StringComparison.Ordinal))
                    {
                        CompleteArrival(order, party, battle, false);
                    }
                    else
                    {
                        Log.Info("[tp] 走偏 " + order.HeroName + " 去打了另一场 " + battleId
                            + "（本来要去 " + order.BattleId + "）");
                    }
                }

                MaybeWave(battle);
            }
            catch (Exception e)
            {
                Log.Error("[tp] 应验判定失败", e);
            }
        }

        /// <summary>只能在实际入场且站队正确后结算背刺与播报；走偏、超时或战斗结束不能结算。</summary>
        private static void CompleteArrival(PendingOrder order, MobileParty party,
            MapEvent battle, bool viaProbe)
        {
            _arrived++;
            float now = (float)CampaignTime.Now.ToHours;
            BattleSideEnum actualSide;
            bool wrong;
            try
            {
                actualSide = party.Party.Side;
                wrong = actualSide != order.ExpectedSide;
            }
            catch
            {
                actualSide = BattleSideEnum.None;
                wrong = true;
            }

            string actual = SideName(actualSide);
            Log.Info("[tp] 应验" + (viaProbe ? "(核单) " : " ") + order.HeroName
                + " 已杀进战场 " + order.BattleId
                + "（" + order.Action + "，期望站 " + SideName(order.ExpectedSide)
                + "，实际 " + actual + (wrong ? " ← 站错了！" : string.Empty)
                + "，路上 " + F(Math.Max(0f, now - order.IssuedHour))
                + " 游戏小时，补令 " + order.Retries + " 次）");
            if (wrong)
            {
                Log.Warn("[tp] 站队不符 " + order.HeroName + " 期望="
                    + SideName(order.ExpectedSide) + " 实际=" + actual
                    + "；不结算背刺、不播报（检查追击目标或原版加入规则）");
                return;
            }

            if (order.ActionKind == PersonalityModifiers.ThirdPartyAction.Betray)
            {
                ApplyBetrayMorale(order, battle);
            }
            AnnounceArrival(order);
            if (order.ActionKind == PersonalityModifiers.ThirdPartyAction.Betray)
            {
                PersonalityModifiers.ThirdPartyDecision decision = new PersonalityModifiers.ThirdPartyDecision
                {
                    Action = PersonalityModifiers.ThirdPartyAction.Betray,
                    Reason = "背刺倒戈"
                };
                RecordMemory(order.Third, decision, order.ExpectedSide,
                    order.JoinedLeader, order.Attacker, order.Defender);
            }
        }

        /// <summary>PM 的 −12 / −15 保留原值，但改为确认背刺者实际站入预期阵营后才生效。</summary>
        private static void ApplyBetrayMorale(PendingOrder order, MapEvent battle)
        {
            if (!Config.Current.AiThirdPartyMorale || battle == null)
            {
                return;
            }
            try
            {
                MapEventSide joined = battle.GetMapEventSide(order.ExpectedSide);
                BattleSideEnum betrayedSide = order.ExpectedSide == BattleSideEnum.Attacker
                    ? BattleSideEnum.Defender : BattleSideEnum.Attacker;
                MapEventSide betrayed = battle.GetMapEventSide(betrayedSide);
                ApplyMorale(joined, MoraleDelta(PersonalityModifiers.ThirdPartyAction.Betray));
                ApplyMorale(betrayed, -15f);
            }
            catch (Exception e)
            {
                Log.Warn("[tp] 背刺到场士气结算失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>仅实际到场且站队正确才播报；间谍没有完整渗透机制，不播。</summary>
        private static void AnnounceArrival(PendingOrder order)
        {
            string thirdId = Id(order.Third);
            if (string.IsNullOrEmpty(thirdId))
            {
                return;
            }
            Hero other = order.ExpectedSide == BattleSideEnum.Attacker ? order.Defender : order.Attacker;
            switch (order.ActionKind)
            {
                case PersonalityModifiers.ThirdPartyAction.Reinforce:
                    ActionBroadcast.PublishIds("tp_reinforce", thirdId, Id(order.JoinedLeader));
                    break;
                case PersonalityModifiers.ThirdPartyAction.Chivalry:
                    ActionBroadcast.PublishIds("tp_chivalry", thirdId, Id(order.JoinedLeader));
                    break;
                case PersonalityModifiers.ThirdPartyAction.Revenge:
                    ActionBroadcast.PublishIds("tp_revenge", thirdId, Id(other));
                    break;
                case PersonalityModifiers.ThirdPartyAction.Betray:
                    ActionBroadcast.PublishIds("tp_betray", thirdId, Id(other), Id(order.JoinedLeader));
                    break;
                case PersonalityModifiers.ThirdPartyAction.Loot:
                    ActionBroadcast.PublishIds("tp_loot", thirdId, Id(order.JoinedLeader));
                    break;
                case PersonalityModifiers.ThirdPartyAction.Spy:
                    break;
            }
        }

        /// <summary>第二波补扫：默认 1 波，PM 为 0；仍受 ai_third_party_max/waves 限制。</summary>
        private static void MaybeWave(MapEvent battle)
        {
            if (_busy || battle == null)
            {
                return;
            }
            string battleId;
            int left;
            try
            {
                battleId = BattleId(battle);
                if (!WavesLeft.TryGetValue(battleId, out left) || left <= 0)
                {
                    return;
                }
                int done;
                DoneByBattle.TryGetValue(battleId, out done);
                int limit = Config.Current.AiThirdPartyMax;
                if (limit <= 0)
                {
                    limit = 6;
                }
                if (done >= limit)
                {
                    WavesLeft[battleId] = 0;
                    return;
                }
                WavesLeft[battleId] = left - 1;
            }
            catch
            {
                return;
            }

            _busy = true;
            try
            {
                Log.Info("[tp] 第二波 " + battleId + "（战斗还在打，附近再判一次；本场剩余波次 " + (left - 1) + "）");
                Run(battle);
            }
            catch (Exception e)
            {
                Log.Error("[tp] 第二波失败", e);
            }
            finally
            {
                _busy = false;
            }
        }

        public static void OnHourlyTick()
        {
            if (!Ready || Pending.Count == 0)
            {
                return;
            }

            try
            {
                float now = (float)CampaignTime.Now.ToHours;
                List<string> drop = null;

                foreach (KeyValuePair<string, PendingOrder> pair in Pending)
                {
                    PendingOrder order = pair.Value;
                    MobileParty party;
                    try
                    {
                        party = order.Party;
                        if (party == null || !party.IsActive)
                        {
                            (drop ?? (drop = new List<string>())).Add(pair.Key);
                            continue;
                        }

                        MapEvent battle = party.MapEvent;
                        if (battle != null)
                        {
                            if (string.Equals(BattleId(battle), order.BattleId, StringComparison.Ordinal))
                            {
                                CompleteArrival(order, party, battle, true);
                            }
                            else
                            {
                                Log.Info("[tp] 走偏 " + order.HeroName + " 去打了另一场（" + BattleId(battle) + "）");
                            }
                            (drop ?? (drop = new List<string>())).Add(pair.Key);
                            continue;
                        }

                        if (now >= order.DeadlineHour)
                        {
                            _fizzled++;
                            Log.Info("[tp] 夭折 " + order.HeroName + " 没能赶到 " + order.BattleId
                                + "（" + F(now - order.IssuedHour) + " 游戏小时，补令 " + order.Retries + " 次）");
                            ReleaseOrder(order);
                            (drop ?? (drop = new List<string>())).Add(pair.Key);
                            continue;
                        }

                        bool stillGoing;
                        try
                        {
                            stillGoing = party.TargetParty == order.Target
                                && party.DefaultBehavior == AiBehavior.EngageParty;
                        }
                        catch
                        {
                            stillGoing = false;
                        }
                        // 目标销毁后原版会 SetMoveModeHold；必须要求目标存活，避免每小时对销毁对象重复下单。
                        if (!stillGoing && order.Target != null && order.Target.IsActive && order.Retries < 2)
                        {
                            try
                            {
                                party.SetMoveEngageParty(order.Target, MobileParty.NavigationType.Default);
                                order.Retries++;
                                _reissued++;
                                Log.Info("[tp] 补令 " + order.HeroName
                                    + " 重新去 " + order.BattleId + "（第 " + order.Retries
                                    + " 次：原来的移动令被 AI / 军团换掉了）");
                            }
                            catch (Exception e)
                            {
                                Log.Warn("[tp] 补令失败：" + e.GetType().Name + ": " + e.Message);
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        Log.Warn("[tp] 核单出错：" + e.GetType().Name + ": " + e.Message);
                        (drop ?? (drop = new List<string>())).Add(pair.Key);
                    }
                }

                if (drop != null)
                {
                    for (int i = 0; i < drop.Count; i++)
                    {
                        Pending.Remove(drop[i]);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[tp] 核单失败", e);
            }
        }

        private static void CloseOrders(string battleId)
        {
            List<string> drop = null;
            int left = 0;
            foreach (KeyValuePair<string, PendingOrder> pair in Pending)
            {
                if (!string.Equals(pair.Value.BattleId, battleId, StringComparison.Ordinal))
                {
                    continue;
                }
                left++;
                // 收单的同时必须撤掉还挂着的移动令：只删字典的话部队会带着 `DefaultBehavior=EngageParty` + `TargetParty=旧目标` 继续行军，
                // 追出新的遭遇战（原版只在「目标无法加入」时替我们 SetMoveModeHold）。
                ReleaseOrder(pair.Value);
                (drop ?? (drop = new List<string>())).Add(pair.Key);
            }
            if (drop != null)
            {
                for (int i = 0; i < drop.Count; i++)
                {
                    Pending.Remove(drop[i]);
                }
            }
            if (left > 0)
            {
                Log.Info("[tp] 战斗 " + battleId + " 结束时还有 " + left + " 支在赶路（没赶上）");
            }
        }

        /// <summary>收掉「没赶上 / 已结束」的订单时撤掉还挂着的追击令；只在它还在追我们当初指定的那个目标时撤，AI 已换令就不该打断。</summary>
        private static void ReleaseOrder(PendingOrder order)
        {
            if (order == null || order.Party == null)
            {
                return;
            }
            try
            {
                MobileParty party = order.Party;
                if (!party.IsActive)
                {
                    return;
                }
                bool stillChasing;
                try
                {
                    stillChasing = party.TargetParty == order.Target
                        && party.DefaultBehavior == AiBehavior.EngageParty;
                }
                catch
                {
                    stillChasing = false;
                }
                if (!stillChasing)
                {
                    return;
                }
                party.SetMoveModeHold();
                Log.Info("[tp] 撤令 " + order.HeroName + "（这场已经不打了，不再追 "
                    + Name(order.Target == null ? null : order.Target.LeaderHero) + "）");
            }
            catch (Exception e)
            {
                Log.Warn("[tp] 撤令失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void Run(MapEvent battle)
        {
            _battles++;
            Heartbeat();

            MapEventSide attackerSide = battle.AttackerSide;
            MapEventSide defenderSide = battle.DefenderSide;
            MobileParty attackerParty = MobilePartyOf(attackerSide);
            MobileParty defenderParty = MobilePartyOf(defenderSide);
            Hero attacker = attackerSide == null || attackerSide.LeaderParty == null
                ? null : attackerSide.LeaderParty.LeaderHero;
            Hero defender = defenderSide == null || defenderSide.LeaderParty == null
                ? null : defenderSide.LeaderParty.LeaderHero;

            if (attacker == null || defender == null || attackerParty == null || defenderParty == null)
            {
                _skippedNoParty++;
                if (Config.Current.DebugLog)
                {
                    Log.Info("[tp] 跳过 " + BattleId(battle) + " 类型=" + TypeName(battle)
                        + "：有一方没有「队长部队」（村庄/城镇/围城这种），第三方没有该站哪边的问题");
                }
                return;
            }
            if (attacker == defender)
            {
                _skippedNoParty++;
                return;
            }

            bool playerBattle = IsPlayerBattle(battle);
            if (playerBattle && Config.Current.AiThirdPartySkipPlayerBattle)
            {
                _skippedPlayerBattle++;
                return;
            }

            string battleId = BattleId(battle);
            int done;
            DoneByBattle.TryGetValue(battleId, out done);
            int limit = Config.Current.AiThirdPartyMax;
            if (limit <= 0)
            {
                limit = 6;
            }
            if (done >= limit)
            {
                return;
            }

            float radius = Config.Current.AiThirdPartyRadius;
            if (radius <= 0f)
            {
                radius = DefaultRadius;
            }

            Vec2 position = battle.Position.ToVec2();
            int scannedHere = 0;
            int candidatesHere = 0;
            int executedHere = 0;
            int watchHere = 0;
            int fleeHere = 0;
            int cannotJoinHere = 0;

            LocatableSearchData<MobileParty> data =
                MobileParty.StartFindingLocatablesAroundPosition(position, radius);
            for (MobileParty party = MobileParty.FindNextLocatable(ref data); party != null;
                 party = MobileParty.FindNextLocatable(ref data))
            {
                if (scannedHere++ >= ScanCap)
                {
                    break;
                }
                if (party == attackerParty || party == defenderParty)
                {
                    continue;
                }
                if (!party.IsActive || party.MapEvent != null || party.CurrentSettlement != null)
                {
                    continue;
                }
                // 在飞订单尚未应验，第二波不能对同一部队重复结算或重置期限。
                if (Pending.ContainsKey(PartyId(party)))
                {
                    continue;
                }
                Hero third = party.LeaderHero;
                if (third == null || third.IsDead || third == attacker || third == defender)
                {
                    continue;
                }
                if (party.IsMainParty)
                {
                    _skippedPlayer++;
                    continue;
                }
                // 军团成员听军团长指挥，不单独下命令（和 PersonalityDrivePatch 一致）。
                if (party.Army != null && party.Army.LeaderParty != party)
                {
                    continue;
                }
                if (party.IsDisbanding)
                {
                    continue;
                }
                // 玩家的部队绝不能被 AI 拉走。
                if (IsPlayerOwned(party))
                {
                    _skippedPlayer++;
                    continue;
                }

                PersonalityModifiers.ThirdPartyDecision decision = Decide(battleId, party, third, attacker, defender);
                candidatesHere++;

                if (decision.Action == PersonalityModifiers.ThirdPartyAction.Watch
                    || decision.Action == PersonalityModifiers.ThirdPartyAction.Flee)
                {
                    bool fleeing = decision.Action == PersonalityModifiers.ThirdPartyAction.Flee;
                    if (fleeing)
                    {
                        _flee++;
                        if (Config.Current.DebugLog)
                        {
                            Log.Info("[tp] 绕道 " + Name(third) + "（" + decision.Reason + "）");
                        }
                    }
                    else
                    {
                        _watch++;
                    }
                    if (Distance(party, position) <= WatchRadius)
                    {
                        if (fleeing)
                        {
                            fleeHere++;
                        }
                        else
                        {
                            watchHere++;
                        }
                        SetRole(battleId, third, fleeing ? "flee" : "observer");
                    }
                    continue;
                }

                // 原版站队规则：与「要加入的那一方所有人」都不交战，且与「对面所有人」都交战。
                BattleSideEnum side = decision.JoinSide == PersonalityModifiers.ThirdPartySide.Attacker
                    ? BattleSideEnum.Attacker
                    : BattleSideEnum.Defender;
                bool canJoin;
                try
                {
                    canJoin = battle.CanPartyJoinBattle(party.Party, side);
                }
                catch
                {
                    canJoin = false;
                }
                if (!canJoin)
                {
                    cannotJoinHere++;
                    if (AiLog.Allow("tp无法站队|" + Id(third)))
                    {
                        Log.Info("[tp] 无法站队 " + Name(third) + " 想「"
                            + PersonalityModifiers.ActionName(decision.Action) + "」站"
                            + SideName(side) + "，但原版不让（对加入方有交战 / 对敌方不交战）");
                    }
                    continue;
                }

                if (!Execute(battle, battleId, party, third, decision, side, attacker, defender))
                {
                    continue;
                }

                executedHere++;
                done++;
                DoneByBattle[battleId] = done;
                _executed++;
                _totalExecuted++;
                // 记账表不能无限涨（MapEventEnded 没触发时兜一层）；`Handled`/`WavesLeft` 也必须一起清，否则没有出口。
                if (DoneByBattle.Count > 2000)
                {
                    DoneByBattle.Clear();
                    RolesByBattle.Clear();
                    Handled.Clear();
                    WavesLeft.Clear();
                }
                if (done >= limit)
                {
                    break;
                }
            }

            _scanned += scannedHere;
            if (executedHere > 0 || watchHere > 0 || fleeHere > 0 || cannotJoinHere > 0
                || Config.Current.DebugLog)
            {
                Log.Info("[tp] 战斗 " + battleId + " " + Name(attacker) + " vs " + Name(defender)
                    + " 扫描=" + scannedHere + " 候选=" + candidatesHere + " 介入=" + executedHere
                    + " 观望=" + watchHere + " 绕道=" + fleeHere + " 无法站队=" + cannotJoinHere
                    + (playerBattle ? "（玩家参战）" : string.Empty));
            }
        }


        public static void DryRun(Hero attacker, Hero defender, int max)
        {
            if (!Ready || attacker == null || defender == null)
            {
                Log.Info("[tp] 干跑跳过（未开启或没有可用的攻守双方）");
                return;
            }

            int done = 0;
            int scanned = 0;
            try
            {
                foreach (MobileParty party in MobileParty.All)
                {
                    if (party == null || party.LeaderHero == null || party.IsMainParty)
                    {
                        continue;
                    }
                    scanned++;
                    if (done >= max)
                    {
                        continue;
                    }
                    Hero third = party.LeaderHero;
                    if (third == attacker || third == defender || third.IsDead)
                    {
                        continue;
                    }

                    PersonalityModifiers.ThirdPartyDecision decision =
                        Decide("selftest", party, third, attacker, defender);
                    done++;
                    Log.Info("[tp] 干跑 " + Name(third)
                        + " → " + PersonalityModifiers.ActionName(decision.Action)
                        + (decision.JoinsSide ? "/" + decision.JoinSide : string.Empty)
                        + "（" + decision.Reason + "）"
                        + " 帮过攻方=" + MemoryStore.Instance.HasHelp(third, attacker)
                        + " 帮过守方=" + MemoryStore.Instance.HasHelp(third, defender)
                        + " 攻方害过=" + MemoryStore.Instance.HasHarm(third, attacker)
                        + " 守方害过=" + MemoryStore.Instance.HasHarm(third, defender));
                }
                Log.Info("[tp] 干跑结束：地图上 " + scanned + " 支有首领的部队，判了 " + done + " 支");
            }
            catch (Exception e)
            {
                Log.Error("[tp] 干跑失败", e);
            }
        }

        private static PersonalityModifiers.ThirdPartyDecision Decide(string battleId, MobileParty party,
            Hero third, Hero attacker, Hero defender)
        {
            PersonalityVector v = PersonalityCalculator.Compute(third);
            string tag = Id(third);

            PersonalityModifiers.ThirdPartyInputs inputs = new PersonalityModifiers.ThirdPartyInputs();
            inputs.Vector = v;
            inputs.Valor = TraitLevel(third, DefaultTraits.Valor);
            inputs.Honor = TraitLevel(third, DefaultTraits.Honor);
            inputs.Generosity = TraitLevel(third, DefaultTraits.Generosity);
            inputs.Mercy = TraitLevel(third, DefaultTraits.Mercy);

            inputs.Traitor = PersonalityTraits.HasTag(tag, "pm_traitor");
            inputs.Spymaster = PersonalityTraits.HasTag(tag, "pm_spymaster");
            inputs.Chivalrous = PersonalityTraits.HasTag(tag, "pm_chivalrous");
            inputs.Vengeful = PersonalityTraits.HasTag(tag, "pm_vengeful");
            inputs.Coward = PersonalityTraits.HasTag(tag, "pm_coward");
            inputs.Ruthless = PersonalityTraits.HasTag(tag, "pm_ruthless");
            inputs.Schemer = PersonalityTraits.HasTag(tag, "pm_schemer");
            inputs.Grateful = PersonalityTraits.HasTag(tag, "pm_grateful");
            inputs.Heroic = PersonalityTraits.HasTag(tag, "pm_heroic");

            // 恩怨记录：PM 用的是「有没有这条记录」，我们用衰减后的强度（≥0.15 才算）。
            inputs.HelpedByAttacker = MemoryStore.Instance.HasHelp(third, attacker);
            inputs.HelpedByDefender = MemoryStore.Instance.HasHelp(third, defender);
            inputs.HarmedByAttacker = MemoryStore.Instance.HasHarm(third, attacker);
            inputs.HarmedByDefender = MemoryStore.Instance.HasHarm(third, defender);
            inputs.AffinityToAttacker = MemoryStore.Instance.GetImpression(third, attacker).Affinity;
            inputs.AffinityToDefender = MemoryStore.Instance.GetImpression(third, defender).Affinity;

            return PersonalityModifiers.DecideThirdParty(inputs, Roller(battleId, PartyId(party)));
        }

        /// <summary>确定性伪随机：同一场战斗里同一支部队每次判都是同一串数，且不扰动 `MBRandom` 全局流。</summary>
        private static Func<float> Roller(string battleId, string partyId)
        {
            int step = 0;
            string seed = battleId + "|" + partyId;
            return delegate
            {
                int index = step++;
                uint h = 2166136261u;
                for (int i = 0; i < seed.Length; i++)
                {
                    h ^= seed[i];
                    h *= 16777619u;
                }
                h ^= (uint)(index * 2654435761u);
                h *= 16777619u;
                h ^= h >> 13;
                h *= 2654435761u;
                h ^= h >> 15;
                return (h & 0x00FFFFFFu) / 16777216f;
            };
        }


        private static bool Execute(MapEvent battle, string battleId, MobileParty party, Hero third,
            PersonalityModifiers.ThirdPartyDecision decision, BattleSideEnum side,
            Hero attacker, Hero defender)
        {
            MapEventSide joinedSide;
            MapEventSide enemySideRef;
            BattleSideEnum enemySide = side == BattleSideEnum.Attacker
                ? BattleSideEnum.Defender : BattleSideEnum.Attacker;
            try
            {
                joinedSide = battle.GetMapEventSide(side);
                enemySideRef = battle.GetMapEventSide(enemySide);
            }
            catch
            {
                return false;
            }

            // 原版 EncounterManager.StartPartyEncounter:79-88 / StartBattleAction.Apply:25-30：与被追者同阵营就站同侧，跨阵营就站对面。
            // 因此必须追「对面」队长；追「想加入方」只在同王国碰巧正确，同盟/中立/跨王国会分错边。
            MobileParty target = MobilePartyOf(enemySideRef);
            if (target == null)
            {
                return false;
            }

            try
            {
                party.SetMoveEngageParty(target, MobileParty.NavigationType.Default);
            }
            catch (Exception e)
            {
                Log.Warn("[tp] SetMoveEngageParty 失败：" + e.GetType().Name + ": " + e.Message);
                return false;
            }
            Hero joinedLeader = LeaderOf(joinedSide);
            Remember(party, target, battleId, third, decision, side, joinedLeader, attacker, defender);

            // 非背刺仍沿用 PM 的下令时结算；背刺的士气与记忆统一等 CompleteArrival 确认到场。
            PersonalityHooks.ApplyPersonalityStance(party, third);

            if (Config.Current.AiThirdPartyMorale
                && decision.Action != PersonalityModifiers.ThirdPartyAction.Betray)
            {
                float delta = MoraleDelta(decision.Action);
                if (Math.Abs(delta) > 0.001f)
                {
                    ApplyMorale(joinedSide, delta);
                }
            }

            SetRole(battleId, third, RoleName(decision.Action));

            string joinedName = joinedLeader != null ? Name(joinedLeader) : SideName(side);
            Log.Info("[tp] " + Name(third) + " → " + PersonalityModifiers.ActionName(decision.Action)
                + "（" + decision.Reason + "）站 " + SideName(side) + "：" + joinedName
                + "  vs  " + Name(side == BattleSideEnum.Attacker ? defender : attacker)
                + " 距离=" + F(Distance(party, battle.Position.ToVec2())));

            if (decision.Action != PersonalityModifiers.ThirdPartyAction.Betray)
            {
                RecordMemory(third, decision, side, joinedLeader, attacker, defender);
            }
            return true;
        }

        /// <summary>PM 的士气增减表（`ExecuteIntervention` 里的 delta）。</summary>
        private static float MoraleDelta(PersonalityModifiers.ThirdPartyAction action)
        {
            switch (action)
            {
                case PersonalityModifiers.ThirdPartyAction.Reinforce: return 8f;
                case PersonalityModifiers.ThirdPartyAction.Chivalry: return 10f;
                case PersonalityModifiers.ThirdPartyAction.Revenge: return 6f;
                case PersonalityModifiers.ThirdPartyAction.Betray: return -12f;
                case PersonalityModifiers.ThirdPartyAction.Spy: return 3f;
                case PersonalityModifiers.ThirdPartyAction.Loot: return -5f;
                default: return 0f;
            }
        }

        private static void ApplyMorale(MapEventSide side, float delta)
        {
            if (side == null || Math.Abs(delta) < 0.001f)
            {
                return;
            }
            try
            {
                var parties = side.Parties;
                for (int i = 0; i < parties.Count; i++)
                {
                    PartyBase unit = parties[i] == null ? null : parties[i].Party;
                    MobileParty mobile = unit == null ? null : unit.MobileParty;
                    if (mobile != null)
                    {
                        mobile.RecentEventsMorale += delta;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("[tp] 改士气失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static string RoleName(PersonalityModifiers.ThirdPartyAction action)
        {
            switch (action)
            {
                case PersonalityModifiers.ThirdPartyAction.Betray: return "betrayer";
                case PersonalityModifiers.ThirdPartyAction.Revenge: return "revenge";
                case PersonalityModifiers.ThirdPartyAction.Spy: return "spy";
                case PersonalityModifiers.ThirdPartyAction.Loot: return "looter";
                default: return "reinforcer";
            }
        }


        /// <summary>记忆方向同 raid：Observer 是被影响方，Subject 是第三方。</summary>
        private static void RecordMemory(Hero third, PersonalityModifiers.ThirdPartyDecision decision,
            BattleSideEnum side, Hero joinedLeader, Hero attacker, Hero defender)
        {
            if (!Config.Current.AiThirdPartyEvents || !Config.Current.MemoryEnable)
            {
                return;
            }

            Hero affected;
            Hero other = side == BattleSideEnum.Attacker ? defender : attacker;
            string kind;
            float valence;
            float salience;
            string summary;

            switch (decision.Action)
            {
                case PersonalityModifiers.ThirdPartyAction.Reinforce:
                    affected = joinedLeader;
                    kind = "tp_reinforce";
                    valence = 0.4f;
                    salience = 0.6f;
                    summary = Name(third) + " 率军赶来增援。";
                    break;
                case PersonalityModifiers.ThirdPartyAction.Chivalry:
                    affected = joinedLeader;
                    kind = "tp_chivalry";
                    valence = 0.5f;
                    salience = 0.6f;
                    summary = Name(third) + " 路见不平，率部驰援。";
                    break;
                case PersonalityModifiers.ThirdPartyAction.Revenge:
                    // 被复仇的是对面那个仇人（他才是「受害者」）。
                    affected = other;
                    kind = "tp_revenge";
                    valence = -0.3f;
                    salience = 0.6f;
                    summary = Name(third) + " 闻讯赶来，向仇人杀来。";
                    break;
                case PersonalityModifiers.ThirdPartyAction.Betray:
                    // 被辜负的是「他声称要帮的那一方」= 对面的守/攻方。
                    affected = other;
                    kind = "tp_betray";
                    valence = -0.7f;
                    salience = 0.8f;
                    summary = Name(third) + " 假意增援，实则倒戈。";
                    break;
                case PersonalityModifiers.ThirdPartyAction.Spy:
                    affected = joinedLeader;
                    kind = "tp_spy";
                    valence = -0.2f;
                    salience = 0.5f;
                    summary = Name(third) + " 率部混入阵营，意图不明。";
                    break;
                case PersonalityModifiers.ThirdPartyAction.Loot:
                    affected = joinedLeader;
                    kind = "tp_loot";
                    valence = -0.3f;
                    salience = 0.5f;
                    summary = Name(third) + " 趁乱逼近。";
                    break;
                default:
                    return;
            }

            if (affected == null || affected == third)
            {
                return;
            }

            MemoryStore.Instance.Record(kind, affected, third, valence, salience, summary);

            if (kind == "tp_betray")
            {
                EventCollector.MaybeSwearVengeance(affected, third);
            }
        }


        private static void SetRole(string battleId, Hero third, string role)
        {
            Dictionary<string, string> roles;
            if (!RolesByBattle.TryGetValue(battleId, out roles))
            {
                roles = new Dictionary<string, string>(StringComparer.Ordinal);
                RolesByBattle[battleId] = roles;
            }
            roles[Id(third)] = role;
        }

        private static Hero LeaderOf(MapEventSide side)
        {
            try
            {
                return side == null || side.LeaderParty == null ? null : side.LeaderParty.LeaderHero;
            }
            catch
            {
                return null;
            }
        }

        private static MobileParty MobilePartyOf(MapEventSide side)
        {
            try
            {
                return side == null || side.LeaderParty == null ? null : side.LeaderParty.MobileParty;
            }
            catch
            {
                return null;
            }
        }

        private static int TraitLevel(Hero hero, TraitObject trait)
        {
            try
            {
                return hero.GetTraitLevel(trait);
            }
            catch
            {
                return 0;
            }
        }

        private static bool IsPlayerBattle(MapEvent battle)
        {
            try
            {
                return battle.IsPlayerMapEvent;
            }
            catch
            {
                return false;
            }
        }

        private static MethodInfo _isPlayerPartyProbe;
        private static int _probeAttempts;

        /// <summary>必须用 Coop MobilePartyExtensions.IsPlayerParty；专用服务器的 Hero.IsHumanPlayerCharacter 只认 MainHero，Clan.PlayerClan 只认 PlayerDefaultFaction。
        /// 这两个本地判据对真人客户端恒否；反射失败才退回本地启发式。</summary>
        private static MethodInfo ResolvePlayerPartyProbe()
        {
            if (_isPlayerPartyProbe != null)
            {
                return _isPlayerPartyProbe;
            }
            if (_probeAttempts >= 3)
            {
                return null;
            }
            _probeAttempts++;
            try
            {
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length; i++)
                {
                    Assembly a = all[i];
                    if (a == null || a.IsDynamic)
                    {
                        continue;
                    }
                    Type t = a.GetType(
                        "GameInterface.Services.MobileParties.Extensions.MobilePartyExtensions", false);
                    if (t == null)
                    {
                        continue;
                    }
                    MethodInfo m = t.GetMethod("IsPlayerParty", BindingFlags.Public | BindingFlags.Static,
                        null, new Type[] { typeof(MobileParty) }, null);
                    if (m != null && m.ReturnType == typeof(bool))
                    {
                        _isPlayerPartyProbe = m;
                        return m;
                    }
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }

        public static string PlayerProbeStatus
        {
            get { return ResolvePlayerPartyProbe() != null ? "coop" : "fallback"; }
        }

        private static bool IsPlayerOwned(MobileParty party)
        {
            if (party == null)
            {
                return false;
            }

            try
            {
                if (party.IsMainParty)
                {
                    return true;
                }
                MethodInfo probe = ResolvePlayerPartyProbe();
                if (probe != null)
                {
                    object r = probe.Invoke(null, new object[] { party });
                    if (r is bool owned)
                    {
                        return owned;
                    }
                }
            }
            catch
            {
                // 落到下面的兜底
            }

            try
            {
                if (MobileParty.MainParty == party)
                {
                    return true;
                }
                PartyBase unit = party.Party;
                if (unit == null)
                {
                    return false;
                }
                if (unit.Owner != null && unit.Owner.IsHumanPlayerCharacter)
                {
                    return true;
                }
                Hero leader = unit.LeaderHero;
                if (leader != null && leader.IsHumanPlayerCharacter)
                {
                    return true;
                }
                Clan playerClan = Clan.PlayerClan;
                return playerClan != null && unit.Owner != null && unit.Owner.Clan == playerClan;
            }
            catch
            {
                return false;
            }
        }

        private static float Distance(MobileParty party, Vec2 position)
        {
            try
            {
                return party.GetPosition2D.Distance(position);
            }
            catch
            {
                return float.MaxValue;
            }
        }

        private static readonly ConditionalWeakTable<MapEvent, string> BattleIds =
            new ConditionalWeakTable<MapEvent, string>();

        private static int _battleIdSeq;

        /// <summary>MapEvent.StringId 永远为空，BattleId 必须首见分配并存 ConditionalWeakTable，不能按 LeaderParty 现算。
        /// MapEventSide.LeaderParty 会在队长离场时更换（:304-317）；现算 id 会使 Handled/DoneByBattle/WavesLeft/Pending 无法清理。</summary>
        private static string BattleId(MapEvent battle)
        {
            if (battle == null)
            {
                return string.Empty;
            }
            try
            {
                string id = battle.StringId;
                if (!string.IsNullOrEmpty(id))
                {
                    return id;
                }
            }
            catch
            {
                // ignore
            }

            try
            {
                return BattleIds.GetValue(battle, CreateBattleId);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string CreateBattleId(MapEvent battle)
        {
            string left = PartyId(battle.AttackerSide == null ? null : battle.AttackerSide.LeaderParty);
            string right = PartyId(battle.DefenderSide == null ? null : battle.DefenderSide.LeaderParty);
            return "#" + (++_battleIdSeq) + ":" + left + ">" + right;
        }

        /// <summary>`PartyBase.Id` 就是「部队 StringId，部队没有就用聚落 StringId」。</summary>
        private static string PartyId(PartyBase unit)
        {
            try
            {
                string id = unit == null ? null : unit.Id;
                return string.IsNullOrEmpty(id) ? "?" : id;
            }
            catch
            {
                return "?";
            }
        }

        private static string SideName(BattleSideEnum side)
        {
            return side == BattleSideEnum.Attacker ? "攻方" : "守方";
        }

        private static string TypeName(MapEvent battle)
        {
            try
            {
                if (battle.IsRaid) return "掠村";
                if (battle.IsSiegeAssault) return "攻城";
                if (battle.IsSiegeOutside) return "围城外围";
                if (battle.IsFieldBattle) return "野战";
                return "其它";
            }
            catch
            {
                return "?";
            }
        }

        private static string Id(Hero hero)
        {
            try
            {
                return hero == null ? string.Empty : (hero.StringId ?? string.Empty);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string PartyId(MobileParty party)
        {
            try
            {
                return party == null ? string.Empty : (party.StringId ?? string.Empty);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string Name(Hero hero)
        {
            try
            {
                if (hero == null)
                {
                    return "?";
                }
                return hero.Name == null ? hero.StringId : hero.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }

        private static string F(float value)
        {
            return value.ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static void Heartbeat()
        {
            long bucket;
            try
            {
                bucket = (long)Math.Floor(CampaignTime.Now.ToHours);
            }
            catch
            {
                return;
            }
            if (bucket == _heartbeatBucket)
            {
                return;
            }
            if (_heartbeatBucket >= 0 && _battles > 0)
            {
                Log.Info("[tp] 本小时 战斗=" + _battles + " 扫描=" + _scanned
                    + " 介入=" + _executed + " 观望=" + _watch + " 绕道=" + _flee
                    + " 无法站队=" + _cannotJoin
                    + " 跳过(无队长=" + _skippedNoParty + " 玩家部队=" + _skippedPlayer
                    + " 玩家战斗=" + _skippedPlayerBattle + " 重入=" + _skippedBusy + ")");
            }
            _heartbeatBucket = bucket;
            _battles = 0;
            _scanned = 0;
            _executed = 0;
            _watch = 0;
            _flee = 0;
            _cannotJoin = 0;
            _skippedNoParty = 0;
            _skippedPlayer = 0;
            _skippedPlayerBattle = 0;
            _skippedBusy = 0;
        }
    }
}
