using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion
{
    /// <summary>骑马单位必须 MakeVoice(Yell)；不得补丁 MakeVoice，以免与 Coop AgentVoicePatch 冲突。</summary>
    internal sealed class ShoutPlayer
    {
        private struct PendingShout
        {
            public float Due;
            public Agent Agent;
        }

        private struct Candidate
        {
            public Agent Agent;
            public float DistanceSquared;
        }

        private readonly List<PendingShout> _pending = new List<PendingShout>();
        private readonly Random _random = new Random();

        private float _lastQueueAt = -1f;

        public int Queued;
        public int Played;

        public int QueueCharge(IEnumerable<Formation> formations, Config cfg, float now)
        {
            if (CoopBridge.Env.IsServer)
            {
                return 0;
            }

            if (cfg == null || formations == null || cfg.ShoutMaxAgents <= 0)
            {
                return 0;
            }

            Vec3 playerPosition = Vec3.Zero;
            bool hasPlayer = false;
            try
            {
                Mission mission = Mission.Current;
                Agent mainAgent = mission == null ? null : mission.MainAgent;
                if (mainAgent != null)
                {
                    playerPosition = mainAgent.Position;
                    hasPlayer = true;
                }
            }
            catch
            {
                hasPlayer = false;
            }

            List<Candidate> candidates = new List<Candidate>();
            foreach (Formation formation in formations)
            {
                if (formation == null)
                {
                    continue;
                }

                IEnumerable<Agent> units = formation.GetUnitsWithoutDetachedOnes();
                if (units == null)
                {
                    continue;
                }

                foreach (Agent agent in units)
                {
                    if (!IsEligible(agent))
                    {
                        continue;
                    }

                    candidates.Add(new Candidate
                    {
                        Agent = agent,
                        DistanceSquared = hasPlayer ? DistanceSquared(agent.Position, playerPosition) : 0f
                    });
                }
            }

            if (candidates.Count == 0)
            {
                return 0;
            }

            if (_lastQueueAt >= 0f && now - _lastQueueAt < cfg.ShoutCooldown)
            {
                return 0;
            }

            if (hasPlayer)
            {
                candidates.Sort((a, b) => a.DistanceSquared.CompareTo(b.DistanceSquared));
            }
            else
            {
                Shuffle(candidates);
            }

            int fractionCap = (int)Math.Ceiling(candidates.Count * cfg.ShoutMaxFraction);
            int max = Math.Min(cfg.ShoutMaxAgents, Math.Max(1, fractionCap));
            float preferRadiusSquared = cfg.ShoutPreferRadius * cfg.ShoutPreferRadius;

            List<Agent> picked = new List<Agent>();
            int index = 0;
            if (hasPlayer && preferRadiusSquared > 0f)
            {
                for (; index < candidates.Count && picked.Count < max; index++)
                {
                    if (candidates[index].DistanceSquared > preferRadiusSquared)
                    {
                        break;
                    }
                    picked.Add(candidates[index].Agent);
                }
            }

            if (picked.Count < max && index < candidates.Count)
            {
                List<Candidate> rest = candidates.GetRange(index, candidates.Count - index);
                Shuffle(rest);
                for (int i = 0; i < rest.Count && picked.Count < max; i++)
                {
                    picked.Add(rest[i].Agent);
                }
            }

            float min = Math.Max(cfg.ShoutDelayMin, cfg.ShoutStartDelay);
            float span = cfg.ShoutDelayMax - min;
            if (span < 0f)
            {
                span = 0f;
            }

            for (int i = 0; i < picked.Count; i++)
            {
                float delay = min + (float)_random.NextDouble() * span;
                _pending.Add(new PendingShout { Due = now + delay, Agent = picked[i] });
            }

            _lastQueueAt = now;
            Queued += picked.Count;
            return picked.Count;
        }

        public void Tick(float now, Config cfg)
        {
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (_pending[i].Due > now)
                {
                    continue;
                }

                Agent agent = _pending[i].Agent;
                _pending.RemoveAt(i);

                if (!IsEligible(agent))
                {
                    continue;
                }

                try
                {
                    if (cfg != null && cfg.MountedShoutYell && agent.HasMount)
                    {
                        agent.MakeVoice(
                            SkinVoiceManager.VoiceType.Yell,
                            SkinVoiceManager.CombatVoiceNetworkPredictionType.NoPrediction);
                    }
                    else
                    {
                        agent.SetWantsToYell();
                    }
                    Played++;
                }
                catch (Exception e)
                {
                    Log.Debug("呐喊失败: " + e.Message);
                }
            }
        }

        public void Clear()
        {
            _pending.Clear();
        }

        private void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _random.Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        private static float DistanceSquared(Vec3 a, Vec3 b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            float dz = a.Z - b.Z;
            return dx * dx + dy * dy + dz * dz;
        }

        private static bool IsEligible(Agent agent)
        {
            if (agent == null)
            {
                return false;
            }

            try
            {
                return agent.IsActive()
                    && !agent.IsPlayerControlled
                    && !agent.IsMainAgent
                    && agent.Character != null;
            }
            catch
            {
                return false;
            }
        }
    }
}
