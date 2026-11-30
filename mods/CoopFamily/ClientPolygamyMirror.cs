using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.CampaignSystem;

namespace CoopFamily
{
    /// <summary>
    /// 客户端的多配偶镜像：把 Coop 同步过来的「换配偶」消息恢复成和服务端一样的规则
    /// ——第一个娶的是正妻（槽位不动），后面的是妾室（单向指针）。
    ///
    /// 为什么需要它：服务端婚后用裸写修正指针（`_spouse` 字段），而 Coop 只按
    /// `Hero.Spouse` 的 **setter 消息** 同步，裸写不会广播。客户端照着 setter 回放，
    /// 原版 setter 的级联会把旧正妻挤成"前配偶"、把新娶的写成"正妻"——百科里就反了。
    ///
    /// 做法分两步，**不拦任何原版行为**（不吞丧偶/离婚这类清空消息）：
    ///   1) 观察：挂 `Hero.set_Spouse` 的前缀，看到「已婚的人又被安排一位在世的新配偶」时，
    ///      按 `Polygamy.ChooseAnchor` 判断谁是后宫主，记下 (锚点, 旧正妻, 新人)；
    ///      反过来，看到有人被清空配偶（离婚/丧偶）就把涉及他的待修记录整条丢掉；
    ///   2) 落定：等这些同步消息安静下来（2 秒没有新的换配偶事件），**先核对服务端权威状态**
    ///      再按记录裸写——锚点 <-> 旧正妻双向，新人单向指向锚点。
    ///
    /// 为什么要等：一条原版换配偶会级联出一串 setter 消息（旧配偶清空、锚点清空、再设回…），
    /// 中途任何时刻写都会被下一条覆盖；等它们全部应用完再一次性写才稳定。
    ///
    /// 为什么要核对：待修记录是 2 秒前的快照，这期间服务端完全可能已经把婚事撤了
    /// （离婚、丧偶、改嫁）。以前不看现状直接回放，会把刚被清空的槽位写回去，
    /// 表现为"离婚约 2 秒后又复合"。现在的规则是：锚点的当前配偶必须还是这条记录里的
    /// 新人或旧正妻，否则整条丢弃；每个指针写之前再判等一次，只写"为空或不同"的槽位。
    ///
    /// 已知边界：服务端「丧偶后把某位妾室提成正妻」是裸写，Coop 同步不了（除非那次
    /// 正好走公开 setter，见 Polygamy.Repair）；客户端只能按「第一位妻子」显示。
    /// </summary>
    internal static class ClientPolygamyMirror
    {
        private const string HarmonyId = "CoopFamily.client.spouse";

        /// <summary>同步消息安静多久之后才落定。</summary>
        private static readonly TimeSpan SettleDelay = TimeSpan.FromSeconds(2);

        private struct PendingFix
        {
            public Hero Anchor;
            public Hero Primary;
            public Hero Newcomer;
        }

        private static bool _installed;
        private static bool _failed;
        private static float _retryTimer;

        private static readonly List<PendingFix> _pending = new List<PendingFix>();
        private static DateTime _settleAt = DateTime.MaxValue;

        public static bool Installed
        {
            get { return _installed; }
        }

        public static void Tick(float dt)
        {
            if (!_installed)
            {
                if (_failed)
                {
                    return;
                }

                _retryTimer += dt;
                if (_retryTimer < 1f)
                {
                    return;
                }
                _retryTimer = 0f;
                TryInstall();
                return;
            }

            if (_pending.Count == 0 || DateTime.UtcNow < _settleAt)
            {
                return;
            }

            List<PendingFix> batch = new List<PendingFix>(_pending);
            _pending.Clear();
            for (int i = 0; i < batch.Count; i++)
            {
                Apply(batch[i]);
            }
        }

