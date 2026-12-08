using System;
using System.Collections.Generic;
using System.Reflection;
using AffixLoot.Models;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.TournamentGames;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

namespace AffixLoot
{
    /// <summary>
    /// 词缀战利品。
    ///
    /// 设计原则（与工作区其它模组一致）：
    ///   · 双端同一份 netstandard2.0 DLL；服务端权威，客户端只做显示；
    ///   · 词缀 ItemModifier 全部来自构建期生成的静态 XML，运行时绝不 new ItemModifier；
    ///   · 公共基础设施（日志/配置/路径/反射/Harmony）一律用 libs\CoopBridge，模组内不再自建；
    ///   · 任何功能失败只写日志，绝不让游戏或服务器起不来。
    /// </summary>
    public class AffixLootSubModule : MBSubModuleBase
    {
        internal static Config Cfg = new Config();

        private static HarmonyHandle _harmony;
        private bool _patchesInstalled;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            // 日志最前面：后面任何一步炸了都要能看到。
            try
            {
                Log.Init("AffixLoot", Paths.LogFile("affix_loot.log", "AFFIXLOOT"), false);
                // 崩溃守卫：0xe0434352 这类"只有 WER 没有栈"的退出，靠它把异常原文落盘。
                CrashGuard.Install("AffixLoot");
                Env.Refresh();

                // 同步内核：Init 只在加载期调一次（可重复调），业务回调由 Tick 在游戏线程派发。
                SyncKernel.Init("affixLoot");
                EnchantSync.Install();
            }
            catch (Exception e)
            {
                Log.Error("日志初始化失败: " + e);
            }

            try
            {
                // 断线重连后 Coop 的容器会重建，玩家判定缓存/反射句柄都得作废。
                Session.OnReset("AffixLoot", OnSessionReset);

                // 兜底配置文件：mod-config.json 里没有 affixLoot 段时退回 ModuleData\affix_config.txt。
                Config.SaveDefaultIfMissing(ModPaths.ConfigFile);
                // 注意：字段名也叫 Cfg，直接用 `Cfg.Load` 会解析成 Config 实例 → 必须写全名
                Cfg = Config.Load(global::CoopBridge.Cfg.Load("affixLoot", ModPaths.ConfigFile));
                Log.SetDebug(Cfg.DebugLog);

                AffixCatalog.Load(ModPaths.DefsFile);
                // 把「玩家附魔旗的词缀」接到 CBI 造旗那条路上（跨模组只走 CoopBridge 的委托，不互相引用）。
                BannerAffixSource.Install();

                Log.Info("AffixLoot " + VersionString() + " loaded from " + Paths.ModuleRoot
                    + " | side=" + Env.Side + "(" + Env.Mark + ") coop=" + Env.IsCoopLoaded
                    + " | config: " + Cfg.Describe()
                    + " | 词缀: " + (AffixCatalog.Loaded
                        ? AffixCatalog.AffixCount + " 条/" + RarityTable.Count + " 档，物品组 " + AffixCatalog.KnownGroupCount
                        : "加载失败(" + AffixCatalog.LoadError + ")"));
            }
            catch (Exception e)
            {
                Log.Error("OnSubModuleLoad 失败: " + e);
            }
        }

        protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
        {
            base.OnGameStart(game, gameStarterObject);

            try
            {
                CampaignGameStarter starter = gameStarterObject as CampaignGameStarter;
                if (starter == null)
                {
                    return;
                }

                Session.NotifyNewGame("game-start");
                PlayerScope.Refresh();
                AffixTotals.Invalidate();

                if (Cfg.MarketEnabled)
                {
                    starter.AddBehavior(new MarketAffixBehavior());
                }
                if (Cfg.BattleEnabled)
                {
                    starter.AddBehavior(new BattleLootBehavior());
                }
                if (Cfg.CraftEnabled)
                {
                    starter.AddBehavior(new CraftingAffixBehavior());
                }
                if (Cfg.EnchantEnabled)
                {
                    starter.AddBehavior(new EnchantBehavior());
                }

                InstallPatches();

                if (Cfg.CampaignModelsEnabled)
                {
                    AddCampaignModels(starter);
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
                AffixTotals.Invalidate();
                PlayerScope.Refresh();
                Log.Info("[game] 战役已初始化，词缀表 " + AffixCatalog.AffixCount + " 条，缓存 modifier "
                    + AffixCatalog.CachedModifierCount + " 个，同步=" + (SyncKernel.Available ? "可用" : "不可用(等待 Coop)")
                    + " side=" + Env.Side);
                AffixCatalog.ProbeRuntime();
                OsaCompatibility.ProbeRuntime();
            }
            catch (Exception e)
            {
                Log.Error("OnGameInitializationFinished 失败: " + e);
            }
        }

        /// <summary>每帧驱动同步内核：心跳、超时、命令派发（单机自动空转，不产生开销）。</summary>
        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);

