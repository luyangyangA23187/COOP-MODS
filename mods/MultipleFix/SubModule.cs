using System;
using System.Collections.Generic;
using System.Text;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace MultipleFix
{
    /// <summary>物品归一与装备防吞是数据安全修复，必须恒开；不引用 Coop 程序集以保证单机可运行。</summary>
    public class MultipleFixSubModule : MBSubModuleBase
    {
        internal static Config Cfg = new Config();

        private static readonly ModFeature[] AllFeatures =
        {
            new ItemIdentityFeature(),
            new XpFeature(),
            new MasteryFeature(),
            new SmithingPartLearningFeature(),
            new CharacterScreenFeature(),
            new ClanPartyInitialTroopsFeature(),
            new ClanRecruitFeature(),
            new SiegeDecisionFeature(),
            new BattleSizeFeature(),
            new BattleAgentBudgetFeature(),
            new BattleAgentQueryCacheFeature(),
            new BattleFormationCacheFeature(),
            new EquipmentProtectionFeature(),
            new EquipmentSyncFeature(),
            new ClanPanelFeature(),
            new CompanionRenameFeature(),
            new DayTimeBattleFeature(),
            new CompanionRecruitFeature()
        };

        private static readonly List<ModFeature> EnabledFeatures = new List<ModFeature>();

        private static readonly List<ModFeature> PendingFeatures = new List<ModFeature>();

        private static int _lastPendingAttemptTick;
        private static bool _sessionHooked;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            try
            {
                Log.Init("MultipleFix", Paths.LogFile("multiple_fix.log", "MULTIPLEFIX"), false);

                // 静态状态一律挂在 Session 上，新存档 / 断线时自动清。
                Env.Refresh();
                HookSession();

                // Watchdog 占了调试器槽，原生崩溃只能由进程内自己转储。
                // 转储要挂 VEH，默认关闭；抓崩溃时设 MULTIPLEFIX_CRASH_DUMP=1。
                if (Env.IsServer && NativeCrashDump.IsEnabled)
                {
                    NativeCrashDump.Install();
                }

                SyncKernel.Init("multipleFix");
                AppearanceServer.Install();
                PerkResetServer.Install();
                EquipmentServer.Install();

                bool created;
                Cfg = Config.Load(out created);
                Log.SetDebug(Cfg.DebugLog);

                EnabledFeatures.Clear();
                PendingFeatures.Clear();
                StringBuilder summary = new StringBuilder();
                foreach (ModFeature feature in AllFeatures)
                {
                    bool enabled = false;
                    bool configured = false;
                    try
                    {
                        configured = feature.IsEnabled(Cfg);
                        enabled = configured && feature.TryEnable();
                    }
                    catch (Exception e)
                    {
                        Log.Error("功能 " + feature.Id + " 启用异常: " + e);
                    }

                    if (enabled)
                    {
                        EnabledFeatures.Add(feature);
                    }
                    else if (configured && feature.WaitsForLateAssembly)
                    {
                        PendingFeatures.Add(feature);
                    }

                    if (summary.Length > 0)
                    {
                        summary.Append(", ");
                    }
                    summary.Append(feature.Id)
                        .Append(enabled ? "=on" : (configured && feature.WaitsForLateAssembly ? "=pending" : "=off"));
                }

                Log.Info("MultipleFix " + VersionString() + " loaded from " + Paths.ModuleRoot
                    + " | config: " + Cfg.Describe()
                    + (created ? " (created default config)" : string.Empty)
                    + " | features: " + summary);
            }
            catch (Exception e)
            {
                Log.Error("OnSubModuleLoad 失败: " + e);
            }
            finally
            {
                HarmonyHost.Report();
            }
        }

        /// <summary>跨存档必须清掉的静态状态：漏掉会把上一局的对象带进下一局。</summary>
        private static void HookSession()
        {
            if (_sessionHooked)
            {
                return;
            }
            _sessionHooked = true;

            Session.OnReset("multiplefix", delegate
            {
                PlayerProbe.Invalidate();
                CoopPlayerClan.Refresh();
                EquipmentProtectionFeature.ResetSession();
                EquipmentHook.ResetSession();
                MasterySync.ResetSession();
                MasteryRules.ResetCache();
                XpFeature.ResetSession();
                ClanPartyInitialTroopsFeature.ResetSession();
                ItemIdentityFeature.ResetSession();
                CompanionRecruitState.Reset();
                CompanionRecruitRules.ResetCache();
                if (Env.IsClient)
                {
                    AppearanceEditor.ResetSession();
                    ClanPanelButtons.ResetSession();
                }
            });
        }

        /// <summary>晚加载程序集需要重试；专用服务器永远等不到 UI，重试必须无副作用。</summary>
        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);

            // 同步内核每帧派发一次（必须在下面的「没有待装功能就 return」之前）。
            try
            {
                SyncKernel.Tick();
            }
            catch (Exception e)
            {
                Log.Error("SyncKernel.Tick 失败: " + e);
            }

            // 必须早于 pending 的提前返回与 500ms 限流：装备真实槽位守恒不依赖是否还有功能在等安装。
            for (int i = 0; i < EnabledFeatures.Count; i++)
            {
                ModFeature feature = EnabledFeatures[i];
                try
                {
                    feature.OnApplicationTick();
                }
                catch (Exception e)
                {
                    Log.Error("功能 " + feature.Id + " 的 OnApplicationTick 失败: " + e);
                }
            }

            if (PendingFeatures.Count == 0)
            {
                return;
            }

            int now = Environment.TickCount;
            if (unchecked(now - _lastPendingAttemptTick) < 500)
            {
                return;
            }
            _lastPendingAttemptTick = now;

            try
            {
                for (int i = PendingFeatures.Count - 1; i >= 0; i--)
                {
                    ModFeature feature = PendingFeatures[i];
                    bool enabled;
                    try
                    {
                        enabled = feature.TryEnable();
                    }
                    catch (Exception e)
                    {
                        Log.Error("功能 " + feature.Id + " 延迟启用异常: " + e);
                        PendingFeatures.RemoveAt(i);
                        continue;
                    }

                    if (!enabled)
                    {
                        continue;
                    }

                    PendingFeatures.RemoveAt(i);
                    EnabledFeatures.Add(feature);
                    Log.Info("[late-install] " + feature.Id + " 已启用（依赖的程序集到位）");
                }
            }
            catch (Exception e)
            {
                Log.Error("OnApplicationTick 延迟启用失败: " + e);
            }
        }

        /// <summary>原生容量只能在初始主菜单设置；客户端不看 GameNetwork.IsMultiplayer（Coop 不是原生多人会话）。</summary>
        protected override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            base.OnBeforeInitialModuleScreenSetAsRoot();
            try
            {
                BattleNative.InitializeFromMenu();
            }
            catch (Exception e)
            {
                Log.Error("[battle-native] 初始主菜单扩容异常: " + e);
            }
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            try
            {
                if (Env.IsServer || Cfg == null || !Cfg.BattleHorseCleanup || mission == null
                    || mission.CombatType != Mission.MissionCombatType.Combat || mission.IsNavalBattle)
                {
                    return;
                }

                mission.AddMissionBehavior(new BattleHorseCleanupLogic(Cfg.BattleHorseCleanupDelaySeconds));
                Log.Info("[battle-horses] 已挂载无人马清理候选行为：闲置延迟="
                    + Cfg.BattleHorseCleanupDelaySeconds.ToString("0.#") + " 秒；等待 host 判定");
            }
            catch (Exception e)
            {
                Log.Error("[battle-horses] 战场行为挂载失败: " + e);
            }

            try
            {
                // Coop 的联机战斗在 OnMissionBehaviorInitialize 时 MissionTeamAIType 还未就绪（IsFieldBattle/IsSiegeBattle 常为 false），
                // 按 Combat 且排除对话场景挂载，保证进场后 Scene.TimeOfDay 能钉到 12:00。
                bool isConversation = mission != null && !string.IsNullOrEmpty(mission.SceneName)
                    && mission.SceneName.StartsWith("conversation_", StringComparison.OrdinalIgnoreCase);
                if (!Env.IsServer && Cfg != null && Cfg.BattleDayTime && mission != null
                    && mission.CombatType == Mission.MissionCombatType.Combat
                    && !isConversation)
                {
                    mission.AddMissionBehavior(new DayTimeBattleLogic());
                    Log.Info("[daybattle] 已挂载白天战场（场景=" + (mission.SceneName ?? "<null>") + "，时间固定 12:00）");
                }
            }
            catch (Exception e)
            {
                Log.Error("[daybattle] 战场行为挂载失败: " + e);
            }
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

                Session.NotifyNewGame("game-start");

                // 战役启动时 GameInterface 一定已经加载，重新解析「玩家家族」判定。
                PlayerProbe.Invalidate();
                CoopPlayerClan.Refresh();

                foreach (ModFeature feature in EnabledFeatures)
                {
                    try
                    {
                        feature.OnGameStart(campaignStarter);
                    }
                    catch (Exception e)
                    {
                        Log.Error("功能 " + feature.Id + " 的 OnGameStart 失败: " + e);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("OnGameStart 失败: " + e);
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
                    Log.Warn("OnGameInitializationFinished: Campaign.Current 为 null，跳过");
                    return;
                }

                foreach (ModFeature feature in EnabledFeatures)
                {
                    try
                    {
                        feature.OnGameInitializationFinished(campaign);
                    }
                    catch (Exception e)
                    {
                        Log.Error("功能 " + feature.Id + " 的 OnGameInitializationFinished 失败: " + e);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("OnGameInitializationFinished 失败: " + e);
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

        internal static bool IsFeatureEnabled(string id)
        {
            for (int i = 0; i < EnabledFeatures.Count; i++)
            {
                if (string.Equals(EnabledFeatures[i].Id, id, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static string VersionString()
        {
            try
            {
                return typeof(MultipleFixSubModule).Assembly.GetName().Version.ToString();
            }
            catch
            {
                return "?";
            }
        }
    }
}
