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
    /// <summary>
    /// **第三方介入**（对应 PM `GrudgeBattleBehavior.ProcessThirdPartyInterventions` + `ExecuteIntervention`）。
    ///
    /// 只做一件事：**战斗刚开始时**（`CampaignEvents.MapEventStarted`），把战场半径内的**第三方部队**
    /// 逐支按性格判一次态度，被选中的当场开进战场——
    ///
    ///   观望 / 绕道而逃 / 增援恩人 / 侠义相助 / 复仇攻击 / 背刺倒戈 / 间谍渗透 / 趁火打劫
    ///
    /// 这是「驰援」这个词真正的出处：不只救友军，还会背刺和趁火打劫。判定公式在
    /// <see cref="PersonalityModifiers.DecideThirdParty"/>（纯函数、可离线自检），这里只负责
    /// 挑候选、查原版规则、下移动令、改士气、记事件。
    ///
    /// **为什么只在服务端**：这一层会改大地图部队的行动和 MapEvent 的士气，属于权威状态。
    /// 客户端跑同一份 DLL，开了会变成两份各自改一遍（和 `PersonalityHooks` 同一个理由）。
    ///
    /// **和 PM 的两处工程差异**（都不改概率，见 <see cref="PersonalityModifiers"/> 的注释）：
    ///   1) 掷骰用「战斗 id + 部队 id」派生的确定性伪随机，不碰 `MBRandom` 全局流；
    ///   2) 下移动令前先问原版 `MapEvent.CanPartyJoinBattle`——PM 不问，于是经常出现
    ///      「部队走过去、发现站不上队、原版 `ResetUnsuitablePartiesThatWereTargetingThisMapEvent`
    ///      把它 SetMoveModeHold」的白跑一趟。我们直接跳过并记一行日志（`无法站队`）。
    /// </summary>
    internal static class ThirdPartyIntervention
    {
        /// <summary>PM 原值 45；配置 `ai_third_party_radius` 可调。</summary>
        private const float DefaultRadius = 45f;

        /// <summary>一次扫描最多看几支部队（PM 是全局列表数到 120 就 break；我们按半径搜，再兜一层上限）。</summary>
        private const int ScanCap = 240;

        /// <summary>观测者（半径 30 内只看不动的）最多记几个——照抄 PM，只用于日志统计。</summary>
        private const float WatchRadius = 30f;

        /// <summary>重入锁：`MapEventStarted` 有可能在别的处理里被同步触发。</summary>
        private static bool _busy;

        /// <summary>已经处理过的战斗（两个触发口去重，避免同一场战斗扫两遍）。</summary>
        private static readonly HashSet<string> Handled = new HashSet<string>(StringComparer.Ordinal);

        private static bool _installed;
        private static string _lastError = string.Empty;

        /// <summary>battle.StringId → 已经真的介入了几支（PM 每场最多 6 支）。</summary>
        private static readonly Dictionary<string, int> DoneByBattle =
            new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>这场战斗里已经扮演过的角色（第三方 StringId → 动作名），只用于日志/以后做战场旁白。</summary>
        private static readonly Dictionary<string, Dictionary<string, string>> RolesByBattle =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        /// <summary>
        /// **在飞的介入订单**（部队 StringId → 订单）。
        ///
        /// 为什么需要：Coop 里战斗期间时间照走，我们让一支部队「去战场」之后，它要**好几个游戏小时**
        /// 才走到 —— 这段路正是「中途加入」的窗口，也是最容易被别的东西冲掉的一段：
        /// 部队自己每小时的 AI 决策、被拉进另一场仗、军团重组、被解散……都可能让这条移动令消失。
        /// PM 不管这些（它下完令就不看了），所以在专用服务器上会出现「日志说增援了，战场上却没人来」。
        /// 这里把订单记下来，每小时核一次：到了就打「应验」，被换掉就补令，超时就记「夭折」。
        /// </summary>
        private static readonly Dictionary<string, PendingOrder> Pending =
            new Dictionary<string, PendingOrder>(StringComparer.Ordinal);

        /// <summary>这场战斗还剩几次「第二波」补扫（战斗还在打、又有部队进场时用）。</summary>
        private static readonly Dictionary<string, int> WavesLeft =
            new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>订单有效期（游戏小时）。48 小时没赶到就算夭折——正常几十单位的路 12~24 小时能到。</summary>
        private const float OrderLifetimeHours = 48f;

        /// <summary>一条在飞的介入订单。</summary>
        private sealed class PendingOrder
        {
            public MobileParty Party;
            public MobileParty Target;
            public string BattleId;

            /// <summary>我们**希望**这支部队站到哪一边（用来在「应验」时校验它真的站对了）。</summary>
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

        // ---- 诊断计数（每小时打一行，用来区分「没触发」和「条件不满足」）----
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

        /// <summary>本进程累计介入了几支（给 selftest / 启动日志用）。</summary>
        public static int TotalExecuted
        {
            get { return _totalExecuted; }
        }

        // ================= 入口 =================

        /// <summary>
        /// 装触发口。**两个口都接：主口是 Harmony 后置 `MapEvent.Initialize`，兜底口是
        /// `CampaignEvents.MapEventStarted`**，两边用 <see cref="BattleId"/> 去重，谁先到谁处理。
        ///
        /// 为什么两个都要：`Initialize` 的最后一件事就是派发那个事件（`MapEvent.cs:852`），
        /// 所以两者本该等价；但 2026-11-26 排查时静态推断错过一次（以为事件不回调，
        /// 实际是那段时间根本没有新战斗 —— 存档里带着 9 场进行中的战斗，读档恢复的那种不会再
        /// `Initialize`），留双口 + 探针是最省事的自证手段。
        /// </summary>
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
                // 注意：不能用 `CoopReflect.Method(type, "Initialize")` —— 它会先找到基类
                // `MBObjectBase.Initialize()`，Harmony 会拒绝（"只能 patch 已实现的方法"）。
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

                harmony.Patch(target, postfix: postfix);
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
                // 必须是 MapEvent 自己声明的那个（不是基类 MBObjectBase.Initialize()）。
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

        /// <summary>`MapEvent.Initialize` 后置：战斗真正开场的那个点。</summary>
        private static void InitializePostfix(MapEvent __instance, PartyBase attackerParty, PartyBase defenderParty)
        {
            Handle(__instance, "Initialize");
        }

        /// <summary>兜底口：`CampaignEvents.MapEventStarted`（这套环境下实测不回调，留着以防别的流派）。</summary>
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
                // 两个触发口谁先到谁处理，后来的直接丢（同一场战斗只扫一遍）。
                if (!Handled.Add(battleId))
                {
                    return;
                }
                // 这场战斗的「第二波」额度（见 MaybeWave）。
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
                // 前 5 次开场无条件打一行：用来区分「钩子没触发」和「触发了但没第三方够条件」。
                // 这两件事在日志里长得一样，2026-11-26 排查时吃过一次亏，所以留个常驻探针（只前 5 条）。
                if (_entered < 5)
                {
                    _entered++;
                    Log.Info("[tp] 收到战斗开场 #" + _entered + " via=" + via + " " + battleId);
                }
                Run(battle);
            }
            catch (Exception e)
            {
                // 2026-11-27：原来 `Handled` 在 `Run` 之前就落账，`Run` 抛异常后这场就永久跳过
                // （兜底事件口再进来也会被 `Handled.Add` 挡住），日志只有一条。这里回滚。
                Handled.Remove(battleId);
                WavesLeft.Remove(battleId);
                Log.Error("[tp] 第三方介入失败", e);
            }
            finally
            {
                _busy = false;
            }
        }

        /// <summary>战斗结束后把这一场的记账清掉（介入状态不跨战斗，也不存盘）。</summary>
        public static void OnMapEventEnded(MapEvent battle)
        {
            if (battle == null)
            {
                return;
            }
            try
            {
                string id = BattleId(battle);

                // 诊断：前 3 个「战斗结束」事件记一行，用来判断这一局的战斗到底有没有走过开场钩子。
                // 读档时**已经在打**的那些战斗是从存档恢复的、不会再 `Initialize`，只有结束事件；
                // 分不清这两种情况就会误判成「钩子没挂上」（2026-11-26 在这里绕了两圈）。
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
                // 这场的在飞订单结掉（还在赶路的算没赶上）。
                CloseOrders(id);
            }
            catch
            {
                // ignore
            }
        }

        // ================= 在飞订单：跨小时的「部队正在赶路」这一段 =================
        //
        // Coop 里战斗期间时间照走，所以我们下完令到部队真的杀进战场，中间隔着好几个游戏小时。
        // 这一段 PM 完全不管，下面三个口专门为它服务：
        //   OnPartyAddedToMapEvent —— 部队真的进了场（打「应验」，这也是「中途加入」发生的准确时刻）
        //   OnHourlyTick           —— 每小时核一次订单：被 AI 换掉就补令，超时就记「夭折」
        //   MaybeWave              —— 战斗还在打、又有部队进场时，再补扫一次（第二波）

        /// <summary>下单：记下「谁、去哪、打谁、什么时候到期」。</summary>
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

        /// <summary>
        /// 有部队加入了某场战斗（`CampaignEvents.OnPartyAddedToMapEventEvent`）。
        /// 两种用处：① 是我们派去的 → 打「应验」，订单结案；② 不是 → 战斗还在打，试试第二波。
        /// </summary>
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
                    // 落到别的战场也照样可能吸引第二波，继续往下走。
                }

                MaybeWave(battle);
            }
            catch (Exception e)
            {
                Log.Error("[tp] 应验判定失败", e);
            }
        }

        /// <summary>
        /// 正常入场事件与每小时核单共用的唯一完成口：先验证实际站队，再结算背刺并播报。
        /// 走偏、站错、超时或战斗已结束都不会到这里，因此不会把“下令”吹成“已经参战”。
        /// </summary>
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
                // 背刺的仇恨与复仇誓言同样等到实际到场；RecordMemory 内部仍受事件/记忆开关控制。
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

        /// <summary>只有实际到场且站队正确才播报；间谍没有完整渗透机制，明确不播。</summary>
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

        /// <summary>
        /// 第二波：这场战斗还在打、又有部队进场 → 说明「战场还热」，把附近新来的再判一次。
        /// 受两个上限约束：每场总介入数（`ai_third_party_max`）和每场波次（`ai_third_party_waves`）。
        /// 默认 1 波（PM 是 0 波，只在开场扫一次）。
        /// </summary>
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

        /// <summary>
        /// 每小时核一次在飞订单（`CampaignEvents.HourlyTickEvent`）：
        ///   - 已经在打这场仗 → 结案（正常应该先被「应验」抓到，这里是兜底）；
        ///   - 跑去打别的仗 / 部队没了 → 丢单；
        ///   - 移动令被换掉 → 补令（最多 2 次）；
        ///   - 超过 48 游戏小时 → 记「夭折」。
        /// </summary>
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
                        // 目标被消灭后原版会把追它的部队 SetMoveModeHold，我们下一小时又会把它拉回去，
                        // 对着已销毁对象下单最多徒劳两次。所以这里要求目标还活着。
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

        /// <summary>战斗结束时把这场的订单结掉，并打一行「几支到了 / 几支没到」。</summary>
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
                // 2026-11-27 评审修正（P1-4）：收单的同时撤掉还挂着的移动令。
                // 原来只删字典，部队会带着 `DefaultBehavior=EngageParty` + `TargetParty=旧目标`
                // 继续行军，追出新的遭遇战；原版只在「目标无法加入」时替我们 SetMoveModeHold。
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

        /// <summary>
        /// 收掉一条「没赶上 / 已结束」的订单时，撤掉部队身上还挂着的追击令。
        ///
        /// 只在「还在追我们当初指定的那个目标」时撤——如果 AI 已经换了令、或它在打别的仗，
        /// 就不该由我们去打断它（那是它自己的决定）。
        /// </summary>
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

            // 村庄被烧、城镇被围这种事件没有「队长」，也就没有第三方该站哪边的问题 —— 不掺和。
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
                // 记账表不能无限涨（MapEventEnded 没触发时兜一层）。
                // 2026-11-27：原来只清两张表，`Handled`/`WavesLeft` 没有出口（id 漂移时更严重）。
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
            // debug_log 打开时每场战斗都打一行（含「一个候选都没有」），否则只在真有事发生时打。
            if (executedHere > 0 || watchHere > 0 || fleeHere > 0 || cannotJoinHere > 0
                || Config.Current.DebugLog)
            {
                Log.Info("[tp] 战斗 " + battleId + " " + Name(attacker) + " vs " + Name(defender)
                    + " 扫描=" + scannedHere + " 候选=" + candidatesHere + " 介入=" + executedHere
                    + " 观望=" + watchHere + " 绕道=" + fleeHere + " 无法站队=" + cannotJoinHere
                    + (playerBattle ? "（玩家参战）" : string.Empty));
            }
        }

        // ================= 决策 =================

        /// <summary>
        /// **干跑**：拿两个真实英雄当「攻方 / 守方统领」，把地图上各支部队逐个判一遍，
        /// 只打日志、**不动任何东西**（不下令、不改士气、不写记忆）。
        ///
        /// 用途：验证「真实的特质等级 / pm_ 标签 / 恩怨记录 → 8 档动作」这条数据链在活对象上通不通，
        /// 不必等一场真战斗。由 `LivingCharacters.selftest` 触发。
        /// </summary>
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

        // ================= 执行 =================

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

            // 2026-11-27 评审修正（P0-1）：追击目标必须是**对面那一方**的队长。
            //
            // 原版到场后的分派（`EncounterManager.StartPartyEncounter:79-88`）：
            //   同阵营  → attackerParty.MapEventSide = defenderParty.MapEventSide          （站到被追者同侧）
            //   跨阵营  → StartBattleAction.Apply → side = 被追者的对面，加入那一边（`StartBattleAction.cs:25-30`）
            // 所以追「想加入那一方」的队长，只有同王国时才碰巧正确；同盟 / 中立 / 另一王国的
            // 第三方会被塞进被追者的对面——正好是敌人，日志却写「→ 增援恩人 站 守方」。
            // 追「对面那一方的队长」，两条分支都落到我们想要的那一边。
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
            // 记进「在飞订单」：Coop 里战斗期间时间照走，这支部队要几个游戏小时才走到，
            // 那一路上什么都可能发生（AI 自己换令、被拉去打别的仗），所以要盯着它到没到。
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

        // ================= 记忆 / 事件 =================

        /// <summary>
        /// 把这次介入记成一条记忆 → 进百科「近期事件」和原版右侧事件列表。
        ///
        /// 方向约定和 `raid` 一致：**观察者 = 被影响的一方**，主语 = 第三方。
        /// 这样在被增援/被背刺的那个人的百科页上能看到「谁、对我做了什么」。
        /// </summary>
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

            // 被背刺是一条很重的梁子：够分量就当场立一次复仇誓言（复用 EventCollector 的逻辑）。
            if (kind == "tp_betray")
            {
                EventCollector.MaybeSwearVengeance(affected, third);
            }
        }

        // ================= 小工具 =================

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

        /// <summary>
        /// Coop 的公开扩展 `MobilePartyExtensions.IsPlayerParty(MobileParty)`（v0.1.7 有）。
        ///
        /// 2026-11-27 评审修正（P1-2）：专用服务器上 `Hero.MainHero` 不是任何一个客户端玩家，
        /// 而 `Hero.IsHumanPlayerCharacter` 就是 `this == MainHero`（`Hero.cs:668`）、
        /// `Clan.PlayerClan` 是 `Campaign.Current.PlayerDefaultFaction`（`Clan.cs:276`）——
        /// 两者对「连进来的真人」恒为否，所以原来的玩家保护在专用服务器上等于没有，
        /// 真人玩家的部队会被当成第三方拉走、还会被改士气。
        ///
        /// 解析不到（Coop 未载入 / 改了名）就返回 null，退回本地启发式并在日志里说清楚。
        /// </summary>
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

        /// <summary>给启动日志用：玩家判定是「Coop 权威」还是「本地兜底」。</summary>
        public static string PlayerProbeStatus
        {
            get { return ResolvePlayerPartyProbe() != null ? "coop" : "fallback"; }
        }

        /// <summary>这支部队是不是「真人的」，是就绝对不碰。</summary>
        private static bool IsPlayerOwned(MobileParty party)
        {
            if (party == null)
            {
                return false;
            }

            // ① Coop 权威判定（唯一在专用服务器上说得准的一条）。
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

            // ② 单机 / 非 Coop 环境的兜底。专用服务器上这条基本不成立，只当最后一道。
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

        /// <summary>每场战斗「第一次被看到」时分配一次的稳定 id（见 <see cref="BattleId"/>）。</summary>
        private static readonly ConditionalWeakTable<MapEvent, string> BattleIds =
            new ConditionalWeakTable<MapEvent, string>();

        private static int _battleIdSeq;

        /// <summary>
        /// 战斗的稳定标识（用来记「这场已经介入几支」、找在飞订单、当伪随机种子）。
        ///
        /// **`MapEvent` 的 StringId 永远是空的**（它继承 `MBObjectBase`，但整个类没有一处碰 StringId），
        /// 所以只能自己发号。2026-11-27 评审修正（P1-5）：原来每次调用都拿
        /// 「攻方队长 &gt; 守方队长 @ 坐标」现算——而 `MapEventSide.LeaderParty` 是
        /// `internal set`，队长中途离场（被灭/被外交变更摘掉）时会被改成另一个部队
        /// （`MapEventSide.cs:304-317`）。于是 `OnMapEventEnded` 算出来的 id 与开场时不同：
        /// `Handled` / `DoneByBattle` / `WavesLeft` 三张表全部漏删，`CloseOrders` 收不到，
        /// 订单只能等 48 小时按「夭折」收场，日志还会把「战斗已结束」说成「没能赶到」。
        ///
        /// 现在改成：**首见时分配一次**并存进 `ConditionalWeakTable`，之后无论队长怎么换、
        /// 坐标怎么变都返回同一个 id。序号保证唯一，攻守队长只是给日志看的可读部分。
        /// </summary>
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

        /// <summary>注意：`Id()` 是给公式/哈希用的（拿不到给空串），日志里要人看的名字用这个。</summary>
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
