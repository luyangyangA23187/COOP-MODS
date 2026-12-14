using System.Globalization;
using System.Text;
using CoopBridge;

namespace CoopRtsCamera
{
    /// <summary>自由视角下英雄由谁控制。None 最安全：英雄站住不动，玩家 UI（准心、攻击方位）随之消失。</summary>
    internal enum HeroControlMode
    {
        None,
        Ai,
        Player
    }

    /// <summary>相机特性的配置键（camera_*）。键表归本文件所有，新增键不必改模组的 Config.cs。</summary>
    internal sealed class CameraConfig
    {
        public bool Enabled = true;

        // 热键名按 InputKey 的枚举名解析（不分大小写），解析失败退回默认键并记一条日志
        public string ToggleKey = "F10";
        public string HudKey = "F11";
        public string FollowAgentKey = "F9";
        public string FollowFormationKey = "F8";

        // 原 mod 一进自由视角就藏整个 UI（MBDebug.DisableAllUI），但它自己重做了命令面板；
        // 我们没搬那套面板，藏了就没有编队控制界面，所以默认保留，F11 手动藏
        public bool HideHudOnEnter = false;

        // 部署结束（开战）时自动退出：原 mod 默认把控制权交还英雄，否则英雄在整个战斗里站桩
        public bool ExitOnBattleStart = true;

        // 交给 AI 只改本机的 Agent.Controller；Coop 仍把英雄当玩家单位，联机时两端状态会短暂不一致
        public bool GiveHeroToAi = false;

        // none：站住不动、准心隐藏（默认，不改 Controller）/ ai：本机 AI 接管 Controller / player：只换相机
        public HeroControlMode HeroControl = HeroControlMode.None;
        private bool _heroControlExplicit;

        public bool InvertMouseY = false;

        public float MoveSpeed = 1f;
        public float RotateSensitivity = 1f;
        public float ZoomSensitivity = 1f;

        public float MinHeightAboveGround = 0.5f;
        public float MaxHeightAboveGround = 80f;
        public float FollowDistance = 14f;
        // 进入自由视角时沿视线抬高的高度（原版 10 米，0 = 不抬升）
        public float RaisedHeight = 10f;
        public float MinViewAngle = 15f;
        public float MaxViewAngle = 80f;

        public bool Apply(string key, string value)
        {
            switch (key)
            {
                case "camera_enabled": return Config.TryBool(value, ref Enabled);
                case "camera_toggle_key": ToggleKey = value; return true;
                case "camera_hud_key": HudKey = value; return true;
                case "camera_follow_agent_key": FollowAgentKey = value; return true;
                case "camera_follow_formation_key": FollowFormationKey = value; return true;
                case "camera_hide_hud_on_enter": return Config.TryBool(value, ref HideHudOnEnter);
                case "camera_exit_on_battle_start": return Config.TryBool(value, ref ExitOnBattleStart);
                case "camera_give_hero_to_ai": return Config.TryBool(value, ref GiveHeroToAi);
                case "camera_hero_control": return TryParseHeroControl(value);
                case "camera_invert_mouse_y": return Config.TryBool(value, ref InvertMouseY);
                case "camera_move_speed": return Config.TryFloat(value, ref MoveSpeed);
                case "camera_rotate_sensitivity": return Config.TryFloat(value, ref RotateSensitivity);
                case "camera_zoom_sensitivity": return Config.TryFloat(value, ref ZoomSensitivity);
                case "camera_min_height": return Config.TryFloat(value, ref MinHeightAboveGround);
                case "camera_max_height": return Config.TryFloat(value, ref MaxHeightAboveGround);
                case "camera_follow_distance": return Config.TryFloat(value, ref FollowDistance);
                case "camera_raised_height": return Config.TryFloat(value, ref RaisedHeight);
                case "camera_min_view_angle": return Config.TryFloat(value, ref MinViewAngle);
                case "camera_max_view_angle": return Config.TryFloat(value, ref MaxViewAngle);
                default: return false;
            }
        }

        public void Clamp()
        {
            // 老配置只有 camera_give_hero_to_ai，按它推导；显式写了 camera_hero_control（含 none）时以新键为准
            if (GiveHeroToAi && !_heroControlExplicit)
            {
                HeroControl = HeroControlMode.Ai;
            }
            else if (GiveHeroToAi && HeroControl != HeroControlMode.Ai)
            {
                Log.Warn("[camera] camera_hero_control=" + HeroControl + " 优先，忽略 camera_give_hero_to_ai");
            }

            MoveSpeed = Config.ClampFloat(MoveSpeed, 0.1f, 8f);
            RotateSensitivity = Config.ClampFloat(RotateSensitivity, 0.1f, 5f);
            ZoomSensitivity = Config.ClampFloat(ZoomSensitivity, 0.1f, 5f);

            MinHeightAboveGround = Config.ClampFloat(MinHeightAboveGround, 0.1f, 20f);
            MaxHeightAboveGround = Config.ClampFloat(MaxHeightAboveGround, 5f, 300f);
            if (MaxHeightAboveGround < MinHeightAboveGround + 1f)
            {
                MaxHeightAboveGround = MinHeightAboveGround + 1f;
            }

            FollowDistance = Config.ClampFloat(FollowDistance, 3f, 80f);
            RaisedHeight = Config.ClampFloat(RaisedHeight, 0f, 40f);

            MinViewAngle = Config.ClampFloat(MinViewAngle, 10f, 65f);
            MaxViewAngle = Config.ClampFloat(MaxViewAngle, 65f, 90f);
            if (MaxViewAngle < MinViewAngle + 5f)
            {
                MaxViewAngle = MinViewAngle + 5f;
            }
        }

