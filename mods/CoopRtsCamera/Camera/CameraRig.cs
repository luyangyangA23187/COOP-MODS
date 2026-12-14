using System;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Screens;

namespace CoopRtsCamera
{
    /// <summary>自由视角相机：自己算帧，再经 CombatCamera 与 Mission.SetCameraFrame 提交给引擎。</summary>
    internal sealed class CameraRig
    {
        // 与 MissionScreen 的默认视场角一致，退出时按它还原
        private const float DefaultViewAngle = 65f;
        private const float NearPlane = 0.1f;

        // 原版自由相机校准过的俯仰上下限，约 -78° ~ +64°
        private const float MinElevation = -1.36591f;
        private const float MaxElevation = 1.121997f;

        // 原版：地面 3 m/s，高度系数 (1+(离地-0.5)/2) 水平封顶 30、升降封顶 20
        private const float BaseMoveSpeed = 3f;
        private const float RotatePerPixel = 5.4E-05f;
        private const float ZoomPerScroll = 0.02f;
        private const float ScrollHeightDivisor = 2000f;

        // 进入自由视角时沿视线抬高 _cfg.RaisedHeight 米；原版把视线压到至少向下 0.75
        private const float MinDownwardDirection = -0.75f;

        // RTS 模式下光标可见，GetMouseMove* 基本恒为 0，转向只能靠这三种输入
        private const float DragRadiansPerScreen = 3f;       // 右键拖过整屏宽约 172°
        private const float EdgeBand = 0.02f;                // 光标进入最外侧 2% 才开始边缘转向
        private const float EdgeRadiansPerSecond = 1.5f;
        private const float GamepadRadiansPerSecond = 2.6f;  // 摇杆推满约 150°/s
        private const float EdgeSideMargin = 0.25f;          // 上下边缘只认中间这条竖带，避开角落的面板

        private readonly CameraConfig _cfg;
        private readonly CameraFollow _follow;

        private bool _active;
        private Vec3 _position;
        private float _bearing;
        private float _elevation;
        private float _viewAngle = DefaultViewAngle;

        private Vec2 _lastCursor;
        private bool _hasLastCursor;
        private float _moveSpeedMultiplier = 1f;

        internal CameraRig(CameraConfig cfg, CameraFollow follow)
        {
            _cfg = cfg;
            _follow = follow;
        }

        internal bool Active
        {
            get { return _active; }
        }

        internal CameraFollow Follow
        {
            get { return _follow; }
        }

        // 从当前第三人称机位接管，朝向用屏幕的 bearing 保证不跳变；拿不到机位时返回 false
        internal bool Activate(MissionScreen screen, Mission mission)
        {
            if (screen == null || mission == null || screen.CombatCamera == null)
            {
                return false;
            }

            _position = screen.CombatCamera.Frame.origin;
            _bearing = screen.CameraBearing;
            _elevation = MBMath.ClampFloat(screen.CameraElevation, MinElevation, MaxElevation);
            _viewAngle = DefaultViewAngle;
            _follow.Clear();
            _moveSpeedMultiplier = 1f;
            RaiseOnEnter(screen, mission);
            _active = true;
            return true;
        }

        // 原版进自由视角时沿视线抬高 RaisedHeight 米（视线太平时压到向下 0.75），切换后视野立刻变宽
        private void RaiseOnEnter(MissionScreen screen, Mission mission)
        {
            if (_cfg.RaisedHeight <= 0f || screen == null || screen.CombatCamera == null || mission == null || mission.Mode == MissionMode.Deployment)
            {
                return;
            }

            Vec2 flat = screen.CombatCamera.Direction.AsVec2;
            Vec3 direction;
            if (screen.CombatCamera.Direction.z < MinDownwardDirection)
            {
                direction = screen.CombatCamera.Direction;
            }
            else
            {
                // 视线接近水平时按固定俯角重算，避免 direction / direction.z 爆掉
                float length = flat.Length;
                float scale = length > 1E-04f ? (float)Math.Sqrt(1f - MinDownwardDirection * MinDownwardDirection) / length : 0f;
                direction = new Vec3(flat.x * scale, flat.y * scale, MinDownwardDirection);
            }

            if (Math.Abs(direction.z) < 1E-03f)
            {
                return;
            }

            _position += direction / direction.z * _cfg.RaisedHeight;
        }

