using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Library;
using CoopBridge;

namespace AffixLoot.Models
{
    /// <summary>
    /// Coop 的 MapEventResultsInterface 仍调用 BattleRewardModel，因此改 Model 对单机和联机都生效。
    /// 每尸件数由 BattleLootCountPatch 单独设置，不能与分配权重混用。
    /// </summary>
    public sealed class AffixBattleRewardModel : DefaultBattleRewardModel
    {
        private static Config Cfg
        {
            get { return AffixLootSubModule.Cfg; }
        }

        /// <summary>
        /// 联机服务端 MapEventParty.ContributionToBattle 常为 0，会剔除玩家；缺席时必须按部队人数补权重并归一化。
        /// 份额合计 1，不在此处放大件数。
        /// </summary>
        public override MBReadOnlyList<KeyValuePair<MapEventParty, float>> GetLootCasualtyChances(
            MBReadOnlyList<MapEventParty> winnerParties, PartyBase defeatedParty)
        {
            MBReadOnlyList<KeyValuePair<MapEventParty, float>> baseList =
                base.GetLootCasualtyChances(winnerParties, defeatedParty);

            try
            {
                Config cfg = Cfg;
                if (cfg == null || winnerParties == null || winnerParties.Count == 0)
                {
                    return baseList;
                }

                // 聚落（城镇/村庄）原版就不按尸体给战利品，不要插一脚
                if (defeatedParty != null && defeatedParty.IsSettlement)
                {
                    return baseList;
                }

                MBList<KeyValuePair<MapEventParty, float>> working =
                    new MBList<KeyValuePair<MapEventParty, float>>();
                bool playerPresent = false;
                if (baseList != null)
                {
                    for (int i = 0; i < baseList.Count; i++)
                    {
                        working.Add(baseList[i]);
                        if (PlayerScope.IsPlayerParty(baseList[i].Key.Party))
                        {
                            playerPresent = true;
                        }
                    }
                }

                if (!playerPresent && cfg.LootRestorePlayerShare)
                {
                    float playerWeight = 0f;
                    for (int i = 0; i < winnerParties.Count; i++)
                    {
                        MapEventParty winner = winnerParties[i];
                        if (winner == null || !PlayerScope.IsPlayerParty(winner.Party))
                        {
                            continue;
                        }

                        float weight = 1f;
                        try
                        {
                            weight = Math.Max(1, winner.Party.MemberRoster.TotalManCount);
                            // 这条补全分支绕过了原版 GetLootItemChancesForWinnerParties，不补的话联机下流氓习气加成会凭空消失。
                            weight *= RogueryMultiplier(winner.Party, defeatedParty);
                        }
                        catch
                        {
                            // ignore
                        }
                        working.Add(new KeyValuePair<MapEventParty, float>(winner, weight));
                        playerWeight += weight;
                    }

                    if (playerWeight > 0f)
                    {
                        Log.Info("[loot] 玩家队伍不在贡献名单里（服务端 ContributionToBattle=0），"
                            + "按人数补了战利品份额: 玩家权重 " + playerWeight
                            + "，胜方队伍 " + working.Count + " 支");
                    }
                }

                NormalizeWeights(working);
                return working;
            }
            catch (Exception e)
            {
                Log.Debug("[model] loot casualty chances: " + e.Message);
                return baseList;
            }
        }

        internal static void NormalizeWeights(MBList<KeyValuePair<MapEventParty, float>> weights)
        {
            if (weights == null || weights.Count == 0)
            {
                return;
            }

            double total = 0.0;
            for (int i = 0; i < weights.Count; i++)
            {
                float value = weights[i].Value;
                if (value <= 0f || float.IsNaN(value) || float.IsInfinity(value))
                {
                    weights[i] = new KeyValuePair<MapEventParty, float>(weights[i].Key, 0f);
                    continue;
                }
                total += value;
            }

            if (total <= 0.0 || double.IsNaN(total) || double.IsInfinity(total))
            {
                return;
            }

            for (int i = 0; i < weights.Count; i++)
            {
                weights[i] = new KeyValuePair<MapEventParty, float>(weights[i].Key, (float)(weights[i].Value / total));
            }
        }

