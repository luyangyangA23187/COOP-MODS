using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews.Order;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.ScreenSystem;

namespace CoopRtsCamera
{
    /// <summary>指挥层主循环：修饰键按住时接管左键/中键与热键。本类引用 View 程序集，只在客户端实例化。</summary>
    internal sealed class CommandMissionBehavior : MissionBehavior
    {
        private readonly CommandConfig _cfg;
        private readonly CommandBindings _keys;
        private readonly CommandQueue _queue = new CommandQueue();
        private readonly List<Formation> _scratch = new List<Formation>();
        private readonly List<Formation> _volleyTargets = new List<Formation>();

        private MissionScreen _screen;
        private OrderTroopPlacer _placer;
        private bool _placerSuspended;
        private bool _placerWasSuspended;
        private bool _noScreenLogged;
        private bool _noPlacerLogged;

        private bool _dragging;
        private bool _dragForWidth;
        private bool _dragForQueue;
        private WorldPosition _dragBegin;

        private CommandOrder _active;
        private bool _volleyOn;
        private bool _volleyFiring;
        private float _volleyTimer;

        internal CommandMissionBehavior(CommandConfig cfg)
        {
            _cfg = cfg;
            _keys = new CommandBindings(cfg);
            CommandGate.Reset();
            // Mission.AddMissionBehavior 只调 OnCreated，OnBehaviorInitialize 不会来，就绪信息在这里写
            Log.Info("[command] 指挥层就绪：修饰键 " + _cfg.KeyModifier + "，左键划阵线/点移动，队列入队键 " + _cfg.KeyQueue
                + "，宽度键 " + _cfg.KeyWidth + "，热键 " + _cfg.KeyCharge + "/" + _cfg.KeyDefend + "/" + _cfg.KeyFaceEnemy
                + "/" + _cfg.KeyFollow + "/" + _cfg.KeyVolley + "/" + _cfg.KeySelectAll + "/" + _cfg.KeyClear);
        }

        public override MissionBehaviorType BehaviorType
        {
            get { return MissionBehaviorType.Other; }
        }

        protected override void OnEndMission()
        {
            ResetState();
            base.OnEndMission();
        }

        public override void OnRemoveBehavior()
        {
            ResetState();
            base.OnRemoveBehavior();
        }

        public override void OnMissionTick(float dt)
        {
            Mission mission = Mission;
            if (mission == null || mission.MainAgent == null)
            {
                // 主英雄阵亡时解除齐射压火，避免远程编队卡在停火状态
                if (_volleyOn)
                {
                    StopVolley(mission != null ? mission.PlayerTeam : null);
                }
                SetPlacerSuspended(false);
                return;
            }

            Resolve(mission);
            if (_screen == null || !_screen.IsMissionTickable
                || _screen.SceneLayer == null || _screen.SceneLayer != ScreenManager.FocusedLayer)
            {
                SetPlacerSuspended(false);
                return;
            }

            Team team;
            OrderController controller;
            if (!CommandGate.TryGetController(mission, out team, out controller))
            {
                SetPlacerSuspended(false);
                return;
            }

            bool modifier = _keys.ModifierDown;
            SetPlacerSuspended(modifier);

            if (modifier)
            {
                HandleHotkeys(mission, team, controller);
                HandleMouse(mission, team, controller);
            }
            else
            {
                _dragging = false;
            }

            UpdateQueue(mission, team, controller, dt);
            UpdateVolley(mission, team, dt);
        }

        /// <summary>1.5.7 起 MissionScreen 是 ScreenBase 而不是 MissionBehavior，从 MissionView 或顶层屏幕取。</summary>
        private void Resolve(Mission mission)
        {
            if (_placer == null)
            {
                _placer = mission.GetMissionBehavior<OrderTroopPlacer>();
                if (_placer == null) Log.Once(ref _noPlacerLogged, "warn", "[command] 没找到 OrderTroopPlacer，原版左键下令不会被压住");
            }

            MissionScreen screen = _placer != null ? _placer.MissionScreen : null;
            _screen = screen != null ? screen : ScreenManager.TopScreen as MissionScreen;
            if (_screen == null) Log.Once(ref _noScreenLogged, "warn", "[command] 当前没有 MissionScreen，指挥层不接管鼠标");
        }

