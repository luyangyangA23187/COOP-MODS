using System;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace CoopFamily
{
    /// <summary>
    /// 多配偶（后宫）的数据维护。
    ///
    /// 硬约束：原版 Hero.Spouse 只有一个槽位，而且它的 setter 会把"旧配偶"塞进
    /// _exSpouses 并把旧配偶的反向指针清空（Hero.cs:827-850）；更麻烦的是
    /// "非空 -> 另一个非空"时它会把刚写进去的值再级联清掉（见 Hero.cs:833-849 的
    /// 反向 `spouse.Spouse = null` 会绕回来）。所以这里采用
    /// 「正妻占槽位 + 其余妻子单向指针」，而且**全部直接写 _spouse 字段**：
    ///
    ///     丈夫._spouse     = 正妻（第一个娶的，双向）
    ///     其他妻子._spouse = 丈夫（单向，绕开 setter，不产生 exSpouse 污染）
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

        /// <summary>反射字段能不能解析出来。Install 时先校验，对不上就别启用多配偶。</summary>
        public static bool ProbeFields()
        {
            return SpouseField != null && ExSpousesField != null;
        }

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

        /// <summary>
        /// 这一对里「后宫主」是谁——保留正妻槽位的那位。**不要按参数先后判**：
        /// 结婚的 barter 路径固定是 `MarriageAction.Apply(被求婚的一方, 求婚的一方)`
        /// （MarriageBarterable.cs:118-121），抢婚时 firstHero 是新娘，按先手取锚点会把
        /// 前夫当成正妻、把新郎当成妾室。
        ///
        /// 规则：玩家方优先（多玩家时各自的家族）；否则男的一侧（一妻多妾的语义）；
        /// 同性配对时取「已经有配偶」的那位（保住已有的后宫）。
        /// </summary>
        public static Hero ChooseAnchor(Hero firstHero, Hero secondHero)
        {
            if (firstHero == null || secondHero == null || ReferenceEquals(firstHero, secondHero))
            {
                return null;
            }

            if (FamilyRules.IsPlayerHero(firstHero))
            {
                return firstHero;
            }
            if (FamilyRules.IsPlayerHero(secondHero))
            {
                return secondHero;
            }

            if (firstHero.IsFemale != secondHero.IsFemale)
            {
                return firstHero.IsFemale ? secondHero : firstHero;
            }

            // 这里必须读裸字段：服务端婚姻 barter 期间 SpouseGatePrefix 会让
            // Hero.get_Spouse 全部返回 null（见 PolygamyPatches），读属性会判成双方都未婚。
            if (GetSpouseRaw(firstHero) != null)
            {
                return firstHero;
            }
            if (GetSpouseRaw(secondHero) != null)
            {
                return secondHero;
            }
            return null;
        }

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
                    if (ReferenceEquals(GetSpouseRaw(h), husband))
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
        ///   1) 玩家.Spouse 指向活着的正妻（优先沿用当前值 = 第一个娶的）
        ///   2) 其余妻子单向指向玩家
        ///   3) 双方的 _exSpouses 里不许留着现任配偶
        /// 任何可能破坏关系的原版行为（结婚、丧偶、读档）之后调用一次即可。
        ///
        /// 这里连正妻槽位也走裸写：Hero.Spouse 的 setter 在"换一个非空配偶"时会把
        /// 新值再级联清掉（见 Hero.cs:827-850），修指针用它只会把状态修坏。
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

            // 同上：Repair 会在 gate 内被调用（婚后修复），读属性会读到 null。
            Hero primary = GetSpouseRaw(husband);
            // 正妻必须真的是"指向自己的那一批"之一：读档/抢婚之后可能出现
            // husband.Spouse 是一个已经改嫁给别人的英雄，此时不能把她从别人手里抢回来。
            if (primary == null || !primary.IsAlive || !wives.Contains(primary))
            {
                primary = wives[0];
            }

            bool primaryFixed = false;
            if (!ReferenceEquals(GetSpouseRaw(husband), primary))
            {
                if (GetSpouseRaw(husband) == null)
                {
                    // 槽位空着时走原版 setter：没有级联风险（旧配偶为 null），
                    // 而且 Coop 会把这次「提正妻」广播给客户端，百科才不会一直按
                    // "第一位妻子"猜。旧指针无效/已改嫁的场景仍然只能裸写。
                    husband.Spouse = primary;
                }
                else
                {
                    SetSpouseRaw(husband, primary);
                }
                primaryFixed = true;
            }
            if (!ReferenceEquals(GetSpouseRaw(primary), husband))
            {
                SetSpouseRaw(primary, husband);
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

        /// <summary>
        /// 死者身上还挂着配偶指针时，先把该清的裸清掉（在 HeroKilledEvent 里调）。
        ///
        /// 时序：KillCharacterAction 先 MakeDead、再派发 HeroKilledEvent，**之后**才执行
        /// `victim.Spouse = null`（KillCharacterAction.cs:144-148）。那条 setter 会反向
        /// 调 `spouse.Spouse = null`，把在世一方的槽位也清掉：
        ///   · 正妻死了 —— 我们在事件里刚提上来的新正妻随后被清掉；
        ///   · 妾室死了 —— 死者的单向指针指回丈夫，反向清掉的是**正妻槽位**。
        /// 这里提前把死者的指针裸清，原版那句就会因为 `Spouse == null` 直接跳过级联，
        /// 存活一方的状态交给 Repair/RepairAll 收拾。
        /// 返回死者在世的配偶（没有就 null），方便调用方顺手修一次。
        /// </summary>
        public static Hero DetachDeadSpouse(Hero dead)
        {
            if (dead == null)
            {
                return null;
            }

            try
            {
                Hero spouse = GetSpouseRaw(dead);
                if (spouse == null || ReferenceEquals(spouse, dead))
                {
                    return null;
                }

                bool occupiesSlot = ReferenceEquals(GetSpouseRaw(spouse), dead);
                SetSpouseRaw(dead, null);

                if (occupiesSlot && spouse.IsAlive)
                {
                    // 死者在世一方的槽位上：槽位留空，随后由 Repair 从剩下的单向
                    // 妾室里挑一位；前配偶照原版记进 exSpouses。
                    SetSpouseRaw(spouse, null);
                    AddExSpouse(spouse, dead);
                }

                Log.Info("polygamy detach dead spouse: " + NameOf(dead) + " <- " + NameOf(spouse)
                    + " occupiesSlot=" + occupiesSlot);

                return spouse.IsAlive ? spouse : null;
            }
            catch (Exception e)
            {
                Log.Error("Polygamy.DetachDeadSpouse failed", e);
                return null;
            }
        }

        /// <summary>
        /// 把 ex 记进 hero 的 _exSpouses（去重）。公开是因为客户端应用配偶文档时
        /// 也要把服务端那份"已故/前任配偶"落到本地（Coop 不自动同步这个字段）。
        /// </summary>
        public static void AddExSpouse(Hero hero, Hero ex)
        {
            try
            {
                MBList<Hero> list = ExSpousesOf(hero);
                if (list == null || ex == null)
                {
                    return;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    if (ReferenceEquals(list[i], ex))
                    {
                        return;
                    }
                }
                list.Add(ex);
            }
            catch (Exception e)
            {
                Log.Error("Polygamy.AddExSpouse failed", e);
            }
        }

        /// <summary>
        /// 兜底修复：把玩家英雄和玩家家族成员的婚姻关系拉回合法状态。
        /// 注意：**不再由日 tick 调用**（每日纠偏已随"双权威"删除），
        /// 现在只有 PolygamySelfTest 的离线自检会用它验证 Repair 本身。
        /// </summary>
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
