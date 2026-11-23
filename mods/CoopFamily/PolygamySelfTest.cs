#if NET6_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.Library;

namespace CoopFamily
{
    /// <summary>
    /// 服务器端多配偶自检。
    ///
    /// 没有客户端也能验证机制：在 CopoData 目录放一个空文件 CoopFamily.selftest，
    /// 服务器加载完战役就会自动跑一遍，跑完把标记改名成 .done（不会重复执行）。
    ///
    /// ⚠ 自检会把玩家真的娶两个 NPC、并把她俩搬进玩家家族——**必须在一份存档副本上跑**
    ///    （server-config.json 的 saveName 指向副本），跑完直接关服丢弃即可。
    /// </summary>
    internal static class PolygamySelfTest
    {
        public static void RunIfRequested()
        {
            string dir;
            try
            {
                dir = CoopConfig.ResolveCoopDataDir();
            }
            catch (Exception e)
            {
                Log.Error("[selftest] resolve data dir failed", e);
                return;
            }

            string flag = Path.Combine(dir, "CoopFamily.selftest");
            if (!File.Exists(flag))
            {
                return;
            }

            string spec = "";
            try
            {
                spec = File.ReadAllText(flag).Trim();
            }
            catch
            {
                // 读不到就当空
            }

            try
            {
                File.Move(flag, flag + ".done");
            }
            catch
            {
                // 改名失败也无所谓，后面用内存标记防重
            }

            try
            {
                Run(spec);
            }
            catch (Exception e)
            {
                Log.Error("[selftest] failed", e);
            }
        }

