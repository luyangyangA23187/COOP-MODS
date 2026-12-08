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
                // 会话重置会退订 IPC，但 Harmony 补丁和 Installed 仍在；每轮先确认订阅已恢复。
                bool ipcOk = IpcBridge.TryInstallServer();
                if (Installed)
                {
                    if (!ipcOk)
                    {
                        Installed = false;
                    }
                    return;
                }


                if (!Config.Current.AiEnable)
                {
                    // 不能无条件 `Installed = true`：`ai_enable=false` 时那一次 IPC 安装失败就再也不会重试，事件通道整局不通；等 IPC 真的就绪才收口。
                    if (ipcOk && !Installed)
                    {
                        Installed = true;
                        Log.Info("[bootstrap] ai disabled, no patch（IPC 就绪）");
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
                bool allOk = ipcOk && targetOk && tacticsOk && hooksOk && driveSettled && tpSettled;
                string status = "ipc=" + ipcOk + " target=" + targetOk
                    + " tactics=" + (TacticsConfig.Current.Enable ? tacticsOk.ToString() : "off")
                    + " personality=" + PersonalityHooks.PatchedCount + "/" + hooksOk
                    + " drive=" + (Config.Current.AiDrive ? driveOk.ToString() : "off")
                    + " marriage=BeforeHeroesMarried"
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
