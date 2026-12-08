using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace MultipleFix
{
    /// <summary>默认关闭的编队伤亡缓存实验；只在 Coop 战斗 host 上跳过重复立即重算。</summary>
    internal sealed class BattleFormationCacheFeature : ModFeature
    {
        public override string Id
        {
            get { return "battle_formation_casualty_cache"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            return Env.IsClient && cfg != null && cfg.BattleFormationCasualtyCache;
        }

        public override bool TryEnable()
        {
            return BattleFormationCache.Install();
        }
    }

    /// <summary>
    /// 原版 OnUnitAddedOrRemoved 会在每次增删单位时重算位置、速度、完整性，并重置三个周期计时器。
    /// 这里只在缓存已初始化且编队仍有至少两个单位时跳过这些立即重算；原版 Formation.Tick
    /// 的周期计时器不被重置，因此会按原有节奏补算。阵型命令、查询失效、单位增删事件和
    /// OnUnitCountChanged 均保留。非 host 或任何异常都执行完整原版方法。
    /// </summary>
    internal static class BattleFormationCache
    {
        private const string HarmonyId = "MultipleFix.BattleFormationCache";

        private static MethodInfo _reapplyFormOrder;
        private static PropertyInfo _postponeCostlyOperations;
        private static FieldInfo _unitCountChanged;
        private static bool _installed;
        private static bool _runtimeFailureLogged;
        private static string _lastError;

        internal static string LastError
        {
            get { return _lastError; }
        }

        internal static bool Install()
        {
            if (_installed)
            {
                return true;
            }

            HarmonyHandle harmony = null;
            try
            {
                MethodInfo target = CoopReflect.Method(typeof(Formation), "OnUnitAddedOrRemoved", Type.EmptyTypes);
                _reapplyFormOrder = CoopReflect.Method(typeof(Formation), "ReapplyFormOrder", Type.EmptyTypes);
                _postponeCostlyOperations = typeof(Formation).GetProperty("PostponeCostlyOperations",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                _unitCountChanged = typeof(Formation).GetField("OnUnitCountChanged",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (target == null || _reapplyFormOrder == null || _postponeCostlyOperations == null
                    || _postponeCostlyOperations.PropertyType != typeof(bool) || _unitCountChanged == null
                    || !typeof(Action<Formation>).IsAssignableFrom(_unitCountChanged.FieldType))
                {
                    throw new MissingMemberException("Formation 的缓存方法、延迟标记或单位数量事件形状不符");
                }

                harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null)
                {
                    _lastError = "0Harmony 不可用";
                    return false;
                }
                if (!harmony.Patch(target, CoopReflect.Method(typeof(BattleFormationCache), "OnUnitAddedOrRemovedPrefix")))
                {
                    harmony.UnpatchAll();
                    _lastError = "OnUnitAddedOrRemoved 补丁安装失败";
                    return false;
                }

                _installed = true;
                _lastError = null;
                Log.Info("[battle-formation-cache] host 编队伤亡缓存已安装：保留命令、查询失效与事件，周期刷新补算统计");
                return true;
            }
            catch (Exception e)
            {
                if (harmony != null)
                {
                    harmony.UnpatchAll();
                }
                _lastError = e.GetBaseException().Message;
                Log.Error("[battle-formation-cache] 安装失败，保持原版刷新: " + _lastError);
                return false;
            }
        }

        private static bool OnUnitAddedOrRemovedPrefix(Formation __instance)
        {
            if (__instance == null)
            {
                return true;
            }

            Action<Formation> changed;
            try
            {
                Team team = __instance.Team;
                Mission mission = team == null ? null : team.Mission;
                if (mission == null || mission.Mode != MissionMode.Battle || mission.IsNavalBattle
                    || __instance.CountOfUnits <= 1 || !BattleAuthority.IsLocalHostForTick(mission))
                {
                    return true;
                }

                Vec2 average = __instance.CachedAveragePosition;
                var median = __instance.CachedMedianPosition;
                if (!average.IsValid || !median.IsValid)
                {
                    return true;
                }

                if (!(bool)_postponeCostlyOperations.GetValue(__instance, null))
                {
                    _reapplyFormOrder.Invoke(__instance, null);
                    FormationQuerySystem formationQuery = __instance.QuerySystem;
                    if (formationQuery != null)
                    {
                        formationQuery.ExpireAfterUnitAddRemove();
                    }
                    TeamQuerySystem teamQuery = team.QuerySystem;
                    if (teamQuery != null)
                    {
                        teamQuery.ExpireAfterUnitAddRemove();
                    }
                }

                changed = _unitCountChanged.GetValue(__instance) as Action<Formation>;
            }
            catch (Exception e)
            {
                Log.Once(ref _runtimeFailureLogged, "WARN",
                    "[battle-formation-cache] 运行期异常，本次退回完整原版刷新: " + e.GetBaseException().Message);
                return true;
            }

            // 事件 subscribers 的异常与原版一样向外传播；不能捕获后再跑原版，否则事件会执行两次。
            if (changed != null)
            {
                changed(__instance);
            }
            return false;
        }
    }
}
