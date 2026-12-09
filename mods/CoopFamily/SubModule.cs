using System;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopFamily
{
    /// <summary>婚姻必须补丁 DefaultMarriageModel，整模型替换会使 Coop PlayerMarriageModelPatches 失效；生育模型无此补丁可整替换。</summary>
    public class CoopFamilySubModule : MBSubModuleBase
    {
        private static FamilyPregnancyModel _pregnancyModel;
        private static bool _bridgeLogged;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            Log.Init("CoopFamily", Paths.LogFile("CoopFamily.log", "CoopFamily"), false);
            Env.Refresh();
            Session.OnReset("CoopFamily.config", delegate { ReloadConfig("session-reset"); });

            ReloadConfig("OnSubModuleLoad");

            Log.Info("CoopFamily " + VersionString()
                + " | role=" + (Env.IsServer ? "SERVER(authority)" : "CLIENT")
                + " | coop=" + (Env.IsCoopLoaded ? "yes" : "no")
                + " | log=" + (Log.FilePath ?? "<disabled>")
                + " | config=" + (Paths.ConfigFile ?? "<none>"));
            Log.Info("settings: " + Config.Current.Describe());


            bool harmony = HarmonyHost.Available;
            Log.Once(ref _bridgeLogged, "info", "[bridge] 0Harmony=" + (harmony ? "available" : "missing")
                + " | GameInterface=" + (CoopReflect.FindAssembly("GameInterface") != null ? "loaded" : "pending"));

            SyncKernel.Init("coopFamily");
            SpouseSync.Install();
            MarryCommand.Install();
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

                Session.NotifyNewGame("game-start");

                if (!EnsurePregnancyModel())
                {
                    return;
                }

                ReplaceInStarter(starter, typeof(PregnancyModel), _pregnancyModel, "PregnancyModel");

                starter.AddBehavior(new FamilyBehavior());
                Log.Info("FamilyBehavior registered（对话层在 LivingCharacters，这里不再挂 DialogueBehavior）");
            }
            catch (Exception e)
            {
                Log.Error("OnGameStart model injection failed", e);
            }
        }

        public override void OnGameInitializationFinished(Game game)
        {
            base.OnGameInitializationFinished(game);

            // 战役就绪后重读配置（Coop 的 modOptions 这时才是最终值）。
            ReloadConfig("OnGameInitializationFinished");
            Env.Refresh();

            try
            {
                Campaign campaign = Campaign.Current;
                if (campaign == null || campaign.Models == null)
                {
                    return;
                }

                if (!EnsurePregnancyModel())
                {
                    return;
                }

                GameModels models = campaign.Models;
                bool pregnancy = SetModelProperty(models, "PregnancyModel", _pregnancyModel);

                Log.Info("live models: MarriageModel=" + models.MarriageModel.GetType().Name
                    + ", PregnancyModel=" + pregnancy
                    + "(" + models.PregnancyModel.GetType().Name + ")"
                    + " | marryAge=" + models.MarriageModel.MinimumMarriageAgeMale
                    + "/" + models.MarriageModel.MinimumMarriageAgeFemale
                    + " pregDays=" + models.PregnancyModel.PregnancyDurationInDays
                    + " twins=" + models.PregnancyModel.DeliveringTwinsProbability);

                Diagnostics.DumpClanChildStats();
                Diagnostics.DumpPlayerState();

                Diagnostics.DumpPregnancyState("init");
            }
            catch (Exception e)
            {
                Log.Error("OnGameInitializationFinished model binding failed", e);
            }

            InstallPatches();
        }

        private static void InstallPatches()
        {
            // 多配偶 + 抢婚挂 `MarriageAction.Apply`：客户端会被 Coop 拦掉 Apply，挂 ApplyInternal 在客户端永远执行不到。
            PolygamyPatches.Install();

            FamilyMarriagePatches.Install();

            InstantMarriagePatches.Install();

            PolygamySelfTest.RunIfRequested();

            if (!Env.IsClient)
            {
                return;
            }

            // 以下是客户端专属：UI/对话程序集在服务端不存在，必须整体 try/catch，别让缺程序集拖垮服务端加载。
            ClientInstall("MarriageBarterPricePatch.Install", MarriageBarterPricePatch.Install);

            // UI 程序集懒加载；补丁装不上必须每帧重试。
            ClientInstall("ClientEncyclopediaPatch.TryInstall", ClientEncyclopediaPatch.TryInstall);
        }

        private static void ClientInstall(string stage, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Log.Error("client install failed: " + stage, e);
            }
        }

        public override void OnGameEnd(Game game)
        {
            base.OnGameEnd(game);
            Session.NotifyEnded("game-end");
        }

        protected override void OnSubModuleUnloaded()
        {
            base.OnSubModuleUnloaded();
            Session.NotifyEnded("submodule-unloaded");
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);

            try
            {
                SyncKernel.Tick();

                if (Env.IsClient)
                {
                    ClientEncyclopediaPatch.Tick(dt);
                }
            }
            catch (Exception e)
            {
                Log.Error("OnApplicationTick failed", e);
            }
        }

        private static void ReloadConfig(string stage)
        {
            try
            {
                bool loaded;
                Config cfg = Config.Load(out loaded);

                // 客户端读不到自己的 familyRules（队友机器上根本没生成过这份文件，Coop 只同步 modOptions）时用宽松显示默认值，真正判定仍在服务端。
                if (!loaded && Env.IsClient)
                {
                    cfg = Config.CreatePermissiveClientDefaults();
                    cfg.Clamp();
                    Log.Warn("config(" + stage + "): 客户端没有 familyRules，改用宽松显示默认值"
                        + "（real gate 在服务端）");
                }

                Config.Current = cfg;
                Log.Info("config(" + stage + "): "
                    + (loaded ? "from " + Paths.ConfigFile : "built-in defaults"));
            }
            catch (Exception e)
            {
                Log.Error("config reload failed at " + stage, e);
            }
        }

        private static bool EnsurePregnancyModel()
        {
            if (_pregnancyModel != null)
            {
                return true;
            }

            try
            {
                _pregnancyModel = new FamilyPregnancyModel();
                return true;
            }
            catch (Exception e)
            {
                Log.Error("EnsurePregnancyModel failed", e);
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
