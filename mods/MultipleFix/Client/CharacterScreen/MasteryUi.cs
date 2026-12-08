using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ViewModelCollection.CharacterDeveloper;
using TaleWorlds.Core.ViewModelCollection.Information;

namespace MultipleFix
{
    /// <summary>精通显示与点击入口。这里不写 HeroDeveloper，只发 perk.mastery 命令。</summary>
    internal static class MasteryUi
    {
        private static readonly FieldInfo CurrentStateField = typeof(PerkVM).GetField(
            "_currentState", BindingFlags.Instance | BindingFlags.NonPublic);
        private static bool _stateWarned;

        public static void OnRefreshState(PerkVM vm)
        {
            if (vm == null || vm.Perk == null || vm.Perk.AlternativePerk == null
                || !MultipleFixSubModule.Cfg.MasteryEnable)
            {
                return;
            }

            TooltipAppender.Wrap(vm.Hint, list => AppendRequirement(vm, list));
            Hero hero = PerkContext.HeroOf(vm);
            if (!MasteryRules.IsEligible(hero, vm.Perk))
            {
                return;
            }

            if (CurrentStateField != null)
            {
                CurrentStateField.SetValue(vm, PerkVM.PerkStates.EarnedButNotSelected);
            }
            else
            {
                Log.Once(ref _stateWarned, "WARN", "[mastery] PerkVM._currentState 不存在，待选计数可能不含精通");
            }
            vm.PerkState = (int)PerkVM.PerkStates.EarnedButNotSelected;

            if (MasteryRules.IsAutoAssign(hero))
            {
                MasterySync.Submit(hero, vm.Perk, () => PerkContext.Refresh(vm), true);
            }
        }

        public static bool OnStartSelection(PerkVM vm)
        {
            if (vm == null || !MultipleFixSubModule.Cfg.MasteryEnable)
            {
                return true;
            }
            Hero hero = PerkContext.HeroOf(vm);
            if (!MasteryRules.IsEligible(hero, vm.Perk))
            {
                return true;
            }

            MasterySync.Submit(hero, vm.Perk, () => PerkContext.Refresh(vm));
            return false;
        }

        public static void OnSkillCount(SkillVM skill)
        {
            if (skill == null || skill.Perks == null)
            {
                return;
            }

            // 同一技能等级的两个分支只算一个待选项；同时保留原版的“前阶未选”计数语义。
            HashSet<int> tiers = new HashSet<int>();
            int count = 0;
            for (int i = 0; i < skill.Perks.Count; i++)
            {
                PerkVM perk = skill.Perks[i];
                if (perk == null || perk.Perk == null)
                {
                    continue;
                }
                if ((perk.CurrentState == PerkVM.PerkStates.EarnedButNotSelected
                        || perk.CurrentState == PerkVM.PerkStates.EarnedPreviousPerkNotSelected)
                    && tiers.Add((int)perk.Perk.RequiredSkillValue))
                {
                    count++;
                }
            }
            skill.NumOfUnopenedPerks = count;
        }

        private static List<TooltipProperty> AppendRequirement(PerkVM vm, List<TooltipProperty> list)
        {
            Hero hero = PerkContext.HeroOf(vm);
            if (!MasteryRules.IsEnabledFor(hero) || !MasteryRules.IsCandidate(hero, vm.Perk))
            {
                return list;
            }

            int required = MasteryRules.RequiredLevel(hero, vm.Perk);
            list.Add(new TooltipProperty("精通要求", required.ToString(), 0));
            if (MasteryRules.IsEligible(hero, vm.Perk) && !MasteryRules.IsAutoAssign(hero))
            {
                list.Add(new TooltipProperty("", "点击取得另一分支", 0));
            }
            return list;
        }
    }
}
