using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Missions;

namespace MultipleFix
{
    /// <summary>默认关闭的 Coop host 空间查询实验；不接管按 Agent 索引查找。</summary>
    internal sealed class BattleAgentQueryCacheFeature : ModFeature
    {
        public override string Id
        {
            get { return "battle_managed_query_cache"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            return Env.IsClient && cfg != null && cfg.BattleManagedQueryCache;
        }

        public override bool TryEnable()
        {
            return BattleAgentQueryCache.Install();
        }
    }

    /// <summary>
    /// 每个 Mission、每个 CurrentTime 重建一次活动 Agent 空间网格。
    /// 只替换附近列表、数量和最近敌我查询；FindAgentWithIndex 永远走原版。
    /// 非同帧的位置变化、敌我关系与 Agent 数量随下一时间片刷新；异常时逐次退回原版。
    /// </summary>
    internal static class BattleAgentQueryCache
    {
        private const string HarmonyId = "MultipleFix.BattleAgentQueryCache";
        private const int BucketCount = 16384;
        private const int BucketMask = BucketCount - 1;
        private const float InverseCellSize = 1f / 16f;

        private static readonly ConditionalWeakTable<Mission, MissionCache> Caches =
            new ConditionalWeakTable<Mission, MissionCache>();

        private static bool _installed;
        private static bool _runtimeFailureLogged;
        private static string _lastError;

        internal static string LastError
        {
            get { return _lastError; }
        }

        internal static bool Install()
        {
            if (_installed)
            {
                return true;
            }

            HarmonyHandle harmony = null;
            try
            {
                Type missionType = typeof(Mission);
                Type queryType = missionType.GetNestedType("GetNearbyAgentsAuxType", BindingFlags.NonPublic);
                if (queryType == null)
                {
                    throw new MissingMemberException(missionType.FullName, "GetNearbyAgentsAuxType");
                }

                MethodInfo nearby = CoopReflect.Method(missionType, "GetNearbyAgentsAux",
                    typeof(Vec2), typeof(float), typeof(MBTeam), queryType, typeof(MBList<Agent>));
                MethodInfo count = CoopReflect.Method(missionType, "GetNearbyAgentsCountAux",
                    typeof(Vec2), typeof(float), typeof(MBTeam), queryType);
                MethodInfo enemy = CoopReflect.Method(missionType, "GetClosestEnemyAgent",
                    typeof(MBTeam), typeof(Vec3), typeof(float));
                MethodInfo ally = CoopReflect.Method(missionType, "GetClosestAllyAgent",
                    typeof(MBTeam), typeof(Vec3), typeof(float));
                MethodInfo enemyCount = CoopReflect.Method(missionType, "GetNearbyEnemyAgentCount",
                    typeof(MBTeam), typeof(Vec2), typeof(float));
                if (nearby == null || count == null || enemy == null || ally == null || enemyCount == null)
                {
                    throw new MissingMethodException("一个或多个 Mission 空间查询入口不存在");
                }

                harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null)
                {
                    _lastError = "0Harmony 不可用";
                    return false;
                }

                bool ok = harmony.Patch(nearby, CoopReflect.Method(typeof(BattleAgentQueryCache), "NearbyPrefix"));
                ok = harmony.Patch(count, CoopReflect.Method(typeof(BattleAgentQueryCache), "CountPrefix")) && ok;
                ok = harmony.Patch(enemy, CoopReflect.Method(typeof(BattleAgentQueryCache), "ClosestEnemyPrefix")) && ok;
                ok = harmony.Patch(ally, CoopReflect.Method(typeof(BattleAgentQueryCache), "ClosestAllyPrefix")) && ok;
                ok = harmony.Patch(enemyCount, CoopReflect.Method(typeof(BattleAgentQueryCache), "NearbyEnemyCountPrefix")) && ok;
                if (!ok)
                {
                    harmony.UnpatchAll();
                    _lastError = "空间查询补丁未全部安装，已回滚本功能";
                    Log.Error("[battle-query-cache] " + _lastError);
                    return false;
                }

                _installed = true;
                _lastError = null;
                Log.Info("[battle-query-cache] host 空间网格已安装：附近列表/数量/最近敌我；按索引查找保持原版");
                return true;
            }
            catch (Exception e)
            {
                if (harmony != null)
                {
                    harmony.UnpatchAll();
                }
                _lastError = e.GetBaseException().Message;
                Log.Error("[battle-query-cache] 安装失败，保持原版查询: " + _lastError);
                return false;
            }
        }

        private static bool NearbyPrefix(Mission __instance, Vec2 center, float radius, MBTeam team,
            int type, MBList<Agent> resultList)
        {
            if (!CanReplace(__instance, radius, type) || resultList == null)
            {
                return true;
            }
            try
            {
                return !Caches.GetOrCreateValue(__instance).Nearby(
                    __instance, center, radius, team.Index, type, resultList);
            }
            catch (Exception e)
            {
                LogRuntimeFailure(e);
                return true;
            }
        }

