using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.CampaignSystem;

namespace CoopDialogue
{
    public static class Dialogue
    {
        private static readonly List<DialogueDefinition> DefinitionsList = new List<DialogueDefinition>();
        private static readonly List<DialogueMenu> MenusList = new List<DialogueMenu>();
        private static readonly HashSet<string> TextVariables = new HashSet<string>(StringComparer.Ordinal);
        private static int _textVariableSeed;
        private static string _prefix = "dlg";
        private static Func<Hero> _meProvider;
        private static bool _warnedNoProvider;
        private static CampaignGameStarter _installedFor;
        private static CampaignGameStarter _launchedStarter;

        /// <summary>hero_main_options 无法区分自定义台词；U+25C6 位于 GB2312 符号区，中文字体可显示。</summary>
        public static string Marker = "◆ ";

        public static Action<string> Info = delegate { };

        public static Action<string> Warn = delegate { };

        public static Action<string, Exception> Error = delegate { };

        public static string Prefix
        {
            get { return _prefix; }
        }

        public static IReadOnlyList<DialogueDefinition> Definitions
        {
            get { return DefinitionsList; }
        }

        public static IReadOnlyList<DialogueMenu> Menus
        {
            get { return MenusList; }
        }

        /// <summary>创建一张多级菜单（未注册）；配好节点后调 <see cref="Register(DialogueMenu)"/>。</summary>
        public static DialogueMenu Menu(string id)
        {
            return new DialogueMenu(NormalizeId(id));
        }

        public static DialogueMenu Register(DialogueMenu menu)
        {
            if (menu == null)
            {
                throw new ArgumentNullException("menu");
            }
            if (string.IsNullOrEmpty(menu.EntryText))
            {
                throw new InvalidOperationException("menu '" + menu.Id + "' has no entry text");
            }
            if (menu.Anchors.Count == 0)
            {
                throw new InvalidOperationException("menu '" + menu.Id + "' has no anchor");
            }
            ValidateMenu(menu);

            for (int i = 0; i < MenusList.Count; i++)
            {
                if (string.Equals(MenusList[i].Id, menu.Id, StringComparison.OrdinalIgnoreCase))
                {
                    Warn("[dialog] duplicate menu replaced: " + FullMenuId(menu));
                    MenusList[i] = menu;
                    if (_launchedStarter != null)
                    {
                        DialogueBehavior.RegisterMenu(_launchedStarter, menu);
                    }
                    return menu;
                }
            }

            MenusList.Add(menu);
            Info("[dialog] menu registered " + FullMenuId(menu) + " nodes=" + menu.Nodes.Count);
            if (_launchedStarter != null)
            {
                DialogueBehavior.RegisterMenu(_launchedStarter, menu);
            }
            return menu;
        }

        public static string FullMenuId(DialogueMenu menu)
        {
            if (menu == null)
            {
                return "<null>";
            }
            return _prefix + "." + menu.Id;
        }

        internal static string NormalizeId(string value)
        {
            return Normalize(value);
        }

        /// <summary>动态文案的变量名必须全局唯一：多行求值会互相覆盖。</summary>
        internal static string CreateTextVariableName(string lineId)
        {
            string name = Normalize(lineId);
            if (TextVariables.Add(name))
            {
                return name;
            }
            _textVariableSeed++;
            string unique = name + "_" + _textVariableSeed;
            TextVariables.Add(unique);
            return unique;
        }

        private static void ValidateMenu(DialogueMenu menu)
        {
            if (menu.Nodes.Count == 0)
            {
                throw new InvalidOperationException("menu '" + menu.Id + "' has no node");
            }
            DialogueNode entry = menu.FindNode(menu.EntryNode);
            if (entry == null)
            {
                throw new InvalidOperationException("menu '" + menu.Id + "' entry node '" + menu.EntryNode + "' not found");
            }
            if (menu.CloseText != null && entry.BackTo == null)
            {
                entry.BackTo = string.Empty;
                entry.BackText = menu.CloseText;
            }
            for (int i = 0; i < menu.Nodes.Count; i++)
            {
                DialogueNode node = menu.Nodes[i];
                bool hasNpcLine = node.NpcTextProvider != null || node.NpcText != null;
                if (hasNpcLine && node.Options.Count > 0)
                {
                    throw new InvalidOperationException("menu '" + menu.Id + "' node '" + node.Id + "' has both npc line and options");
                }
                if (!hasNpcLine && node.Options.Count == 0 && string.IsNullOrEmpty(node.BackTo))
                {
                    throw new InvalidOperationException("menu '" + menu.Id + "' node '" + node.Id + "' is a dead end");
                }
                for (int j = 0; j < node.Options.Count; j++)
                {
                    DialogueOption option = node.Options[j];
                    if (string.IsNullOrEmpty(option.GoTo))
                    {
                        continue;
                    }
                    if (menu.FindNode(option.GoTo) == null)
                    {
                        throw new InvalidOperationException("menu '" + menu.Id + "' node '" + node.Id + "' option " + j + " targets missing node '" + option.GoTo + "'");
                    }
                }
                if (!string.IsNullOrEmpty(node.BackTo) && menu.FindNode(node.BackTo) == null)
                {
                    throw new InvalidOperationException("menu '" + menu.Id + "' node '" + node.Id + "' back target '" + node.BackTo + "' not found");
                }
            }
        }