        public static void TryInstall()
        {
            if (_installed || _failed)
            {
                return;
            }

            try
            {
                if (!HarmonyHost.Available)
                {
                    return;
                }

                System.Reflection.MethodInfo setter = CoopReflect.Method(typeof(Hero), "set_Spouse");
                System.Reflection.MethodInfo prefix = CoopReflect.Method(
                    typeof(ClientPolygamyMirror), nameof(SpouseSetPrefix));
                if (setter == null)
                {
                    _failed = true;
                    Log.Error("[ui] Hero.set_Spouse 未找到，客户端多配偶镜像不生效");
                    return;
                }

                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null || prefix == null)
                {
                    _failed = true;
                    Log.Error("[ui] 创建 Harmony 实例失败（客户端多配偶镜像）");
                    return;
                }

                if (!harmony.Patch(setter, prefix: prefix))
                {
                    _failed = true;
                    Log.Error("[ui] Hero.set_Spouse 补丁安装失败（客户端多配偶镜像）");
                    return;
                }

                _installed = true;
                Log.Info("[ui] 客户端多配偶镜像已安装：第一个是正妻，后面的是妾室");
            }
            catch (Exception e)
            {
                _failed = true;
                Log.Error("[ui] 客户端多配偶镜像安装失败", e);
            }
        }

        // ── 观察（只记录，不改原版行为） ─────────────────────────────

        private static bool SpouseSetPrefix(Hero __instance, Hero value)
        {
            try
            {
                if (__instance == null)
                {
                    return true;
                }

                // 清空配偶 = 离婚 / 丧偶。服务端已经把这个槽位撤销了，
                // 2 秒前记下的"该把谁写回去"必须作废，否则回放会把离婚又写回来。
                if (value == null)
                {
                    DropPending(__instance);
                    return true;
                }

                Hero current = Polygamy.GetSpouseRaw(__instance);
                if (current == null || ReferenceEquals(current, value) || !current.IsAlive || !value.IsAlive)
                {
                    return true;
                }

                // 已婚的人又被安排一位在世的新配偶：只有多配偶（或抢婚）才会发生。
                Hero anchor = Polygamy.ChooseAnchor(__instance, value);
                if (anchor == null)
                {
                    return true;
                }

                Hero newcomer = ReferenceEquals(anchor, __instance) ? value : __instance;
                Hero primary = Polygamy.GetSpouseRaw(anchor);
                if (ReferenceEquals(primary, newcomer))
                {
                    primary = null;
                }

                Schedule(anchor, primary, newcomer);
            }
            catch (Exception e)
            {
                Log.Error("[ui] spouse setter prefix failed", e);
            }

            return true; // 永远让原版照跑，失败也只是显示回退
        }

        private static void Schedule(Hero anchor, Hero primary, Hero newcomer)
        {
            for (int i = 0; i < _pending.Count; i++)
            {
                if (ReferenceEquals(_pending[i].Anchor, anchor))
                {
                    _pending[i] = new PendingFix { Anchor = anchor, Primary = primary, Newcomer = newcomer };
                    _settleAt = DateTime.UtcNow + SettleDelay;
                    Log.Info("[ui] spouse mirror: pending " + Polygamy.NameOf(anchor)
                        + " primary=" + Polygamy.NameOf(primary)
                        + " newcomer=" + Polygamy.NameOf(newcomer) + " (updated)");
                    return;
                }
            }

            _pending.Add(new PendingFix { Anchor = anchor, Primary = primary, Newcomer = newcomer });
            _settleAt = DateTime.UtcNow + SettleDelay;
            Log.Info("[ui] spouse mirror: pending " + Polygamy.NameOf(anchor)
                + " primary=" + Polygamy.NameOf(primary)
                + " newcomer=" + Polygamy.NameOf(newcomer));
        }

