using System;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.ObjectSystem;

namespace CoopBattleImmersion
{
    internal static class BannerRenderProbe
    {
        private const float AttemptWindowSeconds = 90f;
        private const float FollowSeconds = 180f;
        private const float AheadDistance = 4f;
        private const float SideDistance = 1.5f;
        private const float HeightOffset = 2f;

        private static GameEntity _clothEntity;
        private static GameEntity _controlEntity;
        private static Agent _bannerAgent;
        private static bool _done;
        private static float _elapsed;
        private static float _followRemaining = FollowSeconds;

        internal static void Reset()
        {
            _clothEntity = null;
            _controlEntity = null;
            _bannerAgent = null;
            _done = false;
            _elapsed = 0f;
            _followRemaining = FollowSeconds;
        }

        internal static void Tick(Mission mission, float dt)
        {
            if (mission == null || Env.IsServer)
            {
                return;
            }

            if (!_done)
            {
                _elapsed += dt;
                if (_elapsed > AttemptWindowSeconds)
                {
                    _done = true;
                    Log.Warn("[probe] 等待旗帜装备超过 " + AttemptWindowSeconds + " 秒，放弃探针");
                    return;
                }

                if (!Run(mission))
                {
                    return;
                }

                _done = true;
            }

            if (_followRemaining <= 0f)
            {
                return;
            }

            _followRemaining -= dt;
            Follow(mission);
        }

        private static bool Run(Mission mission)
        {
            try
            {
                Scene scene = mission.Scene;
                if (scene == null)
                {
                    return false;
                }

                ItemObject bannerItem;
                Agent bannerAgent;
                if (!TryFindBanner(mission, out bannerAgent, out bannerItem))
                {
                    return false;
                }

                _bannerAgent = bannerAgent;

                MetaMesh clothMesh = bannerItem.GetMultiMesh(false, false, false);
                if (clothMesh == null || clothMesh.MeshCount <= 0)
                {
                    Log.Error("[probe] 旗网格获取失败：item=" + bannerItem.StringId);
                    return true;
                }

                _clothEntity = GameEntity.CreateEmpty(scene, true, false, false);
                _clothEntity.AddMultiMesh(clothMesh, true);
                KickCloth(_clothEntity);

                ItemObject controlItem = ResolveControlItem(mission);
                MetaMesh controlMesh = controlItem == null ? null : controlItem.GetMultiMesh(false, false, false);
                if (controlMesh != null && controlMesh.MeshCount > 0)
                {
                    _controlEntity = GameEntity.CreateEmpty(scene, true, false, false);
                    _controlEntity.AddMultiMesh(controlMesh, true);
                }

                Follow(mission);

                Agent anchor = mission.MainAgent;
                if (anchor == null || !anchor.IsActive())
                {
                    anchor = bannerAgent;
                }

                Log.Info("[probe] 锚点 agent=" + anchor.Index
                    + ", mainAgent=" + (mission.MainAgent == null ? "<null>" : mission.MainAgent.Index.ToString())
                    + ", bannerAgent=" + bannerAgent.Index
                    + ", anchorPos=" + anchor.Position
                    + ", 探针位于锚点正前方 " + AheadDistance + " 米、离地 " + HeightOffset + " 米");

                Log.Info("[probe] A 独立布料实体：item=" + bannerItem.StringId
                    + ", meshes=" + clothMesh.MeshCount
                    + ", hasCloth=" + clothMesh.HasClothData()
                    + ", entityMeshes=" + _clothEntity.MultiMeshComponentCount
                    + ", entityCloths=" + _clothEntity.ClothSimulatorComponentCount
                    + ", visible=" + _clothEntity.IsVisibleIncludeParents()
                    + ", mask=" + _clothEntity.GetVisibilityLevelMaskIncludingParents()
                    + ", position=" + _clothEntity.GlobalPosition);

                if (_controlEntity != null)
                {
                    Log.Info("[probe] B 独立非布料对照：item=" + controlItem.StringId
                        + ", meshes=" + controlMesh.MeshCount
                        + ", hasCloth=" + controlMesh.HasClothData()
                        + ", entityMeshes=" + _controlEntity.MultiMeshComponentCount
                        + ", entityCloths=" + _controlEntity.ClothSimulatorComponentCount
                        + ", visible=" + _controlEntity.IsVisibleIncludeParents()
                        + ", mask=" + _controlEntity.GetVisibilityLevelMaskIncludingParents()
                        + ", position=" + _controlEntity.GlobalPosition);
                }
                else
                {
                    Log.Warn("[probe] B 对照网格不可用，只有 A 探针");
                }

                AttachToSkeleton(bannerAgent, bannerItem);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[probe] 探针创建失败", e);
                return true;
            }
        }

