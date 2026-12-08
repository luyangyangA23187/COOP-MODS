using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.AgentOrigins;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.DotNet;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.ObjectSystem;

namespace CoopBattleImmersion
{
    /// <summary>
    /// 大旗：host 按编队克隆普通士兵，SpawnAgent 返回后立即清武器、装旗并持旗。
    /// 小旗：不新增 Agent，host 选择现有士兵直接背挂，再按 Coop Agent GUID 把同一份计划发给其他端。
    /// 旗帜不配置增益；大旗克隆不写真实 roster，小旗不新增 roster 条目。
    /// </summary>
    internal sealed class BannerBearerBehavior : MissionBehavior
    {
        private const float SpawnDelaySeconds = 3f;
        private const float ClothMaskRecheckSeconds = 5f;

        private static readonly string[] LargeItemIds =
        {
            "RYB_malfoy_banner_a1", "RYB_malfoy_banner_b1", "RYB_malfoy_banner_c1",
            "RYB_malfoy_banner_d1", "RYB_malfoy_banner_e1", "RYB_malfoy_banner_f1",
            "RYB_malfoy_banner_g1", "RYB_malfoy_banner_h1", "RYB_malfoy_banner_i1",
            "RYB_malfoy_banner_j1", "RYB_malfoy_banner_k1", "RYB_malfoy_banner_l",
            "RYB_malfoy_banner_u", "RYB_malfoy_banner_v", "RYB_malfoy_banner_w",
            "RYB_malfoy_banner_x", "RYB_malfoy_banner_y", "RYB_malfoy_banner_z"
        };

        private static readonly string[] SmallItemIds =
        {
            "RYB_small_0", "RYB_small_1", "RYB_small_2", "RYB_small_3", "RYB_small_4",
            "RYB_small_5", "RYB_small_6", "RYB_small_7", "RYB_small_8"
        };

        private sealed class BannerState
        {
            internal float Elapsed;
            internal bool SpawnResolved;
        }

        private sealed class SpawnSummary
        {
            internal int Large;
            internal int Small;
            internal int Failed;
            internal readonly List<int> LargeIndices = new List<int>();
            internal readonly List<int> SmallIndices = new List<int>();
        }

        private sealed class PendingBanner
        {
            internal Agent Agent;
            internal MissionWeapon Weapon;
        }

        private sealed class ClothMaskTarget
        {
            internal Agent Agent;
            internal string ItemId;
            internal VisibilityMaskFlags Mask;
            internal VisibilityMaskFlags ReferenceSubMask;
            internal string ReferenceSource;
            internal float ExpireAt;
            internal int Ticks;
            internal int Resets;
        }

        private static readonly ConditionalWeakTable<Mission, BannerState> States =
            new ConditionalWeakTable<Mission, BannerState>();

        private readonly Config _cfg;
        private readonly List<PendingBanner> _pendingLargeBanners = new List<PendingBanner>();
        private readonly List<ClothMaskTarget> _clothMaskTargets = new List<ClothMaskTarget>();
        private readonly List<SmallBannerEntry> _pendingSmallBanners = new List<SmallBannerEntry>();
        private BannerState _state;
        private float _elapsed;
        private float _nextSmallPlanAttempt;
        private SmallBannerPlan _outgoingSmallPlan;
        private string _loadedSmallInstance;
        private int _loadedSmallRev;
        private bool _baselineDumped;
        // ── 无主旗帜清理（2026-12-06 用户要求：5 秒内删掉无主旗帜）──────
        // 引擎不会自己删旗帜：Mission.SpawnWeaponAux 里 hasLifeTime2 = !flag && hasLifeTime，
        // 只要 weapon.IsBanner() 为 true 就一律拿 float.MaxValue 的删除计时。
        private readonly Dictionary<SpawnedItemEntity, float> _droppedBanners =
            new Dictionary<SpawnedItemEntity, float>();
        private float _nextDroppedBannerSweep;
        private const float DroppedBannerSweepSeconds = 1f;
        public BannerBearerBehavior(Config cfg)
        {
            _cfg = cfg;
        }

        public override MissionBehaviorType BehaviorType
        {
            get { return MissionBehaviorType.Other; }
        }

        public override void AfterStart()
        {
            base.AfterStart();
            try
            {
                Mission mission = Mission.Current;
                string reason;
                if (!_cfg.Enabled || !_cfg.BannerEnabled
                    || !MissionEligibility.IsFieldBattle(mission, out reason))
                {
                    return;
                }

                // 大小旗网格都包含布料；必须在首次 EquipWeaponWithNewEntity 前开启。
                mission.Scene.SetClothSimulationState(true);
                // 掉落先登记，之后每秒扫一遍 ActiveMissionObjects 兜底（死亡掉落、换武器掉落都覆盖）。
                mission.OnItemDrop += OnBannerItemDropped;
                _state = States.GetOrCreateValue(mission);
                Log.Info("[banner] 旗手功能已挂载：大小旗都挑现成士兵（不新增 Agent）；scene=" + mission.SceneName);
            }
            catch (Exception e)
            {
                Log.Error("[banner] 初始化失败，本次禁用: " + e);
                _state = null;
            }
        }

        /// <summary>
        /// 大旗的 SpawnEquipment 携带 Extra 槽物品，供 Coop 在生成描述中复制。
        /// host 在 SpawnAgent 返回后立即装备并移除这里的重复项；网络接收端等 Agent 构建完成后补建实体。
        /// </summary>
        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            base.OnAgentBuild(agent, banner);
            try
            {
                if (agent == null || agent.SpawnEquipment == null || agent.Equipment == null
                    || !agent.Equipment[EquipmentIndex.ExtraWeaponSlot].IsEmpty)
                {
                    return;
                }

                EquipmentElement element = agent.SpawnEquipment[EquipmentIndex.ExtraWeaponSlot];
                if (!IsLargeBanner(element.Item))
                {
                    return;
                }

                _pendingLargeBanners.Add(new PendingBanner
                {
                    Agent = agent,
                    Weapon = new MissionWeapon(element.Item, element.ItemModifier, banner),
                });
            }
            catch (Exception e)
            {
                Log.Error("[banner] 登记大旗延迟装备失败: " + e);
            }
        }

        public override void OnMissionTick(float dt)
        {
            base.OnMissionTick(dt);
            try
            {
                _elapsed += dt;
                EquipPendingLargeBanners();
                LoadSmallBannerPlan();
                EquipPendingSmallBanners();
                ReapplyClothVisibilityMasks();
                DumpVanillaBaselineOnce();
                CleanupDroppedBanners();
                SendOutgoingSmallPlan();
                BannerSpawnDiagnostics.AfterTick(Mission.Current);
                if (_state == null || _state.SpawnResolved)
                {
                    return;
                }

                _state.Elapsed += dt;
                if (_state.Elapsed < SpawnDelaySeconds)
                {
                    return;
                }

                Mission mission = Mission.Current;
                if (mission == null || mission.Mode != MissionMode.Battle || !BattleHostProbe.IsLocalHost)
                {
                    return;
                }

                // 每场战斗只由当时的 host 结算一次；失败、host 迁移和增援都不补刷。
                _state.SpawnResolved = true;
                SpawnInitialBanners(mission);
            }
            catch (Exception e)
            {
                Log.Error("[banner] 旗手处理失败，本次禁用: " + e);
                _state = null;
            }
        }

