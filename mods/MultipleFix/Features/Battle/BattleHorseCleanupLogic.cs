using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace MultipleFix
{
    /// <summary>
    /// Coop 适配的无人马清理：只在当前 host 上淡出闲置坐骑，非 host 与专用服务器不改 Agent。
    /// 每秒分批扫描，限制交互检查与淡出数量，避免清理功能自己制造每帧性能峰值。
    /// </summary>
    internal sealed class BattleHorseCleanupLogic : MissionLogic
    {
        private const int MaximumFadesPerScan = 32;
        private const int MaximumInteractionChecksPerScan = 128;
        private const float InteractionProtectionRadius = 4f;

        private readonly float _delaySeconds;
        private readonly List<KeyValuePair<Agent, MissionTime>> _candidates =
            new List<KeyValuePair<Agent, MissionTime>>();
        private readonly MBList<Agent> _nearbyAgents = new MBList<Agent>();

        private double _nextScanTime;
        private int _candidateOffset;
        private int _totalFaded;

        internal BattleHorseCleanupLogic(float delaySeconds)
        {
            _delaySeconds = delaySeconds;
        }

        public override void OnMissionTick(float dt)
        {
            Mission mission = Mission;
            if (mission == null || mission.Mode != MissionMode.Battle || mission.MissionEnded
                || mission.MissionIsEnding || mission.PauseAITick || !BattleAuthority.IsLocalHost(mission))
            {
                return;
            }

            MissionTime now = MissionTime.Now;
            double seconds = now.ToSeconds;
            if (seconds < _nextScanTime)
            {
                return;
            }
            _nextScanTime = seconds + 1.0;

            _candidates.Clear();
            foreach (KeyValuePair<Agent, MissionTime> pair in mission.MountsWithoutRiders)
            {
                if (pair.Value.ElapsedSeconds >= _delaySeconds && CanFade(mission, pair.Key))
                {
                    _candidates.Add(pair);
                }
            }
            if (_candidates.Count == 0)
            {
                _candidateOffset = 0;
                return;
            }

            int inspected = 0;
            int faded = 0;
            int start = _candidateOffset % _candidates.Count;
            while (inspected < _candidates.Count && inspected < MaximumInteractionChecksPerScan
                && faded < MaximumFadesPerScan)
            {
                KeyValuePair<Agent, MissionTime> pair = _candidates[(start + inspected++) % _candidates.Count];
                Agent mount = pair.Key;
                if (!StillDue(mission, mount, pair.Value) || HasMountInteraction(mission, mount))
                {
                    continue;
                }

                UnreserveMountIfNeeded(mission, mount);
                mount.FadeOut(false, false);
                faded++;
                _totalFaded++;
                if (_totalFaded == 1 || _totalFaded % 50 == 0)
                {
                    Log.Info("[battle-horses] 本机作为 host 已累计淡出闲置马匹 " + _totalFaded + " 匹");
                }
            }

            _candidateOffset = (start + inspected) % _candidates.Count;
            _candidates.Clear();
            _nearbyAgents.Clear();
        }

        private bool StillDue(Mission mission, Agent mount, MissionTime since)
        {
            foreach (KeyValuePair<Agent, MissionTime> pair in mission.MountsWithoutRiders)
            {
                if (pair.Key == mount)
                {
                    return pair.Value == since && pair.Value.ElapsedSeconds >= _delaySeconds
                        && CanFade(mission, mount);
                }
            }
            return false;
        }

        private static bool CanFade(Mission mission, Agent mount)
        {
            return mount != null && mount.Mission == mission && BasicCandidate(
                mount.IsActive(), mount.IsMount, mount.Health, mount.RiderAgent != null, mount.IsFadingOut());
        }

        // 纯规则单独保留给离线自检；真实 Mission / Agent 不在 selftest 中构造。
        internal static bool BasicCandidate(bool active, bool isMount, float health, bool hasRider, bool fading)
        {
            return active && isMount && health > 0f && !hasRider && !fading;
        }

        private static void UnreserveMountIfNeeded(Mission mission, Agent mount)
        {
            CommonAIComponent commonAI = mount.CommonAIComponent;
            if (commonAI == null || commonAI.ReservedRiderAgentIndex < 0)
            {
                return;
            }

            Agent rider = mission.FindAgentWithIndex(commonAI.ReservedRiderAgentIndex);
            if (rider != null && rider.HumanAIComponent != null)
            {
                rider.SetSelectedMountIndex(-1);
            }
        }

        private bool HasMountInteraction(Mission mission, Agent mount)
        {
            Agent main = mission.MainAgent;
            if (main != null && main.IsActive()
                && (main.MountAgent == mount || main.Position.DistanceSquared(mount.Position) <= 16f))
            {
                return true;
            }

            _nearbyAgents.Clear();
            mission.GetNearbyAgents(mount.Position.AsVec2, InteractionProtectionRadius, _nearbyAgents);
            foreach (Agent nearby in _nearbyAgents)
            {
                if (!nearby.IsActive() || !nearby.IsHuman)
                {
                    continue;
                }

                int action = (int)nearby.GetCurrentActionType(0);
                // 37/38 是该游戏版本的上马/下马动作；bit 1 是坐骑交互键。
                if (nearby.IsPlayerControlled || nearby.MountAgent == mount
                    || ((int)nearby.EventControlFlags & 2) != 0 || action == 37 || action == 38)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
