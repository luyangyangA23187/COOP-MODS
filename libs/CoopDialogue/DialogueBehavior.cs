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
                Dialogue.Info("[dialog] session registration done: " + definitions.Count + " definition(s)");
            }
            catch (Exception exception)
            {
                Dialogue.Error("[dialog] session registration failed", exception);
            }
        }

        private static void RegisterDefinition(CampaignGameStarter starter, DialogueDefinition definition)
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
