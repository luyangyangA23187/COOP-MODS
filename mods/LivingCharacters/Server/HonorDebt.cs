using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace LivingCharacters
{
    /// <summary>
    /// 恩情账本 + 每小时报恩巡检（PM 1.0.0.4 `HonorDebtBehavior` 的服务端移植）。
    /// PM 用 Hero.MainHero 当「玩家」；Coop 里有任意多个在线玩家，所以「玩家」一律走 PlayerProbe，
    /// 账本本身仍是全局一张（与 PM 一致）：谁释放/救下了敌方领主，那个家族就欠「玩家」这份恩情。
    /// 债务不过期；只有欠恩领主亲手救下 / 释放玩家阵营成员时结清。
    /// 只在服务端：入口判定 Env.IsServer，行军指令只在这里下发。
    /// </summary>
    internal static class HonorDebt
    {
        // PM 值：围城救援 / 追击救援的门槛，改之前先对照 PM ConsiderRescueOrder 的同名分支。
        private const int DungeonMinMen = 60;
        private const float DungeonMaxDistance = 100f;
        private const int FieldMinMen = 40;
        private const float FieldMaxDistance = 80f;
        private const int CooldownDays = 2;          // PM 值：同一目标的再下令冷却
        private const int MinHeldDaysForDebt = 1;    // PM 值：至少关押 1 天，救援才算「特意来救」
        private const float DebtMemoryWeight = 0.18f; // PM 值：恩情记忆权重

        // 上限只受存档单条目 32767 字节约束，不是玩法数值。
        private const int MaxDebts = 200;
        private const int MaxSaveBytes = 24000;
        private const int MaxOrderKeys = 500;
        private const int MaxCaptivityRecords = 4000;

        private sealed class Debt
        {
            public string DebtorId;
            public string VictimId;
            public string VictimName;
            public string Context;
            public string Kind;      // release / rescue，同时进存档行与文案
            public float Score;      // 记忆权重（PM 0.18）
            public string PlayerId;  // 记账时在场的玩家英雄，只用于日志
        }

        private struct Candidate
        {
            public Hero Lord;
            public MobileParty Party;
            public float Priority;
        }

        private static readonly List<Debt> _debts = new List<Debt>();

        // 被俘天数：PM 的 _captivityIds/_captivityDays
        private static readonly List<string> _captivityIds = new List<string>();
        private static readonly List<int> _captivityDays = new List<int>();

        // 「玩家在押」兜底表（prisonerId -> 关押方玩家 heroId，party==null 时靠它还原 actor 与阵营）
        private static readonly Dictionary<string, string> _heldByPlayer =
            new Dictionary<string, string>(StringComparer.Ordinal);

        // 下令记录：key = "{lordId}|dungeon|{settlementId}" 或 "{lordId}|{captorId}"；
        // "reason|{target}" 是「无人驰援」文案的去重键（PM 的 _rescueOrderLordIds）
        private static readonly List<string> _orderKeys = new List<string>();
        private static readonly List<string> _orderCooldowns = new List<string>(); // "{key}|{day}"

        private static int _capWarnDay = -1;

        internal static bool Ready
        {
            get
            {
                return Env.IsServer && Config.Current.Enable && Config.Current.AiEnable
                    && Config.Current.AiHonorDebt;
            }
        }

        internal static int Count { get { return _debts.Count; } }

        /// <summary>这名领主是否还欠「玩家」恩情。PM `OwesPlayer`。</summary>
        internal static bool OwesPlayer(Hero hero)
        {
            if (hero == null || !hero.IsAlive) return false;
            string id = SafeId(hero);
            if (id.Length == 0) return false;
            for (int i = 0; i < _debts.Count; i++)
            {
                if (_debts[i] != null && string.Equals(_debts[i].DebtorId, id, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>PM `DescribeDebt`：用在日志里说明「为什么这人愿意来」。</summary>
        internal static string DescribeDebt(Hero hero)
        {
            string id = SafeId(hero);
            for (int i = 0; i < _debts.Count; i++)
            {
                Debt debt = _debts[i];
                if (debt == null || !string.Equals(debt.DebtorId, id, StringComparison.Ordinal)) continue;
                string context = string.IsNullOrEmpty(debt.Context) ? "旧日的一次营救或释放" : debt.Context;
                return "你曾通过" + context + "帮助 " + debt.VictimName + " 重获自由；这份恩情尚未偿还。";
            }
            return string.Empty;
        }

        // ── 事件入口：HeroPrisonerTaken ─────────────────────────────

        /// <summary>PM `OnTaken`：记下被俘起始日，并标出「玩家在押」。与债务条数无关。</summary>
        internal static void OnPrisonerTaken(PartyBase captor, Hero prisoner)
        {
            if (!Ready) return;
            try
            {
                string id = SafeId(prisoner);
                if (id.Length == 0) return;

                if (IsPlayerCustody(captor))
                {
                    _heldByPlayer[id] = SafeId(PlayerActorOf(captor));
                }

                int index = _captivityIds.IndexOf(id);
                if (index >= 0)
                {
                    if (index < _captivityDays.Count) _captivityDays[index] = Today();
                    return;
                }
                if (_captivityIds.Count >= MaxCaptivityRecords)
                {
                    _captivityIds.RemoveAt(0);
                    if (_captivityDays.Count > 0) _captivityDays.RemoveAt(0);
                }
                _captivityIds.Add(id);
                _captivityDays.Add(Today());
            }
            catch (Exception e)
            {
                Log.Error("[debt] 记录被俘起始日失败", e);
            }
        }

        // ── 事件入口：HeroPrisonerReleased ─────────────────────────

        /// <summary>PM `OnReleased`：分支顺序与判定条件照抄，只把 MainHero 换成 PlayerProbe 判定。</summary>
        internal static void OnPrisonerReleased(Hero prisoner, PartyBase party, IFaction captorFaction,
            EndCaptivityDetail detail, bool showNotification)
        {
            if (!Ready) return;
            try
            {
                if (prisoner == null) return;
                string prisonerId = SafeId(prisoner);
                if (prisonerId.Length == 0) return;

                // flag：这名俘虏此前是否属于「玩家在押」
                string heldPlayerId = null;
                bool hadHeld = _heldByPlayer.TryGetValue(prisonerId, out heldPlayerId);
                bool inPlayerCustody = IsPlayerCustody(party) || (party == null && hadHeld);
                _heldByPlayer.Remove(prisonerId);

                int heldDays = TakeHeldDays(prisonerId);

                // 服务端没有本地对话（PM 的 flag2），保留变量只为和 PM 的分支一一对应
                bool releasedInPlayerTalk = false;
                if (detail == EndCaptivityDetail.ReleasedAfterBattle && inPlayerCustody)
                {
                    releasedInPlayerTalk = IsTalkingTo(prisoner);
                }

                // ① 战场解俘：救援者是胜方统领。PM 拿不到救援者时挂 pending 由战斗结束补匹配，这里只走即时路径。
                if (detail == EndCaptivityDetail.ReleasedAfterBattle && !inPlayerCustody
                    && !releasedInPlayerTalk && prisoner.IsAlive)
                {
                    Hero rescuer = OtherSideLeader(party);
                    if (rescuer != null && rescuer != prisoner)
                    {
                        HandleRescue(prisoner, rescuer,
                            party != null && party.IsSettlement ? "城镇或城堡战斗救援" : "野战救援", heldDays);
                    }
                }

                // ② 玩家亲手放人（等值于 PM 的 (int)detail == 4 或玩家对话）
                if (detail != EndCaptivityDetail.ReleasedByChoice && !releasedInPlayerTalk) return;
                if (prisoner.IsDead) return;

                Hero playerActor = PlayerActorOf(party);
                if (playerActor == null && !string.IsNullOrEmpty(heldPlayerId))
                {
                    Hero fallback = Hero.Find(heldPlayerId);
                    if (fallback != null && fallback.IsAlive) playerActor = fallback;
                }
                IFaction captorSide = captorFaction
                    ?? (party != null ? party.MapFaction : null)
                    ?? (playerActor != null ? playerActor.MapFaction : null);
                bool crossFactionWar = prisoner.MapFaction != null && captorSide != null
                    && prisoner.MapFaction != captorSide && captorSide.IsAtWarWith(prisoner.MapFaction);

                // 玩家释放了敌方领主 → 领主本人与近亲记账
                if (inPlayerCustody && crossFactionWar && prisoner.IsLord && prisoner.Clan != null
                    && !IsPlayerClan(prisoner.Clan) && !prisoner.Clan.IsBanditFaction)
                {
                    AddDebts(prisoner, true, "战后主动释放", playerActor);
                    return;
                }

                // 反过来：敌方领主释放了玩家阵营的人 → 他欠的恩情已还清
                if (inPlayerCustody || !crossFactionWar || party == null || party.LeaderHero == null) return;
                if (!IsPlayerSide(prisoner)) return;
                ClearDebtsOf(party.LeaderHero, "释放了", prisoner);
            }
            catch (Exception e)
            {
                Log.Error("[debt] 俘虏释放结算失败", e);
            }
        }

        // ── 每小时：报恩巡检 ───────────────────────────────────────

        internal static void OnHourlyTick()
        {
            if (!Ready) return;
            try
            {
                PruneDeadDebtors();

                List<Hero> imprisoned = new List<Hero>();
                foreach (Hero hero in Hero.AllAliveHeroes)
                {
                    if (hero != null && hero.IsPrisoner && IsPlayerHero(hero)) imprisoned.Add(hero);
                }
                if (imprisoned.Count == 0)
                {
                    // PM：玩家没被俘 → 下令表与冷却表一起清空，下次被俘重新开始
                    if (_orderKeys.Count > 0) _orderKeys.Clear();
                    if (_orderCooldowns.Count > 0) _orderCooldowns.Clear();
                    return;
                }
                for (int i = 0; i < imprisoned.Count; i++)
                {
                    try
                    {
                        ConsiderRescueOrder(imprisoned[i]);
                    }
                    catch (Exception e)
                    {
                        Log.Error("[debt] 报恩巡检失败：" + Name(imprisoned[i]), e);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[debt] 报恩巡检失败", e);
            }
        }

        private static void ConsiderRescueOrder(Hero player)
        {
            PartyBase prisonerParty = player.PartyBelongedToAsPrisoner;
            MobileParty captor = prisonerParty != null ? prisonerParty.MobileParty : null;
            Settlement prison = prisonerParty != null ? prisonerParty.Settlement : null;
            if (captor == null && prison == null) return;

            if (captor == null)
            {
                ConsiderDungeonRescue(player, prison);
                return;
            }
            ConsiderFieldRescue(player, captor);
        }

        private static void ConsiderDungeonRescue(Hero player, Settlement prison)
        {
            // PM：关押方必须与玩家同阵营处于战争，否则欠恩领主「无法合法攻打」
            if (prison == null || prison.MapFaction == null || player.MapFaction == null
                || !prison.MapFaction.IsAtWarWith(player.MapFaction))
            {
                LogNoRescue("dungeon|" + SafeId(prison),
                    "你被关在 " + Name(prison) + "，但关押方目前没有与你的阵营处于战争状态。欠恩领主无法合法攻打这里，因此没有发起围城救援。");
                return;
            }

            string suffix = "|dungeon|" + SafeId(prison);
            if (HasOrderInFlight(suffix, null, prison)) return;

            List<Candidate> list = PickCandidates(player, prison, null, true);
            if (list.Count == 0)
            {
                LogNoRescue("dungeon|" + SafeId(prison), BuildNoRescueReason(player, Name(prison), null, true));
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                Hero lord = list[i].Lord;
                MobileParty party = list[i].Party;
                if (lord == null || party == null) continue;
                string key = SafeId(lord) + suffix;
                if (_orderKeys.Contains(key)) continue;
                if (party.IsCurrentlyAtSea && !prison.HasPort) continue;

                party.SetMoveBesiegeSettlement(prison, MobileParty.NavigationType.Default);
                MarkRescueOrder(key);
                Log.Info("[debt] 驰援围城：" + Name(lord) + " 记得旧日恩情（" + DescribeDebt(lord) + "），"
                    + "得知 " + Name(player) + " 被关押在 " + Name(prison) + "，率 " + party.MemberRoster.TotalManCount
                    + " 人前往围城救援。此刻尚未救出。");
                MemoryStore.Instance.Record("debt_siege_rescue", lord, player, 0.16f, 1f,
                    "我得知玩家被关押在 " + Name(prison) + "，率军前往围城救援。",
                    "honor-rescue-siege|" + SafeId(lord) + "|" + SafeId(prison) + "|" + Today(), null);
                return; // PM：每小时只派一名
            }
        }

        private static void ConsiderFieldRescue(Hero player, MobileParty captor)
        {
            string captorName = captor.LeaderHero != null ? Name(captor.LeaderHero) : Name(captor);
            if (captor.IsDisbanding || captor.MapFaction == null || player.MapFaction == null
                || !captor.MapFaction.IsAtWarWith(player.MapFaction))
            {
                LogNoRescue("field|" + SafeId(captor),
                    "你正由 " + captorName + " 押送，但押送方与我方当前并未处于战争状态。欠恩领主不能合法发动追击，暂时无人出手。");
                return;
            }

            string suffix = "|" + SafeId(captor);
            if (HasOrderInFlight(suffix, captor, null)) return;

            List<Candidate> list = PickCandidates(player, null, captor, false);
            if (list.Count == 0)
            {
                Hero captorHero = captor.LeaderHero;
                LogNoRescue("field|" + SafeId(captor), BuildNoRescueReason(player, captorName, captorHero, false));
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                Hero lord = list[i].Lord;
                MobileParty party = list[i].Party;
                if (lord == null || party == null) continue;
                string key = SafeId(lord) + suffix;
                if (_orderKeys.Contains(key)) continue;
                if (party.IsCurrentlyAtSea != captor.IsCurrentlyAtSea) continue;

                party.SetMoveEngageParty(captor, MobileParty.NavigationType.Default);
                MarkRescueOrder(key);
                Log.Info("[debt] 驰援追击：" + Name(lord) + " 记得旧日恩情（" + DescribeDebt(lord) + "），"
                    + "得知 " + Name(player) + " 正被 " + captorName + " 押送，率 " + party.MemberRoster.TotalManCount
                    + " 人下令追击。此刻尚未救出。");
                MemoryStore.Instance.Record("debt_pursuit", lord, player, 0.18f, 1f,
                    "我率部追击押送玩家的敌军，试图救其脱困。",
                    "honor-rescue-pursuit|" + SafeId(lord) + "|" + SafeId(captor) + "|" + Today(), null);
                return; // PM：每小时只派一名
            }
        }

        /// <summary>PM 的候选筛选：同阵营的欠恩领主、部队可自由行动、兵力与距离达标、优先级 >= 0。</summary>
        private static List<Candidate> PickCandidates(Hero player, Settlement prison, MobileParty captor, bool dungeon)
        {
            List<Candidate> list = new List<Candidate>();
            int minMen = dungeon ? DungeonMinMen : FieldMinMen;
            float maxDistance = dungeon ? DungeonMaxDistance : FieldMaxDistance;

            foreach (Hero hero in Hero.AllAliveHeroes)
            {
                if (hero == null || hero == player) continue;
                if (!OwesPlayer(hero)) continue;
                if (hero.MapFaction == null || hero.MapFaction != player.MapFaction) continue;
                MobileParty party = hero.PartyBelongedTo;
                if (party == null) continue;
                // PM：军团、战斗、围城中、在定居点里、解散中的部队都不出动
                if (party.Army != null || party.MapEvent != null || party.SiegeEvent != null) continue;
                if (party.CurrentSettlement != null || party.IsDisbanding) continue;
                if (hero.IsPrisoner) continue;
                // Coop 取代 PM 的 `party != MobileParty.MainParty`：玩家部队不替玩家跑腿
                if (PlayerProbe.Of(party) != PlayerKind.NotPlayer) continue;
                if (party.MemberRoster.TotalManCount < minMen) continue;

                float distance = dungeon
                    ? party.GetPosition2D.Distance(prison.GatePosition.ToVec2())
                    : party.GetPosition2D.Distance(captor.GetPosition2D);
                if (distance > maxDistance) continue;

                // PM 值：关系 + 忠诚 × 20，负值不出手
                float priority = hero.GetRelation(player) + PersonalityCalculator.Compute(hero).Loyalty * 20f;
                if (priority < 0f) continue;

                Candidate candidate;
                candidate.Lord = hero;
                candidate.Party = party;
                candidate.Priority = priority;
                list.Add(candidate);
            }
            list.Sort(delegate (Candidate a, Candidate b) { return b.Priority.CompareTo(a.Priority); });
            return list;
        }

        /// <summary>PM：同一目标已有在飞指令或处于冷却时，整个分支不再下令（并顺手清掉过期的 key）。</summary>
        private static bool HasOrderInFlight(string suffix, MobileParty targetParty, Settlement targetSettlement)
        {
            for (int i = _orderKeys.Count - 1; i >= 0; i--)
            {
                string key = _orderKeys[i];
                if (key == null || key.StartsWith("reason|", StringComparison.Ordinal)) continue;
                if (!key.EndsWith(suffix, StringComparison.Ordinal)) continue;
                if (IsRescueOrderActive(key, targetParty, targetSettlement) || IsRescueOrderCoolingDown(key)) return true;
                _orderKeys.RemoveAt(i);
            }
            return false;
        }

        private static bool IsRescueOrderActive(string orderKey, MobileParty targetParty, Settlement targetSettlement)
        {
            string[] parts = orderKey != null ? orderKey.Split('|') : null;
            if (parts == null || parts.Length < 2) return false;

            Hero lord = null;
            foreach (Hero hero in Hero.AllAliveHeroes)
            {
                if (hero == null || hero.IsPrisoner) continue;
                if (!string.Equals(SafeId(hero), parts[0], StringComparison.Ordinal)) continue;
                lord = hero;
                break;
            }
            MobileParty party = lord != null ? lord.PartyBelongedTo : null;
            if (party == null || party.IsDisbanding) return false;

            if (targetSettlement != null)
            {
                return party.BesiegedSettlement == targetSettlement
                    || party.TargetSettlement == targetSettlement
                    || party.ShortTermTargetSettlement == targetSettlement;
            }
            if (targetParty == null) return false;
            if (party.TargetParty == targetParty || party.ShortTermTargetParty == targetParty) return true;

            MapEvent mapEvent = party.MapEvent;
            if (mapEvent == null) return false;
            return SideContains(mapEvent.AttackerSide, targetParty) || SideContains(mapEvent.DefenderSide, targetParty);
        }

        private static bool SideContains(MapEventSide side, MobileParty target)
        {
            if (side == null || target == null || side.Parties == null) return false;
            for (int i = 0; i < side.Parties.Count; i++)
            {
                MapEventParty entry = side.Parties[i];
                if (entry != null && entry.Party != null && entry.Party.MobileParty == target) return true;
            }
            return false;
        }

        private static bool IsRescueOrderCoolingDown(string orderKey)
        {
            int now = Today();
            for (int i = _orderCooldowns.Count - 1; i >= 0; i--)
            {
                string entry = _orderCooldowns[i];
                if (string.IsNullOrEmpty(entry)) continue;
                int sep = entry.LastIndexOf('|');
                if (sep <= 0) continue;
                int day;
                if (!int.TryParse(entry.Substring(sep + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out day)) continue;
                if (now - day > CooldownDays) // PM 值：冷却 2 天
                {
                    _orderCooldowns.RemoveAt(i);
                    continue;
                }
                if (string.Equals(entry.Substring(0, sep), orderKey, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static void MarkRescueOrder(string orderKey)
        {
            if (!_orderKeys.Contains(orderKey)) _orderKeys.Add(orderKey);
            for (int i = _orderCooldowns.Count - 1; i >= 0; i--)
            {
                string entry = _orderCooldowns[i];
                if (entry != null && entry.StartsWith(orderKey + "|", StringComparison.Ordinal)) _orderCooldowns.RemoveAt(i);
            }
            _orderCooldowns.Add(orderKey + "|" + Today());
            TrimCaps();
        }

        private static void LogNoRescue(string targetKey, string explanation)
        {
            if (string.IsNullOrEmpty(targetKey)) return;
            if (_orderKeys.Contains("reason|" + targetKey)) return; // PM：同一目标只推一次原因
            _orderKeys.Add("reason|" + targetKey);
            TrimCaps();
            // PM 用事件面板把「为什么没人来」推给玩家；服务端没有面板，落到日志（玩家侧若要显示需另加广播）
            Log.Info("[debt] 无人驰援：" + explanation);
        }

        /// <summary>PM `BuildNoRescueReason` 的四段文案。</summary>
        private static string BuildNoRescueReason(Hero player, string targetName, Hero captorLeader, bool dungeon)
        {
            string caption = captorLeader != null ? Name(captorLeader) : targetName;
            int debtors = 0;
            bool anySameFaction = false;
            foreach (Hero hero in Hero.AllAliveHeroes)
            {
                if (hero == null || hero == player || !OwesPlayer(hero)) continue;
                debtors++;
                if (player.MapFaction != null && hero.MapFaction == player.MapFaction) anySameFaction = true;
            }
            if (debtors == 0)
            {
                return dungeon
                    ? "你被关在 " + targetName + "，但目前没有仍记着你这份恩情的在世领主，因此无人发起围城救援。"
                    : "你正被 " + caption + " 押送，但目前没有仍记着你这份恩情的在世领主，因此无人前来追击。";
            }
            if (!anySameFaction)
            {
                return dungeon
                    ? "你被关在 " + targetName + "。虽有领主欠你恩情，但他们都不在你的阵营，无法组织围城救援。"
                    : "你正被 " + caption + " 押送。虽有领主欠你恩情，但他们都不在你的阵营，无法合法追击。";
            }
            return dungeon
                ? "你被关在 " + targetName + "。我方确有欠恩领主，但眼下无人同时满足出战、兵力至少六十人且距关押地一百以内等条件；他们可能正在军团、战斗或围城中，或尚未赶到。"
                : "你正被 " + caption + " 押送。我方确有欠恩领主，但眼下无人同时满足可自由行动、兵力至少四十人且距押送队八十以内等条件；他们可能正在军团、战斗或围城中，或尚未赶到。";
        }

        // ── 记账 / 结清 ───────────────────────────────────────────

        /// <summary>PM `AddDebts`：prisoner 本人与近亲（kinOnly 时）成为债务人。</summary>
        private static void AddDebts(Hero prisoner, bool kinOnly, string context, Hero actor)
        {
            if (prisoner == null || !prisoner.IsLord || prisoner.Clan == null) return;
            if (IsPlayerClan(prisoner.Clan)) return;      // PM：玩家家族不进账本
            if (prisoner.Clan.IsBanditFaction) return;    // PM：强盗家族不进账本
            if (_debts.Count >= MaxDebts)
            {
                WarnCap();
                return;
            }

            string prisonerId = SafeId(prisoner);
            if (prisonerId.Length == 0) return;

            List<Hero> candidates = new List<Hero>();
            foreach (Hero hero in Hero.AllAliveHeroes)
            {
                if (hero != null && IsCloseRelative(hero, prisoner)) candidates.Add(hero);
            }
            if (!kinOnly)
            {
                candidates.Add(prisoner);
                if (prisoner.Clan.Leader != null) candidates.Add(prisoner.Clan.Leader);
            }

            string contextText = string.IsNullOrEmpty(context) ? "帮助其亲属重获自由" : context;
            // PM 用 context 里有没有「释放」二字区分「营救」与「释放」
            bool rescueKind = context != null && context.IndexOf("释放", StringComparison.Ordinal) < 0;

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            int added = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                Hero debtor = candidates[i];
                if (debtor == null || !debtor.IsAlive) continue;
                string debtorId = SafeId(debtor);
                if (debtorId.Length == 0 || !seen.Add(debtorId)) continue;
                if (IsPlayerHero(debtor) || IsPlayerClan(debtor.Clan)) continue;
                if (AlreadyOwes(debtorId, prisonerId)) continue;
                if (_debts.Count >= MaxDebts)
                {
                    WarnCap();
                    break;
                }

                _debts.Add(new Debt
                {
                    DebtorId = debtorId,
                    VictimId = prisonerId,
                    VictimName = Name(prisoner),
                    Context = contextText,
                    Kind = rescueKind ? "rescue" : "release",
                    Score = DebtMemoryWeight,
                    PlayerId = SafeId(actor)
                });
                added++;

                // PM 文案（照抄）："玩家通过{context}帮助家族成员 {prisoner} 重获自由"
                MemoryStore.Instance.Record(rescueKind ? "debt_rescue" : "debt_release", debtor, actor,
                    DebtMemoryWeight, 1f,
                    "玩家通过" + contextText + "帮助家族成员 " + Name(prisoner) + " 重获自由",
                    "liberation-debt|" + debtorId + "|" + prisonerId + "|" + Today(),
                    prisonerId);
            }

            // 被救者本人对玩家的记忆（PM 权重 0.2，无条件记）
            if (actor != null && actor != prisoner)
            {
                MemoryStore.Instance.Record(rescueKind ? "debt_rescued" : "debt_released", prisoner, actor,
                    0.2f, 1f, "玩家通过" + contextText + "使我重获自由。",
                    "prisoner-liberated|" + prisonerId + "|" + Today(), prisonerId);
            }

            if (added > 0)
            {
                Log.Info("[debt] 记账：" + Name(prisoner) + " 经「" + contextText + "」获释，"
                    + added + " 名家族领主欠玩家恩情（债务共 " + _debts.Count + " 条）");
            }
        }

        /// <summary>PM `HandleRescue`：战场救援入口。玩家救下敌方领主 → 记账；玩家被救 → 救援者还债。</summary>
        private static void HandleRescue(Hero prisoner, Hero rescuer, string rescueContext, int heldDays)
        {
            if (prisoner == null || rescuer == null || prisoner == rescuer) return;

            // PM 权重 0.24：被救者记住救援者
            MemoryStore.Instance.Record("debt_rescue", prisoner, rescuer, 0.24f, 1f,
                Name(rescuer) + "通过" + rescueContext + "将我救出。",
                "rescue-memory|" + SafeId(prisoner) + "|" + SafeId(rescuer) + "|" + Today(), SafeId(prisoner));
            // PM 会把「玩家家族成员被救」那条 0.2 记在 MainHero 身上（rescuer 是玩家本人时跳过，否则同 pair 累加）。
            // Coop 没有唯一的玩家：被救者若在玩家家族里，就记在该家族的玩家族长身上。
            if (!IsPlayerHero(rescuer) && prisoner.Clan != null && IsPlayerClan(prisoner.Clan))
            {
                Hero patron = prisoner.Clan.Leader;
                if (patron != null && patron != prisoner && patron != rescuer && IsPlayerHero(patron))
                {
                    MemoryStore.Instance.Record("debt_rescue", patron, rescuer, 0.2f, 1f,
                        Name(rescuer) + "在战后救出了 " + Name(prisoner) + "。",
                        "rescue-memory|" + SafeId(prisoner) + "|" + SafeId(rescuer) + "|" + Today() + "|patron",
                        SafeId(prisoner));
                }
            }

            // PM 的 flag：被救者阵营与救援者阵营是否交战
            bool prisonerAtWarWithRescuer = rescuer.MapFaction != null && prisoner.MapFaction != null
                && prisoner.MapFaction != rescuer.MapFaction
                && prisoner.MapFaction.IsAtWarWith(rescuer.MapFaction);

            if (IsPlayerHero(rescuer))
            {
                // PM：越狱救援，或至少押满 1 天，才算「特意来救」→ 记恩
                if ((rescueContext == "地牢越狱" || heldDays >= MinHeldDaysForDebt) && !prisonerAtWarWithRescuer)
                {
                    bool kinOnly = prisoner.MapFaction != null && prisoner.MapFaction == rescuer.MapFaction;
                    AddDebts(prisoner, kinOnly, rescueContext, rescuer);
                }
                return;
            }

            // 玩家阵营的人被非玩家救下 → 救援者的恩情还清
            if (!IsPlayerSide(prisoner)) return;
            ClearDebtsOf(rescuer, "营救了", prisoner);
        }

        private static bool AlreadyOwes(string debtorId, string victimId)
        {
            for (int i = 0; i < _debts.Count; i++)
            {
                Debt debt = _debts[i];
                if (debt == null) continue;
                if (string.Equals(debt.DebtorId, debtorId, StringComparison.Ordinal)
                    && string.Equals(debt.VictimId, victimId, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static void ClearDebtsOf(Hero lord, string verb, Hero freed)
        {
            string lordId = SafeId(lord);
            if (lordId.Length == 0) return;
            bool removed = false;
            for (int i = _debts.Count - 1; i >= 0; i--)
            {
                if (_debts[i] != null && string.Equals(_debts[i].DebtorId, lordId, StringComparison.Ordinal))
                {
                    _debts.RemoveAt(i);
                    removed = true;
                }
            }
            if (removed)
            {
                // PM 文案："[荣誉债] {leader} {verb} {prisoner}，此前的荣誉债已结清。"
                Log.Info("[debt] 结清：" + Name(lord) + " " + verb + " " + Name(freed) + "，此前的恩情已还清");
            }
        }

        /// <summary>PM `IsCloseRelative`：配偶、父母、子女、兄弟姐妹（有向，照抄 FamilyGriefBehavior）。</summary>
        private static bool IsCloseRelative(Hero relative, Hero victim)
        {
            if (relative == null || victim == null || relative == victim) return false;
            if (relative == victim.Spouse) return true;
            if (relative == victim.Father || relative == victim.Mother) return true;
            return ContainsHero(victim.Children, relative) || ContainsHero(victim.Siblings, relative);
        }

        private static bool ContainsHero(IEnumerable<Hero> list, Hero hero)
        {
            if (list == null) return false;
            foreach (Hero item in list)
            {
                if (item == hero) return true;
            }
            return false;
        }

        private static void PruneDeadDebtors()
        {
            if (_debts.Count == 0) return;
            for (int i = _debts.Count - 1; i >= 0; i--)
            {
                Debt debt = _debts[i];
                if (debt == null)
                {
                    _debts.RemoveAt(i);
                    continue;
                }
                Hero debtor;
                try
                {
                    debtor = Hero.Find(debt.DebtorId);
                }
                catch
                {
                    continue;
                }
                if (debtor == null || !debtor.IsAlive) _debts.RemoveAt(i);
            }
        }

        private static int TakeHeldDays(string prisonerId)
        {
            int index = _captivityIds.IndexOf(prisonerId);
            int days = 0;
            if (index >= 0 && index < _captivityDays.Count) days = Today() - _captivityDays[index];
            if (index >= 0)
            {
                _captivityIds.RemoveAt(index);
                if (index < _captivityDays.Count) _captivityDays.RemoveAt(index);
            }
            return days;
        }

        // ── 存档 ─────────────────────────────────────────────────

        /// <summary>
        /// 每行一条：`{debtorId}|{kind}:{victimId}|{score}`。行格式只有三列（'|' 分隔），
        /// 所以把被救者 id 挂在 kind 后面用冒号分开，否则读档后说不清这份恩情从谁身上来。
        /// </summary>
        internal static string Serialize()
        {
            if (_debts.Count == 0) return string.Empty;
            StringBuilder builder = new StringBuilder(_debts.Count * 64);
            int bytes = 0;
            int kept = 0;
            for (int i = 0; i < _debts.Count; i++)
            {
                Debt debt = _debts[i];
                if (debt == null || string.IsNullOrEmpty(debt.DebtorId) || string.IsNullOrEmpty(debt.VictimId)) continue;
                string line = debt.DebtorId + "|"
                    + (string.IsNullOrEmpty(debt.Kind) ? "release" : debt.Kind) + ":"
                    + debt.VictimId + "|"
                    + debt.Score.ToString("0.###", CultureInfo.InvariantCulture) + "\n";
                int lineBytes = Encoding.UTF8.GetByteCount(line);
                if (bytes + lineBytes > MaxSaveBytes)
                {
                    Log.Warn("[debt] 恩情存档超过 " + MaxSaveBytes + " 字节上限，保留 " + kept + "/" + _debts.Count + " 条");
                    break;
                }
                builder.Append(line);
                bytes += lineBytes;
                kept++;
            }
            return builder.ToString();
        }

        internal static void Load(string text)
        {
            Clear();
            if (string.IsNullOrEmpty(text)) return;

            string[] lines = text.Split('\n');
            int loaded = 0;
            int skipped = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line == null) continue;
                line = line.Trim();
                if (line.Length == 0) continue;

                string[] parts = line.Split('|');
                if (parts.Length != 3 || parts[0].Length == 0) { skipped++; continue; }

                string kindPart = parts[1] ?? string.Empty;
                int sep = kindPart.IndexOf(':');
                string kind = sep > 0 ? kindPart.Substring(0, sep) : kindPart;
                string victimId = sep > 0 ? kindPart.Substring(sep + 1) : string.Empty;
                if (kind.Length == 0) kind = "release";

                float score;
                if (!float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out score)
                    || score <= 0f)
                {
                    score = DebtMemoryWeight;
                }

                if (_debts.Count >= MaxDebts) { skipped++; continue; }
                _debts.Add(new Debt
                {
                    DebtorId = parts[0],
                    VictimId = victimId,
                    VictimName = ResolveName(victimId),
                    Context = kind == "rescue" ? "战场营救" : "战后释放",
                    Kind = kind,
                    Score = score,
                    PlayerId = string.Empty
                });
                loaded++;
            }

            RefreshHeld();
            Log.Info("[debt] 读档：债务 " + loaded + " 条" + (skipped > 0 ? "，跳过 " + skipped + " 行" : ""));
        }

        internal static void Clear()
        {
            _debts.Clear();
            _captivityIds.Clear();
            _captivityDays.Clear();
            _heldByPlayer.Clear();
            _orderKeys.Clear();
            _orderCooldowns.Clear();
            _capWarnDay = -1;
        }

        /// <summary>读档后重建「玩家在押」标记（PM `RefreshHeld`）。</summary>
        internal static void RefreshHeld()
        {
            _heldByPlayer.Clear();
            try
            {
                foreach (Hero hero in Hero.AllAliveHeroes)
                {
                    if (hero == null || !hero.IsPrisoner) continue;
                    PartyBase captor = hero.PartyBelongedToAsPrisoner;
                    if (IsPlayerCustody(captor))
                    {
                        string hid = SafeId(hero);
                        if (hid.Length > 0) _heldByPlayer[hid] = SafeId(PlayerActorOf(captor));
                    }
                }
            }
            catch (Exception e)
            {
                // 读档早期 Campaign 可能还没就绪：不阻断加载，标记下个 tick 由 OnPrisonerTaken 重新积累
                Log.Warn("[debt] 重建在押标记失败：" + e.Message);
            }
        }

        // ── 判定助手 ─────────────────────────────────────────────

        private static bool IsPlayerHero(Hero hero)
        {
            if (hero == null) return false;
            try
            {
                return PlayerProbe.Of(hero) == PlayerKind.Player;
            }
            catch (Exception e)
            {
                Log.Error("[debt] PlayerProbe.Of(Hero) 失败", e);
                return false;
            }
        }

        private static bool IsPlayerClan(Clan clan)
        {
            if (clan == null) return false;
            try
            {
                return PlayerProbe.Of(clan) == PlayerKind.Player;
            }
            catch (Exception e)
            {
                Log.Error("[debt] PlayerProbe.Of(Clan) 失败", e);
                return false;
            }
        }

        /// <summary>PM 的 `prisoner == MainHero || prisoner.Clan == MainHero.Clan`，Coop 版：任一玩家或其家族。</summary>
        private static bool IsPlayerSide(Hero hero)
        {
            if (hero == null) return false;
            return IsPlayerHero(hero) || IsPlayerClan(hero.Clan);
        }

        /// <summary>PM `IsPlayerCustody`：玩家直属部队，或玩家家族占有的定居点。</summary>
        private static bool IsPlayerCustody(PartyBase party)
        {
            if (party == null) return false;
            MobileParty mobile = party.MobileParty;
            if (mobile != null)
            {
                try
                {
                    return PlayerProbe.Of(mobile) == PlayerKind.Player;
                }
                catch (Exception e)
                {
                    Log.Error("[debt] PlayerProbe.Of(MobileParty) 失败", e);
                    return false;
                }
            }
            if (party.IsSettlement)
            {
                Settlement settlement = party.Settlement;
                return settlement != null && IsPlayerClan(settlement.OwnerClan);
            }
            return false;
        }

        /// <summary>记账时「玩家」的实体化：玩家直属部队的领主，或玩家家族定居点的族长。</summary>
        private static Hero PlayerActorOf(PartyBase party)
        {
            if (party == null) return null;
            MobileParty mobile = party.MobileParty;
            if (mobile != null && IsPlayerHero(mobile.LeaderHero)) return mobile.LeaderHero;
            if (party.IsSettlement && party.Settlement != null)
            {
                Clan clan = party.Settlement.OwnerClan;
                if (IsPlayerClan(clan) && clan.Leader != null && IsPlayerHero(clan.Leader)) return clan.Leader;
            }
            return null;
        }

        private static Hero OtherSideLeader(PartyBase party)
        {
            if (party == null) return null;
            MapEventSide side = party.MapEventSide;
            if (side == null && party.Settlement != null && party.Settlement.Party != null)
            {
                side = party.Settlement.Party.MapEventSide;
            }
            if (side == null) return null;
            MapEventSide other = side.OtherSide;
            if (other == null || other.LeaderParty == null) return null;
            return other.LeaderParty.LeaderHero;
        }

        private static bool IsTalkingTo(Hero prisoner)
        {
            try
            {
                Campaign campaign = Campaign.Current;
                if (campaign == null || campaign.ConversationManager == null) return false;
                if (!campaign.ConversationManager.IsConversationInProgress) return false;
                return Hero.OneToOneConversationHero == prisoner;
            }
            catch
            {
                return false;
            }
        }

        private static void TrimCaps()
        {
            while (_orderKeys.Count > MaxOrderKeys) _orderKeys.RemoveAt(0);
            while (_orderCooldowns.Count > MaxOrderKeys) _orderCooldowns.RemoveAt(0);
        }

        private static void WarnCap()
        {
            int today = Today();
            if (_capWarnDay == today) return;
            _capWarnDay = today;
            Log.Warn("[debt] 恩情账本已达上限 " + MaxDebts + " 条，本次不再记账（老债务随结清/死亡清理）");
        }

        private static string ResolveName(string heroId)
        {
            if (string.IsNullOrEmpty(heroId)) return string.Empty;
            try
            {
                Hero hero = Hero.Find(heroId);
                return hero != null ? Name(hero) : heroId;
            }
            catch
            {
                return heroId;
            }
        }

        private static int Today()
        {
            try
            {
                return (int)CampaignTime.Now.ToDays;
            }
            catch
            {
                return 0;
            }
        }

        // ── 空安全取值 ───────────────────────────────────────────

        private static string SafeId(Hero hero)
        {
            try
            {
                return hero == null || hero.StringId == null ? string.Empty : hero.StringId;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string SafeId(Settlement settlement)
        {
            try
            {
                return settlement == null || settlement.StringId == null ? string.Empty : settlement.StringId;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string SafeId(MobileParty party)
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

        private static string Name(Settlement settlement)
        {
            try
            {
                return settlement == null || settlement.Name == null ? "某地" : settlement.Name.ToString();
            }
            catch
            {
                return "某地";
            }
        }

        private static string Name(MobileParty party)
        {
            try
            {
                return party == null || party.Name == null ? "某支队伍" : party.Name.ToString();
            }
            catch
            {
                return "某支队伍";
            }
        }
    }
}
