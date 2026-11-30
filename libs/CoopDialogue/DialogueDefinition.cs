using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace CoopDialogue
{
    /// <summary>
    /// 一个对话选项的声明式定义。用 <see cref="Dialogue.Define"/> 拿 builder 链式构造，
    /// 最后由 builder 自己 Register。
    ///
    /// 形态：玩家台词（在某个锚点菜单里）→ 领主回应（可选）→ 成功/失败结局（可选）。
    /// 所有条件都在客户端跑（对话本来就只发生在客户端），
    /// 所以这里不涉及网络；真正要改世界状态的效果见 <see cref="OnReply"/>。
    /// </summary>
    public sealed class DialogueDefinition
    {
        /// <summary>短 id（不含前缀），最终行 id = 前缀 + "." + id。</summary>
        public string Id;

        /// <summary>挂到哪些对话状态（锚点）上，例如 hero_main_options。</summary>
        public readonly List<string> Anchors = new List<string>();

        /// <summary>目标筛选：谁能出现。null = 不限。</summary>
        public Func<DialogueContext, bool> Target;

        /// <summary>显示条件（好感、家族、状态……）。null = 恒真。</summary>
        public Func<DialogueContext, bool> Visible;

        /// <summary>
        /// 「能不能点」的条件，和 <see cref="Visible"/> 分开：
        ///
        /// - <see cref="Visible"/> 为 false → 选项**根本不出现**（玩家永远不知道有这条路）；
        /// - <see cref="Block"/> 返回非空字符串 → 选项**照常显示但置灰**，鼠标悬停时
        ///   原版会把这段文字当 tooltip 弹出来（走 `ConversationSentence.HintText`）。
        ///
        /// 引擎能力核对过：`ConversationSentence` 有 `IsClickable` / `HintText`，
        /// `CampaignGameStarter.AddPlayerLine` 接受 `OnClickableConditionDelegate(out TextObject)`；
        /// `ConversationItemVM` 用它设 `IsEnabled` / `OptionHint`，原版 prefab
        /// `ConversationItem.xml` 专门有一个给禁用项用的 `HintWidget`。
        ///
        /// 所以「门槛不满足」优先写成 Block（能解释原因），只有「这压根不是该出现的地方」
        /// 才用 Visible 藏掉。null = 恒可点。
        /// </summary>
        public Func<DialogueContext, string> Block;

        /// <summary>玩家台词。必填。</summary>
        public string PlayerText;

        /// <summary>同一锚点里多个选项的排序，越大越靠前。默认 200。</summary>
        public int Priority = 200;

        /// <summary>领主回应台词。null = 玩家点击后直接执行效果并结束对话。</summary>
        public string ReplyText;

        /// <summary>效果：玩家点击（有回应时是领主回应那句）时执行。</summary>
        public Action<DialogueContext> OnReply;

        /// <summary>结局台词（成功/失败/……）。见 <see cref="DialogueOutcome"/>。</summary>
        public readonly List<DialogueOutcome> Outcomes = new List<DialogueOutcome>();
    }

    /// <summary>一句结局台词 + 它出现的条件。</summary>
    public sealed class DialogueOutcome
    {
        public string Text;

        /// <summary>null = 恒真。注意：多个 outcome 至少要有一个能命中，否则对话会停在空状态。</summary>
        public Func<DialogueContext, bool> When;

        public int Priority;
    }

    /// <summary>条件/效果拿到的上下文。</summary>
    public sealed class DialogueContext
    {
        /// <summary>本地玩家英雄。框架保证会走 <see cref="Dialogue.MeProvider"/>，不是裸的 MainHero。</summary>
        public Hero Me;

        /// <summary>对话对象（Hero.OneToOneConversationHero）。</summary>
        public Hero Npc;

        public DialogueDefinition Definition;

        /// <summary>只有在算 outcome 条件时才有值。</summary>
        public DialogueOutcome Outcome;

    }

    /// <summary>链式构造器。所有方法都返回 this，最后 <see cref="Register"/>。</summary>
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

        /// <summary>无参重载：条件只关心"我"和对话对象，不需要显式传 ctx。</summary>
        public DialogueBuilder When(Func<bool> visible)
        {
            _definition.Visible = visible == null ? null : new Func<DialogueContext, bool>(delegate { return visible(); });
            return this;
        }

        /// <summary>
        /// 门槛不满足时**不藏选项**，而是置灰 + 悬停提示这段文字（返回 null = 可以点）。
        /// 典型用法：<c>.BlockedBy(ctx =&gt; relation &lt; 50 ? "好感度不足……" : null)</c>
        /// </summary>
        public DialogueBuilder BlockedBy(Func<DialogueContext, string> block)
        {
            _definition.Block = block;
            return this;
        }

        /// <summary>无参重载：门槛只读全局状态时用。</summary>
        public DialogueBuilder BlockedBy(Func<string> block)
        {
            _definition.Block = block == null ? null : new Func<DialogueContext, string>(delegate { return block(); });
            return this;
        }

        public DialogueBuilder PlayerSays(string text)
        {
            // 统一标记：所有经本库注册的选项都带同一个记号，一眼和原版选项区分开。
            // 关掉的话把 Dialogue.Marker 设成空串即可（只改一处）。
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

        /// <summary>无参重载：成功/失败条件通常只读全局状态（例如 barter 结果）。</summary>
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
