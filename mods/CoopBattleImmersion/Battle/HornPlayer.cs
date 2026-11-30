using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion
{
    /// <summary>
    /// 号角播放器：优先 3D 定位（声音从说话人/编队位置传来），失败回退 2D。
    ///
    /// 音效资源全部来自原版音效库，模块本身不带任何音频文件，
    /// 因此不需要 module_sounds.xml，也不会和别的声音 mod 抢 event id。
    /// </summary>
    internal sealed class HornPlayer
    {
        private struct PlayingEvent
        {
            public float ReleaseAt;
            public SoundEvent Event;
        }

        private const float ReleaseDelaySeconds = 8f;

        private readonly List<PlayingEvent> _playing = new List<PlayingEvent>();

        public int Played3D;
        public int Played2D;
        public int Failed;

        public bool Play(string eventPath, Vec3 position, float now)
        {
            // 服务器不该有任何本机音画（Env.IsServer 在这里是兜底，主守卫在 ImmersionMissionBehavior.Attach）
            if (CoopBridge.Env.IsServer)
            {
                return false;
            }

            if (string.IsNullOrEmpty(eventPath))
            {
                return false;
            }

            Mission mission = Mission.Current;
            Scene scene = mission == null ? null : mission.Scene;
            if (scene != null)
            {
                try
                {
                    SoundEvent soundEvent = SoundEvent.CreateEventFromString(eventPath, scene);
                    if (soundEvent != null && soundEvent.IsValid)
                    {
                        if (soundEvent.PlayInPosition(position))
                        {
                            _playing.Add(new PlayingEvent { ReleaseAt = now + ReleaseDelaySeconds, Event = soundEvent });
                            Played3D++;
                            return true;
                        }
                        soundEvent.Release();
                    }
                }
                catch (Exception e)
                {
                    Log.Debug("3D 号角失败 " + eventPath + ": " + e.Message);
                }
            }

            try
            {
                if (SoundEvent.PlaySound2D(eventPath))
                {
                    Played2D++;
                    return true;
                }
            }
            catch (Exception e)
            {
                Log.Debug("2D 号角失败 " + eventPath + ": " + e.Message);
            }

            Failed++;
            Log.Warn("号角播放失败: " + eventPath);
            return false;
        }

        /// <summary>到点释放 SoundEvent（不释放会一直挂在 FMOD 上）。</summary>
        public void Tick(float now)
        {
            for (int i = _playing.Count - 1; i >= 0; i--)
            {
                if (_playing[i].ReleaseAt > now)
                {
                    continue;
                }

                try
                {
                    SoundEvent ev = _playing[i].Event;
                    if (ev != null)
                    {
                        ev.Release();
                    }
                }
                catch
                {
                    // 场景已拆时释放会抛，忽略
                }

                _playing.RemoveAt(i);
            }
        }

        public void ReleaseAll()
        {
            for (int i = 0; i < _playing.Count; i++)
            {
                try
                {
                    SoundEvent ev = _playing[i].Event;
                    if (ev != null)
                    {
                        ev.Release();
                    }
                }
                catch
                {
                }
            }
            _playing.Clear();
        }

        public string Stats
        {
            get { return "3d=" + Played3D + ", 2d=" + Played2D + ", fail=" + Failed; }
        }
    }
}
