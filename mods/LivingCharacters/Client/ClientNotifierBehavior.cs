using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace LivingCharacters
{
    /// <summary>
    /// 客户端播报器（MVP）：只做“看得见”的确认，不写世界状态。
    /// - 进战役时一条启动提示；
    /// - 本地玩家相关的处决/释放/战斗，用原版大地图消息播报；
    /// - 性格/数值/近期事件看百科页（EncyclopediaPatch）。
    /// 注意：记忆权威在服务端，这里是客户端本地观测，可能不完整。
    /// </summary>
    public sealed class ClientNotifierBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            if (Env.IsServer)
            {
                return;
            }

            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, OnHeroKilled);
            CampaignEvents.HeroPrisonerReleased.AddNonSerializedListener(this, OnPrisonerReleased);
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, OnMapEventEnded);
        }

        public override void SyncData(IDataStore dataStore)
        {
            // 客户端不存档
        }

        private static void OnSessionLaunched(CampaignGameStarter starter)
        {
            // 不在加载期弹信息：InformationManager 在地图/任务界面就绪前可能 NRE。
            Log.Info("[ui] session launched");
            // 2026-11-27 评审修正（P1-4）：客户端的记忆**从不落盘**（`SyncData` 是空的），
            // 所以它整份都是「本进程内看到的镜像」。回主菜单换服/换档再进来时，
            // 上一局的记录会继续显示在百科里，甚至喂给恩怨对话。每个会话开始时清掉即可，
            // 不需要区分读档/新档（客户端本来就没有可恢复的持久数据）。
            try
            {
                int before = MemoryStore.Instance.Count;
                if (before > 0)
                {
                    MemoryStore.Instance.Clear();
                    Log.Info("[ui] 新会话：清掉上次残留的本地记忆 " + before + " 条");
                }
            }
            catch (Exception e)
            {
                Log.Error("[ui] 本地记忆清理失败", e);
            }
            // 趁 GameTexts 正常，把 CampaignUIHelper 的静态构造提前跑完（见 GameTextsGuard）。
            GameTextsGuard.WarmupCampaignUIHelper();
        }

        private static void OnHeroKilled(Hero victim, Hero killer,
            KillCharacterAction.KillCharacterActionDetail detail, bool showNotification)
        {
            try
            {
                if (detail != KillCharacterAction.KillCharacterActionDetail.Executed
                    && detail != KillCharacterAction.KillCharacterActionDetail.ExecutionAfterMapEvent)
                {
                    return;
                }
                if (!IsLocalRelated(victim) && !IsLocalRelated(killer))
                {
                    return;
                }
                Notify("【记忆】" + Name(killer) + " 处决了 " + Name(victim) + "。");
                MemoryStore.Instance.Record("kin_executed", killer, victim, -0.9f, 1.0f,
                    Name(killer) + " 处决了 " + Name(victim) + "。");
            }
            catch (Exception e)
            {
                Log.Error("[ui] killed failed", e);
            }
        }

        private static void OnPrisonerReleased(Hero prisoner, PartyBase detainParty,
            IFaction captorFaction, EndCaptivityDetail detail, bool showNotification)
        {
            try
            {
                Hero captor = detainParty == null ? null : detainParty.LeaderHero;
                if (captor == null && captorFaction != null)
                {
                    captor = captorFaction.Leader;
                }
                if (!IsLocalRelated(prisoner) && !IsLocalRelated(captor))
                {
                    return;
                }
                Notify("【记忆】" + Name(captor) + " 释放了 " + Name(prisoner) + "。");
                MemoryStore.Instance.Record("released", prisoner, captor, 0.5f, 0.6f,
                    Name(captor) + " 释放了 " + Name(prisoner) + "。");
            }
            catch (Exception e)
            {
                Log.Error("[ui] released failed", e);
            }
        }

        private static void OnMapEventEnded(MapEvent mapEvent)
        {
            try
            {
                if (mapEvent == null || mapEvent.Winner == null || !IsPlayerInvolved(mapEvent))
                {
                    return;
                }

                Hero winner = mapEvent.Winner.LeaderParty == null
                    ? null : mapEvent.Winner.LeaderParty.LeaderHero;
                Hero loser = mapEvent.Winner.OtherSide == null || mapEvent.Winner.OtherSide.LeaderParty == null
                    ? null : mapEvent.Winner.OtherSide.LeaderParty.LeaderHero;
                if (winner == null || loser == null)
                {
                    return;
                }

                Notify("【记忆】战斗结束：" + Name(winner) + " 击败了 " + Name(loser) + "。");
                MemoryStore.Instance.Record("battle", winner, loser, 0.1f, 0.4f,
                    "击败了 " + Name(loser) + "。");
                MemoryStore.Instance.Record("battle", loser, winner, -0.2f, 0.5f,
                    "败给了 " + Name(winner) + "。");
            }
            catch (Exception e)
            {
                Log.Error("[ui] map event failed", e);
            }
        }

        private static bool IsPlayerInvolved(MapEvent mapEvent)
        {
            try
            {
                PartyBase main = PartyBase.MainParty;
                if (main == null)
                {
                    return false;
                }
                foreach (PartyBase party in mapEvent.InvolvedParties)
                {
                    if (party == main)
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // ignore
            }
            return false;
        }

        private static bool IsLocalRelated(Hero hero)
        {
            if (hero == null)
            {
                return false;
            }
            try
            {
                Hero main = Hero.MainHero;
                if (main == null)
                {
                    return false;
                }
                if (hero == main)
                {
                    return true;
                }
                return hero.Clan != null && main.Clan != null && hero.Clan == main.Clan;
            }
            catch
            {
                return false;
            }
        }

        private static void Notify(string text)
        {
            try
            {
                InformationManager.DisplayMessage(new InformationMessage(text));
                Log.Info("[ui] " + text);
            }
            catch (Exception e)
            {
                Log.Error("[ui] display failed", e);
            }
        }

        private static string Name(Hero hero)
        {
            try { return hero == null || hero.Name == null ? "某人" : hero.Name.ToString(); }
            catch { return "某人"; }
        }
    }
}
