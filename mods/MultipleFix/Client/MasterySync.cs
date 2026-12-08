using System;
using System.Collections.Generic;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Library;

namespace MultipleFix
{
    /// <summary>客户端精通请求：零乐观写，等服务端回执和 Coop 的 Perk 状态广播。</summary>
    internal static class MasterySync
    {
        private static readonly HashSet<string> Submitted = new HashSet<string>(StringComparer.Ordinal);

        public static bool Submit(Hero hero, PerkObject perk, Action onApplied, bool quiet = false)
        {
            if (hero == null || perk == null || string.IsNullOrEmpty(hero.StringId))
            {
                return false;
            }
            if (hero.GetPerkValue(perk))
            {
                RunApplied(onApplied);
                return true;
            }

            string key = hero.StringId + "|" + perk.StringId;
            if (!Submitted.Add(key))
            {
                return true;
            }

            if (!Env.IsCoopLoaded)
            {
                string localError = MasteryServer.Apply(hero, perk);
                if (!string.IsNullOrEmpty(localError))
                {
                    Submitted.Remove(key);
                    if (!quiet)
                    {
                        Notify(localError);
                    }
                    return false;
                }
                Submitted.Remove(key);
                if (!quiet)
                {
                    Notify("已精通：" + hero.Name + " 取得「" + perk.Name + "」。");
                }
                RunApplied(onApplied);
                return true;
            }

            string heroId = hero.StringId;
            string perkId = perk.StringId;
            bool sent = SyncKernel.Send(
                SyncCommands.PerkMastery,
                heroId,
                writer =>
                {
                    writer.Add(heroId);
                    writer.Add(perkId);
                },
                (ok, reason) => Complete(key, hero, perk, ok, reason, onApplied, quiet));
            if (!sent)
            {
                Submitted.Remove(key);
                if (!quiet)
                {
                    Notify("还没连上服务端，这次没有精通。");
                }
                return false;
            }

            Log.Info("[mastery] 已提交精通请求：" + key);
            if (!quiet)
            {
                Notify("已提交精通请求，等服务端确认…");
            }
            return true;
        }

        public static void ResetSession()
        {
            Submitted.Clear();
        }

        private static void Complete(string key, Hero hero, PerkObject perk, bool ok, string reason,
            Action onApplied, bool quiet)
        {
            Submitted.Remove(key);
            if (!ok)
            {
                Log.Warn("[mastery] 服务端拒绝精通：" + key + " | " + reason);
                if (!quiet)
                {
                    Notify(string.IsNullOrEmpty(reason) ? "这次没有精通。" : reason);
                }
                RunApplied(onApplied);
                return;
            }

            Log.Info("[mastery] 服务端已授予：" + key);
            if (!quiet)
            {
                Notify("已精通：" + hero.Name + " 取得「" + perk.Name + "」。");
            }
            RunApplied(onApplied);
        }

        private static void RunApplied(Action callback)
        {
            if (callback == null)
            {
                return;
            }
            try
            {
                callback();
            }
            catch (Exception e)
            {
                Log.Warn("[mastery] 回执后的界面刷新失败：" + e.Message);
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
