using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion
{
    /// <summary>
    /// 冲锋呐喊：下令冲锋后，士兵在若干秒内陆续喊杀。
    ///
    /// 对齐 N 网 v3.7.0 的做法：不用 MakeVoice(Charge)，而是走原版的"想喊"通道
    /// `Agent.SetWantsToYell()`（引擎自己挑战吼），只是把时间摊开，免得几百人同一瞬间吼。
    /// v3.7.0 另有一个 `MakeVoice` 补丁把骑马单位的 HorseRally 换成 Yell；我们**不打补丁**
    /// （那会和 Coop 的 AgentVoicePatch 抢同一个方法），改成对骑马单位直接 MakeVoice(Yell)。
    ///
    /// 实测反馈（2026-11-27）：原来一冲锋只挑 12 个人、0.3~2 秒内喊完，而且是从整个编队里
    /// **随机**挑——经常挑到离玩家很远的人，听感就是"几乎没声"。现在改成：
    ///   · 一次最多 20 人、且不超过编队的 25%（`shout_max_agents` / `shout_max_fraction`）；
    ///   · 第一声等 0.9 秒（`shout_start_delay`，让玩家口令先出来），整拨摊到 `shout_delay_max`（默认 4 秒）；
    ///   · **先挑离玩家 60 米内的**（`shout_prefer_radius`），不够再从剩下的随机补；
    ///   · 友军/敌方 AI 编队冲锋时也喊（跟着号角走，受 `shout_cooldown` 默认 4 秒冷却约束），不再只有玩家自己下令才喊。
    ///
    /// 联机语义：两种调用都是本地音画，不写同步状态，不产生网络流量。
    /// </summary>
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
            // 服务器不该有任何本机音画（Env.IsServer 在这里是兜底，主守卫在 ImmersionMissionBehavior.Attach）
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

            // 全局冷却：连续点冲锋时，不要前一拨还在喊就又来一拨（会盖掉玩家自己的口令）
            if (_lastQueueAt >= 0f && now - _lastQueueAt < cfg.ShoutCooldown)
            {
                return 0;
            }

            // 近的排前面：先让玩家身边那批人喊，声音才听得到
            if (hasPlayer)
            {
                candidates.Sort((a, b) => a.DistanceSquared.CompareTo(b.DistanceSquared));
            }
            else
            {
                Shuffle(candidates);
            }

            // 人数 = min(上限, 编队人数的比例)：67 人编队原来挑 48 人（72%）喊，
            // 等于全军一起吼，玩家自己的口令被淹没。现在 67 人 -> 17 人，175 人 -> 20 人。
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

            // 半径内的不够，就从剩下的里随机补（保持一定的空间分布，不要全挤在一处）
            if (picked.Count < max && index < candidates.Count)
            {
                List<Candidate> rest = candidates.GetRange(index, candidates.Count - index);
                Shuffle(rest);
                for (int i = 0; i < rest.Count && picked.Count < max; i++)
                {
                    picked.Add(rest[i].Agent);
                }
            }

            // 第一声至少等 shout_start_delay：玩家的口令语音是下令瞬间播的，先让它出来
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
                        // 原 mod 靠 MakeVoice 补丁把 HorseRally 换成 Yell；我们直接换语音，不打补丁
                        agent.MakeVoice(
                            SkinVoiceManager.VoiceType.Yell,
                            SkinVoiceManager.CombatVoiceNetworkPredictionType.NoPrediction);
                    }
                    else
                    {
                        // 原版战吼通道：引擎自己挑喊声与音色（含骑马的 HorseRally）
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