        private static void AttachToSkeleton(Agent agent, ItemObject item)
        {
            try
            {
                if (agent == null || !agent.IsActive() || agent.AgentVisuals == null)
                {
                    Log.Warn("[probe] C 骨骼直挂跳过：Agent 视觉数据不可用");
                    return;
                }

                GameEntity visuals = agent.AgentVisuals.GetEntity();
                if (visuals == null)
                {
                    Log.Warn("[probe] C 骨骼直挂跳过：Agent 视觉实体为空");
                    return;
                }

                MetaMesh mesh = item.GetMultiMesh(false, false, false);
                if (mesh == null || mesh.MeshCount <= 0)
                {
                    Log.Warn("[probe] C 骨骼直挂跳过：网格不可用");
                    return;
                }

                sbyte bone = agent.Monster.OffHandItemBoneIndex;
                visuals.AddMultiMeshToSkeletonBone(mesh, bone);
                agent.AgentVisuals.LazyUpdateAgentRendererData();
                Log.Info("[probe] C 骨骼直挂完成：agent=" + agent.Index
                    + ", bone=" + bone
                    + ", meshes=" + mesh.MeshCount
                    + ", hasCloth=" + mesh.HasClothData());
            }
            catch (Exception e)
            {
                Log.Error("[probe] C 骨骼直挂失败", e);
            }
        }

        private static void Follow(Mission mission)
        {
            Agent anchor = mission.MainAgent;
            if (anchor == null || !anchor.IsActive())
            {
                anchor = _bannerAgent;
            }

            if (anchor == null)
            {
                return;
            }

            Vec3 origin = anchor.Position;
            Vec3 look = anchor.LookDirection;
            float length = look.Length;
            float fx = length > 0.001f ? look.x / length : 0f;
            float fy = length > 0.001f ? look.y / length : 1f;
            float rx = fy;
            float ry = -fx;

            if (_clothEntity != null)
            {
                Place(_clothEntity, origin, fx, fy, rx, ry, -SideDistance);
                _clothEntity.SetClothMaxDistanceMultiplier(1f);
            }

            if (_controlEntity != null)
            {
                Place(_controlEntity, origin, fx, fy, rx, ry, SideDistance);
            }
        }

        /// <summary>披风路径（Agent.CheckEquipmentForCapeClothSimulationStateChange）会把布料距离倍数设成 0，
        /// 倍数为 0 时既不模拟也不绘制，所以这里拉回 1 并要求重置。</summary>
        private static void KickCloth(GameEntity entity)
        {
            if (entity == null)
            {
                return;
            }

            entity.SetClothMaxDistanceMultiplier(1f);
            for (int i = 0; i < entity.ClothSimulatorComponentCount; i++)
            {
                ClothSimulatorComponent cloth = entity.GetClothSimulator(i);
                if (cloth != null)
                {
                    cloth.SetMaxDistanceMultiplier(1f);
                    cloth.SetResetRequired();
                }
            }
        }

        private static void Place(GameEntity entity, Vec3 origin, float fx, float fy, float rx, float ry, float side)
        {
            MatrixFrame frame = MatrixFrame.Identity;
            frame.origin = new Vec3(
                origin.x + fx * AheadDistance + rx * side,
                origin.y + fy * AheadDistance + ry * side,
                origin.z + HeightOffset);
            entity.SetGlobalFrame(in frame, true);
        }

        private static bool TryFindBanner(Mission mission, out Agent bannerAgent, out ItemObject bannerItem)
        {
            bannerAgent = null;
            bannerItem = null;

            var agents = mission.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                Agent agent = agents[i];
                if (agent == null || !agent.IsActive() || agent.Equipment == null)
                {
                    continue;
                }

                ItemObject item = agent.Equipment[EquipmentIndex.ExtraWeaponSlot].Item;
                if (item == null || item.StringId == null)
                {
                    continue;
                }

                if (item.StringId.StartsWith("RYB_malfoy_banner_", StringComparison.Ordinal))
                {
                    bannerAgent = agent;
                    bannerItem = item;
                    return true;
                }

                if (bannerAgent == null && item.StringId.StartsWith("RYB_small_", StringComparison.Ordinal))
                {
                    bannerAgent = agent;
                    bannerItem = item;
                }
            }

            return bannerAgent != null;
        }

        private static ItemObject ResolveControlItem(Mission mission)
        {
            if (MBObjectManager.Instance != null)
            {
                ItemObject known = MBObjectManager.Instance.GetObject<ItemObject>("vlandia_sword_1_t2");
                if (known != null)
                {
                    return known;
                }
            }

            var agents = mission.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                Agent agent = agents[i];
                if (agent == null || agent.Equipment == null)
                {
                    continue;
                }

                for (EquipmentIndex slot = EquipmentIndex.WeaponItemBeginSlot;
                    slot < EquipmentIndex.ExtraWeaponSlot; slot++)
                {
                    ItemObject item = agent.Equipment[slot].Item;
                    if (item != null && !string.IsNullOrEmpty(item.MultiMeshName))
                    {
                        return item;
                    }
                }
            }

            return null;
        }
    }
}
