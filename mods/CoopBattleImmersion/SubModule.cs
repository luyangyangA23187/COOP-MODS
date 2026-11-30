using System;
using CoopBridge;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion
{
    /// <summary>
    /// Coop Battle Immersion（战场沉浸）。
    ///
    /// 把 Immersive Battlefields 那套“战场氛围”按 Coop 的约束重写了一遍：
    ///   · 不装原 mod（它的唯一 Harmony 补丁会踩掉 Coop 的口令语音同步）；
    ///   · 本模块**零 Harmony 补丁**，只听原版公开事件；
    ///   · 所有音效都用原版音效库，不自带音频资源；
    ///   · 只做表现层（号角 / 播报 / 呐喊），唯一改状态的自动卸马默认关闭且只在 host 生效。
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

                // 2) 端判定 + 会话生命周期：Coop 重连/换存档时把 host 判定缓存清掉。
                Env.Refresh();
                HookSession();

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
            });
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);

            try
            {
                // 本模块 DedicatedServerType=none，正常不会在专用服务器上加载；这里再兜一层：
                // 服务器上没有本机音画，挂上去只会白跑 tick。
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
