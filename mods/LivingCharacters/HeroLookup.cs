using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    /// <summary>
    /// 按 StringId 找英雄。两端都会用到（服务端应用外观、客户端/服务端拼事件行），
    /// 所以集中在这里，别各写一份。
    ///
    /// 两个入口都要试：`Hero.Find` 在战役没就绪时会抛（读档窗口），
    /// `CampaignObjectManager.Find` 在对象还没注册时返回 null。
    /// </summary>
    internal static class HeroLookup
    {
        public static Hero Find(string heroId)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return null;
            }

            try
            {
                Hero hero = Hero.Find(heroId);
                if (hero != null)
                {
                    return hero;
                }
            }
            catch
            {
                // 战役没就绪时 Hero.Find 可能抛，退到对象管理器。
            }

            try
            {
                Campaign campaign = Campaign.Current;
                if (campaign != null && campaign.CampaignObjectManager != null)
                {
                    return campaign.CampaignObjectManager.Find<Hero>(heroId);
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }
    }
}
