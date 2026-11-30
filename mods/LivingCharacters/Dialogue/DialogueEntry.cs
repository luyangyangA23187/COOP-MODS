using System;
using CoopDialogue;
using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    /// <summary>
    /// **本模组所有对话的唯一入口**。加新对话只做两件事：
    ///
    /// 1. 在 `Dialogue\` 下新建一个 `XxxDialogue.cs`，里面写 `Dialogue.Define(...)...Register()`；
    /// 2. 在下面的 <see cref="RegisterAll"/> 里加一行调用。
    ///
    /// 统一在这里做的三件事：
    /// - `Dialogue.Configure("lc")` → 所有对话行 id 都是 `lc.*`，不会和别的 mod 撞；
    /// - `Dialogue.Marker`（默认 `◆ `）→ 每条玩家选项前面的统一记号，一眼分清原版选项；
    /// - `Dialogue.MeProvider` → Coop 下"我"要走玩家表，不能用裸的 `Hero.MainHero`。
    ///
    /// 对话只存在客户端（专用服务器没有会话界面），所以整个文件只在 netstandard2.0 编译。
    /// </summary>
    internal static class DialogueEntry
    {
        private static bool _registered;

        /// <summary>注册定义（静态，一次进程一次）。必须在任何会话开始前调用。</summary>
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

                // ── 这里往下加我们的对话 ──
                MarriageDialogue.Register();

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

        /// <summary>把对话行为挂到战役上（每个战役一次）。</summary>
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

            // 一次会话打印一遍完整清单（id / 锚点 / 台词 / 结局），排查"为什么看不到某条"最省事。
            Log.Info(Dialogue.Describe());
        }
    }
}
