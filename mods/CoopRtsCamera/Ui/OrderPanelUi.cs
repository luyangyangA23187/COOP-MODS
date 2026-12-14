using System;
using System.Reflection;
using System.Text;
using CoopBridge;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TaleWorlds.MountAndBlade.View.MissionViews.Order;
using TaleWorlds.MountAndBlade.ViewModelCollection.Order;
using TaleWorlds.ScreenSystem;

namespace CoopRtsCamera
{
    /// <summary>自由视角下保留原版编队命令面板：能打开、下令后不自动收起、Esc 仍可关闭、拖拽起点不随光标隐藏跳回中心。</summary>
    internal static class OrderPanelUi
    {
        private const string HarmonyId = "CoopRtsCamera.orderpanel";

        private static OrderPanelConfig _config = new OrderPanelConfig();
        private static bool _installed;
        private static bool _freeCamera;
        private static bool _closeRequested;
        private static bool _escapeAllowed;
        private static int _patchCount;
        private static Vec2? _dragAnchor;
        private static ScreenLayer _cursorLayer;
        private static object _cursorHandler;

        internal static void Install(OrderPanelConfig config)
        {
            if (config != null)
            {
                _config = config;
            }

            if (_installed)
            {
                return;
            }

            if (Env.IsServer)
            {
                Log.Info("[orderui] 服务端没有编队命令面板，跳过安装");
                return;
            }

            try
            {
                HarmonyHandle handle = HarmonyHost.Create(HarmonyId);
                if (handle == null)
                {
                    Log.Warn("[orderui] Harmony 尚未就绪，命令面板补丁将稍后重试");
                    return;
                }

                _installed = true;
                PatchOrderVm(handle);
                PatchPlacer(handle);
                PatchGauntletHandler(handle);
                Log.Info("[orderui] 安装完成，已挂 " + _patchCount + "/7 个补丁点");
            }
            catch (Exception e)
            {
                Log.Error("[orderui] 安装失败", e);
            }
        }

        internal static void OnFreeCameraChanged(bool active)
        {
            if (active && !_installed && _config.Enabled)
            {
                Install(_config);
            }

            _freeCamera = active;
            _dragAnchor = null;
            _closeRequested = false;
            if (!active)
            {
                RestoreCursorVisibility();
            }
        }

        internal static void OnMissionEnd()
        {
            _freeCamera = false;
            _dragAnchor = null;
            _closeRequested = false;
            RestoreCursorVisibility();
        }

        // 退出自由视角时若面板仍开着，原版不会主动 ResetInputRestrictions，需把我们打开的光标可见性还回去
        private static void RestoreCursorVisibility()
        {
            ScreenLayer layer = _cursorLayer;
            object handler = _cursorHandler;
            _cursorLayer = null;
            _cursorHandler = null;
            if (layer == null)
            {
                return;
            }

            try
            {
                bool isDeployment = Mission.Current != null && Mission.Current.Mode == TaleWorlds.Core.MissionMode.Deployment;
                object dataSource = handler == null ? null : CoopReflect.Field(handler, "_dataSource");
                object troopController = dataSource == null ? null : CoopReflect.Property(dataSource, "TroopController");
                object transferObj = troopController == null ? null : CoopReflect.Property(troopController, "IsTransferActive");
                bool isTransfer = transferObj is bool && (bool)transferObj;
                if (!isDeployment && !isTransfer)
                {
                    layer.InputRestrictions.SetMouseVisibility(false);
                }
            }
            catch
            {
                // 视图已释放时忽略
            }
        }

        private static bool FeatureOn
        {
            get { return _freeCamera && _config.Enabled; }
        }

        private static bool CanOpen
        {
            get { return FeatureOn && _config.OpenInFreeCamera; }
        }

        private static bool KeepOpen
        {
            get { return FeatureOn && _config.KeepPanelOpen; }
        }

