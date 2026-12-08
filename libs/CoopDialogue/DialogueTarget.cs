using System;
using TaleWorlds.CampaignSystem;

namespace CoopDialogue
{
    /// <summary>对方是否为另一玩家必须由各 mod 用 CoopPlayerBridge/FamilyRules 判断，不能只看 Hero 属性。</summary>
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
