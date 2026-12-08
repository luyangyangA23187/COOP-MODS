using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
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
        /// <summary>服务端发来的结构化行为；网络回调先入 IPC 队列，游戏线程再转到这里。</summary>
        private sealed class ServerAction
        {
            public string Kind;
            public string ActorId;
            public string TargetId;
            public string ExtraId;
            public string PlaceId;
        }

        // 全服战报做轻度限频：不同人物的事件不互相顶掉，但同一条重复包/同刻重复下单只显示一次。
        private const int ActionIntervalMs = 1800;
        private const int DuplicateWindowMs = 12000;
        private const int MaxPendingActions = 32;
        private static readonly Queue<ServerAction> PendingActions = new Queue<ServerAction>();
        private static readonly Dictionary<string, int> RecentActions =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private static int _nextActionAt;
        private static bool _actionClockStarted;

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
            PendingActions.Clear();
            RecentActions.Clear();
            _actionClockStarted = false;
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

        /// <summary>主 DLL 游戏线程：接收服务端行为 ID，入队后由 Tick 限频显示。</summary>
        internal static void EnqueueServerAction(string kind, string actorId, string targetId,
            string extraId, string placeId)
        {
            if (Env.IsServer || string.IsNullOrEmpty(kind) || string.IsNullOrEmpty(actorId))
            {
                return;
            }
            // 间谍目前只是随机站队 +3 士气，没有完整渗透机制；即使收到旧/异常包也不播。
            if (string.Equals(kind, "tp_spy", StringComparison.Ordinal))
            {
                return;
            }
            // 每个客户端按自己的玩家视角过滤，不能由服务端替所有联机玩家选同一个王国。
            // 无关事件在去重和入队前丢弃，不占 32 条队列，也不挤掉玩家真正关心的战报。
            if (!IsActionRelevant(actorId, targetId, extraId, placeId))
            {
                return;
            }

            int now = Environment.TickCount;
            string key = string.Join("|", new[]
            {
                kind, actorId ?? string.Empty, targetId ?? string.Empty,
                extraId ?? string.Empty, placeId ?? string.Empty
            });
            int last;
            if (RecentActions.TryGetValue(key, out last)
                && unchecked(now - last) >= 0 && unchecked(now - last) < DuplicateWindowMs)
            {
                return;
            }
            RecentActions[key] = now;

            if (PendingActions.Count >= MaxPendingActions)
            {
                // 表现层不能无限积压；机制状态已在服务端结算，丢掉这条只影响提示。
                Log.Debug("[actions] 战报队列已满，丢弃 " + kind);
                return;
            }
            PendingActions.Enqueue(new ServerAction
            {
                Kind = kind,
                ActorId = actorId ?? string.Empty,
                TargetId = targetId ?? string.Empty,
                ExtraId = extraId ?? string.Empty,
                PlaceId = placeId ?? string.Empty
            });

            if (RecentActions.Count > 256)
            {
                List<string> expired = null;
                foreach (KeyValuePair<string, int> pair in RecentActions)
                {
                    int age = unchecked(now - pair.Value);
                    if (age >= DuplicateWindowMs || age < 0)
                    {
                        (expired ?? (expired = new List<string>())).Add(pair.Key);
                    }
                }
                if (expired != null)
                {
                    for (int i = 0; i < expired.Count; i++)
                    {
                        RecentActions.Remove(expired[i]);
                    }
                }
            }
        }

        /// <summary>每帧最多尝试播一条；真实间隔 1.8 秒，避免全服多人时左下角刷屏。</summary>
        internal static void TickServerActions()
        {
            if (Env.IsServer || PendingActions.Count == 0)
            {
                return;
            }
            int now = Environment.TickCount;
            if (_actionClockStarted && unchecked(now - _nextActionAt) < 0)
            {
                return;
            }

            ServerAction action = PendingActions.Dequeue();
            string text;
            Color color;
            if (TryFormatAction(action, out text, out color))
            {
                Notify(text, color);
            }
            _actionClockStarted = true;
            _nextActionAt = unchecked(now + ActionIntervalMs);
        }

        /// <summary>只显示玩家本势力、交战势力或结盟势力参与的事件；纯中立势力之间不播。</summary>
        private static bool IsActionRelevant(string actorId, string targetId, string extraId, string placeId)
        {
            try
            {
                Hero main = Hero.MainHero;
                IFaction playerFaction = main == null ? null : main.MapFaction;
                if (playerFaction == null)
                {
                    return false;
                }
                if (IsRelatedHero(actorId, playerFaction)
                    || IsRelatedHero(targetId, playerFaction)
                    || IsRelatedHero(extraId, playerFaction))
                {
                    return true;
                }
                Settlement settlement = FindSettlement(placeId);
                return settlement != null && IsRelatedFaction(settlement.MapFaction, playerFaction);
            }
            catch
            {
                // 表现层宁可少播一条，也不能因为本地角色尚未解析而把无关战报放出来。
                return false;
            }
        }

        private static bool IsRelatedHero(string heroId, IFaction playerFaction)
        {
            Hero hero = string.IsNullOrEmpty(heroId) ? null : HeroLookup.Find(heroId);
            return hero != null && IsRelatedFaction(hero.MapFaction, playerFaction);
        }

        private static bool IsRelatedFaction(IFaction faction, IFaction playerFaction)
        {
            if (faction == null)
            {
                return false;
            }
            if (faction == playerFaction || faction.IsAtWarWith(playerFaction))
            {
                return true;
            }
            Kingdom kingdom = faction as Kingdom;
            Kingdom playerKingdom = playerFaction as Kingdom;
            if (kingdom == null || playerKingdom == null || playerKingdom.AlliedKingdoms == null)
            {
                return false;
            }
            foreach (Kingdom ally in playerKingdom.AlliedKingdoms)
            {
                if (ally == kingdom)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>所有名字都在客户端解析，文案只描述已经发生的事实，不提前宣称赶路中的部队已参战。</summary>
        private static bool TryFormatAction(ServerAction action, out string text, out Color color)
        {
            string actor = Name(action.ActorId);
            string target = Name(action.TargetId);
            string extra = Name(action.ExtraId);
            string place = PlaceName(action.PlaceId);
            color = Color.FromUint(0xFFE6B85C); // 善意/荣耀：暖金

            switch (action.Kind)
            {
                case "drive_revenge":
                    text = "【宿敌追击】" + actor + "旧恨难消，正率军追击" + target + "！";
                    color = Color.FromUint(0xFFE07A5F);
                    return true;
                case "drive_hunt":
                    text = "【扑杀弱敌】" + actor + "窥见战机，已向" + target + "发起追猎！";
                    color = Color.FromUint(0xFFE07A5F);
                    return true;
                case "drive_reinforce":
                    text = "【驰援友军】" + actor + "闻讯驰援" + target + "，誓与袍泽共进退！";
                    color = Color.FromUint(0xFF8FCF9B);
                    return true;
                case "drive_defend":
                    text = "【回防领地】" + actor + "正率军回防" + place + "。";
                    color = Color.FromUint(0xFF8FCF9B);
                    return true;
                case "tp_reinforce":
                    text = "【报恩增援】" + actor + "铭记旧恩，已率军加入" + target + "一方！";
                    color = Color.FromUint(0xFF8FCF9B);
                    return true;
                case "tp_chivalry":
                    text = "【侠义相助】" + actor + "路见不平，已拔刀驰援" + target + "！";
                    return true;
                case "tp_revenge":
                    text = "【复仇攻击】" + actor + "已杀入战场，誓向" + target + "讨还旧债！";
                    color = Color.FromUint(0xFFE07A5F);
                    return true;
                case "tp_betray":
                    text = "【背刺倒戈】" + actor + "背弃" + target + "的旧恩，倒戈加入"
                        + extra + "一方！";
                    color = Color.FromUint(0xFFC48BC2);
                    return true;
                case "tp_loot":
                    text = "【趁火打劫】" + actor + "趁乱加入" + target + "一方，战火愈演愈烈！";
                    color = Color.FromUint(0xFFC48BC2);
                    return true;
                case "revenge_oath":
                    text = "【复仇立誓】" + actor + "血恨难平，立誓必向" + target + "讨还公道！";
                    color = Color.FromUint(0xFFD95D62);
                    return true;
                default:
                    text = string.Empty;
                    return false;
            }
        }

        private static string Name(string heroId)
        {
            return Name(HeroLookup.Find(heroId));
        }

        private static Settlement FindSettlement(string settlementId)
        {
            if (string.IsNullOrEmpty(settlementId))
            {
                return null;
            }
            try
            {
                Campaign campaign = Campaign.Current;
                return campaign == null || campaign.CampaignObjectManager == null
                    ? null : campaign.CampaignObjectManager.Find<Settlement>(settlementId);
            }
            catch
            {
                return null;
            }
        }

        private static string PlaceName(string settlementId)
        {
            Settlement settlement = FindSettlement(settlementId);
            return settlement == null || settlement.Name == null ? "领地" : settlement.Name.ToString();
        }

        private static void Notify(string text)
        {
            Notify(text, Colors.White);
        }

        private static void Notify(string text, Color color)
        {
            try
            {
                InformationManager.DisplayMessage(new InformationMessage(text, color));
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
