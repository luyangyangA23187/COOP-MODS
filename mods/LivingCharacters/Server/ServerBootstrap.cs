using System;

namespace LivingCharacters
{
    internal static class ServerBootstrap
    {
        public static bool Installed { get; private set; }
        private static string _lastError = string.Empty;
        private static string _lastStatus = string.Empty;

        public static void TryInstall()
        {
            if (!Env.IsServer)
            {
                return;
            }

            try
            {
                // 会话重置会退订同步层，但 Harmony 补丁和 Installed 仍在；每轮先确认订阅已恢复。
                bool syncOk = LcSync.TryInstallServer();
                GiftService.Install();
                if (Installed)
                {
                    if (!syncOk)
                    {
                        Installed = false;
                    }
                    return;
                }


                // 存档里没有世界状态、或载入后被会话重置清掉就绪位时，服务端先生成种子，
                // 放在 AiEnable 判据之前，避免关 AI 时客户端一直卡在 pending。
                if (!PersonalityState.Ready && TaleWorlds.CampaignSystem.Campaign.Current != null)
                {
                    PersonalityState.EnsureServerState();
                }

                if (!Config.Current.AiEnable)
                {
                    // 不能无条件 `Installed = true`：`ai_enable=false` 时那一次同步层安装失败就再也不会重试，事件通道整局不通；等同步层真的就绪才收口。
                    if (syncOk && !Installed)
                    {
                        Installed = true;
                        Log.Info("[bootstrap] ai disabled, no patch（同步层就绪）");
                    }
                    return;
                }

                if (!PersonalityState.Ready)
                {
                    const string waiting = "world=pending（等待新战役种子或读档恢复）";
                    if (!string.Equals(_lastStatus, waiting, StringComparison.Ordinal))
                    {
                        _lastStatus = waiting;
                        Log.Info("[bootstrap] " + waiting);
                    }
                    return;
                }

                bool targetOk = TargetScorePatch.Install();
                bool tacticsOk = !TacticsConfig.Current.Enable || ScoreGate.Install();
                bool hooksOk = PersonalityHooks.Install();
                bool driveOk = PersonalityDrivePatch.Install();
                bool tpOk = ThirdPartyIntervention.Install();

                bool driveSettled = !Config.Current.AiDrive || driveOk;
                bool tpSettled = !Config.Current.AiThirdParty || tpOk;

                // 必须等所有启用项安装完成才能收口；各 Install 自己保证重试去重。
                bool allOk = syncOk && targetOk && tacticsOk && hooksOk && driveSettled && tpSettled;
                string status = "sync=" + syncOk + " target=" + targetOk
                    + " tactics=" + (TacticsConfig.Current.Enable ? tacticsOk.ToString() : "off")
                    + " personality=" + PersonalityHooks.PatchedCount + "/" + hooksOk
                    + " drive=" + (Config.Current.AiDrive ? driveOk.ToString() : "off")
                    + " thirdParty=" + (Config.Current.AiThirdParty ? tpOk.ToString() : "off");

                if (allOk)
                {
                    Installed = true;
                    Log.Info("[bootstrap] ai patches: " + status);
                }
                else if (!string.Equals(status, _lastStatus, StringComparison.Ordinal))
                {
                    _lastStatus = status;
                    Log.Warn("[bootstrap] 还没装全，5 秒后重试：" + status
                        + "（待重试=" + PersonalityHooks.LastError + "）");
                }
            }
            catch (Exception e)
            {
                Log.Error("[bootstrap] install failed", e);
            }
        }
    }
}
