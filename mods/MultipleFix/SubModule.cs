using System;
using System.Collections.Generic;
using System.Text;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace MultipleFix
{
    /// <summary>
    /// Multiple Fix —— 一组彼此独立、各有开关的修 bug / 改行为小功能。
    ///
    /// 设计原则：
    ///   · 每个功能一个开关，改配置就能单独关闭，关掉的代码路径不执行；
    ///   · 功能内部失败只写日志，绝不让游戏或服务器起不来；
    ///   · 不碰 Coop 的代码与程序集，只挂游戏自己的 API / Harmony 点。
    ///
    /// 基础设施全部来自 CoopBridge（源码级编入）：Log / Paths / Env / CoopReflect /
    /// HarmonyHost / PlayerProbe / Cfg / Session。本模组不再自带任何一份。
    /// </summary>
    public class MultipleFixSubModule : MBSubModuleBase
    {
        internal static Config Cfg = new Config();

        private static readonly ModFeature[] AllFeatures =
        {
            new ItemIdentityFeature(),
            new XpFeature(),
            new ClanRecruitFeature(),
            new PlayerClanNoGarrisonDonateFeature(),
            new NpcNoConscriptPlayerPartiesFeature(),
            new MercenaryArmyFeature(),
            new SiegeDecisionFeature(),
            new BattleSizeFeature(),
            new EquipTraceFeature()
        };

        private static readonly List<ModFeature> EnabledFeatures = new List<ModFeature>();

        /// <summary>配置里开着、但依赖的程序集还没加载完的功能；OnApplicationTick 里定时重试。</summary>
        private static readonly List<ModFeature> PendingFeatures = new List<ModFeature>();

        private static int _lastPendingAttemptTick;
        private static bool _sessionHooked;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            try
            {
                // 1) 日志最先就位（后面所有东西都要写日志），日志目录可用 MULTIPLEFIX_LOG_DIR 分流。
                Log.Init("MultipleFix", Paths.LogFile("multiple_fix.log", "MULTIPLEFIX"), false);

                // 2) 端判定 + 会话生命周期。静态状态一律挂在 Session 上，新存档 / 断线时自动清。
                Env.Refresh();
                HookSession();

                // 3) 配置：mod-config.json 的 multipleFix 段优先，缺失时退回 ModuleData\fix_config.txt。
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
                // 补丁成败汇总（成功 N / 失败 M）。放在 finally 里，前面抛了也能看到装了几条。
                HarmonyHost.Report();
            }
        }

        /// <summary>
        /// 登记跨存档必须清掉的静态状态。Coop 会重连 / 换存档，</summary>
        /// 漏掉就会把上一局的对象带进下一局（CoopBridge 的审计结论）。
        /// </summary>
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
                MercenaryArmyFeature.RestorePending();
            });
        }

        /// <summary>
        /// 有的功能依赖比本模块更晚加载的程序集（客户端 UI 的 ViewModelCollection）。
        /// 这里每 0.5 秒重试一次，装上了就移进 EnabledFeatures；专用服务器永远等不到，
        /// 只是每 0.5 秒比一次程序集名，没有副作用。
        /// </summary>
        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);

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
