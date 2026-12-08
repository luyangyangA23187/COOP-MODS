using System;
using CoopBridge;
using CoopBridge.Sync;

namespace MultipleFix
{
    /// <summary>
    /// 客户端**唯一**的装备写入口：把"这个英雄的三套装备应该是什么样"作为一条 C 命令
    /// （Kind = equip.set）发给服务端，由服务端在自己的游戏线程里经原版入口写进去。
    ///
    /// 为什么客户端不自己写（2026-12 改造）：Coop 对 Equipment 的每个方法都做了 transpile
    /// （GenericPatches.ArrayAssignIntercept 拦 _itemSlots 的赋值），客户端分支直接 return，
    /// 本地写会被丢掉；而服务端写了之后 Coop 会逐槽广播 ItemSlotsArrayUpdated 给所有客户端。
    /// 所以客户端既不该写、也不需要自己维护"最后已知良好"之类的影子状态——权威值由 Coop 同步下来。
    ///
    /// 回执只在失败时打扰玩家（成功时 Coop 广播的装备本身就会刷新界面）。
    /// </summary>
    internal static class EquipmentCommands
    {
        /// <summary>提交一次装备变更。返回 false 表示通道没就绪、这次没发出去。</summary>
        public static bool Submit(string heroId, string spec)
        {
            if (string.IsNullOrEmpty(heroId) || string.IsNullOrEmpty(spec))
            {
                return false;
            }
            if (!Env.IsCoopLoaded)
            {
                // 单机没有权威端要对齐：本地就是权威，不需要提交。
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
