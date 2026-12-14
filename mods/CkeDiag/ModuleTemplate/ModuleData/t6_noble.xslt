<?xml version="1.0" encoding="utf-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
	<xsl:output method="xml" omit-xml-declaration="yes" />
	<!-- 只替换装备：属性/技能/兵种树保持 1.5.7 原样。 -->
	<xsl:template match="@*|node()">
		<xsl:copy>
			<xsl:apply-templates select="@*|node()" />
		</xsl:copy>
	</xsl:template>

	<!-- 阿塞莱：3 组骑枪+标枪重骑 → 2 组（法里斯骑枪/更高单手剑、板条护手、重马铠）+ 3 组骑乘便服 -->
	<xsl:template match="NPCCharacter[@id='aserai_vanguard_faris']/Equipments">
		<Equipments>
		<EquipmentRoster>
		<equipment slot="Item0" id="Item.FLSQQ"/>
		<equipment slot="Item1" id="Item.ornate_adarga"/>
		<equipment slot="Item2" id="Item.eastern_javelin_3_t4"/>
		<equipment slot="Item3" id="Item.aserai_sword_5_t4"/>
		<equipment slot="Head" id="Item.brass_aserai_helmet_b_closed"/>
		<equipment slot="Cape" id="Item.aserai_scale_shoulder_b"/>
		<equipment slot="Body" id="Item.aserai_full_scale_armor_on_chain"/>
		<equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
		<equipment slot="Leg" id="Item.plated_strip_boots"/>
		<equipment slot="Horse" id="Item.t3_aserai_horse"/>
		<equipment slot="HorseHarness" id="Item.mail_and_plate_barding"/>
		</EquipmentRoster>
		<EquipmentRoster>
		<equipment slot="Item0" id="Item.FLSQQ"/>
		<equipment slot="Item1" id="Item.ornate_adarga"/>
		<equipment slot="Item2" id="Item.eastern_javelin_3_t4"/>
		<equipment slot="Item3" id="Item.aserai_sword_4_t4"/>
		<equipment slot="Head" id="Item.brass_aserai_helmet_b_closed"/>
		<equipment slot="Cape" id="Item.aserai_scale_shoulder_b"/>
		<equipment slot="Body" id="Item.aserai_full_scale_armor_on_chain"/>
		<equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
		<equipment slot="Leg" id="Item.plated_strip_boots"/>
		<equipment slot="Horse" id="Item.t3_aserai_horse"/>
		<equipment slot="HorseHarness" id="Item.mail_and_plate_barding"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
		<equipment slot="Head" id="Item.woven_turban"/>
		<equipment slot="Cape" id="Item.southern_shawl"/>
		<equipment slot="Body" id="Item.long_padded_robe"/>
		<equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
		<equipment slot="Leg" id="Item.wrapped_shoes"/>
		<equipment slot="Horse" id="Item.t3_aserai_horse"/>
		<equipment slot="HorseHarness" id="Item.half_mail_and_plate_barding"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
		<equipment slot="Head" id="Item.open_head_scarf"/>
		<equipment slot="Cape" id="Item.wrapped_scarf"/>
		<equipment slot="Body" id="Item.long_padded_robe"/>
		<equipment slot="Leg" id="Item.wrapped_shoes"/>
		<equipment slot="Horse" id="Item.t3_aserai_horse"/>
		<equipment slot="HorseHarness" id="Item.half_mail_and_plate_barding"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
		<equipment slot="Head" id="Item.desert_cap"/>
		<equipment slot="Body" id="Item.long_padded_robe"/>
		<equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
		<equipment slot="Leg" id="Item.wrapped_shoes"/>
		<equipment slot="Horse" id="Item.t3_aserai_horse"/>
		<equipment slot="HorseHarness" id="Item.half_mail_and_plate_barding"/>
		</EquipmentRoster>
		</Equipments>
	</xsl:template>

	<!-- 巴旦：长弓+双手剑 → 贵族护腕/军阀靴；+ 3 组便服（1 组蒙头布） -->
	<xsl:template match="NPCCharacter[@id='battanian_fian_champion']/Equipments">
		<Equipments>
		<EquipmentRoster>
		<equipment slot="Item0" id="Item.woodland_longbow"/>
		<equipment slot="Item1" id="Item.bodkin_arrows_a"/>
		<equipment slot="Item2" id="Item.bodkin_arrows_a"/>
		<equipment slot="Item3" id="Item.battania_2hsword_5_t4"/>
		<equipment slot="Head" id="Item.battanian_crowned_helmet"/>
		<equipment slot="Cape" id="Item.fur_cloak_c"/>
		<equipment slot="Body" id="Item.battania_noble_armor"/>
		<equipment slot="Gloves" id="Item.battania_noble_bracers"/>
		<equipment slot="Leg" id="Item.battania_warlord_boots"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.battania_sword_1_t2"/>
		<equipment slot="Cape" id="Item.green_hood"/>
		<equipment slot="Body" id="Item.burlap_waistcoat"/>
		<equipment slot="Gloves" id="Item.rough_tied_bracers"/>
		<equipment slot="Leg" id="Item.rough_tied_boots"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.battania_sword_1_t2"/>
		<equipment slot="Head" id="Item.wrapped_headcloth"/>
		<equipment slot="Body" id="Item.studded_fur_armor"/>
		<equipment slot="Gloves" id="Item.roughtied_leather_bracers"/>
		<equipment slot="Leg" id="Item.turndown_leather_boots"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.battania_sword_1_t2"/>
		<equipment slot="Body" id="Item.burlap_waistcoat"/>
		<equipment slot="Gloves" id="Item.ragged_armwraps"/>
		<equipment slot="Leg" id="Item.ragged_boots"/>
		</EquipmentRoster>
		</Equipments>
	</xsl:template>

	<!-- 帝国：2 级骑枪→3 级、骑士筝形盾、贵族护肩、层甲护手；+ 3 组便服 -->
	<xsl:template match="NPCCharacter[@id='imperial_elite_cataphract']/Equipments">
		<Equipments>
		<EquipmentRoster>
		<equipment slot="Item0" id="Item.empire_lance_3_t5"/>
		<equipment slot="Item1" id="Item.chivalric_kite_shield"/>
		<equipment slot="Item2" id="Item.empire_sword_5_t4"/>
		<equipment slot="Head" id="Item.imperial_goggled_helmet"/>
		<equipment slot="Cape" id="Item.noble_pauldron"/>
		<equipment slot="Body" id="Item.imperial_scale_armor"/>
		<equipment slot="Gloves" id="Item.lamellar_plate_gauntlets"/>
		<equipment slot="Leg" id="Item.decorated_imperial_boots"/>
		<equipment slot="Horse" id="Item.t3_empire_horse"/>
		<equipment slot="HorseHarness" id="Item.imperial_scale_barding"/>
		</EquipmentRoster>
		<EquipmentRoster>
		<equipment slot="Item0" id="Item.empire_lance_3_t5"/>
		<equipment slot="Item1" id="Item.chivalric_kite_shield"/>
		<equipment slot="Item2" id="Item.empire_mace_2_t4"/>
		<equipment slot="Head" id="Item.imperial_goggled_helmet"/>
		<equipment slot="Cape" id="Item.noble_pauldron"/>
		<equipment slot="Body" id="Item.imperial_scale_armor"/>
		<equipment slot="Gloves" id="Item.lamellar_plate_gauntlets"/>
		<equipment slot="Leg" id="Item.decorated_imperial_boots"/>
		<equipment slot="Horse" id="Item.t3_empire_horse"/>
		<equipment slot="HorseHarness" id="Item.imperial_scale_barding"/>
		</EquipmentRoster>
		<EquipmentRoster>
		<equipment slot="Item0" id="Item.empire_lance_3_t5"/>
		<equipment slot="Item1" id="Item.chivalric_kite_shield"/>
		<equipment slot="Item2" id="Item.empire_sword_4_t4"/>
		<equipment slot="Head" id="Item.imperial_goggled_helmet"/>
		<equipment slot="Cape" id="Item.noble_pauldron"/>
		<equipment slot="Body" id="Item.imperial_scale_armor"/>
		<equipment slot="Gloves" id="Item.lamellar_plate_gauntlets"/>
		<equipment slot="Leg" id="Item.decorated_imperial_boots"/>
		<equipment slot="Horse" id="Item.t3_empire_horse"/>
		<equipment slot="HorseHarness" id="Item.imperial_scale_barding"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.empire_sword_2_t3"/>
		<equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
		<equipment slot="Leg" id="Item.strapped_leather_boots"/>
		<equipment slot="Horse" id="Item.t3_empire_horse"/>
		<equipment slot="HorseHarness" id="Item.imperial_scale_barding"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.empire_sword_2_t3"/>
		<equipment slot="Head" id="Item.leather_cap"/>
		<equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
		<equipment slot="Gloves" id="Item.padded_mitten"/>
		<equipment slot="Leg" id="Item.fine_town_boots"/>
		<equipment slot="Horse" id="Item.t3_empire_horse"/>
		<equipment slot="HorseHarness" id="Item.imperial_scale_barding"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.empire_sword_2_t3"/>
		<equipment slot="Head" id="Item.leather_cap"/>
		<equipment slot="Body" id="Item.leather_tunic"/>
		<equipment slot="Gloves" id="Item.padded_mitten"/>
		<equipment slot="Leg" id="Item.empire_horseman_boots"/>
		<equipment slot="Horse" id="Item.t3_empire_horse"/>
		<equipment slot="HorseHarness" id="Item.imperial_scale_barding"/>
		</EquipmentRoster>
		</Equipments>
	</xsl:template>

	<!-- 库赛特：复合弓→草原战弓、护腿换板条靴、铆钉护腕；+ 3 组便服 -->
	<xsl:template match="NPCCharacter[@id='khuzait_khans_guard']/Equipments">
		<Equipments>
		<EquipmentRoster>
		<equipment slot="Item0" id="Item.steppe_war_bow"/>
		<equipment slot="Item1" id="Item.steppe_arrows"/>
		<equipment slot="Item2" id="Item.steppe_arrows"/>
		<equipment slot="Item3" id="Item.khuzait_polearm_1_t4"/>
		<equipment slot="Head" id="Item.spiked_helmet_with_facemask"/>
		<equipment slot="Cape" id="Item.brass_lamellar_shoulder"/>
		<equipment slot="Body" id="Item.brass_lamellar_over_mail"/>
		<equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
		<equipment slot="Leg" id="Item.plated_strip_boots"/>
		<equipment slot="Horse" id="Item.t3_khuzait_horse"/>
		<equipment slot="HorseHarness" id="Item.studded_steppe_barding"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
		<equipment slot="Body" id="Item.steppe_armor"/>
		<equipment slot="Leg" id="Item.khuzait_curved_boots"/>
		<equipment slot="Horse" id="Item.t3_khuzait_horse"/>
		<equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
		<equipment slot="Head" id="Item.upturned_fur_cap"/>
		<equipment slot="Body" id="Item.steppe_armor"/>
		<equipment slot="Leg" id="Item.reinforced_suede_boots"/>
		<equipment slot="Horse" id="Item.t3_khuzait_horse"/>
		<equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
		<equipment slot="Head" id="Item.eastern_cap"/>
		<equipment slot="Body" id="Item.steppe_armor"/>
		<equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
		<equipment slot="Leg" id="Item.reinforced_suede_boots"/>
		<equipment slot="Horse" id="Item.t3_khuzait_horse"/>
		<equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
		</EquipmentRoster>
		</Equipments>
	</xsl:template>

	<!-- 斯特吉亚：1 级骑枪→2 级、钢盾固定、+ 北方标枪、重甲靴；+ 3 组便服 -->
	<xsl:template match="NPCCharacter[@id='druzhinnik_champion']/Equipments">
		<Equipments>
		<EquipmentRoster>
		<equipment slot="Item0" id="Item.sturgia_lance_2_t5"/>
		<equipment slot="Item1" id="Item.steel_druzhinnik_kite_shield"/>
		<equipment slot="Item2" id="Item.sturgia_sword_5_t5"/>
		<equipment slot="Item3" id="Item.northern_javelin_3_t4"/>
		<equipment slot="Head" id="Item.sturgian_helmet_b_close"/>
		<equipment slot="Cape" id="Item.brass_lamellar_shoulder_white"/>
		<equipment slot="Body" id="Item.northern_brass_lamellar_over_mail"/>
		<equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
		<equipment slot="Leg" id="Item.strapped_mail_chausses"/>
		<equipment slot="Horse" id="Item.t2_sturgia_horse"/>
		<equipment slot="HorseHarness" id="Item.chain_horse_harness"/>
		</EquipmentRoster>
		<EquipmentRoster>
		<equipment slot="Item0" id="Item.sturgia_lance_2_t5"/>
		<equipment slot="Item1" id="Item.steel_druzhinnik_kite_shield"/>
		<equipment slot="Item2" id="Item.sturgia_axe_4_t4"/>
		<equipment slot="Item3" id="Item.northern_javelin_3_t4"/>
		<equipment slot="Head" id="Item.sturgian_helmet_b_close"/>
		<equipment slot="Cape" id="Item.brass_lamellar_shoulder_white"/>
		<equipment slot="Body" id="Item.northern_brass_lamellar_over_mail"/>
		<equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
		<equipment slot="Leg" id="Item.strapped_mail_chausses"/>
		<equipment slot="Horse" id="Item.t3_sturgia_horse"/>
		<equipment slot="HorseHarness" id="Item.chain_horse_harness"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
		<equipment slot="Head" id="Item.nordic_leather_cap"/>
		<equipment slot="Cape" id="Item.scarf"/>
		<equipment slot="Body" id="Item.layered_leather_tunic"/>
		<equipment slot="Leg" id="Item.wrapped_leather_boots"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
		<equipment slot="Head" id="Item.nordic_leather_cap"/>
		<equipment slot="Cape" id="Item.scarf"/>
		<equipment slot="Body" id="Item.northern_padded_cloth"/>
		<equipment slot="Leg" id="Item.wrapped_leather_boots"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.sturgia_sword_3_t3"/>
		<equipment slot="Body" id="Item.stitched_leather_vest"/>
		<equipment slot="Leg" id="Item.wrapped_leather_boots"/>
		</EquipmentRoster>
		</Equipments>
	</xsl:template>

	<!-- 瓦兰迪亚：2 级骑枪→3 级、宽盾固定、西境贵族马；+ 3 组便服 -->
	<xsl:template match="NPCCharacter[@id='vlandian_banner_knight']/Equipments">
		<Equipments>
		<EquipmentRoster>
		<equipment slot="Item0" id="Item.vlandia_lance_3_t5"/>
		<equipment slot="Item1" id="Item.wide_heater_shield"/>
		<equipment slot="Item2" id="Item.vlandia_sword_4_t4"/>
		<equipment slot="Head" id="Item.full_helm_over_mail_coif"/>
		<equipment slot="Cape" id="Item.empire_cape_a"/>
		<equipment slot="Body" id="Item.sturgian_fortified_armor"/>
		<equipment slot="Gloves" id="Item.lordly_mail_mitten"/>
		<equipment slot="Leg" id="Item.strapped_mail_chausses"/>
		<equipment slot="Horse" id="Item.noble_horse_western"/>
		<equipment slot="HorseHarness" id="Item.chain_barding"/>
		</EquipmentRoster>
		<EquipmentRoster>
		<equipment slot="Item0" id="Item.vlandia_lance_3_t5"/>
		<equipment slot="Item1" id="Item.wide_heater_shield"/>
		<equipment slot="Item2" id="Item.vlandia_axe_2_t4"/>
		<equipment slot="Head" id="Item.full_helm_over_mail_coif"/>
		<equipment slot="Cape" id="Item.empire_cape_a"/>
		<equipment slot="Body" id="Item.sturgian_fortified_armor"/>
		<equipment slot="Gloves" id="Item.lordly_mail_mitten"/>
		<equipment slot="Leg" id="Item.strapped_mail_chausses"/>
		<equipment slot="Horse" id="Item.noble_horse_western"/>
		<equipment slot="HorseHarness" id="Item.chain_barding"/>
		</EquipmentRoster>
		<EquipmentRoster>
		<equipment slot="Item0" id="Item.vlandia_lance_3_t5"/>
		<equipment slot="Item1" id="Item.wide_heater_shield"/>
		<equipment slot="Item2" id="Item.vlandia_mace_2_t4"/>
		<equipment slot="Head" id="Item.full_helm_over_mail_coif"/>
		<equipment slot="Cape" id="Item.empire_cape_a"/>
		<equipment slot="Body" id="Item.sturgian_fortified_armor"/>
		<equipment slot="Gloves" id="Item.lordly_mail_mitten"/>
		<equipment slot="Leg" id="Item.strapped_mail_chausses"/>
		<equipment slot="Horse" id="Item.noble_horse_western"/>
		<equipment slot="HorseHarness" id="Item.chain_barding"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
		<equipment slot="Body" id="Item.leather_scale_armor"/>
		<equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
		<equipment slot="Leg" id="Item.leather_cavalier_boots"/>
		<equipment slot="Horse" id="Item.t3_vlandia_horse"/>
		<equipment slot="HorseHarness" id="Item.chain_barding"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
		<equipment slot="Body" id="Item.stitched_leather_vest"/>
		<equipment slot="Leg" id="Item.empire_horseman_boots"/>
		<equipment slot="Horse" id="Item.t3_vlandia_horse"/>
		<equipment slot="HorseHarness" id="Item.chain_barding"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
		<equipment slot="Body" id="Item.leather_scale_armor"/>
		<equipment slot="Leg" id="Item.empire_horseman_boots"/>
		<equipment slot="Horse" id="Item.t3_vlandia_horse"/>
		<equipment slot="HorseHarness" id="Item.chain_barding"/>
		</EquipmentRoster>
		</Equipments>
	</xsl:template>

	<!-- 诺德：王甲 b→d、混合甲靴、鳞甲护手；+ 3 组便服（无马） -->
	<xsl:template match="NPCCharacter[@id='nord_huscarl']/Equipments">
		<Equipments>
		<EquipmentRoster>
		<equipment slot="Item0" id="Item.nord_spear_3_t5"/>
		<equipment slot="Item1" id="Item.nord_shield_tier_6_a"/>
		<equipment slot="Item2" id="Item.nord_sword_2_t5"/>
		<equipment slot="Item3" id="Item.nord_throwing_axe_1_t5"/>
		<equipment slot="Head" id="Item.goggled_helmet_over_full_mail"/>
		<equipment slot="Cape" id="Item.northman_raider_cape"/>
		<equipment slot="Body" id="Item.nord_king_armor_d"/>
		<equipment slot="Gloves" id="Item.mail_mitten_d"/>
		<equipment slot="Leg" id="Item.hybrid_armor_boots_b"/>
		</EquipmentRoster>
		<EquipmentRoster>
		<equipment slot="Item0" id="Item.nord_spear_3_t5"/>
		<equipment slot="Item1" id="Item.nord_shield_tier_6_a"/>
		<equipment slot="Item2" id="Item.nord_battle_axe_2_t5"/>
		<equipment slot="Item3" id="Item.nord_throwing_axe_1_t5"/>
		<equipment slot="Head" id="Item.closed_goggled_helmet"/>
		<equipment slot="Cape" id="Item.northman_raider_cape"/>
		<equipment slot="Body" id="Item.nord_king_armor_d"/>
		<equipment slot="Gloves" id="Item.mail_mitten_d"/>
		<equipment slot="Leg" id="Item.hybrid_armor_boots_b"/>
		</EquipmentRoster>
		<EquipmentRoster>
		<equipment slot="Item0" id="Item.nord_spear_4_t5"/>
		<equipment slot="Item1" id="Item.nord_shield_tier_6_b"/>
		<equipment slot="Item2" id="Item.nord_battle_axe_2_t5"/>
		<equipment slot="Item3" id="Item.nord_throwing_axe_1_t5"/>
		<equipment slot="Head" id="Item.closed_goggled_helmet"/>
		<equipment slot="Cape" id="Item.northman_raider_cape"/>
		<equipment slot="Body" id="Item.nord_king_armor_d"/>
		<equipment slot="Gloves" id="Item.mail_mitten_d"/>
		<equipment slot="Leg" id="Item.hybrid_armor_boots_b"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.nord_sword_1_t3"/>
		<equipment slot="Head" id="Item.fur_hat"/>
		<equipment slot="Cape" id="Item.scarf"/>
		<equipment slot="Body" id="Item.nord_casual_tunic"/>
		<equipment slot="Leg" id="Item.wrapped_leather_boots"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.nord_sword_1_t3"/>
		<equipment slot="Cape" id="Item.scarf"/>
		<equipment slot="Body" id="Item.northern_padded_cloth"/>
		<equipment slot="Leg" id="Item.wrapped_leather_boots"/>
		</EquipmentRoster>
		<EquipmentRoster civilian="true">
		<equipment slot="Item0" id="Item.nord_sword_2_t3"/>
		<equipment slot="Body" id="Item.stitched_leather_vest"/>
		<equipment slot="Leg" id="Item.wrapped_leather_boots"/>
		</EquipmentRoster>
		</Equipments>
	</xsl:template>
</xsl:stylesheet>
