using System;
using System.Collections.Generic;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;
using TaleWorlds.SaveSystem;

namespace MultipleFix
{
    /// <summary>代征兵的服务端权威：派出时扣钱、把人移出部队；到返程日把兵和人都还给原部队。
    /// 联机只有服务端执行；单机没有同步通道，同一份代码本地直接跑。</summary>
    internal static class CompanionRecruitServer
    {
        private const string BehaviorKey = "multipleFix.companion_recruit_missions";

        private static bool _installed;

        /// <summary>是否由本进程做权威写入：单机或服务端。Coop 客户端只发命令、读文档。</summary>
        public static bool IsAuthoritative
        {
            get { return !Env.InCoopSession || Env.IsServer; }
        }

        public static void Install()
        {
            if (_installed || !IsAuthoritative)
            {
                return;
            }

            _installed = true;
            SyncKernel.On(SyncCommands.CompanionRecruitStart, Handle);
            Log.Info("[companion] 代征兵服务端已就绪（命令 " + SyncCommands.CompanionRecruitStart + "）");
        }

        private static void Handle(SyncRequest request)
        {
            if (request == null)
            {
                return;
            }

            SyncReader body = request.Body;
            string heroId = body == null ? null : body.Str();
            string cultureId = body == null ? null : body.Str();
            string troopId = body == null ? null : body.Str();
            int count = body == null ? 0 : body.Int();

            if (body == null || body.Malformed || string.IsNullOrEmpty(heroId)
                || string.IsNullOrEmpty(cultureId) || string.IsNullOrEmpty(troopId) || count <= 0)
            {
                Log.Warn("[sync] " + SyncCommands.CompanionRecruitStart + " 请求体不完整，拒绝 req=" + request.RequestId);
                request.Reply(false, "代招请求不完整");
                return;
            }

            string playerHeroId = SyncKernel.ResolveHeroId(request.Peer);
            if (string.IsNullOrEmpty(playerHeroId))
            {
                Log.Warn("[sync] " + SyncCommands.CompanionRecruitStart + " 认不出请求者（peer→hero 解析失败），拒绝 req="
                    + request.RequestId);
                request.Reply(false, "服务端认不出你是谁（会话还没就绪），这次没有派人。");
                return;
            }

            Hero player = HeroLookup.Find(playerHeroId);
            Hero companion = HeroLookup.Find(heroId);
            CompanionRecruitChoice choice = CompanionRecruitRules.Find(cultureId);
            CharacterObject troop = ResolveTroop(troopId);

            string reason;
            if (!Dispatch(player, companion, choice, troop, count, out reason))
            {
                Log.Warn("[sync] " + SyncCommands.CompanionRecruitStart + " 派出被拒：请求者=" + playerHeroId
                    + " 目标=" + heroId + " | " + reason);
                request.Reply(false, reason);
                return;
            }

            request.Reply(true);
        }

