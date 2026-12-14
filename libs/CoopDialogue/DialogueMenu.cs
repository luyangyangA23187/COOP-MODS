using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace CoopDialogue
{
    /// <summary>多级菜单：一个定义 = 一棵对话状态树。入口行挂在锚点上，每个节点是一屏选项，选项进入下一节点、执行效果或结束对话。</summary>
    /// <remarks>
    /// 与 <see cref="DialogueDefinition"/>（单跳：一行 + 至多一句回应）并存。
    /// 节点内的选项由调用方按数据生成（文化、兵种、数量），动态文案走 <see cref="DialogueOption.TextProvider"/>。
    /// </remarks>
    public sealed class DialogueMenu
    {
        public DialogueMenu(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("menu id is required", "id");
            }
            Id = Dialogue.NormalizeId(id);
            BackText = "{=!}← 返回";
        }

        public string Id { get; private set; }

        public readonly List<string> Anchors = new List<string>();

        public Func<DialogueContext, bool> Target;

        public Func<DialogueContext, bool> Visible;

        /// <summary>入口行的可点条件：返回非空 → 置灰 + 悬停这句原因。</summary>
        public Func<DialogueContext, string> Block;

        /// <summary>锚点上那条玩家行的文案。</summary>
        public string EntryText;

        /// <summary>原版按 Priority 降序排列同锚点选项。</summary>
        public int Priority = 210;

        /// <summary>入口行进入的节点 id。</summary>
        public string EntryNode = "start";

        /// <summary>节点「返回」行的默认文案。</summary>
        public string BackText;

        /// <summary>根节点上「结束对话」那一行的文案；null 时不生成（需要自己在根节点加选项）。</summary>
        public string CloseText;

        private readonly List<DialogueNode> _nodes = new List<DialogueNode>();

        public IReadOnlyList<DialogueNode> Nodes
        {
            get { return _nodes; }
        }

        public DialogueNode AddNode(string id)
        {
            DialogueNode node = new DialogueNode(Dialogue.NormalizeId(id));
            _nodes.Add(node);
            return node;
        }

        public DialogueNode Node(string id)
        {
            DialogueNode node = FindNode(id);
            if (node == null)
            {
                throw new InvalidOperationException("menu '" + Id + "' has no node '" + id + "'");
            }
            return node;
        }

        public DialogueNode FindNode(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }
            string normalized = Dialogue.NormalizeId(id);
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (string.Equals(_nodes[i].Id, normalized, StringComparison.Ordinal))
                {
                    return _nodes[i];
                }
            }
            return null;
        }
    }

    public sealed class DialogueNode
    {
        internal DialogueNode(string id)
        {
            Id = id;
        }

        public string Id { get; private set; }

        /// <summary>自动「返回」行的目标节点；null = 不生成，空串 = 结束对话。</summary>
        public string BackTo;

        /// <summary>覆盖菜单级的返回文案。</summary>
        public string BackText;

        /// <summary>返回行排在选项之后（原版按 Priority 降序）。</summary>
        public int BackPriority = 100;

        /// <summary>选项节点进入时先由 NPC 说的过渡台词（原版选项之间必须隔一句 NPC 台词，默认「请说。」）。</summary>
        public string PromptText;

        /// <summary>叶子节点：进入后先播这句 NPC 台词再结束对话。与 <see cref="Options"/> 互斥。</summary>
        public string NpcText;

        /// <summary>叶子节点的动态 NPC 台词，优先于 <see cref="NpcText"/>。</summary>
        public Func<DialogueContext, string> NpcTextProvider;

        private readonly List<DialogueOption> _options = new List<DialogueOption>();

        public IReadOnlyList<DialogueOption> Options
        {
            get { return _options; }
        }

        public DialogueOption AddOption(string text, string goTo)
        {
            DialogueOption option = new DialogueOption
            {
                Text = text,
                GoTo = goTo
            };
            _options.Add(option);
            return option;
        }

        /// <summary>动态文案：文本在每次显示前求值（例如带当前价格、当前兵种名）。</summary>
        public DialogueOption AddOption(Func<DialogueContext, string> textProvider, string goTo)
        {
            DialogueOption option = new DialogueOption
            {
                TextProvider = textProvider,
                GoTo = goTo
            };
            _options.Add(option);
            return option;
        }
    }

    public sealed class DialogueOption
    {
        public string Text;

        /// <summary>动态文案，优先于 <see cref="Text"/>；返回值自带或不带 `◆ ` 标记都行。</summary>
        public Func<DialogueContext, string> TextProvider;

        /// <summary>下一节点 id；null/空 = 结束对话。</summary>
        public string GoTo;

        /// <summary>不满足时整行不出现。</summary>
        public Func<DialogueContext, bool> When;

        /// <summary>返回非空 → 置灰 + 悬停这句原因。</summary>
        public Func<DialogueContext, string> Block;

        /// <summary>点击时执行（本地；改世界状态要走服务端命令）。</summary>
        public Action<DialogueContext> Effect;

        public int Priority = 200;
    }

    /// <summary>动态文案的变量名与模板：每行一个独立变量，避免多行求值互相覆盖。</summary>
    internal sealed class DialogueMenuText
    {
        internal const string LiteralPrefix = "{=!}";

        internal string Template;

        internal string Variable;

        internal static DialogueMenuText Create(string lineId)
        {
            DialogueMenuText text = new DialogueMenuText();
            text.Variable = "coopdlg_" + Dialogue.CreateTextVariableName(lineId);
            text.Template = LiteralPrefix + "{" + text.Variable + "}";
            return text;
        }

        /// <summary>把 `◆ ` 标记补上：动态文案走的是运行时替换，<see cref="Dialogue.Marked"/> 在注册期用不上。</summary>
        internal void Publish(string text)
        {
            TaleWorlds.Localization.MBTextManager.SetTextVariable(Variable, Dialogue.Marked(text), false);
        }
    }
}