        /// <summary>按住修饰键时压住原版左键下令，松开还原之前的状态，避免把原版已暂停的放置器误打开。</summary>
        private void SetPlacerSuspended(bool value)
        {
            if (_placerSuspended == value) return;
            _placerSuspended = value;
            if (_placer == null) return;

            if (value)
            {
                _placerWasSuspended = _placer.SuspendTroopPlacer;
                _placer.SuspendTroopPlacer = true;
            }
            else
            {
                _placer.SuspendTroopPlacer = _placerWasSuspended;
                _placerWasSuspended = false;
            }
        }

        private void ResetState()
        {
            _dragging = false;
            _dragForWidth = false;
            _dragForQueue = false;
            _queue.Clear();
            _active = null;
            _scratch.Clear();
            _volleyOn = false;
            _volleyFiring = false;
            _volleyTimer = 0f;
            _volleyTargets.Clear();
            SetPlacerSuspended(false);
            _screen = null;
            _placer = null;
            CommandGate.Reset();
        }

        private void HandleHotkeys(Mission mission, Team team, OrderController controller)
        {
            if (CommandBindings.Pressed(_keys.Charge)) { OnCharge(mission, team, controller); return; }
            if (CommandBindings.Pressed(_keys.Defend)) { OnDefend(mission, team, controller); return; }
            if (CommandBindings.Pressed(_keys.FaceEnemy)) { OnFaceEnemy(mission, team, controller); return; }
            if (CommandBindings.Pressed(_keys.Follow)) { OnFollow(mission, team, controller); return; }
            if (CommandBindings.Pressed(_keys.Volley)) { ToggleVolley(mission, team, controller); return; }
            // uiFeedback=false：带 true 会让原版对每个编队 MakeVoice，撞 Coop 的语音通道
            if (CommandBindings.Pressed(_keys.SelectAll)) { controller.SelectAllFormations(false); Log.Info("[command] 全选本方编队"); return; }
            if (CommandBindings.Pressed(_keys.Clear))
            {
                controller.ClearSelectedFormations();
                Log.Info("[command] 清空选择");
            }
        }

        private void OnCharge(Mission mission, Team team, OrderController controller)
        {
            List<Formation> selected;
            if (!CommandGate.AllSelected(controller, mission, team, out selected)) return;

            controller.SetOrder(OrderType.Charge);
            Log.Info("[command] 冲锋: " + selected.Count + " 个编队");
        }

        private void OnDefend(Mission mission, Team team, OrderController controller)
        {
            if (!_cfg.DefensiveEnabled)
            {
                Log.Info("[command] 防守姿态已在配置里关掉");
                return;
            }

            List<Formation> selected;
            if (!CommandGate.AllSelected(controller, mission, team, out selected)) return;

            controller.SetOrder(OrderType.StandYourGround);
            for (int i = 0; i < selected.Count; i++)
            {
                selected[i].SetArrangementOrder(ArrangementOrder.ArrangementOrderShieldWall);
                selected[i].SetFiringOrder(FiringOrder.FiringOrderHoldYourFire);
            }
            Log.Info("[command] 防守姿态: " + selected.Count + " 个编队停步+盾墙+压火");
        }

        private void OnFaceEnemy(Mission mission, Team team, OrderController controller)
        {
            List<Formation> selected;
            if (!CommandGate.AllSelected(controller, mission, team, out selected)) return;

            controller.SetOrder(OrderType.LookAtEnemy);
            Log.Info("[command] 面朝敌方: " + selected.Count + " 个编队");
        }

        private void OnFollow(Mission mission, Team team, OrderController controller)
        {
            List<Formation> selected;
            if (!CommandGate.AllSelected(controller, mission, team, out selected)) return;

            controller.SetOrder(OrderType.FollowMe);
            Log.Info("[command] 跟随: " + selected.Count + " 个编队");
        }

