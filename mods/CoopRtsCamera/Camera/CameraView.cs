using System.Reflection;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.ScreenSystem;

namespace CoopRtsCamera
{
    // [DefaultView] 让 ViewCreatorManager 在每场 mission 自动实例化本视图，不需要 Harmony 挂点
    [DefaultView]
    public sealed class CoopCameraView : MissionView
    {
        private CameraConfig _cfg;
        private CameraHotKeys _keys;
        private CameraRig _rig;
        private MissionMainAgentController _mainAgentController;
        private Agent _heroAgent;
        private AgentControllerType _heroControllerBefore;
        private bool _heroControllerChanged;
        private bool _ready;
        private bool _warnedNoController;
        private bool _warnedNoAgent;
        private bool _warnedNoFormation;
        private bool _warnedControllerReverted;
        private bool _warnedPlayerMode;
        private bool _warnedCustomCamera;
        private bool _controllerDisabledByUs;
        private bool _hudHiddenByUs;
        private bool _deploymentFinished;

        public override void OnMissionScreenInitialize()
        {
            base.OnMissionScreenInitialize();

            // HUD 是进程级静态状态，上一场留下的隐藏要在每场开始时清掉
            CameraHud.Reset();

            _cfg = CameraFeature.Current;
            if (_cfg == null || !_cfg.Enabled)
            {
                return;
            }

            _keys = CameraHotKeys.FromConfig(_cfg);
            _rig = new CameraRig(_cfg, new CameraFollow());
            CameraCrosshair.Install();
            CameraTakeoverGuard.Install();
            _ready = true;
            Log.Info("[camera] 视图就绪，toggle=" + _keys.Toggle + " hud=" + _keys.Hud);
        }

        public override void OnMissionScreenTick(float dt)
        {
            base.OnMissionScreenTick(dt);
            if (!_ready || MissionScreen == null)
            {
                return;
            }

            IInputContext input = Input;
            if (input == null)
            {
                return;
            }

            Mission mission = Mission;
            MissionScreen screen = MissionScreen;
            if (mission == null || screen == null)
            {
                return;
            }

            // 拍照模式、攻城器械、对话/过场与结算阶段原版会绕过我们的相机，留在自由视角只会冻住英雄
            if (_rig.Active && (screen.IsPhotoModeEnabled || screen.CustomCamera != null
                || screen.IsConversationActive || IsBlockedMissionMode(mission) || IsMissionEnding(mission)))
            {
                LeaveFreeCamera();
                return;
            }

            bool deploymentFinished = mission.IsDeploymentFinished;
            if (_rig.Active && _cfg.ExitOnBattleStart && deploymentFinished && !_deploymentFinished)
            {
                Log.Info("[camera] 部署结束，自动退出自由视角");
                LeaveFreeCamera();
            }

            _deploymentFinished = deploymentFinished;

            bool focused = IsSceneFocused(screen);
            if (focused && CameraHotKeys.Pressed(input, _keys.Toggle))
            {
                ToggleFreeCamera();
            }

            if (focused && CameraHotKeys.Pressed(input, _keys.Hud))
            {
                CameraHud.Toggle();
            }

            if (!_rig.Active)
            {
                CameraHud.Tick(MissionScreen);
                return;
            }

            if (focused && CameraHotKeys.Pressed(input, _keys.FollowAgent))
            {
                ToggleFollowAgent();
            }

            if (focused && CameraHotKeys.Pressed(input, _keys.FollowFormation))
            {
                ToggleFollowFormation();
            }

            if (_cfg.HeroControl != HeroControlMode.Player)
            {
                // 原版 MissionScreen.UpdateCamera 会把 IsDisabled 改回 false，每帧重设一次
                EnsureMainAgentController(Mission);
                if (_mainAgentController != null)
                {
                    _mainAgentController.IsDisabled = true;
                }

                if (_cfg.HeroControl == HeroControlMode.Ai)
                {
                    KeepHeroControl();
                }
                else
                {
                    FreezeHero();
                }
            }
            CameraHud.Tick(MissionScreen);
        }

        // 返回 true 后 MissionScreen.CheckForUpdateCamera 本帧不再走原版相机更新
        public override bool UpdateOverridenCamera(float dt)
        {
            if (!_ready || _rig == null || !_rig.Active)
            {
                return false;
            }

            MissionScreen screen = MissionScreen;
            Mission mission = Mission;
            if (screen == null || mission == null)
            {
                return false;
            }

            if (IsSceneFocused(screen))
            {
                _rig.Update(dt, screen, mission, Input);
            }
            _rig.Commit(screen, mission);
            return true;
        }

        public override void OnMissionScreenFinalize()
        {
            Restore();
            base.OnMissionScreenFinalize();
        }

