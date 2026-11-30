using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace CoopFamily
{
    /// <summary>
    /// 多配偶需要用到的四类补丁（双端同一份 DLL，运行时按 Env.IsServer 决定日志和必要分支）：
    ///
    ///   1) Hero.get_Spouse       —— 校验入口压栈期间，把"玩家英雄"的配偶读作 null
    ///   2) Coop RomanceAuthority.TryValidatePair
    ///                            —— 直接放行"玩家已婚 + 对象未婚"（Coop 原本硬性拒绝）
    ///   3) Coop MarriageBarterHandler.TryResolveMarriageContext
    ///                            —— 同上，用压栈法让里面的 Spouse == null 判断通过
    ///   4) MarriageAction.Apply  —— 婚后修复指针关系（正妻占槽位、其余单向指向玩家、清 exSpouses）
    ///
    /// 第 4 条刻意挂在 **Apply**（公开入口）而不是 ApplyInternal（private）：Coop 的
    /// MarriageActionPatches 在客户端会 prefix Apply 并 return false，客户端根本不会执行
    /// ApplyInternal，挂在它上面等于客户端永远没有多配偶逻辑。挂在 Apply 上，两端都是同一个入口；
    /// 客户端那次被 Coop 拦掉时，postfix 里的"两边仍互相指向"判据不成立，会自己跳过。
    ///
    /// 所有指针裸写一律走 Polygamy.SetSpouseRaw（写 Hero._spouse 字段）——Hero.Spouse 的 setter
    /// 换配偶时会级联清空旧指针，走 setter 根本到不了"一个槽位 + 多个单向指针"这个状态。
    /// </summary>
    internal static class PolygamyPatches
    {
        private static bool _installed;
        private static HarmonyHandle _harmony;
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

            // 整个模型都建立在反射写 Hero._spouse / _exSpouses 上；字段名对不上就
            // 直接不启用，别留一个"补丁装上了但状态修一半"的半成品。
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

        // ── 原版方法 ────────────────────────────────────────────────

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

        // ── Coop 内部方法 ───────────────────────────────────────────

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

        // ── 前缀 / 后缀 ─────────────────────────────────────────────

        /// <summary>
        /// 校验入口压栈期间，所有英雄的配偶都读作 null。
        /// 这样 Coop 那句"双方 Spouse 都必须为 null"才会通过——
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
        ///
        /// 规矩：**第一个娶的是正妻，后面娶的都算妾室**。所以这里记下的旧正妻
        /// （如果还在、还双向指着锚点）在婚后要写回配偶槽位，新娶的那位降级成单向指针。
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

                // 锚点 = 这一对里的"后宫主"，**不按参数先后判**：结婚 barter 路径固定是
                // MarriageAction.Apply(被求婚方, 求婚方)，抢婚时 firstHero 是新娘，
                // 按先手取锚点会把前夫当成正妻、把新郎当成妾室。
                Hero anchor = Polygamy.ChooseAnchor(firstHero, secondHero);
                if (anchor == null)
                {
                    return;
                }

                _pendingAnchor = anchor;

                Hero other = ReferenceEquals(anchor, firstHero) ? secondHero : firstHero;
                Hero current = Polygamy.GetSpouseRaw(anchor);

                // 只有"活着 + 还双向指着锚点"的那位才算正妻：
                // 指向一个已经改嫁/已经死了的旧指针时不能把她抢回来（Repair 里同样的判断）。
                if (current != null && current.IsAlive && current != firstHero && current != secondHero
                    && ReferenceEquals(Polygamy.GetSpouseRaw(current), anchor))
                {
                    _pendingPreviousWife = current;
                    Log.Info("[polygamy] before marriage: primary spouse (first wife) of " + Polygamy.NameOf(anchor)
                        + " = " + Polygamy.NameOf(current));
                }

                // 抢婚：对方此刻的配偶就是"前夫"，结婚后要掉关系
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

        /// <summary>
        /// 婚后把指针关系拉回合法状态：
        ///   · 旧正妻（第一个娶的）写回配偶槽位，双向；
        ///   · 新娶的那位降级成「妾室」，只留单向指针指向锚点；
        ///   · exSpouses 里被 setter 塞进去的现任配偶清掉。
        /// 全部经 Polygamy.SetSpouseRaw 裸写（_spouse 字段），因为 Hero.Spouse 的 setter
        /// 换配偶时会级联清空，根本走不到"一个槽位 + 多个单向指针"这种状态。
        /// </summary>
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
                    // 配偶拓扑还是变了（原版双向 + exSpouses），整份文档广播出去
                    SpouseSync.PublishAll("marriage-no-anchor");
                    return;
                }

                Hero newcomer = ReferenceEquals(anchor, firstHero) ? secondHero : firstHero;

                // 婚事可能根本没发生：MarriageAction.ApplyInternal 第一行
                // IsCoupleSuitableForMarriage 不通过就直接 return（MarriageAction.cs:11-15），
                // 或客户端被 Coop 的 MarriageActionPatches prefix 拦掉（RomanceActionPatches.cs:55-64），
                // 但 postfix 照样会跑（Harmony 语义）。这时绝不能去写指针/扣关系，
                // 否则会给一个没结成婚的 NPC 凭空挂上单向配偶，甚至把她的真丈夫清掉。
                // 真结婚时原版会把两边都设成双向（steal 也一样），用这个当成功判据。
                if (!ReferenceEquals(Polygamy.GetSpouseRaw(anchor), newcomer)
                    || !ReferenceEquals(Polygamy.GetSpouseRaw(newcomer), anchor))
                {
                    _pendingPreviousWife = null;
                    _pendingDisplacedHusband = null;
                    Log.Info("[polygamy] marriage did not happen (rejected), skip repair: "
                        + Polygamy.NameOf(firstHero) + " <-> " + Polygamy.NameOf(secondHero));
                    return;
                }

                // 玩家↔玩家不在多配偶规则里（Coop 自己也拦）；只有作弊命令能走到这里，
                // 保持原版的双向结果，别把另一个玩家写成"妾室"。
                if (FamilyRules.IsPlayerHero(firstHero) && FamilyRules.IsPlayerHero(secondHero))
                {
                    _pendingPreviousWife = null;
                    _pendingDisplacedHusband = null;
                    Log.Info("[polygamy] player <-> player marriage, keep vanilla pointers");
                    // 玩家↔玩家不加妾室，但 exSpouses 变了，文档还是要发（客户端编辑器显示用）
                    SpouseSync.PublishAll("marriage-player-player");
                    return;
                }

                Hero previous = _pendingPreviousWife;
                _pendingPreviousWife = null;

                bool keptFirstWife = false;
                if (previous != null && previous.IsAlive && !ReferenceEquals(previous, newcomer)
                    && !ReferenceEquals(previous, anchor))
                {
                    // 第一个娶的继续当正妻：锚点 <-> 旧正妻双向，新娶的只单向指向锚点。
                    // 顺序无所谓，三个字段都是裸写，setter 的级联不会参与。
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

                // 服务端权威指针已经定稿：整份配偶图立刻广播（含前妻/前夫/被抢的对端）
                SpouseSync.PublishAll("afterMarriage");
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
