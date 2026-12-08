using System;
using CoopDialogue;

namespace LivingCharacters
{
    /// <summary>Coop 客户端 MarriageAction 会被硬拦，必须发服务端命令；结局不能读上一次 barter 的 LastBarterIsAccepted。
    /// CanOffer 决定选项是否存在，BlockReason 只置灰；客户端与服务端必须使用同一 CoopFamily 门槛。</summary>
    internal static class MarriageDialogue
    {
        public static void Register()
        {
            Dialogue.Define("marry")
                // 原版外交子菜单锚点：lord_talk_speak_diplomacy_2（LordConversationsCampaignBehavior.cs:490/:800）。
                .Anchors("lord_talk_speak_diplomacy_2")
                .Targets(ctx => CoopFamilyBridge.CanOffer(ctx.Me, ctx.Npc))
                .BlockedBy(ctx => CoopFamilyBridge.BlockReason(ctx.Me, ctx.Npc))
                .PlayerSays("{=!}我想与你结为夫妻。")
                .Priority(200)
                .Reply("{=!}此事且待回音。")
                .OnReply(ctx => CoopFamilyBridge.StartBarter(ctx.Me, ctx.Npc))
                .Register();
        }
    }
}
