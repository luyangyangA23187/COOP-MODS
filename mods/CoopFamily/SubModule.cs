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
    /// <summary>
    /// 模组入口。**客户端与服务端跑同一份 DLL**（netstandard2.0），
    /// 运行时用 <see cref="Env.IsServer"/> 分流：服务端负责权威判定，客户端只负责界面/回放。
    ///
    /// 婚姻规则本身不再替换 MarriageModel 实例，改成补丁挂在原版 DefaultMarriageModel 上
    /// （见 FamilyMarriagePatches：整模型替换会让 Coop 的 PlayerMarriageModelPatches 失效）。
    /// 生育模型仍然整替换，因为 Coop 没有针对它的补丁。
    /// </summary>
    public class CoopFamilySubModule : MBSubModuleBase
    {
        private static FamilyPregnancyModel _pregnancyModel;
        private static bool _bridgeLogged;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            // 日志必须最先初始化：后面的配置读取/补丁安装全部依赖它。
            Log.Init("CoopFamily", Paths.LogFile("CoopFamily.log", "CoopFamily"), false);
            // 角色判定：专用服务器按程序集目录/命令行判定，客户端每次都会重新看 Coop 的标记。
            Env.Refresh();
            Session.OnReset("CoopFamily.config", delegate { ReloadConfig("session-reset"); });

            ReloadConfig("OnSubModuleLoad");

            Log.Info("CoopFamily " + VersionString()
                + " | role=" + (Env.IsServer ? "SERVER(authority)" : "CLIENT")
                + " | coop=" + (Env.IsCoopLoaded ? "yes" : "no")
                + " | log=" + (Log.FilePath ?? "<disabled>")
                + " | config=" + (Paths.ConfigFile ?? "<none>"));
            Log.Info("settings: " + Config.Current.Describe());

            // 对话已搬到 LivingCharacters（那边有统一入口 + 置灰提示）；
            // 这里只留机制：规则判定与 barter 发起走 DialogueApi。

            // 桥接是否可用：启动时打一次（替代原来那个补丁探针 HarmonyProbe）。
            bool harmony = HarmonyHost.Available;
            Log.Once(ref _bridgeLogged, "info", "[bridge] 0Harmony=" + (harmony ? "available" : "missing")
                + " | GameInterface=" + (CoopReflect.FindAssembly("GameInterface") != null ? "loaded" : "pending"));

            // 同步内核：单机自动空转；联机时服务端发布配偶文档、客户端应用文档 + 发求婚命令。
            // Init 可重复调用（Session 重建后 Tick 会自己补），这里只保证启动即就绪。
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

                if (!EnsurePregnancyModel())
                {
                    return;
                }

                // 婚姻模型**不替换**：规则走 FamilyMarriagePatches 的补丁，
                // 否则 Coop 挂在原版类型上的 prefix 会失效。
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

                // 生育诊断：读档后先打一次每个玩家配偶的状态（她在不在聚落、是不是逃亡、
                // 模型给的概率是多少），排"一直不怀孕"时先看这几行。
                Diagnostics.DumpPregnancyState("init");
            }
            catch (Exception e)
            {
                Log.Error("OnGameInitializationFinished model binding failed", e);
            }

            InstallPatches();
        }

        /// <summary>补丁安装：两端都装，内部按 Env.IsServer 决定具体行为。</summary>
        private static void InstallPatches()
        {
            // 多配偶 + 抢婚：挂 MarriageAction.Apply（客户端会被 Coop 拦掉 Apply，
            // 挂 ApplyInternal 在客户端永远执行不到）。
            PolygamyPatches.Install();

            // 婚姻规则：补丁原版 DefaultMarriageModel，不替换实例。
            FamilyMarriagePatches.Install();

            // 快捷求婚：放开恋爱等级、聘礼归零（两端都要装，客户端要能看见 barter）。
            InstantMarriagePatches.Install();

            // 放 CoopData\CoopFamily.selftest 才会跑，正常游戏不会自动跑。
            PolygamySelfTest.RunIfRequested();

            if (!Env.IsClient)
            {
                return;
            }

            // 以下全部是客户端专属：UI/对话程序集在服务端根本不存在，
            // 必须整体 try/catch，别让缺程序集把服务端的模组加载拖垮。
            ClientInstall("ClientPolygamyPatches.Install", ClientPolygamyPatches.Install);

            // 配偶指针不再靠 ClientPolygamyMirror 猜：服务端整份文档 → 客户端 SpouseSync.OnDoc
            // 一个方法里落 _spouse（见 SpouseSync.ApplyEntries），那条路径不需要额外的客户端补丁。

            // 百科里显示正妻 / 妾室（UI 程序集是懒加载的，装不上就每帧重试）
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

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);

            try
            {
                // 单机时 Tick 内部直接空转；联机时它负责心跳/超时/把网络回调派发到游戏线程。
                SyncKernel.Tick();

                // 客户端：待应用的配偶文档（战役还没加载时先缓存的那些）在这里落盘，
                // 百科补丁的延迟重试也靠这里驱动。
                if (Env.IsClient)
                {
                    SpouseSync.Tick(dt);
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

                // 客户端读不到自己的 familyRules（很常见：队友机器上根本没生成过这份文件，
                // 而 Coop 只同步 modOptions）时，用"宽松显示"默认值：
                // 界面按"最宽松"显示，真正的判定仍然在服务端。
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
