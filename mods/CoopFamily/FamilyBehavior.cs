using System;
using System.Collections.Generic;
using CoopBridge;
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

                // 生育诊断：CoopData\CoopFamily.preglog 存在时，每天给每个玩家配偶打一行
                // （她在不在聚落、算不算"在一起"、模型概率、家族还剩多少生育容量）。
                // 日常不写这个文件就没有额外日志。
                Diagnostics.LogPregnancyDaily();

                // 以前这里每天跑一次 Polygamy.RepairAll("daily") 做「每日纠偏」：
                // 服务端按自己推演的规则重新摆指针，客户端再靠 ClientPolygamyMirror 猜。
                // 现在没有第二个权威了——服务端只在「拓扑真的变了」的地方（结婚/纳妾/
                // 抢婚/丧偶）改指针并整份发文档，日 tick 不再推演，也就没有要纠的偏。
                // 这里只保留「把可能泄漏的门深度清掉」这一个防御动作。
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

                // 只有跟玩家有关的死亡才需要修：一场大战几十上百人死亡，每次都全量
                // RepairAll（玩家 × 全英雄 × 每位成员再全英雄找妻子）会白扫上百万次。
                if (!IsPolygamyRelevantDeath(victim))
                {
                    return;
                }

                // 必须赶在 KillCharacterAction 执行 victim.Spouse = null 之前把死者的
                // 指针裸清掉，否则那条 setter 会反向清掉存活一方的槽位（丧偶会把
                // 刚提上来的正妻、甚至整个正妻槽清空）。见 Polygamy.DetachDeadSpouse。
                Hero survivor = Polygamy.DetachDeadSpouse(victim);
                if (survivor != null)
                {
                    Polygamy.Repair(survivor, "heroKilled");
                }

                Polygamy.ResetGate();

                // 指针修完 = 服务端权威状态定稿：整份配偶图广播（客户端只按字段落指针，
                // 不再在客户端重放原版 setter 的级联）。不再全量 RepairAll。
                SpouseSync.PublishAll("heroKilled");
            }
            catch (Exception e)
            {
                Log.Error("OnHeroKilled (polygamy repair) failed", e);
            }
        }

        /// <summary>
        /// 死者和玩家/玩家家族有关系吗（本人、家族成员、他们的配偶，
        /// 或者配偶是个有多位妻子的后宫主——那种死亡会把正妻槽连带清掉）。
        /// </summary>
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

                // 0 玩家服务器 / 玩家表还没就绪时 IsPlayerHero 认不出人，但"这位有多位
                // 妻子"本身就是危险信号（一次扫描，只在已婚英雄死亡时才跑）。
                return Polygamy.WifeCount(spouse) > 1;
            }
            catch
            {
                // 判定失败就照旧全修，宁可慢一点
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
