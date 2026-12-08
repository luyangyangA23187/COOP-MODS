using CoopBridge;
using System;
using System.Globalization;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace MultipleFix
{
    /// <summary>
    /// 「改外观」的联机那一半（客户端）：发一条 C 命令 appearance.set，服务端校验归属后在
    /// 游戏线程里写 Hero.StaticBodyProperties / Weight / Build，Coop 的受管属性前缀随后把这些
    /// 值广播给所有客户端。客户端**不写**权威状态，也没有本地预览。
    ///
    /// 2026-12 改造删掉的东西：Pending/PendingAt 双缓冲 + 20 秒超时兜底。回执现在直接挂在
    /// SyncKernel.Send 的回调上（内核在游戏线程派发，重发请求也不会重跑业务），
    /// 不需要自己维护"等谁的回包"。
    ///
    /// 单机（没装 Coop）：本地就是权威，直接本地写，行为和第一版一致。
    /// </summary>
    internal static class AppearanceSync
    {
        /// <summary>提交一次外观修改。返回 true 表示已经交给服务端（或单机已经写完）。</summary>
        public static bool Submit(Hero hero, BodyProperties body, Action onApplied)
        {
            if (hero == null || string.IsNullOrEmpty(hero.StringId))
            {
                return false;
            }

            if (!Env.IsCoopLoaded)
            {
                AppearanceEditor.ApplyLocal(hero, body);
                if (onApplied != null)
                {
                    onApplied();
                }
                return true;
            }

            string heroId = hero.StringId;

            // 8 段面部 key 一段都不能少：老实现只传了 Key1..Key6，每改一次外观就把第 7/8 段擦成 0。
            string[] keyTexts =
            {
                body.KeyPart1.ToString(CultureInfo.InvariantCulture),
                body.KeyPart2.ToString(CultureInfo.InvariantCulture),
                body.KeyPart3.ToString(CultureInfo.InvariantCulture),
                body.KeyPart4.ToString(CultureInfo.InvariantCulture),
                body.KeyPart5.ToString(CultureInfo.InvariantCulture),
                body.KeyPart6.ToString(CultureInfo.InvariantCulture),
                body.KeyPart7.ToString(CultureInfo.InvariantCulture),
                body.KeyPart8.ToString(CultureInfo.InvariantCulture)
            };

            string weightText = body.Weight.ToString("R", CultureInfo.InvariantCulture);
            string buildText = body.Build.ToString("R", CultureInfo.InvariantCulture);

            bool sent = SyncKernel.Send(
                SyncCommands.AppearanceSet,
                heroId,
                writer =>
                {
                    writer.Add(heroId);
                    writer.AddList(keyTexts);
                    writer.Add(weightText);
                    writer.Add(buildText);
                },
                (ok, reason) => Complete(heroId, ok, reason, onApplied));

            if (!sent)
            {
                Log.Warn("[appearance] 外观请求发不出去（同步通道没就绪 / 还没连上服务端），这次没有改");
                AppearanceEditor.Notify("没连上服务端，外观没有改。");
                return false;
            }

            Log.Info("[appearance] 已提交外观修改，等服务端回执：" + heroId);
            AppearanceEditor.Notify("已提交，等服务端确认外观…");
            return true;
        }

        /// <summary>服务端回执（游戏线程）。成功时 Coop 的受管属性同步会把新外观送到本机。</summary>
        private static void Complete(string heroId, bool ok, string reason, Action onApplied)
        {
            if (ok)
            {
                Log.Info("[appearance] 服务端已应用外观：" + heroId);
                AppearanceEditor.Notify("外观已更新。");
                if (onApplied != null)
                {
                    try
                    {
                        onApplied();
                    }
                    catch (Exception e)
                    {
                        Log.Warn("[appearance] 应用后的刷新回调抛异常：" + e.Message);
                    }
                }
                return;
            }

            Log.Warn("[appearance] 服务端拒绝外观修改：" + heroId + " | " + reason);
            AppearanceEditor.Notify(string.IsNullOrEmpty(reason)
                ? "外观没有改成。"
                : "外观没有改成：" + reason);
        }
    }
}
