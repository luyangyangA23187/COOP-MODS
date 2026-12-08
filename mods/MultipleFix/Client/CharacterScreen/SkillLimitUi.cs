using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using CoopBridge;
using SandBox.GauntletUI;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.CharacterDeveloper;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.MountAndBlade.GauntletUI.Widgets.CharacterDeveloper;
using TaleWorlds.ScreenSystem;

namespace MultipleFix
{
    /// <summary>技能保底提示：复用原版指示器，不依赖 UIExtenderEx prefab。</summary>
    internal static class SkillLimitUi
    {
        private static readonly FieldInfo DeveloperField = typeof(GauntletCharacterDeveloperScreen).GetField(
            "_dataSource", BindingFlags.Instance | BindingFlags.NonPublic);
        private static bool _shapeWarned;

        public static void OnSkillRefreshed(SkillVM skill)
        {
            if (skill == null || !MultipleFixSubModule.Cfg.SkillLimitDisplay
                || MultipleFixSubModule.Cfg.MinimumLearningRate <= 0f)
            {
                return;
            }
            TooltipAppender.Wrap(skill.LearningLimitTooltip, list => AppendLimit(skill, list));
        }

        public static void OnBarLateUpdate(PerkSelectionBarWidget bar)
        {
            if (bar == null || !MultipleFixSubModule.Cfg.SkillLimitDisplay
                || MultipleFixSubModule.Cfg.MinimumLearningRate <= 0f)
            {
                return;
            }

            try
            {
                CharacterDeveloperHeroItemVM heroItem = CurrentHeroItem();
                SkillVM skill = heroItem == null ? null : heroItem.CurrentSkill;
                if (skill == null)
                {
                    return;
                }

                int limit = MinimumRateStart(heroItem, skill);
                int current = Math.Max(bar.Level, bar.FullLearningRateLevel);
                Widget indicator = bar.LearningLimitIndicatorWidget;
                if (indicator == null)
                {
                    return;
                }

                indicator.IsVisible = limit > current;
                if (!indicator.IsVisible || bar.MaxLevel + 25 <= 0)
                {
                    return;
                }

                float scale = bar.Context == null ? 1f : bar.Context.CustomScale;
                if (scale <= 0.01f)
                {
                    scale = 1f;
                }
                float width = bar.Size.X / scale;
                float x = TaleWorlds.Library.MathF.Clamp(
                    limit / (bar.MaxLevel + 25f) * width, 0f, width);
                indicator.PositionXOffset = x - indicator.Size.X / (2f * scale);
            }
            catch (Exception e)
            {
                Log.Once(ref _shapeWarned, "WARN", "[character-ui] 技能保底指示器更新失败：" + e.Message);
            }
        }

        public static int MinimumRateStart(CharacterDeveloperHeroItemVM heroItem, SkillVM skill)
        {
            CharacterAttribute[] attributes = skill.Skill.Attributes;
            int vanilla = TaleWorlds.Library.MathF.Round(Campaign.Current.Models.CharacterDevelopmentModel
                .CalculateLearningLimit(heroItem.CharacterAttributes, skill.CurrentFocusLevel, skill.Skill).ResultNumber);
            if (attributes.Length == 0)
            {
                return vanilla;
            }

            int attributeTotal = 0;
            for (int i = 0; i < attributes.Length; i++)
            {
                attributeTotal += heroItem.CharacterAttributes.GetPropertyValue(attributes[i]);
            }
            int averageBonus = (4 * attributeTotal + attributes.Length - 1) / attributes.Length;
            return vanilla + 10 * skill.CurrentFocusLevel + averageBonus;
        }

        private static List<TooltipProperty> AppendLimit(SkillVM skill, List<TooltipProperty> list)
        {
            CharacterDeveloperHeroItemVM heroItem = PerkContext.HeroItemOf(skill);
            if (heroItem == null || Campaign.Current == null)
            {
                return list;
            }

            list.Add(new TooltipProperty("", string.Empty, 0, false,
                TooltipProperty.TooltipPropertyFlags.DefaultSeperator));
            list.Add(new TooltipProperty("原版学习上限", skill.FullLearningRateLevel.ToString(), 0));
            list.Add(new TooltipProperty("保底效率起点", MinimumRateStart(heroItem, skill).ToString(), 0));
            list.Add(new TooltipProperty("最低学习效率",
                MultipleFixSubModule.Cfg.MinimumLearningRate.ToString("0.##", CultureInfo.InvariantCulture), 0));
            return list;
        }

        private static CharacterDeveloperHeroItemVM CurrentHeroItem()
        {
            GauntletCharacterDeveloperScreen screen = ScreenManager.TopScreen as GauntletCharacterDeveloperScreen;
            if (screen == null || DeveloperField == null)
            {
                return null;
            }
            CharacterDeveloperVM developer = DeveloperField.GetValue(screen) as CharacterDeveloperVM;
            return developer == null ? null : developer.CurrentCharacter;
        }
    }
}
