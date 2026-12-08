using CoopBridge;
using System;
using System.Collections.Generic;
using System.Globalization;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace MultipleFix
{
    /// <summary>
    /// 服务端应用「改外观」（C 命令 appearance.set 的服务端那一半）。
    ///
    ///   - **在这里写**，客户端不写。Coop 的 hero 同步是服务端权威的：Hero.StaticBodyProperties /
    ///     Weight / Build 三个 setter 上有自动同步前缀，服务端一改就广播给所有客户端；
    ///     客户端自己改只会在 Coop 客户端日志里留一条 "Client updated managed ..." 然后**不广播**。
    ///   - 不写 Hero.IsFemale / 种族 / 年龄：捏脸界面里本来就没放出这些阶段（见
    ///     Client\AppearanceEditor.cs 的 AppearanceStages）。
    ///   - StaticBodyProperties 是 8 个 ulong 的面部 key（Key1..Key8，一段都不能少：少写一段
    ///     就是把玩家第 7/8 段脸擦成 0）；Weight / Build 是 0~1 的动态值。
    ///   - 归属：只有本人或同家族的英雄能改（AppearanceRules.CanEdit）。
    /// </summary>
    internal static class AppearanceServer
    {
        private static bool _installed;

        /// <summary>注册 appearance.set（只在服务端）。可重复调用。</summary>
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

        /// <summary>
        /// appearance.set 的服务端入口（游戏线程）。
        /// 请求体：heroId、8 个面部 key（十进制字串）、weight、build（都是 InvariantCulture 浮点字串）。
        /// 用字串传 ulong / float 是因为 SyncWriter 只有 string/int/bool 三种标量，
        /// 自己编码能保住 64 位精度（Weight/Build 用 "R" 往返格式，不会掉精度）。
        /// </summary>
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

            // 归属只看服务端自己解析出来的身份（内核解析失败会退回客户端自称的 Actor，必须自己再判）。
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