        private void HandleMouse(Mission mission, Team team, OrderController controller)
        {
            if (Input.IsKeyPressed(InputKey.LeftMouseButton))
            {
                StartDrag(mission);
            }
            else if (Input.IsKeyReleased(InputKey.LeftMouseButton))
            {
                if (_dragging) FinishDrag(mission, team, controller);
            }
            else if (Input.IsKeyPressed(InputKey.MiddleMouseButton))
            {
                FocusFire(mission, team, controller);
            }
        }

        private void StartDrag(Mission mission)
        {
            WorldPosition begin;
            if (!CommandGeometry.TryPickGround(mission, _screen, out begin))
            {
                _dragging = false;
                return;
            }

            _dragging = true;
            _dragBegin = begin;
            _dragForWidth = _keys.WidthDown;
            _dragForQueue = _cfg.QueueEnabled && _keys.QueueDown;
        }

        private void FinishDrag(Mission mission, Team team, OrderController controller)
        {
            _dragging = false;

            WorldPosition end;
            if (!CommandGeometry.TryPickGround(mission, _screen, out end))
            {
                Log.Debug("[command] 松开左键时拾取不到地面点，忽略");
                return;
            }

            float distance = CommandGeometry.Distance(_dragBegin.AsVec2, end.AsVec2);

            if (_dragForWidth)
            {
                ApplyWidth(mission, team, controller, distance);
                return;
            }

            if (distance >= _cfg.DragThreshold)
            {
                if (_dragForQueue) QueueMove(mission, team, controller, end);
                else ApplyLineMove(mission, team, controller, _dragBegin, end);
                return;
            }

            Formation picked = CommandGeometry.TryPickFormation(mission, _screen);
            if (picked != null)
            {
                HandleFormationClick(mission, team, controller, picked);
                return;
            }

            if (_dragForQueue) QueueMove(mission, team, controller, end);
            else ApplyPointMove(mission, team, controller, end);
        }

        private void HandleFormationClick(Mission mission, Team team, OrderController controller, Formation picked)
        {
            if (picked.Team != team)
            {
                Log.Debug("[command] 点中敌方编队，集火请用中键");
                return;
            }

            if (!_cfg.SelectFormationEnabled) return;
            if (!CommandGate.CanOrder(picked, mission, team)) return;

            if (controller.IsFormationListening(picked))
            {
                controller.DeselectFormation(picked);
                Log.Info("[command] 取消选择编队 " + picked.Index);
                return;
            }

            if (!controller.IsFormationSelectable(picked))
            {
                Log.Info("[command] 编队不可选（没有活人或不在本机名下）");
                return;
            }

            controller.SelectFormation(picked);
            Log.Info("[command] 选择编队 " + picked.Index);
        }

        private void ApplyLineMove(Mission mission, Team team, OrderController controller, WorldPosition begin, WorldPosition end)
        {
            List<Formation> selected;
            if (!CommandGate.AllSelected(controller, mission, team, out selected)) return;

            controller.SetOrderWithTwoPositions(OrderType.MoveToLineSegment, begin, end);
            Log.Info("[command] 划阵线移动/朝向: " + selected.Count + " 个编队");
        }

        private void ApplyPointMove(Mission mission, Team team, OrderController controller, WorldPosition click)
        {
            List<Formation> selected;
            if (!CommandGate.AllSelected(controller, mission, team, out selected)) return;

            if (selected.Count == 1 || !_cfg.FormationLock)
            {
                controller.SetOrderWithPosition(OrderType.Move, click);
                Log.Info("[command] 移动 " + selected.Count + " 个编队");
                return;
            }

            Vec2 center = CommandGeometry.WeightedCenter(selected);
            float z = click.GetGroundVec3().Z;
            for (int i = 0; i < selected.Count; i++)
            {
                Formation formation = selected[i];
                Vec2 offset = CommandGeometry.Delta(CommandGeometry.OrderPoint(formation), center);
                Vec2 target = CommandGeometry.Shift(click.AsVec2, offset);
                formation.SetMovementOrder(MovementOrder.MovementOrderMove(CommandGeometry.GroundPoint(mission, target, z)));
            }

            Log.Info("[command] 相对位置移动 " + selected.Count + " 个编队");
        }

