using System;
using System.Globalization;
using System.Security.Cryptography;

namespace LivingCharacters
{
    /// <summary>性格世界状态由服务端权威存档/下发；客户端未收到快照前 Ready=false，不得按旧算法显示另一套性格。
    /// 旧档缺少字段必须走 Legacy，保持旧 StringId 算法逐字一致。</summary>
    internal static class PersonalityState
    {
        public const int MissingMode = -2;
        public const int LegacyMode = 0;
        public const int SeededMode = 1;
        public const int LegacyAlgorithmVersion = 0;
        public const int CurrentAlgorithmVersion = 1;
        public const int ProtocolVersion = 1;

        private static readonly object Gate = new object();

        // 初值仅供离线自检；联机客户端必须由 OnGameStart ResetSession 后等待服务端快照。
        private static bool _ready = true;
        private static int _mode = LegacyMode;
        private static ulong _seed;
        private static int _version = LegacyAlgorithmVersion;

        // 服务端最后确认过的世界状态。会话重建会清运行时状态，但服务端不能因此丢掉读档时恢复的种子。
        private static bool _serverStateKnown;
        private static int _serverMode = LegacyMode;
        private static string _serverSeed = string.Empty;
        private static int _serverVersion = LegacyAlgorithmVersion;

        public static bool Ready
        {
            get { lock (Gate) { return _ready; } }
        }

        public static bool IsSeeded
        {
            get { lock (Gate) { return _ready && _mode == SeededMode; } }
        }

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

        /// <summary>服务端会话重建：保留最后确认过的世界状态；一次都没确认过才回到 pending。
        /// 1.5.7 只开新档，存档里没有世界状态时由 EnsureServerState 生成种子。</summary>
        public static void ResetSessionForServer()
        {
            lock (Gate)
            {
                if (_serverStateKnown && Apply(_serverMode, _serverSeed, _serverVersion))
                {
                    return;
                }
                _ready = false;
                _mode = LegacyMode;
                _seed = 0UL;
                _version = LegacyAlgorithmVersion;
            }
        }

        /// <summary>服务端每轮安装前调用：还没有世界状态就先按新战役生成，避免整局卡在 pending。</summary>
        public static void EnsureServerState()
        {
            if (Ready)
            {
                return;
            }
            Log.Info("[personality] 服务端读档后仍无世界状态（新档或未含 LC 数据），按新战役生成种子");
            BeginNewCampaign();
        }

        /// <summary>新战役只随机一次，之后由存档和双端复算固定。</summary>
        public static void BeginNewCampaign()
        {
            ulong generated = GenerateSeed();
            SetSeeded(generated);
            lock (Gate)
            {
                RecordServerState(SeededMode, SeedText(generated), CurrentAlgorithmVersion);
            }
            Log.Info("[personality] 新战役世界种子已生成：mode=seeded version="
                + CurrentAlgorithmVersion + " seed=" + SeedText(generated));
        }

        public static bool LoadServer(int mode, string seedText, int version)
        {
            bool ok = Apply(mode, seedText, version);
            if (ok)
            {
                lock (Gate)
                {
                    RecordServerState(mode, seedText ?? string.Empty, version);
                }
                Log.Info("[personality] 服务端世界状态已恢复：" + Describe());
            }
            else
            {
                Log.Error("[personality] 存档里的世界状态无效，保持未就绪；不会静默换成另一套性格", null);
            }
            return ok;
        }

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

        /// <summary>存档/跨端共用的小快照。Seed 用 16 位十六进制，避开 ulong 的序列化差异。</summary>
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

        /// <summary>Legacy 键必须原样使用 heroId；Seeded 混入世界种子与算法版本，不能每次调用 Random。
        /// 未就绪必须返回 null，让调用方得到无自定义特质和零抖动，而不是旧算法结果。</summary>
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

        private static void RecordServerState(int mode, string seedText, int version)
        {
            _serverStateKnown = true;
            _serverMode = mode;
            _serverSeed = seedText ?? string.Empty;
            _serverVersion = version;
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
