using System.Text;

namespace CoopRtsCamera
{
    /// <summary>指挥特性的配置键（command_*）。键表归本文件所有，新增键不必改模组的 Config.cs。</summary>
    internal sealed class CommandConfig
    {
        /// <summary>默认关：本机指令能否真正改变部队行为尚未实测，确认后再开。</summary>
        public bool Enabled = false;

        public bool FormationLock = true;
        public bool QueueEnabled = true;
        public bool VolleyEnabled = true;
        public bool DefensiveEnabled = true;
        public bool FocusFireEnabled = true;
        public bool SelectFormationEnabled = true;

        /// <summary>世界空间拖拽距离，低于它算点击而不是划阵线。</summary>
        public float DragThreshold = 2f;
        public float QueueArriveRadius = 3f;
        public float QueueTimeout = 30f;
        public int QueueMax = 8;
        public float VolleyHoldSeconds = 4f;
        public float VolleyFireSeconds = 3f;

        /// <summary>InputKey 名，与修饰键组合使用；可写成 "LeftAlt+V" 这样的多键组合。</summary>
        public string KeyModifier = "LeftAlt";
        public string KeyQueue = "LeftShift";
        public string KeyWidth = "LeftControl";
        public string KeyCharge = "C";
        public string KeyDefend = "B";
        public string KeyFaceEnemy = "G";
        public string KeyFollow = "H";
        public string KeyVolley = "V";
        public string KeySelectAll = "A";
        public string KeyClear = "D";

        public bool Apply(string key, string value)
        {
            switch (key)
            {
                case "command_enabled": return Config.TryBool(value, ref Enabled);
                case "command_formation_lock": return Config.TryBool(value, ref FormationLock);
                case "command_queue": return Config.TryBool(value, ref QueueEnabled);
                case "command_volley": return Config.TryBool(value, ref VolleyEnabled);
                case "command_defensive": return Config.TryBool(value, ref DefensiveEnabled);
                case "command_focus_fire": return Config.TryBool(value, ref FocusFireEnabled);
                case "command_select_formation": return Config.TryBool(value, ref SelectFormationEnabled);
                case "command_drag_threshold": return Config.TryFloat(value, ref DragThreshold);
                case "command_queue_arrive_radius": return Config.TryFloat(value, ref QueueArriveRadius);
                case "command_queue_timeout": return Config.TryFloat(value, ref QueueTimeout);
                case "command_queue_max": return Config.TryInt(value, ref QueueMax);
                case "command_volley_hold_seconds": return Config.TryFloat(value, ref VolleyHoldSeconds);
                case "command_volley_fire_seconds": return Config.TryFloat(value, ref VolleyFireSeconds);
                case "command_key_modifier": KeyModifier = value; return true;
                case "command_key_queue": KeyQueue = value; return true;
                case "command_key_width": KeyWidth = value; return true;
                case "command_key_charge": KeyCharge = value; return true;
                case "command_key_defend": KeyDefend = value; return true;
                case "command_key_face_enemy": KeyFaceEnemy = value; return true;
                case "command_key_follow": KeyFollow = value; return true;
                case "command_key_volley": KeyVolley = value; return true;
                case "command_key_select_all": KeySelectAll = value; return true;
                case "command_key_clear": KeyClear = value; return true;
                default: return false;
            }
        }

        public void Clamp()
        {
            DragThreshold = Config.ClampFloat(DragThreshold, 0.5f, 10f);
            QueueArriveRadius = Config.ClampFloat(QueueArriveRadius, 0.5f, 20f);
            QueueTimeout = Config.ClampFloat(QueueTimeout, 3f, 300f);
            QueueMax = Config.ClampInt(QueueMax, 1, 32);
            VolleyHoldSeconds = Config.ClampFloat(VolleyHoldSeconds, 0.5f, 30f);
            VolleyFireSeconds = Config.ClampFloat(VolleyFireSeconds, 0.5f, 30f);
        }

        public string Describe()
        {
            return "enabled=" + (Enabled ? "true" : "false")
                + ", lock=" + (FormationLock ? "true" : "false")
                + ", queue=" + (QueueEnabled ? "true" : "false")
                + ", queueMax=" + QueueMax;
        }

        public static string DefaultText
        {
            get
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# 指挥特性开关（客户端）。默认关：要先确认客户端下令真的能驱动部队。");
                sb.AppendLine("command_enabled = false");
                sb.AppendLine("# 短拖拽/点击时按各编队当前命令点平移，保持相对位置；长拖拽始终走原版线列布局。");
                sb.AppendLine("command_formation_lock = true");
                sb.AppendLine("command_queue = true");
                sb.AppendLine("command_volley = true");
                sb.AppendLine("command_defensive = true");
                sb.AppendLine("command_focus_fire = true");
                sb.AppendLine("command_select_formation = true");
                sb.AppendLine("command_drag_threshold = 2");
                sb.AppendLine("command_queue_arrive_radius = 3");
                sb.AppendLine("command_queue_timeout = 30");
                sb.AppendLine("command_queue_max = 8");
                sb.AppendLine("command_volley_hold_seconds = 4");
                sb.AppendLine("command_volley_fire_seconds = 3");
                sb.AppendLine("# 修饰键按住时才进入指挥模式（原版左键下令被临时压住）。");
                sb.AppendLine("command_key_modifier = LeftAlt");
                sb.AppendLine("command_key_queue = LeftShift");
                sb.AppendLine("command_key_width = LeftControl");
                sb.AppendLine("command_key_charge = C");
                sb.AppendLine("command_key_defend = B");
                sb.AppendLine("command_key_face_enemy = G");
                sb.AppendLine("command_key_follow = H");
                sb.AppendLine("command_key_volley = V");
                sb.AppendLine("command_key_select_all = A");
                sb.AppendLine("command_key_clear = D");
                return sb.ToString();
            }
        }
    }
}