        public string Describe()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("enabled=").Append(Enabled ? "true" : "false");
            sb.Append(", toggle=").Append(ToggleKey);
            sb.Append(", hud=").Append(HudKey).Append("(onEnter=").Append(HideHudOnEnter ? "hide" : "keep").Append(')');
            sb.Append(", exitOnBattleStart=").Append(ExitOnBattleStart ? "true" : "false");
            sb.Append(", followAgent=").Append(FollowAgentKey);
            sb.Append(", followFormation=").Append(FollowFormationKey);
            sb.Append(", heroToAi=").Append(GiveHeroToAi ? "true" : "false");
            sb.Append(", heroControl=").Append(HeroControl);
            sb.Append(", invertY=").Append(InvertMouseY ? "true" : "false");
            sb.Append(", speed=").Append(F(MoveSpeed));
            sb.Append(", rotate=").Append(F(RotateSensitivity));
            sb.Append(", zoom=").Append(F(ZoomSensitivity));
            sb.Append(", height=").Append(F(MinHeightAboveGround)).Append("..").Append(F(MaxHeightAboveGround));
            sb.Append(", followDistance=").Append(F(FollowDistance));
            sb.Append(", raisedHeight=").Append(F(RaisedHeight));
            sb.Append(", viewAngle=").Append(F(MinViewAngle)).Append("..").Append(F(MaxViewAngle));
            return sb.ToString();
        }

        public static string DefaultText
        {
            get
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# 相机特性开关（客户端）");
                sb.AppendLine("camera_enabled = true");
                sb.AppendLine();
                sb.AppendLine("# 热键名用 InputKey 的枚举名，例如 F10、F11、G、MouseScrollUp");
                sb.AppendLine("camera_toggle_key = F10");
                sb.AppendLine("camera_hud_key = F11");
                sb.AppendLine("# 自由视角下：跟随本地英雄 / 跟随编队（再按一次取消）");
                sb.AppendLine("camera_follow_agent_key = F9");
                sb.AppendLine("camera_follow_formation_key = F8");
                sb.AppendLine();
                sb.AppendLine("# 进入自由视角时是否顺手隐藏 HUD（整个界面都藏，含编队控制面板；F11 切回来）");
                sb.AppendLine("camera_hide_hud_on_enter = false");
                sb.AppendLine("# 部署结束开战时自动退出自由视角（关掉就是全程可自由视角，英雄会一直站桩）");
                sb.AppendLine("camera_exit_on_battle_start = true");
                sb.AppendLine("# 进入时把本地英雄交给 AI（退出时收回）；联机时两只手操作同一个英雄，默认关");
                sb.AppendLine("camera_give_hero_to_ai = false");
                sb.AppendLine("# 自由视角下英雄由谁控制：none 站住不动、准心隐藏（默认，不改控制器）/ ai 本机 AI 接管 Controller / player 只换相机");
                sb.AppendLine("# 与旧键 camera_give_hero_to_ai 同时出现时，这个键优先");
                sb.AppendLine("camera_hero_control = none");
                sb.AppendLine("camera_invert_mouse_y = false");
                sb.AppendLine();
                sb.AppendLine("# 移动速度倍率 0.1 ~ 8");
                sb.AppendLine("camera_move_speed = 1");
                sb.AppendLine("# 旋转/滚轮灵敏度倍率 0.1 ~ 5");
                sb.AppendLine("camera_rotate_sensitivity = 1");
                sb.AppendLine("camera_zoom_sensitivity = 1");
                sb.AppendLine();
                sb.AppendLine("# 相机离地高度范围（米）");
                sb.AppendLine("camera_min_height = 0.5");
                sb.AppendLine("camera_max_height = 80");
                sb.AppendLine("# 跟随目标时相机与目标的距离（米）");
                sb.AppendLine("camera_follow_distance = 14");
                sb.AppendLine("# 进入自由视角时沿视线抬高的高度（米，0 = 不抬升）");
                sb.AppendLine("camera_raised_height = 10");
                sb.AppendLine("# 滚轮默认压/抬相机高度；按住左 Ctrl 才用滚轮缩放（视场角范围，度）");
                sb.AppendLine("camera_min_view_angle = 15");
                sb.AppendLine("camera_max_view_angle = 80");
                return sb.ToString();
            }
        }

        private bool TryParseHeroControl(string value)
        {
            string text = (value ?? string.Empty).Trim().ToLowerInvariant();
            if (text == "none")
            {
                HeroControl = HeroControlMode.None;
                _heroControlExplicit = true;
                return true;
            }
            if (text == "ai")
            {
                HeroControl = HeroControlMode.Ai;
                _heroControlExplicit = true;
                return true;
            }
            if (text == "player")
            {
                HeroControl = HeroControlMode.Player;
                _heroControlExplicit = true;
                return true;
            }

            Log.Warn("[camera] 配置 camera_hero_control=" + value + " 只能是 none / ai / player，保持 " + HeroControl);
            return false;
        }

        private static string F(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
