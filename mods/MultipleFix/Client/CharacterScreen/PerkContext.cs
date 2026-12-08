using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.CharacterDeveloper;

namespace MultipleFix
{
    /// <summary>从 PerkVM 的原版选择回调取回 SkillVM、英雄项和 Hero。</summary>
    internal static class PerkContext
    {
        private static readonly FieldInfo SelectedCallback = typeof(PerkVM).GetField(
            "_getIsPerkSelected", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo HeroItemField = typeof(SkillVM).GetField(
            "_heroItem", BindingFlags.Instance | BindingFlags.NonPublic);
        private static bool _warned;

        public static SkillVM SkillOf(PerkVM perk)
        {
            try
            {
                Delegate callback = SelectedCallback == null
                    ? null : SelectedCallback.GetValue(perk) as Delegate;
                return callback == null ? null : callback.Target as SkillVM;
            }
            catch
            {
                return null;
            }
        }

        public static CharacterDeveloperHeroItemVM HeroItemOf(SkillVM skill)
        {
            if (skill == null || HeroItemField == null)
            {
                return null;
            }
            try
            {
                return HeroItemField.GetValue(skill) as CharacterDeveloperHeroItemVM;
            }
            catch
            {
                return null;
            }
        }

        public static Hero HeroOf(PerkVM perk)
        {
            CharacterDeveloperHeroItemVM item = HeroItemOf(SkillOf(perk));
            if (item != null)
            {
                return item.Hero;
            }
            Log.Once(ref _warned, "WARN", "[mastery] 无法从 PerkVM 找回英雄，精通按钮在此界面停用");
            return null;
        }

        public static void Refresh(PerkVM perk)
        {
            SkillVM skill = SkillOf(perk);
            if (skill != null)
            {
                skill.RefreshLists();
            }
        }
    }
}
