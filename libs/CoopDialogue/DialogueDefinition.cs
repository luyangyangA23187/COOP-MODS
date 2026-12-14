using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace CoopDialogue
{
    /// <summary>所有条件只在客户端执行，不涉及网络。</summary>
    public sealed class DialogueDefinition
    {
        public string Id;

        public readonly List<string> Anchors = new List<string>();

        public Func<DialogueContext, bool> Target;

        public Func<DialogueContext, bool> Visible;

        /// <summary>返回非空时原版置灰并用 ConversationSentence.HintText 显示 tooltip；Visible=false 才是隐藏。</summary>
        public Func<DialogueContext, string> Block;

        public string PlayerText;

        /// <summary>原版按 Priority 降序排列同锚点选项。</summary>
        public int Priority = 200;

        public string ReplyText;

        public Action<DialogueContext> OnReply;

        public readonly List<DialogueOutcome> Outcomes = new List<DialogueOutcome>();
    }

    public sealed class DialogueOutcome
    {
        public string Text;

        /// <summary>多个 outcome 至少一个必须命中，否则原版对话停在空状态。</summary>
        public Func<DialogueContext, bool> When;

        public int Priority;
    }

    public sealed class DialogueContext
    {
        public Hero Me;

        public Hero Npc;

        public DialogueDefinition Definition;

        /// <summary>菜单里的行才有值。</summary>
        public DialogueMenu Menu;

        /// <summary>只有在算 outcome 条件时才有值。</summary>
        public DialogueOutcome Outcome;

    }

    public sealed class DialogueBuilder
    {
        private readonly DialogueDefinition _definition;

        internal DialogueBuilder(string id)
        {
            _definition = new DialogueDefinition();
            _definition.Id = id;
        }

        public DialogueBuilder Anchors(params string[] anchors)
        {
            _definition.Anchors.Clear();
            if (anchors != null)
            {
                for (int i = 0; i < anchors.Length; i++)
                {
                    if (!string.IsNullOrEmpty(anchors[i]))
                    {
                        _definition.Anchors.Add(anchors[i]);
                    }
                }
            }
            return this;
        }

        public DialogueBuilder Targets(Func<DialogueContext, bool> target)
        {
            _definition.Target = target;
            return this;
        }

        public DialogueBuilder When(Func<DialogueContext, bool> visible)
        {
            _definition.Visible = visible;
            return this;
        }

        public DialogueBuilder When(Func<bool> visible)
        {
            _definition.Visible = visible == null ? null : new Func<DialogueContext, bool>(delegate { return visible(); });
            return this;
        }

        public DialogueBuilder BlockedBy(Func<DialogueContext, string> block)
        {
            _definition.Block = block;
            return this;
        }

        public DialogueBuilder BlockedBy(Func<string> block)
        {
            _definition.Block = block == null ? null : new Func<DialogueContext, string>(delegate { return block(); });
            return this;
        }

        public DialogueBuilder PlayerSays(string text)
        {
            _definition.PlayerText = Dialogue.Marked(text);
            return this;
        }

        public DialogueBuilder Priority(int priority)
        {
            _definition.Priority = priority;
            return this;
        }

        public DialogueBuilder Reply(string text)
        {
            _definition.ReplyText = text;
            return this;
        }

        public DialogueBuilder OnReply(Action<DialogueContext> effect)
        {
            _definition.OnReply = effect;
            return this;
        }

        public DialogueBuilder OnReply(Action effect)
        {
            _definition.OnReply = effect == null ? null : new Action<DialogueContext>(delegate { effect(); });
            return this;
        }

        public DialogueBuilder Outcome(string text, Func<DialogueContext, bool> when, int priority = 199)
        {
            _definition.Outcomes.Add(new DialogueOutcome
            {
                Text = text,
                When = when,
                Priority = priority
            });
            return this;
        }

        public DialogueBuilder Outcome(string text, Func<bool> when, int priority = 199)
        {
            return Outcome(text, when == null ? null : new Func<DialogueContext, bool>(delegate { return when(); }), priority);
        }

        public DialogueDefinition Register()
        {
            return Dialogue.Register(_definition);
        }
    }
}
