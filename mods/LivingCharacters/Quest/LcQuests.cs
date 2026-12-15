using System;
using CoopQuest;
using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    /// <summary>LC 侧任务中间层接入与演示任务定义；任务本体由服务端外部存储同步。</summary>
    internal static class LcQuests
    {
        public const string DemoQuestId = "coopquest.demo.letter";

        private static bool _registered;

        public static void Install(CampaignGameStarter starter)
        {
            try
            {
                QuestApi.SetLocalHeroProvider(CoopFamilyBridge.LocalPlayer);
                if (!_registered)
                {
                    _registered = true;
                    QuestApi.Register(new QuestDefinition(
                        DemoQuestId,
                        "试作任务：旧友的来信",
                        "有人托若叶睦给城里的老朋友带信，顺便看看邦多利最近过得怎么样。",
                        "向城里的三位老朋友问好",
                        3));
                }
                QuestApi.Install(starter, "livingCharacters");
                LcQuestCommands.Collect();
            }
            catch (Exception e)
            {
                Log.Error("[quest] LC 任务接入失败", e);
            }
        }

        public static void Tick()
        {
            try
            {
                QuestApi.Tick();
            }
            catch (Exception e)
            {
                Log.Warn("[quest] LC 任务 Tick 失败: " + e.Message);
            }
        }
    }
}
