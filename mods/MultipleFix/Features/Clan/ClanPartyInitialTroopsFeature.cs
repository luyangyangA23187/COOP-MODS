using System;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace MultipleFix
{
    /// <summary>原版玩家家族走 InitializeMobilePartyAtPosition，不读 DefaultPartyTemplate；其他家族走 InitializeMobilePartyAroundPosition。
    /// 接管后必须保持英雄、粮食与进城目标的原版顺序，并复用原版初始化模型。</summary>
    internal sealed class ClanPartyInitialTroopsFeature : ModFeature
    {
        private static bool _installed;

        public override string Id
        {
            get { return "clan_party_initial_troops"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            return cfg != null && cfg.ClanPartyInitialTroops;
        }

        public override bool TryEnable()
        {
            if (_installed)
            {
                return true;
            }

            try
            {
                MethodInfo target = CoopReflect.Method(
                    typeof(LordPartyComponent.InitializationArgs), "InitializeLordPartyProperties");
                if (target == null)
                {
                    Log.Error("[clan-initial-troops] 找不到 LordPartyComponent.InitializationArgs.InitializeLordPartyProperties");
                    return false;
                }

                HarmonyHandle handle = HarmonyHost.Create("MultipleFix.ClanPartyInitialTroops");
                if (handle == null)
                {
                    Log.Warn("[clan-initial-troops] 0Harmony 不可用，跳过");
                    return false;
                }

                MethodInfo prefix = CoopReflect.Method(typeof(ClanPartyInitialTroopsFeature), "Prefix");
                if (!handle.Patch(target, prefix, null))
                {
                    Log.Error("[clan-initial-troops] 补丁安装失败: " + target.DeclaringType.FullName + "." + target.Name);
                    return false;
                }

                _installed = true;
                Log.Info("[clan-initial-troops] 补丁已安装：玩家家族新建 AI 部队使用原版初始兵种模板");
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[clan-initial-troops] 启用失败: " + e);
                return false;
            }
        }

        private static bool Prefix(
            LordPartyComponent.InitializationArgs __instance,
            MobileParty mobileParty,
            Hero owner)
        {
            PartyTemplateObject template;
            try
            {
                // 战役创建由服务端权威执行；客户端仍跑原版初始化，等 Coop 同步服务端 roster。
                if (!Env.IsServer || __instance == null || mobileParty == null || owner == null
                    || owner.Clan == null || owner.CharacterObject == null)
                {
                    return true;
                }

                PlayerKind heroKind = PlayerProbe.Of(owner);
                PlayerKind clanKind = PlayerProbe.Of(owner.Clan);
                template = owner.Clan.IsRebelClan
                    ? (owner.Clan.Culture == null ? null : owner.Clan.Culture.RebelsPartyTemplate)
                    : owner.Clan.DefaultPartyTemplate;

                if (!ShouldUseTemplate(
                        mobileParty == MobileParty.MainParty, heroKind, clanKind, template != null))
                {
                    if (clanKind == PlayerKind.Unknown && heroKind == PlayerKind.NotPlayer
                        && mobileParty != MobileParty.MainParty)
                    {
                        Log.Info("[clan-initial-troops] 新建部队的家族身份未知（Coop 可能还没就绪），保持原版：家族="
                            + owner.Clan.Name + "(" + owner.Clan.StringId + ")");
                    }

                    return true;
                }
            }
            catch (Exception e)
            {
                // 身份或模板不明确时保留原版行为，绝不把未知 NPC 当成玩家家族。
                Log.Error("[clan-initial-troops] 初始化前检查失败，保留原版: " + e);
                return true;
            }

            try
            {
                mobileParty.AddElementToMemberRoster(owner.CharacterObject, 1, insertAtFront: true);
                mobileParty.InitializeMobilePartyAroundPosition(
                    template, __instance.Position, __instance.SpawnRadius);
                AddEliteTroops(mobileParty);
                mobileParty.ItemRoster.Add(new ItemRosterElement(
                    DefaultItems.Grain, MBRandom.RandomInt(15, 30)));

                if (__instance.SpawnSettlement != null)
                {
                    MobileParty.NavigationType navigationType = !mobileParty.IsCurrentlyAtSea
                        ? MobileParty.NavigationType.Default
                        : MobileParty.NavigationType.Naval;
                    mobileParty.SetMoveGoToSettlement(
                        __instance.SpawnSettlement, navigationType, mobileParty.IsCurrentlyAtSea);
                }

                Log.Info("[clan-initial-troops] " + owner.Name + " 的新部队已按 AI 规则初始化：模板="
                    + template.StringId + "，总人数=" + mobileParty.MemberRoster.TotalManCount);
            }
            catch (Exception e)
            {
                // 已开始初始化就不能再执行一次原方法，否则会重复加入英雄或重建 roster。
                Log.Error("[clan-initial-troops] 模板初始化中断，不重复执行原版初始化: " + e);
            }

            return false;
        }

        private static void AddEliteTroops(MobileParty party)
        {
            Config cfg = MultipleFixSubModule.Cfg;
            int count = cfg == null ? 0 : cfg.ClanPartyEliteTroops;
            if (count <= 0)
            {
                return;
            }

            CharacterObject troop = PickRandomTierSixTroop();
            if (troop == null)
            {
                Log.Warn("[clan-initial-troops] 找不到可用的六阶兵，跳过精锐补充");
                return;
            }

            party.MemberRoster.AddToCounts(troop, count);
            Log.Info("[clan-initial-troops] 已加入六阶精锐：" + troop.Name + "(" + troop.StringId
                + "，Tier=" + troop.Tier + "，文化=" + (troop.Culture == null ? "?" : troop.Culture.StringId)
                + ")，数量=" + count);
        }

        private static readonly List<CharacterObject> TierSixTroops = new List<CharacterObject>();

        internal static void ResetSession()
        {
            TierSixTroops.Clear();
        }

        private static CharacterObject PickRandomTierSixTroop()
        {
            if (TierSixTroops.Count == 0)
            {
                try
                {
                    foreach (CharacterObject candidate in CharacterObject.All)
                    {
                        if (candidate == null || candidate.IsHero || !candidate.IsSoldier
                            || candidate.IsObsolete || candidate.Tier != 6 || candidate.Culture == null)
                        {
                            continue;
                        }

                        TierSixTroops.Add(candidate);
                    }
                }
                catch (Exception e)
                {
                    Log.Error("[clan-initial-troops] 枚举六阶兵失败: " + e);
                    return null;
                }
            }

            if (TierSixTroops.Count == 0)
            {
                return null;
            }

            // 先随机文化再随机该文化的一种六阶兵，避免各文化兵种数量不同导致概率偏斜。
            string cultureId = TierSixTroops[MBRandom.RandomInt(0, TierSixTroops.Count)].Culture.StringId;
            List<CharacterObject> sameCulture = new List<CharacterObject>();
            foreach (CharacterObject candidate in TierSixTroops)
            {
                if (candidate.Culture.StringId == cultureId)
                {
                    sameCulture.Add(candidate);
                }
            }

            return sameCulture[MBRandom.RandomInt(0, sameCulture.Count)];
        }

        internal static bool ShouldUseTemplate(
            bool isMainParty,
            PlayerKind heroKind,
            PlayerKind clanKind,
            bool hasTemplate)
        {
            return !isMainParty
                && heroKind == PlayerKind.NotPlayer
                && clanKind == PlayerKind.Player
                && hasTemplate;
        }
    }
}
