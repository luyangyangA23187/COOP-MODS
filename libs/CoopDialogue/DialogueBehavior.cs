using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.Localization;

namespace CoopDialogue
{
    /// <summary>CoopFamily 兼容路径是 AddPlayerLine/AddDialogLine，而不是 DialogFlow。</summary>
    internal sealed class DialogueBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private static void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                if (starter == null)
                {
                    return;
                }

                System.Collections.Generic.IReadOnlyList<DialogueDefinition> definitions = Dialogue.Definitions;
                for (int i = 0; i < definitions.Count; i++)
                {
                    RegisterDefinition(starter, definitions[i]);
                }

                System.Collections.Generic.IReadOnlyList<DialogueMenu> menus = Dialogue.Menus;
                for (int i = 0; i < menus.Count; i++)
                {
                    RegisterMenu(starter, menus[i]);
                }

                Dialogue.MarkSessionLaunched(starter);

                Dialogue.Info("[dialog] session registration done: " + definitions.Count + " definition(s), " + menus.Count + " menu(s)");
            }
            catch (Exception exception)
            {
                Dialogue.Error("[dialog] session registration failed", exception);
            }
        }

        internal static void RegisterDefinition(CampaignGameStarter starter, DialogueDefinition definition)
        {
            string lineBase = Dialogue.Prefix + "." + definition.Id;
            string tokenBase = Dialogue.Prefix + "_" + definition.Id;
            string replyToken = tokenBase + "_reply";
            string outcomeToken = tokenBase + "_outcome";

            if (definition.ReplyText == null)
            {
                for (int i = 0; i < definition.Anchors.Count; i++)
                {
                    starter.AddPlayerLine(
                        lineBase + "." + i,
                        definition.Anchors[i],
                        "close_window",
                        definition.PlayerText,
                        MakeVisible(definition),
                        MakeEffect(definition),
                        definition.Priority,
                        MakeClickable(definition));
                }
                return;
            }

            for (int i = 0; i < definition.Anchors.Count; i++)
            {
                starter.AddPlayerLine(
                    lineBase + "." + i,
                    definition.Anchors[i],
                    replyToken,
                    definition.PlayerText,
                    MakeVisible(definition),
                    null,
                    definition.Priority,
                    MakeClickable(definition));
            }

            starter.AddDialogLine(
                lineBase + ".reply",
                replyToken,
                definition.Outcomes.Count > 0 ? outcomeToken : "close_window",
                definition.ReplyText,
                null,
                MakeEffect(definition),
                definition.Priority);

            for (int j = 0; j < definition.Outcomes.Count; j++)
            {
                DialogueOutcome outcome = definition.Outcomes[j];
                starter.AddDialogLine(
                    lineBase + ".out." + j,
                    outcomeToken,
                    "close_window",
                    outcome.Text,
                    MakeOutcomeVisible(definition, outcome),
                    null,
                    outcome.Priority);
            }
        }

        /// <summary>false 会让原版置灰，explanation 经 ConversationSentence.HintText 成为 tooltip；AddPlayerLine 的可点条件不能为 null。</summary>
        private static ConversationSentence.OnClickableConditionDelegate MakeClickable(
            DialogueDefinition definition)
        {
            if (definition.Block == null)
            {
                // 恒可点：explanation 必须清空，否则上一次求值留下的 tooltip 会串到这一行。
                return delegate(out TextObject explanation)
                {
                    explanation = null;
                    return true;
                };
            }

            return delegate (out TextObject explanation)
            {
                explanation = null;
                try
                {
                    DialogueContext context = Dialogue.CreateContext(definition);
                    if (context == null)
                    {
                        explanation = new TextObject("{=!}现在没法对话。");
                        return false;
                    }

                    string reason = definition.Block(context);
                    if (!string.IsNullOrEmpty(reason))
                    {
                        explanation = new TextObject("{=!}" + reason);
                        return false;
                    }
                    return true;
                }
                catch (Exception exception)
                {
                    Dialogue.Error("[dialog] clickable check failed: " + Dialogue.FullId(definition), exception);
                    explanation = new TextObject("{=!}条件求值失败，详见日志。");
                    return false;
                }
            };
        }

        /// <summary>菜单：入口行挂锚点，每个节点注册成独立状态；返回行与选项同状态，靠 Priority 排在后面。</summary>
        internal static void RegisterMenu(CampaignGameStarter starter, DialogueMenu menu)
        {
            string lineBase = Dialogue.Prefix + "." + menu.Id;
            string tokenBase = Dialogue.Prefix + "_" + menu.Id;
            DialogueNode entry = menu.FindNode(menu.EntryNode);
            if (entry == null)
            {
                Dialogue.Warn("[dialog] menu '" + menu.Id + "' entry node missing, skipped");
                return;
            }

            for (int i = 0; i < menu.Anchors.Count; i++)
            {
                starter.AddPlayerLine(
                    lineBase + ".entry." + i,
                    menu.Anchors[i],
                    NodeToken(tokenBase, entry.Id),
                    Dialogue.Marked(menu.EntryText),
                    MakeEntryCondition(menu),
                    null,
                    menu.Priority,
                    MakeMenuClickable(menu, menu.Block));
            }

            for (int n = 0; n < menu.Nodes.Count; n++)
            {
                DialogueNode node = menu.Nodes[n];
                string nodeToken = NodeToken(tokenBase, node.Id);

                if (node.NpcTextProvider != null || node.NpcText != null)
                {
                    DialogueMenuText npcText = node.NpcTextProvider != null
                        ? DialogueMenuText.Create(lineBase + ".npc." + node.Id)
                        : null;
                    starter.AddDialogLine(
                        lineBase + ".npc." + node.Id,
                        nodeToken,
                        "close_window",
                        npcText != null ? npcText.Template : Dialogue.Marked(node.NpcText),
                        npcText != null ? MakeNpcTextCondition(menu, node, npcText) : null,
                        null,
                        200);
                    continue;
                }

                // 原版对话状态机要求：玩家选项（AddPlayerLine）之间必须隔一句 NPC 台词（AddDialogLine），
                // 否则 ProcessPartnerSentence 找不到 NPC 台词会停在当前玩家台词的「点击继续」上。
                string optionsToken = nodeToken + "_opts";
                string promptText = string.IsNullOrEmpty(node.PromptText) ? "请说。" : node.PromptText;
                if (!promptText.StartsWith(DialogueMenuText.LiteralPrefix, StringComparison.Ordinal))
                {
                    promptText = DialogueMenuText.LiteralPrefix + promptText;
                }
                starter.AddDialogLine(
                    lineBase + ".prompt." + node.Id,
                    nodeToken,
                    optionsToken,
                    promptText,
                    null,
                    null,
                    200);

                for (int o = 0; o < node.Options.Count; o++)
                {
                    DialogueOption option = node.Options[o];
                    string optionId = lineBase + "." + node.Id + "." + o;
                    string outputToken = string.IsNullOrEmpty(option.GoTo) ? "close_window" : NodeToken(tokenBase, option.GoTo);
                    DialogueMenuText optionText = option.TextProvider != null ? DialogueMenuText.Create(optionId) : null;
                    starter.AddPlayerLine(
                        optionId,
                        optionsToken,
                        outputToken,
                        optionText != null ? optionText.Template : Dialogue.Marked(option.Text),
                        MakeOptionCondition(menu, option, optionText),
                        MakeOptionEffect(menu, node, option),
                        option.Priority,
                        MakeMenuClickable(menu, option.Block));
                }

                if (node.BackTo != null)
                {
                    string backText = node.BackText ?? menu.BackText;
                    string backToken = node.BackTo.Length == 0 ? "close_window" : NodeToken(tokenBase, node.BackTo);
                    starter.AddPlayerLine(
                        lineBase + "." + node.Id + ".back",
                        optionsToken,
                        backToken,
                        Dialogue.Marked(backText),
                        null,
                        null,
                        node.BackPriority,
                        AlwaysClickable());
                }
            }
        }

        private static string NodeToken(string tokenBase, string nodeId)
        {
            return tokenBase + "_" + Dialogue.NormalizeId(nodeId);
        }

        private static ConversationSentence.OnConditionDelegate MakeEntryCondition(DialogueMenu menu)
        {
            return delegate
            {
                try
                {
                    DialogueContext context = Dialogue.CreateMenuContext(menu);
                    if (context == null)
                    {
                        return false;
                    }
                    if (menu.Target != null && !menu.Target(context))
                    {
                        return false;
                    }
                    if (menu.Visible != null && !menu.Visible(context))
                    {
                        return false;
                    }
                    return true;
                }
                catch (Exception exception)
                {
                    Dialogue.Error("[dialog] menu entry check failed: " + Dialogue.FullMenuId(menu), exception);
                    return false;
                }
            };
        }

        /// <summary>动态文案与可见条件共用同一个 condition：原版在显示前逐行求值，变量必须在这里写。</summary>
        private static ConversationSentence.OnConditionDelegate MakeOptionCondition(
            DialogueMenu menu,
            DialogueOption option,
            DialogueMenuText text)
        {
            return delegate
            {
                try
                {
                    DialogueContext context = Dialogue.CreateMenuContext(menu);
                    if (context == null)
                    {
                        return false;
                    }
                    if (option.When != null && !option.When(context))
                    {
                        return false;
                    }
                    if (text != null)
                    {
                        text.Publish(option.TextProvider(context));
                    }
                    return true;
                }
                catch (Exception exception)
                {
                    Dialogue.Error("[dialog] menu option check failed: " + Dialogue.FullMenuId(menu), exception);
                    return false;
                }
            };
        }

        private static ConversationSentence.OnConditionDelegate MakeNpcTextCondition(
            DialogueMenu menu,
            DialogueNode node,
            DialogueMenuText text)
        {
            return delegate
            {
                try
                {
                    DialogueContext context = Dialogue.CreateMenuContext(menu);
                    text.Publish(context == null ? string.Empty : node.NpcTextProvider(context));
                    return true;
                }
                catch (Exception exception)
                {
                    Dialogue.Error("[dialog] menu npc text failed: " + Dialogue.FullMenuId(menu), exception);
                    return true;
                }
            };
        }

        private static ConversationSentence.OnClickableConditionDelegate MakeMenuClickable(
            DialogueMenu menu,
            Func<DialogueContext, string> block)
        {
            if (block == null)
            {
                return AlwaysClickable();
            }

            return delegate (out TextObject explanation)
            {
                explanation = null;
                try
                {
                    DialogueContext context = Dialogue.CreateMenuContext(menu);
                    if (context == null)
                    {
                        explanation = new TextObject("{=!}现在没法对话。");
                        return false;
                    }

                    string reason = block(context);
                    if (!string.IsNullOrEmpty(reason))
                    {
                        explanation = new TextObject("{=!}" + reason);
                        return false;
                    }
                    return true;
                }
                catch (Exception exception)
                {
                    Dialogue.Error("[dialog] menu clickable check failed: " + Dialogue.FullMenuId(menu), exception);
                    explanation = new TextObject("{=!}条件求值失败，详见日志。");
                    return false;
                }
            };
        }

        private static ConversationSentence.OnClickableConditionDelegate AlwaysClickable()
        {
            return delegate (out TextObject explanation)
            {
                explanation = null;
                return true;
            };
        }

        private static ConversationSentence.OnConsequenceDelegate MakeOptionEffect(
            DialogueMenu menu,
            DialogueNode node,
            DialogueOption option)
        {
            return delegate
            {
                Dialogue.InvokeMenuEffect(menu, option, node);
            };
        }

        private static ConversationSentence.OnConditionDelegate MakeVisible(DialogueDefinition definition)
        {
            return delegate
            {
                try
                {
                    DialogueContext context = Dialogue.CreateContext(definition);
                    if (context == null)
                    {
                        return false;
                    }
                    if (definition.Target != null && !definition.Target(context))
                    {
                        return false;
                    }
                    if (definition.Visible != null && !definition.Visible(context))
                    {
                        return false;
                    }
                    return true;
                }
                catch (Exception exception)
                {
                    Dialogue.Error("[dialog] visibility check failed: " + Dialogue.FullId(definition), exception);
                    return false;
                }
            };
        }

        private static ConversationSentence.OnConditionDelegate MakeOutcomeVisible(
            DialogueDefinition definition,
            DialogueOutcome outcome)
        {
            return delegate
            {
                try
                {
                    DialogueContext context = Dialogue.CreateContext(definition);
                    if (context == null)
                    {
                        return false;
                    }
                    context.Outcome = outcome;
                    return outcome.When == null || outcome.When(context);
                }
                catch (Exception exception)
                {
                    Dialogue.Error("[dialog] outcome check failed: " + Dialogue.FullId(definition), exception);
                    return false;
                }
            };
        }

        private static ConversationSentence.OnConsequenceDelegate MakeEffect(DialogueDefinition definition)
        {
            return delegate
            {
                Dialogue.InvokeReply(definition);
            };
        }
    }
}
