using System;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Core;

namespace MultipleFix
{
    /// <summary>
    /// 经验倍率：替换 GenericXpModel / CharacterDevelopmentModel / PartyTrainingModel。
    ///
    /// 这里走的是「替换模型」而不是 Harmony 补丁：模型替换在单机和 Coop 里都改过、
    /// 且失败时游戏仍能正常跑（只是倍率不生效），比补丁安全。
    /// </summary>
    internal sealed class XpFeature : ModFeature
    {
        // 注意：模型实例必须延迟到战役已经存在的时机再创建。
        // DefaultCharacterDevelopmentModel 的构造函数会读 Campaign.Current.Options，
        // 在模块加载阶段 Campaign.Current 还是 null，提前 new 会直接把服务器打崩。
        private static FixGenericXpModel _genericModel;
        private static FixCharacterDevelopmentModel _developmentModel;
        private static FixPartyTrainingModel _trainingModel;

        public override string Id
        {
            get { return "xp"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            if (cfg == null)
            {
                return false;
            }

            return cfg.SkillXpMultiplier != 1f
                || cfg.TroopXpMultiplier != 1f
                || cfg.LevelSpeedMultiplier != 1f
                || cfg.MinimumLearningRate > 0f;
        }

        public override bool TryEnable()
        {
            Log.Info("[xp] 经验倍率已启用（模型替换），模型实例将在战役启动时创建");
            return true;
        }

        public override void OnGameStart(CampaignGameStarter starter)
        {
            if (starter == null)
            {
                return;
            }

            try
            {
                if (!EnsureModels())
                {
                    return;
                }

                ReplaceInStarter(starter, typeof(GenericXpModel), _genericModel, "GenericXpModel");
                ReplaceInStarter(starter, typeof(CharacterDevelopmentModel), _developmentModel, "CharacterDevelopmentModel");
                ReplaceInStarter(starter, typeof(PartyTrainingModel), _trainingModel, "PartyTrainingModel");
            }
            catch (Exception e)
            {
                Log.Error("[xp] OnGameStart 模型注入失败: " + e);
            }
        }

        public override void OnGameInitializationFinished(Campaign campaign)
        {
            if (campaign == null)
            {
                return;
            }

            try
            {
                GameModels models = campaign.Models;
                if (models == null)
                {
                    Log.Warn("[xp] campaign.Models 为 null，跳过模型绑定");
                    return;
                }

                if (!EnsureModels())
                {
                    return;
                }

                bool generic = SetModelProperty(models, "GenericXpModel", _genericModel);
                bool development = SetModelProperty(models, "CharacterDevelopmentModel", _developmentModel);
                bool training = SetModelProperty(models, "PartyTrainingModel", _trainingModel);

                Log.Info("[xp] live models bound: GenericXpModel=" + generic
                    + ", CharacterDevelopmentModel=" + development
                    + ", PartyTrainingModel=" + training);
            }
            catch (Exception e)
            {
                Log.Error("[xp] 模型绑定失败: " + e);
            }
        }

        private static bool EnsureModels()
        {
            if (_genericModel != null && _developmentModel != null && _trainingModel != null)
            {
                return true;
            }

            try
            {
                if (Campaign.Current == null)
                {
                    Log.Warn("[xp] Campaign.Current 为 null，推迟创建模型");
                    return false;
                }

                if (_genericModel == null)
                {
                    _genericModel = new FixGenericXpModel();
                }
                if (_developmentModel == null)
                {
                    _developmentModel = new FixCharacterDevelopmentModel();
                }
                if (_trainingModel == null)
                {
                    _trainingModel = new FixPartyTrainingModel();
                }

                return true;
            }
            catch (Exception e)
            {
                Log.Error("[xp] 创建模型失败: " + e);
                return false;
            }
        }

        private static void ReplaceInStarter(
            CampaignGameStarter starter,
            Type targetModelType,
            GameModel replacement,
            string label)
        {
            IList<GameModel> models = starter.Models as IList<GameModel>;
            if (models == null)
            {
                starter.AddModel(replacement);
                Log.Info("[xp] " + label + ": 模型列表不可索引，已追加");
                return;
            }

            for (int i = 0; i < models.Count; i++)
            {
                if (targetModelType.IsInstanceOfType(models[i]))
                {
                    models[i] = replacement;
                    Log.Info("[xp] " + label + ": 已原地替换");
                    return;
                }
            }

            starter.AddModel(replacement);
            Log.Info("[xp] " + label + ": 没找到原模型，已追加");
        }

        private static bool SetModelProperty(GameModels models, string propertyName, GameModel value)
        {
            PropertyInfo property = typeof(GameModels).GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            if (property == null || !property.PropertyType.IsInstanceOfType(value))
            {
                return false;
            }

            MethodInfo setter = property.GetSetMethod(true);
            if (setter == null)
            {
                return false;
            }

            setter.Invoke(models, new object[] { value });
            return true;
        }
    }
}
