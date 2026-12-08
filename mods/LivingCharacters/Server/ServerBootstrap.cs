using System;

namespace LivingCharacters
{
    /// <summary>服务端补丁的安装入口；模型/战役没就绪时返回 false，外层每 2 秒重试。</summary>
    internal static class ServerBootstrap
    {
        public static bool Installed { get; private set; }
        private static string _lastError = string.Empty;
        private static string _lastStatus = string.Empty;

        public static void TryInstall()
        {
            if (Installed || !Env.IsServer)
            {
                return;
            }

            try
            {
                // 百科「近期事件」的数据源：订阅客户端的请求（和 AI 开关无关，先装）。
                // IPC 程序集要等 Coop 把 Common 载入后才能动态加载，没就绪时下次重试。
                bool ipcOk = IpcBridge.TryInstallServer();

                if (!Config.Current.AiEnable)
                {
                    // 2026-11-27 评审修正（P1）：原来这里无条件 `Installed = true`，
                    // 于是「ai_enable=false」时那一次 IPC 安装失败就再也不会重试，
                    // 事件通道整局不通。现在等 IPC 真的就绪才收口。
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
                // 战术常识只调整候选分；人格驱动仍可有理由地越过这层建议。
                bool tacticsOk = !TacticsConfig.Current.Enable || ScoreGate.Install();
                // 性格 → 各决策域的乘数（外交/巡逻/联盟/投票/战斗/补兵…）。
                bool hooksOk = PersonalityHooks.Install();
                // H：直接改写 AI 已选行动（默认关，配 ai_drive）。
                bool driveOk = PersonalityDrivePatch.Install();
                bool marriageOk = MarriagePatch.Install();
                // 第三方介入：战斗开场扫附近的第三方部队（Config 关掉时 Install 直接返回 false）。
                bool tpOk = ThirdPartyIntervention.Install();

                // 「配置关掉」不等于「装失败」：关掉的域不用等。
                bool driveSettled = !Config.Current.AiDrive || driveOk;
                bool tpSettled = !Config.Current.AiThirdParty || tpOk;

                // 2026-11-27 评审修正（P1）：原来 `targetOk || hooksOk` 就算装完，
                // 于是 drive/marriage/tp 一旦失败就永不重试。现在要求「所有启用项都装好」。
                // 重复调用是安全的：每个 Install 内部都有自己的 `_installed`/`PatchedSet` 去重。
                bool allOk = ipcOk && targetOk && tacticsOk && hooksOk && driveSettled && marriageOk && tpSettled;
                string status = "ipc=" + ipcOk + " target=" + targetOk
                    + " tactics=" + (TacticsConfig.Current.Enable ? tacticsOk.ToString() : "off")
                    + " personality=" + PersonalityHooks.PatchedCount + "/" + hooksOk
                    + " drive=" + (Config.Current.AiDrive ? driveOk.ToString() : "off")
                    + " marriage=" + marriageOk
                    + " thirdParty=" + (Config.Current.AiThirdParty ? tpOk.ToString() : "off");

                if (allOk)
                {
                    Installed = true;
                    Log.Info("[bootstrap] ai patches: " + status);
                }
                else if (!string.Equals(status, _lastStatus, StringComparison.Ordinal))
                {
                    // 只在状态变化时打，避免每 5 秒刷一行。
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