        private static bool CountPrefix(Mission __instance, Vec2 center, float radius, MBTeam team,
            int type, ref int __result)
        {
            if (!CanReplace(__instance, radius, type))
            {
                return true;
            }
            try
            {
                int value;
                if (!Caches.GetOrCreateValue(__instance).Count(
                    __instance, center, radius, team.Index, type, out value))
                {
                    return true;
                }
                __result = value;
                return false;
            }
            catch (Exception e)
            {
                LogRuntimeFailure(e);
                return true;
            }
        }

        private static bool ClosestEnemyPrefix(Mission __instance, MBTeam team, Vec3 position,
            float radius, ref Agent __result)
        {
            return Closest(__instance, team, position, radius, 2, ref __result);
        }

        private static bool ClosestAllyPrefix(Mission __instance, MBTeam team, Vec3 position,
            float radius, ref Agent __result)
        {
            return Closest(__instance, team, position, radius, 1, ref __result);
        }

        private static bool Closest(Mission mission, MBTeam team, Vec3 position, float radius,
            int type, ref Agent result)
        {
            if (!CanReplace(mission, radius, type) || !Finite(position.x) || !Finite(position.y) || !Finite(position.z))
            {
                return true;
            }
            try
            {
                Agent value;
                if (!Caches.GetOrCreateValue(mission).Closest(
                    mission, team.Index, position, radius, type, out value))
                {
                    return true;
                }
                result = value;
                return false;
            }
            catch (Exception e)
            {
                LogRuntimeFailure(e);
                return true;
            }
        }

        private static bool NearbyEnemyCountPrefix(Mission __instance, MBTeam team, Vec2 position,
            float radius, ref int __result)
        {
            return CountPrefix(__instance, position, radius, team, 2, ref __result);
        }

        private static bool CanReplace(Mission mission, float radius, int type)
        {
            return mission != null && mission.Mode == MissionMode.Battle && !mission.IsNavalBattle
                && radius >= 0f && Finite(radius) && type >= 1 && type <= 3
                && BattleAuthority.IsLocalHostForTick(mission);
        }

        private static bool Finite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static void LogRuntimeFailure(Exception e)
        {
            Log.Once(ref _runtimeFailureLogged, "WARN",
                "[battle-query-cache] 运行期异常，本次及后续异常调用退回原版: " + e.GetBaseException().Message);
        }

        private sealed class MissionCache
        {
            private readonly object _sync = new object();
            private readonly int[] _bucketHeads = new int[BucketCount];
            private readonly int[] _bucketX = new int[BucketCount];
            private readonly int[] _bucketY = new int[BucketCount];
            private readonly int[] _bucketStamps = new int[BucketCount];

            private Agent[] _agents = new Agent[2048];
            private float[] _x = new float[2048];
            private float[] _y = new float[2048];
            private float[] _z = new float[2048];
            private int[] _teams = new int[2048];
            private int[] _next = new int[2048];

            private float _builtTime = float.NaN;
            private int _builtActiveCount = -1;
            private int _builtAllCount = -1;
            private int _count;
            private int _stamp;
            private bool _gridOverflow;

            private int _relationStamp;
            private int _relationCapacity = 16;
            private int[] _relationStamps = new int[256];
            private byte[] _relationValues = new byte[256];

