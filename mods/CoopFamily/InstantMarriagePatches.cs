using System;
using System.Reflection;
using CoopBridge;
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
        private static HarmonyHandle _harmony;

        /// <summary>
        /// true = 这一端（服务端）真的走过安装流程。客户端因为端别门被跳过，保持 false；
        /// 离线自检用它核对"客户端没有重装服务端那套补丁"。
        /// </summary>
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

            // 端别门：这套补丁只在**服务端**有意义。
            //   · 客户端调 MarriageAction.Apply 会被 Coop 的 RomanceActionPatches prefix 直接吞掉
            //     （RomanceActionPatches.cs:55-64，客户端不发请求），我们补的东西永远跑不到；
            //   · MarriageBarterHandler.TryResolveMarriageContext / RomanceAuthority.TryValidateMarriage
            //     都是服务端解码请求后的入口。
            // 客户端改走 marry.request / marry.seize 命令（MarryCommand），不再自己落地婚姻；
            // 所以客户端连 Harmony 都不创建，避免和服务端的补丁同 ID 打架。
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

            // 允许"直接向对话对象本人求婚"（对方不是族长也行）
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