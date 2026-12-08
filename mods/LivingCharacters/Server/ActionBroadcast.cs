using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace LivingCharacters
{
    /// <summary>
    /// 服务端性格行为播报的唯一出口。
    ///
    /// 这里只提取 StringId 并转交 IPC；专用服务器没有客户端语言包，也不应碰 InformationManager。
    /// 文案、名字解析、颜色和限频全部在 <see cref="ClientNotifierBehavior"/>。
    /// </summary>
    internal static class ActionBroadcast
    {
        public static void Publish(string kind, Hero actor, Hero target = null,
            Hero extra = null, Settlement place = null)
        {
            PublishIds(kind, Id(actor), Id(target), Id(extra), Id(place));
        }

        public static void PublishIds(string kind, string actorId, string targetId = null,
            string extraId = null, string placeId = null)
        {
            if (!Env.IsServer || !Config.Current.Enable
                || string.IsNullOrEmpty(kind) || string.IsNullOrEmpty(actorId))
            {
                return;
            }
            try
            {
                IpcBridge.BroadcastAction(kind, actorId, targetId, extraId, placeId);
            }
            catch (Exception e)
            {
                // 播报是表现层，任何通道问题都不能回滚或打断已经发生的 AI 行为。
                Log.Warn("[actions] 播报 " + kind + " 失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static string Id(Hero hero)
        {
            try { return hero == null ? string.Empty : hero.StringId ?? string.Empty; }
            catch { return string.Empty; }
        }

        private static string Id(Settlement settlement)
        {
            try { return settlement == null ? string.Empty : settlement.StringId ?? string.Empty; }
            catch { return string.Empty; }
        }
    }
}