        /// <summary>
        /// 复刻原版 GetLootItemChancesForWinnerParties 对份额的加成：RogueryLootBonus、RogueExtraordinaire 史诗特长、KnowHow（打商队/村民时 ×(1+特长值)）。
        /// 只用在"玩家不在贡献名单、按人数补份额"的分支（那条绕过了原版方法）；任何一步读失败都退回 1.0。
        /// </summary>
        private static float RogueryMultiplier(PartyBase party, PartyBase defeatedParty)
        {
            if (party == null)
            {
                return 1f;
            }

            try
            {
                MobileParty mobile = party.MobileParty;
                if (mobile == null || mobile.IsGarrison || mobile.IsMilitia)
                {
                    // 驻军/民兵在原版里也不参与战利品分配
                    return 1f;
                }

                ExplainedNumber explained = new ExplainedNumber(1f);
                SkillHelper.AddSkillBonusForParty(DefaultSkillEffects.RogueryLootBonus, mobile, ref explained);

                Hero leader = party.LeaderHero;
                if (leader != null && leader.GetPerkValue(DefaultPerks.Roguery.RogueExtraordinaire))
                {
                    PerkHelper.AddEpicPerkBonusForCharacter(
                        DefaultPerks.Roguery.RogueExtraordinaire,
                        leader.CharacterObject,
                        DefaultSkills.Roguery,
                        true,
                        ref explained,
                        Campaign.Current.Models.CharacterDevelopmentModel.MinSkillRequiredForEpicPerkBonus);
                }

                float result = explained.ResultNumber;

                if (mobile.HasPerk(DefaultPerks.Roguery.KnowHow)
                    && defeatedParty != null
                    && defeatedParty.MobileParty != null
                    && (defeatedParty.MobileParty.IsCaravan || defeatedParty.MobileParty.IsVillager))
                {
                    result *= 1f + DefaultPerks.Roguery.KnowHow.PrimaryBonus;
                }

                if (result <= 0f)
                {
                    return 1f;
                }

                Log.Debug("[loot] 流氓习气份额系数 = " + result.ToString("0.###", CultureInfo.InvariantCulture)
                    + "（" + mobile.Name + "）");
                return result;
            }
            catch (Exception e)
            {
                Log.Debug("[loot] 读取流氓习气加成失败: " + e.Message);
                return 1f;
            }
        }