        public override void OnRemoveBehavior()
        {
            Restore();
            OrderPanelUi.OnMissionEnd();
            base.OnRemoveBehavior();
        }

        private void ToggleFreeCamera()
        {
            if (_rig.Active)
            {
                LeaveFreeCamera();
            }
            else
            {
                EnterFreeCamera();
            }
        }

        private void EnterFreeCamera()
        {
            Mission mission = Mission;
            MissionScreen screen = MissionScreen;
            if (mission == null || screen == null)
            {
                return;
            }

            // 攻城器械/拍照模式/对话与过场用 CustomCamera 或专属镜头，进去只会冻住英雄
            if (screen.CustomCamera != null || screen.IsPhotoModeEnabled
                || screen.IsConversationActive || IsBlockedMissionMode(mission))
            {
                Log.Once(ref _warnedCustomCamera, "warn", "[camera] 自定义相机或对话/过场接管中，先退出再开自由视角");
                return;
            }

            if (!_rig.Activate(screen, mission))
            {
                return;
            }

            CameraTakeoverGuard.SetActive(true);
            _deploymentFinished = mission.IsDeploymentFinished;

            if (_cfg.HeroControl == HeroControlMode.Player)
            {
                Log.Once(ref _warnedPlayerMode, "warn", "[camera] 英雄控制=player：只接管镜头，WASD 与鼠标仍会驱动英雄");
            }
            else
            {
                // 保持 Controller=Player（联机身份不变），只停输入：Disable 关原版控制器的 tick，IsDisabled 清锁定目标
                EnsureMainAgentController(mission);
                if (_mainAgentController != null)
                {
                    _mainAgentController.IsDisabled = true;
                    if (!_controllerDisabledByUs)
                    {
                        _mainAgentController.Disable();
                        _controllerDisabledByUs = true;
                    }
                }
                else
                {
                    Log.Once(ref _warnedNoController, "warn", "[camera] 找不到 MissionMainAgentController，自由视角下英雄仍会响应移动输入");
                }

                if (_cfg.HeroControl == HeroControlMode.Ai)
                {
                    ApplyHeroControl(mission);
                }
            }

            CameraCrosshair.SetHidden(true);

            if (_cfg.HideHudOnEnter)
            {
                CameraHud.SetHidden(true);
                _hudHiddenByUs = true;
            }

            Log.Info("[camera] 进入自由视角，英雄控制=" + _cfg.HeroControl);
            OrderPanelUi.OnFreeCameraChanged(true);
        }

        private void EnsureMainAgentController(Mission mission)
        {
            if (_mainAgentController != null || mission == null)
            {
                return;
            }

            _mainAgentController = mission.GetMissionBehavior<MissionMainAgentController>();
        }

        // 记录原控制器再改，退出时按原值还原，避免把本来就由 AI 控制的英雄改成玩家控制
        private void ApplyHeroControl(Mission mission)
        {
            Agent hero = mission.MainAgent;
            if (hero == null)
            {
                return;
            }

            if (hero.Controller == AgentControllerType.AI)
            {
                return;
            }

            _heroAgent = hero;
            _heroControllerBefore = hero.Controller;
            hero.Controller = AgentControllerType.AI;
            _heroControllerChanged = true;
        }

        // 只要 AI 模式要抢控制器；none 模式不动身份，避免编队与联机侧观察到控制器变化
        private void KeepHeroControl()
        {
            Agent hero = Mission != null ? Mission.MainAgent : null;
            if (hero == null || !hero.IsActive())
            {
                RestoreHeroController();
                return;
            }

            // 主英雄换人（阵亡后接管另一支部队）时，旧英雄交还控制权、新英雄按同样规则接管
            if (!ReferenceEquals(hero, _heroAgent))
            {
                RestoreHeroController();
                ApplyHeroControl(Mission);
                return;
            }

            if (!_heroControllerChanged)
            {
                return;
            }

            if (hero.Controller != AgentControllerType.AI)
            {
                hero.Controller = AgentControllerType.AI;
                Log.Once(ref _warnedControllerReverted, "warn", "[camera] 英雄控制器被外部改回，已重新置为 AI");
            }
        }

        private void RestoreHeroController()
        {
            if (!_heroControllerChanged)
            {
                return;
            }

            Agent hero = _heroAgent;
            _heroControllerChanged = false;
            _heroAgent = null;

            // 只在英雄仍是本机主控时还原：写回 Player 会把 Mission.MainAgent 抢回旧英雄
            Mission mission = Mission;
            if (hero == null || !hero.IsActive() || mission == null || !ReferenceEquals(mission.MainAgent, hero))
            {
                return;
            }

            if (hero.Controller != _heroControllerBefore)
            {
                hero.Controller = _heroControllerBefore;
            }
        }

