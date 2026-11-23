#if NET6_0_OR_GREATER
using System;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;

namespace CoopFamily
{
    /// <summary>
    /// "直接求婚"服务端补丁：
    ///
    ///   1) Coop RomanceAuthority.TryValidateMarriage —— 原版要求恋爱等级 == CoupleAgreedOnMarriage(6)，
    ///      我们没走追求流程，等级是 Untested。这里改成"好感度达标就放行"。
    ///   2) MarriageBarterable.GetUnitValueForFaction —— 原版对非提议方家族返回 -renown，
    ///      会让 barter 的"同意"按钮变灰、服务端也直接拒。归零后双方都能接受。
    /// </summary>
    internal static class InstantMarriagePatches
    {
        private static bool _installed;
        private static Harmony _harmony;

        public static void Install()
        {
            if (_installed)
            {
                return;
            }
            _installed = true;

            try
            {
                _harmony = HarmonyBridge.CreateHarmony("CoopFamily.directproposal");
            }
            catch (Exception e)
            {
                Log.Error("[directproposal] Harmony 实例创建失败", e);
                return;
            }

            try
            {
                MethodInfo unit = AccessTools.Method(typeof(MarriageBarterable), "GetUnitValueForFaction");
                if (unit != null)
                {
                    _harmony.Patch(unit, prefix: new HarmonyMethod(typeof(InstantMarriagePatches), nameof(UnitValuePrefix)));
                    Log.Info("[directproposal] patch OK: MarriageBarterable.GetUnitValueForFaction");
                }
            }
            catch (Exception e)
            {
                Log.Error("[directproposal] patch FAILED: GetUnitValueForFaction", e);
            }

            Assembly gameInterface = HarmonyBridge.FindLoaded("GameInterface");
            if (gameInterface == null)
            {
                Log.Info("[directproposal] GameInterface 未加载，跳过 TryValidateMarriage");
                return;
            }

            Type romance = gameInterface.GetType(
                "GameInterface.Services.Heroes.RomanceFlow.RomanceAuthority", false);
            MethodInfo validate = romance == null ? null : AccessTools.Method(romance, "TryValidateMarriage");

            if (validate == null)
            {
                Log.Info("[directproposal] RomanceAuthority.TryValidateMarriage 未找到");
                return;
            }

            try
            {
                _harmony.Patch(validate,
                    prefix: new HarmonyMethod(typeof(InstantMarriagePatches), nameof(ValidateMarriagePrefix)));
                Log.Info("[directproposal] patch OK: RomanceAuthority.TryValidateMarriage");
            }
            catch (Exception e)
            {
                Log.Error("[directproposal] patch FAILED: TryValidateMarriage", e);
            }

            // 允许"直接向对话对象本人求婚"（对方不是族长也行）
            Type barterHandler = gameInterface.GetType(
                "GameInterface.Services.Barters.Handlers.MarriageBarterHandler", false);
            MethodInfo resolveContext = barterHandler == null
                ? null
                : AccessTools.Method(barterHandler, "TryResolveMarriageContext");

            if (resolveContext == null)
            {
                Log.Info("[directproposal] MarriageBarterHandler.TryResolveMarriageContext 未找到");
                return;
            }

            try
            {
                _harmony.Patch(resolveContext,
                    prefix: new HarmonyMethod(typeof(InstantMarriagePatches), nameof(ResolveContextPrefix)));
                Log.Info("[directproposal] patch OK: MarriageBarterHandler.TryResolveMarriageContext");
            }
            catch (Exception e)
            {
                Log.Error("[directproposal] patch FAILED: TryResolveMarriageContext", e);
            }
        }

        // ── 把"对话对象本人就是被求婚者"这条路径接管过来 ──────────────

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

                // 只接管"玩家直接向对话对象本人求婚"；替亲属说媒 / 跟族长谈别人 都走原逻辑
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

        // ── 通过 Coop 的 IObjectManager 把 id 还原成 Hero ────────────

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
                Assembly gameInterface = HarmonyBridge.FindLoaded("GameInterface");
                if (gameInterface == null)
                {
                    return false;
                }

                Type containerType = gameInterface.GetType("GameInterface.ContainerProvider", false);
                Type ifaceType = gameInterface.GetType("GameInterface.Services.ObjectManager.IObjectManager", false);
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

        /// <summary>没有追求流程也能过 Coop 的"必须已同意结婚"检查。</summary>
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
                    return true; // 好感度不够：让原版返回自己的理由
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

        /// <summary>聘礼价格归零，免得 AI 因为 -renown 直接拒绝。</summary>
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
#endif
