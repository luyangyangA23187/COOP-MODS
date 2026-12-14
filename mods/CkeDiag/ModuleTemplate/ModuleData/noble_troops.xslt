<?xml version="1.0" encoding="utf-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:output method="xml" indent="yes" omit-xml-declaration="yes"/>
  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacters">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
      <NPCCharacter id="20250422211644088_CharacterObject_3756"
      default_group="Infantry"
      level="16"
      name="阿塞莱部落勇士"
      is_female="false"
      occupation="Soldier"
      culture="Culture.aserai">
      <face>
      <BodyProperties version="4" age="36.17" weight="0.4226" build="0.5585"  key="002BD80D80000805B2975FD4B92853848C876424422666ABDCD679555DB99CBC0258602405DC2454000000000000000000000000000000000000000020A830C2"  />
      <BodyPropertiesMax version="4" age="36.17" weight="0.4226" build="0.5585"  key="002BD80D80000805B2975FD4B92853848C876424422666ABDCD679555DB99CBC0258602405DC2454000000000000000000000000000000000000000020A830C2"  />
      </face>
      <skills>
      <skill id="Athletics" value="70"/>
      <skill id="Riding" value="20"/>
      <skill id="OneHanded" value="25"/>
      <skill id="TwoHanded" value="90"/>
      <skill id="Polearm" value="40"/>
      <skill id="Bow" value="20"/>
      <skill id="Crossbow" value="10"/>
      <skill id="Throwing" value="70"/>
      </skills>
      <upgrade_targets>
      <upgrade_target id="NPCCharacter.20250422211931759_CharacterObject_3758"/>
      </upgrade_targets>
      <Equipments>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.kaskara_2hsword_t3"/>
      <equipment slot="Item1" id="Item.southern_throwing_axe_1_t4"/>
      <equipment slot="Item2" id="Item.southern_throwing_axe_1_t4"/>
      <equipment slot="Head" id="Item.brass_aserai_helmet_leather"/>
      <equipment slot="Cape" id="Item.wrapped_scarf"/>
      <equipment slot="Body" id="Item.desert_padded_cloth"/>
      <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
      <equipment slot="Leg" id="Item.mail_chausses"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.aserai_sword_2_t2"/>
      <equipment slot="Cape" id="Item.desert_fabric_shoulderpad"/>
      <equipment slot="Body" id="Item.short_padded_robe"/>
      <equipment slot="Leg" id="Item.eastern_leather_boots"/>
      </EquipmentRoster>
      </Equipments>
      </NPCCharacter>
      <NPCCharacter id="20250422211931759_CharacterObject_3758"
      default_group="Infantry"
      level="21"
      name="阿塞莱卡希尔"
      is_female="false"
      occupation="Soldier"
      culture="Culture.aserai">
      <face>
      <BodyProperties version="4" age="36.17" weight="0.4226" build="0.5585"  key="002BD80D80000805B2975FD4B92853848C876424422666ABDCD679555DB99CBC0258602405DC2454000000000000000000000000000000000000000020A830C2"  />
      <BodyPropertiesMax version="4" age="36.17" weight="0.4226" build="0.5585"  key="002BD80D80000805B2975FD4B92853848C876424422666ABDCD679555DB99CBC0258602405DC2454000000000000000000000000000000000000000020A830C2"  />
      </face>
      <skills>
      <skill id="Athletics" value="110"/>
      <skill id="Riding" value="20"/>
      <skill id="OneHanded" value="35"/>
      <skill id="TwoHanded" value="120"/>
      <skill id="Polearm" value="60"/>
      <skill id="Bow" value="25"/>
      <skill id="Crossbow" value="15"/>
      <skill id="Throwing" value="110"/>
      </skills>
      <upgrade_targets>
      <upgrade_target id="NPCCharacter.20250422212358006_CharacterObject_3760"/>
      </upgrade_targets>
      <Equipments>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.kaskara_2hsword_t3"/>
      <equipment slot="Item1" id="Item.eastern_javelin_2_t3"/>
      <equipment slot="Item2" id="Item.eastern_javelin_2_t3"/>
      <equipment slot="Head" id="Item.brass_aserai_helmet_closed"/>
      <equipment slot="Cape" id="Item.aserai_scale_shoulder_c"/>
      <equipment slot="Body" id="Item.aserai_scale_armor_on_cloth"/>
      <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
      <equipment slot="Leg" id="Item.plated_strip_boots"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.aserai_sword_2_t2"/>
      <equipment slot="Body" id="Item.layered_robe"/>
      <equipment slot="Leg" id="Item.eastern_leather_boots"/>
      </EquipmentRoster>
      </Equipments>
      </NPCCharacter>
      <NPCCharacter id="20250422212358006_CharacterObject_3760"
      default_group="Infantry"
      level="26"
      name="阿塞莱资深卡希尔"
      is_female="false"
      occupation="Soldier"
      culture="Culture.aserai">
      <face>
      <BodyProperties version="4" age="36.17" weight="0.4226" build="0.5585"  key="002BD80D80000805B2975FD4B92853848C876424422666ABDCD679555DB99CBC0258602405DC2454000000000000000000000000000000000000000020A830C2"  />
      <BodyPropertiesMax version="4" age="36.17" weight="0.4226" build="0.5585"  key="002BD80D80000805B2975FD4B92853848C876424422666ABDCD679555DB99CBC0258602405DC2454000000000000000000000000000000000000000020A830C2"  />
      </face>
      <skills>
      <skill id="Athletics" value="140"/>
      <skill id="Riding" value="70"/>
      <skill id="OneHanded" value="50"/>
      <skill id="TwoHanded" value="160"/>
      <skill id="Polearm" value="80"/>
      <skill id="Bow" value="50"/>
      <skill id="Crossbow" value="20"/>
      <skill id="Throwing" value="130"/>
      </skills>
      <upgrade_targets>
      <upgrade_target id="NPCCharacter.20250422212618505_CharacterObject_3762"/>
      </upgrade_targets>
      <Equipments>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.southern_broad_2hsword_t4"/>
      <equipment slot="Item1" id="Item.eastern_javelin_3_t4"/>
      <equipment slot="Item2" id="Item.eastern_javelin_3_t4"/>
      <equipment slot="Head" id="Item.brass_aserai_helmet_closed"/>
      <equipment slot="Cape" id="Item.aserai_scale_shoulder_d"/>
      <equipment slot="Body" id="Item.aserai_scale_armor_on_chain"/>
      <equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
      <equipment slot="Leg" id="Item.plated_strip_boots"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.aserai_sword_2_t2"/>
      <equipment slot="Head" id="Item.wrapped_headcloth"/>
      <equipment slot="Body" id="Item.layered_robe"/>
      <equipment slot="Leg" id="Item.eastern_leather_boots"/>
      </EquipmentRoster>
      </Equipments>
      </NPCCharacter>
      <NPCCharacter id="20250422212618505_CharacterObject_3762"
      default_group="Infantry"
      level="31"
      name="阿塞莱先锋卡希尔"
      is_female="false"
      occupation="Soldier"
      culture="Culture.aserai">
      <face>
      <BodyProperties version="4" age="36.17" weight="0.4226" build="0.5585"  key="002BD80D80000805B2975FD4B92853848C876424422666ABDCD679555DB99CBC0258602405DC2454000000000000000000000000000000000000000020A830C2"  />
      <BodyPropertiesMax version="4" age="36.17" weight="0.4226" build="0.5585"  key="002BD80D80000805B2975FD4B92853848C876424422666ABDCD679555DB99CBC0258602405DC2454000000000000000000000000000000000000000020A830C2"  />
      </face>
      <skills>
      <skill id="Athletics" value="180"/>
      <skill id="Riding" value="50"/>
      <skill id="OneHanded" value="45"/>
      <skill id="TwoHanded" value="240"/>
      <skill id="Polearm" value="90"/>
      <skill id="Bow" value="40"/>
      <skill id="Crossbow" value="25"/>
      <skill id="Throwing" value="220"/>
      </skills>
      <Equipments>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.southern_broad_2hsword_t4"/>
      <equipment slot="Item1" id="Item.eastern_javelin_3_t4"/>
      <equipment slot="Item2" id="Item.eastern_javelin_3_t4"/>
      <equipment slot="Head" id="Item.brass_aserai_helmet_b_closed"/>
      <equipment slot="Cape" id="Item.aserai_scale_shoulder_e"/>
      <equipment slot="Body" id="Item.aserai_full_scale_armor_on_chain"/>
      <equipment slot="Gloves" id="Item.northern_brass_bracers"/>
      <equipment slot="Leg" id="Item.plated_strip_boots"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.aserai_sword_2_t2"/>
      <equipment slot="Head" id="Item.tuareg"/>
      <equipment slot="Body" id="Item.long_padded_robe"/>
      <equipment slot="Leg" id="Item.eastern_leather_boots"/>
      </EquipmentRoster>
      </Equipments>
      </NPCCharacter>
      <NPCCharacter id="tdTroop_VHDrhca0002at"
      default_group="Cavalry"
      level="16"
      name="库赛特乌古斯"
      is_female="false"
      occupation="Soldier"
      culture="Culture.khuzait">
      <face>
      <BodyProperties version="4" age="22.49" weight="0.0417" build="0.0324"  key="000DC40D800005C6507011122CB700080603060883A8010100000000800001000000100300001000000000000000000000000000000000000000000006000000"  />
      <BodyPropertiesMax version="4" age="40.8" weight="0.7182" build="0.5231"  key="001EFC0FC00038D4FFFBCEFEEFFE9E6FEFFEFFEFFEEFEFFFEFFEEFFF898EFEFA0698E06809FFFFFF000000000000000000000000000000000000000079209100"  />
      </face>
      <skills>
      <skill id="Athletics" value="40"/>
      <skill id="Riding" value="70"/>
      <skill id="OneHanded" value="70"/>
      <skill id="TwoHanded" value="30"/>
      <skill id="Polearm" value="70"/>
      <skill id="Bow" value="40"/>
      <skill id="Crossbow" value="10"/>
      <skill id="Throwing" value="50"/>
      </skills>
      <upgrade_targets>
      <upgrade_target id="NPCCharacter.tdTroop_VHDu5h600017O"/>
      </upgrade_targets>
      <Equipments>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.eastern_throwing_spear_1_t3"/>
      <equipment slot="Item1" id="Item.tribal_steppe_shield"/>
      <equipment slot="Item2" id="Item.khuzait_sword_1_t2"/>
      <equipment slot="Head" id="Item.nomad_helmet"/>
      <equipment slot="Body" id="Item.studded_leather_over_aketon"/>
      <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
      <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
      <equipment slot="Horse" id="Item.khuzait_horse"/>
      <equipment slot="HorseHarness" id="Item.steppe_harness"/>
      </EquipmentRoster>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.eastern_throwing_spear_1_t3"/>
      <equipment slot="Item1" id="Item.tribal_steppe_shield"/>
      <equipment slot="Item2" id="Item.khuzait_sword_1_t2"/>
      <equipment slot="Head" id="Item.nomad_helmet"/>
      <equipment slot="Cape" id="Item.eastern_studded_shoulders"/>
      <equipment slot="Body" id="Item.studded_leather_over_aketon"/>
      <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
      <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
      <equipment slot="Horse" id="Item.khuzait_horse"/>
      <equipment slot="HorseHarness" id="Item.steppe_harness"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
      <equipment slot="Head" id="Item.eastern_cap"/>
      <equipment slot="Body" id="Item.studded_leather_waistcoat"/>
      <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
      <equipment slot="Leg" id="Item.steppe_leather_boots"/>
      <equipment slot="Horse" id="Item.khuzait_horse"/>
      <equipment slot="HorseHarness" id="Item.steppe_harness"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
      <equipment slot="Head" id="Item.nomad_padded_hood"/>
      <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
      <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
      <equipment slot="Leg" id="Item.steppe_leather_boots"/>
      <equipment slot="Horse" id="Item.khuzait_horse"/>
      <equipment slot="HorseHarness" id="Item.steppe_harness"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.khuzait_sword_2_t3"/>
      <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
      <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
      <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
      <equipment slot="Horse" id="Item.khuzait_horse"/>
      <equipment slot="HorseHarness" id="Item.steppe_harness"/>
      </EquipmentRoster>
      </Equipments>
      </NPCCharacter>
      <NPCCharacter id="tdTroop_VHDu5h600017O"
      default_group="Cavalry"
      level="21"
      name="库赛特察哈尔"
      is_female="false"
      occupation="Soldier"
      culture="Culture.khuzait">
      <face>
      <BodyProperties version="4" age="22.49" weight="0.0417" build="0.0324"  key="000DC40D800005C6507011122CB700080603060883A8010100000000800001000000100300001000000000000000000000000000000000000000000006000000"  />
      <BodyPropertiesMax version="4" age="40.8" weight="0.7182" build="0.5231"  key="001EFC0FC00038D4FFFBCEFEEFFE9E6FEFFEFFEFFEEFEFFFEFFEEFFF898EFEFA0698E06809FFFFFF000000000000000000000000000000000000000079209100"  />
      </face>
      <skills>
      <skill id="Athletics" value="45"/>
      <skill id="Riding" value="100"/>
      <skill id="OneHanded" value="100"/>
      <skill id="TwoHanded" value="40"/>
      <skill id="Polearm" value="100"/>
      <skill id="Bow" value="30"/>
      <skill id="Crossbow" value="15"/>
      <skill id="Throwing" value="75"/>
      </skills>
      <upgrade_targets>
      <upgrade_target id="NPCCharacter.20250508220920553_CharacterObject_2949"/>
      </upgrade_targets>
      <Equipments>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.eastern_throwing_spear_2_t4"/>
      <equipment slot="Item1" id="Item.decorated_steppe_shield"/>
      <equipment slot="Item2" id="Item.khuzait_sword_3_t3"/>
      <equipment slot="Head" id="Item.plumed_lamellar_helmet"/>
      <equipment slot="Cape" id="Item.a_khuzait_leather_shoulder_b_b"/>
      <equipment slot="Body" id="Item.khuzait_leather_stitched"/>
      <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
      <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
      <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
      <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
      </EquipmentRoster>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.eastern_throwing_spear_2_t4"/>
      <equipment slot="Item1" id="Item.decorated_steppe_shield"/>
      <equipment slot="Item2" id="Item.khuzait_sword_2_t3"/>
      <equipment slot="Head" id="Item.plumed_lamellar_helmet"/>
      <equipment slot="Cape" id="Item.a_khuzait_leather_shoulder_b_b"/>
      <equipment slot="Body" id="Item.khuzait_leather_stitched"/>
      <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
      <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
      <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
      <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
      <equipment slot="Head" id="Item.eastern_cap"/>
      <equipment slot="Body" id="Item.studded_leather_waistcoat"/>
      <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
      <equipment slot="Leg" id="Item.steppe_leather_boots"/>
      <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
      <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
      <equipment slot="Head" id="Item.nomad_padded_hood"/>
      <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
      <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
      <equipment slot="Leg" id="Item.steppe_leather_boots"/>
      <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
      <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.khuzait_sword_2_t3"/>
      <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
      <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
      <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
      <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
      <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
      </EquipmentRoster>
      </Equipments>
      </NPCCharacter>
      <NPCCharacter id="20250508220920553_CharacterObject_2949"
      default_group="Cavalry"
      level="26"
      name="库赛特那可儿"
      is_female="false"
      occupation="Soldier"
      culture="Culture.khuzait">
      <face>
      <BodyProperties version="4" age="22.49" weight="0.0417" build="0.0324"  key="000DC40D800005C6507011122CB700080603060883A8010100000000800001000000100300001000000000000000000000000000000000000000000006000000"  />
      <BodyPropertiesMax version="4" age="40.8" weight="0.7182" build="0.5231"  key="001EFC0FC00038D4FFFBCEFEEFFE9E6FEFFEFFEFFEEFEFFFEFFEEFFF898EFEFA0698E06809FFFFFF000000000000000000000000000000000000000079209100"  />
      </face>
      <skills>
      <skill id="Athletics" value="75"/>
      <skill id="Riding" value="130"/>
      <skill id="OneHanded" value="80"/>
      <skill id="TwoHanded" value="40"/>
      <skill id="Polearm" value="160"/>
      <skill id="Bow" value="50"/>
      <skill id="Crossbow" value="20"/>
      <skill id="Throwing" value="130"/>
      </skills>
      <upgrade_targets>
      <upgrade_target id="NPCCharacter.20250508220923093_CharacterObject_2951"/>
      </upgrade_targets>
      <Equipments>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.HYYYD"/>
      <equipment slot="Item1" id="Item.khuzait_sword_3_t3"/>
      <equipment slot="Item2" id="Item.eastern_javelin_1_t2"/>
      <equipment slot="Item3" id="Item.eastern_javelin_1_t2"/>
      <equipment slot="Head" id="Item.khuzait_noble_helmet_with_feathers"/>
      <equipment slot="Cape" id="Item.a_metal_lamellar_armor_shoulder_a"/>
      <equipment slot="Body" id="Item.eastern_lamellar_armor"/>
      <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
      <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
      <equipment slot="Horse" id="Item.t3_khuzait_horse"/>
      <equipment slot="HorseHarness" id="Item.studded_steppe_barding"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.khuzait_sword_1_t2"/>
      <equipment slot="Body" id="Item.khuzait_civil_coat_b"/>
      <equipment slot="Leg" id="Item.eastern_leather_boots"/>
      </EquipmentRoster>
      </Equipments>
      </NPCCharacter>
      <NPCCharacter id="20250508220923093_CharacterObject_2951"
      default_group="Cavalry"
      level="31"
      name="库赛特大纛卫士"
      is_female="false"
      occupation="Soldier"
      culture="Culture.khuzait">
      <face>
      <BodyProperties version="4" age="22.49" weight="0.0417" build="0.0324"  key="000DC40D800005C6507011122CB700080603060883A8010100000000800001000000100300001000000000000000000000000000000000000000000006000000"  />
      <BodyPropertiesMax version="4" age="40.8" weight="0.7182" build="0.5231"  key="001EFC0FC00038D4FFFBCEFEEFFE9E6FEFFEFFEFFEEFEFFFEFFEEFFF898EFEFA0698E06809FFFFFF000000000000000000000000000000000000000079209100"  />
      </face>
      <skills>
      <skill id="Athletics" value="75"/>
      <skill id="Riding" value="200"/>
      <skill id="OneHanded" value="120"/>
      <skill id="TwoHanded" value="60"/>
      <skill id="Polearm" value="220"/>
      <skill id="Bow" value="30"/>
      <skill id="Crossbow" value="20"/>
      <skill id="Throwing" value="180"/>
      </skills>
      <Equipments>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.HYYYD"/>
      <equipment slot="Item1" id="Item.khuzait_sword_5_t4"/>
      <equipment slot="Item2" id="Item.eastern_javelin_1_t2"/>
      <equipment slot="Item3" id="Item.eastern_javelin_1_t2"/>
      <equipment slot="Head" id="Item.khuzait_noble_helmet_with_feathers"/>
      <equipment slot="Cape" id="Item.lamellar_shoulders"/>
      <equipment slot="Body" id="Item.brass_lamellar_over_mail"/>
      <equipment slot="Gloves" id="Item.khuzait_heavy_armor_bracer"/>
      <equipment slot="Leg" id="Item.plated_strip_boots"/>
      <equipment slot="Horse" id="Item.t3_khuzait_horse"/>
      <equipment slot="HorseHarness" id="Item.studded_steppe_barding"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.khuzait_sword_1_t2"/>
      <equipment slot="Body" id="Item.khuzait_civil_coat_b"/>
      <equipment slot="Leg" id="Item.eastern_leather_boots"/>
      </EquipmentRoster>
      </Equipments>
      </NPCCharacter>
      <NPCCharacter id="tdTroop_V3oR0va0000kj" default_group="Infantry" level="26" name="诺德国王扈从" is_female="false" occupation="Soldier" culture="Culture.nord">
      <face>
      <BodyProperties version="4" age="35.82" weight="0.8091" build="0.5632" key="000278001E0016DB8379316A2913D158B30BA3925BD5C826B305721257C7600002B8CF240BE73210000000000000000000000000000000000000000023687004" />
      <BodyPropertiesMax version="4" age="35.82" weight="0.8091" build="0.5632" key="000278001E0016DB8379316A2913D158B30BA3925BD5C826B305721257C7600002B8CF240BE73210000000000000000000000000000000000000000023687004" />
      </face>
      <Traits>
      <Trait id="NavalSoldier" value="1" />
      </Traits>
      <skills>
      <skill id="Athletics" value="140"/>
      <skill id="Riding" value="60"/>
      <skill id="OneHanded" value="140"/>
      <skill id="TwoHanded" value="140"/>
      <skill id="Polearm" value="70"/>
      <skill id="Bow" value="45"/>
      <skill id="Crossbow" value="20"/>
      <skill id="Throwing" value="140"/>
      </skills>
      <upgrade_targets>
      <upgrade_target id="NPCCharacter.tdTroop_V3oTgtN0002TC"/>
      </upgrade_targets>
      <Equipments>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.nord_twohanded_axe_1_t3"/>
      <equipment slot="Item1" id="Item.nord_battle_axe_2_t5"/>
      <equipment slot="Item2" id="Item.nord_shield_tier_5_a"/>
      <equipment slot="Item3" id="Item.nord_spear_javelin_1_t3"/>
      <equipment slot="Head" id="Item.goggled_helmet_over_mail"/>
      <equipment slot="Cape" id="Item.nord_fur_shoulder"/>
      <equipment slot="Body" id="Item.northman_raider_armor"/>
      <equipment slot="Gloves" id="Item.bandit_hybrid_armor_gloves_a"/>
      <equipment slot="Leg" id="Item.bandit_hybrid_armor_boots_a"/>
      </EquipmentRoster>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.nord_twohanded_axe_1_t3"/>
      <equipment slot="Item1" id="Item.nord_sword_4_t4"/>
      <equipment slot="Item2" id="Item.nord_shield_tier_5_a"/>
      <equipment slot="Item3" id="Item.nord_spear_javelin_1_t3"/>
      <equipment slot="Head" id="Item.goggled_helmet_over_mail"/>
      <equipment slot="Cape" id="Item.nord_fur_shoulder"/>
      <equipment slot="Body" id="Item.northman_raider_armor"/>
      <equipment slot="Gloves" id="Item.bandit_hybrid_armor_gloves_a"/>
      <equipment slot="Leg" id="Item.bandit_hybrid_armor_boots_a"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.nord_sword_1_t2"/>
      <equipment slot="Head" id="Item.nordic_civilian_hat_fur_brim"/>
      <equipment slot="Body" id="Item.nord_casual_tunic"/>
      <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.nord_sword_1_t2"/>
      <equipment slot="Head" id="Item.nordic_civilian_hat"/>
      <equipment slot="Body" id="Item.northern_leather_vest"/>
      <equipment slot="Leg" id="Item.ragged_boots"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.nord_sword_1_t2"/>
      <equipment slot="Body" id="Item.northern_padded_gambeson"/>
      <equipment slot="Leg" id="Item.ragged_boots"/>
      </EquipmentRoster>
      </Equipments>
      </NPCCharacter>
      <NPCCharacter id="tdTroop_V3oTgtN0002TC" default_group="Infantry" level="31" name="诺德战争神侍" is_female="false" occupation="Soldier" culture="Culture.nord">
      <face>
      <BodyProperties version="4" age="35.59" weight="0.9329" build="0.9667" key="0008E8002200029F62BB707471758248E30383852135B94A840460225B35402402DFEF240DE92320000000000000000000000000000000000000000019A85004" />
      <BodyPropertiesMax version="4" age="35.59" weight="0.9329" build="0.9667" key="0008E8002200029F62BB707471758248E30383852135B94A840460225B35402402DFEF240DE92320000000000000000000000000000000000000000019A85004" />
      </face>
      <Traits>
      <Trait id="NavalSoldier" value="1" />
      </Traits>
      <skills>
      <skill id="Athletics" value="180"/>
      <skill id="Riding" value="60"/>
      <skill id="OneHanded" value="200"/>
      <skill id="TwoHanded" value="200"/>
      <skill id="Polearm" value="80"/>
      <skill id="Bow" value="50"/>
      <skill id="Crossbow" value="25"/>
      <skill id="Throwing" value="180"/>
      </skills>
      <Equipments>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.nord_twohanded_axe_1_t3"/>
      <equipment slot="Item1" id="Item.nord_shield_tier_6_a"/>
      <equipment slot="Item2" id="Item.nord_sword_2_t5"/>
      <equipment slot="Item3" id="Item.nord_spear_javelin_1_t3"/>
      <equipment slot="Head" id="Item.goggled_helmet_over_full_mail"/>
      <equipment slot="Cape" id="Item.berserker_cloak"/>
      <equipment slot="Body" id="Item.nord_king_armor_b"/>
      <equipment slot="Gloves" id="Item.hybrid_armor_gloves_b"/>
      <equipment slot="Leg" id="Item.hybrid_armor_boots_b"/>
      </EquipmentRoster>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.nord_twohanded_axe_1_t3"/>
      <equipment slot="Item1" id="Item.nord_shield_tier_6_a"/>
      <equipment slot="Item2" id="Item.nord_battle_axe_2_t5"/>
      <equipment slot="Item3" id="Item.nord_spear_javelin_1_t3"/>
      <equipment slot="Head" id="Item.goggled_helmet_over_full_mail"/>
      <equipment slot="Cape" id="Item.berserker_cloak"/>
      <equipment slot="Body" id="Item.nord_king_armor_b"/>
      <equipment slot="Gloves" id="Item.hybrid_armor_gloves_b"/>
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
      </NPCCharacter>
      <NPCCharacter id="20250508224343647_CharacterObject_2963"
      default_group="Infantry"
      level="26"
      name="斯特吉亚贵族侍从"
      is_female="false"
      occupation="Soldier"
      culture="Culture.sturgia">
      <face>
      <BodyProperties version="4" age="24.03" weight="0.1867" build="0.2423"  key="00000400000002412110000001211010010411111010002221111001301101000064300306112000000000000000000000000000000000000000000000D00000"  />
      <BodyPropertiesMax version="4" age="42.04" weight="0.9336" build="0.9244"  key="0008F00C40003690FEFEEFFEBBBFFFFFFFFFFF979EF8FFFEFFFFFFEFFFEFFFFE08EEE0890EFFFFFF000000000000000000000000000000000000000077C89105"  />
      </face>
      <skills>
      <skill id="Athletics" value="135"/>
      <skill id="Riding" value="75"/>
      <skill id="OneHanded" value="125"/>
      <skill id="TwoHanded" value="160"/>
      <skill id="Polearm" value="55"/>
      <skill id="Bow" value="35"/>
      <skill id="Crossbow" value="20"/>
      <skill id="Throwing" value="90"/>
      </skills>
      <upgrade_targets>
      <upgrade_target id="NPCCharacter.20250508224903599_CharacterObject_2965"/>
      </upgrade_targets>
      <Equipments>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.sturgia_2haxe_1_t4"/>
      <equipment slot="Item1" id="Item.sturgia_infantry_shield_a"/>
      <equipment slot="Item2" id="Item.sturgia_sword_4_t4"/>
      <equipment slot="Item3" id="Item.nord_throwing_axe_1_t3"/>
      <equipment slot="Head" id="Item.lendman_helmet_over_full_mail"/>
      <equipment slot="Cape" id="Item.battania_cloak_furr"/>
      <equipment slot="Body" id="Item.sturgian_lamellar_base"/>
      <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
      <equipment slot="Leg" id="Item.mail_chausses"/>
      </EquipmentRoster>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.sturgia_2haxe_1_t4"/>
      <equipment slot="Item1" id="Item.sturgia_infantry_shield_a"/>
      <equipment slot="Item2" id="Item.battle_axe_t4"/>
      <equipment slot="Item3" id="Item.nord_throwing_axe_1_t3"/>
      <equipment slot="Head" id="Item.lendman_helmet_over_full_mail"/>
      <equipment slot="Cape" id="Item.battania_cloak_furr"/>
      <equipment slot="Body" id="Item.sturgian_lamellar_base"/>
      <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
      <equipment slot="Leg" id="Item.mail_chausses"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
      <equipment slot="Body" id="Item.heavy_nordic_tunic"/>
      <equipment slot="Leg" id="Item.battania_woodland_boots"/>
      </EquipmentRoster>
      </Equipments>
      </NPCCharacter>
      <NPCCharacter id="20250508224903599_CharacterObject_2965"
      default_group="Infantry"
      level="31"
      name="斯特吉亚王公侍从"
      is_female="false"
      occupation="Soldier"
      culture="Culture.sturgia">
      <face>
      <BodyProperties version="4" age="24.03" weight="0.1867" build="0.2423"  key="00000400000002412110000001211010010411111010002221111001301101000064300306112000000000000000000000000000000000000000000000D00000"  />
      <BodyPropertiesMax version="4" age="42.04" weight="0.9336" build="0.9244"  key="0008F00C40003690FEFEEFFEBBBFFFFFFFFFFF979EF8FFFEFFFFFFEFFFEFFFFE08EEE0890EFFFFFF000000000000000000000000000000000000000077C89105"  />
      </face>
      <skills>
      <skill id="Athletics" value="180"/>
      <skill id="Riding" value="55"/>
      <skill id="OneHanded" value="200"/>
      <skill id="TwoHanded" value="240"/>
      <skill id="Polearm" value="45"/>
      <skill id="Bow" value="35"/>
      <skill id="Crossbow" value="25"/>
      <skill id="Throwing" value="120"/>
      </skills>
      <Equipments>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.sturgia_2haxe_1_t4"/>
      <equipment slot="Item1" id="Item.sturgia_infantry_shield_b"/>
      <equipment slot="Item2" id="Item.sturgia_sword_5_t5"/>
      <equipment slot="Item3" id="Item.nord_throwing_axe_1_t3"/>
      <equipment slot="Head" id="Item.sturgian_lord_helmet_c"/>
      <equipment slot="Cape" id="Item.bandit_hybrid_armor_shoulder_b"/>
      <equipment slot="Body" id="Item.sturgian_lamellar_fortified"/>
      <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
      <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
      </EquipmentRoster>
      <EquipmentRoster>
      <equipment slot="Item0" id="Item.sturgia_2haxe_1_t4"/>
      <equipment slot="Item1" id="Item.sturgia_infantry_shield_b"/>
      <equipment slot="Item2" id="Item.sturgia_axe_4_t4"/>
      <equipment slot="Item3" id="Item.nord_throwing_axe_1_t3"/>
      <equipment slot="Head" id="Item.sturgian_lord_helmet_c"/>
      <equipment slot="Cape" id="Item.bandit_hybrid_armor_shoulder_b"/>
      <equipment slot="Body" id="Item.sturgian_lamellar_fortified"/>
      <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
      <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
      </EquipmentRoster>
      <EquipmentRoster civilian="true">
      <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
      <equipment slot="Head" id="Item.nordic_leather_cap"/>
      <equipment slot="Body" id="Item.nordic_padded_cloth"/>
      <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
      </EquipmentRoster>
      </Equipments>
      </NPCCharacter>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_youth']/upgrade_targets">
    <upgrade_targets>
      <xsl:copy-of select="@*|node()"/>
      <upgrade_target id="NPCCharacter.20250422211644088_CharacterObject_3756"/>
    </upgrade_targets>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_noble_son']/upgrade_targets">
    <upgrade_targets>
      <xsl:copy-of select="@*|node()"/>
      <upgrade_target id="NPCCharacter.tdTroop_VHDrhca0002at"/>
    </upgrade_targets>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_jarlsmann']/upgrade_targets">
    <upgrade_targets>
      <xsl:copy-of select="@*|node()"/>
      <upgrade_target id="NPCCharacter.tdTroop_V3oR0va0000kj"/>
    </upgrade_targets>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='varyag_veteran']/upgrade_targets">
    <upgrade_targets>
      <xsl:copy-of select="@*|node()"/>
      <upgrade_target id="NPCCharacter.20250508224343647_CharacterObject_2963"/>
    </upgrade_targets>
  </xsl:template>
</xsl:stylesheet>
