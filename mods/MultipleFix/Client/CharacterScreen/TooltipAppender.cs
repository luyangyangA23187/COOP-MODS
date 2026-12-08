using System;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using TaleWorlds.Core.ViewModelCollection.Information;

namespace MultipleFix
{
    /// <summary>在原版提示回调后追加说明；同一个提示只包一层。</summary>
    internal static class TooltipAppender
    {
        private sealed class Wrapper
        {
            private readonly Func<List<TooltipProperty>> _original;
            private readonly Func<List<TooltipProperty>, List<TooltipProperty>> _append;

            public Wrapper(Func<List<TooltipProperty>> original,
                Func<List<TooltipProperty>, List<TooltipProperty>> append)
            {
                _original = original;
                _append = append;
            }

            public List<TooltipProperty> Build()
            {
                List<TooltipProperty> list = _original();
                return list == null ? null : _append(list);
            }
        }

        private static readonly FieldInfo CallbackField = typeof(BasicTooltipViewModel).GetField(
            "_tooltipProperties", BindingFlags.Instance | BindingFlags.NonPublic);
        private static bool _warned;

        public static void Wrap(BasicTooltipViewModel hint,
            Func<List<TooltipProperty>, List<TooltipProperty>> append)
        {
            if (hint == null || append == null)
            {
                return;
            }
            if (CallbackField == null)
            {
                Log.Once(ref _warned, "WARN", "[character-ui] BasicTooltipViewModel._tooltipProperties 不存在，提示扩展停用");
                return;
            }

            try
            {
                Func<List<TooltipProperty>> original = CallbackField.GetValue(hint) as Func<List<TooltipProperty>>;
                if (original == null || original.Target is Wrapper)
                {
                    return;
                }
                hint.SetToolipCallback(new Wrapper(original, append).Build);
            }
            catch (Exception e)
            {
                Log.Once(ref _warned, "WARN", "[character-ui] 包装提示失败：" + e.Message);
            }
        }
    }
}
