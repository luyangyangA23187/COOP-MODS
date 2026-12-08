using System;
using CoopBridge;
using CoopBridge.Sync;

namespace MultipleFix
{
    /// <summary>
    /// 客户端只能提交完整 spec；本地修改仅是预览，权威写入只发生在服务端游戏线程。
    /// 服务端写槽后由 Coop 原生整包与 equip.auth 纠正客户端，不维护客户端影子权威。
    /// </summary>
    internal static class EquipmentCommands
    {
        public static bool Submit(string heroId, string spec)
        {
            if (string.IsNullOrEmpty(heroId) || string.IsNullOrEmpty(spec))
            {
                return false;
            }
            if (!Env.IsCoopLoaded)
            {
                return false;
            }

            string id = heroId;
            string payload = spec;

            bool sent = SyncKernel.Send(
                SyncCommands.EquipSet,
                id,
                writer =>
                {
                    writer.Add(id);
                    writer.Add(payload);
                },
                (ok, reason) => Reply(id, ok, reason));

            if (!sent)
            {
                Log.Warn("[equip] 装备请求发不出去（同步通道没就绪 / 还没连上服务端）：" + heroId);
                return false;
            }

            Log.Info("[equip] 已提交装备变更，等服务端回执：" + heroId);
            return true;
        }

        private static void Reply(string heroId, bool ok, string reason)
        {
            if (ok)
            {
                Log.Info("[equip] 服务端已应用装备：" + heroId);
                return;
            }

            Log.Warn("[equip] 服务端拒绝装备变更：" + heroId + " | " + reason);
            Notify.Warn(string.IsNullOrEmpty(reason)
                ? "装备没有改成。"
                : "装备同步失败：" + reason);
        }
    }
}
