using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TaleWorlds.CampaignSystem.ViewModelCollection.CharacterDeveloper;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Core.ViewModelCollection.Selector;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace MultipleFix
{
    /// <summary>
    /// 在现有角色下拉项末尾追加 ●属性/专精、◆待选专长。
    /// 不新增 prefab，也不替换 SelectorVM 泛型，避免破坏 Coop 的界面数据源。
    /// </summary>
    internal static class HeroListMarkers
    {
        private sealed class State
        {
            public readonly List<Row> Rows = new List<Row>();

            public void Dispose()
            {
                for (int i = 0; i < Rows.Count; i++)
                {
                    Rows[i].Dispose();
                }
                Rows.Clear();
            }
        }

        private sealed class Row
        {
            private readonly CharacterDeveloperHeroItemVM _hero;
            private readonly SelectorItemVM _selector;
            private readonly List<SkillVM> _skills = new List<SkillVM>();
            private MBBindingList<SkillVM> _skillList;
            private bool _hooked;

            public Row(CharacterDeveloperHeroItemVM hero, SelectorItemVM selector)
            {
                _hero = hero;
                _selector = selector;
                Hook();
                Refresh();
            }

            public void Dispose()
            {
                if (!_hooked)
                {
                    return;
                }
                _hooked = false;
                _hero.PropertyChangedWithIntValue -= OnHeroInt;
                _hero.PropertyChangedWithValue -= OnHeroValue;
                UnhookSkills();
            }

            private void Hook()
            {
                if (_hooked)
                {
                    return;
                }
                _hooked = true;
                _hero.PropertyChangedWithIntValue += OnHeroInt;
                _hero.PropertyChangedWithValue += OnHeroValue;
                HookSkills();
            }

            private void HookSkills()
            {
                _skillList = _hero.Skills;
                if (_skillList == null)
                {
                    return;
                }
                _skillList.ListChanged += OnSkillList;
                HookSkillItems();
            }

            private void HookSkillItems()
            {
                if (_skillList == null)
                {
                    return;
                }
                for (int i = 0; i < _skillList.Count; i++)
                {
                    HookSkill(_skillList[i]);
                }
            }

            private void HookSkill(SkillVM skill)
            {
                if (skill == null || _skills.Contains(skill))
                {
                    return;
                }
                skill.PropertyChangedWithIntValue += OnSkillInt;
                _skills.Add(skill);
            }

            private void UnhookSkill(SkillVM skill)
            {
                if (skill == null)
                {
                    return;
                }
                skill.PropertyChangedWithIntValue -= OnSkillInt;
                _skills.Remove(skill);
            }

            private void UnhookSkillItems()
            {
                for (int i = 0; i < _skills.Count; i++)
                {
                    _skills[i].PropertyChangedWithIntValue -= OnSkillInt;
                }
                _skills.Clear();
            }

            private void UnhookSkills()
            {
                if (_skillList != null)
                {
                    _skillList.ListChanged -= OnSkillList;
                    _skillList = null;
                }
                UnhookSkillItems();
            }

            private void Refresh()
            {
                int attributes = _hero.UnspentAttributePoints;
                int focuses = _hero.UnspentCharacterPoints;
                int perks = _hero.GetNumberOfUnselectedPerks();
                string text = _hero.HeroNameText ?? string.Empty;
                if (attributes > 0 || focuses > 0)
                {
                    text += "  ●" + attributes + "/" + focuses;
                }
                if (perks > 0)
                {
                    text += "  ◆" + perks;
                }
                _selector.StringItem = text;
                _selector.Hint = new HintViewModel(new TextObject(
                    "● 未分配属性点/专精点；◆ 待选专长数（包含可精通分支）。"));
            }

            private void OnHeroInt(object sender, PropertyChangedWithIntValueEventArgs e)
            {
                if (e.PropertyName == "UnspentAttributePoints" || e.PropertyName == "UnspentCharacterPoints")
                {
                    Refresh();
                }
            }

            private void OnHeroValue(object sender, PropertyChangedWithValueEventArgs e)
            {
                if (e.PropertyName == "Skills")
                {
                    UnhookSkills();
                    HookSkills();
                    Refresh();
                }
            }

            private void OnSkillInt(object sender, PropertyChangedWithIntValueEventArgs e)
            {
                if (e.PropertyName == "NumOfUnopenedPerks")
                {
                    Refresh();
                }
            }

            private void OnSkillList(object sender, ListChangedEventArgs e)
            {
                // MBBindingList 直接遍历其事件处理器列表；在此增删 ListChanged 会抛出
                // Collection was modified，并令整个角色界面初始化中断。只维护技能项订阅。
                if (_skillList == null)
                {
                    return;
                }

                int index = e.NewIndex;
                bool validIndex = index >= 0 && index < _skillList.Count;
                switch (e.ListChangedType)
                {
                    case ListChangedType.ItemAdded:
                        if (validIndex)
                        {
                            HookSkill(_skillList[index]);
                        }
                        break;
                    case ListChangedType.ItemBeforeDeleted:
                        if (validIndex)
                        {
                            UnhookSkill(_skillList[index]);
                        }
                        break;
                    case ListChangedType.Reset:
                    case ListChangedType.ItemChanged:
                        UnhookSkillItems();
                        HookSkillItems();
                        break;
                }
                Refresh();
            }
        }

        private static readonly ConditionalWeakTable<CharacterDeveloperVM, State> States =
            new ConditionalWeakTable<CharacterDeveloperVM, State>();

        public static void OnSelectorRefreshed(CharacterDeveloperVM developer)
        {
            if (developer == null || developer.CharacterList == null
                || developer.CharacterList.ItemList == null || developer.HeroList == null)
            {
                return;
            }

            State state = States.GetValue(developer, _ => new State());
            state.Dispose();
            int count = Math.Min(developer.HeroList.Count, developer.CharacterList.ItemList.Count);
            for (int i = 0; i < count; i++)
            {
                CharacterDeveloperHeroItemVM hero = developer.HeroList[i];
                SelectorItemVM selector = developer.CharacterList.ItemList[i];
                if (hero != null && selector != null)
                {
                    state.Rows.Add(new Row(hero, selector));
                }
            }
        }

        public static void OnFinalize(CharacterDeveloperVM developer)
        {
            State state;
            if (developer != null && States.TryGetValue(developer, out state))
            {
                state.Dispose();
                States.Remove(developer);
            }
        }
    }
}
