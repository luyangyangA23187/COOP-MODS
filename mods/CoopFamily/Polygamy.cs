using System;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace CoopFamily
{
    /// <summary>Hero.Spouse setter 会移动旧配偶、反向清指针并在非空换非空时级联清新值，必须裸写 _spouse；PregnancyCampaignBehavior 只认 hero.Spouse。</summary>
    internal static class Polygamy
    {
        private static FieldInfo _spouseField;
        private static FieldInfo _exSpousesField;

        public static bool ProbeFields()
        {
            return SpouseField != null && ExSpousesField != null;
        }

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
                // 不抢族长：否则会留下无主家族。
                if (otherSide.Clan != null && otherSide.Clan.Leader == otherSide)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>MarriageAction.Apply 固定为(被求婚方, 求婚方)；抢婚时 firstHero 是新娘，锚点不能按参数先后选。</summary>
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

            // 必须读裸字段：服务端婚姻 barter 期间 SpouseGatePrefix 让 `Hero.get_Spouse` 全部返回 null，读属性会判成双方都未婚。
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

            Hero primary = GetSpouseRaw(husband);
            // 正妻必须是「指向自己的那一批」之一：读档/抢婚后 husband.Spouse 可能已改嫁别人，不能从别人手里抢回来。
            if (primary == null || !primary.IsAlive || !wives.Contains(primary))
            {
                primary = wives[0];
            }

            bool primaryFixed = false;
            if (!ReferenceEquals(GetSpouseRaw(husband), primary))
            {
                if (GetSpouseRaw(husband) == null)
                {
                    // 槽位空着时走原版 setter：没有级联风险（旧配偶为 null），且 Coop 会把这次「提正妻」广播给客户端。
                    // 旧指针无效/已改嫁的场景仍然只能裸写。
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

        /// <summary>KillCharacterAction 派发 HeroKilledEvent 后才 victim.Spouse = null；必须提前裸清，否则 setter 会反向清存活方正妻槽。</summary>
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

        /// <summary>Coop 不同步 _exSpouses；客户端应用文档也需调用。</summary>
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

        public static bool RemoveExSpouse(Hero hero, Hero ex)
        {
            bool removed = false;
            try
            {
                MBList<Hero> list = ExSpousesOf(hero);
                if (list == null || ex == null)
                {
                    return false;
                }
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    if (ReferenceEquals(list[i], ex))
                    {
                        list.RemoveAt(i);
                        removed = true;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("Polygamy.RemoveExSpouse failed", e);
            }
            return removed;
        }

        public static void RepairAll(string stage)
        {
            if (!Enabled)
            {
                return;
            }
            try
            {
                // 不能只修 `Hero.MainHero`：专用服务器上它只是「某一个」玩家，第二个玩家的单向指针永远修不到。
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
