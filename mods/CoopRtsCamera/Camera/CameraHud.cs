using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.ScreenSystem;

namespace CoopRtsCamera
{
    /// <summary>隐藏 HUD 靠本机的 MBDebug.DisableAllUI；它是进程级静态状态，离开战斗必须复位。</summary>
    internal static class CameraHud
    {
        private static bool _hidden;
        private static bool _temporarilyOpen;

        internal static bool Hidden
        {
            get { return _hidden; }
        }

        internal static void Toggle()
        {
            SetHidden(!_hidden);
        }

        internal static void SetHidden(bool hidden)
        {
            _hidden = hidden;
            _temporarilyOpen = false;
            MBDebug.DisableAllUI = hidden;
        }

        // 焦点离开战场（开地图、菜单、对话）时临时显示 UI，否则玩家点不到界面；回到战场再隐藏
        internal static void Tick(MissionScreen screen)
        {
            if (!_hidden)
            {
                return;
            }

            bool focusOnScene = screen != null && screen.SceneLayer != null && screen.SceneLayer == ScreenManager.FocusedLayer;
            if (!focusOnScene && !_temporarilyOpen)
            {
                _temporarilyOpen = true;
                MBDebug.DisableAllUI = false;
            }
            else if (focusOnScene && _temporarilyOpen)
            {
                _temporarilyOpen = false;
                MBDebug.DisableAllUI = true;
            }
        }

        internal static void Reset()
        {
            _hidden = false;
            _temporarilyOpen = false;
            MBDebug.DisableAllUI = false;
        }
    }
}