        internal void Deactivate(MissionScreen screen, Mission mission)
        {
            _follow.Clear();
            _active = false;

            if (screen == null || screen.CombatCamera == null)
            {
                return;
            }

            // 视场角不还原的话，退出自由视角后第三人称会一直保持缩放的视角
            Camera camera = screen.CombatCamera;
            camera.SetFovVertical(DefaultViewAngle * ((float)Math.PI / 180f), TaleWorlds.Engine.Screen.AspectRatio, NearPlane, camera.Far);
            screen.CameraBearing = _bearing;
        }

        internal void Update(float dt, MissionScreen screen, Mission mission, IInputContext input)
        {
            if (!_active || screen == null || mission == null || input == null)
            {
                return;
            }

            // 卡帧时 dt 会突然变大，钳住避免相机瞬移穿过地形
            float step = dt <= 0f ? 0.016f : (dt > 0.1f ? 0.1f : dt);

            ApplyLook(step, screen, input);

            float forward = Axis(input, InputKey.W) - Axis(input, InputKey.S);
            float side = Axis(input, InputKey.D) - Axis(input, InputKey.A);
            float vertical = Axis(input, InputKey.E) - Axis(input, InputKey.Q);
            float scroll = input.GetDeltaMouseScroll();
            bool zooming = input.IsKeyDown(InputKey.LeftControl);
            bool moving = forward != 0f || side != 0f || vertical != 0f;

            // 原版：跟随时一旦有移动输入就先脱离跟随，之后再正常飞
            if (_follow.Kind != CameraFollowKind.None && (moving || scroll != 0f))
            {
                _follow.Clear();
            }

            ApplySpeedHotKeys(input);

            // 高度越高移动越快，否则高视角要按很久才能横穿战场；升降比水平收得更紧
            float altitude = _position.z - GroundHeight(mission, _position);
            float heightRatio = 1f + (altitude - 0.5f) / 2f;
            float boost = _cfg.MoveSpeed * _moveSpeedMultiplier * (input.IsShiftDown() ? 3f : 1f);
            float horizontalSpeed = BaseMoveSpeed * boost * MBMath.ClampFloat(heightRatio, 1f, 30f);
            float verticalSpeed = BaseMoveSpeed * boost * MBMath.ClampFloat(heightRatio, 1f, 20f);

            Vec3 target;
            if (_follow.TryGetPosition(out target))
            {
                // 跟随时不接受平移输入：相机绕着目标转，距离由配置固定
                _position = target + BuildRotation(_bearing, _elevation).u * _cfg.FollowDistance;
            }
            else
            {
                if (side != 0f || forward != 0f)
                {
                    Mat3 rotation = BuildRotation(_bearing, _elevation);
                    // 水平位移用 XY 投影后的单位向量，合成后再归一化，斜向不加速、俯仰也不改变水平速度
                    Vec3 delta = FlattenNormalized(rotation.s) * side + FlattenNormalized(rotation.u * -1f) * forward;
                    delta = FlattenNormalized(delta);
                    _position += delta * (horizontalSpeed * step);
                }

                if (vertical != 0f)
                {
                    _position += Vec3.Up * (vertical * verticalSpeed * step);
                }
            }

            if (scroll != 0f)
            {
                if (zooming)
                {
                    _viewAngle = MBMath.ClampFloat(_viewAngle - scroll * ZoomPerScroll * _cfg.ZoomSensitivity, _cfg.MinViewAngle, _cfg.MaxViewAngle);
                }
                else
                {
                    // 原版滚轮压/抬相机高度，位移随升降系数放大
                    _position.z -= scroll / ScrollHeightDivisor * verticalSpeed;
                }
            }

            ClampToMission(mission);
        }