        /// <summary>Shift+左键：把这次移动压进队列；非锁定模式各编队目标点相同。</summary>
        private void QueueMove(Mission mission, Team team, OrderController controller, WorldPosition click)
        {
            if (!_cfg.QueueEnabled)
            {
                ApplyPointMove(mission, team, controller, click);
                return;
            }

            List<Formation> selected;
            if (!CommandGate.AllSelected(controller, mission, team, out selected)) return;

            CommandOrder order = new CommandOrder();
            Vec2 center = _cfg.FormationLock ? CommandGeometry.WeightedCenter(selected) : click.AsVec2;
            float z = click.GetGroundVec3().Z;
            for (int i = 0; i < selected.Count; i++)
            {
                Formation formation = selected[i];
                Vec2 offset = _cfg.FormationLock
                    ? CommandGeometry.Delta(CommandGeometry.OrderPoint(formation), center)
                    : new Vec2(0f, 0f);
                Vec2 target = CommandGeometry.Shift(click.AsVec2, offset);
                order.AddMove(formation, CommandGeometry.GroundPoint(mission, target, z));
            }

            _queue.Append(order, _cfg.QueueMax);
        }

        private void ApplyWidth(Mission mission, Team team, OrderController controller, float distance)
        {
            List<Formation> selected;
            if (!CommandGate.AllSelected(controller, mission, team, out selected)) return;

            if (distance < 0.5f)
            {
                Log.Debug("[command] 宽度拖拽距离太短，忽略");
                return;
            }

            for (int i = 0; i < selected.Count; i++)
            {
                Formation formation = selected[i];
                float width = Config.ClampFloat(distance, formation.MinimumWidth, formation.MaximumWidth);
                formation.SetFormOrder(FormOrder.FormOrderCustom(width));
            }

            Log.Info("[command] 编队宽度改为 " + distance.ToString("0.0") + "m，" + selected.Count + " 个编队");
        }

        // 中键点敌方编队：SetOrderWithFormation 在 1.5.7 只认 Charge/Advance，Charge 会写 MovementOrderCharge + SetTargetFormation
        private void FocusFire(Mission mission, Team team, OrderController controller)
        {
            if (!_cfg.FocusFireEnabled) return;

            Formation target = CommandGeometry.TryPickFormation(mission, _screen);
            if (target == null || target.Team == team)
            {
                Log.Debug("[command] 中键集火需要点在敌方编队身上");
                return;
            }

            List<Formation> selected;
            if (!CommandGate.AllSelected(controller, mission, team, out selected)) return;

            controller.SetOrderWithFormation(OrderType.Charge, target);
            Log.Info("[command] 集火敌方编队 " + target.Index + "，本方 " + selected.Count + " 个编队冲锋");
        }

        /// <summary>齐射用开火令做节拍：原版只有自由射击/压火两档，没有逐轮齐射的公开入口。</summary>
        private void ToggleVolley(Mission mission, Team team, OrderController controller)
        {
            if (!_cfg.VolleyEnabled)
            {
                Log.Info("[command] 齐射已在配置里关掉");
                return;
            }

            if (_volleyOn)
            {
                StopVolley(team);
                Log.Info("[command] 齐射结束，恢复自由射击");
                return;
            }

            List<Formation> targets = CommandGate.FilterSelected(controller, mission, team);
            if (targets.Count == 0) return;

            _volleyTargets.Clear();
            for (int i = 0; i < targets.Count; i++)
            {
                targets[i].SetFiringOrder(FiringOrder.FiringOrderHoldYourFire);
                _volleyTargets.Add(targets[i]);
            }

            _volleyOn = true;
            _volleyFiring = false;
            _volleyTimer = _cfg.VolleyHoldSeconds;
            Log.Info("[command] 齐射开始: " + _volleyTargets.Count + " 个编队，先压火 " + _cfg.VolleyHoldSeconds + "s");
        }

