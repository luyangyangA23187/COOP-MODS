using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace LivingCharacters
{
    /// <summary>
    /// **H：替 AI 下命令**（对应 PM 的 `PersonalityDrivePatch`）。分两条路走：
    ///
    /// * **改 AI 决策**（`Postfix`，挂 `MobilePartyAIModel.GetBestInitiativeBehavior`）：
    ///   扑杀弱敌 / 追击宿敌 —— 只把 `out AiBehavior` 换成 `EngageParty`。这两档原版拿
    ///   **活的对象**导航（`MobilePartyAi.cs:1431-1433` → `SetNavigationModeParty`），
    ///   不吃 `bestTargetPoint` 那个「调模型之前就取好的旧坐标」，所以安全。
    /// * **自己下移动令**（`OnHourlyTick`，`HourlyTickEvent`）：驰援友军 / 回防老家。
    ///   2026-11-29 从决策后置里搬出来的，原因写在 `OnHourlyTick` 的注释里 ——
    ///   简单说：那两档设的是 `GoToPoint` / `GoToSettlement`，而调用方 `GetBehaviors`
    ///   用的是调用模型**之前**缓存的 `TargetPosition`（`MobilePartyAi.cs:480`），
    ///   `GoToPoint` 在它的 switch 里没有分支、`GoToSettlement` 也不会刷新坐标（`:571-577`），
    ///   于是 `UpdateBehavior` 把部队导航回旧点（`:1424-1427`）。实测表现：
    ///   斯特吉亚一堆领主站在大地图不动（Raganvad 83 次「回防 Balgard」一次没走到），
    ///   关掉 `ai_drive` 立刻恢复。
    ///
    /// 限流照抄 PM：每游戏小时最多 `ai_drive_per_hour` 支（默认 3），同一支部队 6 游戏小时只驱动一次。
    /// 默认**开**（`ai_drive`）。
    /// </summary>
    internal static class PersonalityDrivePatch
    {
        public static bool Installed { get; private set; }
        public static string LastError = string.Empty;

        private const string HarmonyId = "LivingCharacters.PersonalityDrive";

        /// <summary>同一支部队两次驱动之间的最小间隔（小时）。</summary>
        private const float CooldownHours = 6f;

        /// <summary>只咬「比我弱这么多」的敌人。</summary>
        private const float WeakEnough = 0.7f;

        /// <summary>找敌人的最大地图距离（PM 是 45，我们放宽到 80，因为我们的向量分布不同）。</summary>
        private const float HuntRadius = 80f;

        /// <summary>找「宿敌」的半径（PM 就是 50）。</summary>
        private const float RivalRadius = 50f;

        /// <summary>找「正在挨打的友军」的半径（PM 就是 60）。</summary>
        private const float ReinforceRadius = 60f;

        /// <summary>离家多远才值得回防（PM 就是 30）。</summary>
        private const float HomeFarEnough = 30f;

        private static readonly Dictionary<string, float> LastDrivenHour =
            new Dictionary<string, float>(StringComparer.Ordinal);

        private static long _rateBucket = -1;
        private static int _drivenInBucket;

        // 诊断：postfix 被调用多少次 / 真的驱动了多少次（每小时打一行，跟 debug_log 无关）。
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

                harmony.Patch(target, postfix: postfix);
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
                // 真人玩家的部队不动。这条后置也会下移动令（TryMoveToParty），
                // 后果与 OnHourlyTick 那条完全相同：服务端快照把坐标灌回客户端。
                if (PlayerProbe.Of(mobileParty) != PlayerKind.NotPlayer)
                {
                    return;
                }
                // 只驱动「自己说了算」的部队：军团长或独立部队。
                if (mobileParty.Army != null && mobileParty.Army.LeaderParty != mobileParty)
                {
                    return;
                }
                if (mobileParty.MapEvent != null || mobileParty.CurrentSettlement != null)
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

                // 驰援友军（PM ReinforceAlly）**不在这里**：它的目标是 `GoToPoint`，
                // 走这条路会被 `GetBehaviors` 的旧坐标覆盖成「原地不动」。见 `OnHourlyTick`。

                // 第二档：追击宿敌（PM RevengeRival）。
                // 条件是「自己记过他的仇」（我们记忆层的 GetHarm）且（pm_vengeful 或 好战 > 0.45）。
                // 原版 `LogEntry.AsReasonForEnmity` 只把恩怨用在领主对话里，这一档是把它真正接到 AI 上。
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
                        if (Config.Current.AiDriveMove)
                        {
                            TryMoveToParty(mobileParty, rival);
                        }
                        return;
                    }
                }

                // 第三档：扑弱小
                if (v.Aggression > 0.5f || v.Raiding > 0.4f)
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
                        if (Config.Current.AiDriveMove)
                        {
                            TryMoveToParty(mobileParty, victim);
                        }
                        return;
                    }
                }

                // 回防老家（PM DefendHomeland）**也不在这里**：`GoToSettlement` 同样会被旧坐标覆盖。
                // 见 `OnHourlyTick`。注意那条判据：自家的老家 + 离家 > 30 + **老家没被围**。
            }
            catch (Exception e)
            {
                Log.Error("[ai] drive 后置失败", e);
            }
        }

        // ---- 判定与动作 ----

        /// <summary>
        /// 每小时打一行：这一小时后置被调了多少次、真驱动了几次。
        /// 驰援 / 回防 的计数在 `OnHourlyTick` 的「巡」行里，不在这里（它们不走后置了）。
        /// </summary>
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

        // ================= 驰援 / 回防：自己下移动令（2026-11-29 从决策后置里搬出来） =================

        /// <summary>
        /// 每小时巡一遍所有部队，跑「驰援友军 / 回防老家」两档。
        ///
        /// **为什么不能放在 `GetBestInitiativeBehavior` 的后置里**（2026-11-29 实测事故）：
        /// 调用方 `MobilePartyAi.GetBehaviors` 在调模型**之前**就把
        /// `bestTargetPoint = _mobileParty.TargetPosition` 存成了局部变量（`MobilePartyAi.cs:480`）；
        /// 我们把 `out AiBehavior` 换成 `GoToPoint` / `GoToSettlement` 之后，它那个 switch 里
        /// **没有 `GoToPoint` 分支**，`GoToSettlement` 也只在「已经在该城」时才刷新目标点（`:571-577`），
        /// 于是 `SetAiBehavior` 拿到的是**旧坐标**，`UpdateBehavior` 再
        /// `SetNavigationModePoint(旧坐标)`（`:1424-1427`）—— 部队被导航回自己脚下/上一个点；
        /// 我们自己调的 `SetMove*` 在几行之后就被这次覆盖冲掉。冷却（6 游戏小时）一到又重下同一道令，
        /// 表现在大地图上就是「原地卡住不动」。实测：Raganvad 两小时被下 83 次「回防 Balgard」
        /// 一次没走到，把 `ai_drive` 关掉立刻恢复移动。
        ///
        /// 放在 `HourlyTickEvent`（AI 决策**之外**）之后，`SetMove*` 写进去的
        /// `DefaultBehavior` / `TargetSettlement` / `TargetPosition` 是**配对一致**的，
        /// 原版下一次决策读到的是我们想要的那个点，不会再被旧坐标覆盖。
        /// </summary>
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

                int scanned = 0;
                int reinforced = 0;
                int defended = 0;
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
                        // 单支部队出错不影响别人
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
                }

                if (_reinforceChecked + _defendChecked > 0)
                {
                    Log.Info("[ai] drive 巡 部队=" + scanned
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

        /// <summary>单支部队的驰援/回防判定。返回 1=驰援、2=回防、0=没动。</summary>
        private static int DriveOne(MobileParty party, float now)
        {
            if (!party.IsActive || party.IsMainParty)
            {
                return 0;
            }
            // 真人玩家的部队一律不驱动。专用服务器上 IsMainParty 对连进来的玩家恒为 false，
            // 只查它等于没查：我们一下 SetMoveGoToPoint，Coop 就把这次行为变更转成权威快照广播，
            // 客户端按快照里那份服务端坐标 ApplyForcedPosition —— 玩家表现为"进事件出来瞬移"。
            // Unknown（Coop 的 IsPlayerParty 没解析到）也按玩家处理：宁可不驱动，也不能搬走真人。
            if (PlayerProbe.Of(party) != PlayerKind.NotPlayer)
            {
                return 0;
            }
            if (party.LeaderHero == null || party.LeaderHero.IsDead)
            {
                return 0;
            }
            if (party.MapEvent != null || party.CurrentSettlement != null)
            {
                return 0;
            }
            if (party.IsDisbanding || party.MapFaction == null)
            {
                return 0;
            }
            // 只驱动「自己说了算」的部队：军团长或独立部队（军团成员跟着团长走）。
            if (party.Army != null && party.Army.LeaderParty != party)
            {
                return 0;
            }
            // 商队 / 村民 / 民兵 / 守军不归这一层管。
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

            // 驰援友军（PM ReinforceAlly）。PM 的 Evaluate 只要 忠诚 > 0.35，
            // 但 CanDrive 还要求「强度 ≥ 0.5」（强度 = max(侠义?0.8:0, 忠诚)），
            // 所以不带侠义特质时真正的门槛是 忠诚 ≥ 0.5。
            if (Config.Current.AiDriveReinforce
                && (PersonalityTraits.HasTag(tag, "pm_chivalrous") || v.Loyalty >= 0.5f))
            {
                _reinforceChecked++;
                MobileParty ally = FindAllyUnderAttack(party);
                if (ally != null)
                {
                    _reinforceFound++;
                    // 已经在往那个点走就别重下（重下会把路径重置，白跑）。
                    // 不同介质（1.4.8 有海战）也不下：那个坐标陆上部队根本走不到。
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
                        return 1;
                    }
                }
                return 0;
            }

            // 回防老家（PM DefendHomeland）：自家的老家 + 离家 > 30 + **老家没被围**
            // （围城自有守城逻辑接管，PM 在同一处也挡了两次）。
            if (v.Defensiveness > 0.45f)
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
                        return 2;
                    }
                }
            }
            return 0;
        }

        /// <summary>这次驱动记账（冷却 + 本小时额度）。</summary>
        private static void MarkDriven(string id, float now)
        {
            LastDrivenHour[id] = now;
            _drivenInBucket++;
        }

        /// <summary>已经在往这个点走（2 距离内）——重下没有意义，只会重置路径。</summary>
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

        /// <summary>已经在回这个城（行为 + 目标城都对上）——同上，不重下。</summary>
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

        /// <summary>1.4.8 有海战：两个不同介质之间的「去那个坐标」基本无路可走，直接不下。</summary>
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
                    if (other == self || !other.IsActive || other.IsMainParty)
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
                    if (other == party || other.LeaderHero == null || !SameMedium(party, other))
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

        /// <summary>
        /// 把战术层的意见写进人格驱动日志。它是有意的越权说明，不是 veto：
        /// 强烈恩怨仍可追快敌、打强敌，但不能再用“两套系统互不知情”来解释结果。
        /// </summary>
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
