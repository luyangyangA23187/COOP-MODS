#if NET6_0_OR_GREATER
using System;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace CoopFamily
{
    /// <summary>
    /// 多配偶需要用到的四类补丁（全部只在服务器端生效）：
    ///
    ///   1) Hero.get_Spouse       —— 校验入口压栈期间，把"玩家英雄"的配偶读作 null
    ///   2) Coop RomanceAuthority.TryValidatePair
    ///                            —— 直接放行"玩家已婚 + 对象未婚"（Coop 原本硬性拒绝）
    ///   3) Coop MarriageBarterHandler.TryResolveMarriageContext
    ///                            —— 同上，用压栈法让里面的 Spouse == null 判断通过
    ///   4) MarriageAction.ApplyInternal
    ///                            —— 婚后修复指针关系（正妻占槽位、其余单向指向玩家、清 exSpouses）
    /// </summary>
    internal static class PolygamyPatches
    {
        private static bool _installed;
        private static Harmony _harmony;
        private static Hero _pendingPreviousWife;
        private static Hero _pendingDisplacedHusband;
        private static Hero _pendingAnchor;

        /// <summary>自检用：最后一次抢婚实际生效的关系变化量。</summary>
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

            try
            {
                _harmony = HarmonyBridge.CreateHarmony("CoopFamily.polygamy");
            }
            catch (Exception e)
            {
                Log.Error("[polygamy] Harmony 实例创建失败", e);
                return;
            }

            PatchVanilla();
            PatchCoop();
        }

        // ── 原版方法 ────────────────────────────────────────────────

        private static void PatchVanilla()
        {
            try
            {
                MethodInfo getSpouse = AccessTools.PropertyGetter(typeof(Hero), "Spouse");
                _harmony.Patch(getSpouse,
                    prefix: new HarmonyMethod(typeof(PolygamyPatches), nameof(SpouseGatePrefix)));
                Log.Info("[polygamy] patch OK: Hero.get_Spouse");
            }
            catch (Exception e)
            {
                Log.Error("[polygamy] patch FAILED: Hero.get_Spouse", e);
            }

            try
            {
                MethodInfo applyInternal = AccessTools.Method(typeof(MarriageAction), "ApplyInternal");
                _harmony.Patch(applyInternal,
                    prefix: new HarmonyMethod(typeof(PolygamyPatches), nameof(BeforeMarriagePrefix)),
                    postfix: new HarmonyMethod(typeof(PolygamyPatches), nameof(AfterMarriagePostfix)));
                Log.Info("[polygamy] patch OK: MarriageAction.ApplyInternal");
            }
            catch (Exception e)
            {
                Log.Error("[polygamy] patch FAILED: MarriageAction.ApplyInternal", e);
            }
        }

        // ── Coop 内部方法 ───────────────────────────────────────────

        private static void PatchCoop()
        {
            Assembly gameInterface = HarmonyBridge.FindLoaded("GameInterface");
            if (gameInterface == null)
            {
                Log.Info("[polygamy] GameInterface 未加载，Coop 内部补丁跳过");
                return;
            }

            Type romanceAuthority = gameInterface.GetType(
                "GameInterface.Services.Heroes.RomanceFlow.RomanceAuthority", false);
            if (romanceAuthority != null)
            {
                PatchCoopMethod(romanceAuthority, "TryValidatePair",
                    nameof(CoopValidatePairPrefix), null);
            }
            else
            {
                Log.Info("[polygamy] RomanceAuthority 类型未找到");
            }

            Type barterHandler = gameInterface.GetType(
                "GameInterface.Services.Barters.Handlers.MarriageBarterHandler", false);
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
                MethodInfo target = AccessTools.Method(type, name);
                if (target == null)
                {
                    Log.Info("[polygamy] " + type.Name + "." + name + ": NOT FOUND");
                    return;
                }

                HarmonyMethod prefixMethod = prefix == null
                    ? null
                    : new HarmonyMethod(typeof(PolygamyPatches), prefix);
                HarmonyMethod finalizerMethod = finalizer == null
                    ? null
                    : new HarmonyMethod(typeof(PolygamyPatches), finalizer);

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

        // ── 前缀 / 后缀 ─────────────────────────────────────────────

        /// <summary>
        /// 校验入口压栈期间，所有英雄的配偶都读作 null。
        /// 这样 Coop 那句 `双方 Spouse 都必须为 null` 才会通过——
        /// 无论已婚的是玩家（多配偶）还是对象（抢婚）。
        /// </summary>
        private static bool SpouseGatePrefix(Hero __instance, ref Hero __result)
        {
            if (!Polygamy.Enabled || Polygamy.GateDepth <= 0 || __instance == null)
            {
                return true;
            }
            __result = null;
            return false;
        }

        /// <summary>Coop 的"双方必须未婚"校验：玩家已婚 + 对象未婚时直接放行。</summary>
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

        /// <summary>进入 barter 校验时打开"玩家读作未婚"的闸门。</summary>
        private static void GateInPrefix()
        {
            Polygamy.EnterGate();
        }

        private static Exception GateFinally(Exception __exception)
        {
            Polygamy.ExitGate();
            return __exception;
        }

        /// <summary>
        /// 结婚前先记住"当前正妻是谁"。
        /// MarriageAction 里 firstHero.Spouse = secondHero 这一句会触发 setter 连锁：
        /// 旧配偶被塞进 _exSpouses、反向指针被清空，等 postfix 再去看时已经找不到她了。
        /// </summary>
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

                Hero player = PlayerSideOf(firstHero, secondHero);
                Hero anchor = player;

                // 非玩家对（比如给某个 NPC 配多配偶）：把"这一对里已经有配偶的那位"当作锚点
                if (anchor == null)
                {
                    if (firstHero.Spouse != null)
                    {
                        anchor = firstHero;
                    }
                    else if (secondHero.Spouse != null)
                    {
                        anchor = secondHero;
                    }
                }

                if (anchor == null)
                {
                    return;
                }

                _pendingAnchor = anchor;

                Hero other = ReferenceEquals(anchor, firstHero) ? secondHero : firstHero;
                Hero current = anchor.Spouse;

                // 玩家方：旧正妻要保住
                if (player != null && current != null && current != firstHero && current != secondHero)
                {
                    _pendingPreviousWife = current;
                    Log.Info("[polygamy] before marriage: previous primary spouse of " + Polygamy.NameOf(anchor)
                        + " = " + Polygamy.NameOf(current));
                }
                else if (player == null && current != null && current != other)
                {
                    // NPC 锚点：同上
                    _pendingPreviousWife = current;
                    Log.Info("[polygamy] before marriage: previous primary spouse of " + Polygamy.NameOf(anchor)
                        + " = " + Polygamy.NameOf(current));
                }

                // 抢婚：对方此刻的配偶就是"前夫"，结婚后要掉关系
                Hero displaced = other.Spouse;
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

        /// <summary>婚后把指针关系拉回合法状态。</summary>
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
                    return;
                }

                // 把被 setter 连锁清掉的旧配偶重新挂上单向指针
                Hero previous = _pendingPreviousWife;
                _pendingPreviousWife = null;
                if (previous != null && previous.IsAlive && !ReferenceEquals(previous, anchor.Spouse))
                {
                    Polygamy.SetSpouseRaw(previous, anchor);
                    Log.Info("[polygamy] restored one-way pointer: " + Polygamy.NameOf(previous) + " -> " + Polygamy.NameOf(anchor));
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
                    + " | " + Polygamy.NameOf(anchor) + ": " + Polygamy.Describe(anchor));
            }
            catch (Exception e)
            {
                Log.Error("[polygamy] AfterMarriagePostfix failed", e);
            }
        }

        /// <summary>抢婚罚则：把对方原配和你之间的关系往下压。</summary>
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

                // 前夫那边不该再挂着配偶指针（正常已被 setter 连锁清空，这里兜底）
                if (displaced.Spouse != null)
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
#endif