        private void StopVolley(Team team)
        {
            for (int i = 0; i < _volleyTargets.Count; i++)
            {
                Formation f = _volleyTargets[i];
                if (f != null && (team == null || f.Team == team) && !f.IsAIControlled)
                {
                    f.SetFiringOrder(FiringOrder.FiringOrderFireAtWill);
                }
            }

            _volleyTargets.Clear();
            _volleyOn = false;
            _volleyFiring = false;
        }

        private void UpdateVolley(Mission mission, Team team, float dt)
        {
            if (!_volleyOn) return;

            _volleyTimer -= dt;
            if (_volleyTimer > 0f) return;

            _volleyFiring = !_volleyFiring;
            FiringOrder order = _volleyFiring ? FiringOrder.FiringOrderFireAtWill : FiringOrder.FiringOrderHoldYourFire;
            for (int i = _volleyTargets.Count - 1; i >= 0; i--)
            {
                Formation f = _volleyTargets[i];
                if (!CommandGate.CanOrder(f, mission, team))
                {
                    _volleyTargets.RemoveAt(i);
                    continue;
                }
                f.SetFiringOrder(order);
            }

            if (_volleyTargets.Count == 0)
            {
                _volleyOn = false;
                _volleyFiring = false;
                Log.Info("[command] 齐射目标已全部失权或清空，自动结束");
                return;
            }

            _volleyTimer = _volleyFiring ? _cfg.VolleyFireSeconds : _cfg.VolleyHoldSeconds;
            Log.Debug("[command] 齐射节拍: " + (_volleyFiring ? "放" : "压") + " " + _volleyTimer.ToString("0.0") + "s");
        }

        private void UpdateQueue(Mission mission, Team team, OrderController controller, float dt)
        {
            if (!_cfg.QueueEnabled) return;

            if (_active == null)
            {
                CommandOrder next = _queue.Peek();
                if (next == null) return;
                _queue.RemoveFirst();
                _active = next;
                IssueMove(mission, team, _active);
                return;
            }

            _active.Elapsed += dt;
            if (_active.Elapsed > _cfg.QueueTimeout)
            {
                Log.Warn("[command] 队列指令超时（" + _cfg.QueueTimeout + "s），跳过");
                _active = null;
                return;
            }

            _scratch.Clear();
            foreach (Formation formation in _active.Pending)
            {
                if (formation == null || formation.Team != team || formation.IsAIControlled)
                {
                    _scratch.Add(formation);
                    continue;
                }

                if (CommandGeometry.Arrived(formation, TargetOf(_active, formation), _cfg.QueueArriveRadius))
                {
                    _scratch.Add(formation);
                }
            }

            for (int i = 0; i < _scratch.Count; i++) _active.Pending.Remove(_scratch[i]);

            if (_active != null && _active.Pending.Count == 0)
            {
                Log.Debug("[command] 队列指令完成");
                _active = null;
            }
        }

        private void IssueMove(Mission mission, Team team, CommandOrder order)
        {
            int issued = 0;
            for (int i = 0; i < order.Targets.Count; i++)
            {
                Formation formation = order.Targets[i];
                if (!CommandGate.CanOrder(formation, mission, team))
                {
                    order.Pending.Remove(formation);
                    continue;
                }

                formation.SetMovementOrder(MovementOrder.MovementOrderMove(order.Positions[i]));
                issued++;
            }

            Log.Info("[command] 队列出队: 移动 " + issued + " 个编队");
            if (order.Pending.Count == 0) _active = null;
        }

        private static WorldPosition TargetOf(CommandOrder order, Formation formation)
        {
            int index = order.Targets.IndexOf(formation);
            return index >= 0 ? order.Positions[index] : default(WorldPosition);
        }
    }
}