        /// <summary>必须在 Define 之前调用。</summary>
        public static void Configure(string modId)
        {
            if (string.IsNullOrEmpty(modId))
            {
                return;
            }
            _prefix = Normalize(modId);
        }

        /// <summary>Coop 下必须提供本地玩家英雄，不能依赖 Hero.MainHero；未设置时退回 MainHero 并警告一次。</summary>
        public static Func<Hero> MeProvider
        {
            get { return _meProvider; }
            set { _meProvider = value; }
        }

        public static DialogueBuilder Define(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("dialogue id is required", "id");
            }
            return new DialogueBuilder(Normalize(id));
        }

        public static string Marked(string text)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(Marker))
            {
                return text;
            }

            // `{=!}` 必须留在最前面：它是 TextObject 里「这段是字面量、别去查本地化」的标记，插到它前面会变成 "◆ {=!}文字"，前半段被当成待查词条。
            const string literal = "{=!}";
            int at = text.StartsWith(literal, StringComparison.Ordinal) ? literal.Length : 0;
            if (string.CompareOrdinal(text, at, Marker, 0, Marker.Length) == 0)
            {
                return text;
            }
            return text.Substring(0, at) + Marker + text.Substring(at);
        }

        public static DialogueDefinition Register(DialogueDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException("definition");
            }
            if (string.IsNullOrEmpty(definition.PlayerText))
            {
                throw new InvalidOperationException("dialogue '" + definition.Id + "' has no player text");
            }
            if (definition.Anchors.Count == 0)
            {
                throw new InvalidOperationException("dialogue '" + definition.Id + "' has no anchor");
            }

            for (int i = 0; i < DefinitionsList.Count; i++)
            {
                if (string.Equals(DefinitionsList[i].Id, definition.Id, StringComparison.OrdinalIgnoreCase))
                {
                    Warn("[dialog] duplicate id replaced: " + FullId(definition));
                    DefinitionsList[i] = definition;
                    if (_launchedStarter != null)
                    {
                        DialogueBehavior.RegisterDefinition(_launchedStarter, definition);
                    }
                    return definition;
                }
            }

            DefinitionsList.Add(definition);
            Info("[dialog] registered " + FullId(definition));
            if (_launchedStarter != null)
            {
                DialogueBehavior.RegisterDefinition(_launchedStarter, definition);
            }
            return definition;
        }

        public static string FullId(DialogueDefinition definition)
        {
            if (definition == null)
            {
                return "<null>";
            }
            return _prefix + "." + definition.Id;
        }

        /// <summary>把对话行为挂到 campaign 上（每个 CampaignGameStarter 只挂一次）。</summary>
        public static void Install(CampaignGameStarter starter)
        {
            if (starter == null)
            {
                return;
            }
            if (ReferenceEquals(_installedFor, starter))
            {
                return;
            }
            _installedFor = starter;
            _launchedStarter = null;
            starter.AddBehavior(new DialogueBehavior());
            Info("[dialog] installed: " + DefinitionsList.Count + " definition(s), " + MenusList.Count + " menu(s), prefix=" + _prefix);
            Info(Describe());
        }

        public static string Describe()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("[dialog] prefix=").Append(_prefix)
                .Append(" definitions=").Append(DefinitionsList.Count);
            for (int i = 0; i < DefinitionsList.Count; i++)
            {
                DialogueDefinition definition = DefinitionsList[i];
                builder.AppendLine();
                builder.Append("  ").Append(FullId(definition))
                    .Append(" anchors=").Append(string.Join(",", definition.Anchors.ToArray()))
                    .Append(" priority=").Append(definition.Priority)
                    .Append(" target=").Append(definition.Target == null ? "any" : "filtered");
                builder.AppendLine();
                builder.Append("    player: ").Append(definition.PlayerText);
                if (definition.ReplyText != null)
                {
                    builder.AppendLine();
                    builder.Append("    reply : ").Append(definition.ReplyText);
                }
                for (int j = 0; j < definition.Outcomes.Count; j++)
                {
                    DialogueOutcome outcome = definition.Outcomes[j];
                    builder.AppendLine();
                    builder.Append("    out[").Append(outcome.Priority).Append("]: ").Append(outcome.Text);
                }
            }

            for (int i = 0; i < MenusList.Count; i++)
            {
                DialogueMenu menu = MenusList[i];
                builder.AppendLine();
                builder.Append("  menu ").Append(FullMenuId(menu))
                    .Append(" anchors=").Append(string.Join(",", menu.Anchors.ToArray()))
                    .Append(" entry=").Append(menu.EntryNode)
                    .Append(" priority=").Append(menu.Priority);
                builder.AppendLine();
                builder.Append("    entry: ").Append(menu.EntryText);
                for (int n = 0; n < menu.Nodes.Count; n++)
                {
                    DialogueNode node = menu.Nodes[n];
                    builder.AppendLine();
                    builder.Append("    node ").Append(node.Id)
                        .Append(" back=").Append(node.BackTo == null ? "-" : (node.BackTo.Length == 0 ? "close" : node.BackTo))
                        .Append(" options=").Append(node.Options.Count);
                    if (node.NpcTextProvider != null || node.NpcText != null)
                    {
                        builder.Append(" npc=").Append(node.NpcTextProvider != null ? "<dynamic>" : node.NpcText);
                    }
                }
            }
            return builder.ToString();
        }

        public static Hero ResolveMe()
        {
            Hero me = null;
            try
            {
                if (_meProvider != null)
                {
                    me = _meProvider();
                }
            }
            catch (Exception exception)
            {
                Error("[dialog] MeProvider failed", exception);
            }

            if (me == null)
            {
                if (!_warnedNoProvider)
                {
                    _warnedNoProvider = true;
                    Warn("[dialog] MeProvider 未设置或返回 null，退回 Hero.MainHero；Coop 下请设置成本地玩家英雄");
                }
                try
                {
                    me = Hero.MainHero;
                }
                catch
                {
                    me = null;
                }
            }
            return me;
        }

        internal static DialogueContext CreateContext(DialogueDefinition definition)
        {
            Hero me = ResolveMe();
            Hero npc = null;
            try
            {
                npc = Hero.OneToOneConversationHero;
            }
            catch
            {
                npc = null;
            }

            if (me == null || npc == null)
            {
                return null;
            }

            return new DialogueContext
            {
                Me = me,
                Npc = npc,
                Definition = definition
            };
        }

        /// <summary>菜单行的上下文：没有 Definition，只带 Menu，条件/效果按行取。</summary>
        internal static DialogueContext CreateMenuContext(DialogueMenu menu)
        {
            Hero me = ResolveMe();
            Hero npc = null;
            try
            {
                npc = Hero.OneToOneConversationHero;
            }
            catch
            {
                npc = null;
            }

            if (me == null || npc == null)
            {
                return null;
            }

            return new DialogueContext
            {
                Me = me,
                Npc = npc,
                Menu = menu
            };
        }

        internal static void InvokeMenuEffect(DialogueMenu menu, DialogueOption option, DialogueNode node)
        {
            if (option == null || option.Effect == null)
            {
                return;
            }
            try
            {
                DialogueContext context = CreateMenuContext(menu);
                if (context == null)
                {
                    Warn("[dialog] menu effect skipped (no conversation context): " + FullMenuId(menu) + "/" + (node == null ? "-" : node.Id));
                    return;
                }
                option.Effect(context);
            }
            catch (Exception exception)
            {
                Error("[dialog] menu effect failed: " + FullMenuId(menu) + "/" + (node == null ? "-" : node.Id), exception);
            }
        }

        internal static void InvokeReply(DialogueDefinition definition)
        {
            try
            {
                DialogueContext context = CreateContext(definition);
                if (context == null)
                {
                    Warn("[dialog] effect skipped (no conversation context): " + FullId(definition));
                    return;
                }
                Action<DialogueContext> effect = definition.OnReply;
                if (effect != null)
                {
                    effect(context);
                }
            }
            catch (Exception exception)
            {
                Error("[dialog] effect failed: " + FullId(definition), exception);
            }
        }

        internal static void MarkSessionLaunched(CampaignGameStarter starter)
        {
            _launchedStarter = starter;
        }

        private static string Normalize(string value)
        {
            StringBuilder builder = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_')
                {
                    builder.Append(c);
                }
                else if (c >= 'A' && c <= 'Z')
                {
                    builder.Append((char)(c + 32));
                }
                else
                {
                    builder.Append('_');
                }
            }
            return builder.Length == 0 ? "dlg" : builder.ToString();
        }
    }
}
