using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopFamily
{
    public class CoopFamilySubModule : MBSubModuleBase
    {
        private static FamilyMarriageModel _marriageModel;
        private static FamilyPregnancyModel _pregnancyModel;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            Log.Init(CoopConfig.ResolveCoopDataDir());
            // 服务端和本机客户端写同一个 CoopData\CoopFamily.log，必须带角色标记，
            // 否则事后完全分不清某一行是哪一方打的。
            Log.SetRole(CoopEnv.IsServer ? "S" : "C");
            ReloadConfig("OnSubModuleLoad");

            Log.Info("CoopFamily " + VersionString()
                + " | role=" + (CoopEnv.IsServer ? "SERVER(authority)" : "CLIENT")
                + " | coop=" + (CoopEnv.IsCoopPresent ? "yes" : "no")
                + " | log=" + (Log.FilePath ?? "<disabled>")
                + " | config=" + (CoopConfig.ResolvedPath ?? "<built-in defaults>"));
            Log.Info("settings: " + Config.Current.Describe());

            // Harmony 复用实验：把 0Harmony 依赖重定向到 Coop 已加载的那一份
            // （仅 .NET 6 的服务器构建有这一段；客户端 netstandard2.0 构建没有）
#if NET6_0_OR_GREATER
            HarmonyBridge.TryInstall();
#endif
        }

        protected override void OnGameStart(Game game, IGameStarter starterObject)
        {
            base.OnGameStart(game, starterObject);

            try
            {
                CampaignGameStarter starter = starterObject as CampaignGameStarter;
                if (starter == null)
                {
                    return;
                }

                if (!EnsureModels())
                {
                    return;
                }

                ReplaceInStarter(starter, typeof(MarriageModel), _marriageModel, "MarriageModel");
                ReplaceInStarter(starter, typeof(PregnancyModel), _pregnancyModel, "PregnancyModel");

                starter.AddBehavior(new FamilyBehavior());
                starter.AddBehavior(new MarriageDialogBehavior());
                Log.Info("FamilyBehavior + MarriageDialogBehavior registered");
            }
            catch (Exception e)
            {
                Log.Error("OnGameStart model injection failed", e);
            }
        }

        public override void OnGameInitializationFinished(Game game)
        {
            base.OnGameInitializationFinished(game);

            // 战役就绪后重读配置，并把模型绑到活的 GameModels 上（双保险）
            ReloadConfig("OnGameInitializationFinished");

            try
            {
                Campaign campaign = Campaign.Current;
                if (campaign == null || campaign.Models == null)
                {
                    return;
                }

                if (!EnsureModels())
                {
                    return;
                }

                GameModels models = campaign.Models;
                bool marriage = SetModelProperty(models, "MarriageModel", _marriageModel);
                bool pregnancy = SetModelProperty(models, "PregnancyModel", _pregnancyModel);

                Log.Info("live models bound: MarriageModel=" + marriage
                    + "(" + models.MarriageModel.GetType().Name + ")"
                    + ", PregnancyModel=" + pregnancy
                    + "(" + models.PregnancyModel.GetType().Name + ")"
                    + " | marryAge=" + models.MarriageModel.MinimumMarriageAgeMale
                    + "/" + models.MarriageModel.MinimumMarriageAgeFemale
                    + " pregDays=" + models.PregnancyModel.PregnancyDurationInDays
                    + " twins=" + models.PregnancyModel.DeliveringTwinsProbability);

                Diagnostics.DumpClanChildStats();
                Diagnostics.DumpPlayerState();
            }
            catch (Exception e)
            {
                Log.Error("OnGameInitializationFinished model binding failed", e);
            }

#if NET6_0_OR_GREATER
            // 战役就绪后 Coop 的 GameInterface 才加载，这时候补挂 Coop 内部方法的补丁
            HarmonyProbe.InstallLate();

            // 多配偶：挂补丁（配置关着就直接跳过）
            PolygamyPatches.Install();

            // 快捷求婚：服务端放开恋爱等级、聘礼归零
            InstantMarriagePatches.Install();

            // 放 CoopData\CoopFamily.selftest 才会跑
            PolygamySelfTest.RunIfRequested();
#else
            // 客户端：放宽求婚对话里的"玩家必须未婚"条件
            ClientPolygamyPatches.Install();
#endif
        }

        private static void ReloadConfig(string stage)
        {
            try
            {
                Config cfg = new Config();
                bool applied = CoopConfig.TryApply(cfg);

                // 客户端读不到自己的 familyRules（很常见：队友机器上根本没生成过这份文件，
                // 而 Coop 只同步 modOptions）时，用"宽松显示"默认值：
                // 界面按"最宽松"显示，真正的判定仍然在服务端。
                if (!applied && !CoopEnv.IsServer)
                {
                    cfg = Config.CreatePermissiveClientDefaults();
                    Log.Warn("config(" + stage + "): 客户端没有 familyRules，改用宽松显示默认值"
                        + "（real gate 在服务端）");
                }

                cfg.Clamp();
                Config.Current = cfg;

                Log.Info("config(" + stage + "): "
                    + (applied ? "from " + CoopConfig.ResolvedPath : "built-in defaults")
                    + " | " + CoopConfig.DescribeSources());
            }
            catch (Exception e)
            {
                Log.Error("config reload failed at " + stage, e);
            }
        }

        private static bool EnsureModels()
        {
            if (_marriageModel != null && _pregnancyModel != null)
            {
                return true;
            }

            try
            {
                if (_marriageModel == null)
                {
                    _marriageModel = new FamilyMarriageModel();
                }
                if (_pregnancyModel == null)
                {
                    _pregnancyModel = new FamilyPregnancyModel();
                }
                return true;
            }
            catch (Exception e)
            {
                Log.Error("EnsureModels failed", e);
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
                return typeof(CoopFamilySubModule).Assembly.GetName().Version.ToString();
            }
            catch
            {
                return "?";
            }
        }
    }
}
