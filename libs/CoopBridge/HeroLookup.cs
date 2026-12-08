using TaleWorlds.CampaignSystem;

namespace CoopBridge
{
    /// <summary>两个入口都要试：Hero.Find 在战役未就绪时会抛；CampaignObjectManager.Find 在未注册时返回 null。</summary>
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
                // ignore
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
