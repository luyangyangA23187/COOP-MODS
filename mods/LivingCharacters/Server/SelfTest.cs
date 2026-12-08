using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    internal static class SelfTest
    {
        public static void MaybeRun()
        {
            try
            {
                string dir = Config.ResolveCoopDataDir();
                if (string.IsNullOrEmpty(dir))
                {
                    Log.Info("[selftest] no data dir");
                    return;
                }
                string path = Path.Combine(dir, "LivingCharacters.selftest");
                Log.Info("[selftest] check dir=" + dir + " exists=" + File.Exists(path));
                if (!File.Exists(path))
                {
                    return;
                }

                Run();
                File.Move(path, path + ".done");
            }
            catch (Exception e)
            {
                Log.Error("[selftest] failed", e);
            }
        }

        private static void Run()
        {
            Log.Info("[selftest] begin");
            Log.Info("[selftest] target method=" + TargetScorePatch.VerifyTarget()
                + " patched=" + TargetScorePatch.Installed
                + " marriage=BeforeHeroesMarried");
            Log.Info("[selftest] records=" + MemoryStore.Instance.Count);

            List<Hero> leaders = new List<Hero>();
            try
            {
                foreach (Hero hero in Hero.AllAliveHeroes)
                {
                    if (hero == null || string.IsNullOrEmpty(hero.StringId))
                    {
                        continue;
                    }
                    if (!hero.IsClanLeader || hero.Clan == null || hero.MapFaction == null)
                    {
                        continue;
                    }
                    leaders.Add(hero);
                }
            }
            catch (Exception e)
            {
                Log.Error("[selftest] enumerate leaders failed", e);
            }

            if (leaders.Count < 2)
            {
                Log.Warn("[selftest] not enough clan leaders");
                Log.Info("[selftest] end");
                return;
            }

            Hero a = leaders[0];
            Hero b = null;
            bool warring = false;
            for (int i = 1; i < leaders.Count; i++)
            {
                Hero candidate = leaders[i];
                if (candidate == a || candidate.Clan == a.Clan)
                {
                    continue;
                }
                bool atWar = false;
                try
                {
                    atWar = FactionManager.IsAtWarAgainstFaction(a.MapFaction, candidate.MapFaction);
                }
                catch
                {
                    // ignore
                }
                if (b == null)
                {
                    b = candidate;
                }
                if (atWar)
                {
                    b = candidate;
                    warring = true;
                    break;
                }
            }

            if (b == null)
            {
                Log.Warn("[selftest] no second clan leader");
                Log.Info("[selftest] end");
                return;
            }

            PersonalityVector v = PersonalityCalculator.Compute(a);
            List<string> tags = PersonalityCalculator.GetTags(a);
            string combined = PersonalityCalculator.GetCombined(a);
            Log.Info("[selftest] hero=" + Name(a) + " " + v.Describe()
                + " tags=" + string.Join(",", tags.ToArray())
                + " combined=" + combined);
            Log.Info("[selftest] pair=" + Name(a) + " -> " + Name(b)
                + " warring=" + warring);

            float before = MemoryStore.Instance.GetImpression(a, b).Affinity;
            MemoryStore.Instance.Record("selftest", a, b, 0.95f, 1.0f, "selftest strong memory");
            float after = MemoryStore.Instance.GetImpression(a, b).Affinity;
            Log.Info("[selftest] affinity " + F(before) + " -> " + F(after)
                + " records=" + MemoryStore.Instance.Count);

            Log.Info("[selftest] third-party dry run: attacker=" + Name(a) + " defender=" + Name(b));
            ThirdPartyIntervention.DryRun(a, b, 10);

            Log.Info("[selftest] end");
        }

        private static string Name(Hero hero)
        {
            try { return hero.Name == null ? hero.StringId : hero.Name.ToString(); }
            catch { return "?"; }
        }

        private static string F(float v)
        {
            return v.ToString("0.000", CultureInfo.InvariantCulture);
        }
    }
}
