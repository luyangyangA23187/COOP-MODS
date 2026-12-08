using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace CoopFamily
{
    /// <summary>必须挂公开 MarriageAction.Apply：Coop 客户端 prefix 返回 false 会跳过 ApplyInternal，但 postfix 仍执行；指针必须裸写。</summary>
    internal static class PolygamyPatches
    {
        private static bool _installed;
        private static HarmonyHandle _harmony;
        private static Hero _pendingPreviousWife;
        private static Hero _pendingDisplacedHusband;
        private static Hero _pendingAnchor;

        public static int LastExHusbandRelationDelta;

        public static bool Installed
        {
            get { return _installed; }
        }

        public static void Install()
        {
            if (_installed)
            {
                return;
            }
            _installed = true;

            if (!Polygamy.Enabled)
            {
                Log.Info("[polygamy] allowMultipleSpouses=false，不安装补丁");
                return;
            }

            // 整个模型建立在反射写 `Hero._spouse` / `_exSpouses` 上；字段名对不上就直接不启用，别留「装上了但状态修一半」的半成品。
            if (!Polygamy.ProbeFields())
            {
                Log.Error("[polygamy] Hero._spouse / _exSpouses 字段解析失败，多配偶不启用");
                return;
            }

            try
            {
                _harmony = HarmonyHost.Create("CoopFamily.polygamy");
            }
            catch (Exception e)
            {
                Log.Error("[polygamy] Harmony 实例创建失败", e);
                return;
            }

            PatchVanilla();
            PatchCoop();
            HarmonyHost.Report();
        }

        private static void PatchVanilla()
        {
            try
            {
                MethodInfo getSpouse = CoopReflect.Method(typeof(Hero), "get_Spouse");
                MethodInfo gate = CoopReflect.Method(typeof(PolygamyPatches), nameof(SpouseGatePrefix));
                if (getSpouse != null && gate != null)
                {
                    _harmony.Patch(getSpouse, prefix: gate);
                    Log.Info("[polygamy] patch OK: Hero.get_Spouse");
                }
                else
                {
                    Log.Error("[polygamy] patch FAILED: Hero.get_Spouse（getter=" + (getSpouse != null) + "）");
                }
            }
            catch (Exception e)
            {
                Log.Error("[polygamy] patch FAILED: Hero.get_Spouse", e);
            }

            try
            {
                MethodInfo apply = CoopReflect.Method(typeof(MarriageAction), "Apply");
                MethodInfo before = CoopReflect.Method(typeof(PolygamyPatches), nameof(BeforeMarriagePrefix));
                MethodInfo after = CoopReflect.Method(typeof(PolygamyPatches), nameof(AfterMarriagePostfix));
                if (apply != null && before != null && after != null)
                {
                    _harmony.Patch(apply, prefix: before, postfix: after);
                    Log.Info("[polygamy] patch OK: MarriageAction.Apply");
                }
                else
                {
                    Log.Error("[polygamy] patch FAILED: MarriageAction.Apply（target=" + (apply != null)
                        + " prefix=" + (before != null) + " postfix=" + (after != null) + "）");
                }
            }
            catch (Exception e)
            {
                Log.Error("[polygamy] patch FAILED: MarriageAction.Apply", e);
            }
        }

        private static void PatchCoop()
        {
            if (CoopReflect.FindAssembly("GameInterface") == null)
            {
                Log.Info("[polygamy] GameInterface 未加载，Coop 内部补丁跳过");
                return;
            }

            Type romanceAuthority = CoopReflect.FindType(
                "GameInterface.Services.Heroes.RomanceFlow.RomanceAuthority", "GameInterface");
            if (romanceAuthority != null)
            {
                PatchCoopMethod(romanceAuthority, "TryValidatePair",
                    nameof(CoopValidatePairPrefix), null);
            }
            else
            {
                Log.Info("[polygamy] RomanceAuthority 类型未找到");
            }

            Type barterHandler = CoopReflect.FindType(
                "GameInterface.Services.Barters.Handlers.MarriageBarterHandler", "GameInterface");
            if (barterHandler != null)
            {
                PatchCoopMethod(barterHandler, "TryResolveMarriageContext",
                    nameof(GateInPrefix), nameof(GateFinally));
            }
            else
            {
                Log.Info("[polygamy] MarriageBarterHandler 类型未找到");
            }
        }

        private static void PatchCoopMethod(Type type, string name, string prefix, string finalizer)
        {
            try
            {
                MethodInfo target = CoopReflect.Method(type, name);
                if (target == null)
                {
                    Log.Info("[polygamy] " + type.Name + "." + name + ": NOT FOUND");
                    return;
                }

                MethodInfo prefixMethod = prefix == null
                    ? null
                    : CoopReflect.Method(typeof(PolygamyPatches), prefix);
                MethodInfo finalizerMethod = finalizer == null
                    ? null
                    : CoopReflect.Method(typeof(PolygamyPatches), finalizer);

                if (prefixMethod == null && finalizerMethod == null)
                {
                    return;
                }

                _harmony.Patch(target, prefix: prefixMethod, finalizer: finalizerMethod);
                Log.Info("[polygamy] patch OK: " + type.Name + "." + name);
            }
            catch (Exception e)
            {
                Log.Error("[polygamy] patch FAILED: " + type.Name + "." + name, e);
            }
        }

        /// <summary>压栈期间所有英雄的配偶都读作 null，这样 Coop 那句「双方 Spouse 都必须为 null」才会通过（多配偶和抢婚都靠它）。</summary>
        private static bool SpouseGatePrefix(Hero __instance, ref Hero __result)
        {
            if (!Polygamy.Enabled || Polygamy.GateDepth <= 0 || __instance == null)
            {
                return true;
            }
            __result = null;
            return false;
        }

        private static bool CoopValidatePairPrefix(
            Hero playerHero, Hero targetHero, ref string reason, ref bool __result)
        {
            if (!Polygamy.ShouldBypassUnmarriedCheck(playerHero, targetHero)
                && !Polygamy.ShouldBypassUnmarriedCheck(targetHero, playerHero))
            {
                return true;
            }

            reason = null;
            __result = true;
            return false;
        }

        private static void GateInPrefix()
        {
            Polygamy.EnterGate();
        }

        private static Exception GateFinally(Exception __exception)
        {
            Polygamy.ExitGate();
            return __exception;
        }

        /// <summary>MarriageAction 给 firstHero.Spouse 赋值会清掉旧正妻反向指针；postfix 前必须先快照。</summary>
        private static void BeforeMarriagePrefix(Hero firstHero, Hero secondHero)
        {
            _pendingPreviousWife = null;
            _pendingDisplacedHusband = null;
            _pendingAnchor = null;
            try
            {
                if (!Polygamy.Enabled)
                {
                    return;
                }

                Hero anchor = Polygamy.ChooseAnchor(firstHero, secondHero);
                if (anchor == null)
                {
                    return;
                }

                _pendingAnchor = anchor;

                Hero other = ReferenceEquals(anchor, firstHero) ? secondHero : firstHero;
                Hero current = Polygamy.GetSpouseRaw(anchor);

                // 只有「活着 + 仍双向指着锚点」的才算正妻：指向已改嫁/已死的旧指针时不能把她抢回来。
                if (current != null && current.IsAlive && current != firstHero && current != secondHero
                    && ReferenceEquals(Polygamy.GetSpouseRaw(current), anchor))
                {
                    _pendingPreviousWife = current;
                    Log.Info("[polygamy] before marriage: primary spouse (first wife) of " + Polygamy.NameOf(anchor)
                        + " = " + Polygamy.NameOf(current));
                }

                Hero displaced = Polygamy.GetSpouseRaw(other);
                if (displaced != null && displaced != anchor)
                {
                    _pendingDisplacedHusband = displaced;
                    Log.Info("[polygamy] before marriage: " + Polygamy.NameOf(other)
                        + " is married to " + Polygamy.NameOf(displaced) + " (stealing)");
                }
            }
            catch (Exception e)
            {
                Log.Error("[polygamy] BeforeMarriagePrefix failed", e);
            }
        }

        private static void AfterMarriagePostfix(Hero firstHero, Hero secondHero)
        {
            try
            {
                if (!Polygamy.Enabled)
                {
                    return;
                }

                Hero player = PlayerSideOf(firstHero, secondHero);
                Hero anchor = player ?? _pendingAnchor;
                if (anchor == null)
                {
                    Log.Info("[polygamy] married " + Polygamy.NameOf(firstHero) + " <-> " + Polygamy.NameOf(secondHero)
                        + " (no anchor)");
                    PublishMarriage("marriage-no-anchor");
                    return;
                }

                Hero newcomer = ReferenceEquals(anchor, firstHero) ? secondHero : firstHero;

                // ApplyInternal 可直接 return，客户端也可能被 Coop prefix 拦截，而 postfix 仍执行；必须双向指针都在才算结婚成功。
                if (!ReferenceEquals(Polygamy.GetSpouseRaw(anchor), newcomer)
                    || !ReferenceEquals(Polygamy.GetSpouseRaw(newcomer), anchor))
                {
                    _pendingPreviousWife = null;
                    _pendingDisplacedHusband = null;
                    Log.Info("[polygamy] marriage did not happen (rejected), skip repair: "
                        + Polygamy.NameOf(firstHero) + " <-> " + Polygamy.NameOf(secondHero));
                    return;
                }

                if (FamilyRules.IsPlayerHero(firstHero) && FamilyRules.IsPlayerHero(secondHero))
                {
                    _pendingPreviousWife = null;
                    _pendingDisplacedHusband = null;
                    Log.Info("[polygamy] player <-> player marriage, keep vanilla pointers");
                    PublishMarriage("marriage-player-player");
                    return;
                }

                Hero previous = _pendingPreviousWife;
                _pendingPreviousWife = null;

                bool keptFirstWife = false;
                if (previous != null && previous.IsAlive && !ReferenceEquals(previous, newcomer)
                    && !ReferenceEquals(previous, anchor))
                {
                    Polygamy.SetSpouseRaw(anchor, previous);
                    Polygamy.SetSpouseRaw(previous, anchor);
                    Polygamy.SetSpouseRaw(newcomer, anchor);
                    keptFirstWife = true;
                    Log.Info("[polygamy] first wife keeps primary slot: " + Polygamy.NameOf(previous)
                        + " | new concubine: " + Polygamy.NameOf(newcomer));
                }

                Polygamy.Repair(anchor, "afterMarriage");

                if (player != null)
                {
                    ApplyExHusbandPenalty(player);
                }
                else
                {
                    _pendingDisplacedHusband = null;
                }

                Log.Info("[polygamy] married " + Polygamy.NameOf(firstHero) + " <-> " + Polygamy.NameOf(secondHero)
                    + " | keptFirstWife=" + keptFirstWife
                    + " | " + Polygamy.NameOf(anchor) + ": " + Polygamy.Describe(anchor));

                PublishMarriage("afterMarriage");
            }
            catch (Exception e)
            {
                Log.Error("[polygamy] AfterMarriagePostfix failed", e);
            }
        }

        private static void PublishMarriage(string stage)
        {
            if (!MarryCommand.IsApplyingCommand)
            {
                SpouseSync.PublishAll(stage);
            }
        }

        private static void ApplyExHusbandPenalty(Hero player)
        {
            Hero displaced = _pendingDisplacedHusband;
            _pendingDisplacedHusband = null;

            if (displaced == null || displaced == player || !displaced.IsAlive)
            {
                return;
            }

            int penalty = Config.Current.ExHusbandRelationPenalty;
            int before = player.GetRelation(displaced);

            try
            {
                if (penalty != 0)
                {
                    ChangeRelationAction.ApplyRelationChangeBetweenHeroes(player, displaced, penalty, false);
                }

                LastExHusbandRelationDelta = player.GetRelation(displaced) - before;

                if (Polygamy.GetSpouseRaw(displaced) != null)
                {
                    Polygamy.SetSpouseRaw(displaced, null);
                }

                Log.Info("[polygamy] ex-husband " + Polygamy.NameOf(displaced)
                    + ": relation " + before + " -> " + player.GetRelation(displaced)
                    + " (penalty " + penalty + ")");
            }
            catch (Exception e)
            {
                Log.Error("[polygamy] ApplyExHusbandPenalty failed", e);
            }
        }

        private static Hero PlayerSideOf(Hero firstHero, Hero secondHero)
        {
            if (FamilyRules.IsPlayerHero(firstHero))
            {
                return firstHero;
            }
            if (FamilyRules.IsPlayerHero(secondHero))
            {
                return secondHero;
            }
            return null;
        }
    }
}
