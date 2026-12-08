using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace HOI
{
    /// <summary>一对交战王国：以 StringId 判等，避免 Coop 同步后对象引用不同导致 Hash 对不上。</summary>
    internal readonly struct WarPair : IEquatable<WarPair>
    {
        public readonly Kingdom First;
        public readonly Kingdom Second;

        public WarPair(Kingdom a, Kingdom b)
        {
            if (string.CompareOrdinal(a.StringId, b.StringId) <= 0)
            {
                First = a;
                Second = b;
            }
            else
            {
                First = b;
                Second = a;
            }
        }

        public bool Equals(WarPair other)
        {
            return string.Equals(First.StringId, other.First.StringId, StringComparison.Ordinal)
                && string.Equals(Second.StringId, other.Second.StringId, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is WarPair other && Equals(other);
        }

        public override int GetHashCode()
        {
            int h1 = First.StringId == null ? 0 : First.StringId.GetHashCode();
            int h2 = Second.StringId == null ? 0 : Second.StringId.GetHashCode();
            return unchecked((h1 * 397) ^ h2);
        }

        public string Describe()
        {
            string n1;
            string n2;
            try { n1 = First.Name == null ? First.StringId : First.Name.ToString(); }
            catch { n1 = First.StringId; }
            try { n2 = Second.Name == null ? Second.StringId : Second.Name.ToString(); }
            catch { n2 = Second.StringId; }
            return n1 + "[" + First.StringId + "] vs " + n2 + "[" + Second.StringId + "]";
        }
    }

    /// <summary>Coop 读档/加入会重放旧 WarDeclared，必须轮询并用 WarStartDate 过滤旧战；服务端不放音，非大地图不补放。</summary>
    internal static class WarWatcher
    {
        private const string SoundEventName = "hoi/declare_war";

        private const float StaleWarDays = 0.05f;

        private const int PollIntervalMs = 250;

        private static readonly HashSet<WarPair> Empty = new HashSet<WarPair>();

        private static bool _running;
        private static HashSet<WarPair> _previous;
        private static int _lastPollTick;
        private static DateTime _lastLateStartAttemptUtc;

        private static int _soundId = int.MinValue;
        private static bool _playFailedLogged;

        private sealed class PlayingSound
        {
            public DateTime ReleaseAt;
            public SoundEvent Event;
        }

        private static readonly List<PlayingSound> PlayingSounds = new List<PlayingSound>();
        private static readonly TimeSpan SoundLifetime = TimeSpan.FromSeconds(8);

        public static bool IsRunning
        {
            get { return _running; }
        }

        public static void Start()
        {
            _running = true;
            _previous = null;
            _lastPollTick = 0;
            Log.Info("[war] 宣战监听已启动（每 " + PollIntervalMs + "ms 扫描一次王国战争状态）");

            if (Campaign.Current == null)
            {
                return;
            }

            try
            {
                int probe = SoundEvent.GetEventIdFromString(SoundEventName);
                Log.Info("[war] 音效查询 '" + SoundEventName + "' -> id=" + probe
                    + (probe < 0 ? " (未注册)" : string.Empty));
            }
            catch (Exception e)
            {
                Log.Warn("[war] 启动时音效查询异常: " + e.Message);
            }
        }

        public static void Stop()
        {
            if (_running)
            {
                Log.Info("[war] 宣战监听已停止");
            }
            _running = false;
            _previous = null;
            ReleaseAllSounds();
        }

        /// <summary>Coop 读档/重连时 `OnGameInitializationFinished` 可能在 `Campaign.Current` 还没赋值时就被调用，那一帧会跳过启动；这里等战役和王国列表就绪后补启动。</summary>
        private static void TryLateStart()
        {
            try
            {
                Campaign campaign = Campaign.Current;
                if (campaign == null)
                {
                    return;
                }

                DateTime now = DateTime.UtcNow;
                if ((now - _lastLateStartAttemptUtc).TotalSeconds < 1.0)
                {
                    return;
                }
                _lastLateStartAttemptUtc = now;

                if (campaign.Kingdoms.Count == 0)
                {
                    return;
                }

                // 等回到大地图再开始，避免在读档/战斗加载的中间态建快照。
                if (Mission.Current != null)
                {
                    return;
                }

                Start();
                Log.Info("[war] 延迟启动：OnGameInitializationFinished 时 Campaign 未就绪，已从 tick 补上");
            }
            catch (Exception e)
            {
                Log.Error("[war] 延迟启动失败: " + e);
            }
        }

        public static void Tick()
        {
            ReleaseFinishedSounds();
            if (!_running)
            {
                TryLateStart();
                return;
            }

            int now = Environment.TickCount;
            if (_lastPollTick != 0 && unchecked(now - _lastPollTick) < PollIntervalMs)
            {
                return;
            }
            _lastPollTick = now;

            try
            {
                Campaign campaign = Campaign.Current;
                if (campaign == null)
                {
                    _previous = null;
                    return;
                }

                HashSet<WarPair> current = BuildSnapshot();
                if (_previous == null)
                {
                    _previous = current;
                    Log.Info("[war] 初始快照: 王国=" + campaign.Kingdoms.Count
                        + " 交战对=" + current.Count);
                    return;
                }

                List<WarPair> newPairs = FindNewPairs(_previous, current);
                _previous = current;

                if (newPairs.Count == 0)
                {
                    return;
                }

                bool onMap = false;
                try
                {
                    onMap = IsOnMap();
                }
                catch (Exception e)
                {
                    Log.Error("[war] 地图状态判定失败: " + e);
                }

                for (int i = 0; i < newPairs.Count; i++)
                {
                    HandleNewWar(newPairs[i], onMap);
                }
            }
            catch (Exception e)
            {
                Log.Error("[war] 轮询失败: " + e);
            }
        }

        internal static HashSet<WarPair> BuildSnapshot()
        {
            HashSet<WarPair> result = new HashSet<WarPair>();
            var kingdoms = Kingdom.All;
            if (kingdoms == null)
            {
                return result;
            }

            for (int i = 0; i < kingdoms.Count; i++)
            {
                Kingdom a = kingdoms[i];
                if (a == null || a.IsEliminated)
                {
                    continue;
                }

                for (int j = i + 1; j < kingdoms.Count; j++)
                {
                    Kingdom b = kingdoms[j];
                    if (b == null || b.IsEliminated)
                    {
                        continue;
                    }

                    bool atWar;
                    try
                    {
                        atWar = a.IsAtWarWith(b);
                    }
                    catch
                    {
                        atWar = false;
                    }

                    if (atWar)
                    {
                        result.Add(new WarPair(a, b));
                    }
                }
            }

            return result;
        }

        internal static List<WarPair> FindNewPairs(HashSet<WarPair> previous, HashSet<WarPair> current)
        {
            List<WarPair> added = new List<WarPair>();
            if (current == null)
            {
                return added;
            }

            HashSet<WarPair> before = previous ?? Empty;
            foreach (WarPair pair in current)
            {
                if (!before.Contains(pair))
                {
                    added.Add(pair);
                }
            }
            return added;
        }

        internal static bool IsOnMap()
        {
            if (Campaign.Current == null)
            {
                return false;
            }
            if (Mission.Current != null)
            {
                return false;
            }

            GameStateManager states = GameStateManager.Current;
            if (states != null && states.ActiveState is MissionState)
            {
                return false;
            }
            return true;
        }

        private static void HandleNewWar(WarPair pair, bool onMap)
        {
            string name;
            try
            {
                name = pair.Describe();
            }
            catch
            {
                name = "?";
            }

            bool dedicated = false;
            try
            {
                dedicated = GameNetwork.IsDedicatedServer;
            }
            catch
            {
                dedicated = false;
            }

            if (dedicated)
            {
                Log.Info("[war] 新宣战 " + name + " | 专用服务器，不播");
                return;
            }

            if (!HOISubModule.Cfg.WarSoundEnabled)
            {
                Log.Info("[war] 新宣战 " + name + " | 音效已在配置里关闭");
                return;
            }

            if (HOISubModule.Cfg.WarSoundVolume <= 0)
            {
                Log.Info("[war] 新宣战 " + name + " | 音量为 0%，跳过");
                return;
            }

            if (IsStaleWar(pair))
            {
                Log.Info("[war] 新宣战(旧战同步) " + name + " | 跳过");
                return;
            }

            if (!onMap)
            {
                Log.Info("[war] 新宣战 " + name + " | 玩家不在大地图（战场/场景），跳过");
                return;
            }

            int soundId = ResolveSoundId();
            if (soundId < 0)
            {
                return;
            }

            if (PlayDeclareWarSound(soundId))
            {
                Log.Info("[war] 新宣战 " + name + " | 播放 HOI 宣战音效");
            }
            else if (!_playFailedLogged)
            {
                _playFailedLogged = true;
                Log.Error("[war] 所有播放方式都失败（音效名 " + SoundEventName
                    + "，检查 ModuleData\\module_sounds.xml 与 ModuleSounds\\declare_war.wav）");
            }
        }

        /// <summary>PlaySound2D 在 1.4.8 播不了自定义 module_sound，不能把它作为唯一播放路径。</summary>
        private static bool PlayDeclareWarSound(int soundId)
        {
            Vec3 listener = Vec3.Zero;
            try
            {
                listener = SoundManager.GetListenerFrame().origin;
            }
            catch
            {
                listener = Vec3.Zero;
            }

            try
            {
                if (MBSoundEvent.PlaySound(soundId, listener))
                {
                    Log.Info("[war] 播放方式: MBSoundEvent.PlaySound id=" + soundId);
                    return true;
                }
                Log.Warn("[war] MBSoundEvent.PlaySound 返回 false");
            }
            catch (Exception e)
            {
                Log.Warn("[war] MBSoundEvent.PlaySound 异常: " + e.Message);
            }

            SoundEvent created = null;
            try
            {
                created = SoundEvent.CreateEventFromString(SoundEventName, null);
            }
            catch (Exception e)
            {
                Log.Warn("[war] CreateEventFromString 异常: " + e.Message);
            }
            if (created != null && PlayOwnedSound(created, "CreateEventFromString"))
            {
                return true;
            }

            // 外部文件事件绕开 module_sound 事件表。
            SoundEvent external = null;
            string wavPath = HoiPaths.SoundFile;
            try
            {
                external = SoundEvent.CreateEventFromExternalFile(
                    "hoi_declare_war_ext", wavPath, null, false, false);
            }
            catch (Exception e)
            {
                Log.Warn("[war] CreateEventFromExternalFile 异常: " + e.Message);
            }
            if (external != null && PlayOwnedSound(external, "CreateEventFromExternalFile " + wavPath))
            {
                return true;
            }

            try
            {
                if (SoundEvent.PlaySound2D(soundId))
                {
                    Log.Info("[war] 播放方式: PlaySound2D id=" + soundId);
                    return true;
                }
                Log.Warn("[war] PlaySound2D 返回 false");
            }
            catch (Exception e)
            {
                Log.Warn("[war] PlaySound2D 异常: " + e.Message);
            }

            try
            {
                if (SoundManager.StartOneShotEvent(SoundEventName, listener))
                {
                    Log.Info("[war] 播放方式: StartOneShotEvent " + SoundEventName);
                    return true;
                }
                if (SoundManager.StartOneShotEvent("event:/" + SoundEventName, listener))
                {
                    Log.Info("[war] 播放方式: StartOneShotEvent event:/" + SoundEventName);
                    return true;
                }
                Log.Warn("[war] StartOneShotEvent 两种名字都返回 false");
            }
            catch (Exception e)
            {
                Log.Warn("[war] StartOneShotEvent 异常: " + e.Message);
            }

            return false;
        }

        private static bool PlayOwnedSound(SoundEvent soundEvent, string method)
        {
            bool retained = false;
            try
            {
                if (!soundEvent.IsValid)
                {
                    Log.Warn("[war] " + method + " valid=false");
                    return false;
                }

                bool ok = soundEvent.Play();
                Log.Info("[war] 播放方式: " + method + " valid=True play=" + ok);
                if (!ok)
                {
                    return false;
                }

                PlayingSounds.Add(new PlayingSound
                {
                    Event = soundEvent,
                    ReleaseAt = DateTime.UtcNow + SoundLifetime,
                });
                retained = true;
                return true;
            }
            catch (Exception e)
            {
                Log.Warn("[war] " + method + " 异常: " + e.Message);
                return false;
            }
            finally
            {
                if (!retained)
                {
                    ReleaseSound(soundEvent);
                }
            }
        }

        private static void ReleaseFinishedSounds()
        {
            DateTime now = DateTime.UtcNow;
            for (int i = PlayingSounds.Count - 1; i >= 0; i--)
            {
                if (PlayingSounds[i].ReleaseAt > now)
                {
                    continue;
                }
                ReleaseSound(PlayingSounds[i].Event);
                PlayingSounds.RemoveAt(i);
            }
        }

        private static void ReleaseAllSounds()
        {
            for (int i = 0; i < PlayingSounds.Count; i++)
            {
                ReleaseSound(PlayingSounds[i].Event);
            }
            PlayingSounds.Clear();
        }

        private static void ReleaseSound(SoundEvent soundEvent)
        {
            try { soundEvent.Release(); }
            catch { /* ignore */ }
        }

        private static bool IsStaleWar(WarPair pair)
        {
            try
            {
                StanceLink stance = pair.First.GetStanceWith(pair.Second);
                if (stance == null)
                {
                    return false;
                }
                return stance.WarStartDate.ElapsedDaysUntilNow > StaleWarDays;
            }
            catch
            {
                return false;
            }
        }

        private static int ResolveSoundId()
        {
            if (_soundId != int.MinValue)
            {
                return _soundId;
            }

            try
            {
                int id = SoundEvent.GetEventIdFromString(SoundEventName);
                if (id < 0)
                {
                    // 兼容某些版本把 module_sound 注册到 event:/ 命名空间下的情况。
                    id = SoundEvent.GetEventIdFromString("event:/" + SoundEventName);
                }

                _soundId = id;
                if (id < 0)
                {
                    Log.Error("[war] 找不到音效 '" + SoundEventName
                        + "'；检查 ModuleData\\module_sounds.xml 是否被加载、ModuleSounds\\declare_war.wav 是否存在");
                }
                else
                {
                    Log.Info("[war] 音效已解析: " + SoundEventName + " -> id=" + id);
                }
            }
            catch (Exception e)
            {
                _soundId = -1;
                Log.Error("[war] 解析音效 id 异常: " + e);
            }

            return _soundId;
        }
    }
}
