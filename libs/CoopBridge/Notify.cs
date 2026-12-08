using System;
using TaleWorlds.Library;

namespace CoopBridge
{
    /// <summary>
    /// 往游戏左下角的提示区丢一句话。
    ///
    /// 为什么放在中间层：好几个模组都要「服务端拒绝 / 没连上」这类即时反馈，
    /// 原来各自写一份 <c>InformationManager.DisplayMessage</c>，界面还没起来时会抛异常。
    /// 这里统一吞掉异常（主菜单阶段没有消息区）。
    /// </summary>
    public static class Notify
    {
        /// <summary>丢一条普通提示（默认白色）。不抛异常。</summary>
        public static void Info(string text)
        {
            Show(text, Colors.White);
        }

        /// <summary>丢一条警告提示（黄色）。不抛异常。</summary>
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
                // 界面还没起来时忽略。
            }
        }
    }
}
