using System;
using CoopDialogue;
using TaleWorlds.CampaignSystem.BarterSystem;

namespace LivingCharacters
{
    /// <summary>
    /// 「提亲」对话。**从 CoopFamily 搬过来**（原来在 `CoopFamily\Dialogues\FamilyDialogues.cs`），
    /// 行为有两处刻意的改动：
    ///
    /// 1. **不再藏选项**。原来的 `When(...)` 一不满足就把整条选项抹掉，玩家看到的是
    ///    「这 mod 没做这件事」；现在拆成三层：
    ///      - <c>Targets</c>（CoopFamily.DialogueApi.CanOffer）= 硬条件，不满足才真的不出现；
    ///      - <c>BlockedBy</c>（BlockReason）= 好感不足 / 交战 / 在押 / 婚姻模型不允许，
    ///        **照常显示但置灰**，鼠标悬停弹原因（原版 `ConversationSentence.HintText` 通道）；
    ///      - 都通过 = 可点，进 barter。
    /// 2. **规则和配置留在 CoopFamily**。门槛（好感 50 之类）只有一个来源，
    ///    客户端置灰的门槛 == 服务端会拒的门槛，不会再出现「看着能点、点了没反应」。
    ///
    /// 为什么还必须走 barter：Coop 客户端 `MarriageAction` 是被硬拦的，
    /// 客户端→服务端唯一的婚姻通道就是婚姻 barter（MarriageBarterPatch ↔ MarriageBarterHandler）。
    /// </summary>
    internal static class MarriageDialogue
    {
        public static void Register()
        {
            Dialogue.Define("marry")
                // 只挂外交子菜单：领主菜单里的「我有件事想和你说说」
                // （hero_main_options → main_option_discussions_3 → lord_politics_request →
                //  lord_talk_speak_diplomacy_2，见 LordConversationsCampaignBehavior.cs:490/:800）。
                // 2026-11-29 用户要求收敛：原来同时挂 hero_main_options，整条选项在领主菜单里出现两次。
                // 原版的求婚/barter/议和也都挂在这个节点（RomanceCampaignBehavior.cs:227、
                // LordConversationsCampaignBehavior.cs:518）。
                .Anchors("lord_talk_speak_diplomacy_2")
                .Targets(ctx => CoopFamilyBridge.CanOffer(ctx.Me, ctx.Npc))
                .BlockedBy(ctx => CoopFamilyBridge.BlockReason(ctx.Me, ctx.Npc))
                .PlayerSays("{=!}我想与你结为夫妻。")
                .Priority(200)
                .Reply("{=!}既然如此……我愿意。")
                .OnReply(ctx => CoopFamilyBridge.StartBarter(ctx.Me, ctx.Npc))
                .Outcome("{=!}愿上天保佑我们。", BarterSucceeded, 200)
                .Outcome("{=!}看来今天不是时候，改日再谈。", BarterFailed, 199)
                .Register();
        }

        private static bool BarterSucceeded()
        {
            try
            {
                BarterManager mgr = BarterManager.Instance;
                return mgr != null && mgr.LastBarterIsAccepted;
            }
            catch
            {
                return false;
            }
        }

        private static bool BarterFailed()
        {
            return !BarterSucceeded();
        }
    }
}