        // 原版的动作快捷键（RTSCameraGameKeyCategory.cs:218-241）：右 Ctrl + 上/下/中键改移动速度
        private void ApplySpeedHotKeys(IInputContext input)
        {
            if (!input.IsKeyDown(InputKey.RightControl))
            {
                return;
            }

            if (input.IsKeyPressed(InputKey.Up))
            {
                _moveSpeedMultiplier *= 1.25f;
            }

            if (input.IsKeyPressed(InputKey.Down))
            {
                _moveSpeedMultiplier *= 0.8f;
            }

            if (input.IsKeyPressed(InputKey.MiddleMouseButton))
            {
                _moveSpeedMultiplier = 1f;
            }

            _moveSpeedMultiplier = MBMath.ClampFloat(_moveSpeedMultiplier, 0.1f, 8f);
        }

        private static Vec3 FlattenNormalized(Vec3 value)
        {
            float length = (float)Math.Sqrt(value.x * value.x + value.y * value.y);
            if (length <= 1E-04f)
            {
                return Vec3.Zero;
            }

            return new Vec3(value.x / length, value.y / length, 0f);
        }

        // 光标不可见时用原始鼠标增量，可见时（RTS 模式）用右键拖拽位置差、空闲时用屏幕边缘；
        // 摇杆在任何鼠标分支之前判，否则光标隐藏时手柄会被原始增量分支吃掉
        private void ApplyLook(float dt, MissionScreen screen, IInputContext input)
        {
            bool mouseActive = input.GetIsMouseActive();

            if (!screen.MouseVisible)
            {
                _hasLastCursor = false;
                if (mouseActive)
                {
                    ApplyRawMouseMove(screen, input);
                }
                else
                {
                    ApplyGamepadAxis(dt, input);
                }
                return;
            }

            if (input.IsKeyDown(InputKey.RightMouseButton))
            {
                Vec2 cursor = input.GetMousePositionRanged();
                if (_hasLastCursor)
                {
                    float sensitivity = _cfg.RotateSensitivity * DragRadiansPerScreen;
                    float dx = (cursor.x - _lastCursor.x) * sensitivity;
                    float dy = (cursor.y - _lastCursor.y) * sensitivity;
                    if (dx != 0f || dy != 0f)
                    {
                        ApplyLookDelta(dx, dy);
                    }
                }
                _lastCursor = cursor;
                _hasLastCursor = true;
                return;
            }

            _hasLastCursor = false;

            if (!mouseActive)
            {
                ApplyGamepadAxis(dt, input);
                return;
            }

            ApplyEdgeLook(dt, input);
        }

        private void ApplyRawMouseMove(MissionScreen screen, IInputContext input)
        {
            float mx = input.GetMouseMoveX();
            float my = input.GetMouseMoveY();
            if (mx == 0f && my == 0f)
            {
                return;
            }

            // 转速随当前自由视角视场角与游戏内鼠标灵敏度缩放，避免缩放后手感突变
            float scale = RotatePerPixel * _cfg.RotateSensitivity * ViewScale() * MouseSensitivity(input);
            ApplyLookDelta(mx * scale, my * scale);
        }

        private void ApplyGamepadAxis(float dt, IInputContext input)
        {
            float axisX = MBMath.ClampFloat(input.GetGameKeyAxis("CameraAxisX"), -1f, 1f);
            float axisY = MBMath.ClampFloat(input.GetGameKeyAxis("CameraAxisY"), -1f, 1f);
            if (axisX == 0f && axisY == 0f)
            {
                return;
            }

            float amount = GamepadRadiansPerSecond * _cfg.RotateSensitivity * dt;
            ApplyLookDelta(axisX * amount, axisY * amount);
        }