            internal bool Nearby(Mission mission, Vec2 center, float radius, int team, int type,
                MBList<Agent> output)
            {
                lock (_sync)
                {
                    if (!EnsureFresh(mission) || !Finite(center.x) || !Finite(center.y))
                    {
                        return false;
                    }

                    int minX;
                    int maxX;
                    int minY;
                    int maxY;
                    if (!CellRange(center.x, center.y, radius, out minX, out maxX, out minY, out maxY))
                    {
                        return false;
                    }

                    float radiusSquared = radius * radius;
                    long cells = ((long)maxX - minX + 1L) * ((long)maxY - minY + 1L);
                    if (!_gridOverflow && cells <= _count)
                    {
                        for (int y = minY; y <= maxY; y++)
                        {
                            for (int x = minX; x <= maxX; x++)
                            {
                                for (int i = BucketHead(x, y); i >= 0; i = _next[i])
                                {
                                    float dx = center.x - _x[i];
                                    float dy = center.y - _y[i];
                                    if (dx * dx + dy * dy <= radiusSquared
                                        && Matches(mission, team, _teams[i], type))
                                    {
                                        output.Add(_agents[i]);
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        for (int i = 0; i < _count; i++)
                        {
                            float dx = center.x - _x[i];
                            float dy = center.y - _y[i];
                            if (dx * dx + dy * dy <= radiusSquared
                                && Matches(mission, team, _teams[i], type))
                            {
                                output.Add(_agents[i]);
                            }
                        }
                    }
                    return true;
                }
            }

            internal bool Count(Mission mission, Vec2 center, float radius, int team, int type,
                out int result)
            {
                result = 0;
                lock (_sync)
                {
                    if (!EnsureFresh(mission) || !Finite(center.x) || !Finite(center.y))
                    {
                        return false;
                    }

                    int minX;
                    int maxX;
                    int minY;
                    int maxY;
                    if (!CellRange(center.x, center.y, radius, out minX, out maxX, out minY, out maxY))
                    {
                        return false;
                    }

                    float radiusSquared = radius * radius;
                    long cells = ((long)maxX - minX + 1L) * ((long)maxY - minY + 1L);
                    if (!_gridOverflow && cells <= _count)
                    {
                        for (int y = minY; y <= maxY; y++)
                        {
                            for (int x = minX; x <= maxX; x++)
                            {
                                for (int i = BucketHead(x, y); i >= 0; i = _next[i])
                                {
                                    float dx = center.x - _x[i];
                                    float dy = center.y - _y[i];
                                    if (dx * dx + dy * dy <= radiusSquared
                                        && Matches(mission, team, _teams[i], type))
                                    {
                                        result++;
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        for (int i = 0; i < _count; i++)
                        {
                            float dx = center.x - _x[i];
                            float dy = center.y - _y[i];
                            if (dx * dx + dy * dy <= radiusSquared
                                && Matches(mission, team, _teams[i], type))
                            {
                                result++;
                            }
                        }
                    }
                    return true;
                }
            }

            internal bool Closest(Mission mission, int team, Vec3 position, float radius, int type,
                out Agent result)
            {
                result = null;
                lock (_sync)
                {
                    if (!EnsureFresh(mission))
                    {
                        return false;
                    }

                    int minX;
                    int maxX;
                    int minY;
                    int maxY;
                    if (!CellRange(position.x, position.y, radius, out minX, out maxX, out minY, out maxY))
                    {
                        return false;
                    }

                    float best = radius * radius;
                    long cells = ((long)maxX - minX + 1L) * ((long)maxY - minY + 1L);
                    if (!_gridOverflow && cells <= _count)
                    {
                        for (int y = minY; y <= maxY; y++)
                        {
                            for (int x = minX; x <= maxX; x++)
                            {
                                for (int i = BucketHead(x, y); i >= 0; i = _next[i])
                                {
                                    Consider(mission, team, position, type, i, ref best, ref result);
                                }
                            }
                        }
                    }
                    else
                    {
                        for (int i = 0; i < _count; i++)
                        {
                            Consider(mission, team, position, type, i, ref best, ref result);
                        }
                    }
                    return true;
                }
            }

            private void Consider(Mission mission, int queryTeam, Vec3 position, int type, int i,
                ref float best, ref Agent result)
            {
                float dx = position.x - _x[i];
                float dy = position.y - _y[i];
                float dz = position.z - _z[i];
                float distance = dx * dx + dy * dy + dz * dz;
                if (distance <= best && Matches(mission, queryTeam, _teams[i], type))
                {
                    best = distance;
                    result = _agents[i];
                }
            }

            private bool EnsureFresh(Mission mission)
            {
                AgentReadOnlyList active = mission.Agents;
                AgentReadOnlyList all = mission.AllAgents;
                if (active == null || all == null)
                {
                    return false;
                }

                float time = mission.CurrentTime;
                int activeCount = active.Count;
                int allCount = all.Count;
                if (time == _builtTime && activeCount == _builtActiveCount && allCount == _builtAllCount)
                {
                    return true;
                }

                // 只有完整构建成功才提交时间片标记；中途异常不能让下一条查询吃到半份缓存。
                _builtTime = float.NaN;
                _builtActiveCount = -1;
                _builtAllCount = -1;
                EnsureCapacity(activeCount);
                NextStamp(ref _stamp, _bucketStamps);
                NextStamp(ref _relationStamp, _relationStamps);
                _gridOverflow = false;

                int used = 0;
                for (int i = 0; i < activeCount; i++)
                {
                    Agent agent = active[i];
                    if (agent == null || !agent.IsActive())
                    {
                        continue;
                    }

                    Vec3 position = agent.Position;
                    if (!Finite(position.x) || !Finite(position.y) || !Finite(position.z))
                    {
                        continue;
                    }

                    _agents[used] = agent;
                    _x[used] = position.x;
                    _y[used] = position.y;
                    _z[used] = position.z;
                    _teams[used] = TeamIndex(agent);
                    if (!Insert(Cell(position.x), Cell(position.y), used))
                    {
                        _gridOverflow = true;
                    }
                    used++;
                }

                for (int i = used; i < _count; i++)
                {
                    _agents[i] = null;
                }
                _count = used;
                _builtTime = time;
                _builtActiveCount = activeCount;
                _builtAllCount = allCount;
                return true;
            }

            private void EnsureCapacity(int wanted)
            {
                if (wanted <= _agents.Length)
                {
                    return;
                }
                int size = _agents.Length;
                while (size < wanted)
                {
                    size *= 2;
                }
                Array.Resize(ref _agents, size);
                Array.Resize(ref _x, size);
                Array.Resize(ref _y, size);
                Array.Resize(ref _z, size);
                Array.Resize(ref _teams, size);
                Array.Resize(ref _next, size);
            }

            private static int TeamIndex(Agent agent)
            {
                Team team = agent.Team;
                if (team == null)
                {
                    return -1;
                }
                MBTeam mbTeam = team.MBTeam;
                return mbTeam.IsValid ? mbTeam.Index : -1;
            }

            private bool Matches(Mission mission, int queryTeam, int agentTeam, int type)
            {
                if (type == 3)
                {
                    return true;
                }
                if (queryTeam < 0 || agentTeam < 0)
                {
                    return false;
                }
                bool enemy = IsEnemy(mission, queryTeam, agentTeam);
                return type == 2 ? enemy : !enemy;
            }

            private bool IsEnemy(Mission mission, int a, int b)
            {
                if (a == b)
                {
                    return false;
                }
                if (a >= _relationCapacity || b >= _relationCapacity)
                {
                    int size = _relationCapacity;
                    while (a >= size || b >= size)
                    {
                        size *= 2;
                    }
                    _relationCapacity = size;
                    _relationStamps = new int[size * size];
                    _relationValues = new byte[size * size];
                }

                int index = a * _relationCapacity + b;
                if (_relationStamps[index] == _relationStamp)
                {
                    return _relationValues[index] != 0;
                }

                bool value = false;
                var teams = mission.Teams;
                if (teams != null && a < teams.Count && b < teams.Count)
                {
                    Team first = teams[a];
                    Team second = teams[b];
                    if (first != null && second != null)
                    {
                        value = first.IsEnemyOf(second);
                    }
                }
                _relationStamps[index] = _relationStamp;
                _relationValues[index] = value ? (byte)1 : (byte)0;
                return value;
            }

            private static int Cell(float value)
            {
                return (int)Math.Floor(value * InverseCellSize);
            }

            private static bool CellRange(float x, float y, float radius,
                out int minX, out int maxX, out int minY, out int maxY)
            {
                double x0 = Math.Floor(((double)x - radius) * InverseCellSize);
                double x1 = Math.Floor(((double)x + radius) * InverseCellSize);
                double y0 = Math.Floor(((double)y - radius) * InverseCellSize);
                double y1 = Math.Floor(((double)y + radius) * InverseCellSize);
                minX = maxX = minY = maxY = 0;
                if (x0 < int.MinValue || x1 > int.MaxValue || y0 < int.MinValue || y1 > int.MaxValue)
                {
                    return false;
                }
                minX = (int)x0;
                maxX = (int)x1;
                minY = (int)y0;
                maxY = (int)y1;
                return true;
            }

            private bool Insert(int x, int y, int agent)
            {
                int bucket = Hash(x, y);
                for (int i = 0; i < BucketCount; i++)
                {
                    if (_bucketStamps[bucket] != _stamp)
                    {
                        _bucketStamps[bucket] = _stamp;
                        _bucketX[bucket] = x;
                        _bucketY[bucket] = y;
                        _bucketHeads[bucket] = agent;
                        _next[agent] = -1;
                        return true;
                    }
                    if (_bucketX[bucket] == x && _bucketY[bucket] == y)
                    {
                        _next[agent] = _bucketHeads[bucket];
                        _bucketHeads[bucket] = agent;
                        return true;
                    }
                    bucket = (bucket + 1) & BucketMask;
                }
                _next[agent] = -1;
                return false;
            }

            private int BucketHead(int x, int y)
            {
                int bucket = Hash(x, y);
                for (int i = 0; i < BucketCount; i++)
                {
                    if (_bucketStamps[bucket] != _stamp)
                    {
                        return -1;
                    }
                    if (_bucketX[bucket] == x && _bucketY[bucket] == y)
                    {
                        return _bucketHeads[bucket];
                    }
                    bucket = (bucket + 1) & BucketMask;
                }
                return -1;
            }

            private static int Hash(int x, int y)
            {
                return ((x * 73856093) ^ (y * 19349663)) & BucketMask;
            }

            private static void NextStamp(ref int stamp, int[] stamps)
            {
                if (stamp == int.MaxValue)
                {
                    Array.Clear(stamps, 0, stamps.Length);
                    stamp = 0;
                }
                stamp++;
            }
        }
    }
}