        private static void PatchOrderVm(HarmonyHandle handle)
        {
            Type type = typeof(MissionOrderVM);
            TryPatch(handle, CoopReflect.Method(type, "CheckCanBeOpened", typeof(bool)), "CheckCanBeOpened",
                PatchMethod(typeof(OrderVmPatch), "Prefix_CheckCanBeOpened"), null);
            TryPatch(handle, CoopReflect.Method(type, "OnEscape"), "OnEscape",
                PatchMethod(typeof(OrderVmPatch), "Prefix_OnEscape"), null);
            // 原版换相机、下令、按 Esc 都会走这里收面板，收掉后立刻重开比堵住每个调用点稳
            TryPatch(handle, CoopReflect.Method(type, "TryCloseToggleOrder", typeof(bool)), "TryCloseToggleOrder",
                null, PatchMethod(typeof(OrderVmPatch), "Postfix_TryCloseToggleOrder"));
            // 唯一要放行的收起：玩家自己再按一次开关键（否则面板永远关不掉）
            TryPatch(handle, CoopReflect.Method(type, "ViewOrders"), "ViewOrders",
                PatchMethod(typeof(OrderVmPatch), "Prefix_ViewOrders"),
                PatchMethod(typeof(OrderVmPatch), "Postfix_ViewOrders"));
        }

        private static void PatchPlacer(HarmonyHandle handle)
        {
            TryPatch(handle, CoopReflect.Method(typeof(OrderTroopPlacer), "GetScreenPoint"), "OrderTroopPlacer.GetScreenPoint",
                PatchMethod(typeof(PlacerPatch), "Prefix_GetScreenPoint"), null);
            TryPatch(handle, CoopReflect.Method(typeof(OrderTroopPlacer), "UpdateFormationDrawing", typeof(bool)),
                "OrderTroopPlacer.UpdateFormationDrawing",
                PatchMethod(typeof(PlacerPatch), "Prefix_UpdateFormationDrawing"), null);
        }

        private static void PatchGauntletHandler(HarmonyHandle handle)
        {
            // GauntletUI 程序集没被引用，只能按类型名找；实例参数用 object，运行期再当 MissionView 用
            Type type = FindGauntletHandlerType();
            if (type == null)
            {
                Log.Warn("[orderui] 找不到 GauntletOrderUIHandler，自由视角下光标无法常显");
                return;
            }

            // 单人命令面板子类没有覆写这个 tick，挂基类即可覆盖
            MethodInfo original = CoopReflect.Method(type, "OnMissionScreenTick", typeof(float));
            TryPatch(handle, original, "GauntletOrderUIHandler.OnMissionScreenTick",
                null, PatchMethod(typeof(GauntletTickPatch), "Postfix_Tick"));
        }

        private static Type FindGauntletHandlerType()
        {
            Type type = CoopReflect.FindType("TaleWorlds.MountAndBlade.GauntletUI.GauntletOrderUIHandler");
            if (type != null)
            {
                return type;
            }

            // 命名空间随版本挪过位置，兜底按类名在已加载程序集里找
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type[] types;
                try
                {
                    types = assemblies[i].GetTypes();
                }
                catch (Exception)
                {
                    // 程序集加载不全时取类型会抛，跳过继续找
                    continue;
                }

                for (int j = 0; j < types.Length; j++)
                {
                    if (types[j].Name == "GauntletOrderUIHandler")
                    {
                        return types[j];
                    }
                }
            }

            return null;
        }

        private static void TryPatch(HarmonyHandle handle, MethodBase original, string label, MethodInfo prefix, MethodInfo postfix)
        {
            if (original == null)
            {
                Log.Warn("[orderui] 1.5.7 里找不到目标方法，跳过补丁：" + label);
                return;
            }

            try
            {
                if (!handle.Patch(original, prefix: prefix, postfix: postfix))
                {
                    Log.Warn("[orderui] 补丁未生效：" + label);
                }
                else
                {
                    _patchCount++;
                }
            }
            catch (Exception e)
            {
                Log.Error("[orderui] 补丁失败：" + label, e);
            }
        }

