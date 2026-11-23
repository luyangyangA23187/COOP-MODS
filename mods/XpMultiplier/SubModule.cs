using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace XpMultiplier
{
    public class XpMultiplierSubModule : MBSubModuleBase
    {
        internal static Config Cfg = new Config();

        // 注意：模型实例必须延迟到战役已经存在的时机再创建。
        // DefaultCharacterDevelopmentModel 的构造函数会读 Campaign.Current.Options，
        // 在模块加载阶段 Campaign.Current 还是 null，提前 new 会直接把服务器打崩。
        private static XpGenericXpModel _genericModel;
        private static XpCharacterDevelopmentModel _developmentModel;
        private static XpPartyTrainingModel _trainingModel;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            Log.Init(ModPaths.ModuleRoot);

            bool created;
            Cfg = Config.Load(ModPaths.ConfigFile, out created);

            Log.Info("XpMultiplier " + VersionString() + " loaded from " + ModPaths.ModuleRoot
                + " | config: " + Cfg.Describe()
                + (created ? " (created default config)" : string.Empty));
        }

        protected override void OnGameStart(Game game, IGameStarter starterObject)
        {
            base.OnGameStart(game, starterObject);

            try
            {
                CampaignGameStarter campaignStarter = starterObject as CampaignGameStarter;
                if (campaignStarter == null)
                {
                    return;
                }

                if (!EnsureModels())
                {
                    return;
                }

                ReplaceInStarter(campaignStarter, typeof(GenericXpModel), _genericModel, "GenericXpModel");
                ReplaceInStarter(campaignStarter, typeof(CharacterDevelopmentModel), _developmentModel, "CharacterDevelopmentModel");
                ReplaceInStarter(campaignStarter, typeof(PartyTrainingModel), _trainingModel, "PartyTrainingModel");
            }
            catch (Exception e)
            {
                Log.Error("OnGameStart model injection failed: " + e);
            }
        }

        public override void OnGameInitializationFinished(Game game)
        {
            base.OnGameInitializationFinished(game);

            try
            {
                Campaign campaign = Campaign.Current;
                if (campaign == null)
                {
                    Log.Warn("OnGameInitializationFinished: Campaign.Current is null, skipped.");
                    return;
                }

                GameModels models = campaign.Models;
                if (models == null)
                {
                    Log.Warn("OnGameInitializationFinished: Campaign.Current.Models is null, skipped.");
                    return;
                }

                if (!EnsureModels())
                {
                    return;
                }

                bool generic = SetModelProperty(models, "GenericXpModel", _genericModel);
                bool development = SetModelProperty(models, "CharacterDevelopmentModel", _developmentModel);
                bool training = SetModelProperty(models, "PartyTrainingModel", _trainingModel);

                Log.Info("live models bound: GenericXpModel=" + generic
                    + ", CharacterDevelopmentModel=" + development
                    + ", PartyTrainingModel=" + training
                    + " | " + Cfg.Describe());
            }
            catch (Exception e)
            {
                Log.Error("OnGameInitializationFinished model binding failed: " + e);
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
                    Log.Warn("EnsureModels: Campaign.Current is null, deferring model creation.");
                    return false;
                }

                if (_genericModel == null)
                {
                    _genericModel = new XpGenericXpModel();
                }
                if (_developmentModel == null)
                {
                    _developmentModel = new XpCharacterDevelopmentModel();
                }
                if (_trainingModel == null)
                {
                    _trainingModel = new XpPartyTrainingModel();
                }

                return true;
            }
            catch (Exception e)
            {
                Log.Error("EnsureModels failed: " + e);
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
                Log.Info(label + ": starter model list is not indexable, appended.");
                return;
            }

            for (int i = 0; i < models.Count; i++)
            {
                if (targetModelType.IsInstanceOfType(models[i]))
                {
                    models[i] = replacement;
                    Log.Info(label + ": replaced in place.");
                    return;
                }
            }

            starter.AddModel(replacement);
            Log.Info(label + ": original not found, appended.");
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

        private static string VersionString()
        {
            try
            {
                return typeof(XpMultiplierSubModule).Assembly.GetName().Version.ToString();
            }
            catch
            {
                return "?";
            }
        }
    }
}
