using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.SaveSystem;

namespace CoopFamily
{
    /// <summary>
    /// 由本模组注册的战役行为：
    ///   1) 出生后把孩子改到母亲家族（Coop 的服务端实现默认写死父族）
    ///   2) 孩子快速成长（每天加若干「年龄天」，到设定年龄封顶）
    ///
    /// 两个监听都只在服务端执行——客户端的 Hero.Clan / Hero.BirthDay 由 Coop
    /// 的 AutoSync 自动同步过来（HeroSync 里有 Clan、_birthDay），所以客户端
    /// 再改一次只会制造不一致。
    /// </summary>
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
            // 无自有状态，无需存档
        }

        private static void OnGivenBirth(Hero mother, List<Hero> children, int stillbornCount)
        {
            try
            {
                if (!CoopEnv.IsServer)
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
                if (!CoopEnv.IsServer || !Config.Current.AllowMultipleSpouses)
                {
                    return;
                }

                Polygamy.ResetGate();
                Polygamy.RepairAll("daily");
            }
            catch (Exception e)
            {
                Log.Error("OnDailyTick (polygamy repair) failed", e);
            }
        }

        private static void OnHeroKilled(Hero victim, Hero killer, KillCharacterAction.KillCharacterActionDetail detail, bool showNotification)
        {
            try
            {
                if (!CoopEnv.IsServer || !Config.Current.AllowMultipleSpouses)
                {
                    return;
                }

                // 丧偶会把两侧指针连锁清空（Hero.Spouse 的 setter 行为），修一次
                Polygamy.RepairAll("heroKilled");
            }
            catch (Exception e)
            {
                Log.Error("OnHeroKilled (polygamy repair) failed", e);
            }
        }

        private static void OnDailyTickHero(Hero hero)
        {
            try
            {
                if (!CoopEnv.IsServer || !Config.Current.EnableFastGrowth)
                {
                    return;
                }

                if (hero == null || !hero.IsAlive)
                {
                    return;
                }

                // 只处理有父母的（即出生出来的英雄），不对开局英雄生效
                if (hero.Mother == null && hero.Father == null)
                {
                    return;
                }

                Config cfg = Config.Current;
                int daysInYear = Math.Max(1, CampaignTime.DaysInYear);

                float adultAge = Math.Max(1f, Campaign.Current.Models.AgeModel.HeroComesOfAge);
                float stopAge = Math.Min(Math.Max(1f, cfg.GrowthStopAge), adultAge);

                // 出生当天不加速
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