        private static MethodInfo PatchMethod(Type type, string name)
        {
            return type.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
        }

        private static class OrderVmPatch
        {
            // 自由视角下主英雄已交给 AI，原版"没在控制英雄就不许下令"的判定必然失败；部队判定保留
            private static bool Prefix_CheckCanBeOpened(MissionOrderVM __instance, object[] __args, ref bool __result)
            {
                if (!CanOpen || Agent.Main == null || Mission.Current == null || Mission.Current.IsMissionEnding)
                {
                    return true;
                }

                Team team = __instance.Team;
                if (team != null && team.HasBots && __instance.PlayerHasAnyTroopUnderThem
                    && (team.IsPlayerGeneral || team.IsPlayerSergeant))
                {
                    __result = true;
                    return false;
                }

                // 提示只在原版要求时弹：面板开着时 Update 每帧都会静默判定一次，否则会刷屏
                if (__args.Length > 0 && __args[0] is bool && (bool)__args[0])
                {
                    InformationManager.DisplayMessage(new InformationMessage(
                        new TextObject("{=DQvGNQ0g}There isn't any unit under command.").ToString()));
                }

                __result = false;
                return false;
            }

            // 面板开在自由视角时：有选中命令集就交给原版取消选中，没有选中就是玩家要退出面板
            private static bool Prefix_OnEscape(MissionOrderVM __instance)
            {
                _escapeAllowed = false;
                if (!KeepOpen || !__instance.IsToggleOrderShown)
                {
                    return true;
                }

                if (__instance.SelectedOrderSet == null)
                {
                    _escapeAllowed = true;
                }

                return true;
            }

            private static void Postfix_TryCloseToggleOrder(MissionOrderVM __instance, ref bool __result)
            {
                // Esc 与玩家自己按开关键都是"真想关"，不能被下面重开逻辑吞掉
                bool intentional = _closeRequested || _escapeAllowed;
                _escapeAllowed = false;
                if (!KeepOpen || !__result || intentional || __instance.IsToggleOrderShown)
                {
                    return;
                }

                if (Mission.Current == null || Mission.Current.IsMissionEnding)
                {
                    return;
                }

                __instance.OpenToggleOrder(false, false);
            }

            private static void Prefix_ViewOrders(MissionOrderVM __instance)
            {
                _closeRequested = __instance.IsToggleOrderShown;
            }

            private static void Postfix_ViewOrders()
            {
                _closeRequested = false;
            }
        }

        private static class PlacerPatch
        {
            // 1.5.7 在鼠标隐藏时拿屏幕中心当拖拽起点，自由视角下相机动一下线就跟着跳；
            // 改动期间用按下那一刻的鼠标位置当起点，抬起后交还原版
            private static bool Prefix_GetScreenPoint(OrderTroopPlacer __instance, ref Vec2 __result,
                Vec2 ____deltaMousePosition)
            {
                if (!FeatureOn || !_config.DragAnchor || _dragAnchor == null || __instance.MissionScreen == null
                    || __instance.MissionScreen.MouseVisible)
                {
                    return true;
                }

                __result = _dragAnchor.Value + ____deltaMousePosition;
                return false;
            }

            // 光标可见时把"按下时长"清零，否则这一次按下会被 0.3 秒内的短按判定当成点击
            private static void Prefix_UpdateFormationDrawing(OrderTroopPlacer __instance,
                ref float? ____formationDrawingStartingTime)
            {
                if (!FeatureOn || !_config.DragAnchor || __instance.MissionScreen == null
                    || !__instance.MissionScreen.MouseVisible)
                {
                    return;
                }

                ____formationDrawingStartingTime = 0f;
            }
        }

