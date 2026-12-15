using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace LivingCharacters
{
    public class LivingCharactersSubModule : MBSubModuleBase
    {
        private sealed class InstallStep
        {
            public readonly string Name;
            public readonly Func<bool> Try;
            public readonly float BaseDelay;
            public readonly float MaxDelay;

            public bool Done;
            public int Failures;
            public float NextAt;
            public bool Warned;

            public InstallStep(string name, Func<bool> tryInstall, float baseDelay, float maxDelay)
            {
                Name = name;
                Try = tryInstall;
                BaseDelay = baseDelay;
                MaxDelay = maxDelay;
            }

            /// <summary>会话重建后重新武装；Harmony 补丁不撤，Install 必须幂等。</summary>
            public void Rearm()
            {
                Done = false;
                Failures = 0;
                NextAt = 0f;
            }
        }

        private const float ClientBaseDelay = 1f;
        private const float ServerBaseDelay = 5f;
        private const float MaxDelay = 30f;

        /// <summary>使用进程单调时钟，不能依赖 Time.time 或引擎状态。</summary>
        private static float _clock;

        private static readonly List<InstallStep> ClientSteps = new List<InstallStep>();
        private static bool _clientTableBuilt;

        private static InstallStep _bootstrap;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            // 第一步必须是日志：后面每一条失败都要能落盘。默认 <模组目录>\LivingCharacters.log；测试服多开用 LC_LOG_DIR 分流。
            Log.Init("LC", Paths.LogFile("LivingCharacters.log", "LC"), false);

            // 服务端/客户端同 DLL，必须运行时判定端。
            // Refresh() 要早于任何 Env.IsServer 判断：后面 Config/安装表全按它走。
            Env.Refresh();

            // 会话重建（回主菜单换服 / Coop 重建容器）时统一退订再重订阅；`Session.ResetAll` 不直接退订，同步层在自己的重置回调里清订阅。
            Session.OnReset("livingCharacters", OnSessionReset);


            // 配置要在日志之后读：解析告警才能落盘。
            Config.Load();
            Log.SetDebug(Config.Current.DebugLog);

            Log.Info("LivingCharacters " + VersionString()
                + " | role=" + (Env.IsServer ? "SERVER" : "CLIENT")
                + " | coop=" + (Env.IsCoopLoaded ? "yes" : "no")
                + " | log=" + (Log.FilePath ?? "<disabled>")
                + " | config=" + (Config.ResolvedPath ?? "<defaults>"));
            Log.Info("settings: " + Config.Current.Describe());

            // 这里不要主动探测 0Harmony：`OnSubModuleLoad` 早于 Coop 载入 0Harmony。各补丁在 `OnGameStart` / `OnApplicationTick` 里通过 `HarmonyHost.Create()` 懒解析即可；
            // 程序集尚未加载会继续重试，只有 API 形状不兼容才永久停用。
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
                LcQuests.Install(starter);

                if (Env.IsServer)
                {
                    starter.AddBehavior(new LivingCharactersBehavior());
                    Log.Info("server behavior registered");
                    return;
                }

                // OnGameStart 每战役都会调用；不能用静态「已记录」标记去重，否则同进程换服/换档后播报与本地记忆失效。
                starter.AddBehavior(new ClientNotifierBehavior());
                Log.Info("client notifier registered");

                DialogueEntry.Install(starter);

                // Game.Initialize 刚建文本表，这是最早安全预热窗口；失败交给安装槽退避重试。
                BuildClientTable();
                RunInstallStep(FindClientStep("game-texts-guard"), _clock);
                GameTextsGuard.WarmupCampaignUIHelper();
            }
            catch (Exception e)
            {
                Log.Error("OnGameStart failed", e);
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

        public override void OnGameInitializationFinished(Game game)
        {
            base.OnGameInitializationFinished(game);

            try
            {
                if (!Env.IsServer)
                {
                    return;
                }

                _bootstrap = new InstallStep("server-bootstrap", () =>
                {
                    ServerBootstrap.TryInstall();
                    return ServerBootstrap.Installed;
                }, ServerBaseDelay, MaxDelay);
                RunInstallStep(_bootstrap, _clock);
            }
            catch (Exception e)
            {
                Log.Error("OnGameInitializationFinished failed", e);
            }
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);

            _clock += dt;

            if (Env.IsServer)
            {
                TickServer();
                return;
            }
            TickClient();
        }


        private static void TickServer()
        {
            // 请求在游戏线程处理；物品账本只走文件，必须在同步层可用性判断前执行。
            LcSync.TickServer();
            LcQuests.Tick();

            if (_bootstrap != null && !_bootstrap.Done)
            {
                RunInstallStep(_bootstrap, _clock);
            }
        }


        private static void BuildClientTable()
        {
            if (_clientTableBuilt)
            {
                return;
            }
            _clientTableBuilt = true;

            // GameTexts 兜底必须先于其它客户端补丁安装。
            AddClientStep("game-texts-guard", () => GameTextsGuard.TryInstall());

            AddClientStep("sync-client", () => LcSync.TryInstallClient());

            // 程序集/Harmony 未就绪必须继续等；只有配置关闭或 API 形状不符才回落纯文本，避免双份 UI。
            AddClientStep("encyclopedia-section", () =>
            {
                if (EncyclopediaSectionPatch.TryInstall())
                {
                    return true;
                }
                if (EncyclopediaSectionPatch.Failed)
                {
                    EncyclopediaPatch.TryInstall();
                    return true;
                }
                return false;
            });

            AddClientStep("encyclopedia-history", () => EncyclopediaHistoryPatch.TryInstall());

            AddClientStep("enmity-dialogue", () => EnmityDialoguePatch.TryInstall());

            AddClientStep("decision-ui", () => DecisionUiPatch.TryInstall());

        }

        private static void AddClientStep(string name, Func<bool> tryInstall)
        {
            ClientSteps.Add(new InstallStep(name, tryInstall, ClientBaseDelay, MaxDelay));
        }

        private static InstallStep FindClientStep(string name)
        {
            for (int i = 0; i < ClientSteps.Count; i++)
            {
                if (ClientSteps[i].Name == name)
                {
                    return ClientSteps[i];
                }
            }
            return null;
        }

        private static void TickClient()
        {
            BuildClientTable();

            for (int i = 0; i < ClientSteps.Count; i++)
            {
                RunInstallStep(ClientSteps[i], _clock);
            }

            bool personalityChanged = LcSync.TickClient();
            LcQuests.Tick();
            ClientNotifierBehavior.TickServerActions();
            if (personalityChanged)
            {
                SafeTick("personality-seed-refresh", EncyclopediaSectionPatch.RefreshPersonality);
            }

            SafeTick("game-texts-guard", GameTextsGuard.Tick);
            SafeTick("encyclopedia-section", EncyclopediaSectionPatch.Tick);


            SafeTick("local-model", LocalModelPatches.Tick);
        }

        private static void RunInstallStep(InstallStep step, float now)
        {
            if (step == null || step.Done || now < step.NextAt)
            {
                return;
            }

            bool ok;
            try
            {
                ok = step.Try();
            }
            catch (Exception e)
            {
                Log.Error("[install] " + step.Name + " 抛异常", e);
                ok = false;
            }

            if (ok)
            {
                step.Done = true;
                Log.Info("[install] " + step.Name + " 已装好（第 " + (step.Failures + 1) + " 次尝试）");
                return;
            }

            step.Failures++;
            double ms = step.BaseDelay * Math.Pow(2, step.Failures - 1);
            float delay = ms > step.MaxDelay ? step.MaxDelay : (float)ms;
            step.NextAt = now + delay;
            if (!step.Warned)
            {
                step.Warned = true;
                Log.Warn("[install] " + step.Name + " 还没装好，" + delay.ToString("0.#") + "s 后重试");
            }
            else
            {
                Log.Debug("[install] " + step.Name + " 第 " + step.Failures + " 次未成功，"
                    + delay.ToString("0.#") + "s 后重试");
            }
        }

        private static void SafeTick(string name, Action tick)
        {
            try
            {
                tick();
            }
            catch (Exception e)
            {
                Log.Error("[tick] " + name + " 失败", e);
            }
        }

        /// <summary>会话重建必须先退订卫星与 CoopBridge.Msg，再重武装各安装槽；Harmony 补丁不撤。</summary>
        private static void OnSessionReset()
        {
            Situation.Reset();
            // 服务端读档时恢复的世界状态要跨会话保留，否则整局卡在 world=pending；客户端仍等服务端快照。
            if (Env.IsServer)
            {
                PersonalityState.ResetSessionForServer();
            }
            else
            {
                PersonalityState.ResetSession();
            }
            PersonalityDrivePatch.ResetSession();
            ThirdPartyIntervention.ResetSession();
            WorldInitiative.Clear();
            SettlementGovernance.Clear();
            NaturalRelations.Clear();
            PersonalityHooks.ResetSession();
            LocalModelPatches.ResetSession();

            try
            {
                LcSync.ResetSession();
            }
            catch (Exception e)
            {
                Log.Warn("[session] 重置同步层失败：" + e.GetType().Name + ": " + e.Message);
            }

            try
            {
                Msg.Reset();
            }
            catch (Exception e)
            {
                Log.Warn("[session] 退订消息失败：" + e.GetType().Name + ": " + e.Message);
            }

            if (_bootstrap != null)
            {
                _bootstrap.Rearm();
            }
            for (int i = 0; i < ClientSteps.Count; i++)
            {
                ClientSteps[i].Rearm();
            }
        }

        private static string VersionString()
        {
            try
            {
                return Assembly.GetExecutingAssembly().GetName().Version.ToString();
            }
            catch
            {
                return "0.1.1";
            }
        }
    }
}
