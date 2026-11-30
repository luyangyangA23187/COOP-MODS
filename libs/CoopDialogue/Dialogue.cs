using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.CampaignSystem;

namespace CoopDialogue
{
    /// <summary>
    /// 共享对话库入口（源码级 SDK：直接编进各 mod，不是独立模块）。
    ///
    /// 用法：
    ///   Dialogue.Configure("coop_family");
    ///   Dialogue.MeProvider = FamilyRules.LocalPlayerHero;   // 必须设置，否则退回 MainHero（Coop 下不可靠）
    ///   Dialogue.Info = Log.Info; Dialogue.Warn = Log.Warn; Dialogue.Error = Log.Error;
    ///   Dialogue.Define("propose")
    ///       .Anchors("hero_main_options")
    ///       .When(() => CanPropose())
    ///       .PlayerSays("{=!}我想与你结为夫妻。")
    ///       .Reply("{=!}既然如此……我愿意。")
    ///       .OnReply(() => StartBarter())
    ///       .Outcome("{=!}愿上天保佑我们。", () => BarterSucceeded(), 200)
    ///       .Outcome("{=!}看来今天不是时候。", () => BarterFailed(), 199)
    ///       .Register();
    ///
    /// 然后在 OnGameStart 里 Dialogue.Install(starter) 一次即可。
    /// </summary>
    public static class Dialogue
    {
        private static readonly List<DialogueDefinition> DefinitionsList = new List<DialogueDefinition>();
        private static string _prefix = "dlg";
        private static Func<Hero> _meProvider;
        private static bool _warnedNoProvider;
        private static CampaignGameStarter _installedFor;

        /// <summary>
        /// 我们自己的对话选项的统一标记（加在玩家台词前面）。
        ///
        /// 为什么要这个：原版 `hero_main_options` 那一串里全是原版选项，玩家/我们排查时
        /// 分不清哪条是自己加的。所有经 <see cref="Define"/> 注册的定义都会被
        /// <see cref="Marked"/> 打上同一个记号，一处配置即可全改。
        /// 设成空串 = 不打标记。字符选在 GB2312 符号区（U+25C6），中文字体一定有。
        /// </summary>
        public static string Marker = "◆ ";

        /// <summary>普通信息日志。默认吞掉，由使用方接到自己的日志器上。</summary>
        public static Action<string> Info = delegate { };

        /// <summary>警告日志。</summary>
        public static Action<string> Warn = delegate { };

        /// <summary>错误日志。</summary>
        public static Action<string, Exception> Error = delegate { };

        /// <summary>当前前缀（决定最终行 id 与 token）。</summary>
        public static string Prefix
        {
            get { return _prefix; }
        }

        /// <summary>已注册的定义（运行时只读快照）。</summary>
        public static IReadOnlyList<DialogueDefinition> Definitions
        {
            get { return DefinitionsList; }
        }

        /// <summary>
        /// 设置 mod 前缀，必须在使用 Define 之前调用（重复调用以最后一次为准）。
        /// 会规范成小写字母/数字/下划线。
        /// </summary>
        public static void Configure(string modId)
        {
            if (string.IsNullOrEmpty(modId))
            {
                return;
            }
            _prefix = Normalize(modId);
        }

        /// <summary>
        /// "我"是谁。Coop 下必须接到本地玩家英雄（例如 FamilyRules.LocalPlayerHero），
        /// 不能依赖 Hero.MainHero；未设置时退回 MainHero 并警告一次。
        /// </summary>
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

        /// <summary>给玩家台词加统一标记（幂等：已经带标记的不重复加）。</summary>
        public static string Marked(string text)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(Marker))
            {
                return text;
            }

            // `{=!}` 必须留在最前面：它在 TextObject 里是「这段是字面量、别去查本地化」的标记，
            // 把标记插到它前面会变成 "◆ {=!}文字"，前半段被当成待查词条。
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
                    // 模块被重复加载（或定义文件被热重载）时不要抛异常：替换旧定义即可。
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

        /// <summary>给自检/日志用：把所有已注册对话打印出来。</summary>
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

        /// <summary>本地玩家英雄；provider 缺失/返回 null 时退到 MainHero。</summary>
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
