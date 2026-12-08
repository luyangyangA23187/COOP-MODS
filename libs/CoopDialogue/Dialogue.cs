using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.CampaignSystem;

namespace CoopDialogue
{
    public static class Dialogue
    {
        private static readonly List<DialogueDefinition> DefinitionsList = new List<DialogueDefinition>();
        private static string _prefix = "dlg";
        private static Func<Hero> _meProvider;
        private static bool _warnedNoProvider;
        private static CampaignGameStarter _installedFor;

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
                    return definition;
                }
            }

            DefinitionsList.Add(definition);
            Info("[dialog] registered " + FullId(definition));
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
            starter.AddBehavior(new DialogueBehavior());
            Info("[dialog] installed: " + DefinitionsList.Count + " definition(s), prefix=" + _prefix);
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
