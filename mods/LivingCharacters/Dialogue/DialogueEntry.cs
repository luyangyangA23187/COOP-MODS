using System;
using CoopDialogue;
using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    /// <summary>Coop 下「我」必须走玩家表，不能用 Hero.MainHero；对话仅存在客户端。</summary>
    internal static class DialogueEntry
    {
        private static bool _registered;

        /// <summary>必须在任何会话开始前注册。</summary>
        public static void RegisterAll()
        {
            if (_registered)
            {
                return;
            }
            _registered = true;

            try
            {
                // 必须先 Configure 再 Define：最终行 id / token 都带这个前缀。
                Dialogue.Configure("lc");
                Dialogue.Info = Log.Info;
                Dialogue.Warn = Log.Warn;
                Dialogue.Error = Log.Error;
                Dialogue.MeProvider = CoopFamilyBridge.LocalPlayer;

                // 顺序有讲究：先建统一入口，再由各子项挂选项，最后校验并注册（Dialogue.Register 校验节点引用）。
                TalkDialogue.Register();
                MarriageDialogue.Register();
                GiftDialogue.Register();
                TalkDialogue.Commit();

                Log.Info("[dlg] 对话入口就绪：prefix=" + Dialogue.Prefix
                    + " marker=「" + Dialogue.Marker + "」"
                    + " 定义=" + Dialogue.Definitions.Count
                    + " CoopFamily=" + (CoopFamilyBridge.Available ? "已接上" : "未安装/未加载"));
            }
            catch (Exception e)
            {
                Log.Error("[dlg] 对话注册失败", e);
            }
        }

        public static void Install(CampaignGameStarter starter)
        {
            if (starter == null)
            {
                return;
            }
            if (!Config.Current.Enable)
            {
                Log.Info("[dlg] enable=false，对话层跳过");
                return;
            }

            RegisterAll();
            Dialogue.Install(starter);

            Log.Info(Dialogue.Describe());
        }
    }
}
