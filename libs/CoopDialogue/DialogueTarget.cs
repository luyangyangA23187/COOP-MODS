using System;
using TaleWorlds.CampaignSystem;

namespace CoopDialogue
{
    /// <summary>
    /// 现成的"给谁加"谓词。Coop 里判断"玩家英雄"很麻烦（见 CoopFamily 的 FamilyRules），
    /// 所以这里只提供基于 Hero 自身属性的筛选；"对方是不是另一个玩家"必须由各 mod 自己
    /// 用 CoopPlayerBridge/FamilyRules 判断后放进 <see cref="Custom"/>。
    /// </summary>
    public static class DialogueTarget
    {
        public static readonly Func<DialogueContext, bool> Any =
            delegate(DialogueContext ctx) { return ctx != null && ctx.Npc != null; };

        public static readonly Func<DialogueContext, bool> Lord =
            delegate(DialogueContext ctx) { return ctx != null && ctx.Npc != null && ctx.Npc.IsLord; };

        public static readonly Func<DialogueContext, bool> Wanderer =
            delegate(DialogueContext ctx) { return ctx != null && ctx.Npc != null && ctx.Npc.IsWanderer; };

        public static readonly Func<DialogueContext, bool> Notable =
            delegate(DialogueContext ctx) { return ctx != null && ctx.Npc != null && ctx.Npc.IsNotable; };

        public static readonly Func<DialogueContext, bool> PlayerCompanion =
            delegate(DialogueContext ctx) { return ctx != null && ctx.Npc != null && ctx.Npc.IsPlayerCompanion; };

        public static Func<DialogueContext, bool> Custom(Func<Hero, bool> predicate)
        {
            if (predicate == null)
            {
                return Any;
            }
            return delegate(DialogueContext ctx)
            {
                return ctx != null && ctx.Npc != null && predicate(ctx.Npc);
            };
        }
    }
}
