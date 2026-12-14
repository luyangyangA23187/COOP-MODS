using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace LivingCharacters
{
    /// <summary>PM 1.0.0.4 MapActionTrackingBehavior 的移植：给 PersonalityDrivePatch 下达的
    /// 「追击宿敌 / 扑向弱敌 / 驰援友军 / 回防老家 / 避战回城」记账，每小时核对一次结果并落 [track] 日志。
    /// 与 PM 的差别：PM 把记录写进存档（SyncData）并复查敌对关系与阵营；这里按任务要求只放内存，读档清空。
    /// 只记账：不下令、不改游戏状态、不写存档。</summary>
    internal static class MapActionTracking
    {
        /// <summary>与 PersonalityDrivePatch 的下达分支一一对应。</summary>
        internal enum OrderKind
        {
            Revenge,    // 追击宿敌（GetBestInitiativeBehavior 后置，EngageParty）
            Hunt,       // 扑向弱敌（同上）
            Reinforce,  // 驰援友军（HourlyTick，GoToPoint）
            Defend,     // 回防老家（HourlyTick，GoToSettlement）
            Withdraw    // 避战回城（HourlyTick，GoToSettlement）
        }

        private enum Outcome
        {
            Arrived,     // 已达成
            Gone,        // 目标消失
            Overdue,     // 未到位
            PlayerTook,  // 玩家覆盖
            Stopped,     // 行动中止（PM 原结论：主体不在或首领已死）
            Diverted     // 改道（PM 原结论：行为/目标被原版 AI 改掉）
        }

        /// <summary>PM 只有「中止 / 改道 / 抵达 / 接战」四种结论，没有到期判定；期限是本仓补的。
        /// 追击与驰援 24 游戏小时（够跨半个地图）；守土与避战 48，与 ThirdPartyIntervention.OrderLifetimeHours 同值。</summary>
        private const float PursuitDeadlineHours = 24f;

        private const float GarrisonDeadlineHours = 48f;

        /// <summary>一条在飞指令。PartyId/TargetId 都存 StringId：MobileParty 被销毁后对象引用失效，字符串不会。</summary>
        private sealed class Order
        {
            public string PartyId;
            public string ActorName;
            public OrderKind Kind;
            public string TargetId;
            public bool TargetIsSettlement;
            public string TargetName;
            public float IssuedHour;
            public float DeadlineHour;
            public string Note;
        }

        private static readonly List<Order> Orders = new List<Order>();

        private static float _lastSummaryHour = -1f;
        private static int _arrived;
        private static int _gone;
        private static int _overdue;
        private static int _playerTook;
        private static int _stopped;
        private static int _diverted;

        private static bool Enabled
        {
            get
            {
                return Env.IsServer
                    && Config.Current.Enable
                    && Config.Current.AiEnable
                    && Config.Current.AiTrack;
            }
        }

        // ---- 下达口：PersonalityDrivePatch 的五个分支调用（调用点见各自方法注释） ----

        /// <summary>追击宿敌分支（后置里 bestInitiativeBehavior 已改成 EngageParty）。</summary>
        public static void NoteRevenge(MobileParty party, MobileParty target, string note = null)
        {
            NotePartyOrder(party, OrderKind.Revenge, target, note);
        }

        /// <summary>扑向弱敌分支。</summary>
        public static void NoteHunt(MobileParty party, MobileParty target, string note = null)
        {
            NotePartyOrder(party, OrderKind.Hunt, target, note);
        }

        /// <summary>驰援友军分支（TryMoveToPoint 之后）。</summary>
        public static void NoteReinforce(MobileParty party, MobileParty ally, string note = null)
        {
            NotePartyOrder(party, OrderKind.Reinforce, ally, note);
        }

        /// <summary>回防老家分支（TryMoveToSettlement 之后）。</summary>
        public static void NoteDefend(MobileParty party, Settlement home, string note = null)
        {
            NoteSettlementOrder(party, OrderKind.Defend, home, note);
        }

        /// <summary>避战回城分支（TryMoveToSettlement 之后）。</summary>
        public static void NoteWithdraw(MobileParty party, Settlement home, string note = null)
        {
            NoteSettlementOrder(party, OrderKind.Withdraw, home, note);
        }

        private static void NotePartyOrder(MobileParty party, OrderKind kind, MobileParty target, string note)
        {
            if (!Enabled || target == null)
            {
                return;
            }
            Store(party, kind, Id(target), false, PartyName(target), note);
        }

        private static void NoteSettlementOrder(MobileParty party, OrderKind kind, Settlement home, string note)
        {
            if (!Enabled || home == null)
            {
                return;
            }
            Store(party, kind, home.StringId, true, SettlementName(home), note);
        }

        private static void Store(MobileParty party, OrderKind kind, string targetId,
            bool targetIsSettlement, string targetName, string note)
        {
            if (party == null || string.IsNullOrEmpty(targetId))
            {
                return;
            }
            // 玩家部队本来就不驱动；驱动方已经挡过一遍，这里再挡一次防止别的调用点漏判。
            if (PlayerProbe.Of(party) != PlayerKind.NotPlayer)
            {
                return;
            }
            string partyId = Id(party);
            if (string.IsNullOrEmpty(partyId))
            {
                return;
            }

            for (int i = 0; i < Orders.Count; i++)
            {
                Order old = Orders[i];
                // 同一部队重申同一目标（6 小时冷却后可能再下一次）：保留原记录，不重置期限。
                if (old.PartyId == partyId && old.Kind == kind && old.TargetId == targetId)
                {
                    return;
                }
            }
            // PM 也是「一支部队一条账」：换了目标就把旧记录删掉。
            Orders.RemoveAll(o => o.PartyId == partyId);

            float now = NowHour();
            bool pursuit = kind == OrderKind.Revenge || kind == OrderKind.Hunt || kind == OrderKind.Reinforce;
            Order order = new Order();
            order.PartyId = partyId;
            order.ActorName = PartyName(party);
            order.Kind = kind;
            order.TargetId = targetId;
            order.TargetIsSettlement = targetIsSettlement;
            order.TargetName = targetName;
            order.IssuedHour = now;
            order.DeadlineHour = now + (pursuit ? PursuitDeadlineHours : GarrisonDeadlineHours);
            order.Note = note ?? string.Empty;
            Orders.Add(order);

            Log.Info("[track] 记账 " + order.ActorName + " " + KindText(kind) + " → " + targetName
                + "（第 " + F1(now) + "h 下达，期限 " + F1(order.DeadlineHour) + "h"
                + (order.Note.Length == 0 ? string.Empty : "，" + order.Note) + "）");
        }

        // ---- 核对口 ----

        /// <summary>每小时核对一次（CampaignEvents.HourlyTickEvent）。只读：结论落日志后删记录。</summary>
        public static void OnHourlyTick()
        {
            if (!Enabled || Orders.Count == 0)
            {
                return;
            }

            float now = NowHour();
            Dictionary<string, MobileParty> byId = new Dictionary<string, MobileParty>();
            try
            {
                foreach (MobileParty p in MobileParty.All)
                {
                    if (p == null || string.IsNullOrEmpty(p.StringId))
                    {
                        continue;
                    }
                    byId[p.StringId] = p;
                }
            }
            catch (Exception e)
            {
                Log.Error("[track] 建部队索引失败，本轮跳过", e);
                return;
            }

            List<Order> finished = null;
            for (int i = 0; i < Orders.Count; i++)
            {
                Order order = Orders[i];
                try
                {
                    Outcome outcome;
                    string reason;
                    if (!Check(order, byId, now, out outcome, out reason))
                    {
                        continue;
                    }
                    Log.Info("[track] " + OutcomeText(outcome) + " " + order.ActorName + " " + KindText(order.Kind)
                        + " → " + order.TargetName + "（" + reason + "；第 " + F1(order.IssuedHour) + "h 下达，已用 "
                        + F1(now - order.IssuedHour) + "h/期限 " + F1(order.DeadlineHour - order.IssuedHour) + "h"
                        + (order.Note.Length == 0 ? string.Empty : "，" + order.Note) + "）");
                    Tally(outcome);
                    if (finished == null)
                    {
                        finished = new List<Order>();
                    }
                    finished.Add(order);
                }
                catch (Exception e)
                {
                    // 单条出错就丢掉这条账，不然后面每小时都刷同一份错误。
                    Log.Error("[track] 核对失败 party=" + order.PartyId + " kind=" + order.Kind, e);
                    if (finished == null)
                    {
                        finished = new List<Order>();
                    }
                    finished.Add(order);
                }
            }
            if (finished != null)
            {
                for (int i = 0; i < finished.Count; i++)
                {
                    Orders.Remove(finished[i]);
                }
            }

            Summary(now);
        }

        /// <summary>返回 true 表示这条账已有结论（调用方负责删）。</summary>
        private static bool Check(Order order, Dictionary<string, MobileParty> byId, float now,
            out Outcome outcome, out string reason)
        {
            outcome = Outcome.Diverted;
            reason = string.Empty;

            MobileParty party;
            byId.TryGetValue(order.PartyId, out party);
            if (party == null || !party.IsActive)
            {
                outcome = Outcome.Stopped;
                reason = "部队已不在战役地图上";
                return true;
            }
            if (party.LeaderHero == null || party.LeaderHero.IsDead)
            {
                outcome = Outcome.Stopped;
                reason = "首领已不在（阵亡或被俘）";
                return true;
            }
            if (PlayerProbe.Of(party) != PlayerKind.NotPlayer)
            {
                outcome = Outcome.PlayerTook;
                reason = "该部队现在由玩家指挥，AI 指令已失效";
                return true;
            }

            if (order.TargetIsSettlement)
            {
                Settlement target = Settlement.Find(order.TargetId);
                if (target == null)
                {
                    outcome = Outcome.Gone;
                    reason = "目标城池已不在本战役";
                    return true;
                }
                if (party.CurrentSettlement != null && party.CurrentSettlement.StringId == order.TargetId)
                {
                    outcome = Outcome.Arrived;
                    reason = "已进入 " + order.TargetName;
                    return true;
                }
                MapEvent battle = party.MapEvent;
                if (battle != null && battle.MapEventSettlement != null
                    && battle.MapEventSettlement.StringId == order.TargetId)
                {
                    outcome = Outcome.Arrived;
                    reason = "已在 " + order.TargetName + " 城下接战";
                    return true;
                }
            }
            else
            {
                MobileParty target;
                byId.TryGetValue(order.TargetId, out target);
                if (target == null || !target.IsActive)
                {
                    outcome = Outcome.Gone;
                    reason = "目标部队已被消灭或离场";
                    return true;
                }
                if (party.MapEvent != null && party.MapEvent == target.MapEvent)
                {
                    outcome = Outcome.Arrived;
                    reason = "已与 " + order.TargetName + " 进入同一场战斗";
                    return true;
                }
            }

            // PM ObserveNavigation：下达后预期行为没保持住就停账。
            // 只在下达满 1 小时后才判，且目标字段只在非空时比对——否则下单当小时原版还没把移动令写进去，会误报改道。
            if (now - order.IssuedHour >= 1f)
            {
                AiBehavior expected = ExpectedBehaviour(order.Kind);
                if (party.DefaultBehavior != expected)
                {
                    outcome = Outcome.Diverted;
                    reason = "行为变成 " + party.DefaultBehavior + "，预期 " + expected;
                    return true;
                }
                if (order.TargetIsSettlement)
                {
                    if (party.TargetSettlement != null && party.TargetSettlement.StringId != order.TargetId)
                    {
                        outcome = Outcome.Diverted;
                        reason = "目标城池改成了 " + SettlementName(party.TargetSettlement);
                        return true;
                    }
                }
                // Reinforce 走 GoToPoint，原版不会清空旧 TargetParty，只对 EngageParty 比对 TargetParty。
                else if (order.Kind != OrderKind.Reinforce
                    && party.TargetParty != null && party.TargetParty.StringId != order.TargetId)
                {
                    outcome = Outcome.Diverted;
                    reason = "目标部队改成了 " + PartyName(party.TargetParty);
                    return true;
                }
            }

            if (now > order.DeadlineHour)
            {
                outcome = Outcome.Overdue;
                reason = "超过 " + F1(order.DeadlineHour - order.IssuedHour) + "h 仍未抵达";
                return true;
            }
            return false;
        }

        /// <summary>读档 / 新战役：在飞记录属于上一个战役（PM 的对应字段是存档数据，这里不落盘），直接清空。</summary>
        public static void OnSessionLaunched(CampaignGameStarter starter)
        {
            if (!Env.IsServer)
            {
                return;
            }
            int count = Orders.Count;
            Orders.Clear();
            _arrived = 0;
            _gone = 0;
            _overdue = 0;
            _playerTook = 0;
            _stopped = 0;
            _diverted = 0;
            _lastSummaryHour = -1f;
            if (count > 0)
            {
                Log.Info("[track] 会话开始，清空上一个战役的在飞记录 " + count + " 条");
            }
        }

        // ---- 文案与工具 ----

        private static string KindText(OrderKind kind)
        {
            switch (kind)
            {
                case OrderKind.Revenge:
                    return "追击宿敌";
                case OrderKind.Hunt:
                    return "扑向弱敌";
                case OrderKind.Reinforce:
                    return "驰援友军";
                case OrderKind.Defend:
                    return "回防老家";
                default:
                    return "避战回城";
            }
        }

        private static string OutcomeText(Outcome outcome)
        {
            switch (outcome)
            {
                case Outcome.Arrived:
                    return "已达成";
                case Outcome.Gone:
                    return "目标消失";
                case Outcome.Overdue:
                    return "未到位";
                case Outcome.PlayerTook:
                    return "玩家覆盖";
                case Outcome.Stopped:
                    return "行动中止";
                default:
                    return "改道";
            }
        }

        private static AiBehavior ExpectedBehaviour(OrderKind kind)
        {
            switch (kind)
            {
                case OrderKind.Revenge:
                case OrderKind.Hunt:
                    return AiBehavior.EngageParty;
                case OrderKind.Reinforce:
                    return AiBehavior.GoToPoint;
                default:
                    return AiBehavior.GoToSettlement;
            }
        }

        private static void Tally(Outcome outcome)
        {
            switch (outcome)
            {
                case Outcome.Arrived:
                    _arrived++;
                    break;
                case Outcome.Gone:
                    _gone++;
                    break;
                case Outcome.Overdue:
                    _overdue++;
                    break;
                case Outcome.PlayerTook:
                    _playerTook++;
                    break;
                case Outcome.Stopped:
                    _stopped++;
                    break;
                default:
                    _diverted++;
                    break;
            }
        }

        /// <summary>每 24 游戏小时一行汇总，比逐条日志更容易看出驱动系统到底有没有兑现。</summary>
        private static void Summary(float now)
        {
            if (_lastSummaryHour < 0f)
            {
                _lastSummaryHour = now;
                return;
            }
            if (now - _lastSummaryHour < 24f)
            {
                return;
            }
            int total = _arrived + _gone + _overdue + _playerTook + _stopped + _diverted;
            if (total > 0)
            {
                Log.Info("[track] 汇总 达成=" + _arrived + " 消失=" + _gone + " 未到位=" + _overdue
                    + " 玩家覆盖=" + _playerTook + " 中止=" + _stopped + " 改道=" + _diverted
                    + " 在飞=" + Orders.Count);
            }
            _arrived = 0;
            _gone = 0;
            _overdue = 0;
            _playerTook = 0;
            _stopped = 0;
            _diverted = 0;
            _lastSummaryHour = now;
        }

        private static float NowHour()
        {
            return (float)CampaignTime.Now.ToHours;
        }

        private static string Id(MobileParty party)
        {
            try
            {
                return party == null || party.StringId == null ? string.Empty : party.StringId;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string PartyName(MobileParty party)
        {
            try
            {
                return party == null ? "?" : (party.Name == null ? party.StringId : party.Name.ToString());
            }
            catch
            {
                return "?";
            }
        }

        private static string SettlementName(Settlement settlement)
        {
            try
            {
                return settlement == null ? "?" : (settlement.Name == null ? settlement.StringId : settlement.Name.ToString());
            }
            catch
            {
                return "?";
            }
        }

        private static string F1(float value)
        {
            return value.ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}
