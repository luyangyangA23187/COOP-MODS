using System;
using System.Collections.Generic;
using System.Globalization;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using CoopBridge;

namespace AffixLoot.Models
{
    /// <summary>
    /// 战斗结算：战利品数量/品质、声望、影响力、战败掉钱，以及"真实战利品"的三条规则。
    ///
    /// 为什么改 Model 而不是挂补丁：Coop 把原版 MapEvent 的战利品结算整段重写进了
    /// MapEventResultsInterface，但它仍然调用 Campaign.Current.Models.BattleRewardModel
    /// 的这几个方法（GetLootCasualtyChances / GetLootedItemFromTroop / CalculateRenownGain …）。
    /// 所以覆盖 Model 在单机和联机下都生效，零 Harmony，也不会跟别的战利品 mod 抢补丁点。
    /// </summary>
    public sealed class AffixBattleRewardModel : DefaultBattleRewardModel
    {
        private static Config Cfg
        {
            get { return AffixLootSubModule.Cfg; }
        }

        /// <summary>
        /// 战利品份额。原版返回值是"这次尸体掉落归谁的占比"（合计 1），
        /// Coop 用它算每具尸体给几件（RoundRandomized(占比)）。
        ///
        /// 这里修一个联机下的坑：玩家真打的仗，服务端的 MapEventParty.ContributionToBattle
        /// 常常还是 0（战斗在客户端跑，贡献没同步回服务端），原版就会把玩家从名单里剔掉，
        /// Coop 的 .Find(...) 拿到默认值 0 → 每具尸体 0 件 → 玩家赢了也一件战利品都没有。
        /// 所以：玩家队伍不在名单里时，按部队人数补一份权重再归一化。
        /// 关掉 loot_restore_player_share 就回到原版口径（联机下大概率还是空手）。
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
                            // 原版在 GetLootItemChancesForWinnerParties 里会给份额乘上流氓习气相关的系数，
                            // 但我们这条补全分支绕过了那个方法，不补的话联机下这份加成会凭空消失。
                            weight *= RogueryMultiplier(winner.Party, defeatedParty);
                        }
                        catch
                        {
                            // 拿不到人数就用 1
                        }
                        working.Add(new KeyValuePair<MapEventParty, float>(winner, weight));
                        playerWeight += weight;
                    }

                    if (playerWeight > 0f)
                    {
                        float sum = 0f;
                        for (int i = 0; i < working.Count; i++)
                        {
                            sum += working[i].Value;
                        }
                        if (sum > 0f)
                        {
                            for (int i = 0; i < working.Count; i++)
                            {
                                working[i] = new KeyValuePair<MapEventParty, float>(
                                    working[i].Key, working[i].Value / sum);
                            }
                            Log.Info("[loot] 玩家队伍不在贡献名单里（服务端 ContributionToBattle=0），"
                                + "按人数补了战利品份额: 玩家权重 " + playerWeight + " / 总权重 " + sum
                                + "，胜方队伍 " + working.Count + " 支");
                        }
                    }
                }

                // 每具尸体的期望件数。原版口径是"所有队伍合计 1 件/具"，这里整体放大。
                float perBody = Math.Max(1, cfg.LootPerBodyMax);
                if (perBody > 1f)
                {
                    for (int i = 0; i < working.Count; i++)
                    {
                        working[i] = new KeyValuePair<MapEventParty, float>(
                            working[i].Key, working[i].Value * perBody);
                    }
                }

                // 至少 1 件护栏（loot_restore_player_share 关掉就回到原版口径）。
                //
                // Coop 的 LootDefeatedPartyCasualties 把玩家那一项的值当"每具尸体给几件"：
                //     playerLootFactors[playerParty] = chances.Find(x => x.Key == playerParty).Value;
                //     MBRandom.RoundRandomized(playerLootFactors[lootReceiver])
                // 归一化之后玩家的占比往往 < 0.5（5 人打 1 支 AI 军队时约 0.2），
                // RoundRandomized(0.2) 恒为 0 → 玩家赢了也一件都拿不到。所以玩家份额保底 1 件。
                if (cfg.LootRestorePlayerShare && working.Count > 0)
                {
                    int clamped = 0;
                    for (int i = 0; i < working.Count; i++)
                    {
                        MapEventParty party = working[i].Key;
                        if (party == null || !PlayerScope.IsPlayerParty(party.Party))
                        {
                            continue;
                        }

                        if (working[i].Value < 1f)
                        {
                            clamped++;
                            working[i] = new KeyValuePair<MapEventParty, float>(party, 1f);
                        }
                    }

                    if (clamped > 0)
                    {
                        Log.Info("[loot] 玩家份额保底 1 件/具: " + clamped + " 支玩家队伍（归一化后不足 1，"
                            + "Coop 的 RoundRandomized 会取整成 0）");
                    }
                }

                return working;
            }
            catch (Exception e)
            {
                Log.Debug("[model] loot casualty chances: " + e.Message);
                return baseList;
            }
        }

        /// <summary>
        /// 复刻原版 `GetLootItemChancesForWinnerParties` 里对"份额"的那几个加成：
        ///   · 流氓习气技能本身（`RogueryLootBonus`，每点 +0.25%）
        ///   · `RogueExtraordinaire` 史诗特长
        ///   · `KnowHow` 特长（打商队/村民时再 ×(1+特长值)）
        ///
        /// 只用在"玩家不在贡献名单、我们按人数补份额"那条分支上：那条分支绕过了原版方法，
        /// 不补的话联机下这份加成会凭空消失（单人/原版路径不受影响，走的是原版代码）。
        /// 任何一步读失败都退回 1.0，绝不因为技能读取把战利品结算搞坏。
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

        /// <summary>单件战利品价值上限：超过就直接不给（返回空元素，调用方会跳过）。</summary>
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

        /// <summary>"战利品数量"词缀：抬高每具尸体的期望战利品价值。</summary>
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

        /// <summary>战败掉钱：比例与上限可配（原版是 min(金币*5%, 10000)）。</summary>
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
}
