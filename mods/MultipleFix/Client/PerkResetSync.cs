using CoopBridge;
using System;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace MultipleFix
{
    /// <summary>
    /// Coop 客户端的 ClearPerksForSkill 被 prefix 直接 return false，必须发 perk.reset 由服务端清理。
    /// 服务端 ClearPerks 后由 Coop 广播；单机本地直接执行。
    /// </summary>
    internal static class PerkResetSync
    {
        public static bool Submit(Hero hero, Action onApplied)
        {
            if (hero == null || string.IsNullOrEmpty(hero.StringId))
            {
                return false;
            }

            if (!Env.IsCoopLoaded)
            {
                string reason = PerkResetServer.Apply(hero.StringId);
                if (!string.IsNullOrEmpty(reason))
                {
                    Notify(reason);
                    return false;
                }
                Notify("已洗点：专长清空，属性归 1、专精归 0，未分配点数已按当前等级完整重建，技能等级归零；按 C 打开角色界面重新分配吧。");
                RunApplied(onApplied);
                return true;
            }

            string heroId = hero.StringId;

            bool sent = SyncKernel.Send(
                SyncCommands.PerkReset,
                heroId,
                writer => writer.Add(heroId),
                (ok, reason) => Complete(heroId, ok, reason, onApplied));

            if (!sent)
            {
                Log.Warn("[perkreset] 洗点请求发不出去（同步通道没就绪 / 还没连上服务端），这次没有洗");
                Notify("没连上服务端，这次没有洗点。");
                return false;
            }

            Log.Info("[perkreset] 已提交洗点请求，等服务端回执：" + heroId);
            Notify("已提交，等服务端确认洗点…");
            return true;
        }

        private static void Complete(string heroId, bool ok, string reason, Action onApplied)
        {
            if (ok)
            {
                Log.Info("[perkreset] 服务端已洗点：" + heroId);
                Notify("已洗点：专长清空，属性归 1、专精归 0，未分配点数已按当前等级完整重建，技能等级归零；按 C 打开角色界面重新分配吧。");
                RunApplied(onApplied);
                return;
            }

            Log.Warn("[perkreset] 服务端拒绝洗点：" + heroId + " | " + reason);
            Notify(string.IsNullOrEmpty(reason) ? "这次没有洗点。" : "这次没有洗点：" + reason);
        }

        private static void RunApplied(Action onApplied)
        {
            if (onApplied == null)
            {
                return;
            }
            try
            {
                onApplied();
            }
            catch (Exception e)
            {
                Log.Warn("[perkreset] 洗点后的刷新回调抛异常：" + e.Message);
            }
        }

        private static void Notify(string text)
        {
            try
            {
                InformationManager.DisplayMessage(new InformationMessage(text, Colors.Yellow));
            }
            catch
            {
                // ignore
            }
        }
    }
}
