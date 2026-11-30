using System;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace MultipleFix
{
    /// <summary>
    /// NPC 不能征召玩家家族部队：AI 领主创建军团时，不把玩家家族的部队拉进去。
    ///
    /// 原版 `AiPartyThinkBehavior` 决定组军团后走
    /// `Kingdom.CreateArmy(leader, target, type, PossibleArmyMembersUponArmyCreation)` →
    /// `Army.Gather(..., partiesToCallToArmy)`，Gather 里对名单里每支队伍执行
    /// `item.Army = this`（Army.cs:631-644）。也就是说 AI 国王/领主建军团时可以直接
    /// 把玩家家族的部队征召走，联机里等于玩家的家族部队被 NPC 扣住。
    ///
    /// 这里在 Gather 之前把「玩家家族」的队伍从名单里剔掉（就地 Removed，原方法照跑）。
    /// 玩家自己建军团走的是 `ArmyManagementVM`（不传名单、自己 `Party.Army = ...`），
    /// 玩家主动加入 NPC 军团走 `GameMenuOverlay`，都不经过这条路径，不受影响。
    /// </summary>
    internal sealed class NpcNoConscriptPlayerPartiesFeature : ModFeature
    {
        private static bool _installed;

        public override string Id
        {
            get { return "npc_no_conscript_player_parties"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            return cfg != null && cfg.NpcNoConscriptPlayerParties;
        }

        public override bool TryEnable()
        {
            if (_installed)
            {
                return true;
            }

            try
            {
                MethodInfo target = FindGatherMethod();
                if (target == null)
                {
                    Log.Error("[no-npc-conscript] 找不到 Army.Gather(Settlement, MBReadOnlyList<MobileParty>)（游戏版本变了？）");
                    return false;
                }

                HarmonyHandle handle = HarmonyHost.Create("MultipleFix.NoNpcConscript");
                if (handle == null)
                {
                    Log.Warn("[no-npc-conscript] 0Harmony 不可用，跳过");
                    return false;
                }

                MethodInfo prefix = CoopReflect.Method(typeof(NpcNoConscriptPlayerPartiesFeature), "Prefix");

                if (!handle.Patch(target, prefix, null))
                {
                    Log.Error("[no-npc-conscript] 补丁安装失败: Army.Gather");
                    return false;
                }

                _installed = true;
                Log.Info("[no-npc-conscript] 补丁已安装: Army.Gather");
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[no-npc-conscript] 启用失败: " + e);
                return false;
            }
        }

        /// <summary>
        /// 按形状找 Gather：原版签名是 `Gather(Settlement, MBReadOnlyList&lt;MobileParty&gt; = null)`，
        /// 第二个参数是可选参数，不同版本可能有重载，所以按「参数个数 2、第一个是 Settlement」找。
        /// </summary>
        private static MethodInfo FindGatherMethod()
        {
            foreach (MethodInfo method in typeof(Army).GetMethods(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (!string.Equals(method.Name, "Gather", StringComparison.Ordinal))
                {
                    continue;
                }

                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length != 2)
                {
                    continue;
                }
                if (parameters[0].ParameterType != typeof(Settlement))
                {
                    continue;
                }

                return method;
            }

            return null;
        }

        /// <summary>
        /// Harmony prefix。`__instance` 是军团，`__args[1]` 是待征召名单
        /// （MBReadOnlyList&lt;MobileParty&gt;，本质是 List，可以就地删）。
        /// 返回 true 让原版继续跑（名单已经被我们改小）。
        /// </summary>
        private static bool Prefix(Army __instance, object[] __args)
        {
            try
            {
                if (__instance == null || __args == null || __args.Length < 2)
                {
                    return true;
                }

                IList<MobileParty> partiesToCall = __args[1] as IList<MobileParty>;
                if (partiesToCall == null || partiesToCall.Count == 0)
                {
                    return true;
                }

                MobileParty leaderParty = __instance.LeaderParty;
                if (leaderParty == null)
                {
                    return true;
                }

                // 玩家自己建的军团：名单里就是玩家自己挑的部队，不拦
                if (CoopPlayerClan.IsPlayerClanParty(leaderParty))
                {
                    return true;
                }

                int removed = RemovePlayerClanParties(partiesToCall);

                if (removed > 0)
                {
                    Log.Info("[no-npc-conscript] NPC 军团（" + DescribeParty(leaderParty) + "）征召时剔除 "
                        + removed + " 支玩家家族部队");
                }

                return true;
            }
            catch (Exception e)
            {
                Log.Error("[no-npc-conscript] prefix 异常: " + e);
                return true;
            }
        }

        /// <summary>
        /// 把玩家家族的队伍从征召名单里剔掉，返回剔除数量。
        /// 单独拆出来是为了自检能直接验证过滤逻辑（不需要真的造一个军团）。
        /// </summary>
        internal static int RemovePlayerClanParties(IList<MobileParty> parties)
        {
            if (parties == null || parties.Count == 0)
            {
                return 0;
            }

            int removed = 0;
            for (int i = parties.Count - 1; i >= 0; i--)
            {
                MobileParty party = parties[i];
                if (party == null || !CoopPlayerClan.IsPlayerClanParty(party))
                {
                    continue;
                }

                parties.RemoveAt(i);
                removed++;
                Log.Debug("[no-npc-conscript] 从 NPC 军团的征召名单剔除: " + DescribeParty(party));
            }

            return removed;
        }

        private static string DescribeParty(MobileParty party)
        {
            try
            {
                if (party == null)
                {
                    return "<null>";
                }
                if (party.LeaderHero != null)
                {
                    return party.LeaderHero.Name.ToString();
                }
                return party.StringId;
            }
            catch
            {
                return "<err>";
            }
        }
    }
}