        /// <summary>返回空 EquipmentElement 会让原版调用方跳过这件战利品。</summary>
        public override EquipmentElement GetLootedItemFromTroop(CharacterObject character, float targetValue)
        {
            EquipmentElement result = base.GetLootedItemFromTroop(character, targetValue);
            try
            {
                Config cfg = Cfg;
                if (cfg != null && cfg.LootValueCap > 0 && result.Item != null)
                {
                    int value = result.Item.Value;
                    if (value > cfg.LootValueCap)
                    {
                        return EquipmentElement.Invalid;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] looted item: " + e.Message);
            }
            return result;
        }

        public override float GetExpectedLootedItemValueFromCasualty(Hero winnerPartyLeaderHero, CharacterObject casualtyCharacter)
        {
            float result = base.GetExpectedLootedItemValueFromCasualty(winnerPartyLeaderHero, casualtyCharacter);
            try
            {
                CampaignBonus bonus = ModelMath.Bonus(winnerPartyLeaderHero);
                if (bonus != null && bonus.LootQuantity > 0f)
                {
                    float before = result;
                    result *= 1f + bonus.LootQuantity;
                    AffixDiag.Sample("lootq:" + (winnerPartyLeaderHero == null ? "?" : winnerPartyLeaderHero.StringId),
                        "[model] 战利品数量 " + before.ToString("0.#", CultureInfo.InvariantCulture)
                        + " → " + result.ToString("0.#", CultureInfo.InvariantCulture)
                        + "（词缀 +" + (bonus.LootQuantity * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%）");
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] expected loot value: " + e.Message);
            }
            return result;
        }

        public override ExplainedNumber CalculateRenownGain(PartyBase winnerParty, float renownValueOfBattleForWinnerSide,
            float contributionShareOfWinnerParty, float renownMultiplierForWinnerSide, bool includeDescriptions)
        {
            ExplainedNumber result = base.CalculateRenownGain(winnerParty, renownValueOfBattleForWinnerSide,
                contributionShareOfWinnerParty, renownMultiplierForWinnerSide, includeDescriptions);
            try
            {
                CampaignBonus bonus = ModelMath.Bonus(winnerParty);
                if (bonus != null && bonus.Renown > 0f)
                {
                    ModelMath.Scale(ref result, bonus.Renown);
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] renown: " + e.Message);
            }
            return result;
        }

        public override ExplainedNumber CalculateInfluenceGain(PartyBase winnerParty, float influenceValueOfBattleForWinnerSide,
            float contributionShareOfWinnerParty, float influenceMultiplierForWinnerSide, bool includeDescriptions)
        {
            ExplainedNumber result = base.CalculateInfluenceGain(winnerParty, influenceValueOfBattleForWinnerSide,
                contributionShareOfWinnerParty, influenceMultiplierForWinnerSide, includeDescriptions);
            try
            {
                CampaignBonus bonus = ModelMath.Bonus(winnerParty);
                if (bonus != null && bonus.Influence > 0f)
                {
                    ModelMath.Scale(ref result, bonus.Influence);
                }
            }
            catch (Exception e)
            {
                Log.Debug("[model] influence: " + e.Message);
            }
            return result;
        }

        /// <summary>原版口径为 min(金币 × 5%, 10000)。</summary>
        public override int CalculateGoldLossAfterDefeat(Hero partyLeaderHero)
        {
            int baseValue = base.CalculateGoldLossAfterDefeat(partyLeaderHero);
            try
            {
                Config cfg = Cfg;
                if (cfg == null || cfg.DefeatGoldRatio <= 0f || partyLeaderHero == null)
                {
                    return baseValue;
                }

                int gold = partyLeaderHero.Gold;
                int loss = (int)Math.Min((float)gold * cfg.DefeatGoldRatio, int.MaxValue);
                if (cfg.DefeatGoldCap > 0)
                {
                    loss = Math.Min(loss, cfg.DefeatGoldCap);
                }
                return Math.Max(0, loss);
            }
            catch (Exception e)
            {
                Log.Debug("[model] defeat gold: " + e.Message);
                return baseValue;
            }
        }
    }

    internal static class BattleLootCountPatch
    {
        private const string CoopResultsType = "GameInterface.Services.MapEvents.Interfaces.MapEventResultsInterface";

        internal static void Install(HarmonyHandle harmony)
        {
            if (harmony == null)
            {
                return;
            }

            int installed = Patch(harmony, typeof(MapEvent));
            Type coopResults = CoopReflect.FindType(CoopResultsType, "GameInterface");
            if (coopResults != null)
            {
                installed += Patch(harmony, coopResults);
            }

            if (installed == 0)
            {
                Log.Warn("[loot] 每尸件数入口未挂上，战利品权重仍保持归一化");
            }
            else
            {
                Log.Info("[loot] 每尸件数入口已挂 " + installed + " 个（选择权重与件数分离）");
            }
        }

        private static int Patch(HarmonyHandle harmony, Type owner)
        {
            try
            {
                MethodInfo target = owner.GetMethod("LootCasualtyCharacter",
                    BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new[] { typeof(CharacterObject), typeof(MapEventParty), typeof(MapEventParty), typeof(float), typeof(int), typeof(ItemRoster) },
                    null);
                MethodInfo prefix = typeof(BattleLootCountPatch).GetMethod("Prefix", BindingFlags.Static | BindingFlags.Public);
                if (target != null && prefix != null && harmony.Patch(target, prefix: prefix))
                {
                    return 1;
                }
                Log.Warn("[loot] 找不到每尸件数入口: " + owner.FullName + ".LootCasualtyCharacter");
            }
            catch (Exception e)
            {
                Log.Warn("[loot] 每尸件数补丁失败: " + owner.FullName + " :: " + e.Message);
            }
            return 0;
        }

        public static void Prefix(ref int maxLootedItemsPerBodyForMainParty)
        {
            maxLootedItemsPerBodyForMainParty = ResolveCount(maxLootedItemsPerBodyForMainParty);
        }

        internal static int ResolveCount(int original)
        {
            if (original == int.MinValue)
            {
                return original;
            }
            Config cfg = AffixLootSubModule.Cfg;
            return Math.Max(1, cfg == null ? 1 : cfg.LootPerBodyMax);
        }
    }
}
