using System;
using System.Collections.Generic;
using CoopBridge;
using CoopDialogue;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace MultipleFix
{
    /// <summary>对话树：我有件事跟你谈谈 → 我要你代我征兵 → 国家 → 兵种 → 数量 → 交付。</summary>
    /// <remarks>
    /// 选项文案在每次显示前求值（距离、价格随当前状态变）；魅力不够的档位置灰并给原因，有人正在代招时入口选项也置灰。
    /// 选择结果放静态字段：对话是单线程的，进入时重置，提交后清空。
    /// </remarks>
    internal static class CompanionRecruitDialogue
    {
        private static bool _registered;

        private static string _cultureId;

        private static CharacterObject _troop;

        /// <summary>必须在 OnSessionLaunched 里建树：文化 / 城镇那时才齐。</summary>
        public static void Install(CampaignGameStarter starter)
        {
            if (starter == null || !Env.IsClient)
            {
                return;
            }

            Dialogue.Configure("mf");
            Dialogue.Info = Log.Info;
            Dialogue.Warn = Log.Warn;
            Dialogue.Error = Log.Error;
            Dialogue.MeProvider = delegate { return Hero.MainHero; };

            // MbEvent<T>.AddNonSerializedListener 采用头插法（后加的先执行），所以先挂 Dialogue.Install 再挂 SessionRegistrationBehavior，
            // 确保 OnSessionLaunched 时 SessionRegistrationBehavior 先建树，DialogueBehavior 后读取 Menus。
            Dialogue.Install(starter);
            starter.AddBehavior(new SessionRegistrationBehavior());
        }

        private static void EnsureRegistered()
        {
            if (_registered)
            {
                return;
            }

            try
            {
                Dialogue.Configure("mf");
                Dialogue.Info = Log.Info;
                Dialogue.Warn = Log.Warn;
                Dialogue.Error = Log.Error;
                Dialogue.MeProvider = delegate { return Hero.MainHero; };

                DialogueMenu menu = Dialogue.Menu("companion_recruit");
                menu.Anchors.Add("hero_main_options");
        menu.EntryText = "我有件事和你谈谈。";
                menu.Priority = 210;
                menu.Target = IsFamilyInParty;
                menu.CloseText = "算了，没别的事。";
                menu.BackText = "← 返回";

                BuildStart(menu);
                BuildNation(menu);
                BuildTroop(menu);
                BuildCount(menu);

                DialogueNode done = menu.AddNode("done");
                done.NpcText = "我这就去办，主公在家等着我回来。";

                Dialogue.Register(menu);
                _registered = true;
                Log.Info("[companion] 对话已注册：" + Dialogue.FullMenuId(menu)
                    + " 可派国家=" + CompanionRecruitRules.Choices().Count);
            }
            catch (Exception e)
            {
                Log.Error("[companion] 代征兵对话注册失败", e);
            }
        }

        private static void BuildStart(DialogueMenu menu)
        {
            DialogueNode start = menu.AddNode("start");
            start.PromptText = "什么事，主公？";
            DialogueOption recruit = start.AddOption("我要你代我征兵。", "nation");
            recruit.Priority = 200;
            recruit.Effect = delegate
            {
                _cultureId = null;
                _troop = null;
            };
            recruit.Block = delegate (DialogueContext context)
            {
                if (context == null || context.Me == null)
                {
                    return "现在没法对话";
                }
                return CompanionRecruitRules.BusyReason(PartyIdOf(context.Me), null);
            };
        }

        private static void BuildNation(DialogueMenu menu)
        {
            DialogueNode nation = menu.AddNode("nation");
            nation.PromptText = "要去哪国征兵？";
            nation.BackTo = "start";

            List<CompanionRecruitChoice> choices = CompanionRecruitRules.Choices();
            for (int i = 0; i < choices.Count; i++)
            {
                string cultureId = choices[i].Culture.StringId;
                DialogueOption option = nation.AddOption(
                    delegate (DialogueContext context) { return NationText(context, cultureId); },
                    "troop");
                option.When = null;
                option.Block = delegate { return CompanionRecruitRules.Find(cultureId) == null ? "这个国家找不到了" : null; };
                option.Effect = delegate
                {
                    _cultureId = cultureId;
                    _troop = null;
                };
            }
        }

        private static void BuildTroop(DialogueMenu menu)
        {
            DialogueNode troop = menu.AddNode("troop");
            troop.PromptText = "要招平民兵还是贵族兵？";
            troop.BackTo = "nation";

            DialogueOption common = troop.AddOption(
                delegate (DialogueContext context) { return TroopText(context, false); },
                "count");
            common.Block = delegate { return CommonOfSelection() == null ? "这个国家没有平民兵" : null; };
            common.Priority = 210;
            common.Effect = delegate { _troop = CommonOfSelection(); };

            DialogueOption noble = troop.AddOption(
                delegate (DialogueContext context) { return TroopText(context, true); },
                "count");
            noble.Block = delegate { return NobleOfSelection() == null ? "这个国家没有贵族兵" : null; };
            noble.Priority = 200;
            noble.Effect = delegate { _troop = NobleOfSelection(); };
        }

        private static void BuildCount(DialogueMenu menu)
        {
            DialogueNode count = menu.AddNode("count");
            count.PromptText = "要招多少人？";
            count.BackTo = "troop";

            for (int i = 0; i < CompanionRecruitRules.Amounts.Length; i++)
            {
                int amount = CompanionRecruitRules.Amounts[i];
                DialogueOption option = count.AddOption(
                    delegate (DialogueContext context) { return CountText(context, amount); },
                    "done");
                // 比返回行的 100 高，按列表顺序从 300 递减。
                option.Priority = 300 - i;
                option.When = null;
                option.Block = delegate (DialogueContext context) { return CountBlock(context, amount); };
                option.Effect = delegate (DialogueContext context) { Submit(context, amount); };
            }
        }

        private static void Submit(DialogueContext context, int amount)
        {
            CompanionRecruitChoice choice = SelectedChoice();
            CharacterObject troop = _troop;
            Hero companion = context == null ? null : context.Npc;
            if (choice == null || troop == null || companion == null)
            {
                return;
            }

            Log.Info("[companion] 提交代招：英雄=" + companion.StringId
                + " 国家=" + choice.Culture.StringId + " 兵种=" + troop.StringId + " 数量=" + amount);
            CompanionRecruitClient.Submit(companion, choice, troop, amount);
            _cultureId = null;
            _troop = null;
        }

        private static bool IsFamilyInParty(DialogueContext context)
        {
            if (context == null)
            {
                return false;
            }
            return CompanionRecruitRules.IsPartyFamily(context.Me, context.Npc);
        }

        private static string NationText(DialogueContext context, string cultureId)
        {
            CompanionRecruitChoice choice = CompanionRecruitRules.Find(cultureId);
            if (choice == null)
            {
                return "（这个国家已经找不到了）";
            }

            Hero me = context == null ? null : context.Me;
            int days = CompanionRecruitRules.RoundTripDays(me == null ? null : me.PartyBelongedTo, choice);
            string name = choice.Culture.Name == null ? cultureId : choice.Culture.Name.ToString();
            return name + "（往返 " + days + " 天）";
        }

        private static string TroopText(DialogueContext context, bool noble)
        {
            CompanionRecruitChoice choice = SelectedChoice();
            CharacterObject troop = choice == null ? null : (noble ? choice.Noble : choice.Common);
            if (troop == null)
            {
                return noble ? "贵族兵（这个国家没有）" : "平民兵";
            }

            Hero me = context == null ? null : context.Me;
            int cost = CompanionRecruitRules.UnitCost(troop, me);
            string name = troop.Name == null ? troop.StringId : troop.Name.ToString();
            return (noble ? "贵族兵：" : "平民兵：") + name + "（每人 " + cost + " 第纳尔）";
        }

        private static string CountText(DialogueContext context, int amount)
        {
            Hero me = context == null ? null : context.Me;
            int total = CompanionRecruitRules.TotalCost(_troop, amount, me);
            return amount + " 名（共 " + total + " 第纳尔）";
        }

        private static string CountBlock(DialogueContext context, int amount)
        {
            if (context == null || context.Me == null)
            {
                return "现在没法对话";
            }

            if (_troop == null || SelectedChoice() == null)
            {
                return "先选国家和兵种";
            }

            string busy = CompanionRecruitRules.BusyReason(PartyIdOf(context.Me), null);
            if (busy != null)
            {
                return busy;
            }

            int charm = CompanionRecruitRules.Charm(context.Me);
            if (charm < amount)
            {
                return "魅力不足：需要 " + amount + " 点魅力，你现在 " + charm;
            }

            int total = CompanionRecruitRules.TotalCost(_troop, amount, context.Me);
            int gold = context.Me.Gold;
            if (gold < total)
            {
                return "钱不够：需要 " + total + " 第纳尔，你现在 " + gold;
            }

            return null;
        }

        private static string PartyIdOf(Hero hero)
        {
            try
            {
                return hero == null || hero.PartyBelongedTo == null ? null : hero.PartyBelongedTo.StringId;
            }
            catch
            {
                return null;
            }
        }

        private static CompanionRecruitChoice SelectedChoice()
        {
            return CompanionRecruitRules.Find(_cultureId);
        }

        private static CharacterObject CommonOfSelection()
        {
            CompanionRecruitChoice choice = SelectedChoice();
            return choice == null ? null : choice.Common;
        }

        private static CharacterObject NobleOfSelection()
        {
            CompanionRecruitChoice choice = SelectedChoice();
            return choice == null ? null : choice.Noble;
        }

        /// <summary>会话开始时才建树：注册顺序要早于 CoopDialogue 自己的 DialogueBehavior。</summary>
        internal sealed class SessionRegistrationBehavior : CampaignBehaviorBase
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
                EnsureRegistered();
            }
        }
    }
}
