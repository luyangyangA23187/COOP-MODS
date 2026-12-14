using System;
using System.Collections.Generic;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace MultipleFix
{
    /// <summary>服务端文档的键：客户端据此知道「谁正在代招、还有几天回来」。</summary>
    internal static class CompanionRecruitDoc
    {
        public const string Key = "multiplefix.companion_recruit";
    }

    /// <summary>代征兵的客户端：只读服务端文档、只发命令；单机没有同步通道时直接走服务端那份代码。</summary>
    internal static class CompanionRecruitClient
    {
        private static bool _installed;

        public static void Install()
        {
            if (_installed)
            {
                return;
            }

            _installed = true;
            SyncKernel.OnDoc(CompanionRecruitDoc.Key, HandleDoc);
            Log.Info("[companion] 代征兵客户端已就绪（文档 " + CompanionRecruitDoc.Key + "）");
        }

        /// <summary>点数量之后提交；成功与否都由回执决定，界面不乐观写。</summary>
        public static void Submit(Hero companion, CompanionRecruitChoice choice, CharacterObject troop, int count)
        {
            if (companion == null || choice == null || troop == null || count <= 0)
            {
                return;
            }

            if (CompanionRecruitServer.IsAuthoritative)
            {
                string reason;
                if (CompanionRecruitServer.Dispatch(Hero.MainHero, companion, choice, troop, count, out reason))
                {
                    Notify(SuccessText(companion, choice, troop, count));
                }
                else
                {
                    Notify(string.IsNullOrEmpty(reason) ? "这次没有派人。" : reason);
                }
                return;
            }

            string heroId = companion.StringId;
            string cultureId = choice.Culture.StringId;
            string troopId = troop.StringId;
            bool sent = SyncKernel.Send(
                SyncCommands.CompanionRecruitStart,
                heroId,
                delegate (SyncWriter writer)
                {
                    writer.Add(heroId);
                    writer.Add(cultureId);
                    writer.Add(troopId);
                    writer.Add(count);
                },
                delegate (bool ok, string reason)
                {
                    if (ok)
                    {
                        Log.Info("[companion] 服务端已派出：" + heroId);
                        Notify(SuccessText(companion, choice, troop, count));
                        return;
                    }

                    Log.Warn("[companion] 服务端拒绝代招：" + heroId + " | " + reason);
                    Notify(string.IsNullOrEmpty(reason) ? "这次没有派人。" : reason);
                });

            if (!sent)
            {
                Log.Warn("[companion] 代招请求发不出去（同步通道没就绪 / 还没连上服务端）");
                Notify("没连上服务端，这次没有派人。");
            }
        }

        private static SyncDocResult HandleDoc(SyncDoc doc)
        {
            SyncReader body = doc == null ? null : doc.Body;
            if (body == null)
            {
                return SyncDocResult.Rejected;
            }

            int count = body.Int();
            List<CompanionRecruitMission> missions = new List<CompanionRecruitMission>(count < 0 ? 0 : count);
            for (int i = 0; i < count; i++)
            {
                CompanionRecruitMission mission = new CompanionRecruitMission
                {
                    HeroId = body.Str(),
                    HeroName = body.Str(),
                    PartyId = body.Str(),
                    CultureId = body.Str(),
                    TroopId = body.Str(),
                    Count = body.Int(),
                    Cost = body.Int(),
                    ReturnDay = body.Int()
                };
                if (!string.IsNullOrEmpty(mission.HeroId))
                {
                    missions.Add(mission);
                }
            }

            // 字段没读干净就保留文档重试，别把半份状态写进本地。
            if (body.Malformed)
            {
                Log.Warn("[companion] 代招文档解析不完整，等重试 rev=" + doc.Rev);
                return SyncDocResult.Deferred;
            }

            CompanionRecruitState.ReplaceMissions(missions);
            Log.Info("[companion] 已同步代招任务：" + missions.Count + " 条（rev=" + doc.Rev + "）");
            return SyncDocResult.Applied;
        }

        private static string SuccessText(Hero companion, CompanionRecruitChoice choice, CharacterObject troop, int count)
        {
            Hero me = Hero.MainHero;
            int days = CompanionRecruitRules.RoundTripDays(me == null ? null : me.PartyBelongedTo, choice);
            return companion.Name + " 已经出发去 " + choice.Culture.Name + " 招 " + count + " 名 " + troop.Name
                + "，约 " + days + " 天后回来。";
        }

        private static void Notify(string text)
        {
            try
            {
                InformationManager.DisplayMessage(new InformationMessage(text, Colors.Yellow));
            }
            catch
            {
                // ignore
            }
        }
    }
}
