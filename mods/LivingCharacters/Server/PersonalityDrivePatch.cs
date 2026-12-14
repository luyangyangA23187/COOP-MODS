using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace LivingCharacters
{
    /// <summary>PM PersonalityDrivePatch：追击/扑弱可后置 GetBestInitiativeBehavior；驰援/回防必须改在 HourlyTick 下令，原因见 OnHourlyTick。
    /// PM 限流：每游戏小时最多 ai_drive_per_hour 支（默认 3），同一部队 6 小时一次。</summary>
    internal static class PersonalityDrivePatch
    {
        public static bool Installed { get; private set; }
        public static string LastError = string.Empty;

        private const string HarmonyId = "LivingCharacters.PersonalityDrive";

        private const float CooldownHours = 6f;

        private const float WeakEnough = 0.5f;

        /// <summary>找敌人的最大地图距离（PM 是 45，我们放宽到 80，因为我们的向量分布不同）。</summary>
        private const float HuntRadius = 45f;

        /// <summary>找「宿敌」的半径（PM 就是 50）。</summary>
        private const float RivalRadius = 50f;

        /// <summary>找「正在挨打的友军」的半径（PM 就是 60）。</summary>
        private const float ReinforceRadius = 60f;

        /// <summary>离家多远才值得回防（PM 就是 30）。</summary>
        private const float HomeFarEnough = 30f;

        /// <summary>找「兵力压倒自己的敌军」的半径（PM 就是 25）。</summary>
        private const float WithdrawRadius = 25f;

        private static readonly Dictionary<string, float> LastDrivenHour =
            new Dictionary<string, float>(StringComparer.Ordinal);

        private static long _rateBucket = -1;
        private static int _drivenInBucket;

        private static int _checks;
        private static int _hits;
        private static int _reinforceChecked;
        private static int _reinforceFound;
        private static int _revengeChecked;
        private static int _revengeFound;
        private static int _huntChecked;
        private static int _noTarget;
        private static int _defendChecked;
        private static int _homeFar;
        private static int _homeBesieged;
        private static int _withdrawChecked;
        private static long _heartbeatBucket = -1;

        public static bool Install()
        {
            if (Installed)
            {
                return true;
            }
            if (!Env.IsServer)
            {
                LastError = "not server";
                return false;
            }
            if (!Config.Current.AiDrive)
            {
                LastError = "ai_drive = false";
                Log.Info("[ai] 域 drive 已关闭（配置）");
                return false;
            }
            if (Campaign.Current == null || Campaign.Current.Models == null)
            {
                LastError = "campaign/models null";
                return false;
            }

            try
            {
                object model = Campaign.Current.Models.MobilePartyAIModel;
                if (model == null)
                {
                    LastError = "MobilePartyAIModel null";
                    return false;
                }

                Type type = model.GetType();
                MethodInfo target = CoopReflect.Method(type, "GetBestInitiativeBehavior");
                if (target == null)
                {
                    LastError = "GetBestInitiativeBehavior not found on " + type.FullName;
                    return false;
                }

                MethodInfo postfix = typeof(PersonalityDrivePatch).GetMethod(
                    nameof(Postfix), BindingFlags.Static | BindingFlags.NonPublic);
                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                if (postfix == null || harmony == null)
                {
                    LastError = "harmony/postfix not ready";
                    return false;
                }

                if (!harmony.Patch(target, postfix: postfix))
                {
                    LastError = "Harmony.Patch returned false";
                    return false;
                }
                Installed = true;
                LastError = string.Empty;
                Log.Info("[ai] 已挂 drive -> " + type.Name + ".GetBestInitiativeBehavior");
                return true;
            }
            catch (Exception e)
            {
                LastError = e.GetType().Name + ": " + e.Message;
                Log.Error("[ai] drive 安装失败", e);
                return false;
            }
        }

        internal static void ResetSession()
        {
            LastDrivenHour.Clear();
            _rateBucket = -1;
            _drivenInBucket = 0;
            _checks = 0;
            _hits = 0;
            _reinforceChecked = 0;
            _reinforceFound = 0;
            _revengeChecked = 0;
            _revengeFound = 0;
            _huntChecked = 0;
            _noTarget = 0;
            _defendChecked = 0;
            _homeFar = 0;
            _homeBesieged = 0;
            _withdrawChecked = 0;
            _heartbeatBucket = -1;
        }

        private static void Postfix(MobileParty mobileParty,
            ref AiBehavior bestInitiativeBehavior,
            ref MobileParty bestInitiativeTargetParty,
            ref float bestInitiativeBehaviorScore)
        {
            try
            {
                if (!Config.Current.Enable || !Config.Current.AiEnable || !Config.Current.AiDrive)
                {
                    return;
                }
                if (mobileParty == null || mobileParty.LeaderHero == null)
                {
                    return;
                }
                // 真人部队不能动：TryMoveToParty 也会让服务端快照覆盖客户端坐标。
                if (PlayerProbe.Of(mobileParty) != PlayerKind.NotPlayer)
                {
                    return;
                }
                // 只驱动「自己说了算」的部队：军团长或独立部队。
                if (mobileParty.Army != null && mobileParty.Army.LeaderParty != mobileParty)
                {
                    return;
                }
                if (mobileParty.MapEvent != null || mobileParty.SiegeEvent != null
                    || mobileParty.CurrentSettlement != null)
                {
                    return;
                }
                if (mobileParty.IsDisbanding)
                {
                    return;
                }

                float now = (float)CampaignTime.Now.ToHours;
                Heartbeat(now);
                _checks++;
                if (!RateOk(now))
                {
                    return;
                }
                string id = PartyId(mobileParty);
                float last;
                if (LastDrivenHour.TryGetValue(id, out last) && now - last < CooldownHours)
                {
                    return;
                }

                Hero leader = mobileParty.LeaderHero;
                PersonalityVector v = PersonalityCalculator.Compute(leader);
                string tag = TagId(leader);


                // PM RevengeRival：GetHarm 且（pm_vengeful 或好战>0.45）；原版 AsReasonForEnmity 只用于对话。
                if (Config.Current.AiDriveRevenge
                    && (PersonalityTraits.HasTag(tag, "pm_vengeful") || v.Aggression > 0.45f))
                {
                    _revengeChecked++;
                    MobileParty rival = FindRivalParty(mobileParty);
                    if (rival != null)
                    {
                        _revengeFound++;
                        _hits++;
                        bestInitiativeBehavior = AiBehavior.EngageParty;
                        bestInitiativeTargetParty = rival;
                        bestInitiativeBehaviorScore = 1.5f;
                        LastDrivenHour[id] = now;
                        _drivenInBucket++;
                        Log.Info("[ai] 驱动 " + Name(leader) + " → 追击宿敌 " + Name(rival.LeaderHero)
                            + "（积怨=" + F(MemoryStore.Instance.GetHarm(leader, rival.LeaderHero))
                            + " 好战=" + F(v.Aggression) + Advisory(mobileParty, rival) + "）");
                        ActionBroadcast.Publish("drive_revenge", leader, rival.LeaderHero);
                        MapActionTracking.NoteRevenge(mobileParty, rival);
                        if (Config.Current.AiDriveMove)
                        {
                            TryMoveToParty(mobileParty, rival);
                        }
                        return;
                    }
                }

                if ((PersonalityTraits.HasTag(tag, "pm_ruthless") || v.Aggression > 0.5f || v.Raiding > 0.4f)
                    && mobileParty.Party.NumberOfHealthyMembers >= 30)
                {
                    _huntChecked++;
                    MobileParty victim = FindWeakEnemy(mobileParty);
                    if (victim == null)
                    {
                        _noTarget++;
                    }
                    if (victim != null)
                    {
                        _hits++;
                        bestInitiativeBehavior = AiBehavior.EngageParty;
                        bestInitiativeTargetParty = victim;
                        bestInitiativeBehaviorScore = 1.5f;
                        LastDrivenHour[id] = now;
                        _drivenInBucket++;
                        Log.Info("[ai] 驱动 " + Name(leader) + " → 扑向 "
                            + Name(victim.LeaderHero) + "（好战=" + F(v.Aggression)
                            + " 劫掠=" + F(v.Raiding) + Advisory(mobileParty, victim) + "）");
                        ActionBroadcast.Publish("drive_hunt", leader, victim.LeaderHero);
                        MapActionTracking.NoteHunt(mobileParty, victim);
                        if (Config.Current.AiDriveMove)
                        {
                            TryMoveToParty(mobileParty, victim);
                        }
                        return;
                    }
                }

            }
            catch (Exception e)
            {
                Log.Error("[ai] drive 后置失败", e);
            }
        }


        private static void Heartbeat(float now)
        {
            long bucket = (long)Math.Floor(now);
            if (bucket == _heartbeatBucket)
            {
                return;
            }
            if (_heartbeatBucket >= 0)
            {
                Log.Info("[ai] drive 检查=" + _checks + " 命中=" + _hits
                    + " 宿敌条件=" + _revengeChecked + " 有宿敌=" + _revengeFound
                    + " 扑击条件=" + _huntChecked + " 无目标=" + _noTarget
                    + "（/游戏小时）");
            }
            _heartbeatBucket = bucket;
            _checks = 0;
            _hits = 0;
            _reinforceChecked = 0;
            _reinforceFound = 0;
            _revengeChecked = 0;
            _revengeFound = 0;
            _huntChecked = 0;
            _noTarget = 0;
            _defendChecked = 0;
            _homeFar = 0;
            _homeBesieged = 0;
            _withdrawChecked = 0;
        }

        private static bool RateOk(float now)
        {
            long bucket = (long)Math.Floor(now);
            if (bucket != _rateBucket)
            {
                _rateBucket = bucket;
                _drivenInBucket = 0;
            }
            int limit = Config.Current.AiDrivePerHour;
            if (limit <= 0)
            {
                limit = 3;
            }
            return _drivenInBucket < limit;
        }


        /// <summary>不能放 GetBestInitiativeBehavior 后置：GetBehaviors 先缓存 bestTargetPoint=TargetPosition（:480），UpdateBehavior 随后用旧坐标覆盖 SetMove*（:1424-1427）。
        /// GoToPoint 无 switch 分支，GoToSettlement 仅已在城时刷新（:571-577）；必须在 HourlyTickEvent 写 DefaultBehavior/TargetSettlement/TargetPosition。</summary>
        public static void OnHourlyTick()
        {
            if (!Installed || !Config.Current.AiDrive || !Config.Current.AiDriveMove)
            {
                return;
            }
            try
            {
                float now = (float)CampaignTime.Now.ToHours;
                _reinforceChecked = 0;
                _reinforceFound = 0;
                _defendChecked = 0;
                _homeFar = 0;
                _homeBesieged = 0;
                _withdrawChecked = 0;

                int scanned = 0;
                int reinforced = 0;
                int defended = 0;
                int withdrew = 0;
                var all = MobileParty.All;
                for (int i = 0; i < all.Count; i++)
                {
                    MobileParty party = all[i];
                    if (party == null)
                    {
                        continue;
                    }
                    scanned++;
                    int outcome;
                    try
                    {
                        outcome = DriveOne(party, now);
                    }
                    catch
                    {
                        continue;
                    }
                    if (outcome == 1)
                    {
                        reinforced++;
                    }
                    else if (outcome == 2)
                    {
                        defended++;
                    }
                    else if (outcome == 3)
                    {
                        withdrew++;
                    }
                }

                if (_reinforceChecked + _defendChecked + _withdrawChecked > 0)
                {
                    Log.Info("[ai] drive 巡 部队=" + scanned
                        + " 避战条件=" + _withdrawChecked + " 避战=" + withdrew
                        + " 驰援条件=" + _reinforceChecked + " 有友军=" + _reinforceFound + " 驰援=" + reinforced
                        + " 回防条件=" + _defendChecked + " 离家远=" + _homeFar
                        + " 被围放弃=" + _homeBesieged + " 回防=" + defended);
                }
            }
            catch (Exception e)
            {
                Log.Warn("[ai] drive 巡失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static int DriveOne(MobileParty party, float now)
        {
            if (!party.IsActive || party.IsMainParty)
            {
                return 0;
            }
            // 真人玩家的部队一律不驱动：专用服务器上 `IsMainParty` 对连进来的玩家恒为 false，只查它等于没查；一下 `SetMoveGoToPoint`，Coop 就把行为变更转成权威快照广播，
            // 客户端按快照里的服务端坐标 `ApplyForcedPosition`，玩家表现为「进事件出来瞬移」。`IsPlayerParty` 返回 Unknown 也按玩家处理：宁可不驱动，也不能搬走真人。
            if (PlayerProbe.Of(party) != PlayerKind.NotPlayer)
            {
                return 0;
            }
            if (party.LeaderHero == null || party.LeaderHero.IsDead)
            {
                return 0;
            }
            if (party.MapEvent != null || party.SiegeEvent != null || party.CurrentSettlement != null)
            {
                return 0;
            }
            if (party.IsDisbanding || party.MapFaction == null)
            {
                return 0;
            }
            if (party.Army != null && party.Army.LeaderParty != party)
            {
                return 0;
            }
            if (party.IsCaravan || party.IsVillager || party.IsMilitia || party.IsGarrison)
            {
                return 0;
            }

            string id = PartyId(party);
            float last;
            if (LastDrivenHour.TryGetValue(id, out last) && now - last < CooldownHours)
            {
                return 0;
            }

            Hero leader = party.LeaderHero;
            PersonalityVector v = PersonalityCalculator.Compute(leader);
            string tag = TagId(leader);

            // 谨慎避战（PM Withdraw，1.0.4 新增、在评估里排最前）：胆小或守成够高的领主，自家领地被压倒性敌军压境时带兵退回城里。
            // PM 的强度 = max(胆小 ? 0.68 : 0, 守成)，CanDrive 要求 ≥ 0.5，所以胆小特质或守成 ≥ 0.5 才会真掉头。
            bool coward = PersonalityTraits.HasTag(tag, "pm_coward");
            if (coward || v.Defensiveness >= 0.5f)
            {
                Settlement ownHome = Home(party);
                if (ownHome != null && !ownHome.IsUnderSiege
                    && ownHome.OwnerClan != null && ownHome.OwnerClan == leader.Clan)
                {
                    _withdrawChecked++;
                    MobileParty threat = FindOverwhelmingEnemy(party);
                    if (threat != null)
                    {
                        if (!AlreadyGoingToSettlement(party, ownHome) && HomeReachable(party, ownHome)
                            && RateOk(now))
                        {
                            TryMoveToSettlement(party, ownHome);
                            MarkDriven(id, now);
                            Log.Info("[ai] 驱动 " + Name(leader) + " → 避战回城 " + SafeName(ownHome)
                                + "（守成=" + F(v.Defensiveness) + (coward ? " 胆小" : string.Empty)
                                + " 敌军=" + Name(threat.LeaderHero) + "）");
                            ActionBroadcast.Publish("drive_withdraw", leader, threat.LeaderHero, null, ownHome);
                            MapActionTracking.NoteWithdraw(party, ownHome);
                            return 3;
                        }
                        return 0;
                    }
                }
            }

            // 驰援友军（PM ReinforceAlly）：PM 的 Evaluate 只要 忠诚 > 0.35，但 CanDrive 还要求「强度 ≥ 0.5」（强度 = max(侠义?0.8:0, 忠诚)），不带侠义特质时真正门槛是忠诚 ≥ 0.5。
            if (Config.Current.AiDriveReinforce
                && (PersonalityTraits.HasTag(tag, "pm_chivalrous") || v.Loyalty >= 0.5f))
            {
                _reinforceChecked++;
                MobileParty ally = FindAllyUnderAttack(party);
                if (ally != null)
                {
                    _reinforceFound++;
                    // 已经在往那个点走就别重下（重下会重置路径，白跑）；不同介质（1.4.8 有海战）也不下，那个坐标陆上部队走不到。
                    if (!AlreadyGoingToPoint(party, ally.Position)
                        && SameMedium(party, ally)
                        && RateOk(now))
                    {
                        TryMoveToPoint(party, ally);
                        MarkDriven(id, now);
                        Log.Info("[ai] 驱动 " + Name(leader) + " → 驰援 " + Name(ally.LeaderHero)
                            + "（忠诚=" + F(v.Loyalty)
                            + (PersonalityTraits.HasTag(tag, "pm_chivalrous") ? " 侠义" : string.Empty) + "）");
                        ActionBroadcast.Publish("drive_reinforce", leader, ally.LeaderHero);
                        MapActionTracking.NoteReinforce(party, ally);
                        return 1;
                    }
                }
            }

            // 回防老家（PM DefendHomeland）：胆小或守成 > 0.45，自家的老家 + 离家 > 30 + 老家没被围。
            if (coward || v.Defensiveness > 0.45f)
            {
                _defendChecked++;
                Settlement home = Home(party);
                if (IsHomeFarAway(party, home))
                {
                    _homeFar++;
                    if (home.IsUnderSiege)
                    {
                        _homeBesieged++;
                    }
                    else if (!AlreadyGoingToSettlement(party, home)
                        && HomeReachable(party, home)
                        && RateOk(now))
                    {
                        TryMoveToSettlement(party, home);
                        MarkDriven(id, now);
                        Log.Info("[ai] 驱动 " + Name(leader) + " → 回防 " + SafeName(home)
                            + "（守成=" + F(v.Defensiveness) + "）");
                        ActionBroadcast.Publish("drive_defend", leader, place: home);
                        MapActionTracking.NoteDefend(party, home);
                        return 2;
                    }
                }
            }
            return 0;
        }

        private static void MarkDriven(string id, float now)
        {
            LastDrivenHour[id] = now;
            _drivenInBucket++;
        }

        private static bool AlreadyGoingToPoint(MobileParty party, CampaignVec2 point)
        {
            try
            {
                if (party.DefaultBehavior != AiBehavior.GoToPoint)
                {
                    return false;
                }
                return (party.TargetPosition.ToVec2() - point.ToVec2()).Length < 2f;
            }
            catch
            {
                return false;
            }
        }

        private static bool AlreadyGoingToSettlement(MobileParty party, Settlement home)
        {
            try
            {
                return party.DefaultBehavior == AiBehavior.GoToSettlement && party.TargetSettlement == home;
            }
            catch
            {
                return false;
            }
        }

        private static bool SameMedium(MobileParty party, MobileParty other)
        {
            try
            {
                return party.IsCurrentlyAtSea == other.IsCurrentlyAtSea;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>在海上的部队只能回有港口的城；陆上部队走城门，不受限。</summary>
        private static bool HomeReachable(MobileParty party, Settlement home)
        {
            try
            {
                if (home == null)
                {
                    return false;
                }
                return !party.IsCurrentlyAtSea || home.HasPort;
            }
            catch
            {
                return false;
            }
        }

        private static Settlement Home(MobileParty party)
        {
            try
            {
                return party.HomeSettlement;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>PM `<c>IsStillValid</c>` + `Evaluate` 的条件：自家的老家，且离它 &gt; 30。</summary>
        private static bool IsHomeFarAway(MobileParty party, Settlement home)
        {
            try
            {
                if (party == null || home == null)
                {
                    return false;
                }
                Hero leader = party.LeaderHero;
                if (leader == null || leader.Clan == null)
                {
                    return false;
                }
                if (home.OwnerClan != leader.Clan)
                {
                    return false;
                }
                return party.GetPosition2D.Distance(home.Position.ToVec2()) > HomeFarEnough;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>半径 60 内、同阵营、正在打 MapEvent 的部队（PM `FindAllyUnderAttack`）。</summary>
        private static MobileParty FindAllyUnderAttack(MobileParty self)
        {
            try
            {
                LocatableSearchData<MobileParty> data =
                    MobileParty.StartFindingLocatablesAroundPosition(self.Position.ToVec2(), ReinforceRadius);
                for (MobileParty other = MobileParty.FindNextLocatable(ref data); other != null;
                     other = MobileParty.FindNextLocatable(ref data))
                {
                    if (other == self || !other.IsActive || !SameMedium(self, other))
                    {
                        continue;
                    }
                    if (other.MapEvent == null || other.MapFaction == null || self.MapFaction == null)
                    {
                        continue;
                    }
                    if (other.MapFaction != self.MapFaction)
                    {
                        continue;
                    }
                    if (other.LeaderHero == null || other.LeaderHero.IsDead)
                    {
                        continue;
                    }
                    return other;
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }

        /// <summary>半径 50 内、交战方、且自己记过他的仇的部队（PM `FindRivalParty`）。</summary>
        private static MobileParty FindRivalParty(MobileParty self)
        {
            try
            {
                Hero leader = self.LeaderHero;
                if (leader == null)
                {
                    return null;
                }

                LocatableSearchData<MobileParty> data =
                    MobileParty.StartFindingLocatablesAroundPosition(self.Position.ToVec2(), RivalRadius);
                for (MobileParty other = MobileParty.FindNextLocatable(ref data); other != null;
                     other = MobileParty.FindNextLocatable(ref data))
                {
                    if (other == self || !other.IsActive || other.IsMainParty || other.IsBandit
                        || !SameMedium(self, other))
                    {
                        continue;
                    }
                    Hero otherLeader = other.LeaderHero;
                    if (otherLeader == null || otherLeader.IsDead)
                    {
                        continue;
                    }
                    if (other.MapFaction == null || self.MapFaction == null
                        || !self.MapFaction.IsAtWarWith(other.MapFaction))
                    {
                        continue;
                    }
                    if (!MemoryStore.Instance.HasHarm(leader, otherLeader))
                    {
                        continue;
                    }
                    return other;
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }

        private static MobileParty FindWeakEnemy(MobileParty party)
        {
            try
            {
                float mine = Situation.StrengthOf(party);
                MobileParty best = null;
                float bestDistance = HuntRadius;

                LocatableSearchData<MobileParty> data =
                    MobileParty.StartFindingLocatablesAroundPosition(party.Position.ToVec2(), HuntRadius);
                for (MobileParty other = MobileParty.FindNextLocatable(ref data); other != null;
                     other = MobileParty.FindNextLocatable(ref data))
                {
                    if (other == party || !other.IsActive || other.IsBandit
                        || (other.MapFaction != null && other.MapFaction.IsBanditFaction)
                        || other.LeaderHero == null || !SameMedium(party, other))
                    {
                        continue;
                    }
                    if (other.MapEvent != null || other.CurrentSettlement != null)
                    {
                        continue;
                    }
                    if (other.MapFaction == null || party.MapFaction == null
                        || !party.MapFaction.IsAtWarWith(other.MapFaction))
                    {
                        continue;
                    }
                    if (Situation.StrengthOf(other) > mine * WeakEnough)
                    {
                        continue;
                    }
                    float distance = Distance(party, other);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = other;
                    }
                }
                return best;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>半径 25 内、交战方、健康人数 ≥ max(30, 自己 × 1.6) 的部队（PM `FindOverwhelmingEnemy`）。</summary>
        private static MobileParty FindOverwhelmingEnemy(MobileParty self)
        {
            try
            {
                float needed = Math.Max(30f, self.Party.NumberOfHealthyMembers * 1.6f);
                MobileParty best = null;
                float bestDistance = WithdrawRadius;

                LocatableSearchData<MobileParty> data =
                    MobileParty.StartFindingLocatablesAroundPosition(self.Position.ToVec2(), WithdrawRadius);
                for (MobileParty other = MobileParty.FindNextLocatable(ref data); other != null;
                     other = MobileParty.FindNextLocatable(ref data))
                {
                    if (other == self || !other.IsActive || !SameMedium(self, other))
                    {
                        continue;
                    }
                    if (other.MapEvent != null || other.SiegeEvent != null)
                    {
                        continue;
                    }
                    if (other.MapFaction == null || self.MapFaction == null
                        || !self.MapFaction.IsAtWarWith(other.MapFaction))
                    {
                        continue;
                    }
                    if (other.LeaderHero == null || other.LeaderHero.IsDead
                        || other.Party.NumberOfHealthyMembers < needed)
                    {
                        continue;
                    }
                    float distance = Distance(self, other);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = other;
                    }
                }
                return best;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>战术分只是建议，不是 veto；强烈恩怨/忠诚可越过战术建议。</summary>
        private static string Advisory(MobileParty party, MobileParty target)
        {
            try
            {
                RuleOutcome advice = TacticalRules.Evaluate(
                    Situation.BuildEngagement(party, target), TacticsConfig.Current);
                if (string.IsNullOrEmpty(advice.Tags))
                {
                    return " 战术=无异议";
                }
                return " 战术建议=" + advice.Tags + "×" + F(advice.Mult) + "（本次由性格越权）";
            }
            catch
            {
                return " 战术建议=不可用（本次由性格驱动）";
            }
        }

        private static float Distance(MobileParty a, MobileParty b)
        {
            try
            {
                float dx = a.Position.X - b.Position.X;
                float dy = a.Position.Y - b.Position.Y;
                return (float)Math.Sqrt(dx * dx + dy * dy);
            }
            catch
            {
                return float.MaxValue;
            }
        }

        private static void TryMoveToPoint(MobileParty party, MobileParty target)
        {
            try
            {
                party.SetMoveGoToPoint(target.Position, MobileParty.NavigationType.Default);
            }
            catch (Exception e)
            {
                Log.Warn("[ai] drive SetMoveGoToPoint 失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void TryMoveToParty(MobileParty party, MobileParty target)
        {
            try
            {
                party.SetMoveEngageParty(target, MobileParty.NavigationType.Default);
            }
            catch (Exception e)
            {
                Log.Warn("[ai] drive SetMoveEngageParty 失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void TryMoveToSettlement(MobileParty party, Settlement settlement)
        {
            try
            {
                party.SetMoveGoToSettlement(settlement, MobileParty.NavigationType.Default, false);
            }
            catch (Exception e)
            {
                Log.Warn("[ai] drive SetMoveGoToSettlement 失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static string PartyId(MobileParty party)
        {
            try
            {
                return party.StringId ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string TagId(Hero hero)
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

        private static string Name(Hero hero)
        {
            try
            {
                return hero == null ? "?" : (hero.Name == null ? hero.StringId : hero.Name.ToString());
            }
            catch
            {
                return "?";
            }
        }

        private static string SafeName(Settlement settlement)
        {
            try
            {
                return settlement == null ? "?" : settlement.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }

        private static string F(float value)
        {
            return value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