        // 原版 ControlTick 被 IsDisabled 关掉后 MovementInputVector 会停在上一次的输入上，不归零英雄会一直跑
        private void FreezeHero()
        {
            Agent hero = Mission != null ? Mission.MainAgent : null;
            if (hero != null && hero.IsActive())
            {
                hero.MovementInputVector = Vec2.Zero;
            }
        }

        private void LeaveFreeCamera()
        {
            RestoreHeroController();
            CameraTakeoverGuard.SetActive(false);

            if (_mainAgentController != null)
            {
                _mainAgentController.IsDisabled = false;
                if (_controllerDisabledByUs)
                {
                    _mainAgentController.Enable();
                    _controllerDisabledByUs = false;
                }

                _mainAgentController = null;
            }

            CameraCrosshair.SetHidden(false);

            if (_hudHiddenByUs)
            {
                CameraHud.SetHidden(false);
                _hudHiddenByUs = false;
            }

            _rig.Deactivate(MissionScreen, Mission);
            OrderPanelUi.OnFreeCameraChanged(false);
            Log.Info("[camera] 退出自由视角");
        }

        private void ToggleFollowAgent()
        {
            if (_rig.Follow.Kind == CameraFollowKind.Agent)
            {
                _rig.Follow.Clear();
                Log.Info("[camera] 取消跟随英雄");
                return;
            }

            Agent hero = Mission != null ? Mission.MainAgent : null;
            if (hero == null)
            {
                Log.Once(ref _warnedNoAgent, "warn", "[camera] 本场没有本地英雄，无法跟随");
                return;
            }

            _rig.Follow.Bind(hero);
            Log.Info("[camera] 跟随英雄");
        }

        private void ToggleFollowFormation()
        {
            if (_rig.Follow.Kind == CameraFollowKind.Formation)
            {
                _rig.Follow.Clear();
                Log.Info("[camera] 取消跟随编队");
                return;
            }

            Formation formation = PickFormation();
            if (formation == null)
            {
                Log.Once(ref _warnedNoFormation, "warn", "[camera] 本场没有可跟随的编队");
                return;
            }

            _rig.Follow.Bind(formation);
            Log.Info("[camera] 跟随编队 " + formation.FormationIndex);
        }

        // 优先跟本地英雄所在编队，否则跟玩家队伍里离相机最近的编队
        private Formation PickFormation()
        {
            Mission mission = Mission;
            if (mission == null)
            {
                return null;
            }

            Agent hero = mission.MainAgent;
            if (hero != null && hero.Formation != null && hero.Formation.CountOfUnits > 0)
            {
                return hero.Formation;
            }

            Team team = mission.PlayerTeam;
            MissionScreen screen = MissionScreen;
            if (team == null || screen == null || screen.CombatCamera == null)
            {
                return null;
            }

            Vec3 cameraPosition = screen.CombatCamera.Frame.origin;
            Formation best = null;
            float bestDistance = float.MaxValue;
            foreach (Formation formation in team.FormationsIncludingEmpty)
            {
                if (formation == null || formation.CountOfUnits <= 0)
                {
                    continue;
                }

                Vec2 center = formation.SmoothedAverageUnitPosition;
                float dx = center.x - cameraPosition.x;
                float dy = center.y - cameraPosition.y;
                float distance = dx * dx + dy * dy;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = formation;
                }
            }

            return best;
        }

        private static bool IsSceneFocused(MissionScreen screen)
        {
            return screen != null && screen.SceneLayer != null && screen.SceneLayer == ScreenManager.FocusedLayer;
        }

        private static bool IsBlockedMissionMode(Mission mission)
        {
            MissionMode mode = mission.Mode;
            return mode == MissionMode.Conversation || mode == MissionMode.Barter || mode == MissionMode.CutScene;
        }

        private static bool IsMissionEnding(Mission mission)
        {
            Mission.State state = mission.CurrentState;
            return state == Mission.State.Over || state == Mission.State.EndingNextFrame;
        }

        private void Restore()
        {
            if (_ready && _rig != null && _rig.Active)
            {
                LeaveFreeCamera();
            }

            RestoreHeroController();
            if (_mainAgentController != null)
            {
                _mainAgentController.IsDisabled = false;
                if (_controllerDisabledByUs)
                {
                    _mainAgentController.Enable();
                    _controllerDisabledByUs = false;
                }

                _mainAgentController = null;
            }

            CameraCrosshair.SetHidden(false);
            CameraTakeoverGuard.SetActive(false);
            _hudHiddenByUs = false;
            _ready = false;
            _rig = null;
            CameraHud.Reset();
        }
    }
}