        /// <summary>
        /// spec 格式：
        ///   ""              -> 对 Hero.MainHero 做完整自检（会改存档！）
        ///   "名字"          -> 对指定英雄做完整自检
        ///   "report"        -> 只报告 MainHero 现状，不改
        ///   "report:名字"   -> 只报告指定英雄现状，不改
        /// </summary>
        private static void Run(string spec)
        {
            bool reportOnly = false;
            string name = spec ?? "";

            if (name.StartsWith("report", StringComparison.OrdinalIgnoreCase))
            {
                reportOnly = true;
                int colon0 = name.IndexOf(':');
                name = colon0 >= 0 ? name.Substring(colon0 + 1).Trim() : "";
            }

            // 支持 "marry:玩家英雄id:目标英雄id" —— 指定两个英雄直接结婚（持久化到存档）
            if (name.StartsWith("marry:", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = name.Substring(6).Split(
                    new char[] { ':', '+', '|' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2)
                {
                    Log.Info("[selftest] marry 需要两个 id，例如 marry:Hero_Player2863:lord_1_31");
                    return;
                }
                MarryByIds(parts[0].Trim(), parts[1].Trim());
                return;
            }

            // 支持 "list:关键词" —— 只列出匹配的英雄（名字/id/家族/王国/配偶），不改任何东西
            if (name.StartsWith("list", StringComparison.OrdinalIgnoreCase))
            {
                int colonL = name.IndexOf(':');
                string keyword = colonL >= 0 ? name.Substring(colonL + 1).Trim() : "";
                DumpHeroes(keyword);
                return;
            }

            // 支持 "players" —— 多玩家诊断：玩家表、玩家英雄、玩家家族、修一遍多配偶指针。
            // "players:break" 会先把每个玩家英雄的「正妻指针」清掉，再交给 RepairAll 修，
            // 用来验证修复逻辑真的覆盖到"非 MainHero 的第二个玩家"。
            if (name.StartsWith("players", StringComparison.OrdinalIgnoreCase))
            {
                bool breakPointers = name.IndexOf(':') >= 0;

                Log.Info("[selftest] ===== players begin =====");
                Diagnostics.DumpPlayerState();

                if (breakPointers)
                {
                    List<Hero> players = FamilyRules.PlayerHeroes();
                    for (int i = 0; i < players.Count; i++)
                    {
                        Hero each = players[i];
                        if (each == null || !each.IsAlive)
                        {
                            continue;
                        }
                        List<Hero> wives = Polygamy.WivesOf(each);
                        Polygamy.SetSpouseRaw(each, null);
                        Log.Info("[selftest] broke primary pointer of " + Polygamy.NameOf(each)
                            + " (wives were " + wives.Count + ")");
                    }
                    Diagnostics.DumpPlayerState();
                }

                Polygamy.RepairAll("selftest");
                Diagnostics.DumpPlayerState();
                Log.Info("[selftest] ===== players end =====");
                return;
            }

            // 支持 "名字:3" —— 指定最终配偶总数（默认 3）
            int desired = 3;
            int colon = name.LastIndexOf(':');
            if (colon > 0)
            {
                int parsed;
                if (int.TryParse(name.Substring(colon + 1).Trim(), out parsed) && parsed > 0 && parsed <= 10)
                {
                    desired = parsed;
                    name = name.Substring(0, colon).Trim();
                }
            }

            bool doSteal = string.IsNullOrEmpty(name);
            Hero player = string.IsNullOrEmpty(name) ? FamilyRules.LocalPlayerHero() : FindHeroByName(name);

            if (player == null)
            {
                Log.Info("[selftest] 找不到英雄 '" + name + "'，当前存档的英雄里有这些名字：");
                DumpNames();
                return;
            }

            // 先问一次玩家表，再打印（第一次调用会完成解析）
            bool isPlayer = FamilyRules.IsPlayerHero(player);

            Log.Info("[selftest] ===== polygamy self test begin (" + (reportOnly ? "report" : "mutate") + ") =====");
            Log.Info("[selftest] target=" + Polygamy.NameOf(player)
                + " id=" + SafeStringId(player)
                + " female=" + player.IsFemale
                + " age=" + player.Age.ToString("0.0")
                + " clan=" + (player.Clan == null ? "<none>" : player.Clan.Name.ToString())
                + " isPlayerHero=" + isPlayer
                + " mainHero=" + Polygamy.NameOf(FamilyRules.SafeMainHero) + "(" + SafeStringId(FamilyRules.SafeMainHero) + ")"
                + " players=" + CoopPlayerBridge.Describe()
                + " polygamy=" + (Polygamy.Enabled ? "on" : "off")
                + " | " + Polygamy.Describe(player));

            if (reportOnly)
            {
                MBReadOnlyList<Hero> all = Hero.AllAliveHeroes;
                for (int i = 0; i < all.Count; i++)
                {
                    Hero h = all[i];
                    if (h != null && h.IsAlive && h.Spouse == player)
                    {
                        Log.Info("[selftest] spouse: " + Polygamy.NameOf(h)
                            + " female=" + h.IsFemale
                            + " age=" + h.Age.ToString("0.0")
                            + " clan=" + (h.Clan == null ? "<none>" : h.Clan.Name.ToString())
                            + " exSpouses=" + Polygamy.ExSpouseCount(h));
                    }
                }
                Log.Info("[selftest] ===== report end =====");
                return;
            }

            if (!Polygamy.Enabled)
            {
                Log.Info("[selftest] allowMultipleSpouses=false —— 先打开配置再跑自检");
                return;
            }

            // 自检要走通"结婚"，暂时关掉关系门槛
            int oldRelationGate = Config.Current.MinRelationForMarriage;
            Config.Current.MinRelationForMarriage = 0;

            try
            {
                List<Hero> candidates = FindCandidates(player);
                Log.Info("[selftest] candidates=" + candidates.Count
                    + " (looking for " + (!player.IsFemale ? "female" : "male") + " partners)"
                    + " | desiredTotal=" + desired);
                if (candidates.Count == 0)
                {
                    Log.Info("[selftest] 找不到合适的未婚对象，跳过");
                    return;
                }

                LogDiag(player, candidates[0]);

                int existing = Polygamy.WivesOf(player).Count;
                int need = desired - existing;
                Log.Info("[selftest] existing spouses=" + existing + ", need " + need + " more to reach " + desired);

                if (need <= 0)
                {
                    Log.Info("[selftest] 已经达到目标数量，不再结婚");
                }

                List<Hero> married = new List<Hero>();
                for (int i = 0; i < need && i < candidates.Count; i++)
                {
                    Hero target = candidates[i];
                    if (i > 0 || existing > 0)
                    {
                        Log.Info("[selftest] coop gate: TryValidatePair(married, " + Polygamy.NameOf(target) + ") -> "
                            + ValidatePair(player, target));
                    }

                    Marry(player, target, "spouse#" + (existing + i + 1));
                    if (ReferenceEquals(target.Spouse, player))
                    {
                        married.Add(target);
                    }
                }

                bool pass = true;
                pass &= Check("has " + desired + " spouses", Polygamy.WivesOf(player).Count == desired);
                for (int i = 0; i < married.Count; i++)
                {
                    pass &= Check("spouse#" + (i + 1) + " still points at " + Polygamy.NameOf(player),
                        married[i].Spouse == player);
                }
                pass &= Check("primary spouse alive", player.Spouse != null && player.Spouse.IsAlive);
                pass &= Check("exSpouses clean", Polygamy.ExSpouseCount(player) == 0);
                Log.Info("[selftest] RESULT: " + (pass ? "ALL PASS" : "SOME CHECKS FAILED")
                    + " | " + Polygamy.Describe(player));

                if (doSteal)
                {
                    TestStealMarriedWoman(player);
                }
            }
            finally
            {
                Config.Current.MinRelationForMarriage = oldRelationGate;
            }

            Log.Info("[selftest] ===== polygamy self test end =====");
        }

        private static string SafeStringId(Hero hero)
        {
            try
            {
                return hero == null ? "<null>" : hero.StringId;
            }
            catch
            {
                return "<err>";
            }
        }

        /// <summary>把婚姻判定拆开打印，卡在哪一条一眼就能看到。</summary>
        private static void LogDiag(Hero player, Hero partner)
        {
            try
            {
                bool isLeader = player.Clan != null && player.Clan.Leader == player;
                bool canMarryP = player.CanMarry();
                bool canMarryQ = partner.CanMarry();
                bool pairOk = Campaign.Current.Models.MarriageModel.IsCoupleSuitableForMarriage(player, partner);

                string courted = "-";
                try
                {
                    Hero c = Romance.GetCourtedHeroInOtherClan(player, partner);
                    courted = c == null ? "<null>" : Polygamy.NameOf(c);
                }
                catch (Exception e)
                {
                    courted = "err:" + e.GetType().Name;
                }

                Log.Info("[selftest] diag(" + Polygamy.NameOf(player) + " + " + Polygamy.NameOf(partner) + "):"
                    + " isLeader=" + isLeader
                    + " isLord=" + player.IsLord
                    + " active=" + player.IsActive
                    + " spouseAlive=" + (player.Spouse != null && player.Spouse.IsAlive)
                    + " canMarrySelf=" + canMarryP
                    + " canMarryTarget=" + canMarryQ
                    + " pairSuitable=" + pairOk
                    + " courtedElsewhere=" + courted
                    + " party=" + (player.PartyBelongedTo == null ? "<none>" : player.PartyBelongedTo.Name.ToString()));
            }
            catch (Exception e)
            {
                Log.Error("[selftest] diag failed", e);
            }
        }

        /// <summary>按 StringId 找英雄（会去掉 "Hero_" 前缀，和存档 json 里的写法对齐）。</summary>
        private static Hero FindHeroById(string id)
        {
            string key = id.StartsWith("Hero_", StringComparison.OrdinalIgnoreCase) ? id.Substring(5) : id;

            MBReadOnlyList<Hero> all = Hero.AllAliveHeroes;
            for (int i = 0; i < all.Count; i++)
            {
                Hero h = all[i];
                if (h == null || !h.IsAlive)
                {
                    continue;
                }
                if (string.Equals(h.StringId, key, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(h.StringId, id, StringComparison.OrdinalIgnoreCase))
                {
                    return h;
                }
            }
            return null;
        }

        /// <summary>按 id 把两个英雄结成夫妻（不校验目标是否已在别处出现过，直接落 MarriageAction）。</summary>
        private static void MarryByIds(string idA, string idB)
        {
            Log.Info("[selftest] ===== manual marry begin =====");

            Hero a = FindHeroById(idA);
            Hero b = FindHeroById(idB);

            Log.Info("[selftest] resolve " + idA + " -> " + DescribeHero(a));
            Log.Info("[selftest] resolve " + idB + " -> " + DescribeHero(b));

            if (a == null || b == null)
            {
                Log.Info("[selftest] 有一方找不到（可能已死亡/未生成）");
                return;
            }

            if (!Polygamy.Enabled)
            {
                Log.Info("[selftest] allowMultipleSpouses=false，仍会尝试结婚");
            }

            int oldRelationGate = Config.Current.MinRelationForMarriage;
            Config.Current.MinRelationForMarriage = 0;

            try
            {
                Hero playerSide = FamilyRules.IsPlayerHero(a) ? a : (FamilyRules.IsPlayerHero(b) ? b : a);
                Hero target = ReferenceEquals(playerSide, a) ? b : a;

                bool suitable = Campaign.Current != null && Campaign.Current.Models != null
                    && Campaign.Current.Models.MarriageModel.IsCoupleSuitableForMarriage(playerSide, target);
                Log.Info("[selftest] suitable=" + suitable
                    + " relation=" + playerSide.GetRelation(target)
                    + " player=" + Polygamy.NameOf(playerSide)
                    + " target=" + Polygamy.NameOf(target));

                MarriageAction.Apply(playerSide, target, false);
                Polygamy.Repair(playerSide, "manualMarry");

                Log.Info("[selftest] after: " + Polygamy.Describe(playerSide)
                    + " | target.Spouse=" + Polygamy.NameOf(target.Spouse)
                    + " | target.clan=" + (target.Clan == null ? "<none>" : target.Clan.Name.ToString()));
            }
            finally
            {
                Config.Current.MinRelationForMarriage = oldRelationGate;
            }

            Log.Info("[selftest] ===== manual marry end =====");
        }

        private static string DescribeHero(Hero h)
        {
            if (h == null)
            {
                return "<not found>";
            }
            return Polygamy.NameOf(h)
                + " id=" + SafeStringId(h)
                + " female=" + h.IsFemale
                + " age=" + h.Age.ToString("0.0")
                + " clan=" + (h.Clan == null ? "<none>" : h.Clan.Name.ToString())
                + " isLeader=" + (h.Clan != null && h.Clan.Leader == h)
                + " spouse=" + Polygamy.NameOf(h.Spouse)
                + " isPlayer=" + FamilyRules.IsPlayerHero(h);
        }

        /// <summary>按名字关键词列出英雄（给"某某的 id 是多少"这种问题用）。</summary>
        private static void DumpHeroes(string keyword)
        {
            int shown = 0;
            MBReadOnlyList<Hero> all = Hero.AllAliveHeroes;
            for (int i = 0; i < all.Count && shown < 60; i++)
            {
                Hero h = all[i];
                if (h == null || !h.IsAlive)
                {
                    continue;
                }

                try
                {
                    string name = h.Name.ToString();
                    if (!string.IsNullOrEmpty(keyword)
                        && name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) < 0
                        && h.StringId.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }

                    string clan = h.Clan == null ? "<none>" : h.Clan.Name.ToString();
                    string kingdom = h.Clan == null || h.Clan.Kingdom == null
                        ? "<none>"
                        : h.Clan.Kingdom.Name.ToString();

                    Log.Info("[selftest] hero: name=" + name
                        + " id=" + h.StringId
                        + " clan=" + clan
                        + " kingdom=" + kingdom
                        + " isLeader=" + (h.Clan != null && h.Clan.Leader == h)
                        + " isLord=" + h.IsLord
                        + " female=" + h.IsFemale
                        + " age=" + h.Age.ToString("0.0")
                        + " spouse=" + Polygamy.NameOf(h.Spouse)
                        + " isPlayer=" + FamilyRules.IsPlayerHero(h));
                    shown++;
                }
                catch
                {
                    // ignore
                }
            }
            Log.Info("[selftest] dumped " + shown + " heroes for keyword '" + keyword + "'");
        }

        private static Hero FindHeroByName(string name)
        {
            MBReadOnlyList<Hero> all = Hero.AllAliveHeroes;
            for (int i = 0; i < all.Count; i++)
            {
                Hero h = all[i];
                if (h == null || !h.IsAlive)
                {
                    continue;
                }
                string n;
                try
                {
                    n = h.Name.ToString();
                }
                catch
                {
                    continue;
                }
                if (!string.IsNullOrEmpty(n) && n.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return h;
                }
            }
            return null;
        }

        private static void DumpNames()
        {
            List<string> names = new List<string>();
            MBReadOnlyList<Hero> all = Hero.AllAliveHeroes;
            for (int i = 0; i < all.Count && names.Count < 80; i++)
            {
                Hero h = all[i];
                if (h == null || !h.IsAlive || !h.IsLord)
                {
                    continue;
                }
                try
                {
                    names.Add(h.Name.ToString());
                }
                catch
                {
                    // ignore
                }
            }
            Log.Info("[selftest] lords(" + names.Count + "): " + string.Join(", ", names.ToArray()));
        }

        private static void Marry(Hero player, Hero wife, string label)
        {
            Log.Info("[selftest] marrying " + label + ": " + Polygamy.NameOf(wife)
                + " age=" + wife.Age.ToString("0.0")
                + " clan=" + (wife.Clan == null ? "<none>" : wife.Clan.Name.ToString()));

            MarriageAction.Apply(player, wife, false);

            Log.Info("[selftest] " + label + " done | player: " + Polygamy.Describe(player)
                + " | wife.Spouse=" + Polygamy.NameOf(wife.Spouse)
                + " | player.Spouse=" + Polygamy.NameOf(player.Spouse));
        }

        /// <summary>抢一个已经结婚的女领主：她应该变成玩家的妻子，前夫掉关系、配偶指针清空。</summary>
        private static void TestStealMarriedWoman(Hero player)
        {
            Log.Info("[selftest] ----- steal married woman -----");

            if (!Config.Current.AllowMarryMarriedTarget)
            {
                Log.Info("[selftest] allowMarryMarriedTarget=false，跳过抢婚用例");
                return;
            }

            Hero target = null;
            Hero exHusband = null;

            MBReadOnlyList<Hero> all = Hero.AllAliveHeroes;
            for (int i = 0; i < all.Count; i++)
            {
                Hero h = all[i];
                if (h == null || h == player || h.IsFemale == player.IsFemale || !h.IsAlive || h.IsChild)
                {
                    continue;
                }
                if (h.Age < 18f || h.Spouse == null || h.Spouse == player)
                {
                    continue;
                }
                if (h.Clan == null || h.Clan == player.Clan || h.Clan.Leader == h)
                {
                    continue;
                }
                if (!h.IsLord || h.IsNotable || h.IsTemplate || h.IsMinorFactionHero || h.IsPrisoner)
                {
                    continue;
                }
                if (!h.CanMarry())
                {
                    continue;
                }
                target = h;
                exHusband = h.Spouse;
                break;
            }

            if (target == null || exHusband == null)
            {
                Log.Info("[selftest] 找不到可抢的已婚女领主，跳过");
                return;
            }

            int penalty = Config.Current.ExHusbandRelationPenalty;
            int relBefore = player.GetRelation(exHusband);
            PolygamyPatches.LastExHusbandRelationDelta = int.MinValue;

            Log.Info("[selftest] target=" + Polygamy.NameOf(target)
                + " (married to " + Polygamy.NameOf(exHusband) + ")"
                + " age=" + target.Age.ToString("0.0")
                + " clan=" + (target.Clan == null ? "<none>" : target.Clan.Name.ToString())
                + " | relation to ex-husband=" + relBefore);

            Log.Info("[selftest] coop gate: TryValidatePair(married player, married " + Polygamy.NameOf(target) + ") -> "
                + ValidatePair(player, target));

            MarriageAction.Apply(player, target, false);

            bool pass = true;
            pass &= Check("stolen woman is now a wife", Polygamy.WivesOf(player).Contains(target));
            pass &= Check("stolen woman points at player", target.Spouse == player);
            pass &= Check("stolen woman in player clan", target.Clan == player.Clan);
            pass &= Check("ex-husband has no spouse", exHusband.Spouse == null);
            pass &= Check("penalty applied (delta " + PolygamyPatches.LastExHusbandRelationDelta + ", want " + penalty + ")",
                PolygamyPatches.LastExHusbandRelationDelta == penalty);

            Log.Info("[selftest] steal checks: " + (pass ? "PASS" : "FAIL")
                + " | player: " + Polygamy.Describe(player)
                + " | ex-husband relation=" + player.GetRelation(exHusband));
        }

        private static void Verify(Hero player, Hero wife1, Hero wife2, int expectedWives)
        {
            List<Hero> wives = Polygamy.WivesOf(player);

            bool pass = true;
            pass &= Check("wife#1 still points at player", wife1.Spouse == player);
            pass &= Check("wife#2 points at player", wife2.Spouse == player);
            pass &= Check("player.Spouse is alive", player.Spouse != null && player.Spouse.IsAlive);
            pass &= Check("player has " + expectedWives + " wives", wives.Count == expectedWives);
            pass &= Check("wife#1 in player clan", wife1.Clan == player.Clan);
            pass &= Check("wife#2 in player clan", wife2.Clan == player.Clan);
            pass &= Check("exSpouses list is clean", Polygamy.ExSpouseCount(player) == 0);
            pass &= Check("wife#1 exSpouses is clean", Polygamy.ExSpouseCount(wife1) == 0);

            Log.Info("[selftest] final: " + Polygamy.Describe(player));
            Log.Info("[selftest] RESULT: " + (pass ? "ALL PASS" : "SOME CHECKS FAILED"));
        }

        private static bool Check(string label, bool ok)
        {
            Log.Info("[selftest] " + (ok ? "PASS" : "FAIL") + " - " + label);
            return ok;
        }

        private static List<Hero> FindCandidates(Hero player)
        {
            List<Hero> result = new List<Hero>();
            try
            {
                MBReadOnlyList<Hero> all = Hero.AllAliveHeroes;
                for (int i = 0; i < all.Count; i++)
                {
                    Hero h = all[i];
                    if (h == null || h == player || h.IsFemale == player.IsFemale || !h.IsAlive || h.IsChild)
                    {
                        continue;
                    }
                    if (h.Age < 18f || h.Spouse != null)
                    {
                        continue;
                    }
                    if (h.Clan == null || h.Clan == player.Clan || h.Clan.Leader == h)
                    {
                        continue;
                    }
                    if (!h.IsLord || h.IsNotable || h.IsTemplate || h.IsMinorFactionHero || h.IsPrisoner)
                    {
                        continue;
                    }
                    if (!h.CanMarry())
                    {
                        continue;
                    }
                    if (Math.Abs(h.Age - player.Age) > 25f)
                    {
                        continue;
                    }
                    result.Add(h);
                }
            }
            catch (Exception e)
            {
                Log.Error("[selftest] FindCandidates failed", e);
            }
            return result;
        }

        /// <summary>直接调用 Coop 的 RomanceAuthority.TryValidatePair，看多配偶补丁有没有生效。</summary>
        private static string ValidatePair(Hero player, Hero target)
        {
            try
            {
                Assembly gameInterface = HarmonyBridge.FindLoaded("GameInterface");
                if (gameInterface == null)
                {
                    return "GameInterface not loaded";
                }

                Type type = gameInterface.GetType(
                    "GameInterface.Services.Heroes.RomanceFlow.RomanceAuthority", false);
                if (type == null)
                {
                    return "RomanceAuthority not found";
                }

                MethodInfo method = type.GetMethod(
                    "TryValidatePair", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (method == null)
                {
                    return "TryValidatePair not found";
                }

                object[] args = new object[] { player, target, null };
                object result = method.Invoke(null, args);
                return "result=" + result + " reason=" + (args[2] ?? "<null>");
            }
            catch (Exception e)
            {
                return "invoke failed: " + e.GetType().Name + ": " + e.Message;
            }
        }
    }
}
#endif
