using System;
using CoopBridge;
using TaleWorlds.CampaignSystem;

namespace CoopQuest
{
    /// <summary>服务端在战役会话启动后从外部存储载入任务并发布给客户端。</summary>
    internal sealed class QuestCampaignBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            if (!Env.IsServer)
            {
                return;
            }

            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
        }

        public override void SyncData(IDataStore dataStore)
        {
            // 任务状态存外部文件，不写入存档；这里不读写 IDataStore。
        }

        private static void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                QuestApi.OnSessionLaunched();
            }
            catch (Exception e)
            {
                Log.Error("[quest] 会话启动加载任务失败", e);
            }
        }
    }
}