        private static class GauntletTickPatch
        {
            // 自由视角下光标默认隐藏，面板开着就点不到命令条；任一活跃层申请可见即可让 ScreenManager 显示它
            private static void Postfix_Tick(object __instance)
            {
                if (!FeatureOn)
                {
                    return;
                }

                MissionView view = __instance as MissionView;
                if (view == null || view.MissionScreen == null)
                {
                    return;
                }

                TrackDragging(view, __instance);
                if (view.MissionScreen.MouseVisible)
                {
                    return;
                }

                object dataSource = CoopReflect.Field(__instance, "_dataSource");
                object shown = dataSource == null ? null : CoopReflect.Property(dataSource, "IsToggleOrderShown");
                if (!(shown is bool) || !(bool)shown)
                {
                    return;
                }

                ScreenLayer layer = CoopReflect.Field(__instance, "_gauntletLayer") as ScreenLayer;
                if (layer != null)
                {
                    layer.InputRestrictions.SetMouseVisibility(true);
                    _cursorLayer = layer;
                    _cursorHandler = __instance;
                }
            }

            private static void TrackDragging(MissionView view, object handler)
            {
                if (!_config.DragAnchor)
                {
                    _dragAnchor = null;
                    return;
                }

                object placer = CoopReflect.Field(handler, "_orderTroopPlacer");
                object down = placer == null ? null : CoopReflect.Field(placer, "_isMouseDown");
                if (down is bool && (bool)down)
                {
                    // 只在光标可见时记录按下位置；光标本来就隐藏时 GetMousePositionRanged 是旧坐标，应交还原版取屏幕中心
                    if (_dragAnchor == null && view.MissionScreen.MouseVisible)
                    {
                        _dragAnchor = view.Input.GetMousePositionRanged();
                    }

                    return;
                }

                _dragAnchor = null;
            }
        }
    }

    /// <summary>orderui_* 键：自由视角下命令面板的四个开关，默认全开。</summary>
    internal sealed class OrderPanelConfig
    {
        public bool Enabled = true;
        public bool KeepPanelOpen = true;
        public bool OpenInFreeCamera = true;
        public bool DragAnchor = true;

        internal bool Apply(string key, string value)
        {
            switch (key)
            {
                case "orderui_enabled": return Config.TryBool(value, ref Enabled);
                case "orderui_keep_panel_open": return Config.TryBool(value, ref KeepPanelOpen);
                case "orderui_open_in_free_camera": return Config.TryBool(value, ref OpenInFreeCamera);
                case "orderui_drag_anchor": return Config.TryBool(value, ref DragAnchor);
                default: return false;
            }
        }

        // 四个键都是布尔，没有数值要夹；留空实现让 Config.Clamp 的接线不必特判
        internal void Clamp()
        {
        }

        internal string Describe()
        {
            return "enabled=" + (Enabled ? "true" : "false")
                + ", keepPanelOpen=" + (KeepPanelOpen ? "true" : "false")
                + ", openInFreeCamera=" + (OpenInFreeCamera ? "true" : "false")
                + ", dragAnchor=" + (DragAnchor ? "true" : "false");
        }

        internal static string DefaultText
        {
            get
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# 自由视角（RTS 相机）下的原版编队命令面板；关掉则完全按原版行为处理。");
                sb.AppendLine("orderui_enabled = true");
                sb.AppendLine("# 面板不因主英雄不在控制中而关闭，执行命令后也不自动收起（Esc 仍可关闭）。");
                sb.AppendLine("orderui_keep_panel_open = true");
                sb.AppendLine("# 允许在自由视角下打开面板；队伍里没有你手下的兵时仍然打不开，并与原版一样给提示。");
                sb.AppendLine("orderui_open_in_free_camera = true");
                sb.AppendLine("# 拖拽下令的起点取按下时的鼠标位置；关掉则按 1.5.7 原版，鼠标隐藏时以屏幕中心为起点。");
                sb.AppendLine("orderui_drag_anchor = true");
                return sb.ToString();
            }
        }
    }
}
