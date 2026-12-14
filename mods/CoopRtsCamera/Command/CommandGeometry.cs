using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Screens;

namespace CoopRtsCamera
{
    /// <summary>屏幕点换算成世界点，以及相对位置锁定所需的几何量。</summary>
    internal static class CommandGeometry
    {
        /// <summary>贴地拾取的射线掩码，与原版 OrderTroopPlacer 一致。</summary>
        private const int PickMask = 67188481;

        internal static bool TryPickGround(Mission mission, MissionScreen screen, out WorldPosition position)
        {
            position = default(WorldPosition);
            if (mission == null || screen == null) return false;

            Vec3 rayBegin;
            Vec3 rayEnd;
            screen.ScreenPointToWorldRay(CommandBindings.MouseScreenPoint(), out rayBegin, out rayEnd);

            Vec3 direction = rayEnd - rayBegin;
            float length = direction.Length;
            if (length < 0.001f) return false;
            direction = direction * (1f / length);

            float distance;
            Vec3 closestPoint;
            if (!mission.Scene.RayCastForClosestEntityOrTerrain(rayBegin, rayEnd, out distance, out closestPoint, 0.3f, (BodyFlags)PickMask))
            {
                return false;
            }

            position = new WorldPosition(mission.Scene, UIntPtr.Zero, rayBegin + direction * distance, false);
            return true;
        }

        internal static Formation TryPickFormation(Mission mission, MissionScreen screen)
        {
            if (mission == null || screen == null) return null;

            Vec3 rayBegin;
            Vec3 rayEnd;
            screen.ScreenPointToWorldRay(CommandBindings.MouseScreenPoint(), out rayBegin, out rayEnd);

            Vec3 direction = rayEnd - rayBegin;
            float length = direction.Length;
            if (length < 0.001f) return null;
            direction = direction * (1f / length);

            // 先把射线截到地面命中点，地形后面的编队就不会被选中
            float groundDistance;
            Vec3 groundPoint;
            if (!mission.Scene.RayCastForClosestEntityOrTerrain(rayBegin, rayEnd, out groundDistance, out groundPoint, 0.3f, (BodyFlags)PickMask))
            {
                return null;
            }

            Agent main = mission.MainAgent;
            int exclude = main != null ? main.Index : -1;
            float distance;
            Agent hit = mission.RayCastForClosestAgent(rayBegin, rayBegin + direction * (groundDistance + 0.5f), exclude, 0.5f, out distance);
            if (hit == null) return null;

            Agent agent = hit.IsMount && hit.RiderAgent != null ? hit.RiderAgent : hit;
            return agent.Formation;
        }

        /// <summary>编队的命令点：没有有效订单时用当前位置顶上。</summary>
        internal static Vec2 OrderPoint(Formation formation)
        {
            return formation.OrderPositionIsValid ? formation.OrderPosition : formation.CurrentPosition;
        }

        /// <summary>按可指挥人数加权的命令点中心，用来算相对位置锁定的平移量。</summary>
        internal static Vec2 WeightedCenter(List<Formation> formations)
        {
            float weightSum = 0f;
            float x = 0f;
            float y = 0f;
            for (int i = 0; i < formations.Count; i++)
            {
                Formation formation = formations[i];
                int count = formation.CountOfUnitsWithoutDetachedOnes;
                float weight = count > 0 ? count : 1f;
                Vec2 point = OrderPoint(formation);
                x += point.X * weight;
                y += point.Y * weight;
                weightSum += weight;
            }

            if (weightSum <= 0f) return new Vec2(0f, 0f);
            return new Vec2(x / weightSum, y / weightSum);
        }

        internal static Vec2 Shift(Vec2 point, Vec2 offset)
        {
            return new Vec2(point.X + offset.X, point.Y + offset.Y);
        }

        internal static Vec2 Delta(Vec2 target, Vec2 origin)
        {
            return new Vec2(target.X - origin.X, target.Y - origin.Y);
        }

        internal static float Length(Vec2 value)
        {
            return (float)Math.Sqrt(value.X * value.X + value.Y * value.Y);
        }

        internal static float Distance(Vec2 a, Vec2 b)
        {
            return Length(Delta(a, b));
        }

        internal static WorldPosition GroundPoint(Mission mission, Vec2 point, float fallbackZ)
        {
            float z = fallbackZ;
            if (mission != null && mission.Scene != null)
            {
                float height = mission.Scene.GetGroundHeightAtPosition(
                    new Vec3(point.X, point.Y, fallbackZ + 100f),
                    BodyFlags.CommonCollisionExcludeFlags);
                if (height < 9999f)
                {
                    z = height;
                }
            }

            return new WorldPosition(mission.Scene, UIntPtr.Zero, new Vec3(point.X, point.Y, z), false);
        }

        /// <summary>到达判定带编队宽度补偿：宽阵型不用等中心点贴到目标。</summary>
        internal static bool Arrived(Formation formation, WorldPosition target, float radius)
        {
            float limit = radius + formation.Width * 0.25f;
            return Distance(formation.CurrentPosition, target.AsVec2) <= limit;
        }
    }
}
