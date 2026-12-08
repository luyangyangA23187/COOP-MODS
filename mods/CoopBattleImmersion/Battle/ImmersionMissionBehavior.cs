using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion
{
    /// <summary>
    /// 战场沉浸的 mission 行为：听原版公开事件，播号角 / 播报 / 呐喊，选择性自动卸马。
    ///
    /// **一个 Harmony 补丁都不打**，所以和 Coop 的 `OrderVoiceContextPatch`
    /// （prefix Enter / finalizer Exit 维护 contextDepth）以及 `AgentVoicePatch`
    /// 完全不冲突 —— Coop 的口令语音同步该怎么工作还怎么工作。
    ///
    /// 事件来源：
    ///   · 我方下令：OrderController.OnOrderIssued（原版 public 事件，在 AfterSetOrder 之后触发）
    ///   · AI / 敌方：Formation.OnBeforeMovementOrderApplied、OnAfterArrangementOrderApplied
    ///   · 新编队（援军）：Team.OnFormationsChanged
    ///
    /// 联机语义：
    ///   · 号角/呐喊/播报都是本机音画，不写同步状态；
    ///   · 敌方 AI 只在 host 上跑（见 BattleHostProbe），默认只在 host 播敌方号角；
    ///   · 自动卸马会改 agent 状态，默认关，且只在 host 上做。
    /// </summary>
    internal sealed class ImmersionMissionBehavior : MissionBehavior
    {
        private readonly Config _cfg;
        private readonly HornPlayer _horns = new HornPlayer();
        private readonly ShoutPlayer _shouts = new ShoutPlayer();
        private readonly Random _random = new Random();

        private readonly Dictionary<Formation, float> _lastHornAt = new Dictionary<Formation, float>();
        private readonly List<Formation> _hookedFormations = new List<Formation>();
        private readonly List<Team> _hookedTeams = new List<Team>();
        private readonly HashSet<Formation> _prevSelected = new HashSet<Formation>();

        private Team _playerTeam;
        private OrderController _playerOrderController;
        private bool _attached;
        /// <summary>服务器端：不执行任何本机音画，挂载时直接短路；色板与颜色存档行为仍由服务端加载。</summary>
        private bool _server;
        private static bool _serverLogged;
        private float _lastStatsAt = -999f;
        private float _lastCaptainReportAt = -1f;

        public ImmersionMissionBehavior(Config cfg)
        {
            _cfg = cfg ?? new Config();
        }

        public override MissionBehaviorType BehaviorType
        {
            get { return MissionBehaviorType.Other; }
        }

        public override void AfterStart()
        {
            base.AfterStart();

            try
            {
                string reason;
                if (!MissionEligibility.IsEligible(Mission.Current, _cfg.BannerAllowSiege, out reason))
                {
                    Log.Info("[mission] 跳过（" + (reason ?? "?") + "）: "
                        + MissionEligibility.DescribeLogics(Mission.Current, 8));
                    return;
                }

                Attach();
            }
            catch (Exception e)
            {
                Log.Error("Attach 失败: " + e);
            }
        }

        public override void OnMissionTick(float dt)
        {
            base.OnMissionTick(dt);

            try
            {
                if (_server)
                {
                    return;
                }

                Mission mission = Mission.Current;
                if (mission == null)
                {
                    return;
                }

                float now = mission.CurrentTime;
                _shouts.Tick(now, _cfg);
                _horns.Tick(now);

                if (_cfg.DebugLog && now - _lastStatsAt > 30f)
                {
                    _lastStatsAt = now;
                    Log.Info("[stats] 号角 " + _horns.Stats
                        + " | 呐喊 queued=" + _shouts.Queued + " played=" + _shouts.Played
                        + " | 编队=" + _hookedFormations.Count
                        + " | " + BattleHostProbe.Describe());
                }
            }
            catch (Exception e)
            {
                Log.Debug("OnMissionTick 异常: " + e.Message);
            }
        }

        /// <summary>
        /// 部署阶段结束的瞬间吹开战号角（对齐原 mod：MissionMode 从 Deployment 切走时，
        /// 对我方队与友军队各吹一次，人数取全队 agent 数）。
        /// </summary>
        public override void OnMissionModeChange(MissionMode oldMissionMode, bool atStart)
        {
            base.OnMissionModeChange(oldMissionMode, atStart);

            try
            {
                if (_server)
                {
                    return;
                }

                if (atStart || oldMissionMode != MissionMode.Deployment)
                {
                    return;
                }

                if (!_cfg.PlayerHorns || !_cfg.BattleStartHorn)
                {
                    return;
                }

                Mission mission = Mission.Current;
                if (mission == null)
                {
                    return;
                }

                float now = mission.CurrentTime;
                PlayTeamStartHorn(mission.PlayerTeam, now);

                Team allyTeam = null;
                try
                {
                    allyTeam = mission.PlayerAllyTeam;
                }
                catch
                {
                }

                if (allyTeam != null && allyTeam != mission.PlayerTeam)
                {
                    PlayTeamStartHorn(allyTeam, now);
                }
            }
            catch (Exception e)
            {
                Log.Debug("OnMissionModeChange 异常: " + e.Message);
            }
        }

        private void PlayTeamStartHorn(Team team, float now)
        {
            if (team == null)
            {
                return;
            }

            int units = 0;
            try
            {
                var agents = team.TeamAgents;
                if (agents != null)
                {
                    units = agents.Count;
                }
            }
            catch
            {
            }

            if (units <= 0)
            {
                return;
            }

            _horns.Play(OrderCatalog.StartHornPath(false), TeamPosition(team), now);
            Log.Info("[horn:start] 开战号角 " + units + "人 side=" + team.Side + " -> " + OrderCatalog.StartHornPath(false));
        }

        private static Vec3 TeamPosition(Team team)
        {
            try
            {
                Agent general = team.GeneralAgent;
                if (general != null && general.IsActive())
                {
                    return general.Position;
                }
            }
            catch
            {
            }

            try
            {
                var agents = team.TeamAgents;
                if (agents != null && agents.Count > 0 && agents[0] != null)
                {
                    return agents[0].Position;
                }
            }
            catch
            {
            }

            return Vec3.Zero;
        }

        /// <summary>
        /// 选中编队时让该编队队长喊一声兵种名（原版只会让发令者本人喊）。
        /// 对齐原 mod 的 FormationSelectVoice：只对“新选中”的编队生效，且跳过玩家操控的队长。
        /// </summary>
        private void OnSelectedFormationsChanged()
        {
            try
            {
                if (_server || !_cfg.FormationSelectVoice || _playerOrderController == null)
                {
                    return;
                }

                Mission mission = Mission.Current;
                if (mission == null)
                {
                    return;
                }

                var selected = _playerOrderController.SelectedFormations;
                if (selected == null)
                {
                    return;
                }

                for (int i = 0; i < selected.Count; i++)
                {
                    Formation formation = selected[i];
                    if (formation == null || _prevSelected.Contains(formation))
                    {
                        continue;
                    }

                    bool listening = true;
                    try
                    {
                        listening = _playerOrderController.IsFormationListening(formation);
                    }
                    catch
                    {
                    }

                    if (listening)
                    {
                        SpeakFormationName(formation);
                    }

                    _prevSelected.Add(formation);
                }

                if (_prevSelected.Count > 32)
                {
                    _prevSelected.Clear();
                    for (int i = 0; i < selected.Count; i++)
                    {
                        if (selected[i] != null)
                        {
                            _prevSelected.Add(selected[i]);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.Debug("OnSelectedFormationsChanged 异常: " + e.Message);
            }
        }

        private void SpeakFormationName(Formation formation)
        {
            try
            {
                Agent captain = formation.Captain;
                if (captain == null)
                {
                    Log.Debug("[select-voice] 跳过 " + formation.LogicalClass + "：没有队长（Captain=null）");
                    return;
                }
                if (!captain.IsActive() || captain.IsPlayerControlled || captain.IsMainAgent)
                {
                    Log.Debug("[select-voice] 跳过 " + formation.LogicalClass + "：队长不可用（active="
                        + captain.IsActive() + " playerControlled=" + captain.IsPlayerControlled + "）");
                    return;
                }

                // SkinVoiceType 是 struct，没有 null 语义；FormationVoice 必有返回值
                captain.MakeVoice(FormationVoice(formation.LogicalClass),
                    SkinVoiceManager.CombatVoiceNetworkPredictionType.NoPrediction);
                Log.Debug("[select-voice] " + formation.LogicalClass + " 队长喊话");
            }
            catch (Exception e)
            {
                Log.Debug("SpeakFormationName 异常: " + e.Message);
            }
        }

        private static SkinVoiceManager.SkinVoiceType FormationVoice(FormationClass formationClass)
        {
            switch (formationClass)
            {
                case FormationClass.Infantry:
                case FormationClass.HeavyInfantry:
                    return SkinVoiceManager.VoiceType.Infantry;
                case FormationClass.Ranged:
                    return SkinVoiceManager.VoiceType.Archers;
                case FormationClass.Cavalry:
                case FormationClass.LightCavalry:
                case FormationClass.HeavyCavalry:
                    return SkinVoiceManager.VoiceType.Cavalry;
                case FormationClass.HorseArcher:
                    return SkinVoiceManager.VoiceType.HorseArchers;
                case FormationClass.Skirmisher:
                    return SkinVoiceManager.VoiceType.MixedFormation;
                default:
                    return SkinVoiceManager.VoiceType.Everyone;
            }
        }
        protected override void OnEndMission()
        {
            try
            {
                Detach();
            }
            catch (Exception e)
            {
                Log.Error("Detach 失败: " + e);
            }

            base.OnEndMission();
        }

        public override void OnRemoveBehavior()
        {
            try
            {
                Detach();
            }
            catch
            {
                // 拆场景时忽略
            }

            base.OnRemoveBehavior();
        }

        // ── 挂 / 摘 ──────────────────────────────────────────────

        private void Attach()
        {
            if (_attached)
            {
                return;
            }

            // 服务器上没有本机音画：不播任何音效、不订阅任何事件、不自动卸马。
            if (Env.IsServer)
            {
                _server = true;
                Log.Once(ref _serverLogged, "WARN ",
                    "[server] 服务器端不挂战场沉浸事件（号角/播报/呐喊/自动卸马全部关闭）");
                return;
            }

            Mission mission = Mission.Current;
            if (mission == null)
            {
                Log.Warn("Attach 时 Mission.Current 为 null，跳过");
                return;
            }

            _attached = true;
            BattleHostProbe.Reset();

            _playerTeam = mission.PlayerTeam;
            if (_playerTeam != null)
            {
                _playerOrderController = _playerTeam.PlayerOrderController;
                if (_playerOrderController != null)
                {
                    _playerOrderController.OnOrderIssued += OnPlayerOrderIssued;
                    if (_cfg.FormationSelectVoice)
                    {
                        _playerOrderController.OnSelectedFormationsChanged += OnSelectedFormationsChanged;
                    }
                }
                else
                {
                    Log.Warn("PlayerTeam.PlayerOrderController 为 null，我方号角不会响");
                }
            }
            else
            {
                Log.Warn("mission.PlayerTeam 为 null，我方号角不会响");
            }

            var teams = mission.Teams;
            if (teams != null)
            {
                for (int i = 0; i < teams.Count; i++)
                {
                    Team team = teams[i];
                    if (team == null)
                    {
                        continue;
                    }

                    team.OnFormationsChanged += OnTeamFormationsChanged;
                    _hookedTeams.Add(team);
                    HookFormations(team);
                }
            }

            Log.Info("已挂载战场沉浸行为 | scene=" + mission.SceneName
                + " | 我方队=" + (_playerTeam == null ? "null" : _playerTeam.Side.ToString())
                + " | 编队=" + _hookedFormations.Count
                + " | " + BattleHostProbe.Describe());
        }

        private void Detach()
        {
            if (!_attached)
            {
                return;
            }

            _attached = false;

            if (_playerOrderController != null)
            {
                try
                {
                    _playerOrderController.OnOrderIssued -= OnPlayerOrderIssued;
                    if (_cfg.FormationSelectVoice)
                    {
                        _playerOrderController.OnSelectedFormationsChanged -= OnSelectedFormationsChanged;
                    }
                }
                catch
                {
                }
                _playerOrderController = null;
            }

            for (int i = 0; i < _hookedTeams.Count; i++)
            {
                try
                {
                    if (_hookedTeams[i] != null)
                    {
                        _hookedTeams[i].OnFormationsChanged -= OnTeamFormationsChanged;
                    }
                }
                catch
                {
                }
            }
            _hookedTeams.Clear();

            for (int i = 0; i < _hookedFormations.Count; i++)
            {
                UnhookFormation(_hookedFormations[i]);
            }
            _hookedFormations.Clear();

            _lastHornAt.Clear();
            _prevSelected.Clear();
            _shouts.Clear();
            _horns.ReleaseAll();
            BattleHostProbe.Reset();
        }

        private void HookFormations(Team team)
        {
            var formations = team.FormationsIncludingEmpty;
            if (formations == null)
            {
                return;
            }

            for (int i = 0; i < formations.Count; i++)
            {
                HookFormation(formations[i]);
            }
        }

        private void HookFormation(Formation formation)
        {
            if (formation == null || _hookedFormations.Contains(formation))
            {
                return;
            }

            try
            {
                formation.OnBeforeMovementOrderApplied += OnFormationMovementOrder;
                formation.OnAfterArrangementOrderApplied += OnFormationArrangementOrder;
                _hookedFormations.Add(formation);
            }
            catch (Exception e)
            {
                Log.Debug("Hook 编队失败: " + e.Message);
            }
        }

        private void UnhookFormation(Formation formation)
        {
            if (formation == null)
            {
                return;
            }

            try
            {
                formation.OnBeforeMovementOrderApplied -= OnFormationMovementOrder;
                formation.OnAfterArrangementOrderApplied -= OnFormationArrangementOrder;
            }
            catch
            {
            }
        }

        private void OnTeamFormationsChanged(Team team, Formation formation)
        {
            try
            {
                HookFormation(formation);
            }
            catch (Exception e)
            {
                Log.Debug("OnTeamFormationsChanged 异常: " + e.Message);
            }
        }

        // ── 我方下令 ─────────────────────────────────────────────

        private void OnPlayerOrderIssued(
            OrderType orderType,
            MBReadOnlyList<Formation> appliedFormations,
            OrderController orderController,
            params object[] delegateParams)
        {
            try
            {
                if (_server)
                {
                    return;
                }

                Mission mission = Mission.Current;
                if (mission == null)
                {
                    return;
                }

                // 注意：这里**不**因为 IsFastForward 就静音。原 mod 单机会挡，但联机里快进是常用操作，
                // 一旦挡掉玩家会觉得"号角时有时无"。音效本身是本地播放，快进不受影响。
                float now = mission.CurrentTime;
                OrderKind kind = OrderCatalog.Classify(orderType);
                int units = OrderCatalog.TotalUnits(appliedFormations);

                if (_cfg.PlayerHorns)
                {
                    string path = OrderCatalog.PlayerHornPath(kind, units, _cfg);
                    if (!string.IsNullOrEmpty(path))
                    {
                        Vec3 position = SpeakerPosition(orderController, appliedFormations);
                        _horns.Play(path, position, now);
                        Log.Debug("[horn:player] " + kind + " " + units + "人 -> " + path
                            + " (" + position.X.ToString("0") + "," + position.Y.ToString("0") + "," + position.Z.ToString("0") + ")");
                    }
                    else
                    {
                        Log.Debug("[horn:player] 静音: kind=" + kind + " 人数=" + units
                            + "（阈值 " + _cfg.PlayerHornSmall + "/" + _cfg.PlayerHornLarge + "）");
                    }
                }

                if (_cfg.ChargeShout && kind == OrderKind.Charge)
                {
                    int queued = _shouts.QueueCharge(appliedFormations, _cfg, now);
                    Log.Debug("[shout] 排队 " + queued + " 人（" + units + "人编队）");
                }

                if (_cfg.Popup)
                {
                    Popup(kind, appliedFormations, orderController);
                }

                if (_cfg.AutoDismount && (kind == OrderKind.Charge || kind == OrderKind.Move || kind == OrderKind.Advance))
                {
                    TryAutoDismount(appliedFormations);
                }
            }
            catch (Exception e)
            {
                Log.Debug("OnPlayerOrderIssued 异常: " + e.Message);
            }
        }

        // ── AI / 敌方编队 ────────────────────────────────────────

        private void OnFormationMovementOrder(Formation formation, MovementOrder.MovementOrderEnum movementOrder)
        {
            try
            {
                if (_server)
                {
                    return;
                }

                Mission mission = Mission.Current;
                if (mission == null || formation == null)
                {
                    return;
                }

                OrderKind kind = OrderCatalog.FromMovementOrder(movementOrder);
                if (!OrderCatalog.IsAiHornWorthy(kind))
                {
                    // AI 每几秒就重下一次 Move/Follow/Stand，全播会变成节拍器
                    return;
                }

                float now = mission.CurrentTime;
                bool playerSide = formation.Team != null && formation.Team == _playerTeam;

                if (playerSide)
                {
                    if (!_cfg.PlayerHorns || !_cfg.AiTeammateHorns || !formation.IsAIControlled)
                    {
                        return;
                    }

                    string allyPath = OrderCatalog.PlayerHornPath(kind, formation.CountOfUnits, _cfg);
                    if (string.IsNullOrEmpty(allyPath))
                    {
                        return;
                    }

                    if (TryPlayRateLimited(formation, allyPath, now, "ai-ally:" + kind, _cfg.AiHornCooldown))
                    {
                        MaybeCaptainReport(formation, kind);
                        if (_cfg.ChargeShout && kind == OrderKind.Charge)
                        {
                            int queued = _shouts.QueueCharge(new Formation[] { formation }, _cfg, now);
                            Log.Debug("[shout] 友军冲锋，排队 " + queued + " 人（" + formation.CountOfUnits + "人编队）");
                        }
                    }
                    return;
                }

                if (!_cfg.EnemyHorns)
                {
                    return;
                }

                if (_cfg.EnemyHornsHostOnly && !BattleHostProbe.IsLocalHost)
                {
                    return;
                }

                if (_cfg.EnemyHornsSkipRanged && OrderCatalog.IsRangedOrHorseArcher(formation.LogicalClass))
                {
                    return;
                }

                string enemyPath = OrderCatalog.EnemyHornPath(kind, formation.CountOfUnits, _cfg);
                if (string.IsNullOrEmpty(enemyPath))
                {
                    return;
                }

                if (TryPlayRateLimited(formation, enemyPath, now, "enemy:" + kind, _cfg.AiHornCooldown))
                {
                    MaybeCaptainReport(formation, kind);
                    if (_cfg.ChargeShout && kind == OrderKind.Charge)
                    {
                        int queued = _shouts.QueueCharge(new Formation[] { formation }, _cfg, now);
                        Log.Debug("[shout] 敌方冲锋，排队 " + queued + " 人（" + formation.CountOfUnits + "人编队）");
                    }
                }
            }
            catch (Exception e)
            {
                Log.Debug("OnFormationMovementOrder 异常: " + e.Message);
            }
        }

        private void OnFormationArrangementOrder(Formation formation, ArrangementOrder.ArrangementOrderEnum arrangementOrder)
        {
            try
            {
                if (_server)
                {
                    return;
                }

                Mission mission = Mission.Current;
                if (mission == null || formation == null)
                {
                    return;
                }

                bool playerSide = formation.Team != null && formation.Team == _playerTeam;
                if (playerSide && (!_cfg.AiTeammateHorns || !formation.IsAIControlled))
                {
                    return;
                }

                if (!playerSide)
                {
                    if (!_cfg.EnemyHorns)
                    {
                        return;
                    }
                    if (_cfg.EnemyHornsHostOnly && !BattleHostProbe.IsLocalHost)
                    {
                        return;
                    }
                    if (_cfg.EnemyHornsSkipRanged && OrderCatalog.IsRangedOrHorseArcher(formation.LogicalClass))
                    {
                        return;
                    }
                }

                if (!_cfg.PlayerHorns && playerSide)
                {
                    return;
                }

                float now = mission.CurrentTime;
                string path = playerSide
                    ? OrderCatalog.PlayerHornPath(OrderKind.Arrange, formation.CountOfUnits, _cfg)
                    : OrderCatalog.EnemyHornPath(OrderKind.Arrange, formation.CountOfUnits, _cfg);

                if (string.IsNullOrEmpty(path))
                {
                    return;
                }

                if (TryPlayRateLimited(formation, path, now,
                    (playerSide ? "ai-ally:arrange:" : "enemy:arrange:") + arrangementOrder, _cfg.AiHornCooldown))
                {
                    MaybeCaptainReport(formation, OrderKind.Arrange);
                }
            }
            catch (Exception e)
            {
                Log.Debug("OnFormationArrangementOrder 异常: " + e.Message);
            }
        }

        // ── 具体动作 ─────────────────────────────────────────────

        private bool TryPlayRateLimited(Formation formation, string path, float now, string tag, float cooldown = -1f)
        {
            if (cooldown < 0f)
            {
                cooldown = _cfg.HornCooldown;
            }

            float last;
            if (_lastHornAt.TryGetValue(formation, out last) && now - last < cooldown)
            {
                return false;
            }
            _lastHornAt[formation] = now;

            Vec3 position = FormationPosition(formation);

            bool played = _horns.Play(path, position, now);
            Log.Debug("[horn:" + tag + "] " + formation.CountOfUnits + "人 -> " + path
                + (played ? string.Empty : "（播放失败）"));
            return played;
        }

        /// <summary>
        /// 「小队长报告」：AI 编队冲锋/撤退时，以该编队队长的名义弹一条左侧播报。
        /// 原 mod 对 AI 编队也会弹（PopUpMessage(..., speaker=captain)），我们之前只对玩家自己的命令弹，
        /// 所以看起来"小队长没有战场报告"。
        /// </summary>
        private void MaybeCaptainReport(Formation formation, OrderKind kind)
        {
            if (!_cfg.CaptainReport || !_cfg.Popup || formation == null)
            {
                return;
            }

            Mission mission = Mission.Current;
            if (mission == null)
            {
                return;
            }

            float now = mission.CurrentTime;
            if (_lastCaptainReportAt >= 0f && now - _lastCaptainReportAt < _cfg.CaptainReportInterval)
            {
                return;
            }

            Agent speaker = null;
            try
            {
                speaker = formation.Captain;
            }
            catch
            {
            }

            if (speaker == null)
            {
                try
                {
                    // 没有正式队长就退而取"中位士兵"，至少播报里有个具体的人
                    speaker = formation.GetMedianAgent(false, false, formation.CurrentPosition);
                }
                catch
                {
                }
            }

            string text = OrderCatalog.VoiceText(kind, OrderCatalog.FormationClassText(formation.LogicalClass));
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            string speakerName = null;
            try
            {
                if (speaker != null)
                {
                    speakerName = speaker.Name;
                }
            }
            catch
            {
            }

            if (!string.IsNullOrEmpty(speakerName))
            {
                text = speakerName + "：" + text;
            }

            try
            {
                MBInformationManager.AddQuickInformation(
                    new TextObject("{=!}" + text),
                    0,
                    speaker == null ? null : speaker.Character,
                    null,
                    string.Empty);
                _lastCaptainReportAt = now;
                Log.Debug("[captain-report] " + text + "（" + formation.LogicalClass
                    + " / " + formation.CountOfUnits + "人）");
            }
            catch (Exception e)
            {
                Log.Debug("[captain-report] 失败: " + e.Message);
            }
        }

        private Vec3 SpeakerPosition(OrderController orderController, MBReadOnlyList<Formation> formations)
        {
            try
            {
                Agent owner = orderController == null ? null : orderController.Owner;
                if (owner != null && owner.IsActive())
                {
                    return owner.Position;
                }
            }
            catch
            {
            }

            if (formations != null && formations.Count > 0 && formations[0] != null)
            {
                return FormationPosition(formations[0]);
            }

            return Vec3.Zero;
        }

        /// <summary>编队的三维位置：优先取中位士兵的坐标（含高度），拿不到就退回编队平面位置。</summary>
        private static Vec3 FormationPosition(Formation formation)
        {
            try
            {
                Agent median = formation.GetMedianAgent(true, true, formation.CurrentPosition);
                if (median != null)
                {
                    return median.Position;
                }
            }
            catch
            {
            }

            try
            {
                Vec2 flat = formation.CurrentPosition;
                return new Vec3(flat.X, flat.Y, 0f);
            }
            catch
            {
                return Vec3.Zero;
            }
        }

        private void Popup(OrderKind kind, MBReadOnlyList<Formation> formations, OrderController orderController)
        {
            try
            {
                if (kind == OrderKind.None || kind == OrderKind.Face)
                {
                    return;
                }

                Agent speaker = orderController == null ? null : orderController.Owner;
                if (_cfg.PopupOnlyHero && (speaker == null || !speaker.IsHero))
                {
                    return;
                }

                if (_cfg.PopupFrequency < 100 && _random.Next(100) >= _cfg.PopupFrequency)
                {
                    return;
                }

                string subject = OrderCatalog.FormationSubject(formations);
                string text = OrderCatalog.VoiceText(kind, subject);
                if (string.IsNullOrEmpty(text))
                {
                    return;
                }

                string speakerName = null;
                try
                {
                    if (speaker != null)
                    {
                        speakerName = speaker.Name;
                    }
                }
                catch
                {
                }

                if (!string.IsNullOrEmpty(speakerName))
                {
                    text = speakerName + "：" + text;
                }

                TextObject message = new TextObject("{=!}" + text);
                MBInformationManager.AddQuickInformation(
                    message,
                    0,
                    speaker == null ? null : speaker.Character,
                    null,
                    string.Empty);
            }
            catch (Exception e)
            {
                Log.Debug("播报失败: " + e.Message);
            }
        }

        private void TryAutoDismount(MBReadOnlyList<Formation> formations)
        {
            try
            {
                if (_server)
                {
                    return;
                }

                if (!BattleHostProbe.IsLocalHost)
                {
                    Log.Debug("[dismount] 非 host，跳过（改 agent 状态在别人那里看不到）");
                    return;
                }

                if (formations == null)
                {
                    return;
                }

                for (int i = 0; i < formations.Count; i++)
                {
                    Formation formation = formations[i];
                    if (formation == null)
                    {
                        continue;
                    }

                    FormationClass formationClass = formation.LogicalClass;
                    bool foot = formationClass == FormationClass.Infantry
                        || formationClass == FormationClass.Ranged
                        || formationClass == FormationClass.Skirmisher
                        || formationClass == FormationClass.HeavyInfantry;
                    if (!foot)
                    {
                        continue;
                    }

                    Agent captain = formation.Captain;
                    if (captain == null || !captain.IsActive() || !captain.HasMount)
                    {
                        continue;
                    }

                    captain.SetRidingOrder(RidingOrder.RidingOrderEnum.Dismount);
                    Log.Debug("[dismount] " + formationClass + " 队长下马: " + (captain.Name ?? "?"));
                }
            }
            catch (Exception e)
            {
                Log.Debug("[dismount] 异常: " + e.Message);
            }
        }
    }
}
