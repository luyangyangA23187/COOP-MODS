using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace CoopFamily
{
    /// <summary>
    /// 多配偶（后宫）的数据维护。
    ///
    /// 硬约束：原版 Hero.Spouse 只有一个槽位，而且它的 setter 会把"旧配偶"塞进
    /// _exSpouses 并把旧配偶的反向指针清空（Hero.cs:827-850）。所以这里采用
    /// 「正妻占槽位 + 其余妻子单向指针」的模型：
    ///
    ///     玩家.Spouse      = 正妻（正常双向，走原版 setter）
    ///     其他妻子.Spouse  = 玩家（反射写 _spouse，绕开 setter，不产生 exSpouse 污染）
    ///
    /// 这样做的好处：
    ///   · 每个妻子都能走原版怀孕链路（PregnancyCampaignBehavior 只认 hero.Spouse）
    ///   · 孩子父亲的快照、家族归属、新生儿通知全部不需要额外处理
    ///   · 玩家侧只需要在"申请离婚/再婚"这类校验里临时把 Spouse 看成 null
    /// </summary>
    internal static class Polygamy
    {
        private static FieldInfo _spouseField;
        private static FieldInfo _exSpousesField;

        /// <summary>被 PolygamyPatches 的校验入口压栈；&gt;0 时玩家英雄的 Spouse 对外读作 null。</summary>
        [ThreadStatic] private static int _gateDepth;

        public static bool Enabled
        {
            get { return Config.Current != null && Config.Current.AllowMultipleSpouses; }
        }

        public static int GateDepth
        {
            get { return _gateDepth; }
        }

        public static void EnterGate()
        {
            _gateDepth++;
        }

        public static void ExitGate()
        {
            if (_gateDepth > 0)
            {
                _gateDepth--;
            }
        }

        public static void ResetGate()
        {
            _gateDepth = 0;
        }

        /// <summary>
        /// 这一对是否属于「Coop 的必须未婚校验需要放行」的情形：
        ///   · 玩家已婚 / 对象未婚   -> 多配偶
        ///   · 对象已婚             -> 抢婚（需 AllowMarryMarriedTarget，且对象不是族长）
        /// 两个都未婚时不需要放行，走原版逻辑。
        /// </summary>
        public static bool ShouldBypassUnmarriedCheck(Hero playerSide, Hero otherSide)
        {
            if (!Enabled || playerSide == null || otherSide == null)
            {
                return false;
            }
            if (playerSide == otherSide || !playerSide.IsAlive || !otherSide.IsAlive)
            {
                return false;
            }
            // 只放行玩家自己；玩家↔玩家的恋爱仍然保持 Coop 的原判定
            if (!FamilyRules.IsPlayerHero(playerSide) || FamilyRules.IsPlayerHero(otherSide))
            {
                return false;
            }

            bool playerMarried = playerSide.Spouse != null;
            bool targetMarried = otherSide.Spouse != null;
            if (!playerMarried && !targetMarried)
            {
                return false; // 都未婚，原版就能过
            }

            if (targetMarried)
            {
                if (!Config.Current.AllowMarryMarriedTarget)
                {
                    return false;
                }
                // 不抢族长：否则会留下无主家族
                if (otherSide.Clan != null && otherSide.Clan.Leader == otherSide)
                {
                    return false;
                }
            }

            return true;
        }

        // ── 妻子枚举 ────────────────────────────────────────────────

        public static List<Hero> WivesOf(Hero husband)
        {
            List<Hero> wives = new List<Hero>();
            if (husband == null)
            {
                return wives;
            }
            try
            {
                MBReadOnlyList<Hero> all = Hero.AllAliveHeroes;
                for (int i = 0; i < all.Count; i++)
                {
                    Hero h = all[i];
                    if (h == null || h == husband || !h.IsAlive)
                    {
                        continue;
                    }
                    if (h.Spouse == husband)
                    {
                        wives.Add(h);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("Polygamy.WivesOf failed", e);
            }
            return wives;
        }

        public static int WifeCount(Hero husband)
        {
            return WivesOf(husband).Count;
        }

        // ── 不变量修复 ──────────────────────────────────────────────

        /// <summary>
        /// 把指针关系拉回合法状态：
        ///   1) 玩家.Spouse 指向活着的正妻（优先沿用当前值）
        ///   2) 其余妻子单向指向玩家
        ///   3) 双方的 _exSpouses 里不许留着现任配偶
        /// 任何可能破坏关系的原版行为（结婚、丧偶、读档）之后调用一次即可。
        /// </summary>
        public static void Repair(Hero husband, string stage)
        {
            if (husband == null || !husband.IsAlive)
            {
                return;
            }

            List<Hero> wives = WivesOf(husband);
            if (wives.Count == 0)
            {
                return;
            }

            Hero primary = husband.Spouse;
            // 正妻必须真的是"指向自己的那一批"之一：读档/抢婚之后可能出现
            // husband.Spouse 是一个已经改嫁给别人的英雄，此时下面那句
            // husband.Spouse = primary 会把她从别人手里抢回来，属于数据错乱。
            if (primary == null || !primary.IsAlive || !wives.Contains(primary))
            {
                primary = wives[0];
            }

            bool primaryFixed = false;
            if (husband.Spouse != primary)
            {
                husband.Spouse = primary;
                primaryFixed = true;
            }

            int oneWay = 0;
            for (int i = 0; i < wives.Count; i++)
            {
                Hero wife = wives[i];
                if (wife == primary)
                {
                    continue;
                }
                if (!ReferenceEquals(GetSpouseRaw(wife), husband))
                {
                    SetSpouseRaw(wife, husband);
                    oneWay++;
                }
            }

            int cleaned = CleanExSpouses(husband, wives);

            if (oneWay > 0 || cleaned > 0 || primaryFixed)
            {
                Log.Info("polygamy repair(" + stage + "): " + wifeSummary(husband)
                    + " primary=" + NameOf(primary) + " repairedRaw=" + oneWay
                    + " primaryFixed=" + primaryFixed
                    + " cleanedEx=" + cleaned);
            }
        }

        /// <summary>每天的兜底修复：把玩家英雄和玩家家族成员的婚姻关系拉回合法状态。</summary>
        public static void RepairAll(string stage)
        {
            if (!Enabled)
            {
                return;
            }
            try
            {
                // 不能只修 Hero.MainHero：专用服务器上它只是"某一个"玩家，
                // 第二个玩家的单向配偶指针永远修不到（读档/丧偶之后就会丢妻子）。
                List<Hero> playerHeroes = FamilyRules.PlayerHeroes();
                if (playerHeroes.Count == 0)
                {
                    return;
                }

                HashSet<Hero> visited = new HashSet<Hero>();
                for (int i = 0; i < playerHeroes.Count; i++)
                {
                    Hero hero = playerHeroes[i];
                    if (hero == null || !hero.IsAlive || !visited.Add(hero))
                    {
                        continue;
                    }
                    Repair(hero, stage);

                    // 玩家家族里婚入的成员也可能挂着单向指针，一并修
                    Clan clan = hero.Clan;
                    if (clan == null)
                    {
                        continue;
                    }
                    MBReadOnlyList<Hero> all = Hero.AllAliveHeroes;
                    for (int j = 0; j < all.Count; j++)
                    {
                        Hero member = all[j];
                        if (member == null || !member.IsAlive || member.Clan != clan)
                        {
                            continue;
                        }
                        if (visited.Add(member))
                        {
                            Repair(member, stage);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("Polygamy.RepairAll failed", e);
            }
        }

        private static int CleanExSpouses(Hero husband, List<Hero> wives)
        {
            int removed = 0;
            try
            {
                MBList<Hero> husbandEx = ExSpousesOf(husband);
                if (husbandEx != null)
                {
                    for (int i = husbandEx.Count - 1; i >= 0; i--)
                    {
                        Hero ex = husbandEx[i];
                        if (ex != null && (wives.Contains(ex) || ex.Spouse == husband))
                        {
                            husbandEx.RemoveAt(i);
                            removed++;
                        }
                    }
                }

                for (int i = 0; i < wives.Count; i++)
                {
                    MBList<Hero> wifeEx = ExSpousesOf(wives[i]);
                    if (wifeEx == null)
                    {
                        continue;
                    }
                    for (int j = wifeEx.Count - 1; j >= 0; j--)
                    {
                        if (wifeEx[j] == husband)
                        {
                            wifeEx.RemoveAt(j);
                            removed++;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("Polygamy.CleanExSpouses failed", e);
            }
            return removed;
        }

        public static string Describe(Hero husband)
        {
            return "spouses=" + WifeCount(husband) + " [" + wifeSummary(husband) + "]"
                + " primary=" + NameOf(husband == null ? null : husband.Spouse)
                + " exSpouses=" + ExSpouseCount(husband);
        }

        public static int ExSpouseCount(Hero hero)
        {
            try
            {
                MBList<Hero> ex = ExSpousesOf(hero);
                return ex == null ? 0 : ex.Count;
            }
            catch
            {
                return -1;
            }
        }

        private static string wifeSummary(Hero husband)
        {
            List<Hero> wives = WivesOf(husband);
            string text = "";
            for (int i = 0; i < wives.Count; i++)
            {
                if (i > 0)
                {
                    text += ", ";
                }
                text += NameOf(wives[i]);
            }
            return text;
        }

        public static string NameOf(Hero hero)
        {
            try
            {
                return hero == null ? "<none>" : hero.Name.ToString();
            }
            catch
            {
                return "<err>";
            }
        }

        // ── 反射访问私有字段 ────────────────────────────────────────

        private static FieldInfo SpouseField
        {
            get
            {
                if (_spouseField == null)
                {
                    _spouseField = typeof(Hero).GetField(
                        "_spouse", BindingFlags.Instance | BindingFlags.NonPublic);
                }
                return _spouseField;
            }
        }

        private static FieldInfo ExSpousesField
        {
            get
            {
                if (_exSpousesField == null)
                {
                    _exSpousesField = typeof(Hero).GetField(
                        "_exSpouses", BindingFlags.Instance | BindingFlags.NonPublic);
                }
                return _exSpousesField;
            }
        }

        public static Hero GetSpouseRaw(Hero hero)
        {
            try
            {
                FieldInfo f = SpouseField;
                return f == null || hero == null ? null : f.GetValue(hero) as Hero;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>直接写 _spouse，绕开 setter 的"旧配偶降级 + 反向清空"副作用。</summary>
        public static bool SetSpouseRaw(Hero hero, Hero value)
        {
            try
            {
                FieldInfo f = SpouseField;
                if (f == null || hero == null)
                {
                    return false;
                }
                f.SetValue(hero, value);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("Polygamy.SetSpouseRaw failed", e);
                return false;
            }
        }

        public static MBList<Hero> ExSpousesOf(Hero hero)
        {
            try
            {
                FieldInfo f = ExSpousesField;
                return f == null || hero == null ? null : f.GetValue(hero) as MBList<Hero>;
            }
            catch
            {
                return null;
            }
        }
    }
}