        // 光标贴边持续转视角；上下只认中间竖带，避免贴到角落的 HUD 面板上误触发
        private void ApplyEdgeLook(float dt, IInputContext input)
        {
            Vec2 position = input.GetMousePositionRanged();
            float amount = EdgeRadiansPerSecond * _cfg.RotateSensitivity * dt;

            if (position.x <= EdgeBand)
            {
                ApplyLookDelta(-amount, 0f);
            }
            else if (position.x >= 1f - EdgeBand)
            {
                ApplyLookDelta(amount, 0f);
            }

            bool centerColumn = position.x > EdgeSideMargin && position.x < 1f - EdgeSideMargin;
            if (!centerColumn)
            {
                return;
            }

            // GetMousePositionRanged 的 y=0 是屏幕顶端、y=1 是底端；ApplyLookDelta 默认 dy<0 抬头、dy>0 低头
            if (position.y <= EdgeBand)
            {
                ApplyLookDelta(0f, -amount);
            }
            else if (position.y >= 1f - EdgeBand)
            {
                ApplyLookDelta(0f, amount);
            }
        }

        // 用自由视角自身的 _viewAngle 做转速基准（绕过原版 UpdateCamera 后 screen.CameraViewAngle 不会更新）
        private float ViewScale()
        {
            return _viewAngle > 1f ? _viewAngle : DefaultViewAngle;
        }

        // 个别配置下取到 0，按 1 处理，避免转向被整体关掉
        private static float MouseSensitivity(IInputContext input)
        {
            float sensitivity = input.GetMouseSensitivity();
            return sensitivity > 0f ? sensitivity : 1f;
        }

        private void ApplyLookDelta(float dx, float dy)
        {
            _bearing -= dx;
            _elevation += _cfg.InvertMouseY ? dy : -dy;
            _elevation = MBMath.ClampFloat(_elevation, MinElevation, MaxElevation);
        }

        internal void Commit(MissionScreen screen, Mission mission)
        {
            if (!_active || screen == null || mission == null)
            {
                return;
            }

            MatrixFrame frame = MatrixFrame.Identity;
            frame.rotation.RotateAboutSide((float)Math.PI / 2f);
            frame.rotation.RotateAboutForward(_bearing);
            frame.rotation.RotateAboutSide(_elevation);
            frame.origin = _position;

            Camera camera = screen.CombatCamera;
            if (camera != null)
            {
                camera.Frame = frame;
                camera.SetFovVertical(_viewAngle * ((float)Math.PI / 180f), TaleWorlds.Engine.Screen.AspectRatio, NearPlane, camera.Far);
            }

            SceneView sceneView = screen.SceneView;
            if (sceneView != null)
            {
                sceneView.SetCamera(camera);
            }

            mission.SetCameraFrame(ref frame, 1f);

            // 跳过原版 UpdateCamera 后没人更新听者位置，不补的话 3D 音效还留在英雄身上
            SoundManager.SetListenerFrame(frame);

            // 让小地图/罗盘等原版 UI 跟着自由视角转
            screen.CameraBearing = _bearing;
        }

        private static Mat3 BuildRotation(float bearing, float elevation)
        {
            Mat3 rotation = Mat3.Identity;
            rotation.RotateAboutSide((float)Math.PI / 2f);
            rotation.RotateAboutForward(bearing);
            rotation.RotateAboutSide(elevation);
            return rotation;
        }

        private static float Axis(IInputContext input, InputKey key)
        {
            return input.IsKeyDown(key) ? 1f : 0f;
        }

        // 必须从上方往下打，否则在地面以下的点会命中自身表面，高度钳制失效
        private static float GroundHeight(Mission mission, Vec3 position)
        {
            Scene scene = mission.Scene;
            if (scene == null)
            {
                return -1000f;
            }

            float height = scene.GetGroundHeightAtPosition(position + Vec3.Up * 100f, BodyFlags.CommonCollisionExcludeFlags);
            return height < 9999f ? height : -1000f;
        }

        private void ClampToMission(Mission mission)
        {
            if (!mission.IsPositionInsideBoundaries(_position.AsVec2))
            {
                _position.AsVec2 = mission.GetClosestBoundaryPosition(_position.AsVec2);
            }

            float ground = GroundHeight(mission, _position);
            if (ground > -999f)
            {
                _position.z = MBMath.ClampFloat(_position.z, ground + _cfg.MinHeightAboveGround, ground + _cfg.MaxHeightAboveGround);
            }
        }
    }
}