        /// <summary>同步消息把某人清空之后，作废所有涉及他的待修记录。</summary>
        private static void DropPending(Hero hero)
        {
            if (hero == null || _pending.Count == 0)
            {
                return;
            }

            bool changed = false;
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                PendingFix fix = _pending[i];
                if (ReferenceEquals(fix.Anchor, hero) || ReferenceEquals(fix.Newcomer, hero))
                {
                    _pending.RemoveAt(i);
                    changed = true;
                    continue;
                }
                if (ReferenceEquals(fix.Primary, hero))
                {
                    fix.Primary = null;
                    _pending[i] = fix;
                    changed = true;
                }
            }

            if (changed)
            {
                Log.Info("[ui] spouse mirror: pending dropped for " + Polygamy.NameOf(hero)
                    + " (spouse cleared by sync)");
            }
        }

        // ── 落定：按服务端规则把指针写回来 ──────────────────────────

        private static void Apply(PendingFix fix)
        {
            try
            {
                Hero anchor = fix.Anchor;
                if (anchor == null || !anchor.IsAlive)
                {
                    return;
                }

                Hero primary = fix.Primary;
                Hero newcomer = fix.Newcomer;
                Hero current = Polygamy.GetSpouseRaw(anchor);

                // 权威状态比对：锚点的当前配偶必须还是这条记录里的新人或旧正妻。
                // 为空 = 服务端已经离婚/丧偶；指向别人 = 服务端又改嫁了。两种都不能回放。
                if (current == null)
                {
                    Log.Info("[ui] spouse mirror skipped: " + Polygamy.NameOf(anchor)
                        + " spouse is now empty (authoritative clear)");
                    return;
                }
                if (!ReferenceEquals(current, newcomer) && !ReferenceEquals(current, primary))
                {
                    Log.Info("[ui] spouse mirror skipped: " + Polygamy.NameOf(anchor)
                        + " spouse is now " + Polygamy.NameOf(current) + ", expected "
                        + Polygamy.NameOf(newcomer) + " or " + Polygamy.NameOf(primary));
                    return;
                }

                if (primary != null && primary.IsAlive && !ReferenceEquals(primary, anchor))
                {
                    if (!ReferenceEquals(Polygamy.GetSpouseRaw(anchor), primary))
                    {
                        Polygamy.SetSpouseRaw(anchor, primary);
                    }
                    if (!ReferenceEquals(Polygamy.GetSpouseRaw(primary), anchor))
                    {
                        Polygamy.SetSpouseRaw(primary, anchor);
                    }
                }

                if (newcomer != null && newcomer.IsAlive && !ReferenceEquals(newcomer, anchor))
                {
                    // 新人要是已经被同步成别人的配偶（这段婚事被撤），别再把她单向挂回来
                    Hero newCurrent = Polygamy.GetSpouseRaw(newcomer);
                    if (newCurrent == null || ReferenceEquals(newCurrent, anchor))
                    {
                        Polygamy.SetSpouseRaw(newcomer, anchor);
                    }
                    else
                    {
                        Log.Info("[ui] spouse mirror: " + Polygamy.NameOf(newcomer)
                            + " is now " + Polygamy.NameOf(newCurrent) + ", keep concubine slot empty");
                    }
                }

                // 其余还指向锚点的妻子保持单向（级联可能把某位的反向指针清掉了）
                List<Hero> wives = Polygamy.WivesOf(anchor);
                for (int i = 0; i < wives.Count; i++)
                {
                    Hero wife = wives[i];
                    if (wife == null || !wife.IsAlive || ReferenceEquals(wife, primary))
                    {
                        continue;
                    }
                    if (!ReferenceEquals(Polygamy.GetSpouseRaw(wife), anchor))
                    {
                        Polygamy.SetSpouseRaw(wife, anchor);
                    }
                }

                Log.Info("[ui] spouse mirror applied: " + Polygamy.NameOf(anchor)
                    + " primary=" + Polygamy.NameOf(primary)
                    + " newcomer=" + Polygamy.NameOf(newcomer)
                    + " | " + Polygamy.Describe(anchor));
            }
            catch (Exception e)
            {
                Log.Error("[ui] spouse mirror apply failed", e);
            }
        }
    }
}
