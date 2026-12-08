using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace LivingCharacters
{
    /// <summary>把 Campaign 层的事件翻译成最小记忆（观察者只到当事人+家族长）。</summary>
    internal static class EventCollector
    {
        public static void OnMapEventEnded(MapEvent mapEvent)
        {
            try
            {
                if (!Env.IsServer || mapEvent == null || !Config.Current.MemoryEnable)
                {
                    return;
                }

                MapEventSide winner = mapEvent.Winner;
                if (winner == null)
                {
                    return;
                }

                Hero winnerLeader = winner.LeaderParty == null ? null : winner.LeaderParty.LeaderHero;
                Hero loserLeader = winner.OtherSide == null || winner.OtherSide.LeaderParty == null
                    ? null
                    : winner.OtherSide.LeaderParty.LeaderHero;

                if (mapEvent.IsRaid)
                {
                    Settlement village = mapEvent.MapEventSettlement;
                    Hero owner = village == null || village.OwnerClan == null ? null : village.OwnerClan.Leader;
                    if (owner != null && winnerLeader != null && owner != winnerLeader)
                    {
                        MemoryStore.Instance.Record("raid", owner, winnerLeader, -0.5f, 0.6f,
                            SafeName(winnerLeader) + " 烧了 " + SafeName(village) + "。",
                            SafeId(village), null);
                        MaybeSwearVengeance(owner, winnerLeader);
                    }
                    return;
                }

                if (winnerLeader == null || loserLeader == null || winnerLeader == loserLeader)
                {
                    return;
                }

                MemoryStore.Instance.Record("battle", winnerLeader, loserLeader, 0.1f, 0.4f,
                    "击败了 " + SafeName(loserLeader) + "。");
                MemoryStore.Instance.Record("battle", loserLeader, winnerLeader, -0.2f, 0.5f,
                    "败给了 " + SafeName(winnerLeader) + "。");
                MaybeSwearVengeance(loserLeader, winnerLeader);
            }
            catch (Exception e)
            {
                Log.Error("[event] map event failed", e);
            }
        }

        public static void OnHeroKilled(Hero victim, Hero killer,
            KillCharacterAction.KillCharacterActionDetail detail, bool showNotification)
        {
            try
            {
                if (!Env.IsServer || victim == null || killer == null || !Config.Current.MemoryEnable)
                {
                    return;
                }
                if (detail != KillCharacterAction.KillCharacterActionDetail.Executed
                    && detail != KillCharacterAction.KillCharacterActionDetail.ExecutionAfterMapEvent)
                {
                    return;
                }

                string summary = SafeName(killer) + " 处决了 " + SafeName(victim) + "。";
                HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                AddObserver(victim.Spouse, victim, killer, "kin_executed", summary, seen, null, SafeId(victim));
                AddObserver(victim.Father, victim, killer, "kin_executed", summary, seen, null, SafeId(victim));
                AddObserver(victim.Mother, victim, killer, "kin_executed", summary, seen, null, SafeId(victim));
                try
                {
                    if (victim.Children != null)
                    {
                        for (int i = 0; i < victim.Children.Count; i++)
                        {
                            AddObserver(victim.Children[i], victim, killer, "kin_executed", summary, seen, null, SafeId(victim));
                        }
                    }
                }
                catch
                {
                    // ignore
                }
                if (victim.Clan != null)
                {
                    AddObserver(victim.Clan.Leader, victim, killer, "kin_executed", summary, seen, null, SafeId(victim));
                }
            }
            catch (Exception e)
            {
                Log.Error("[event] hero killed failed", e);
            }
        }

        public static void OnPrisonerReleased(Hero prisoner, PartyBase detainParty,
            IFaction captorFaction, EndCaptivityDetail detail, bool showNotification)
        {
            try
            {
                if (!Env.IsServer || prisoner == null || !Config.Current.MemoryEnable)
                {
                    return;
                }
                Hero captor = detainParty == null ? null : detainParty.LeaderHero;
                if (captor == null && captorFaction != null)
                {
                    captor = captorFaction.Leader;
                }
                if (captor == null || captor == prisoner)
                {
                    return;
                }
                MemoryStore.Instance.Record("released", prisoner, captor, 0.5f, 0.6f,
                    SafeName(captor) + " 释放了 " + SafeName(prisoner) + "。");
            }
            catch (Exception e)
            {
                Log.Error("[event] prisoner released failed", e);
            }
        }

        public static void OnSettlementOwnerChanged(Settlement settlement, bool openToClaim,
            Hero newOwner, Hero previousOwner, Hero captor,
            ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            try
            {
                if (!Env.IsServer || settlement == null || !Config.Current.MemoryEnable)
                {
                    return;
                }
                if (newOwner == null || previousOwner == null || newOwner == previousOwner)
                {
                    return;
                }
                string summary = SafeName(newOwner) + " 夺走了 " + SafeName(settlement) + "。";
                MemoryStore.Instance.Record("fief", previousOwner, newOwner, -0.4f, 0.6f, summary,
                    SafeId(settlement), null);
                MaybeSwearVengeance(previousOwner, newOwner);
                if (captor != null && captor != newOwner)
                {
                    MemoryStore.Instance.Record("fief", newOwner, captor, 0.2f, 0.4f,
                        SafeName(captor) + " 把 " + SafeName(settlement) + " 交给了我。",
                        SafeId(settlement), null);
                }
            }
            catch (Exception e)
            {
                Log.Error("[event] settlement owner failed", e);
            }
        }

        public static void OnMarriage(Hero first, Hero second)
        {
            try
            {
                if (!Env.IsServer || first == null || second == null || first == second
                    || !Config.Current.MemoryEnable)
                {
                    return;
                }
                MemoryStore.Instance.Record("marriage", first, second, 0.3f, 0.6f,
                    "与 " + SafeName(second) + " 成婚。");
                MemoryStore.Instance.Record("marriage", second, first, 0.3f, 0.6f,
                    "与 " + SafeName(first) + " 成婚。");

                if (first.Clan != null)
                {
                    AddObserver(first.Clan.Leader, first, second, "marriage",
                        SafeName(first) + " 与 " + SafeName(second) + " 成婚。", null);
                }
                if (second.Clan != null)
                {
                    AddObserver(second.Clan.Leader, second, first, "marriage",
                        SafeName(first) + " 与 " + SafeName(second) + " 成婚。", null);
                }
            }
            catch (Exception e)
            {
                Log.Error("[event] marriage failed", e);
            }
        }

        private static void AddObserver(Hero observer, Hero subject, Hero actor,
            string kind, string summary, HashSet<string> seen,
            string objectId = null, string victimId = null)
        {
            if (observer == null || subject == null || actor == null)
            {
                return;
            }
            if (observer == actor || observer == subject || observer.IsDead)
            {
                return;
            }
            try
            {
                if (string.IsNullOrEmpty(observer.StringId))
                {
                    return;
                }
                if (seen != null && !seen.Add(observer.StringId))
                {
                    return;
                }
            }
            catch
            {
                return;
            }
            float valence = kind == "marriage" ? 0.3f : -0.9f;
            float salience = kind == "marriage" ? 0.6f : 1.0f;
            MemoryStore.Instance.Record(kind, observer, actor, valence, salience, summary, objectId, victimId);

            // 亲属被处决是原版恩怨里最重的一条（`CharacterKilledLogEntry` 也认这个），
            // 所以这个观察者很可能当场立誓复仇。
            if (string.Equals(kind, "kin_executed", StringComparison.Ordinal))
            {
                MaybeSwearVengeance(observer, actor);
            }
        }

        /// <summary>
        /// 恩怨够了就立一次「复仇誓言」（对应原版 `CharacterInsultedLogEntry` 的
        /// `ActionNotes.VengeanceQuarrel`，也就是百科里「X 发誓要报复 Y」那条）。
        ///
        /// 和原版的差别：原版那几条是 `BackstoryCampaignBehavior` 写死的前史；
        /// 我们这条是**真的被惹到才发**（输了仗 / 丢了城 / 村子被烧 / 亲属被处决），
        /// 靠 <see cref="MemoryStore.GetHarm"/> 累积，且每对只发一次（`HasKind`）。
        /// 立过誓的人之后会被「追击宿敌」那档驱动得更主动（`PersonalityDrivePatch`）。
        /// </summary>
        internal static void MaybeSwearVengeance(Hero observer, Hero actor)
        {
            try
            {
                if (!Config.Current.Enable || !Config.Current.MemoryEnable || !Config.Current.RevengeOath)
                {
                    return;
                }
                if (observer == null || actor == null || observer == actor || observer.IsDead || actor.IsDead)
                {
                    return;
                }
                if (MemoryStore.Instance.HasKind(observer, actor, "revenge_oath"))
                {
                    return; // 一辈子立一次就够了
                }
                if (MemoryStore.Instance.GetHarm(observer, actor) < RevengeOathHarm)
                {
                    return;
                }

                string summary = SafeName(observer) + "发誓要报复" + SafeName(actor) + "。";
                MemoryStore.Instance.Record("revenge_oath", observer, actor, -0.8f, 0.9f, summary);
                ActionBroadcast.Publish("revenge_oath", observer, actor);
                Log.Info("[mem] 复仇誓言 " + SafeName(observer) + " → " + SafeName(actor)
                    + "（积怨=" + MemoryStore.Instance.GetHarm(observer, actor).ToString("0.00",
                        System.Globalization.CultureInfo.InvariantCulture) + "）");
            }
            catch (Exception e)
            {
                Log.Error("[event] 复仇誓言失败", e);
            }
        }

        /// <summary>累积多少负面才会立誓（0.35 ≈ 一次丢城、或两次败仗、或一次亲属被处决）。</summary>
        private const float RevengeOathHarm = 0.35f;

        private static string SafeId(Hero hero)
        {
            try
            {
                return hero == null ? null : hero.StringId;
            }
            catch
            {
                return null;
            }
        }

        private static string SafeId(Settlement settlement)
        {
            try
            {
                return settlement == null ? null : settlement.StringId;
            }
            catch
            {
                return null;
            }
        }

        private static string SafeName(Hero hero)
        {
            try { return hero == null || hero.Name == null ? "某人" : hero.Name.ToString(); }
            catch { return "某人"; }
        }

        private static string SafeName(Settlement settlement)
        {
            try { return settlement == null || settlement.Name == null ? "某地" : settlement.Name.ToString(); }
            catch { return "某地"; }
        }
    }
}