        /// <summary>服务端唯一的派出入口：校验全部在这里，单机路径也走它。</summary>
        public static bool Dispatch(Hero player, Hero companion, CompanionRecruitChoice choice,
            CharacterObject troop, int count, out string reason)
        {
            reason = null;
            if (player == null || companion == null || choice == null || troop == null)
            {
                reason = "代招参数不完整";
                return false;
            }

            if (player.IsDead || companion.IsDead)
            {
                reason = "这个人已经不在了";
                return false;
            }

            if (!CompanionRecruitRules.IsPartyFamily(player, companion))
            {
                reason = "只能派同一支部队里的家族成员";
                return false;
            }

            MobileParty party = player.PartyBelongedTo;
            if (party == null)
            {
                reason = "你不在队伍里";
                return false;
            }

            if (ReferenceEquals(party.LeaderHero, companion))
            {
                reason = "队长不能自己出去代招";
                return false;
            }

            if (Array.IndexOf(CompanionRecruitRules.Amounts, count) < 0)
            {
                reason = "数量不在可派档位里";
                return false;
            }

            if (!CompanionRecruitRules.IsAllowedTroop(choice, troop))
            {
                reason = "这个兵种不属于所选国家";
                return false;
            }

            int charm = CompanionRecruitRules.Charm(player);
            if (charm < count)
            {
                reason = "魅力不足：需要 " + count + " 点魅力，你现在 " + charm;
                return false;
            }

            int price = CompanionRecruitRules.TotalCost(troop, count, player);
            if (player.Gold < price)
            {
                reason = "钱不够：需要 " + price + " 第纳尔，你现在 " + player.Gold;
                return false;
            }

            int days = CompanionRecruitRules.RoundTripDays(party, choice);
            CompanionRecruitMission mission = new CompanionRecruitMission
            {
                HeroId = companion.StringId,
                HeroName = companion.Name == null ? companion.StringId : companion.Name.ToString(),
                PartyId = party.StringId,
                CultureId = choice.Culture.StringId,
                TroopId = troop.StringId,
                Count = count,
                Cost = price,
                ReturnDay = CompanionRecruitRules.NowDay() + days
            };

            if (!CompanionRecruitState.TryAdd(mission, out reason))
            {
                return false;
            }

            try
            {
                GiveGoldAction.ApplyBetweenCharacters(player, null, price, true);
                party.AddElementToMemberRoster(companion.CharacterObject, -1);
            }
            catch (Exception e)
            {
                CompanionRecruitState.Remove(mission.HeroId);
                Log.Error("[companion] 派出写入失败，已回滚：" + mission.HeroId, e);
                reason = "派出失败（服务端日志有详情）";
                return false;
            }

            MarkTraveling(companion);

            Log.Info("[companion] 已派出：" + mission.HeroName + "(" + mission.HeroId + ")"
                + " 目标=" + choice.Culture.StringId + "/" + troop.StringId
                + " 数量=" + count + " 预付=" + price + " 天数=" + days
                + " 返程日=" + mission.ReturnDay + " 部队=" + party.StringId);
            Publish();
            return true;
        }

        /// <summary>每小时检查一次到期任务；返回到期任务的条数。</summary>
        public static int DeliverDue()
        {
            if (!IsAuthoritative)
            {
                return 0;
            }

            int today = CompanionRecruitRules.NowDay();
            int delivered = 0;
            List<CompanionRecruitMission> snapshot = CompanionRecruitState.Snapshot();
            for (int i = 0; i < snapshot.Count; i++)
            {
                CompanionRecruitMission mission = snapshot[i];
                if (mission == null)
                {
                    continue;
                }
                if (mission.ReturnDay > today)
                {
                    // 旧存档里的在途任务没有旅行状态；每小时顺手补齐，避免一直显示「停留」。
                    MarkTraveling(HeroLookup.Find(mission.HeroId));
                    continue;
                }

                if (Deliver(mission))
                {
                    delivered++;
                }
            }

            if (delivered > 0)
            {
                Publish();
            }
            return delivered;
        }

        private static bool Deliver(CompanionRecruitMission mission)
        {
            if (!CompanionRecruitState.Remove(mission.HeroId))
            {
                return false;
            }

            Hero hero = HeroLookup.Find(mission.HeroId);
            MobileParty party = CompanionRecruitRules.FindParty(mission.PartyId);
            CharacterObject troop = ResolveTroop(mission.TroopId);

            if (party == null || troop == null)
            {
                RestoreIdle(hero);
                Log.Warn("[companion] 到期任务无法交付，已丢弃：" + mission.HeroName + "(" + mission.HeroId + ")"
                    + " 部队=" + (party == null ? "<找不到>" : "在") + " 兵种=" + mission.TroopId);
                return false;
            }

            try
            {
                party.MemberRoster.AddToCounts(troop, mission.Count);
            }
            catch (Exception e)
            {
                Log.Error("[companion] 交付士兵失败：" + mission.HeroId + " | " + mission.TroopId, e);
                return false;
            }

            bool rejoined = false;
            if (hero != null && !hero.IsDead && !ReferenceEquals(hero.PartyBelongedTo, party))
            {
                if (hero.PartyBelongedTo == null)
                {
                    try
                    {
                        RestoreIdle(hero);
                        AddHeroToPartyAction.Apply(hero, party, false);
                        rejoined = true;
                    }
                    catch (Exception e)
                    {
                        Log.Error("[companion] 英雄回队失败：" + mission.HeroId, e);
                    }
                }
                else
                {
                    Log.Warn("[companion] 英雄已经在别的部队里，只交付士兵不移动：" + mission.HeroId);
                }
            }

            Log.Info("[companion] 代招完成：" + mission.HeroName + "(" + mission.HeroId + ")"
                + " 交付=" + mission.Count + "×" + troop.StringId
                + " 回队=" + (rejoined ? "是" : "否") + " 部队=" + mission.PartyId);
            return true;
        }

