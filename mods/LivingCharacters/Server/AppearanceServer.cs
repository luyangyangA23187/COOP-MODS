using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace LivingCharacters
{
    /// <summary>
    /// 服务端应用「改外观」：
    ///
    ///   - **在这里写**，客户端不写。Coop 的 hero 同步是服务端权威的：`Hero.StaticBodyProperties` /
    ///     `Weight` / `Build` 三个 setter 上有自动同步前缀，服务端一改就广播给所有客户端；
    ///     客户端自己改只会在 Coop 客户端日志里留一条 "Client updated managed ..." 然后**不广播**。
    ///   - 不写 `Hero.IsFemale` / 种族 / 年龄：捏脸界面里本来就没放出这些阶段（见
    ///     `Client\AppearanceEditor.cs` 的 `AppearanceStages`）。
    ///   - `StaticBodyProperties` 是 8 个 ulong 的面部 key；`Weight` / `Build` 是 0~1 的动态值。
    /// </summary>
    internal static class AppearanceServer
    {
        /// <summary>返回 null 表示已应用；否则是回给客户端的一句话。</summary>
        public static string Apply(string heroId, ulong[] keys, float weight, float build)
        {
            if (keys == null || keys.Length < 8)
            {
                return "外观数据不完整";
            }
            if (float.IsNaN(weight) || float.IsInfinity(weight)
                || float.IsNaN(build) || float.IsInfinity(build))
            {
                return "外观数据无效";
            }

            Hero hero = HeroLookup.Find(heroId);
            if (hero == null)
            {
                return "服务端找不到这个英雄";
            }
            if (hero.IsDead)
            {
                return "这个人已经不在了";
            }

            StaticBodyProperties face = new StaticBodyProperties(
                keys[0], keys[1], keys[2], keys[3], keys[4], keys[5], keys[6], keys[7]);

            bool faceChanged = !face.Equals(hero.StaticBodyProperties);
            hero.StaticBodyProperties = face;
            hero.Weight = Clamp01(weight);
            hero.Build = Clamp01(build);

            try
            {
                if (hero.PartyBelongedTo != null)
                {
                    hero.PartyBelongedTo.Party.SetVisualAsDirty();
                }
            }
            catch (Exception e)
            {
                Log.Warn("[appearance] 服务端刷新部队外观失败：" + e.Message);
            }

            Log.Info("[appearance] 服务端已应用外观：" + hero.Name + "(" + heroId + ")"
                + " faceChanged=" + faceChanged
                + " weight=" + weight.ToString("0.00") + " build=" + build.ToString("0.00"));
            return null;
        }

        private static float Clamp01(float value)
        {
            if (value < 0f)
            {
                return 0f;
            }
            if (value > 1f)
            {
                return 1f;
            }
            return value;
        }
    }
}
