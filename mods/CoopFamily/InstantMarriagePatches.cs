using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;

namespace CoopFamily
{
    /// <summary>原版 RomanceAuthority.TryValidateMarriage 要求 CoupleAgreedOnMarriage(6)；MarriageBarterable 对非提议方返回 -renown 会灰掉同意并被服务端拒绝。</summary>
    internal static class InstantMarriagePatches
    {
        private static bool _installed;
        private static HarmonyHandle _harmony;

        public static bool Installed
        {
            get { return _installed && _harmony != null; }
        }

        public static void Install()
        {
            if (_installed)
            {
                return;
            }
            _installed = true;

            // 端别门：客户端调 `MarriageAction.Apply` 会被 Coop 的 RomanceActionPatches prefix 吞掉（客户端不发请求），我们补的东西跑不到；
            // 且 TryResolveMarriageContext / TryValidateMarriage 都是服务端解码请求后的入口。客户端连 Harmony 都不创建，避免和服务端的补丁同 ID 打架。
            if (!Env.IsServer)
            {
                Log.Info("[directproposal] 仅服务端生效：客户端改走 marry.request / marry.seize 命令，不装本补丁集");
                return;
            }

            try
            {
                _harmony = HarmonyHost.Create("CoopFamily.directproposal");
            }
            catch (Exception e)
            {
                Log.Error("[directproposal] Harmony 实例创建失败", e);
                return;
            }

            try
            {
                MethodInfo unit = CoopReflect.Method(typeof(MarriageBarterable), "GetUnitValueForFaction");
                MethodInfo unitPrefix = CoopReflect.Method(typeof(InstantMarriagePatches), nameof(UnitValuePrefix));
                if (unit != null && unitPrefix != null && _harmony.Patch(unit, prefix: unitPrefix))
                {
                    Log.Info("[directproposal] patch OK: MarriageBarterable.GetUnitValueForFaction");
                }
            }
            catch (Exception e)
            {
                Log.Error("[directproposal] patch FAILED: GetUnitValueForFaction", e);
            }

            if (CoopReflect.FindAssembly("GameInterface") == null)
            {
                Log.Info("[directproposal] GameInterface 未加载，跳过 TryValidateMarriage");
                return;
            }

            Type romance = CoopReflect.FindType(
                "GameInterface.Services.Heroes.RomanceFlow.RomanceAuthority", "GameInterface");
            MethodInfo validate = romance == null ? null : CoopReflect.Method(romance, "TryValidateMarriage");

            if (validate == null)
            {
                Log.Info("[directproposal] RomanceAuthority.TryValidateMarriage 未找到");
                return;
            }

            try
            {
                MethodInfo validatePrefix = CoopReflect.Method(typeof(InstantMarriagePatches), nameof(ValidateMarriagePrefix));
                if (validatePrefix != null && _harmony.Patch(validate, prefix: validatePrefix))
                {
                    Log.Info("[directproposal] patch OK: RomanceAuthority.TryValidateMarriage");
                }
            }
            catch (Exception e)
            {
                Log.Error("[directproposal] patch FAILED: TryValidateMarriage", e);
            }

            Type barterHandler = CoopReflect.FindType(
                "GameInterface.Services.Barters.Handlers.MarriageBarterHandler", "GameInterface");
            MethodInfo resolveContext = barterHandler == null
                ? null
                : CoopReflect.Method(barterHandler, "TryResolveMarriageContext");

            if (resolveContext == null)
            {
                Log.Info("[directproposal] MarriageBarterHandler.TryResolveMarriageContext 未找到");
                return;
            }

            try
            {
                MethodInfo resolvePrefix = CoopReflect.Method(typeof(InstantMarriagePatches), nameof(ResolveContextPrefix));
                if (resolvePrefix != null && _harmony.Patch(resolveContext, prefix: resolvePrefix))
                {
                    Log.Info("[directproposal] patch OK: MarriageBarterHandler.TryResolveMarriageContext");
                }
            }
            catch (Exception e)
            {
                Log.Error("[directproposal] patch FAILED: TryResolveMarriageContext", e);
            }
        }

