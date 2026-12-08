using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.SaveSystem;

namespace CoopFamily
{
    /// <summary>Hero.Clan/_birthDay 由 Coop AutoSync 同步；客户端再写会与服务端不一致，监听只能在服务端执行。</summary>
    public class FamilyBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            CampaignEvents.OnGivenBirthEvent.AddNonSerializedListener(this, OnGivenBirth);
            CampaignEvents.DailyTickHeroEvent.AddNonSerializedListener(this, OnDailyTickHero);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
            CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, OnHeroKilled);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private static void OnGivenBirth(Hero mother, List<Hero> children, int stillbornCount)
        {
            try
            {
                if (!Env.IsServer)
                {
                    return;
                }

                if (!Config.Current.ChildJoinsMotherClan)
                {
                    return;
                }

                if (mother == null || children == null || children.Count == 0)
                {
                    return;
                }

                Clan target = mother.Clan;
                if (target == null)
                {
                    return;
                }

                int moved = 0;
                foreach (Hero child in children)
                {
                    if (child == null || !child.IsAlive || child.Clan == target)
                    {
                        continue;
                    }
                    child.Clan = target;
                    moved++;
                }

                if (moved > 0)
                {
                    Log.Info("birth: moved " + moved + " child(ren) to mother's clan " + target.Name);
                }
            }
            catch (Exception e)
            {
                Log.Error("OnGivenBirth failed", e);
            }
        }

        private static void OnDailyTick()
        {
            try
            {
                if (!Env.IsServer)
                {
                    return;
                }

                Diagnostics.LogPregnancyDaily();

                // 日 tick 不推演指针（服务端只在拓扑真变了的地方改指针并整份发文档），这里只保留清掉泄漏门深度的防御动作。
                Polygamy.ResetGate();
            }
            catch (Exception e)
            {
                Log.Error("OnDailyTick failed", e);
            }
        }

        private static void OnHeroKilled(Hero victim, Hero killer, KillCharacterAction.KillCharacterActionDetail detail, bool showNotification)
        {
            try
            {
                if (!Env.IsServer || !Config.Current.AllowMultipleSpouses)
                {
                    return;
                }

                // 大战死亡频繁，不能每次都全量 RepairAll。
                if (!IsPolygamyRelevantDeath(victim))
                {
                    return;
                }

                // 必须赶在 KillCharacterAction 执行 `victim.Spouse = null` 之前裸清死者指针，
                // 否则那条 setter 会反向清掉存活一方的槽位（丧偶会把刚提上来的正妻、甚至整个正妻槽清空）。
                Hero survivor = Polygamy.DetachDeadSpouse(victim);
                if (survivor != null)
                {
                    Polygamy.Repair(survivor, "heroKilled");
                }

                Polygamy.ResetGate();

                // 指针修完即权威状态定稿：整份配偶图广播，客户端只按字段落指针，不重放原版 setter 的级联。
                SpouseSync.PublishAll("heroKilled");
            }
            catch (Exception e)
            {
                Log.Error("OnHeroKilled (polygamy repair) failed", e);
            }
        }

        private static bool IsPolygamyRelevantDeath(Hero victim)
        {
            if (victim == null)
            {
                return false;
            }

            try
            {
                if (FamilyRules.IsPlayerHero(victim) || FamilyRules.IsPlayerClanHero(victim))
                {
                    return true;
                }

                Hero spouse = Polygamy.GetSpouseRaw(victim);
                if (spouse == null || !spouse.IsAlive)
                {
                    return false;
                }
                if (FamilyRules.IsPlayerHero(spouse) || FamilyRules.IsPlayerClanHero(spouse))
                {
                    return true;
                }

                // 0 玩家服务器 / 玩家表未就绪时 IsPlayerHero 认不出人，但「有多位妻子」本身就是危险信号。
                return Polygamy.WifeCount(spouse) > 1;
            }
            catch
            {
                return true;
            }
        }

        private static void OnDailyTickHero(Hero hero)
        {
            try
            {
                if (!Env.IsServer || !Config.Current.EnableFastGrowth)
                {
                    return;
                }

                if (hero == null || !hero.IsAlive)
                {
                    return;
                }

                if (hero.Mother == null && hero.Father == null)
                {
                    return;
                }

                Config cfg = Config.Current;
                int daysInYear = Math.Max(1, CampaignTime.DaysInYear);

                float adultAge = Math.Max(1f, Campaign.Current.Models.AgeModel.HeroComesOfAge);
                float stopAge = Math.Min(Math.Max(1f, cfg.GrowthStopAge), adultAge);

                if (hero.Age < 1f / daysInYear)
                {
                    return;
                }

                if (hero.Age >= stopAge)
                {
                    return;
                }

                int want = Math.Max(0, cfg.GrowthDaysPerDay);
                int roomLeft = Math.Max(0, (int)Math.Floor((stopAge - hero.Age) * daysInYear));
                int delta = Math.Min(want, roomLeft);

                if (delta <= 0)
                {
                    return;
                }

                hero.SetBirthDay(hero.BirthDay - CampaignTime.Days(delta));
            }
            catch (Exception e)
            {
                Log.Error("OnDailyTickHero failed", e);
            }
        }
    }
}
