using CoopBridge;
using System;
using System.Collections.Generic;
using System.Globalization;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace MultipleFix
{
    /// <summary>Hero.StaticBodyProperties / Weight / Build 的 Coop 受管 setter 只有服务端写入才广播，客户端写入不会广播。
    /// StaticBodyProperties 必须写全 Key1..Key8，缺段会清零；Weight / Build 的范围是 0~1。</summary>
    internal static class AppearanceServer
    {
        private static bool _installed;

        public static void Install()
        {
            if (_installed || !Env.IsServer)
            {
                return;
            }
            _installed = true;

            SyncKernel.On(SyncCommands.AppearanceSet, Handle);
            Log.Info("[appearance] 已注册同步命令 " + SyncCommands.AppearanceSet);
        }

        /// <summary>SyncWriter 仅支持 string/int/bool；ulong/float 以字符串传输，Weight/Build 必须用 "R" 保精度。</summary>
        private static void Handle(SyncRequest request)
        {
            if (request == null)
            {
                return;
            }

            SyncReader body = request.Body;
            string heroId = body == null ? null : body.Str();
            List<string> keyTexts = body == null ? null : body.StrList();
            string weightText = body == null ? null : body.Str();
            string buildText = body == null ? null : body.Str();

            if (body == null || body.Malformed || string.IsNullOrEmpty(heroId)
                || keyTexts == null || keyTexts.Count != 8)
            {
                Log.Warn("[sync] " + SyncCommands.AppearanceSet + " 请求体不完整，拒绝 req=" + request.RequestId);
                request.Reply(false, "外观数据不完整");
                return;
            }

            ulong[] keys = new ulong[8];
            for (int i = 0; i < keys.Length; i++)
            {
                if (!ulong.TryParse(keyTexts[i], NumberStyles.None, CultureInfo.InvariantCulture, out keys[i]))
                {
                    Log.Warn("[sync] " + SyncCommands.AppearanceSet + " 面部 key 不是数字：第 "
                        + (i + 1) + " 段 req=" + request.RequestId);
                    request.Reply(false, "外观数据无效");
                    return;
                }
            }

            float weight;
            float build;
            if (!float.TryParse(weightText, NumberStyles.Float, CultureInfo.InvariantCulture, out weight)
                || !float.TryParse(buildText, NumberStyles.Float, CultureInfo.InvariantCulture, out build))
            {
                Log.Warn("[sync] " + SyncCommands.AppearanceSet + " weight/build 不是数字，拒绝 req=" + request.RequestId);
                request.Reply(false, "外观数据无效");
                return;
            }

            string playerHeroId = SyncKernel.ResolveHeroId(request.Peer);
            if (string.IsNullOrEmpty(playerHeroId))
            {
                Log.Warn("[sync] " + SyncCommands.AppearanceSet + " 认不出请求者（peer→hero 解析失败），拒绝 req="
                    + request.RequestId + " target=" + heroId);
                request.Reply(false, "服务端认不出你是谁（会话还没就绪），这次没有改。");
                return;
            }

            Hero target = HeroLookup.Find(heroId);
            Hero player = HeroLookup.Find(playerHeroId);
            bool sameClan = target != null && player != null
                && player.Clan != null && ReferenceEquals(player.Clan, target.Clan);

            if (!AppearanceRules.CanEdit(playerHeroId, heroId, sameClan))
            {
                Log.Warn("[sync] " + SyncCommands.AppearanceSet + " 归属校验不过：请求者=" + playerHeroId
                    + " 目标=" + heroId + " 同家族=" + sameClan);
                request.Reply(false, "只能改你自己或同家族英雄的外观。");
                return;
            }

            string reason = Apply(heroId, keys, weight, build);
            if (!string.IsNullOrEmpty(reason))
            {
                request.Reply(false, reason);
                return;
            }

            request.Reply(true);
        }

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
                + " weight=" + weight.ToString("0.00", CultureInfo.InvariantCulture)
                + " build=" + build.ToString("0.00", CultureInfo.InvariantCulture));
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
