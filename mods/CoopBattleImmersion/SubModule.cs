using System;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion
{
    /// <summary>氛围不得使用 Harmony 补丁，以免覆盖 Coop 口令语音同步；色板与颜色记录双端始终启用，不受氛围开关影响。</summary>
    public class BattleImmersionSubModule : MBSubModuleBase
    {
        internal static Config Cfg = new Config();

        private static bool _sessionHooked;
        private static bool _combatInstalled;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            try
            {
                Log.Init("CoopBattleImmersion", Paths.LogFile("battle_immersion.log", "BATTLEIMMERSION"), false);
                // 0xe0434352 可能只有 WER 无栈，需 CrashGuard 落异常原文。
                CrashGuard.Install("CoopBattleImmersion");

                // Coop 重连/换存档必须清 host 判定缓存。
                Env.Refresh();
                HookSession();

                SyncKernel.Init("battleImmersion");
                if (!BannerKillSwitch.Disabled)
                {
                    SmallBannerSync.Install();
                }
                else
                {
                    Log.Info("[banner] 战场旗帜功能已按总闸关闭：不安装小旗同步");
                }

                bool created;
                Cfg = Config.Load(out created);
                Log.SetDebug(Cfg.DebugLog);
                BattleHostProbe.ForceHost = Cfg.ForceHost;

                Log.Info("CoopBattleImmersion " + VersionString() + " loaded from " + Paths.ModuleRoot
                    + " | side=" + Env.Side
                    + " | config: " + Cfg.Describe()
                    + (created ? " (created default config)" : string.Empty));

                // 战斗规则补丁要碰 Agent，不能在这里装：此刻动作表（action_sets.xml）还没读，
                // ActionIndexCache 的静态句柄会被固化成 -1，创角/装备界面的人偶会折着躺下。
                // 等 OnApplicationTick 看到动作表就绪再装（见 TickCombatInstall）。
            }
            catch (Exception e)
            {
                Log.Error("OnSubModuleLoad 失败: " + e);
            }
        }

        private static void HookSession()
        {
            if (_sessionHooked)
            {
                return;
            }
            _sessionHooked = true;

            Session.OnReset("coopbattleimmersion", delegate
            {
                BattleHostProbe.Reset();
                PlayerProbe.Invalidate();
                Combat.CombatSetup.OnSessionReset();
            });
        }

        /// <summary>动作表读完（MBAnimation 里有动作码）且 Harmony 就绪后再装战斗规则补丁；返回 false 表示还没就绪。</summary>
        private static bool TickCombatInstall()
        {
            if (MBAnimation.GetNumActionCodes() <= 0)
            {
                return false;
            }

            if (!Env.IsServer && !HarmonyHost.Available)
            {
                return false;
            }

            _combatInstalled = true;
            Log.Info("[combat] 动作表已就绪（" + MBAnimation.GetNumActionCodes() + " 个动作），安装战斗规则补丁");
            Combat.CombatSetup.Install();
            return true;
        }

        protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
        {
            base.OnGameStart(game, gameStarterObject);
            try
            {
                // 旗帜物品随后才由 XML 加载；这里先注册真实存在的零增益效果。
                if (!BannerKillSwitch.Disabled && BannerVisualEffect.EnsureRegistered())
                {
                    Log.Info("[banner] 已注册纯视觉旗帜效果: " + BannerVisualEffect.Id);
                }
            }
            catch (Exception e)
            {
                Log.Error("[banner] 注册纯视觉旗帜效果失败", e);
            }

            try
            {
                CampaignGameStarter starter = gameStarterObject as CampaignGameStarter;
                if (starter == null)
                {
                    return;
                }

                Session.NotifyNewGame("game-start");

                if (!BannerKillSwitch.Disabled && !Env.IsServer && Cfg.BannerEnabled)
                {
                    BannerWeaponVisuals.Install(Cfg);
                }

                BannerColorStore.Reset();
                starter.AddBehavior(new BannerColorBehavior());
                BannerColorPersistence.Install();
                HarmonyHost.Report();
                Log.Info("[banner-color] 战役行为已注册（即时同步仍由 Coop 负责）");
            }
            catch (Exception e)
            {
                Log.Error("[banner-color] OnGameStart 失败", e);
            }
        }

        public override void OnGameInitializationFinished(Game game)
        {
            base.OnGameInitializationFinished(game);
            try
            {
                PaletteCheck.Tick();
            }
            catch (Exception e)
            {
                Log.Error("调色板校验失败", e);
            }
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            try
            {
                if (!_combatInstalled)
                {
                    TickCombatInstall();
                }
            }
            catch (Exception e)
            {
                Log.Error("[combat] 延后安装战斗规则失败", e);
            }

            try
            {
                SyncKernel.Tick();
            }
            catch (Exception e)
            {
                Log.Error("[banner-sync] SyncKernel.Tick 失败", e);
            }

            try
            {
                if (!PaletteCheck.Done)
                {
                    PaletteCheck.Tick();
                }
            }
            catch (Exception e)
            {
                Log.Error("OnApplicationTick 调色板校验失败", e);
                PaletteCheck.GiveUp();
            }
        }

        public override void OnGameEnd(Game game)
        {
            base.OnGameEnd(game);
            try
            {
                Session.NotifyEnded("game-end");
                PaletteCheck.Reset();
                BannerColorStore.Reset();
            }
            catch (Exception e)
            {
                Log.Error("[banner-color] OnGameEnd 清理失败", e);
            }
        }

        protected override void OnSubModuleUnloaded()
        {
            base.OnSubModuleUnloaded();
            Session.NotifyEnded("submodule-unloaded");
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            Combat.CombatSetup.OnMissionBehaviorInitialize(mission);

            try
            {
                if (Env.IsServer)
                {
                    Log.Once(ref _serverLogged, "WARN", "服务器端不挂战场沉浸行为（本机音画只在客户端播）");
                    return;
                }

                if (!Cfg.Enabled)
                {
                    return;
                }

                // 此时 mission.Mode 未定，且 Coop 部署控制器类型名不同；野战判断必须延后到 AfterStart。
                if (mission == null || mission.CombatType != Mission.MissionCombatType.Combat)
                {
                    Log.Debug("跳过非战斗 mission: " + (mission == null ? "<null>" : mission.CombatType.ToString()));
                    return;
                }

                if (mission.IsNavalBattle)
                {
                    Log.Debug("跳过海战 mission: " + mission.SceneName);
                    return;
                }

                mission.AddMissionBehavior(new ImmersionMissionBehavior(Cfg));
                if (BannerKillSwitch.Disabled)
                {
                    Log.Info("[banner] 战场旗帜功能已按总闸关闭：本次不挂旗手行为与渲染探针");
                }
                else if (Cfg.BannerEnabled)
                {
                    mission.AddMissionBehavior(new BannerBearerBehavior(Cfg));
                    Log.Info("[banner] 旗手功能已开启：大旗挑现成士兵，小旗按 GUID 同步背挂");
                }
                Log.Info("[mission] 挂上战场沉浸候选行为: scene=" + mission.SceneName
                    + " | combat=" + mission.CombatType);
            }
            catch (Exception e)
            {
                Log.Error("OnMissionBehaviorInitialize 失败: " + e);
            }
        }

        private static bool _serverLogged;

        private static string VersionString()
        {
            try
            {
                return typeof(BattleImmersionSubModule).Assembly.GetName().Version.ToString();
            }
            catch
            {
                return "?";
            }
        }
    }
}