        /// <summary>派出期间使用原版 Traveling 状态，家族页位置会显示「旅行中」。</summary>
        private static void MarkTraveling(Hero hero)
        {
            if (hero == null || hero.IsDead || !hero.IsActive || hero.IsTraveling || hero.PartyBelongedTo != null
                || hero.PartyBelongedToAsPrisoner != null
                || hero.CurrentSettlement != null || hero.IsPrisoner)
            {
                return;
            }

            try
            {
                hero.ChangeState(Hero.CharacterStates.Traveling);
            }
            catch (Exception e)
            {
                Log.Error("[companion] 设置旅行状态失败：" + hero.StringId, e);
            }
        }

        /// <summary>回队前和任务丢弃时把在外的英雄恢复为 Active，避免永久停在旅行状态。</summary>
        private static void RestoreIdle(Hero hero)
        {
            if (hero == null || hero.IsDead || !hero.IsTraveling || hero.PartyBelongedTo != null)
            {
                return;
            }

            try
            {
                hero.ChangeState(Hero.CharacterStates.Active);
            }
            catch (Exception e)
            {
                Log.Error("[companion] 恢复英雄状态失败：" + hero.StringId, e);
            }
        }

        public static void Publish()
        {
            if (!IsAuthoritative)
            {
                return;
            }

            List<CompanionRecruitMission> snapshot = CompanionRecruitState.Snapshot();
            SyncKernel.Publish(CompanionRecruitDoc.Key, delegate (SyncWriter writer)
            {
                writer.Add(snapshot.Count);
                for (int i = 0; i < snapshot.Count; i++)
                {
                    CompanionRecruitMission mission = snapshot[i];
                    writer.Add(mission.HeroId);
                    writer.Add(mission.HeroName);
                    writer.Add(mission.PartyId);
                    writer.Add(mission.CultureId);
                    writer.Add(mission.TroopId);
                    writer.Add(mission.Count);
                    writer.Add(mission.Cost);
                    writer.Add(mission.ReturnDay);
                }
            });
        }

        private static CharacterObject ResolveTroop(string troopId)
        {
            if (string.IsNullOrEmpty(troopId))
            {
                return null;
            }

            try
            {
                return MBObjectManager.Instance == null ? null : MBObjectManager.Instance.GetObject<CharacterObject>(troopId);
            }
            catch (Exception e)
            {
                Log.Warn("[companion] 解析兵种失败: " + troopId + " | " + e.Message);
                return null;
            }
        }

        /// <summary>任务表随存档走；只有权威端写，客户端拿文档。</summary>
        internal sealed class PersistenceBehavior : CampaignBehaviorBase
        {
            public override void RegisterEvents()
            {
                CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
            }

            public override void SyncData(IDataStore dataStore)
            {
                if (!IsAuthoritative)
                {
                    return;
                }

                List<string> records = new List<string>();
                if (dataStore.IsSaving)
                {
                    records = CompanionRecruitState.Export();
                }

                dataStore.SyncData(BehaviorKey, ref records);
                if (dataStore.IsLoading)
                {
                    CompanionRecruitState.Replace(records);
                    Publish();
                    Log.Info("[companion] 读到存档里的代招任务：" + (records == null ? 0 : records.Count) + " 条");
                }
            }

            private void OnHourlyTick()
            {
                try
                {
                    DeliverDue();
                }
                catch (Exception e)
                {
                    Log.Error("[companion] 每小时结算失败", e);
                }
            }
        }
    }
}
