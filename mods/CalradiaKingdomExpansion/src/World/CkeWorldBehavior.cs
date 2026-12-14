using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace CalradiaKingdomExpansion
{
    /// <summary>
    /// 权威端世界行为（单机运行；联机仅服务端运行）：
    /// 对齐罗多克英雄/要人/船体/商队与升级链，并在开局投放亚马逊酒馆同伴。
    /// </summary>
    internal sealed class CkeWorldBehavior : CampaignBehaviorBase
    {
        private const string RhodokId = "rhodok";
        private const string AmazonianId = "amazonian";

        private static readonly string[] RhodokShipHullIds =
        {
            "rhodok_light_ship",
            "rhodok_medium_ship",
            "rhodok_heavy_ship",
            "rhodok_trade_ship",
        };

        private static readonly Dictionary<string, string> VlandiaCaravanReplacements = new Dictionary<string, string>
        {
            { "caravan_master_vlandia", "rhodok_caravan_master" },
            { "armed_trader_vlandia", "rhodok_armed_trader" },
            { "caravan_guard_vlandia", "rhodok_caravan_guard" },
            { "veteran_caravan_guard_vlandia", "rhodok_veteran_caravan_guard" },
            { "naval_armed_trader_vlandia", "rhodok_naval_armed_trader" },
            { "naval_caravan_guard_vlandia", "rhodok_naval_caravan_guard" },
            { "naval_veteran_caravan_guard_vlandia", "rhodok_naval_veteran_caravan_guard" },
        };

        public override void RegisterEvents()
        {
            CampaignEvents.OnNewGameCreatedEvent.AddNonSerializedListener(this, OnNewGameCreated);
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.MobilePartyCreated.AddNonSerializedListener(this, OnMobilePartyCreated);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private void OnNewGameCreated(CampaignGameStarter starter)
        {
            AlignRhodokClanHeroes();
            SpawnAmazonianCompanions();
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            WireWesternPirateSharpshooterUpgrade();
            AlignRhodokShipsAndNotables();
        }

        private static void AlignRhodokClanHeroes()
        {
            try
            {
                CultureObject rhodok = Game.Current.ObjectManager.GetObject<CultureObject>(RhodokId);
                if (rhodok == null)
                {
                    return;
                }

                int aligned = 0;
                foreach (Clan clan in Clan.All)
                {
                    if (clan.Culture != rhodok)
                    {
                        continue;
                    }

                    foreach (Hero hero in clan.Heroes)
                    {
                        if (hero.Culture != rhodok)
                        {
                            hero.Culture = rhodok;
                            aligned++;
                        }
                    }
                }

                Log.Info("[world] 罗多克家族英雄文化对齐：" + aligned + " 人");
            }
            catch (Exception e)
            {
                Log.Error("[world] 罗多克英雄文化对齐失败", e);
            }
        }

        private static void AlignRhodokShipsAndNotables()
        {
            try
            {
                CultureObject rhodok = Game.Current.ObjectManager.GetObject<CultureObject>(RhodokId);
                if (rhodok == null)
                {
                    return;
                }

                MBList<ShipHull> hulls = rhodok.AvailableShipHulls;
                if (hulls != null)
                {
                    for (int i = 0; i < RhodokShipHullIds.Length; i++)
                    {
                        ShipHull hull = Game.Current.ObjectManager.GetObject<ShipHull>(RhodokShipHullIds[i]);
                        if (hull != null && !hulls.Contains(hull))
                        {
                            hulls.Add(hull);
                        }
                    }
                }

                foreach (Settlement settlement in Settlement.All)
                {
                    if (settlement.Culture != rhodok)
                    {
                        continue;
                    }

                    foreach (Hero notable in settlement.Notables)
                    {
                        if (notable.Culture != rhodok)
                        {
                            notable.Culture = rhodok;
                        }

                        ReseedNotableVolunteers(notable, rhodok);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[world] 罗多克船体/要人对齐失败", e);
            }
        }

        private static void ReseedNotableVolunteers(Hero notable, CultureObject rhodok)
        {
            if (!notable.IsAlive || !notable.CanHaveRecruits || notable.VolunteerTypes == null)
            {
                return;
            }

            CharacterObject basic = Campaign.Current.Models.VolunteerModel.GetBasicVolunteer(notable);
            if (basic == null)
            {
                return;
            }

            CharacterObject[] types = notable.VolunteerTypes;
            for (int i = 0; i < types.Length; i++)
            {
                if (types[i] != null && types[i].Culture != rhodok)
                {
                    types[i] = basic;
                }
            }
        }

        private static void WireWesternPirateSharpshooterUpgrade()
        {
            try
            {
                CharacterObject pirate = Game.Current.ObjectManager.GetObject<CharacterObject>("western_xbow");
                CharacterObject sharpshooter = Game.Current.ObjectManager.GetObject<CharacterObject>("rhodok_sharpshooter");
                if (pirate == null || sharpshooter == null)
                {
                    return;
                }

                CharacterObject[] current = pirate.UpgradeTargets ?? new CharacterObject[0];
                for (int i = 0; i < current.Length; i++)
                {
                    if (current[i] == sharpshooter)
                    {
                        return;
                    }
                }

                CharacterObject[] next = new CharacterObject[current.Length + 1];
                Array.Copy(current, next, current.Length);
                next[current.Length] = sharpshooter;
                PropertyInfo prop = typeof(CharacterObject).GetProperty("UpgradeTargets", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo setter = prop?.GetSetMethod(true);
                if (setter != null)
                {
                    setter.Invoke(pirate, new object[] { next });
                }
            }
            catch (Exception e)
            {
                Log.Warn("[world] 挂载 western_xbow 升级链失败：" + e.Message);
            }
        }

        private static void SpawnAmazonianCompanions()
        {
            try
            {
                List<CharacterObject> templates = CharacterObject.All
                    .Where(x => x.Occupation == Occupation.Wanderer && x.Culture != null && x.Culture.StringId == AmazonianId)
                    .ToList();
                if (templates.Count == 0)
                {
                    return;
                }

                Settlement town = Settlement.All.FirstOrDefault(s => s.Culture != null && s.Culture.StringId == AmazonianId && s.IsTown)
                    ?? Settlement.All.FirstOrDefault(s => s.IsTown);
                if (town == null)
                {
                    return;
                }

                int spawned = 0;
                for (int i = 0; i < templates.Count; i++)
                {
                    CharacterObject tpl = templates[i];
                    if (Hero.AllAliveHeroes.Any(h => h.Template == tpl))
                    {
                        continue;
                    }

                    int age = Campaign.Current.Models.AgeModel.HeroComesOfAge + MBRandom.RandomInt(12);
                    Hero hero = HeroCreator.CreateSpecialHero(tpl, town, null, null, age);
                    hero.ChangeState(Hero.CharacterStates.Active);
                    EnterSettlementAction.ApplyForCharacterOnly(hero, town);
                    spawned++;
                }

                Log.Info("[world] 亚马逊酒馆同伴投放：" + spawned + "/" + templates.Count + " @ " + town.StringId);
            }
            catch (Exception e)
            {
                Log.Error("[world] 亚马逊同伴投放失败", e);
            }
        }

        private void OnMobilePartyCreated(MobileParty party)
        {
            try
            {
                if (party == null || !party.IsCaravan)
                {
                    return;
                }

                Hero owner = party.Owner;
                if (owner == null || owner.Culture == null || owner.Culture.StringId != RhodokId)
                {
                    return;
                }

                TroopRoster roster = party.MemberRoster;
                if (roster == null)
                {
                    return;
                }

                List<Tuple<CharacterObject, CharacterObject, int, int, int>> swaps =
                    new List<Tuple<CharacterObject, CharacterObject, int, int, int>>();
                foreach (TroopRosterElement element in roster.GetTroopRoster())
                {
                    CharacterObject ch = element.Character;
                    string replacementId;
                    if (ch != null && !ch.IsHero && VlandiaCaravanReplacements.TryGetValue(ch.StringId, out replacementId))
                    {
                        CharacterObject target = Game.Current.ObjectManager.GetObject<CharacterObject>(replacementId);
                        if (target != null && target != ch)
                        {
                            swaps.Add(Tuple.Create(ch, target, element.Number, element.WoundedNumber, element.Xp));
                        }
                    }
                }

                for (int i = 0; i < swaps.Count; i++)
                {
                    Tuple<CharacterObject, CharacterObject, int, int, int> s = swaps[i];
                    roster.AddToCounts(s.Item1, -s.Item3, false, -s.Item4, -s.Item5);
                    roster.AddToCounts(s.Item2, s.Item3, false, s.Item4, s.Item5);
                }
            }
            catch
            {
                // ignore
            }
        }
    }
}
