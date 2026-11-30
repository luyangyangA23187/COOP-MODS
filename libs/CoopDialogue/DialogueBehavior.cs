using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.Localization;

namespace CoopDialogue
{
    /// <summary>
    /// 把一个 CampaignBehavior 挂到战役上，在 OnSessionLaunched 时把已注册的定义
    /// 翻译成 ConversationManager 的对话行。
    ///
    /// 为什么用 AddPlayerLine/AddDialogLine 而不是 DialogFlow：这两个 API 是
    /// CoopFamily 现有求婚对话已经实测跑通的形态，先保持一致，降低迁移风险。
    /// </summary>
    internal sealed class DialogueBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
        }

        public override void SyncData(IDataStore dataStore)
        {
            // 无自有状态：对话定义都在代码里，条件实时计算。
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
                // 玩家点击 → 直接执行效果 → 关窗口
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

        /// <summary>
        /// 「可见但置灰」那条路（对应 <see cref="DialogueDefinition.Block"/>）：
        /// 返回 false 时原版把这一行渲染成禁用项，鼠标悬停时把 explanation 当 tooltip 弹出来
        /// （`ConversationSentence.HintText` → `ConversationItemVM.OptionHint`，prefab 本来就有 HintWidget）。
        ///
        /// **永远返回委托，不返回 null**：每条 <c>AddPlayerLine</c> 都显式带一个可点条件，
        /// 没有声明 Block 的定义走恒真分支（行为与不传完全一致）。这样「置灰」这条 UX 通道
        /// 不会因为某条定义少写一个参数而整条消失，也和 `selftest-lcwire` 的断言（可点条件个数
        /// == 选项个数）一致。
        /// </summary>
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
