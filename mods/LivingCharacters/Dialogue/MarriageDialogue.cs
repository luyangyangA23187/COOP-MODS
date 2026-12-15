using System;
using CoopDialogue;

namespace LivingCharacters
{
    /// <summary>求婚子项：挂在 TalkDialogue 的统一入口下。CoopFamily 的 CanOffer 决定选项是否出现，
    /// BlockReason 只置灰；客户端与服务端必须使用同一 CoopFamily 门槛。
    /// 结果走 StartBarter 的异步回执，不读上一次 barter 的 LastBarterIsAccepted。</summary>
    internal static class MarriageDialogue
    {
        public static void Register()
        {
            DialogueNode start = TalkDialogue.Start;
            if (start == null || !CoopFamilyBridge.Available)
            {
                return;
            }

            try
            {
                DialogueOption option = start.AddOption("我想与你结为夫妻。", null);
                option.Priority = 190;
                option.When = ctx => CoopFamilyBridge.CanOffer(ctx.Me, ctx.Npc);
                option.Block = ctx => CoopFamilyBridge.BlockReason(ctx.Me, ctx.Npc);
                option.Effect = ctx => CoopFamilyBridge.StartBarter(ctx.Me, ctx.Npc);
            }
            catch (Exception e)
            {
                Log.Error("[dlg] 求婚子项挂载失败", e);
            }
        }
    }
}
