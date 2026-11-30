using System;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace LivingCharacters
{
    public class LivingCharactersSubModule : MBSubModuleBase
    {
        /// <summary>
        /// 一个「装不上就过一会儿再试」的插槽。
        /// 老实现是每帧把十几个 TryInstall 全调一遍（每帧几十次反射 + 每帧刷一行日志），
        /// 专用服务器上尤其浪费；而失败原因（原版控件程序集还没加载、0Harmony 还没就绪）
        /// 基本上以「秒」为单位变化，每帧重试没有任何意义。
        /// 现在改成：首次失败后 1s/2s/4s/8s/16s/30s… 退避，封顶 30s，进程活着就一直重试。
        /// </summary>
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

            /// <summary>重新武装（会话重建后用：补丁本身不撤，Install 幂等）。</summary>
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

        /// <summary>进程内单调时钟（秒）。不依赖 Time.time / 引擎状态，Tick 一进来就累加。</summary>
        private static float _clock;

        private static readonly List<InstallStep> ClientSteps = new List<InstallStep>();
        private static bool _clientTableBuilt;

        /// <summary>服务端那一条：ServerBootstrap（每 5 秒重试的语义保留，但走统一退避）。</summary>
        private static InstallStep _bootstrap;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            // 第一步必须是日志：后面每一条失败都要能落盘。
            // 默认 <模组目录>\LivingCharacters.log；测试服多开用 LC_LOG_DIR 分流。
            Log.Init("LC", Paths.LogFile("LivingCharacters.log", "LC"), false);

            // 服务端/客户端在**同一个 DLL**里，靠运行时判定分流（编译期不再有 NET6 分支）。
            // Refresh() 要早于任何 Env.IsServer 判断：后面 Config/安装表全按它走。
            Env.Refresh();

            // 会话重建（回主菜单换服 / Coop 重建容器）时统一退订再重订阅。
            // Msg.Reset 不在 Session 里自动调用，必须自己挂。
            Session.OnReset("livingCharacters", OnSessionReset);

            // 同步内核（libs\CoopBridge\Sync 源码级编进本 DLL）：命令回执、文档、心跳全走它，
            // 全仓库只有 CoopSync.SyncEnvelope 一种消息类型，不再有自定义 protobuf 消息。
            // 单机（没装 Coop）时 Tick 空转，命令注册也不会有请求进来。
            // 两个 Install 只注册命令（内部 Env.IsServer 判空返回），因此两端都调也安全。
            SyncKernel.Init("livingCharacters");
            EquipmentServer.Install();
            AppearanceServer.Install();

            // 配置要在日志之后读：解析告警才能落盘。
            Config.Load();
            Log.SetDebug(Config.Current.DebugLog);

            Log.Info("LivingCharacters " + VersionString()
                + " | role=" + (Env.IsServer ? "SERVER" : "CLIENT")
                + " | coop=" + (Env.IsCoopLoaded ? "yes" : "no")
                + " | log=" + (Log.FilePath ?? "<disabled>")
                + " | config=" + (Config.ResolvedPath ?? "<defaults>"));
            Log.Info("settings: " + Config.Current.Describe());

            if (Env.IsServer)
            {
                // 必须在读档之前装：旧存档里的超大条目（长度前缀溢出）只有这个补丁能读回来。
                SaveLoadShim.Install();
            }

            // 这里**不要**主动探测 0Harmony：OnSubModuleLoad 早于 Coop 载入 0Harmony，
            // 而 HarmonyHost.Ensure() 探测失败会永久缓存 _failed，之后补丁永远装不上。
            // 各补丁在 OnGameStart / OnApplicationTick 里通过 HarmonyHost.Create() 懒解析即可。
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

                if (Env.IsServer)
                {
                    starter.AddBehavior(new LivingCharactersBehavior());
                    Log.Info("server behavior registered");
                    return;
                }

                // 2026-11-27 评审修正：原来有 `_loggedClient` 静态标记，同进程第二个战役
                // （回主菜单换服/换档）就再也不注册，本地播报与客户端记忆整块静默消失。
                // `OnGameStart` 本来每战役只调一次，不需要额外的去重标记。
                starter.AddBehavior(new ClientNotifierBehavior());
                Log.Info("client notifier registered");

                // 对话层（求婚等）在这里：统一入口 + 置灰提示。
                // 规则和配置仍在 CoopFamily，通过反射桥 `Dialogue\CoopFamilyBridge.cs` 调用。
                DialogueEntry.Install(starter);

                // 这一刻 `Game.Initialize()` 刚把文本表建好（引擎日志里就是那批 GameText.xsd），
                // 是预热 CampaignUIHelper 最早的窗口。文本表万一还没好，Warmup 自己会跳过。
                // 这里先试一次（失败就给安装表去退避重试）。
                BuildClientTable();
                RunInstallStep(FindClientStep("game-texts-guard"), _clock);
                GameTextsGuard.WarmupCampaignUIHelper();
            }
            catch (Exception e)
            {
                Log.Error("OnGameStart failed", e);
            }
        }

        public override void OnGameInitializationFinished(Game game)
        {
            base.OnGameInitializationFinished(game);

            if (!Env.IsServer)
            {
                return;
            }

            try
            {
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

            // 同步内核每帧一次：收件箱派发（业务回调都在游戏线程）、回执超时、心跳与补代。
            // 双端都要 tick —— 客户端要派发回执，服务端要派发命令。
            SyncKernel.Tick();

            if (Env.IsServer)
            {
                TickServer();
                return;
            }
            TickClient();
        }

        // ---- 服务端 ----

        private static void TickServer()
        {
            // 服务端每帧把排队的事件请求在游戏线程里算好并回包。
            // （物品账本在 Available 判断之前，不依赖 IPC；装备/外观已改走 SyncKernel 命令。）
            IpcBridge.TickServer();

            if (_bootstrap == null || _bootstrap.Done)
            {
                return;
            }
            RunInstallStep(_bootstrap, _clock);
        }

        // ---- 客户端 ----

        /// <summary>
        /// 客户端安装表。顺序即依赖顺序：
        /// 兜底（GameTexts）→ IPC → 百科分区/回落 → 事件列表 → 敌意对话 → 外观 → 装备 → 本地模型。
        /// **服务端根本不建这张表**（Env.IsServer 直接不进本方法）。
        /// </summary>
        private static void BuildClientTable()
        {
            if (_clientTableBuilt)
            {
                return;
            }
            _clientTableBuilt = true;

            // 先装兜底（读档期的 GameTexts 窗口）。
            AddClientStep("game-texts-guard", () => GameTextsGuard.TryInstall());

            AddClientStep("ipc-client", () => IpcBridge.TryInstallClient());

            // 百科分区：区块「还没准备好」（原版控件程序集未加载 / 0Harmony 未就绪）时继续等，
            // 只有「确定装不上」（配置关掉 / 形状对不上）才退回纯文本，避免两者同时显示。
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

            // 「近期事件」默认进原版右侧的事件记录列表（`History`），跟分区是两条独立的补丁。
            AddClientStep("encyclopedia-history", () => EncyclopediaHistoryPatch.TryInstall());

            // 领主对话里那句「我为什么恨他」：原版只有被杀/被侮辱两类来源，我们用记忆层补第三条。
            AddClientStep("enmity-dialogue", () => EnmityDialoguePatch.TryInstall());

            // 家族界面「成员详情」里的「改外观」（客户端捏脸，复用原版 BarberState）。
            AddClientStep("clan-appearance-button", () => ClanAppearanceButton.TryInstall());

            // 捏脸补丁（BodyGeneratorView 前缀 + SaveCurrentCharacter 前缀）与收尾/提交。
            AddClientStep("appearance-editor", () => AppearanceEditor.TryInstall());

            // 队伍界面换装：开界面记现场，关界面把「与现场不同」的英雄用一条 equip.set 提交给服务端
            // （服务端经原版入口写，Coop 自己逐槽广播回客户端）。常规联机里这里多是空操作 ——
            // 客户端槽位写入被 Coop 丢掉，真正落地的是 Coop 那条路。
            AddClientStep("equipment-hook", () => EquipmentHook.TryInstall());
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

            // 安装表：只跑到点的槽（失败按 1s/2s/4s…30s 退避），装好的槽直接跳过。
            for (int i = 0; i < ClientSteps.Count; i++)
            {
                RunInstallStep(ClientSteps[i], _clock);
            }

            // 每帧的活（不进安装表、不参与退避）：这些 Tick 自己内部判「补丁在不在」。
            SafeTick("game-texts-guard", GameTextsGuard.Tick);
            SafeTick("encyclopedia-section", EncyclopediaSectionPatch.Tick);
            SafeTick("appearance-editor", AppearanceEditor.Tick);

            // 外观 / 装备的联机回包由 SyncKernel 在游戏线程直接回调（见 AppearanceSync /
            // EquipmentCommands），客户端不再有额外的状态机要 tick。

            // 工资 / 带兵上限 / 军团影响力这三个「界面会显示的数字」，
            // 客户端也要打同一份补丁，否则显示值和实际扣除对不上。
            SafeTick("local-model", LocalModelPatches.Tick);
        }

        /// <summary>跑一个安装槽一次。成功即封槽；失败按指数退避排下一次。</summary>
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
            // 1s / 2s / 4s / 8s / 16s / 30s / 30s…（BaseDelay * 2^(n-1)，封顶 MaxDelay）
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

        /// <summary>
        /// 会话重建（换服 / Coop 重建容器 / 回主菜单重开）时统一收尾：
        /// 先退订卫星程序集里的消息，再退订 CoopBridge.Msg 的全部订阅，
        /// 最后把 IPC 相关安装槽重新武装（补丁不撤，Install 幂等）。
        /// </summary>
        private static void OnSessionReset()
        {
            try
            {
                IpcBridge.ResetSession();
            }
            catch (Exception e)
            {
                Log.Warn("[session] 重置 IPC 失败：" + e.GetType().Name + ": " + e.Message);
            }

            try
            {
                Msg.Reset();
            }
            catch (Exception e)
            {
                Log.Warn("[session] 退订消息失败：" + e.GetType().Name + ": " + e.Message);
            }

            InstallStep ipc = FindClientStep("ipc-client");
            if (ipc != null)
            {
                ipc.Rearm();
            }
            if (_bootstrap != null && !Env.IsServer)
            {
                _bootstrap = null;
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
                return "0.1.0";
            }
        }
    }
}
