using CoopBridge;
using System;
using System.Globalization;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace MultipleFix
{
    /// <summary>Coop 受管属性必须由服务端在游戏线程写入后广播，客户端不得写权威状态或做本地预览。
    /// SyncKernel 在游戏线程派发回执且重发不重复业务；单机无 Coop 时本地直接写。</summary>
    internal static class AppearanceSync
    {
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

            // 8 段面部 key 必须完整传输，缺段会把尾部清零。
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
