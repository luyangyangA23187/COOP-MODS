using System;
using System.Globalization;
using System.Security.Cryptography;

namespace LivingCharacters
{
    /// <summary>
    /// 一个战役一份的性格世界状态（服务端权威）。
    ///
    /// 旧档没有这三个存档字段：明确走 Legacy，结果与 2026-12-05 之前的 StringId 算法逐字一致。
    /// 新战役由服务端用加密随机数生成一个 64 位种子；之后双端只复算，不逐英雄联网随机。
    /// 客户端在应答到达前 Ready=false：UI 显示等待同步，自定义特质与抖动不先按旧档算法冒充结果。
    /// </summary>
    internal static class PersonalityState
    {
        public const int LegacyMode = 0;
        public const int SeededMode = 1;
        public const int LegacyAlgorithmVersion = 0;
        public const int CurrentAlgorithmVersion = 1;
        public const int ProtocolVersion = 1;

        private static readonly object Gate = new object();

        // 纯离线自检/不进入战役时不应改变旧算法。OnGameStart 会显式 ResetSession，
        // 真正的联机客户端因此必须等服务端快照，而不是靠这个初值显示性格。
        private static bool _ready = true;
        private static int _mode = LegacyMode;
        private static ulong _seed;
        private static int _version = LegacyAlgorithmVersion;

        public static bool Ready
        {
            get { lock (Gate) { return _ready; } }
        }

        public static bool IsSeeded
        {
            get { lock (Gate) { return _ready && _mode == SeededMode; } }
        }

        /// <summary>换服/换档/新开战役的起点：未知，不回退成另一套性格。</summary>
        public static void ResetSession()
        {
            lock (Gate)
            {
                _ready = false;
                _mode = LegacyMode;
                _seed = 0UL;
                _version = LegacyAlgorithmVersion;
            }
        }

        /// <summary>服务端新战役事件调用。只随机这一次，之后存档与双端复算都固定。</summary>
        public static void BeginNewCampaign()
        {
            ulong generated = GenerateSeed();
            SetSeeded(generated);
            Log.Info("[personality] 新战役世界种子已生成：mode=seeded version="
                + CurrentAlgorithmVersion + " seed=" + SeedText(generated));
        }

        /// <summary>服务端从 SyncData 恢复。旧档缺字段时传入 0 / 空 / 0，精确保留旧性格。</summary>
        public static bool LoadServer(int mode, string seedText, int version)
        {
            bool ok = Apply(mode, seedText, version);
            if (ok)
            {
                Log.Info("[personality] 服务端世界状态已恢复：" + Describe());
            }
            else
            {
                Log.Error("[personality] 存档里的世界状态无效，保持未就绪；不会静默换成另一套性格", null);
            }
            return ok;
        }

        /// <summary>客户端在游戏线程应用服务端应答。重复应用同一快照是幂等的。</summary>
        public static bool ApplyClient(int mode, string seedText, int version)
        {
            bool ok = Apply(mode, seedText, version);
            if (ok)
            {
                Log.Info("[personality] 已采用服务端世界状态：" + Describe());
            }
            else
            {
                Log.Warn("[personality] 拒绝了无效的服务端世界状态，等待重试");
            }
            return ok;
        }

        /// <summary>存档/IPC 共用的小快照。Seed 用 16 位十六进制，避开 ulong 的序列化差异。</summary>
        public static bool TrySnapshot(out int mode, out string seedText, out int version)
        {
            lock (Gate)
            {
                mode = _mode;
                seedText = _mode == SeededMode ? SeedText(_seed) : string.Empty;
                version = _version;
                return _ready;
            }
        }

        /// <summary>
        /// 自定义特质与抖动共用的键材料。
        /// Legacy 必须原样返回 heroId；Seeded 把世界种子和算法版本混入，但不在每次调用中使用 Random。
        /// 未就绪返回 null，调用方会得到“无自定义特质、零抖动”，UI 同时显式显示等待同步。
        /// </summary>
        public static string Material(string heroId)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return heroId;
            }
            lock (Gate)
            {
                if (!_ready)
                {
                    return null;
                }
                if (_mode == LegacyMode)
                {
                    return heroId;
                }
                return "LCPS" + _version.ToString(CultureInfo.InvariantCulture)
                    + "|" + SeedText(_seed) + "|" + heroId;
            }
        }

        public static string Describe()
        {
            lock (Gate)
            {
                if (!_ready)
                {
                    return "pending";
                }
                return _mode == LegacyMode
                    ? "mode=legacy version=0"
                    : "mode=seeded version=" + _version.ToString(CultureInfo.InvariantCulture)
                        + " seed=" + SeedText(_seed);
            }
        }

        private static bool Apply(int mode, string seedText, int version)
        {
            if (mode == LegacyMode && string.IsNullOrEmpty(seedText)
                && version == LegacyAlgorithmVersion)
            {
                lock (Gate)
                {
                    _ready = true;
                    _mode = LegacyMode;
                    _seed = 0UL;
                    _version = LegacyAlgorithmVersion;
                }
                return true;
            }

            ulong parsed;
            if (mode != SeededMode || version != CurrentAlgorithmVersion
                || !TryParseSeed(seedText, out parsed))
            {
                ResetSession();
                return false;
            }

            SetSeeded(parsed);
            return true;
        }

        private static void SetSeeded(ulong seed)
        {
            lock (Gate)
            {
                _ready = true;
                _mode = SeededMode;
                _seed = seed;
                _version = CurrentAlgorithmVersion;
            }
        }

        private static ulong GenerateSeed()
        {
            byte[] bytes = new byte[8];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                // 0 是合法哈希盐，但保留它作为“没有种子”的外部哨兵更不容易接错线。
                do
                {
                    rng.GetBytes(bytes);
                } while (BitConverter.ToUInt64(bytes, 0) == 0UL);
            }
            return BitConverter.ToUInt64(bytes, 0);
        }

        private static bool TryParseSeed(string text, out ulong seed)
        {
            return ulong.TryParse(text, NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out seed) && seed != 0UL;
        }

        private static string SeedText(ulong seed)
        {
            return seed.ToString("x16", CultureInfo.InvariantCulture);
        }
    }
}
