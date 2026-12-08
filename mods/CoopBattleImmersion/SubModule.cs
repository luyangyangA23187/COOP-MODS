using System;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion
{
    /// <summary>
    /// Coop Battle Immersion（战场沉浸）。
    ///
    /// 把 Immersive Battlefields 那套“战场氛围”按 Coop 的约束重写了一遍：
    ///   · 不装原 mod（它的唯一 Harmony 补丁会踩掉 Coop 的口令语音同步）；
    ///   · 氛围不打 Harmony；旗帜持久化仅在 Clan.UpdateBannerColor 加一个只读 postfix；
    ///   · 所有音效都用原版音效库，不自带音频资源；
    ///   · 号角 / 播报 / 呐喊只做本机表现；自动卸马与大旗克隆只在 host 生效，小旗按服务端计划背挂；
    ///   · 增量色板与玩家颜色记录双端始终启用，不受战场氛围总开关影响。
    ///
    /// 基础设施（Log / Paths / Env / Session / Cfg / CoopReflect）全部来自 CoopBridge（源码级编入）。
    /// 配置：CoopData\mod-config.json 的 battleImmersion 段 → ModuleData\immersion_config.txt。
    /// 日志：模块根目录 battle_immersion.log（可用 BATTLEIMMERSION_LOG_DIR 覆盖）。
    /// </summary>
    public class BattleImmersionSubModule : MBSubModuleBase
    {
        internal static Config Cfg = new Config();

        private static bool _sessionHooked;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            try
            {
                // 1) 日志最先就位（后面所有东西都要写日志），日志目录可用 BATTLEIMMERSION_LOG_DIR 分流。
                Log.Init("CoopBattleImmersion", Paths.LogFile("battle_immersion.log", "BATTLEIMMERSION"), false);
                // 崩溃守卫：0xe0434352 这类"只有 WER 没有栈"的退出，靠它把异常原文落盘。
                CrashGuard.Install("CoopBattleImmersion");

                // 2) 端判定 + 会话生命周期：Coop 重连/换存档时把 host 判定缓存清掉。
                Env.Refresh();
                HookSession();

                // 小旗只由 host 选一次目标；服务端保存完整计划，客户端按 Coop Agent GUID 背挂。
                SyncKernel.Init("battleImmersion");
                if (!BannerKillSwitch.Disabled)
                {
                    SmallBannerSync.Install();
                }
                else
                {
                    Log.Info("[banner] 战场旗帜功能已按总闸关闭：不安装小旗同步");
                }

                // 3) 配置：mod-config.json 的 battleImmersion 段优先，缺失时退回 ModuleData 模板。
                bool created;
                Cfg = Config.Load(out created);
                Log.SetDebug(Cfg.DebugLog);
                BattleHostProbe.ForceHost = Cfg.ForceHost;

                Log.Info("CoopBattleImmersion " + VersionString() + " loaded from " + Paths.ModuleRoot
                    + " | side=" + Env.Side
                    + " | config: " + Cfg.Describe()
                    + (created ? " (created default config)" : string.Empty));
            }
            catch (Exception e)
            {
                Log.Error("OnSubModuleLoad 失败: " + e);
            }
        }

        /// <summary>
        /// 登记跨存档必须清掉的静态状态（战场 host 缓存是上一局战场里的对象）。
        /// </summary>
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
            });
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
                PaletteCheck.Reset();
                BannerColorStore.Reset();
            }
            catch (Exception e)
            {
                Log.Error("[banner-color] OnGameEnd 清理失败", e);
            }
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);

            try
            {
                // 服务端仍加载色板和颜色存档行为，但绝不挂本机音画或战场生成行为。
                if (Env.IsServer)
                {
                    Log.Once(ref _serverLogged, "WARN", "服务器端不挂战场沉浸行为（本机音画只在客户端播）");
                    return;
                }

                if (!Cfg.Enabled)
                {
                    return;
                }

                // 这里只按「这场 mission 有没有战斗」筛一层（Combat / 非海战）。
                // 到底是不是野战，等 AfterStart 再判 —— 原因见 MissionEligibility 注释：
                // Coop 野战的部署控制器是 CoopBattleDeploymentMissionController，类型名和原版不一样，
                // 而且在 OnMissionBehaviorInitialize 阶段 mission.Mode 还没定。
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
