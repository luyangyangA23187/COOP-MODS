using System;
using System.Reflection;
using TaleWorlds.Library;

namespace LivingCharacters
{
    /// <summary>
    /// 旧存档抢救补丁：把「长度前缀溢出」的存档条目读回来。
    ///
    /// 原版存档格式每个条目的长度是 int16（`ArchiveSerializer.SerializeEntry` 里的
    /// `WriteShort((short)entry.Data.Length)`）。条目超过 32767 字节时长度变负数，
    /// 读档时 `BinaryReader.ReadBytes(负数)` 抛 OverflowException，整份存档读不开。
    /// 写的时候字节是全的，只是前缀被截断 —— 所以负数长度 `+65536` 就是真实长度。
    ///
    /// 只对负数长度生效；正常存档永远走不到这里。装它的唯一目的是让
    /// 2026-11-28 之前「整份记忆库当一个大字符串」写坏的旧存档能被读出来，
    /// 读出来后新存法（外部存储）会把数据迁走，下一份存档就不再需要它。
    /// </summary>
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
                harmony.Patch(target, prefix: prefix);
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
