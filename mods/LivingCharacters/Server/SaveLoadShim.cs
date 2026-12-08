using System;
using System.Reflection;
using TaleWorlds.Library;

namespace LivingCharacters
{
    /// <summary>原版 ArchiveSerializer 用 int16 写长度；负前缀表示已截断，真实长度通常为 length+65536，正常条目不能进此补丁。
    /// 写盘字节仍完整；只对负数长度修复 BinaryReader.ReadBytes 的 OverflowException。</summary>
    internal static class SaveLoadShim
    {
        private static int _fixed;
        private static int _clamped;

        public static bool Installed { get; private set; }

        public static void Install()
        {
            if (Installed)
            {
                return;
            }

            try
            {
                HarmonyHandle harmony = HarmonyHost.Create("LivingCharacters.SaveLoadShim");
                MethodInfo target = typeof(BinaryReader).GetMethod(
                    "ReadBytes",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    new[] { typeof(int) },
                    null);
                if (target == null)
                {
                    Log.Warn("[saveload] 没找到 BinaryReader.ReadBytes(int)，旧存档修复补丁未安装");
                    return;
                }

                MethodInfo prefix = typeof(SaveLoadShim).GetMethod(
                    nameof(ReadBytesPrefix),
                    BindingFlags.Static | BindingFlags.NonPublic);
                if (!harmony.Patch(target, prefix: prefix))
                {
                    Log.Warn("[saveload] BinaryReader.ReadBytes(int) 补丁挂载失败");
                    return;
                }
                Installed = true;
                Log.Info("[saveload] 旧存档长度前缀修复已装（负数长度 → +65536，仅对坏条目生效）");
            }
            catch (Exception e)
            {
                Log.Error("[saveload] 安装失败", e);
            }
        }

        private static void ReadBytesPrefix(ref int length, BinaryReader __instance)
        {
            if (length >= 0)
            {
                return;
            }

            int repaired = length + 65536;
            int available = __instance != null ? __instance.UnreadByteCount : -1;
            if (available >= 0 && repaired > available)
            {
                // 真实长度超过 64KB 时 +65536 不够，退一步按"剩余字节"读，别申请一个巨大的数组。
                Log.Warn("[saveload] 条目长度 " + length + " 修回 " + repaired
                    + " 仍超过剩余 " + available + " 字节，按剩余读（内容可能被截断）");
                repaired = available;
                System.Threading.Interlocked.Increment(ref _clamped);
            }

            int total = System.Threading.Interlocked.Increment(ref _fixed);
            if (total <= 8 || total % 50 == 0)
            {
                Log.Warn("[saveload] 修复溢出条目长度 " + length + " -> " + repaired + "（第 " + total + " 次）");
            }
            length = repaired;
        }
    }
}
