using System;
using CoopDialogue;

namespace LivingCharacters
{
    /// <summary>领主对话的统一入口（锚点 lord_talk_speak_diplomacy_2，一行「我有件事和你谈谈。」）。
    /// 子项由同程序集的 MarriageDialogue / GiftDialogue 在 <see cref="Commit"/> 之前挂到 <see cref="Start"/> 上；
    /// CoopDialogue 的注册表按程序集隔离，跨模组（例如 MultipleFix 的代招兵）并不进同一行。</summary>
    internal static class TalkDialogue
    {
        private const string Anchor = "lord_talk_speak_diplomacy_2";

        internal static DialogueMenu Menu { get; private set; }
        internal static DialogueNode Start { get; private set; }

        public static void Register()
        {
            Menu = null;
            Start = null;

            try
            {
                if (!CanShow())
                {
                    Log.Info("[dlg] 领主要谈的子项都关了，统一入口不注册");
                    return;
                }

                DialogueMenu menu = Dialogue.Menu("talk");
                menu.Anchors.Add(Anchor);
                menu.EntryText = "我有件事和你谈谈。";
                menu.Priority = 200;
                menu.BackText = "← 返回";
                menu.CloseText = "算了，没别的事。";
                menu.Target = ctx => ctx.Me != null && ctx.Npc != null
                    && !ReferenceEquals(ctx.Me, ctx.Npc) && ctx.Npc.IsLord;

                Menu = menu;
                Start = menu.AddNode("start");
            }
            catch (Exception e)
            {
                Log.Error("[dlg] 统一入口创建失败", e);
                Menu = null;
                Start = null;
            }
        }

        /// <summary>没有任何子项可用时不注册，否则领主对话里会多一条空菜单。</summary>
        internal static bool CanShow()
        {
            return Config.Current.Enable && (Config.Current.GiftOffer || CoopFamilyBridge.Available);
        }

        /// <summary>子项全部挂完再注册：Dialogue.Register 会校验选项指向的节点是否已存在。</summary>
        public static void Commit()
        {
            if (Menu == null || Start == null)
            {
                return;
            }

            try
            {
                if (Start.Options.Count == 0)
                {
                    Log.Info("[dlg] 统一入口没有子项，跳过注册");
                    return;
                }
                Dialogue.Register(Menu);
                Log.Info("[dlg] 统一入口就绪：子项=" + Start.Options.Count);
            }
            catch (Exception e)
            {
                Log.Error("[dlg] 统一入口注册失败", e);
            }
        }
    }
}
