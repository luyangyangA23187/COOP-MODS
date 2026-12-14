using System;
using TaleWorlds.Library;

namespace CoopBridge
{
    /// <summary>主菜单阶段 InformationManager.DisplayMessage 会抛，提示只能忽略。</summary>
    internal static class Notify
    {
        public static void Info(string text)
        {
            Show(text, Colors.White);
        }

        public static void Warn(string text)
        {
            Show(text, Colors.Yellow);
        }

        private static void Show(string text, Color color)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            try
            {
                InformationManager.DisplayMessage(new InformationMessage(text, color));
            }
            catch
            {
                // ignore
            }
        }
    }
}