        protected override void OnEndMission()
        {
            Mission mission = Mission.Current;
            if (mission != null)
            {
                mission.OnItemDrop -= OnBannerItemDropped;
            }

            _droppedBanners.Clear();
            _state = null;
            _pendingLargeBanners.Clear();
            _pendingSmallBanners.Clear();
            _clothMaskTargets.Clear();
            _outgoingSmallPlan = null;
            base.OnEndMission();
        }

        private void EquipPendingLargeBanners()
        {
            for (int i = _pendingLargeBanners.Count - 1; i >= 0; i--)
            {
                PendingBanner pending = _pendingLargeBanners[i];
                Agent agent = pending.Agent;
                if (agent == null)
                {
                    _pendingLargeBanners.RemoveAt(i);
                    continue;
                }
                if (!agent.IsActive())
                {
                    continue;
                }

                _pendingLargeBanners.RemoveAt(i);
                EquipLargeBanner(agent, pending.Weapon);
            }
        }

        private void RemovePendingLargeBanner(Agent agent)
        {
            for (int i = _pendingLargeBanners.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(_pendingLargeBanners[i].Agent, agent))
                {
                    _pendingLargeBanners.RemoveAt(i);
                }
            }
        }

        private bool EquipLargeBanner(Agent agent, MissionWeapon weapon)
        {
            if (agent == null || agent.Equipment == null || weapon.Item == null)
            {
                return false;
            }

            try
            {
                if (!agent.Equipment[EquipmentIndex.ExtraWeaponSlot].IsEmpty)
                {
                    Log.Warn("[banner] 大旗旗手 ExtraWeaponSlot 已被占用，跳过：agent=" + agent.Index);
                    return false;
                }

                PrepareLargeBannerBearer(agent);
                EnsureClothSimulation(weapon.Item.StringId);
                agent.EquipWeaponWithNewEntity(EquipmentIndex.ExtraWeaponSlot, ref weapon);
                agent.TryToWieldWeaponInSlot(EquipmentIndex.ExtraWeaponSlot,
                    Agent.WeaponWieldActionType.InstantAfterPickUp, false);
                agent.SetWatchState(Agent.WatchState.Alarmed);
                TrackClothVisibilityMask(agent, weapon.Item.StringId);
                RequestWeaponRendering(agent, weapon.Item.StringId);
                Log.Info("[banner] 大旗已装备并持旗：agent=" + agent.Index + ", item=" + weapon.Item.StringId);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[banner] 大旗装备失败：agent=" + agent.Index, e);
                return false;
            }
        }

        /// <summary>
        /// 让大旗手「一只手剑、一只手旗」：清掉 0..4 槽里的全部武器（长柄也清），
        /// 再把一把单手剑塞进第一个空槽。不清长柄的话 AI 战斗中切到长柄会触发旗帜的
        /// DropOnWeaponChange，旗就掉地上了（2026-12-06 12:25 用户要求换成单手剑+大旗）。
        /// </summary>
        private static void PrepareLargeBannerBearer(Agent agent)
        {
            try
            {
                for (int i = 0; i < 5; i++)
                {
                    EquipmentIndex slot = (EquipmentIndex)i;
                    if (agent.Equipment[slot].IsEmpty)
                    {
                        continue;
                    }

                    agent.RemoveEquippedWeapon(slot);
                }

                ItemObject sword = MBObjectManager.Instance == null
                    ? null : MBObjectManager.Instance.GetObject<ItemObject>("vlandia_sword_1_t2");
                if (sword == null)
                {
                    return;
                }

                for (int i = 0; i < 5; i++)
                {
                    EquipmentIndex slot = (EquipmentIndex)i;
                    if (!agent.Equipment[slot].IsEmpty)
                    {
                        continue;
                    }

                    MissionWeapon weapon = new MissionWeapon(sword, null, null);
                    agent.EquipWeaponWithNewEntity(slot, ref weapon);
                    break;
                }
            }
            catch (Exception e)
            {
                Log.Warn("[banner] 清理旗手装备失败：" + e.Message);
            }
        }

        private void LoadSmallBannerPlan()
        {
            Mission mission = Mission.Current;
            if (mission == null || _state == null || _state.SpawnResolved)
            {
                return;
            }

            string instanceId = CoopMissionAccess.InstanceId(mission);
            SmallBannerPlan plan;
            int rev = SmallBannerSync.GetPlan(instanceId, out plan);
            if (rev <= 0 || plan == null
                || (instanceId == _loadedSmallInstance && rev == _loadedSmallRev))
            {
                return;
            }

            _loadedSmallInstance = instanceId;
            _loadedSmallRev = rev;
            _pendingSmallBanners.Clear();
            _pendingSmallBanners.AddRange(plan.Entries);
            Log.Info("[banner-sync] 当前战场装载小旗计划：instance=" + instanceId
                + ", rev=" + rev + ", entries=" + plan.Entries.Count);
        }

        private void EquipPendingSmallBanners()
        {
            Mission mission = Mission.Current;
            if (mission == null)
            {
                return;
            }

            for (int i = _pendingSmallBanners.Count - 1; i >= 0; i--)
            {
                SmallBannerEntry entry = _pendingSmallBanners[i];
                Guid agentId;
                Agent agent;
                if (!Guid.TryParse(entry.AgentId, out agentId)
                    || !CoopMissionAccess.TryGetAgent(mission, agentId, out agent))
                {
                    continue;
                }
                if (agent == null || agent.Equipment == null || !agent.IsActive())
                {
                    continue;
                }

                _pendingSmallBanners.RemoveAt(i);
                if (!agent.Equipment[EquipmentIndex.ExtraWeaponSlot].IsEmpty)
                {
                    Log.Warn("[banner-sync] 旗帜目标 ExtraWeaponSlot 已占用：agent=" + agent.Index);
                    continue;
                }

                ItemObject item = MBObjectManager.Instance == null
                    ? null : MBObjectManager.Instance.GetObject<ItemObject>(entry.ItemId);
                if (!IsSmallBanner(item) && !IsLargeBanner(item))
                {
                    Log.Error("[banner-sync] 旗帜物品未加载：" + entry.ItemId);
                    continue;
                }

                try
                {
                    Banner banner = string.IsNullOrEmpty(entry.BannerCode) ? null : new Banner(entry.BannerCode);
                    ItemModifier modifier = ResolveModifier(entry.ModifierId);
                    if (IsLargeBanner(item))
                    {
                        MissionWeapon largeWeapon = new MissionWeapon(item, modifier, banner);
                        EquipLargeBanner(agent, largeWeapon);
                    }
                    else
                    {
                        EquipSmallBanner(agent, item, banner, modifier);
                    }
                }
                catch (Exception e)
                {
                    Log.Error("[banner-sync] 小旗背挂失败：agent=" + agent.Index + ", item=" + entry.ItemId, e);
                }
            }
        }

        private void SendOutgoingSmallPlan()
        {
            if (_outgoingSmallPlan == null || _elapsed < _nextSmallPlanAttempt)
            {
                return;
            }

            _nextSmallPlanAttempt = _elapsed + 1f;
            if (SmallBannerSync.Send(_outgoingSmallPlan))
            {
                Log.Info("[banner-sync] host 已发送小旗计划：instance=" + _outgoingSmallPlan.InstanceId
                    + ", entries=" + _outgoingSmallPlan.Entries.Count);
                _outgoingSmallPlan = null;
            }
        }

        /// <summary>按 StringId 取回词缀；取不到就当没词缀，绝不让造旗失败。</summary>
        private static ItemModifier ResolveModifier(string stringId)
        {
            if (string.IsNullOrEmpty(stringId) || MBObjectManager.Instance == null)
            {
                return null;
            }

            try
            {
                return MBObjectManager.Instance.GetObject<ItemModifier>(stringId);
            }
            catch (Exception e)
            {
                Log.Warn("[banner] 词缀未加载，按无词缀处理：" + stringId + " (" + e.Message + ")");
                return null;
            }
        }

        private bool EquipSmallBanner(Agent agent, ItemObject item, Banner banner, ItemModifier modifier)
        {
            if (agent == null || agent.Equipment == null || item == null
                || !agent.Equipment[EquipmentIndex.ExtraWeaponSlot].IsEmpty)
            {
                return false;
            }

            // 对齐原生 SmallBanner：只创建 Extra 槽背挂实体，保留全部原武器，不显式持旗。
            MissionWeapon weapon = new MissionWeapon(item, modifier, banner);
            EnsureClothSimulation(item.StringId);
            agent.EquipWeaponWithNewEntity(EquipmentIndex.ExtraWeaponSlot, ref weapon);
            TrackClothVisibilityMask(agent, item.StringId);
            RequestWeaponRendering(agent, item.StringId);
            Log.Info("[banner] 小旗已背挂到现有士兵：agent=" + agent.Index + ", item=" + item.StringId);
            return true;
        }

        /// <summary>
        /// 每次装备前重新打开场景布料模拟。AfterStart 只开一次，而旗帜要等进入 Battle 模式几秒后才装备；
        /// 中途只要有人把布料模拟关掉，引擎就会建出一个不显示的布料组件。
        /// </summary>
        private static void EnsureClothSimulation(string itemId)
        {
            try
            {
                Mission mission = Mission.Current;
                if (mission == null || mission.Scene == null)
                {
                    return;
                }

                mission.Scene.SetClothSimulationState(true);
                Log.Info("[banner-visual] CLOTH-STATE 装备前已重新开启布料模拟：item=" + itemId);
            }
            catch (Exception e)
            {
                Log.Error("[banner-visual] 重新开启布料模拟失败：item=" + itemId, e);
            }
        }

        /// <summary>
        /// 布料组件里的 MetaMesh 可见性掩码是 0，渲染器会直接跳过它，旗杆和旗面都不显示。
        /// 这里把它改成同一 Agent 身上正常显示的武器网格所用的掩码，并在装备后几秒内逐帧复查，
        /// 防止引擎在布料体建好之后把掩码复位。
        /// </summary>
        private void TrackClothVisibilityMask(Agent agent, string itemId)
        {
            if (agent == null)
            {
                return;
            }

            VisibilityMaskFlags mask;
            VisibilityMaskFlags subMask;
            string source;
            if (!TryGetReferenceVisibilityMask(agent, out mask, out subMask, out source))
            {
                mask = VisibilityMaskFlags.DefaultDynamic;
                subMask = mask;
                source = "fallback";
            }

            ClothMaskTarget target = new ClothMaskTarget
            {
                Agent = agent,
                ItemId = itemId,
                Mask = mask,
                ReferenceSubMask = subMask,
                ReferenceSource = source,
                ExpireAt = _elapsed + ClothMaskRecheckSeconds,
            };
            _clothMaskTargets.Add(target);
            ApplyClothVisibilityMask(target, true);
        }

        private void ReapplyClothVisibilityMasks()
        {
            for (int i = _clothMaskTargets.Count - 1; i >= 0; i--)
            {
                ClothMaskTarget target = _clothMaskTargets[i];
                bool expired = _elapsed >= target.ExpireAt;
                if (expired)
                {
                    Log.Info("[banner-visual] CLOTH-MASK-FINAL item=" + target.ItemId
                        + ", agent=" + (target.Agent == null ? -1 : target.Agent.Index)
                        + ", ticks=" + target.Ticks
                        + ", resets=" + target.Resets);
                    DumpWeaponEntity(target.Agent, target.ItemId);
                    DumpAttachment(target.Agent, target.ItemId);
                }

                if (expired || target.Agent == null || !target.Agent.IsActive())
                {
                    _clothMaskTargets.RemoveAt(i);
                    continue;
                }

                ApplyClothVisibilityMask(target, false);
            }
        }

        private static void ApplyClothVisibilityMask(ClothMaskTarget target, bool first)
        {
            try
            {
                Agent agent = target.Agent;
                WeakGameEntity weakEntity = agent.GetWeaponEntityFromEquipmentSlot(EquipmentIndex.ExtraWeaponSlot);
                GameEntity entity = GameEntity.CreateFromWeakEntity(weakEntity);
                if (entity == null)
                {
                    return;
                }

                for (int i = 0; i < entity.ClothSimulatorComponentCount; i++)
                {
                    ClothSimulatorComponent cloth = entity.GetClothSimulator(i);
                    MetaMesh clothMesh = cloth == null ? null : cloth.GetFirstMetaMesh();
                    if (clothMesh == null)
                    {
                        continue;
                    }

                    target.Ticks++;
                    VisibilityMaskFlags before = clothMesh.GetVisibilityMask();
                    VisibilityMaskFlags firstSubBefore = default(VisibilityMaskFlags);
                    bool changed = false;
                    if (!before.Equals(target.Mask))
                    {
                        clothMesh.SetVisibilityMask(target.Mask);
                        changed = true;
                    }

                    int subCount = clothMesh.MeshCount;
                    int subFixed = 0;
                    for (int k = 0; k < subCount; k++)
                    {
                        Mesh mesh = clothMesh.GetMeshAtIndex(k);
                        if (mesh == null)
                        {
                            continue;
                        }

                        VisibilityMaskFlags subBefore = mesh.VisibilityMask;
                        if (k == 0)
                        {
                            firstSubBefore = subBefore;
                        }

                        if (subBefore.Equals(default(VisibilityMaskFlags)))
                        {
                            mesh.SetVisibilityMask(target.ReferenceSubMask.Equals(default(VisibilityMaskFlags))
                                ? target.Mask : target.ReferenceSubMask);
                            subFixed++;
                        }
                    }

                    VisibilityMaskFlags after = clothMesh.GetVisibilityMask();

                    // 探针：布料组件的距离倍数若被引擎置 0，布料既不模拟也不绘制。
                    entity.SetClothMaxDistanceMultiplier(1f);
                    cloth.SetMaxDistanceMultiplier(1f);
                    if (first)
                    {
                        cloth.SetResetRequired();
                        Log.Info("[banner-visual] CLOTH-KICK item=" + target.ItemId
                            + ", agent=" + agent.Index + ", cloth=" + i
                            + ", maxDistanceMultiplier=1, resetRequired=true");
                    }
                    if (first)
                    {
                        Log.Info("[banner-visual] CLOTH-MASK item=" + target.ItemId
                            + ", agent=" + agent.Index + ", cloth=" + i
                            + ", ref=" + target.ReferenceSource
                            + ", refMask=" + (uint)target.Mask
                            + ", refSubMask=" + (uint)target.ReferenceSubMask
                            + ", before=" + (uint)before
                            + ", after=" + (uint)after
                            + ", subBefore=" + (uint)firstSubBefore
                            + ", subFixed=" + subFixed
                            + ", subCount=" + subCount);
                    }
                    else if (changed || subFixed > 0)
                    {
                        target.Resets++;
                        Log.Info("[banner-visual] CLOTH-MASK-RESET item=" + target.ItemId
                            + ", agent=" + agent.Index + ", cloth=" + i
                            + ", tick=" + target.Ticks
                            + ", resets=" + target.Resets
                            + ", before=" + (uint)before
                            + ", after=" + (uint)after
                            + ", subFixed=" + subFixed);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[banner-visual] 修正布料网格可见性掩码失败：item=" + target.ItemId, e);
            }
        }

        /// <summary>
        /// 从同一 Agent 手里正常显示的武器网格上读一份可见性掩码作参照。
        /// 只看 0..3 号武器槽的 MetaMesh 组件，掩码为 0 的跳过。
        /// </summary>
        private static bool TryGetReferenceVisibilityMask(Agent agent, out VisibilityMaskFlags mask,
            out VisibilityMaskFlags subMask, out string source)
        {
            mask = default(VisibilityMaskFlags);
            subMask = default(VisibilityMaskFlags);
            source = null;

            for (EquipmentIndex slot = EquipmentIndex.WeaponItemBeginSlot;
                slot < EquipmentIndex.ExtraWeaponSlot; slot++)
            {
                if (agent.Equipment == null || agent.Equipment[slot].IsEmpty)
                {
                    continue;
                }

                GameEntity entity = GameEntity.CreateFromWeakEntity(
                    agent.GetWeaponEntityFromEquipmentSlot(slot));
                if (entity == null)
                {
                    continue;
                }

                for (int i = 0; i < entity.MultiMeshComponentCount; i++)
                {
                    MetaMesh multiMesh = entity.GetMetaMesh(i);
                    try
                    {
                        if (multiMesh == null || multiMesh.MeshCount <= 0)
                        {
                            continue;
                        }

                        VisibilityMaskFlags candidate = multiMesh.GetVisibilityMask();
                        if (candidate.Equals(default(VisibilityMaskFlags)))
                        {
                            continue;
                        }

                        Mesh first = multiMesh.GetMeshAtIndex(0);
                        if (first != null)
                        {
                            subMask = first.VisibilityMask;
                        }

                        mask = candidate;
                        source = "slot=" + slot + ", component=" + i + ", meshes=" + multiMesh.MeshCount;
                        return true;
                    }
                    finally
                    {
                        if (multiMesh != null)
                        {
                            multiMesh.ManualInvalidate();
                        }
                    }
                }
            }

            return false;
        }
        /// <summary>
        /// 实验探针 D：装备后显式刷新 Agent 渲染器数据。
        /// 引擎只在个别入口（如 SetSynchedPrefabComponentVisibility）里调用它；
        /// 若武器实体建好了却没进渲染器数据，旗子就会完全不显示。
        /// </summary>
        private static void RefreshAgentRenderer(Agent agent, string itemId)
        {
            try
            {
                if (agent == null || agent.AgentVisuals == null)
                {
                    return;
                }

                agent.AgentVisuals.LazyUpdateAgentRendererData();
                Log.Info("[banner-visual] RENDERER-REFRESH item=" + itemId + ", agent=" + agent.Index);
            }
            catch (Exception e)
            {
                Log.Error("[banner-visual] 刷新 Agent 渲染器数据失败: " + itemId, e);
            }
        }

        /// <summary>
        /// 装备几秒后采样：武器实体最终落在哪。
        /// 实体坐标若始终等于 Agent 根坐标，说明它没挂到任何骨骼；
        /// 正常持旗时实体应当跟着副手骨走。
        /// </summary>
        private static void DumpAttachment(Agent agent, string itemId)
        {
            try
            {
                if (agent == null)
                {
                    return;
                }

                GameEntity entity = GameEntity.CreateFromWeakEntity(
                    agent.GetWeaponEntityFromEquipmentSlot(EquipmentIndex.ExtraWeaponSlot));
                string entityPos = entity == null ? "<null>" : entity.GlobalPosition.ToString();

                string bonePos = "<null>";
                if (agent.AgentVisuals != null)
                {
                    MatrixFrame boneFrame = agent.AgentVisuals.GetBoneEntitialFrame(
                        agent.Monster.OffHandItemBoneIndex, false);
                    bonePos = boneFrame.origin.ToString();
                }

                Log.Info("[banner-visual] ATTACH item=" + itemId
                    + ", agent=" + agent.Index
                    + ", entityPos=" + entityPos
                    + ", agentPos=" + agent.Position
                    + ", offHandBone=" + bonePos
                    + ", primaryWielded=" + agent.GetPrimaryWieldedItemIndex()
                    + ", offhandWielded=" + agent.GetOffhandWieldedItemIndex());
            }
            catch (Exception e)
            {
                Log.Warn("[banner-visual] ATTACH 诊断失败: " + itemId + ", " + e.Message);
            }
        }

        private static void DumpWeaponEntity(Agent agent, string itemId)
        {
            DumpWeaponEntity(agent, itemId, EquipmentIndex.ExtraWeaponSlot);
        }

        private static void DumpWeaponEntity(Agent agent, string itemId, EquipmentIndex slot)
        {
            try
            {
                WeakGameEntity weakEntity = agent.GetWeaponEntityFromEquipmentSlot(slot);
                GameEntity entity = GameEntity.CreateFromWeakEntity(weakEntity);
                if (entity == null)
                {
                    Log.Error("[banner-visual] ENTITY item=" + itemId + ", agent=" + agent.Index + ", valid=False");
                    return;
                }

                Log.Info("[banner-visual] ENTITY item=" + itemId
                    + ", agent=" + agent.Index
                    + ", valid=True"
                    + ", visible=" + entity.IsVisibleIncludeParents()
                    + ", visibilityMask=" + entity.GetVisibilityLevelMaskIncludingParents()
                    + ", meshes=" + entity.MultiMeshComponentCount
                    + ", cloths=" + entity.ClothSimulatorComponentCount
                    + ", position=" + entity.GlobalPosition);
                for (int i = 0; i < entity.MultiMeshComponentCount; i++)
                {
                    MetaMesh multiMesh = entity.GetMetaMesh(i);
                    try
                    {
                        Log.Info("[banner-visual] ENTITY-MESH item=" + itemId
                            + ", agent=" + agent.Index + ", component=" + i
                            + ", meshes=" + (multiMesh == null ? -1 : multiMesh.MeshCount)
                            + ", cloth=" + (multiMesh != null && multiMesh.HasClothData()));
                    }
                    finally
                    {
                        // 组件包装同样自带一份原生引用；不释放会抬高共享子网格的引用计数，
                        // 影响同一 tick 里后面几次旗帜装备。
                        if (multiMesh != null)
                        {
                            multiMesh.ManualInvalidate();
                        }
                    }
                }

                // 布料组件自己持有 MetaMesh（引擎的 GameEntity.GetAllMeshesWithTag 就是这么取的），
                // 实体的 MetaMesh 组件数不包含它；所以必须单独看进去才能判断网格有没有进布料组件。
                // 这段诊断刻意不 ManualInvalidate：GetFirstMetaMesh 的引用归属尚未验证，
                // 万一它返回的是布料组件借用的指针，释放会把引擎手里的网格一起销毁。
                for (int i = 0; i < entity.ClothSimulatorComponentCount; i++)
                {
                    ClothSimulatorComponent cloth = entity.GetClothSimulator(i);
                    MetaMesh clothMesh = cloth == null ? null : cloth.GetFirstMetaMesh();
                    int clothMeshCount = clothMesh == null ? -1 : clothMesh.MeshCount;
                    Log.Info("[banner-visual] CLOTH item=" + itemId
                        + ", agent=" + agent.Index + ", cloth=" + i
                        + ", meshCount=" + clothMeshCount
                        + ", hasCloth=" + (clothMesh != null && clothMesh.HasClothData())
                        + ", hasVertexBuffer=" + (clothMesh != null && clothMesh.HasVertexBufferOrEditDataOrPackageItem())
                        + ", checkResources=" + (clothMesh == null ? -1 : clothMesh.CheckResources())
                        + ", name=" + (clothMesh == null ? "<null>" : clothMesh.GetName())
                        + ", visibilityMask=" + (clothMesh == null ? "<null>" : clothMesh.GetVisibilityMask().ToString()));

                    if (clothMesh == null)
                    {
                        continue;
                    }

                    for (int k = 0; k < clothMeshCount; k++)
                    {
                        Mesh mesh = clothMesh.GetMeshAtIndex(k);
                        if (mesh == null)
                        {
                            continue;
                        }

                        Material material = mesh.GetMaterial();
                        Log.Info("[banner-visual] CLOTH-MESH item=" + itemId
                            + ", agent=" + agent.Index + ", cloth=" + i + ", index=" + k
                            + ", name=" + mesh.Name
                            + ", material=" + (material == null ? "<null>" : material.Name)
                            + ", bboxMin=" + mesh.GetBoundingBoxMin()
                            + ", bboxMax=" + mesh.GetBoundingBoxMax());
                    }
                }

                // 实体自身的变换与父节点：缩放为 0 或父节点异常都会让「一切正常却不可见」。
                try
                {
                    MatrixFrame globalFrame = entity.GetGlobalFrame();
                    GameEntity parent = entity.Parent;
                    string parentInfo = "<null>";
                    if (parent != null)
                    {
                        parentInfo = "pos=" + parent.GlobalPosition + ", visible=" + parent.IsVisibleIncludeParents();
                    }

                    Log.Info("[banner-visual] ENTITY-FRAME item=" + itemId
                        + ", agent=" + agent.Index
                        + ", origin=" + globalFrame.origin
                        + ", scale=" + globalFrame.GetScale()
                        + ", parent=" + parentInfo);
                }
                catch (Exception e)
                {
                    Log.Warn("[banner-visual] ENTITY-FRAME 诊断失败: " + itemId + ", " + e.Message);
                }
            }
            catch (Exception e)
            {
                Log.Error("[banner-visual] 实体诊断失败: " + itemId + ", agent=" + agent.Index, e);
            }
        }

        /// <summary>
        /// 原生 UpdateSpawnEquipmentAndRefreshVisuals 装完武器后会调 PreloadForRendering，
        /// 把武器网格资源送进渲染队列（引擎日志里就是 "Render Requested: 网格名"）。
        /// 我们这条后装路径只调 EquipWeaponWithNewEntity，从来不走那一步，
        /// 引擎因此没请求过旗子的网格资源：实体存在，却一个多网格组件都没建出来。
        /// </summary>
        private static void RequestWeaponRendering(Agent agent, string itemId)
        {
            try
            {
                if (agent == null)
                {
                    return;
                }

                agent.PreloadForRendering();
                Log.Info("[banner-visual] PRELOAD item=" + itemId + ", agent=" + agent.Index);
            }
            catch (Exception e)
            {
                Log.Warn("[banner-visual] PRELOAD 失败: " + itemId + ", " + e.Message);
            }
        }

        /// <summary>
        /// 一次性基线：同一场战斗里按同一口径转储"原版旗手"的旗帜实体与"本模组旗手"的主手武器实体，
        /// 用来判断 meshes=0/cloths=1 到底是布料旗帜的常态，还是我们这条路径丢了多网格组件。
        /// </summary>
        private void DumpVanillaBaselineOnce()
        {
            if (_baselineDumped || _elapsed < SpawnDelaySeconds + ClothMaskRecheckSeconds)
            {
                return;
            }

            _baselineDumped = true;
            Mission mission = Mission.Current;
            if (mission == null)
            {
                return;
            }

            int vanilla = 0;
            int ours = 0;
            int control = 0;
            try
            {
                var agents = mission.Agents;
                for (int i = 0; i < agents.Count; i++)
                {
                    Agent agent = agents[i];
                    if (agent == null || !agent.IsActive() || agent.Equipment == null)
                    {
                        continue;
                    }

                    ItemObject item = agent.Equipment[EquipmentIndex.ExtraWeaponSlot].Item;
                    if (IsLargeBanner(item) || IsSmallBanner(item))
                    {
                        ours++;
                        if (control < 2 && !agent.Equipment[EquipmentIndex.WeaponItemBeginSlot].IsEmpty)
                        {
                            control++;
                            DumpWeaponEntity(agent, "CONTROL:" + item.StringId,
                                EquipmentIndex.WeaponItemBeginSlot);
                        }

                        continue;
                    }

                    if (vanilla < 3 && IsVanillaBanner(item))
                    {
                        vanilla++;
                        DumpWeaponEntity(agent, "VANILLA:" + item.StringId);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("[banner-visual] BASELINE 转储失败: " + e.Message);
            }

            Log.Info("[banner-visual] BASELINE 转储完成：原版旗手=" + vanilla
                + ", 本模组旗=" + ours + ", 武器对照=" + control);
        }

        private static bool IsVanillaBanner(ItemObject item)
        {
            return item != null && item.IsBannerItem && item.BannerComponent != null
                && !IsLargeBanner(item) && !IsSmallBanner(item);
        }
        private void SpawnInitialBanners(Mission mission)
        {
            List<ItemObject> largeItems = ResolveItems(LargeItemIds, true);
            List<ItemObject> smallItems = ResolveItems(SmallItemIds, false);
            if (largeItems.Count == 0 && smallItems.Count == 0)
            {
                Log.Error("[banner] 大小旗物品都未加载，请检查 banner_items.xml 与旗帜资源");
                return;
            }

            // 2026-12-06 用户要求：战场人数超过阈值时改用另一套旗帜数量。
            int largeRatio;
            int smallRatio;
            int largeMax;
            ResolveBannerCounts(mission.Agents.Count, out largeRatio, out smallRatio, out largeMax);
            // largeRatio 已废弃：大旗每个编队固定一面，配置值只影响日志，不再参与数量计算。

            SpawnSummary summary = new SpawnSummary();
            SmallBannerPlan smallPlan = new SmallBannerPlan
            {
                InstanceId = CoopMissionAccess.InstanceId(mission),
            };
            int missingAgentIds = 0;

            foreach (Team team in mission.Teams)
            {
                if (team == null || (!_cfg.BannerIncludeEnemies
                    && team != mission.PlayerTeam && !team.IsPlayerAlly))
                {
                    continue;
                }

                var formations = team.FormationsIncludingEmpty;
                if (formations == null)
                {
                    continue;
                }

                foreach (Formation formation in formations)
                {
                    if (formation == null)
                    {
                        continue;
                    }

                    // 这个编队的旗挂哪条词缀：AffixLoot 通过 CoopBridge 的委托回答（只对玩家队伍生效）。
                    // 一个编队一条 → 光环不叠加。
                    string billModifierId = BannerAffixBridge.Resolve(formation);
                    ItemModifier bannerModifier = ResolveModifier(billModifierId);
                    if (bannerModifier != null)
                    {
                        Log.Info("[banner] 旗子带词缀：formation=" + formation.FormationIndex
                            + ", modifier=" + billModifierId);
                    }

                    List<Agent> candidates = CollectCandidates(mission, formation, _cfg.BannerMinTier);
                    // 大旗：每个编队固定一面。编队里没有达到 banner_min_tier 的兵时，放宽到任何非英雄士兵，
                    // 保证「无论多少人都有且只有一面」（低阶兵一样能扛旗，只是被换掉武器）。
                    List<Agent> largeCandidates = candidates;
                    if (largeMax > 0 && largeCandidates.Count == 0)
                    {
                        largeCandidates = CollectCandidates(mission, formation, 0);
                    }
                    int largeWanted = CountLarge(largeCandidates.Count, largeMax, largeItems.Count);
                    // 小旗不克隆 Agent，只给现有士兵背挂，所以不设每编队上限（2026-12-06 用户要求；
                    // 原来的上限是「复制士兵」方案遗留下来的），数量完全由「每 N 人一面」决定。
                    int smallWanted = CountUncapped(candidates.Count, smallRatio, smallItems.Count);
                    if (largeWanted + smallWanted <= 0)
                    {
                        continue;
                    }

                    Log.Info("[banner] PLAN team=" + team.Side
                        + ", formation=" + formation.FormationIndex
                        + ", candidates=" + candidates.Count + ", largeCandidates=" + largeCandidates.Count + ", large=" + largeWanted
                        + "（配置比例 1/" + largeRatio + " 已不参与计算）"
                        + ", small=" + smallWanted + ", missionAgents=" + mission.Agents.Count);

                    // 2026-12-06 12:25 用户改口径：大旗不再克隆，直接挑编队里现成的士兵，
                    // 把武器换成「单手剑 + 大旗」（PrepareLargeBannerBearer 负责清空其它武器）。
                    // 这样旗手本来就在编队的真实位置上，不用跟引擎每帧重排较劲——克隆兵只能在
                    // 编队末尾补位，事后改槽位会被引擎按实际站位重算回后排（05:35 已实测失败）。
                    List<Agent> largePicks = PickSpreadAgents(largeCandidates, largeWanted);
                    HashSet<Agent> largeSet = new HashSet<Agent>(largePicks);
                    for (int i = 0; i < largePicks.Count; i++)
                    {
                        Agent bearer = largePicks[i];
                        ItemObject item = largeItems[(bearer.Index + i) % largeItems.Count];
                        Banner banner = GetOriginBanner(bearer);
                        MissionWeapon weapon = new MissionWeapon(item, bannerModifier, banner);
                        if (!EquipLargeBanner(bearer, weapon))
                        {
                            summary.Failed++;
                            continue;
                        }

                        summary.LargeIndices.Add(bearer.Index);
                        summary.Large++;
                        Guid largeAgentId;
                        if (CoopMissionAccess.TryGetAgentId(mission, bearer, out largeAgentId))
                        {
                            smallPlan.Entries.Add(new SmallBannerEntry
                            {
                                AgentId = largeAgentId.ToString(),
                                ItemId = item.StringId,
                                BannerCode = banner == null ? string.Empty : banner.Serialize(),
                                ModifierId = billModifierId,
                            });
                        }
                        else
                        {
                            missingAgentIds++;
                        }
                    }

                    List<Agent> smallPicks = PickSpreadAgents(candidates, smallWanted);
                    if (largeSet.Count > 0)
                    {
                        smallPicks.RemoveAll(delegate (Agent candidate) { return largeSet.Contains(candidate); });
                    }
                    for (int i = 0; i < smallPicks.Count; i++)
                    {
                        Agent source = smallPicks[i];
                        ItemObject item = smallItems[(source.Index + i) % smallItems.Count];
                        item = SelectSmallBannerVariant(source, item);
                        Banner banner = GetOriginBanner(source);
                        if (!EquipSmallBanner(source, item, banner, bannerModifier))
                        {
                            summary.Failed++;
                            continue;
                        }

                        summary.SmallIndices.Add(source.Index);
                        summary.Small++;
                        Guid agentId;
                        if (CoopMissionAccess.TryGetAgentId(mission, source, out agentId))
                        {
                            smallPlan.Entries.Add(new SmallBannerEntry
                            {
                                AgentId = agentId.ToString(),
                                ItemId = item.StringId,
                                BannerCode = banner == null ? string.Empty : banner.Serialize(),
                                ModifierId = billModifierId,
                            });
                        }
                        else
                        {
                            missingAgentIds++;
                        }
                    }
                }
            }

            if (smallPlan.Entries.Count > 0 && !string.IsNullOrEmpty(smallPlan.InstanceId))
            {
                _outgoingSmallPlan = smallPlan;
            }
            else if (summary.Small > 0)
            {
                Log.Error("[banner-sync] 本机小旗已背挂，但没有可发送的计划：instance="
                    + (smallPlan.InstanceId ?? "<null>") + ", missingAgentIds=" + missingAgentIds);
            }

            Log.Info("[banner] 初始旗帜处理完成：largeBearers=" + summary.Large
                + ", smallAttached=" + summary.Small + ", failed=" + summary.Failed
                + ", largeIndices=[" + string.Join(",", summary.LargeIndices.ConvertAll(x => x.ToString()).ToArray()) + "]"
                + ", smallIndices=[" + string.Join(",", summary.SmallIndices.ConvertAll(x => x.ToString()).ToArray()) + "]");
            if (summary.Large + summary.Small == 0)
            {
                Log.Warn("[banner] 没有生成旗帜：检查最低阶数、比例、编队上限，以及场上是否有 CoopAgentOrigin 士兵");
            }
        }

        /// <summary>
        /// 从候选士兵里按「正面横向位置」等间隔挑人：先按 FormationFileIndex 从左到右排序，
        /// 再在每一段里取中间那个。这样每面大旗/小旗都落在编队正面不同的位置，不会挤成一堆。
        /// 用现有士兵而不是克隆，是因为克隆兵会被引擎按「正中间先补」的规则排位，事后改槽位也留不住。
        /// </summary>
        /// <summary>
        /// 2026-12-06 用户要求：战场人数超过 banner_big_threshold 时改用另一套旗帜数量（大战场更稀）。
        /// host 只在结算初始旗帜那一刻判定一次，日志会写清楚用了哪一套。
        /// </summary>
        private void ResolveBannerCounts(int agentCount, out int largeRatio, out int smallRatio, out int largeMax)
        {
            if (_cfg.BannerBigThreshold > 0 && agentCount > _cfg.BannerBigThreshold)
            {
                largeRatio = _cfg.BannerBigLargeRatio;
                smallRatio = _cfg.BannerBigSmallRatio;
                largeMax = _cfg.BannerBigLargeMaxPerFormation;
                Log.Info("[banner] 大战场预设已启用：agents=" + agentCount
                    + " > threshold=" + _cfg.BannerBigThreshold
                    + ", large=每编队 " + largeMax + " 面（不再按比例）"
                    + ", small=1/" + smallRatio);
                return;
            }

            largeRatio = _cfg.BannerLargeRatio;
            smallRatio = _cfg.BannerSmallRatio;
            largeMax = _cfg.BannerLargeMaxPerFormation;
            Log.Info("[banner] 常规旗帜配置：agents=" + agentCount
                + (_cfg.BannerBigThreshold > 0
                    ? " <= threshold=" + _cfg.BannerBigThreshold
                    : "（banner_big_threshold=0，大战场预设已关闭）")
                + ", large=每编队 " + largeMax + " 面（不再按比例）"
                + ", small=1/" + smallRatio);
        }

        private void OnBannerItemDropped(Agent agent, SpawnedItemEntity item)
        {
            try
            {
                if (item == null || !IsModuleBannerItem(item))
                {
                    return;
                }

                if (!_droppedBanners.ContainsKey(item))
                {
                    _droppedBanners[item] = _elapsed;
                }
            }
            catch (Exception e)
            {
                Log.Warn("[banner] 登记掉落旗帜失败：" + e.Message);
            }
        }

        /// <summary>
        /// 每秒清理一次无主旗帜：OnItemDrop 登记过的，加上 ActiveMissionObjects 里扫到的
        /// （死亡掉在尸体旁、换武器被扔在地上的都会出现在这里）。超过配置秒数就交给引擎删。
        /// </summary>
        private void CleanupDroppedBanners()
        {
            float seconds = _cfg.BannerGroundCleanupSeconds;
            if (seconds <= 0f)
            {
                _droppedBanners.Clear();
                return;
            }

            if (_elapsed < _nextDroppedBannerSweep)
            {
                return;
            }

            _nextDroppedBannerSweep = _elapsed + DroppedBannerSweepSeconds;
            try
            {
                Mission mission = Mission.Current;
                if (mission == null)
                {
                    return;
                }

                ScanDroppedBannerObjects(mission);
                if (_droppedBanners.Count == 0)
                {
                    return;
                }

                List<SpawnedItemEntity> finished = null;
                foreach (KeyValuePair<SpawnedItemEntity, float> pair in _droppedBanners)
                {
                    SpawnedItemEntity item = pair.Key;
                    bool gone = item.IsRemoved || item.UserAgent != null;
                    if (!gone && _elapsed - pair.Value >= seconds)
                    {
                        try
                        {
                            Log.Info("[banner] 删除无主旗帜：item=" + ItemIdOf(item)
                                + ", 落地 " + (_elapsed - pair.Value).ToString("0.0")
                                + " 秒（阈值 " + seconds.ToString("0.0") + " 秒）");
                            item.RequestDeletionOnNextTick();
                        }
                        catch (Exception e)
                        {
                            Log.Warn("[banner] 删除无主旗帜失败：" + e.Message);
                        }

                        gone = true;
                    }

                    if (gone)
                    {
                        if (finished == null)
                        {
                            finished = new List<SpawnedItemEntity>();
                        }

                        finished.Add(item);
                    }
                }

                if (finished != null)
                {
                    for (int i = 0; i < finished.Count; i++)
                    {
                        _droppedBanners.Remove(finished[i]);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("[banner] 清理无主旗帜失败：" + e.Message);
            }
        }

        private void ScanDroppedBannerObjects(Mission mission)
        {
            MBReadOnlyList<MissionObject> objects = mission.ActiveMissionObjects;
            if (objects == null)
            {
                return;
            }

            for (int i = 0; i < objects.Count; i++)
            {
                SpawnedItemEntity item = objects[i] as SpawnedItemEntity;
                if (item == null || item.IsRemoved || item.UserAgent != null)
                {
                    continue;
                }

                if (_droppedBanners.ContainsKey(item) || !IsModuleBannerItem(item))
                {
                    continue;
                }

                _droppedBanners[item] = _elapsed;
            }
        }

        private static bool IsModuleBannerItem(SpawnedItemEntity item)
        {
            try
            {
                if (item == null || item.WeaponCopy.IsEmpty)
                {
                    return false;
                }

                ItemObject obj = item.WeaponCopy.Item;
                string id = obj == null ? null : obj.StringId;
                if (string.IsNullOrEmpty(id))
                {
                    return false;
                }

                return id.StartsWith("RYB_small_", StringComparison.Ordinal)
                    || id.StartsWith("RYB_malfoy_banner_", StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        private static string ItemIdOf(SpawnedItemEntity item)
        {
            try
            {
                ItemObject obj = item == null ? null : item.WeaponCopy.Item;
                return obj == null ? "?" : obj.StringId;
            }
            catch
            {
                return "?";
            }
        }

        private static List<Agent> PickSpreadAgents(List<Agent> candidates, int wanted)
        {
            List<Agent> picks = new List<Agent>();
            if (candidates == null || candidates.Count == 0 || wanted <= 0)
            {
                return picks;
            }
            if (wanted >= candidates.Count)
            {
                picks.AddRange(candidates);
                return picks;
            }

            List<Agent> ordered = new List<Agent>(candidates);
            ordered.Sort(delegate (Agent left, Agent right)
            {
                int leftFile = ((IFormationUnit)left).FormationFileIndex;
                int rightFile = ((IFormationUnit)right).FormationFileIndex;
                if (leftFile != rightFile)
                {
                    return leftFile.CompareTo(rightFile);
                }
                return ((IFormationUnit)left).FormationRankIndex.CompareTo(((IFormationUnit)right).FormationRankIndex);
            });

            for (int i = 0; i < wanted; i++)
            {
                int index = (int)((i + 0.5f) * ordered.Count / wanted);
                if (index < 0)
                {
                    index = 0;
                }
                if (index >= ordered.Count)
                {
                    index = ordered.Count - 1;
                }
                if (!picks.Contains(ordered[index]))
                {
                    picks.Add(ordered[index]);
                }
            }
            return picks;
        }

        private static Agent CandidateAt(List<Agent> candidates, int index, int wanted)
        {
            return candidates[(int)((long)index * candidates.Count / wanted)];
        }

        /// <summary>不设每编队上限的数量：小旗只背挂现有士兵，人数够就按比例铺满。</summary>
        private static int CountUncapped(int candidateCount, int ratio, int itemCount)
        {
            if (candidateCount <= 0 || ratio <= 0 || itemCount <= 0)
            {
                return 0;
            }
            return candidateCount / ratio;
        }

        /// <summary>
        /// 大旗数量：每个编队**固定一面**（2026-12-06 17:12 用户口径「无论多少人都有且只有一面」）。
        /// 不再按比例取整，所以不足百人的小编队也有旗；perFormationMax 只当开关用（0 = 关闭大旗）。
        /// </summary>
        private static int CountLarge(int candidateCount, int perFormationMax, int itemCount)
        {
            if (candidateCount <= 0 || perFormationMax <= 0 || itemCount <= 0)
            {
                return 0;
            }
            return 1;
        }

        private List<Agent> CollectCandidates(Mission mission, Formation formation, int minTier)
        {
            List<Agent> candidates = new List<Agent>();
            var agents = mission.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                Agent agent = agents[i];
                CharacterObject troop = agent == null ? null : agent.Character as CharacterObject;
                if (agent == null || troop == null || agent.Formation != formation
                    || !agent.IsActive() || agent.IsMount || troop.IsHero
                    || troop.GetBattleTier() < minTier
                    || GetOriginParty(agent) == null || HasBanner(agent))
                {
                    continue;
                }
                candidates.Add(agent);
            }
            return candidates;
        }

        private static bool HasBanner(Agent agent)
        {
            for (EquipmentIndex slot = EquipmentIndex.WeaponItemBeginSlot;
                slot <= EquipmentIndex.ExtraWeaponSlot; slot++)
            {
                ItemObject item = agent.Equipment[slot].Item;
                if (item != null && (item.IsBannerItem || IsSmallBanner(item)))
                {
                    return true;
                }
            }
            return false;
        }

        private static ItemObject SelectSmallBannerVariant(Agent source, ItemObject item)
        {
            if (source == null || item == null || item.StringId == null
                || item.StringId.EndsWith("r", StringComparison.Ordinal))
            {
                return item;
            }

            bool hasPolearm = false;
            for (EquipmentIndex slot = EquipmentIndex.WeaponItemBeginSlot;
                slot < EquipmentIndex.ExtraWeaponSlot; slot++)
            {
                MissionWeapon realWeapon = source.Equipment[slot];
                WeaponComponentData primaryWeapon = realWeapon.IsEmpty || realWeapon.Item == null
                    ? null : realWeapon.Item.PrimaryWeapon;
                if (primaryWeapon == null)
                {
                    continue;
                }

                WeaponClass weaponClass = primaryWeapon.WeaponClass;
                if (weaponClass == WeaponClass.OneHandedPolearm
                    || weaponClass == WeaponClass.TwoHandedPolearm
                    || weaponClass == WeaponClass.LowGripPolearm)
                {
                    hasPolearm = true;
                    break;
                }
            }

            if (!hasPolearm || MBObjectManager.Instance == null)
            {
                return item;
            }

            ItemObject reversed = MBObjectManager.Instance.GetObject<ItemObject>(item.StringId + "r");
            return reversed == null ? item : reversed;
        }

        private static bool IsSmallBanner(ItemObject item)
        {
            return item != null && item.StringId != null
                && item.StringId.StartsWith("RYB_small_", StringComparison.Ordinal);
        }

        private static bool IsLargeBanner(ItemObject item)
        {
            return item != null && item.StringId != null
                && item.StringId.StartsWith("RYB_malfoy_banner_", StringComparison.Ordinal);
        }

        private static List<ItemObject> ResolveItems(IEnumerable<string> ids, bool requireBannerComponent)
        {
            List<ItemObject> items = new List<ItemObject>();
            foreach (string id in ids)
            {
                ItemObject item = MBObjectManager.Instance == null
                    ? null : MBObjectManager.Instance.GetObject<ItemObject>(id);
                if (item == null || (requireBannerComponent
                    && (!item.IsBannerItem || item.BannerComponent == null
                        || item.BannerComponent.BannerEffect == null
                        || item.BannerComponent.BannerEffect.StringId != BannerVisualEffect.Id)))
                {
                    continue;
                }
                items.Add(item);
            }
            return items;
        }

        private static Banner GetOriginBanner(Agent agent)
        {
            return agent == null ? null : CoopReflect.Property(agent.Origin, "Banner") as Banner;
        }

        private static PartyBase GetOriginParty(Agent agent)
        {
            if (agent == null || agent.Origin == null)
            {
                return null;
            }

            PartyAgentOrigin nativeOrigin = agent.Origin as PartyAgentOrigin;
            if (nativeOrigin != null)
            {
                return nativeOrigin.Party;
            }
            return CoopReflect.Property(agent.Origin, "Party") as PartyBase;
        }
    }
}
