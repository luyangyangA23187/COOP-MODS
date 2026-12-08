using System;
using System.Text;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace AffixLoot
{
    /// <summary>
    /// 把「编队里某个士兵自己装备/手里那面带词缀的旗」的 ItemModifier 交给 CoopBattleImmersion，
    /// 让插进这个编队的旗子自带词缀 —— 光环才有来源。
    /// 规则（用户 m05992 定）：从**这个编队的成员**装备里找，不拿玩家身上那面顶替；
    /// 一个编队只取第一面命中的，天然不叠加。
    ///
    /// 只看旗子本身带不带「编队光环」类词缀：战旗词缀是 ItemModifier 级，
    /// 原版战旗在 XML 里没有 modifier_group，只有我们掷过/附魔过的旗才带。
    ///
    /// 2026-12-06 17:39 实机：造旗一侧一条「旗子带词缀」都没有，但当时**没有任何证据**能分清是
    /// 「编队里没人带附魔旗」还是「带了但词缀认不出来」。所以每次解析都写一行扫描统计：
    /// `旗子注入扫描 编队=N 人数=… 旗=… 带词缀=… 样例=物品id/modifier → 注入/不注入`。
    /// </summary>
    internal static class BannerAffixSource
    {
        /// <summary>一次扫描的统计，日志里用来分清三种失败：编队里没旗、旗没词缀、词缀认不出来。</summary>
        private sealed class ScanStats
        {
            public int Units;
            public int Heroes;
            public int Banners;
            public int Affixed;
            public string HeroSample;
            public string Sample;
            public string Found;
            public string Source;
        }

        /// <summary>只用来保证「本地玩家装备」那行一局只写一次。</summary>
        private static Mission _diagMission;

        internal static void Install()
        {
            BannerAffixBridge.Resolver = Resolve;
        }

        private static string Resolve(Formation formation)
        {
            try
            {
                if (formation == null)
                {
                    return null;
                }

                LogPlayerDiagnosticsOnce();

                ScanStats stats = new ScanStats();
                formation.ApplyActionOnEachUnit(delegate(Agent unit)
                {
                    if (unit == null || !unit.IsActive())
                    {
                        return;
                    }
                    stats.Units++;
                    if (unit.Character != null && unit.Character.IsHero)
                    {
                        stats.Heroes++;
                        if (stats.HeroSample == null)
                        {
                            stats.HeroSample = unit.Name;
                        }
                    }
                    ScanAgent(unit, stats);
                });

                // 2026-12-06 17:50 用户口径：光环来源是「编队队长身上那面旗」（m05793），而队长多半是队伍里的 NPC 英雄。
                // 战场上 Agent 的装备未必能拿到（也可能扫描发生在装备下发之前），所以成员里没找到时再读一次
                // 队长英雄的战役侧 BattleEquipment —— 那份数据任何时候都在。
                if (stats.Found == null)
                {
                    stats.Found = ScanCaptainCampaign(formation, stats);
                    if (stats.Found != null)
                    {
                        stats.Source = "队长战役装备";
                    }
                }

                try
                {
                    Log.Info("[banner-affix] 旗子注入扫描 编队=" + formation.FormationIndex
                        + " 人数=" + stats.Units
                        + " 英雄=" + stats.Heroes
                        + (stats.HeroSample == null ? string.Empty : "(" + stats.HeroSample + ")")
                        + " 旗=" + stats.Banners
                        + " 带词缀=" + stats.Affixed
                        + " 样例=" + (stats.Sample == null ? "无" : stats.Sample)
                        + (stats.Found == null
                            ? " → 不注入"
                            : " → 注入 " + stats.Found + "（" + (stats.Source ?? "编队成员装备") + "）"));
                }
                catch (Exception)
                {
                    // 日志失败不影响返回值。
                }

                return stats.Found;
            }
            catch (Exception e)
            {
                Log.Warn("[banner-affix] 扫描编队成员旗子失败: " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// 17:46 实机：玩家所在编队扫描到「旗=0」，但没有任何证据能说清是「玩家没把附魔旗装进旗帜槽」
        /// 还是「装上了但战斗里拿不到」。所以一局写一次玩家自己的装备 + 玩家全队带词缀的旗。
        /// </summary>
        private static void LogPlayerDiagnosticsOnce()
        {
            Mission mission = Mission.Current;
            if (mission == null || ReferenceEquals(_diagMission, mission))
            {
                return;
            }
            _diagMission = mission;

            try
            {
                StringBuilder sb = new StringBuilder("[banner-affix] 玩家装备");
                Agent main = mission.MainAgent;
                if (main == null)
                {
                    sb.Append(" MainAgent=无");
                }
                else
                {
                    sb.Append(" agent=").Append(main.Index);
                    sb.Append(" 编队=").Append(main.Formation == null ? "无" : main.Formation.FormationIndex.ToString());
                    sb.Append(" spawn=").Append(DescribeSlots(main.SpawnEquipment));
                    sb.Append(" mission=").Append(DescribeMissionSlots(main.Equipment));
                }

                Hero hero = Hero.MainHero;
                if (hero != null)
                {
                    sb.Append(" 英雄战斗装备=").Append(DescribeSlots(hero.BattleEquipment));
                }
                Log.Info(sb.ToString());

                // 用户 m06662/m06667：词缀旗在队伍 NPC「若叶睦」「弦卷心」身上，他们是编队队长。
                // 所以每局把队伍里每个英雄的战斗装备原样打出来，能直接看到那面旗和它的词缀在不在。
                MobileParty party = MobileParty.MainParty;
                if (party != null && party.MemberRoster != null)
                {
                    TroopRoster roster = party.MemberRoster;
                    for (int i = 0; i < roster.Count; i++)
                    {
                        TroopRosterElement element = roster.GetElementCopyAtIndex(i);
                        CharacterObject character = element.Character;
                        Hero member = character == null ? null : character.HeroObject;
                        if (member == null)
                        {
                            continue;
                        }
                        Log.Info("[banner-affix] 队伍英雄 " + member.Name + " 战斗装备=" + DescribeSlots(member.BattleEquipment));
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("[banner-affix] 打印玩家装备失败: " + e.Message);
            }

            try
            {
                int banners = 0;
                int affixed = 0;
                string sample = null;
                Team team = mission.PlayerTeam;
                if (team != null)
                {
                    foreach (Agent agent in team.ActiveAgents)
                    {
                        if (agent == null || agent.IsMount)
                        {
                            continue;
                        }
                        CountBanners(agent.SpawnEquipment, ref banners, ref affixed, ref sample);
                        CountBanners(agent.Equipment, ref banners, ref affixed, ref sample);
                    }
                }
                Log.Info("[banner-affix] 玩家全队带旗 " + banners + " 面，带编队词缀 " + affixed + " 面"
                    + (sample == null ? string.Empty : "，样例=" + sample));
            }
            catch (Exception e)
            {
                Log.Warn("[banner-affix] 统计玩家全队旗子失败: " + e.Message);
            }
        }

        private static void CountBanners(Equipment equipment, ref int banners, ref int affixed, ref string sample)
        {
            if (equipment == null)
            {
                return;
            }
            for (int i = (int)EquipmentIndex.WeaponItemBeginSlot; i < (int)EquipmentIndex.NumAllWeaponSlots; i++)
            {
                EquipmentElement element = equipment[(EquipmentIndex)i];
                CountBanner(element.Item, element.ItemModifier, ref banners, ref affixed, ref sample);
            }
        }

        private static void CountBanners(MissionEquipment equipment, ref int banners, ref int affixed, ref string sample)
        {
            if (equipment == null)
            {
                return;
            }
            for (int i = 0; i < (int)EquipmentIndex.NumAllWeaponSlots; i++)
            {
                MissionWeapon weapon = equipment[(EquipmentIndex)i];
                if (weapon.IsEmpty)
                {
                    continue;
                }
                CountBanner(weapon.Item, weapon.ItemModifier, ref banners, ref affixed, ref sample);
            }
        }

        private static void CountBanner(ItemObject item, ItemModifier modifier, ref int banners, ref int affixed, ref string sample)
        {
            if (item == null || item.ItemType != ItemObject.ItemTypeEnum.Banner)
            {
                return;
            }
            banners++;
            if (string.IsNullOrEmpty(AffixedBannerModifier(item, modifier)))
            {
                return;
            }
            affixed++;
            if (sample == null)
            {
                sample = (item.StringId ?? "?") + "/" + (modifier == null ? "无modifier" : modifier.StringId);
            }
        }

        private static string DescribeSlots(Equipment equipment)
        {
            if (equipment == null)
            {
                return "无";
            }
            StringBuilder sb = new StringBuilder("[");
            for (int i = (int)EquipmentIndex.WeaponItemBeginSlot; i < (int)EquipmentIndex.NumAllWeaponSlots; i++)
            {
                EquipmentElement element = equipment[(EquipmentIndex)i];
                if (element.Item == null)
                {
                    continue;
                }
                if (sb.Length > 1)
                {
                    sb.Append("; ");
                }
                sb.Append(i).Append(':').Append(element.Item.StringId ?? "?");
                sb.Append('/').Append(element.ItemModifier == null ? "无modifier" : element.ItemModifier.StringId);
                if (element.Item.ItemType == ItemObject.ItemTypeEnum.Banner)
                {
                    sb.Append("(旗)");
                }
            }
            return sb.Append(']').ToString();
        }

        private static string DescribeMissionSlots(MissionEquipment equipment)
        {
            if (equipment == null)
            {
                return "无";
            }
            StringBuilder sb = new StringBuilder("[");
            for (int i = 0; i < (int)EquipmentIndex.NumAllWeaponSlots; i++)
            {
                MissionWeapon weapon = equipment[(EquipmentIndex)i];
                if (weapon.IsEmpty || weapon.Item == null)
                {
                    continue;
                }
                if (sb.Length > 1)
                {
                    sb.Append("; ");
                }
                sb.Append(i).Append(':').Append(weapon.Item.StringId ?? "?");
                sb.Append('/').Append(weapon.ItemModifier == null ? "无modifier" : weapon.ItemModifier.StringId);
                if (weapon.Item.ItemType == ItemObject.ItemTypeEnum.Banner)
                {
                    sb.Append("(旗)");
                }
            }
            return sb.Append(']').ToString();
        }

        /// <summary>队长是英雄时，直接读战役侧的 BattleEquipment。</summary>
        private static string ScanCaptainCampaign(Formation formation, ScanStats stats)
        {
            try
            {
                Agent captain = formation.Captain;
                if (captain == null || captain.Character == null || !captain.Character.IsHero)
                {
                    return null;
                }
                CharacterObject character = captain.Character as CharacterObject;
                Hero hero = character == null ? null : character.HeroObject;
                if (hero == null)
                {
                    return null;
                }
                return ScanEquipment(hero.BattleEquipment, stats);
            }
            catch (Exception e)
            {
                Log.Warn("[banner-affix] 读队长战役装备失败: " + e.Message);
                return null;
            }
        }

        /// <summary>先看生成时带的装备，再看手上（造旗那一刻旗还没插到手里，只能靠前者）。</summary>
        private static void ScanAgent(Agent agent, ScanStats stats)
        {
            if (stats.Found == null)
            {
                stats.Found = ScanEquipment(agent.SpawnEquipment, stats);
            }
            if (stats.Found == null)
            {
                stats.Found = ScanMissionEquipment(agent.Equipment, stats);
            }

            // 2026-12-06 17:50 实机：玩家编队里那些 NPC 英雄（若叶睦 / 弦卷心）确实装备了带词缀的旗，
            // 但战场 Agent 的装备里一面都没有 —— 说明英雄 Agent 的装备未必等于战役侧那份。
            // 所以英雄单位再读一次战役侧 BattleEquipment，数据任何时候都在。
            if (stats.Found == null && agent.Character != null && agent.Character.IsHero)
            {
                CharacterObject character = agent.Character as CharacterObject;
                Hero hero = character == null ? null : character.HeroObject;
                if (hero != null)
                {
                    stats.Found = ScanEquipment(hero.BattleEquipment, stats);
                    if (stats.Found != null)
                    {
                        stats.Source = "队内英雄战役装备";
                    }
                }
            }
        }

        private static string ScanEquipment(Equipment equipment, ScanStats stats)
        {
            if (equipment == null)
            {
                return null;
            }

            for (int i = (int)EquipmentIndex.WeaponItemBeginSlot; i < (int)EquipmentIndex.NumAllWeaponSlots; i++)
            {
                EquipmentElement element = equipment[(EquipmentIndex)i];
                string id = Inspect(element.Item, element.ItemModifier, stats);
                if (!string.IsNullOrEmpty(id))
                {
                    return id;
                }
            }
            return null;
        }

        private static string ScanMissionEquipment(MissionEquipment equipment, ScanStats stats)
        {
            if (equipment == null)
            {
                return null;
            }

            // MissionEquipment 只有 5 个武器槽（反编译 MissionEquipment.cs:147），12 槽的 NumEquipmentSetSlots 会越界。
            for (int i = 0; i < (int)EquipmentIndex.NumAllWeaponSlots; i++)
            {
                MissionWeapon weapon = equipment[(EquipmentIndex)i];
                if (weapon.IsEmpty)
                {
                    continue;
                }
                string id = Inspect(weapon.Item, weapon.ItemModifier, stats);
                if (!string.IsNullOrEmpty(id))
                {
                    return id;
                }
            }
            return null;
        }

        /// <summary>统计 + 判定：是旗就算一面，带得动光环的词缀才返回。</summary>
        private static string Inspect(ItemObject item, ItemModifier modifier, ScanStats stats)
        {
            if (item == null || item.ItemType != ItemObject.ItemTypeEnum.Banner)
            {
                return null;
            }

            stats.Banners++;
            string modifierId = null;
            try
            {
                modifierId = modifier == null ? null : modifier.StringId;
            }
            catch (Exception)
            {
                modifierId = null;
            }

            if (stats.Sample == null)
            {
                stats.Sample = (item.StringId ?? "?") + "/" + (string.IsNullOrEmpty(modifierId) ? "无modifier" : modifierId);
            }

            string affixed = AffixedBannerModifier(item, modifier);
            if (!string.IsNullOrEmpty(affixed))
            {
                stats.Affixed++;
            }
            return affixed;
        }

        /// <summary>是旗子、而且带得动光环的词缀，才认。</summary>
        internal static string AffixedBannerModifier(EquipmentElement element)
        {
            return AffixedBannerModifier(element.Item, element.ItemModifier);
        }

        private static string AffixedBannerModifier(ItemObject item, ItemModifier modifier)
        {
            if (item == null || item.ItemType != ItemObject.ItemTypeEnum.Banner)
            {
                return null;
            }
            if (modifier == null || string.IsNullOrEmpty(modifier.StringId))
            {
                return null;
            }

            System.Collections.Generic.List<AffixDefinition> defs;
            RarityTier rarity;
            if (!AffixCatalog.TryIdentifyAll(modifier, out defs, out rarity) || defs == null || defs.Count == 0)
            {
                return null;
            }

            for (int i = 0; i < defs.Count; i++)
            {
                if (defs[i] != null && !defs[i].Formation.IsEmpty)
                {
                    return modifier.StringId;
                }
            }
            return null;
        }
    }
}
