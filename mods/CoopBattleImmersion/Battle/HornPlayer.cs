using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion
{
    /// <summary>只使用原版音效 event，无自定义 module_sound，不需要 module_sounds.xml。</summary>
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
                SoundEvent soundEvent = null;
                bool retained = false;
                try
                {
                    soundEvent = SoundEvent.CreateEventFromString(eventPath, scene);
                    if (soundEvent != null && soundEvent.IsValid && soundEvent.PlayInPosition(position))
                    {
                        _playing.Add(new PlayingEvent { ReleaseAt = now + ReleaseDelaySeconds, Event = soundEvent });
                        retained = true;
                        Played3D++;
                        return true;
                    }
                }
                catch (Exception e)
                {
                    Log.Debug("3D 号角失败 " + eventPath + ": " + e.Message);
                }
                finally
                {
                    if (!retained && soundEvent != null)
                    {
                        try { soundEvent.Release(); }
                        catch { /* ignore */ }
                    }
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
                    // ignore：场景已拆时释放会抛。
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
                    // ignore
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