        private static bool ResolveContextPrefix(
            Hero playerHero,
            string counterpartyHeroId,
            string heroBeingProposedToId,
            string proposingHeroId,
            ref Hero counterpartyHero,
            ref Hero heroBeingProposedTo,
            ref Hero proposingHero,
            ref string reason,
            ref bool __result)
        {
            try
            {
                Config cfg = Config.Current;
                if (cfg == null || !cfg.EnableDirectProposal || playerHero == null)
                {
                    return true;
                }

                if (!TryResolveHero(counterpartyHeroId, out counterpartyHero)
                    || !TryResolveHero(heroBeingProposedToId, out heroBeingProposedTo)
                    || !TryResolveHero(proposingHeroId, out proposingHero))
                {
                    return true;
                }

                if (!ReferenceEquals(proposingHero, playerHero)
                    || !ReferenceEquals(heroBeingProposedTo, counterpartyHero))
                {
                    return true;
                }

                Hero target = heroBeingProposedTo;
                if (!target.IsAlive || !playerHero.IsAlive)
                {
                    return true;
                }
                if (FamilyRules.IsPlayerHero(target) || target.IsPrisoner)
                {
                    return true;
                }
                if (target.Clan == null || playerHero.Clan == null || target.Clan == playerHero.Clan)
                {
                    return true;
                }
                if (cfg.ShouldApplyRelationGate && playerHero.GetRelation(target) < cfg.MinRelationForMarriage)
                {
                    return true;
                }
                if (Campaign.Current == null || Campaign.Current.Models == null
                    || !Campaign.Current.Models.MarriageModel.IsCoupleSuitableForMarriage(playerHero, target))
                {
                    return true;
                }

                reason = null;
                __result = true;

                Log.Info("[directproposal] context accepted: " + Polygamy.NameOf(playerHero)
                    + " -> " + Polygamy.NameOf(target)
                    + " (relation=" + playerHero.GetRelation(target)
                    + ", targetIsClanLeader=" + (target.Clan.Leader == target) + ")");
                return false;
            }
            catch (Exception e)
            {
                Log.Error("[directproposal] ResolveContextPrefix failed", e);
                return true;
            }
        }

        private static object _objectManager;
        private static MethodInfo _tryGetObjectHero;

        private static bool EnsureObjectManager()
        {
            if (_objectManager != null && _tryGetObjectHero != null)
            {
                return true;
            }

            try
            {
                if (CoopReflect.FindAssembly("GameInterface") == null)
                {
                    return false;
                }

                Type containerType = CoopReflect.FindType("GameInterface.ContainerProvider", "GameInterface");
                Type ifaceType = CoopReflect.FindType("GameInterface.Services.ObjectManager.IObjectManager", "GameInterface");
                if (containerType == null || ifaceType == null)
                {
                    return false;
                }

                MethodInfo tryResolve = null;
                foreach (MethodInfo m in containerType.GetMethods(BindingFlags.Public | BindingFlags.Static))
                {
                    if (m.Name == "TryResolve" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)
                    {
                        tryResolve = m;
                        break;
                    }
                }
                if (tryResolve == null)
                {
                    return false;
                }

                object[] args = new object[] { null };
                if (!(bool)tryResolve.MakeGenericMethod(ifaceType).Invoke(null, args) || args[0] == null)
                {
                    return false;
                }

                _objectManager = args[0];

                foreach (MethodInfo m in ifaceType.GetMethods())
                {
                    if (m.Name != "TryGetObject" || !m.IsGenericMethodDefinition)
                    {
                        continue;
                    }
                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length == 2 && ps[0].ParameterType == typeof(string))
                    {
                        _tryGetObjectHero = m.MakeGenericMethod(typeof(Hero));
                        break;
                    }
                }

                Log.Info("[directproposal] IObjectManager resolved, TryGetObject<Hero>=" + (_tryGetObjectHero != null));
                return _objectManager != null && _tryGetObjectHero != null;
            }
            catch (Exception e)
            {
                Log.Warn("[directproposal] resolve IObjectManager failed: " + e.Message);
                return false;
            }
        }

        private static bool TryResolveHero(string id, out Hero hero)
        {
            hero = null;
            if (string.IsNullOrEmpty(id) || !EnsureObjectManager())
            {
                return false;
            }

            try
            {
                object[] args = new object[] { id, null };
                if (!(bool)_tryGetObjectHero.Invoke(_objectManager, args))
                {
                    return false;
                }
                hero = args[1] as Hero;
                return hero != null;
            }
            catch
            {
                return false;
            }
        }

        private static bool ValidateMarriagePrefix(Hero playerHero, Hero targetHero, ref string reason, ref bool __result)
        {
            try
            {
                Config cfg = Config.Current;
                if (cfg == null || !cfg.EnableDirectProposal)
                {
                    return true;
                }
                if (playerHero == null || targetHero == null || playerHero == targetHero)
                {
                    return true;
                }
                if (!playerHero.IsAlive || !targetHero.IsAlive)
                {
                    return true;
                }
                if (FamilyRules.IsPlayerHero(targetHero))
                {
                    return true; // 玩家↔玩家仍按 Coop 原判定
                }
                if (cfg.ShouldApplyRelationGate && playerHero.GetRelation(targetHero) < cfg.MinRelationForMarriage)
                {
                    return true;
                }

                reason = null;
                __result = true;
                Log.Info("[directproposal] gate open: " + Polygamy.NameOf(playerHero)
                    + " + " + Polygamy.NameOf(targetHero)
                    + " (relation=" + playerHero.GetRelation(targetHero) + ")");
                return false;
            }
            catch (Exception e)
            {
                Log.Error("[directproposal] ValidateMarriagePrefix failed", e);
                return true;
            }
        }

        private static bool UnitValuePrefix(ref int __result)
        {
            Config cfg = Config.Current;
            if (cfg == null || !cfg.EnableDirectProposal || !cfg.InstantMarriageFree)
            {
                return true;
            }
            __result = 0;
            return false;
        }
    }
}