            try
            {
                SyncKernel.Tick();
            }
            catch (Exception e)
            {
                Log.Error("[sync] 内核 Tick 失败: " + e);
            }
        }

        public override void OnGameEnd(Game game)
        {
            base.OnGameEnd(game);

            try
            {
                Session.NotifyEnded("game-end");
            }
            catch (Exception e)
            {
                Log.Error("OnGameEnd 失败: " + e);
            }
        }

        protected override void OnSubModuleUnloaded()
        {
            base.OnSubModuleUnloaded();

            try
            {
                Session.NotifyEnded("submodule-unloaded");
            }
            catch (Exception e)
            {
                Log.Error("OnSubModuleUnloaded 失败: " + e);
            }
        }

        /// <summary>会话重置（Coop 断线重连会重建容器）：只清缓存，不碰配置。</summary>
        private static void OnSessionReset()
        {
            try
            {
                PlayerScope.Refresh();
                AffixTotals.Invalidate();
            }
            catch (Exception e)
            {
                Log.Error("[session] 重置失败: " + e);
            }
        }

        private void InstallPatches()
        {
            if (_patchesInstalled)
            {
                return;
            }

            try
            {
                if (!HarmonyHost.Ensure())
                {
                    HarmonyHost.Report();
                    Log.Warn("[patch] Harmony 不可用，竞技场/敌人装备/UI 相关补丁全部跳过");
                    return;
                }

                _harmony = HarmonyHost.Create("AffixLoot");
                if (_harmony == null)
                {
                    Log.Warn("[patch] HarmonyHost.Create 返回空，竞技场/敌人装备/UI 相关补丁全部跳过");
                    return;
                }

                _patchesInstalled = true;

                if (Cfg.ArenaEnabled)
                {
                    InstallArenaPatch();
                }
                if (Cfg.EnemyEquipmentEnabled)
                {
                    InstallEnemyEquipmentPatch();
                }

                // 客户端才有的染色/tooltip：同一份 DLL 编进来，服务端跑这段只会被 Env.IsClient 挡掉。
                if (Env.IsClient)
                {
                    InstallClientPatches();
                }
            }
            catch (Exception e)
            {
                Log.Error("[patch] 安装补丁失败: " + e);
            }
        }

        private void InstallClientPatches()
        {
            if (Cfg.TooltipEnabled)
            {
                try
                {
                    Client.ItemDescriptionPatch.Install(_harmony);
                }
                catch (Exception e)
                {
                    Log.Error("[patch] 物品描述补丁失败: " + e);
                }

                try
                {
                    Client.ItemStatBonusPatch.Install(_harmony);
                }
                catch (Exception e)
                {
                    Log.Error("[patch] tooltip 数值补丁失败: " + e);
                }
            }

            if (Cfg.NameColorEnabled)
            {
                try
                {
                    Client.ItemNameColorPatch.Install(_harmony);
                }
                catch (Exception e)
                {
                    Log.Error("[patch] 物品名染色补丁失败: " + e);
                }
            }
        }

        private void InstallArenaPatch()
        {
            try
            {
                MethodInfo target = typeof(TournamentManager).GetMethod(
                    "GivePrizeToWinner",
                    BindingFlags.Instance | BindingFlags.Public,
                    null,
                    new[] { typeof(TournamentGame), typeof(Hero), typeof(bool) },
                    null);
                if (target == null)
                {
                    Log.Warn("[patch] 找不到 TournamentManager.GivePrizeToWinner，竞技场奖品词缀跳过");
                    return;
                }

                MethodInfo prefix = typeof(ArenaPrizePatch).GetMethod("Prefix", BindingFlags.Static | BindingFlags.Public);
                if (prefix != null && _harmony.Patch(target, prefix: prefix))
                {
                    Log.Info("[patch] 竞技场奖品词缀已挂上");
                }
                else
                {
                    Log.Warn("[patch] 竞技场奖品词缀挂载失败");
                }
            }
            catch (Exception e)
            {
                Log.Error("[patch] 竞技场补丁失败: " + e.Message);
            }
        }

        private void InstallEnemyEquipmentPatch()
        {
            try
            {
                MethodInfo target = typeof(Mission).GetMethod(
                    "SpawnAgent",
                    BindingFlags.Instance | BindingFlags.Public,
                    null,
                    new[] { typeof(AgentBuildData), typeof(bool) },
                    null);
                if (target == null)
                {
                    Log.Warn("[patch] 找不到 Mission.SpawnAgent，敌人装备词缀跳过");
                    return;
                }

                MethodInfo prefix = typeof(EnemyEquipmentPatch).GetMethod("Prefix", BindingFlags.Static | BindingFlags.Public);
                if (prefix != null && _harmony.Patch(target, prefix: prefix))
                {
                    Log.Info("[patch] 敌人装备词缀已挂上");
                }
                else
                {
                    Log.Warn("[patch] 敌人装备词缀挂载失败");
                }
            }
            catch (Exception e)
            {
                Log.Error("[patch] 敌人装备补丁失败: " + e.Message);
            }
        }

        private static void AddCampaignModels(CampaignGameStarter starter)
        {
            int installed = 0;
            installed += ReplaceModel<PartySizeLimitModel>(starter, new AffixPartySizeLimitModel());
            installed += ReplaceModel<PartySpeedModel>(starter, new AffixPartySpeedModel());
            installed += ReplaceModel<PartyWageModel>(starter, new AffixPartyWageModel());
            installed += ReplaceModel<PartyMoraleModel>(starter, new AffixPartyMoraleModel());
            installed += ReplaceModel<PartyHealingModel>(starter, new AffixPartyHealingModel());
            installed += ReplaceModel<MobilePartyFoodConsumptionModel>(starter, new AffixFoodConsumptionModel());
            installed += ReplaceModel<InventoryCapacityModel>(starter, new AffixInventoryCapacityModel());
            installed += ReplaceModel<MapVisibilityModel>(starter, new AffixMapVisibilityModel());
            installed += ReplaceModel<CharacterStatsModel>(starter, new AffixCharacterStatsModel());
            installed += ReplaceModel<CombatXpModel>(starter, new AffixCombatXpModel());
            installed += ReplaceModel<PrisonerRecruitmentCalculationModel>(starter, new AffixPrisonerRecruitmentModel());
            installed += ReplaceModel<SiegeEventModel>(starter, new AffixSiegeEventModel());
            installed += ReplaceModel<BattleRewardModel>(starter, new AffixBattleRewardModel());
            installed += WrapModel<AgentStatCalculateModel>(starter,
                delegate(AgentStatCalculateModel previous) { return new AffixAgentStatCalculateModel(previous); });
            installed += WrapModel<AgentApplyDamageModel>(starter,
                delegate(AgentApplyDamageModel previous) { return new AffixAgentApplyDamageModel(previous); });
            Log.Info("[model] 战役数值模型已装 " + installed + " 个（队伍上限/移速/工资/士气/治疗/食物/负重/"
                + "视野/生命上限/战斗经验/招降/攻城/战利品/编队光环×2）");
        }

        /// <summary>在 starter 的模型列表里原地替换同类模型；找不到就追加。</summary>
        private static int ReplaceModel<TBase>(CampaignGameStarter starter, GameModel replacement) where TBase : GameModel
        {
            try
            {
                IList<GameModel> models = starter.Models as IList<GameModel>;
                if (models == null)
                {
                    starter.AddModel(replacement);
                    return 1;
                }

                for (int i = 0; i < models.Count; i++)
                {
                    GameModel model = models[i];
                    if (model != null && model is TBase && !ReferenceEquals(model, replacement))
                    {
                        if (model.GetType().Namespace != null && model.GetType().Namespace.StartsWith("AffixLoot", StringComparison.Ordinal))
                        {
                            // 已经是我们自己的模型（重复注入），不要套娃
                            return 0;
                        }
                        models[i] = replacement;
                        return 1;
                    }
                }

                starter.AddModel(replacement);
                return 1;
            }
            catch (Exception e)
            {
                Log.Error("[model] 替换 " + typeof(TBase).Name + " 失败: " + e.Message);
                return 0;
            }
        }

        /// <summary>
        /// 在 starter 模型列表末尾"追加"一个包装类，让它包住原版实例。
        /// 为什么是追加而不是替换：GameModelsManager.GetGameModel&lt;T&gt; 从列表末尾往前找，
        /// 后加的那个才是实际生效的那个；原版留在链尾，包装类每个方法再转调它。
        /// 这样既不用改原版文件，也不用 Harmony 去补 in / ref 参数的方法。
        /// </summary>
        private static int WrapModel<TBase>(CampaignGameStarter starter, Func<TBase, GameModel> factory) where TBase : GameModel
        {
            try
            {
                TBase previous = starter.GetModel<TBase>();
                if (previous == null)
                {
                    Log.Warn("[model] 找不到 " + typeof(TBase).Name + "，编队光环模型未装");
                    return 0;
                }
                string ns = previous.GetType().Namespace;
                if (!string.IsNullOrEmpty(ns) && ns.StartsWith("AffixLoot", StringComparison.Ordinal))
                {
                    // 已经是我们自己的包装类（重复注入），不要套娃
                    return 0;
                }

                starter.AddModel(factory(previous));
                return 1;
            }
            catch (Exception e)
            {
                Log.Error("[model] 追加 " + typeof(TBase).Name + " 包装类失败: " + e.Message);
                return 0;
            }
        }

        private static string VersionString()
        {
            try
            {
                return typeof(AffixLootSubModule).Assembly.GetName().Version.ToString();
            }
            catch
            {
                return "?";
            }
        }
    }
}
