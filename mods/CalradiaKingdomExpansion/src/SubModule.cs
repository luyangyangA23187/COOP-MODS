using System;
using System.Reflection;
using System.Text;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CalradiaKingdomExpansion
{
    public sealed class CkeSubModule : MBSubModuleBase
    {
        private static Campaign _loggedCampaign;
        private static Campaign _auditedCampaign;
        private static bool _clientScreenReady;
        private static DateTime _nextClientPatchTry = DateTime.MinValue;
        private static int _clientPatchTries;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            try
            {
                Log.Init("CKE", Paths.LogFile("calradia_kingdom_expansion.log", "CKE"), false);
                Env.Refresh();
                Session.OnReset("CKE", OnSessionReset);
                Log.Info("[cke] 加载 v" + typeof(CkeSubModule).Assembly.GetName().Version
                    + "，侧=" + Env.Mark + "，模块根=" + Paths.ModuleRoot);

                if (Env.IsServer)
                {
                    ServerMapPatches.TryInstall();
                }

                CkeRhodokPatches.TryInstall();
                if (!Env.IsServer)
                {
                    CkeCharacterCreationGuards.TryInstall();
                    CkeCustomBattlePatches.TryInstall();
                    CkeMusicPatches.TryInstall();
                }

                for (int i = 0; i < CkeExtensions.All.Length; i++)
                {
                    CkeExtensions.All[i].OnSubModuleLoad();
                }
            }
            catch (Exception e)
            {
                Log.Error("[cke] OnSubModuleLoad 失败", e);
            }
        }

        protected override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            base.OnBeforeInitialModuleScreenSetAsRoot();

            if (_clientScreenReady || Env.IsServer)
            {
                return;
            }

            _clientScreenReady = true;
            CkeSpriteLoader.EnsureLoaded();
            CkeCharacterCreationGuards.TryInstall();
            CkeCustomBattlePatches.TryInstall();
            CkeMusicPatches.TryInstall();
            CkeRhodokPatches.TryInstall();
        }

        protected override void OnGameStart(Game game, IGameStarter gameStarter)
        {
            base.OnGameStart(game, gameStarter);

            try
            {
                Env.Refresh();
                bool inCoop = Env.InCoopSession;
                bool isAuthoritative = !inCoop || Env.IsServer || !Env.SideKnown;

                if (!Env.IsServer)
                {
                    CkeSpriteLoader.EnsureLoaded();
                    CkeCharacterCreationGuards.TryInstall();
                    CkeCustomBattlePatches.TryInstall();
                    CkeMusicPatches.TryInstall();
                    CkeRhodokPatches.TryInstall();
                }

                CampaignGameStarter starter = gameStarter as CampaignGameStarter;
                if (starter != null)
                {
                    if (!Env.IsServer)
                    {
                        starter.AddBehavior(new CkeCharacterCreationBehavior());
                    }

                    if (isAuthoritative)
                    {
                        starter.AddBehavior(new CkeWorldBehavior());
                    }

                    Log.Info("[cke] 战役行为已挂：侧=" + Env.Mark + " coop=" + inCoop + " authoritative=" + isAuthoritative);
                }

                for (int i = 0; i < CkeExtensions.All.Length; i++)
                {
                    CkeExtensions.All[i].OnGameStart(game, gameStarter, isAuthoritative);
                }
            }
            catch (Exception e)
            {
                Log.Error("[cke] OnGameStart 失败", e);
            }
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);

            if (Env.IsServer)
            {
                ServerMapPatches.TryInstall();
            }
            else
            {
                CkeMusicPatches.Tick();
                if (_clientPatchTries < 15 && DateTime.UtcNow >= _nextClientPatchTry)
                {
                    // 0Harmony 或 CustomBattle 程序集可能晚于 OnSubModuleLoad 才载入，前 15 秒按秒补挂一次。
                    _nextClientPatchTry = DateTime.UtcNow.AddSeconds(1);
                    _clientPatchTries++;
                    CkeCharacterCreationGuards.TryInstall();
                    CkeCustomBattlePatches.TryInstall();
                    CkeMusicPatches.TryInstall();
                    CkeRhodokPatches.TryInstall();
                }
            }

            LogWorldOnce();
            if (Env.IsServer)
            {
                AuditSettlementNavMeshOnce();
            }
        }

        private static void AuditSettlementNavMeshOnce()
        {
            Campaign campaign = Campaign.Current;
            if (campaign == null || campaign.MapSceneWrapper == null || Settlement.All == null
                || ReferenceEquals(campaign, _auditedCampaign))
            {
                return;
            }

            // MapSceneWrapper 在加载大地图（ServerMapPatches.ReadPrefix）之后才就绪，再顺延到首次 MapScene 建好之后体检。
            try
            {
                Vec2 min;
                Vec2 max;
                float maxHeight;
                campaign.MapSceneWrapper.GetMapBorders(out min, out max, out maxHeight);
                if (max.x <= 0f)
                {
                    return;
                }
            }
            catch
            {
                return;
            }

            _auditedCampaign = campaign;
            RepairAndAuditSettlementNavMesh();
        }

        private static void RepairAndAuditSettlementNavMesh()
        {
            try
            {
                Campaign campaign = Campaign.Current;
                if (campaign == null || campaign.MapSceneWrapper == null || Settlement.All == null)
                {
                    return;
                }

                PropertyInfo gateProp = typeof(Settlement).GetProperty("GatePosition", BindingFlags.Public | BindingFlags.Instance);
                PropertyInfo posProp = typeof(Settlement).GetProperty("Position", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo setGate = gateProp == null ? null : gateProp.GetSetMethod(true);
                MethodInfo setPos = posProp == null ? null : posProp.GetSetMethod(true);
                int[] excluded = campaign.Models != null && campaign.Models.PartyNavigationModel != null
                    ? campaign.Models.PartyNavigationModel.GetInvalidTerrainTypesForNavigationType(MobileParty.NavigationType.Default)
                    : new int[0];

                int total = 0;
                int invalid = 0;
                int repaired = 0;
                int stillInvalid = 0;
                StringBuilder details = new StringBuilder();
                foreach (Settlement settlement in Settlement.All)
                {
                    if (settlement == null)
                    {
                        continue;
                    }

                    total++;
                    CampaignVec2 gate = settlement.GatePosition;
                    if (!gate.Face.IsValid())
                    {
                        invalid++;
                        CampaignVec2 nearest = campaign.MapSceneWrapper.GetNearestFaceCenterForPosition(in gate, excluded);
                        if (setGate != null && nearest.Face.IsValid())
                        {
                            setGate.Invoke(settlement, new object[] { nearest });
                            if (setPos != null && !settlement.Position.Face.IsValid())
                            {
                                setPos.Invoke(settlement, new object[] { nearest });
                            }

                            repaired++;
                            if (details.Length > 0)
                            {
                                details.Append("; ");
                            }

                            float dist = gate.Distance(nearest);
                            details.Append(settlement.StringId)
                                .Append("@(").Append(gate.X.ToString("0.##")).Append(',').Append(gate.Y.ToString("0.##")).Append(")->(")
                                .Append(nearest.X.ToString("0.##")).Append(',').Append(nearest.Y.ToString("0.##")).Append(')')
                                .Append(" dist=").Append(dist.ToString("0.##"))
                                .Append(" face=").Append(nearest.Face.FaceIndex);
                        }
                        else
                        {
                            stillInvalid++;
                        }
                    }
                }

                if (invalid == 0)
                {
                    Log.Info("[map] 定居点寻路面修复：全部 " + total + " 个定居点 GatePosition.Face 均有效");
                }
                else
                {
                    Log.Warn("[map] 定居点寻路面修复：发现 " + invalid + "/" + total
                        + " 个无效，已吸附修复 " + repaired + " 个，仍无效 " + stillInvalid + " 个"
                        + (details.Length > 0 ? " | " + details : string.Empty));
                }
            }
            catch (Exception e)
            {
                Log.Error("[map] 定居点寻路面修复失败", e);
            }
        }

        private static void OnSessionReset()
        {
            _loggedCampaign = null;
            _auditedCampaign = null;
            for (int i = 0; i < CkeExtensions.All.Length; i++)
            {
                CkeExtensions.All[i].OnReset();
            }
        }

        private static void LogWorldOnce()
        {
            try
            {
                Campaign campaign = Campaign.Current;
                if (campaign == null || campaign.Kingdoms == null || ReferenceEquals(campaign, _loggedCampaign))
                {
                    return;
                }

                _loggedCampaign = campaign;

                StringBuilder sb = new StringBuilder();
                sb.Append("[cke] 战役就绪：王国 ").Append(campaign.Kingdoms.Count).Append(" 个 [");
                for (int i = 0; i < campaign.Kingdoms.Count; i++)
                {
                    if (i > 0)
                    {
                        sb.Append(", ");
                    }

                    sb.Append(campaign.Kingdoms[i].StringId);
                }

                sb.Append("]；定居点 ").Append(campaign.Settlements == null ? 0 : campaign.Settlements.Count);
                sb.Append("；amazonian=").Append(HasKingdom(campaign, "amazonian"));
                sb.Append(" rhodok=").Append(HasKingdom(campaign, "rhodok"));
                sb.Append(" town_amazonian_01=").Append(HasSettlement(campaign, "town_amazonian_01"));
                Log.Info(sb.ToString());
            }
            catch (Exception e)
            {
                Log.Error("[cke] 读战役摘要失败", e);
            }
        }

        private static bool HasKingdom(Campaign campaign, string id)
        {
            for (int i = 0; i < campaign.Kingdoms.Count; i++)
            {
                if (campaign.Kingdoms[i].StringId == id)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasSettlement(Campaign campaign, string id)
        {
            if (campaign.Settlements == null)
            {
                return false;
            }

            for (int i = 0; i < campaign.Settlements.Count; i++)
            {
                if (campaign.Settlements[i].StringId == id)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
