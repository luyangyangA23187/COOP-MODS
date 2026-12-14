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
<NPCCharacter id="tdTroop_V7D5GxB0000S5" name="阿塞莱辅兵" default_group="Infantry" level="21" is_female="false" occupation="Soldier" culture="Culture.aserai">
        <face>
          <BodyProperties version="4" age="24.69" weight="0.304" build="0.3225" key="001EA40C400000000100110121111110053000001111000000000001480101330125501302100000000000000000000000000000000000000000000000401000" />
          <BodyPropertiesMax version="4" age="38.09" weight="0.7425" build="0.7299" key="0034FC0FC0003A5ADFEEEFEFEEEEFFFFEFF8FFEEFF88FFFFFFFFFFEF8EFEFFFE07BB90780BEEEFFF00000000000000000000000000000000000000006F809105" />
        </face>
        <skills>
          <skill id="Athletics" value="90"/>
          <skill id="Riding" value="20"/>
          <skill id="OneHanded" value="130"/>
          <skill id="TwoHanded" value="40"/>
          <skill id="Polearm" value="80"/>
          <skill id="Bow" value="30"/>
          <skill id="Crossbow" value="30"/>
          <skill id="Throwing" value="80"/>
        </skills>
        <Equipments>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
            <equipment slot="Item1" id="Item.aserai_sword_1_t2"/>
            <equipment slot="Item2" id="Item.southern_oval_shield"/>
            <equipment slot="Head" id="Item.open_desert_helmet"/>
            <equipment slot="Cape" id="Item.wrapped_scarf"/>
            <equipment slot="Body" id="Item.ringed_desert_armor"/>
            <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
            <equipment slot="Leg" id="Item.leather_boots"/>
          </EquipmentRoster>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
            <equipment slot="Item1" id="Item.knights_fall_mace_t3"/>
            <equipment slot="Item2" id="Item.southern_oval_shield"/>
            <equipment slot="Head" id="Item.open_desert_helmet"/>
            <equipment slot="Cape" id="Item.wrapped_scarf"/>
            <equipment slot="Body" id="Item.ringed_desert_armor"/>
            <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
            <equipment slot="Leg" id="Item.leather_boots"/>
          </EquipmentRoster>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
            <equipment slot="Item1" id="Item.aserai_sword_2_t2"/>
            <equipment slot="Item2" id="Item.southern_oval_shield"/>
            <equipment slot="Head" id="Item.open_desert_helmet"/>
            <equipment slot="Cape" id="Item.wrapped_scarf"/>
            <equipment slot="Body" id="Item.ringed_desert_armor"/>
            <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
            <equipment slot="Leg" id="Item.leather_boots"/>
          </EquipmentRoster>
          <EquipmentRoster civilian="true">
            <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
            <equipment slot="Head" id="Item.tied_head_wrapping"/>
            <equipment slot="Cape" id="Item.southern_shawl"/>
            <equipment slot="Body" id="Item.desert_padded_cloth"/>
            <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
            <equipment slot="Leg" id="Item.wrapped_shoes"/>
            <equipment slot="Horse" id="Item.aserai_horse"/>
            <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
          </EquipmentRoster>
        </Equipments>
      </NPCCharacter>
<NPCCharacter id="tdTroop_V78MLmF0000wb" name="巴旦尼亚后备兵" default_group="Infantry" level="21" is_female="false" occupation="Soldier" culture="Culture.battania">
        <face>
          <BodyProperties version="4" age="39.84" weight="0.4915" build="0.7161" key="0002D80791000393AD2562ABBCA56B4A4A2D9692AC78A67868A46B3A569C978903AB7F350AA77456000000000000000000000000000000000000000049409044" />
          <BodyPropertiesMax version="4" age="39.84" weight="0.4915" build="0.7161" key="0002D80791000393AD2562ABBCA56B4A4A2D9692AC78A67868A46B3A569C978903AB7F350AA77456000000000000000000000000000000000000000049409044" />
        </face>
        <skills>
          <skill id="Athletics" value="90"/>
          <skill id="Riding" value="20"/>
          <skill id="OneHanded" value="130"/>
          <skill id="TwoHanded" value="40"/>
          <skill id="Polearm" value="80"/>
          <skill id="Bow" value="30"/>
          <skill id="Crossbow" value="30"/>
          <skill id="Throwing" value="80"/>
        </skills>
        <Equipments>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.highland_spear_3_t3"/>
            <equipment slot="Item1" id="Item.battania_sword_3_t3"/>
            <equipment slot="Item2" id="Item.battania_large_shield_a"/>
            <equipment slot="Head" id="Item.battania_fur_helmet"/>
            <equipment slot="Cape" id="Item.battania_scarf_a"/>
            <equipment slot="Body" id="Item.battanian_chainmail_armor_b"/>
            <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
            <equipment slot="Leg" id="Item.battania_leather_boots"/>
          </EquipmentRoster>
          <EquipmentRoster civilian="true">
            <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
            <equipment slot="Cape" id="Item.green_hood"/>
            <equipment slot="Body" id="Item.burlap_waistcoat"/>
            <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
            <equipment slot="Leg" id="Item.rough_tied_boots"/>
          </EquipmentRoster>
        </Equipments>
      </NPCCharacter>
<NPCCharacter id="20250430220301614_CharacterObject_5409" name="帝国禁卫步兵" default_group="Infantry" level="16" is_female="false" occupation="Soldier" culture="Culture.empire">
        <face>
          <BodyProperties version="4" age="31.45" weight="0.5687" build="0.3851" key="000A1C0D800020899B8D9A8816976CE47457348DB8A985B7929AB889A9C89C8C0166901406979588000000000000000000000000000000000000000020D07002" />
          <BodyPropertiesMax version="4" age="31.45" weight="0.5687" build="0.3851" key="000A1C0D800020899B8D9A8816976CE47457348DB8A985B7929AB889A9C89C8C0166901406979588000000000000000000000000000000000000000020D07002" />
        </face>
        <skills>
          <skill id="Athletics" value="75"/>
          <skill id="Riding" value="55"/>
          <skill id="OneHanded" value="100"/>
          <skill id="TwoHanded" value="30"/>
          <skill id="Polearm" value="85"/>
          <skill id="Bow" value="35"/>
          <skill id="Crossbow" value="10"/>
          <skill id="Throwing" value="10"/>
        </skills>
        <upgrade_targets>
          <upgrade_target id="NPCCharacter.20250430220617858_CharacterObject_5411"/>
        </upgrade_targets>
        <Equipments>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.western_spear_5_t4"/>
            <equipment slot="Item1" id="Item.studded_bound_kite_shield"/>
            <equipment slot="Item2" id="Item.tzkurion_axe_t3"/>
            <equipment slot="Head" id="Item.ironlame_roundkettle_over_imperial_leather"/>
            <equipment slot="Cape" id="Item.a_empire_plated_shoulder_a"/>
            <equipment slot="Body" id="Item.basic_imperial_leather_armor"/>
            <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
            <equipment slot="Leg" id="Item.mail_cavalier_boots"/>
          </EquipmentRoster>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.western_spear_5_t4"/>
            <equipment slot="Item1" id="Item.studded_bound_kite_shield"/>
            <equipment slot="Item2" id="Item.empire_sword_2_t3"/>
            <equipment slot="Head" id="Item.ironlame_roundkettle_over_imperial_leather"/>
            <equipment slot="Cape" id="Item.a_empire_plated_shoulder_a"/>
            <equipment slot="Body" id="Item.basic_imperial_leather_armor"/>
            <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
            <equipment slot="Leg" id="Item.mail_cavalier_boots"/>
          </EquipmentRoster>
          <EquipmentRoster civilian="true">
            <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
            <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
            <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
          </EquipmentRoster>
        </Equipments>
      </NPCCharacter>
<NPCCharacter id="20250430220617858_CharacterObject_5411" name="帝国禁卫军士" default_group="Infantry" level="21" is_female="false" occupation="Soldier" culture="Culture.empire">
        <face>
          <BodyProperties version="4" age="31.45" weight="0.6974" build="0.3851" key="0008900FC00026C8AC9B36B8E836BD9A995E3DE84663A8D77799D2B3778575A80176A01407A82DD7000000000000000000000000000000000000000058F03082" />
          <BodyPropertiesMax version="4" age="31.45" weight="0.6974" build="0.3851" key="0008900FC00026C8AC9B36B8E836BD9A995E3DE84663A8D77799D2B3778575A80176A01407A82DD7000000000000000000000000000000000000000058F03082" />
        </face>
        <skills>
          <skill id="Athletics" value="100"/>
          <skill id="Riding" value="40"/>
          <skill id="OneHanded" value="120"/>
          <skill id="TwoHanded" value="60"/>
          <skill id="Polearm" value="110"/>
          <skill id="Bow" value="40"/>
          <skill id="Crossbow" value="15"/>
          <skill id="Throwing" value="20"/>
        </skills>
        <upgrade_targets>
          <upgrade_target id="NPCCharacter.20250430221152339_CharacterObject_5413"/>
        </upgrade_targets>
        <Equipments>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.empire_lance_2_t4"/>
            <equipment slot="Item1" id="Item.fortified_kite_shield"/>
            <equipment slot="Item2" id="Item.imperial_axe_t3"/>
            <equipment slot="Head" id="Item.ironlame_feathered_spangenhelm_over_mail"/>
            <equipment slot="Cape" id="Item.imperial_studded_strip_shoulders"/>
            <equipment slot="Body" id="Item.imperial_lamellar_over_leather"/>
            <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
            <equipment slot="Leg" id="Item.plated_strip_boots"/>
          </EquipmentRoster>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.empire_lance_2_t4"/>
            <equipment slot="Item1" id="Item.fortified_kite_shield"/>
            <equipment slot="Item2" id="Item.empire_sword_5_t4"/>
            <equipment slot="Head" id="Item.ironlame_feathered_spangenhelm_over_mail"/>
            <equipment slot="Cape" id="Item.imperial_studded_strip_shoulders"/>
            <equipment slot="Body" id="Item.imperial_lamellar_over_leather"/>
            <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
            <equipment slot="Leg" id="Item.plated_strip_boots"/>
          </EquipmentRoster>
          <EquipmentRoster civilian="true">
            <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
            <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
            <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
          </EquipmentRoster>
        </Equipments>
      </NPCCharacter>
<NPCCharacter id="tdTroop_V78J2y30001UX" name="帝国退伍老兵" default_group="Infantry" level="21" is_female="false" occupation="Soldier" culture="Culture.empire">
        <face>
          <BodyProperties version="4" age="35.03" weight="0.5108" build="0.6009" key="001028098000118897495AC5775B27A49B58A06D588C88866F7B839A2A76579902698F2406A03179000000000000000000000000000000000000000012D07006" />
          <BodyPropertiesMax version="4" age="35.03" weight="0.5108" build="0.6009" key="001028098000118897495AC5775B27A49B58A06D588C88866F7B839A2A76579902698F2406A03179000000000000000000000000000000000000000012D07006" />
        </face>
        <skills>
          <skill id="Athletics" value="90"/>
          <skill id="Riding" value="20"/>
          <skill id="OneHanded" value="130"/>
          <skill id="TwoHanded" value="40"/>
          <skill id="Polearm" value="80"/>
          <skill id="Bow" value="30"/>
          <skill id="Crossbow" value="30"/>
          <skill id="Throwing" value="80"/>
        </skills>
        <Equipments>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.imperial_spear_t2"/>
            <equipment slot="Item1" id="Item.empire_sword_2_t3"/>
            <equipment slot="Item2" id="Item.studded_bound_kite_shield"/>
            <equipment slot="Head" id="Item.imperial_open_mail_coif"/>
            <equipment slot="Body" id="Item.empire_horseman_armor"/>
            <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
            <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
          </EquipmentRoster>
          <EquipmentRoster civilian="true">
            <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
            <equipment slot="Body" id="Item.footmans_tunic"/>
            <equipment slot="Leg" id="Item.leather_shoes"/>
          </EquipmentRoster>
        </Equipments>
      </NPCCharacter>
<NPCCharacter id="20250430221152339_CharacterObject_5413" name="帝国仪仗军士" default_group="Infantry" level="26" is_female="false" occupation="Soldier" culture="Culture.empire">
        <face>
          <BodyProperties version="4" age="31.45" weight="0.4428" build="0.3218" key="00088C0D800036D27863B5CA5A67748643946C6938595D77341CC8424CAC75A201957014091D2D75000000000000000000000000000000000000000023204042" />
          <BodyPropertiesMax version="4" age="31.45" weight="0.4428" build="0.3218" key="00088C0D800036D27863B5CA5A67748643946C6938595D77341CC8424CAC75A201957014091D2D75000000000000000000000000000000000000000023204042" />
        </face>
        <skills>
          <skill id="Athletics" value="140"/>
          <skill id="Riding" value="40"/>
          <skill id="OneHanded" value="160"/>
          <skill id="TwoHanded" value="80"/>
          <skill id="Polearm" value="130"/>
          <skill id="Bow" value="60"/>
          <skill id="Crossbow" value="20"/>
          <skill id="Throwing" value="55"/>
        </skills>
        <upgrade_targets>
          <upgrade_target id="NPCCharacter.20250430221601426_CharacterObject_5415"/>
        </upgrade_targets>
        <Equipments>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.empire_lance_3_t5"/>
            <equipment slot="Item1" id="Item.tall_heater_shield"/>
            <equipment slot="Item2" id="Item.empire_mace_3_t4"/>
            <equipment slot="Head" id="Item.empire_battle_crown_west"/>
            <equipment slot="Cape" id="Item.varangian_bra_basic"/>
            <equipment slot="Body" id="Item.empire_legion_b"/>
            <equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
            <equipment slot="Leg" id="Item.plated_strip_boots"/>
          </EquipmentRoster>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.empire_lance_3_t5"/>
            <equipment slot="Item1" id="Item.tall_heater_shield"/>
            <equipment slot="Item2" id="Item.DGYZF"/>
            <equipment slot="Head" id="Item.empire_battle_crown_west"/>
            <equipment slot="Cape" id="Item.varangian_bra_basic"/>
            <equipment slot="Body" id="Item.empire_legion_b"/>
            <equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
            <equipment slot="Leg" id="Item.plated_strip_boots"/>
          </EquipmentRoster>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.empire_lance_3_t5"/>
            <equipment slot="Item1" id="Item.tall_heater_shield"/>
            <equipment slot="Item2" id="Item.empire_noble_sword_1_t5"/>
            <equipment slot="Head" id="Item.empire_battle_crown_west"/>
            <equipment slot="Cape" id="Item.varangian_bra_basic"/>
            <equipment slot="Body" id="Item.empire_legion_b"/>
            <equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
            <equipment slot="Leg" id="Item.plated_strip_boots"/>
          </EquipmentRoster>
          <EquipmentRoster civilian="true">
            <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
            <equipment slot="Cape" id="Item.wrapped_scarf"/>
            <equipment slot="Body" id="Item.long_hemp_tunic"/>
            <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
          </EquipmentRoster>
        </Equipments>
      </NPCCharacter>
<NPCCharacter id="20250430221601426_CharacterObject_5415" name="帝国精英仪仗军士" default_group="Infantry" level="31" is_female="false" occupation="Soldier" culture="Culture.empire">
        <face>
          <BodyProperties version="4" age="31.45" weight="0.6974" build="0.3851" key="00088C0D80001009F68C4A3D450DD617B35CA4B341555C51341CC8428A45753E0176A014071D2D75000000000000000000000000000000000000000020F01042" />
          <BodyPropertiesMax version="4" age="31.45" weight="0.6974" build="0.3851" key="00088C0D80001009F68C4A3D450DD617B35CA4B341555C51341CC8428A45753E0176A014071D2D75000000000000000000000000000000000000000020F01042" />
        </face>
        <skills>
          <skill id="Athletics" value="180"/>
          <skill id="Riding" value="60"/>
          <skill id="OneHanded" value="260"/>
          <skill id="TwoHanded" value="90"/>
          <skill id="Polearm" value="220"/>
          <skill id="Bow" value="40"/>
          <skill id="Crossbow" value="25"/>
          <skill id="Throwing" value="60"/>
        </skills>
        <Equipments>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.empire_lance_3_t5"/>
            <equipment slot="Item1" id="Item.tall_heater_shield"/>
            <equipment slot="Item2" id="Item.empire_mace_3_t4"/>
            <equipment slot="Head" id="Item.empire_battle_crown_west"/>
            <equipment slot="Cape" id="Item.varangian_bra_scale"/>
            <equipment slot="Body" id="Item.empire_plate_vest_armor"/>
            <equipment slot="Gloves" id="Item.northern_brass_bracers"/>
            <equipment slot="Leg" id="Item.plated_strip_boots"/>
          </EquipmentRoster>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.empire_lance_3_t5"/>
            <equipment slot="Item1" id="Item.tall_heater_shield"/>
            <equipment slot="Item2" id="Item.DGYZF"/>
            <equipment slot="Head" id="Item.empire_battle_crown_west"/>
            <equipment slot="Cape" id="Item.varangian_bra_scale"/>
            <equipment slot="Body" id="Item.empire_plate_vest_armor"/>
            <equipment slot="Gloves" id="Item.northern_brass_bracers"/>
            <equipment slot="Leg" id="Item.plated_strip_boots"/>
          </EquipmentRoster>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.empire_lance_3_t5"/>
            <equipment slot="Item1" id="Item.tall_heater_shield"/>
            <equipment slot="Item2" id="Item.empire_noble_sword_1_t5"/>
            <equipment slot="Head" id="Item.empire_battle_crown_west"/>
            <equipment slot="Cape" id="Item.varangian_bra_scale"/>
            <equipment slot="Body" id="Item.empire_plate_vest_armor"/>
            <equipment slot="Gloves" id="Item.northern_brass_bracers"/>
            <equipment slot="Leg" id="Item.plated_strip_boots"/>
          </EquipmentRoster>
          <EquipmentRoster civilian="true">
            <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
            <equipment slot="Body" id="Item.footmans_tunic"/>
            <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
          </EquipmentRoster>
        </Equipments>
      </NPCCharacter>
<NPCCharacter id="tdTroop_V7D4Anf0001Xv" name="库赛特老兵" default_group="Infantry" level="21" is_female="false" occupation="Soldier" culture="Culture.khuzait">
        <face>
          <BodyProperties version="4" age="46.86" weight="0.3969" build="0.5138" key="0018F40F0000375071A9216B5C75914BD304B7977BBD1B73630264128182202304386F4503ED14A0000000000000000000000000000000000000000034687041" />
          <BodyPropertiesMax version="4" age="46.86" weight="0.3969" build="0.5138" key="0018F40F0000375071A9216B5C75914BD304B7977BBD1B73630264128182202304386F4503ED14A0000000000000000000000000000000000000000034687041" />
        </face>
        <skills>
          <skill id="Athletics" value="90"/>
          <skill id="Riding" value="20"/>
          <skill id="OneHanded" value="130"/>
          <skill id="TwoHanded" value="40"/>
          <skill id="Polearm" value="80"/>
          <skill id="Bow" value="30"/>
          <skill id="Crossbow" value="30"/>
          <skill id="Throwing" value="80"/>
        </skills>
        <Equipments>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.eastern_spear_3_t3"/>
            <equipment slot="Item1" id="Item.khuzait_sword_2_t3"/>
            <equipment slot="Item2" id="Item.stronger_footmans_wicker_shield"/>
            <equipment slot="Head" id="Item.plumed_fur_lined_helmet"/>
            <equipment slot="Cape" id="Item.a_khuzait_leather_shoulder_b_b"/>
            <equipment slot="Body" id="Item.khuzait_lamellar_strapped"/>
            <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
            <equipment slot="Leg" id="Item.eastern_leather_boots"/>
          </EquipmentRoster>
          <EquipmentRoster civilian="true">
            <equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
            <equipment slot="Head" id="Item.eastern_cap"/>
            <equipment slot="Body" id="Item.steppe_armor"/>
            <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
            <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
          </EquipmentRoster>
        </Equipments>
      </NPCCharacter>
<NPCCharacter id="tdTroop_UvnVBIa0001Tg" name="叛乱势力新人" default_group="Infantry" level="11" is_female="false" occupation="Soldier" culture="Culture.looters">
        <face>
          <BodyProperties version="4" age="25.46" weight="0.2137" build="0.6998" key="0005780C4014168FB34ED6575D5A78B75887A97B2688C94EA3A6986B975A7B34017A361307A8E36A00000000000000000000000000000000000000004CEC1102" />
          <BodyPropertiesMax version="4" age="25.46" weight="0.2137" build="0.6998" key="0005780C4014168FB34ED6575D5A78B75887A97B2688C94EA3A6986B975A7B34017A361307A8E36A00000000000000000000000000000000000000004CEC1102" />
        </face>
        <skills>
          <skill id="Athletics" value="45"/>
          <skill id="Riding" value="5"/>
          <skill id="OneHanded" value="45"/>
          <skill id="TwoHanded" value="20"/>
          <skill id="Polearm" value="45"/>
          <skill id="Bow" value="20"/>
          <skill id="Crossbow" value="15"/>
          <skill id="Throwing" value="10"/>
        </skills>
        <upgrade_targets>
          <upgrade_target id="NPCCharacter.tdTroop_UvnXMVb0000Lw"/>
        </upgrade_targets>
        <Equipments>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.western_spear_4_t3"/>
            <equipment slot="Item1" id="Item.northern_round_shield"/>
            <equipment slot="Item2" id="Item.empire_sword_1_t2"/>
            <equipment slot="Head" id="Item.northern_fur_cap"/>
            <equipment slot="Body" id="Item.highland_cloth"/>
            <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
            <equipment slot="Leg" id="Item.battania_woodland_boots"/>
          </EquipmentRoster>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
            <equipment slot="Item1" id="Item.northern_round_shield"/>
            <equipment slot="Item2" id="Item.cleaver_sword_t3"/>
            <equipment slot="Head" id="Item.nordic_fur_cap"/>
            <equipment slot="Body" id="Item.highland_cloth"/>
            <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
            <equipment slot="Leg" id="Item.battania_woodland_boots"/>
          </EquipmentRoster>
          <EquipmentRoster civilian="true">
            <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
            <equipment slot="Body" id="Item.tundra_tunic"/>
            <equipment slot="Leg" id="Item.sturgia_boots_a"/>
          </EquipmentRoster>
        </Equipments>
      </NPCCharacter>
<NPCCharacter id="tdTroop_UvnXMVb0000Lw" name="叛乱势力斗士" default_group="Infantry" level="16" is_female="false" occupation="Soldier" culture="Culture.looters">
        <face>
          <BodyProperties version="4" age="27.74" weight="0.5462" build="0.7309" key="000A980C40142181783EC5AF7A588C4A64C27BEEBA605B998984B8788A848981018B861308A6593C00000000000000000000000000000000000000004D146142" />
          <BodyPropertiesMax version="4" age="27.74" weight="0.5462" build="0.7309" key="000A980C40142181783EC5AF7A588C4A64C27BEEBA605B998984B8788A848981018B861308A6593C00000000000000000000000000000000000000004D146142" />
        </face>
        <skills>
          <skill id="Athletics" value="70"/>
          <skill id="Riding" value="30"/>
          <skill id="OneHanded" value="80"/>
          <skill id="TwoHanded" value="30"/>
          <skill id="Polearm" value="75"/>
          <skill id="Bow" value="30"/>
          <skill id="Crossbow" value="10"/>
          <skill id="Throwing" value="40"/>
        </skills>
        <upgrade_targets>
          <upgrade_target id="NPCCharacter.tdTroop_UvnZIds0000L1"/>
        </upgrade_targets>
        <Equipments>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.western_spear_5_t4"/>
            <equipment slot="Item1" id="Item.northern_round_shield"/>
            <equipment slot="Item2" id="Item.tyrhung_sword_t3"/>
            <equipment slot="Head" id="Item.segmented_skullcap_over_padded_cloth"/>
            <equipment slot="Cape" id="Item.wrapped_scarf"/>
            <equipment slot="Body" id="Item.imperial_padded_cloth"/>
            <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
            <equipment slot="Leg" id="Item.mail_chausses"/>
          </EquipmentRoster>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.western_spear_5_t4"/>
            <equipment slot="Item1" id="Item.northern_round_shield"/>
            <equipment slot="Item2" id="Item.small_bit_axe_t2"/>
            <equipment slot="Head" id="Item.segmented_skullcap_over_padded_cloth"/>
            <equipment slot="Cape" id="Item.wrapped_scarf"/>
            <equipment slot="Body" id="Item.desert_padded_cloth"/>
            <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
            <equipment slot="Leg" id="Item.mail_chausses"/>
          </EquipmentRoster>
          <EquipmentRoster civilian="true">
            <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
            <equipment slot="Body" id="Item.tundra_tunic"/>
            <equipment slot="Leg" id="Item.sturgia_boots_a"/>
          </EquipmentRoster>
        </Equipments>
      </NPCCharacter>
<NPCCharacter id="tdTroop_UvnZIds0000L1" name="叛乱势力勇士" default_group="Infantry" level="21" is_female="false" occupation="Soldier" culture="Culture.looters">
        <face>
          <BodyProperties version="4" age="24.41" weight="0.4722" build="0.4684" key="00083C0800143281B797315A7D657466730C7A9772256C49C607A4329B5A506B01777F1307EE393000000000000000000000000000000000000000005CEC8084" />
          <BodyPropertiesMax version="4" age="24.41" weight="0.4722" build="0.4684" key="00083C0800143281B797315A7D657466730C7A9772256C49C607A4329B5A506B01777F1307EE393000000000000000000000000000000000000000005CEC8084" />
        </face>
        <skills>
          <skill id="Athletics" value="110"/>
          <skill id="Riding" value="30"/>
          <skill id="OneHanded" value="125"/>
          <skill id="TwoHanded" value="60"/>
          <skill id="Polearm" value="115"/>
          <skill id="Bow" value="40"/>
          <skill id="Crossbow" value="25"/>
          <skill id="Throwing" value="40"/>
        </skills>
        <upgrade_targets>
          <upgrade_target id="NPCCharacter.tdTroop_Uvnb8jW0001T2"/>
        </upgrade_targets>
        <Equipments>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.eastern_spear_5_t5"/>
            <equipment slot="Item1" id="Item.dawnbreaker_sword_t3"/>
            <equipment slot="Item2" id="Item.viking_round_shield"/>
            <equipment slot="Head" id="Item.sturgia_heavy_cavalary_helmet"/>
            <equipment slot="Cape" id="Item.a_empire_plated_shoulder_a"/>
            <equipment slot="Body" id="Item.battania_woodland_chainmail"/>
            <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
            <equipment slot="Leg" id="Item.mail_chausses"/>
          </EquipmentRoster>
          <EquipmentRoster civilian="true">
            <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
            <equipment slot="Body" id="Item.tundra_tunic"/>
            <equipment slot="Leg" id="Item.sturgia_boots_a"/>
          </EquipmentRoster>
        </Equipments>
      </NPCCharacter>
<NPCCharacter id="tdTroop_Uvnb8jW0001T2" name="叛乱势力精锐勇士" default_group="Infantry" level="26" is_female="false" occupation="Soldier" culture="Culture.looters">
        <face>
          <BodyProperties version="4" age="25.46" weight="0.5262" build="0.6381" key="00133C04C01417C5A2A8918974757459B305975379BA6B53860130326655806B015A8F1305E6369000000000000000000000000000000000000000005CB43104" />
          <BodyPropertiesMax version="4" age="25.46" weight="0.5262" build="0.6381" key="00133C04C01417C5A2A8918974757459B305975379BA6B53860130326655806B015A8F1305E6369000000000000000000000000000000000000000005CB43104" />
        </face>
        <skills>
          <skill id="Athletics" value="135"/>
          <skill id="Riding" value="40"/>
          <skill id="OneHanded" value="140"/>
          <skill id="TwoHanded" value="75"/>
          <skill id="Polearm" value="145"/>
          <skill id="Bow" value="40"/>
          <skill id="Crossbow" value="40"/>
          <skill id="Throwing" value="80"/>
        </skills>
        <Equipments>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.eastern_spear_5_t5"/>
            <equipment slot="Item1" id="Item.heavy_round_shield"/>
            <equipment slot="Item2" id="Item.winds_fury_sword_t3"/>
            <equipment slot="Head" id="Item.closed_desert_helmet_with_mail"/>
            <equipment slot="Cape" id="Item.imperial_studded_strip_shoulders"/>
            <equipment slot="Body" id="Item.sturgian_lamellar_base"/>
            <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
            <equipment slot="Leg" id="Item.plated_strip_boots"/>
          </EquipmentRoster>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.eastern_spear_5_t5"/>
            <equipment slot="Item1" id="Item.heavy_round_shield"/>
            <equipment slot="Item2" id="Item.aserai_mace_4_t4"/>
            <equipment slot="Head" id="Item.closed_desert_helmet_with_mail"/>
            <equipment slot="Cape" id="Item.imperial_studded_strip_shoulders"/>
            <equipment slot="Body" id="Item.sturgian_lamellar_base"/>
            <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
            <equipment slot="Leg" id="Item.plated_strip_boots"/>
          </EquipmentRoster>
          <EquipmentRoster civilian="true">
            <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
            <equipment slot="Body" id="Item.tundra_tunic"/>
            <equipment slot="Leg" id="Item.sturgia_boots_a"/>
          </EquipmentRoster>
        </Equipments>
      </NPCCharacter>
<NPCCharacter id="tdTroop_V8Mx8jp00003k" name="诺德老兵" default_group="Infantry" level="21" is_female="false" occupation="Soldier" culture="Culture.nord">
        <face>
          <BodyProperties version="4" age="45.03" weight="0.6633" build="0.6085" key="0000EC036400019FC19CA17B68757363B30414833181316B4204431189B6504104B9AF450BEE2420000000000000000000000000000000000000000037781000" />
          <BodyPropertiesMax version="4" age="45.03" weight="0.6633" build="0.6085" key="0000EC036400019FC19CA17B68757363B30414833181316B4204431189B6504104B9AF450BEE2420000000000000000000000000000000000000000037781000" />
        </face>
        <skills>
          <skill id="Athletics" value="100"/>
          <skill id="Riding" value="30"/>
          <skill id="OneHanded" value="130"/>
          <skill id="TwoHanded" value="80"/>
          <skill id="Polearm" value="100"/>
          <skill id="Bow" value="60"/>
          <skill id="Crossbow" value="40"/>
          <skill id="Throwing" value="90"/>
        </skills>
        <Equipments>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.nord_spear_2_t3"/>
            <equipment slot="Item1" id="Item.nord_shield_tier_3_a"/>
            <equipment slot="Item2" id="Item.nord_battle_axe_5_t3"/>
            <equipment slot="Head" id="Item.nasal_helmet"/>
            <equipment slot="Body" id="Item.double_belted_leather_armor"/>
            <equipment slot="Gloves" id="Item.nord_casual_bracers"/>
            <equipment slot="Leg" id="Item.strapped_jackboots"/>
          </EquipmentRoster>
          <EquipmentRoster civilian="true">
            <equipment slot="Item0" id="Item.nord_sword_1_t2"/>
            <equipment slot="Body" id="Item.northern_tunic"/>
            <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
          </EquipmentRoster>
        </Equipments>
      </NPCCharacter>
<NPCCharacter id="tdTroop_V78OGkB0000n8" name="斯特吉亚守备兵" default_group="Infantry" level="21" is_female="false" occupation="Soldier" culture="Culture.sturgia">
        <face>
          <BodyProperties version="4" age="39.77" weight="0.5875" build="0.41" key="000514008000094C5CD28E7B9E7886A7A848B75597B7C58B8607743259BAC5A803969F3509ED39C0000000000000000000000000000000000000000057384104" />
          <BodyPropertiesMax version="4" age="39.77" weight="0.5875" build="0.41" key="000514008000094C5CD28E7B9E7886A7A848B75597B7C58B8607743259BAC5A803969F3509ED39C0000000000000000000000000000000000000000057384104" />
        </face>
        <skills>
          <skill id="Athletics" value="90"/>
          <skill id="Riding" value="20"/>
          <skill id="OneHanded" value="130"/>
          <skill id="TwoHanded" value="40"/>
          <skill id="Polearm" value="80"/>
          <skill id="Bow" value="30"/>
          <skill id="Crossbow" value="30"/>
          <skill id="Throwing" value="80"/>
        </skills>
        <Equipments>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.northern_spear_2_t3"/>
            <equipment slot="Item1" id="Item.sturgia_axe_3_t3"/>
            <equipment slot="Item2" id="Item.heavy_round_shield"/>
            <equipment slot="Head" id="Item.spangenhelm_with_leather"/>
            <equipment slot="Body" id="Item.northern_lamellar_armor"/>
            <equipment slot="Gloves" id="Item.highland_gloves"/>
            <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
          </EquipmentRoster>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.northern_spear_2_t3"/>
            <equipment slot="Item1" id="Item.sturgia_sword_3_t3"/>
            <equipment slot="Item2" id="Item.heavy_round_shield"/>
            <equipment slot="Head" id="Item.spangenhelm_with_leather"/>
            <equipment slot="Body" id="Item.northern_lamellar_armor"/>
            <equipment slot="Gloves" id="Item.highland_gloves"/>
            <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
          </EquipmentRoster>
          <EquipmentRoster civilian="true">
            <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
            <equipment slot="Head" id="Item.roughhide_cap"/>
            <equipment slot="Body" id="Item.northern_leather_vest"/>
            <equipment slot="Leg" id="Item.ragged_boots"/>
          </EquipmentRoster>
        </Equipments>
      </NPCCharacter>
<NPCCharacter id="tdTroop_V78Kxy10001Q4" name="瓦兰迪亚驻防兵" default_group="Infantry" level="21" is_female="false" occupation="Soldier" culture="Culture.vlandia">
        <face>
          <BodyProperties version="4" age="38.22" weight="0.2794" build="0.3859" key="0008A004C000130CD7785A599B7D7B68BB5385A25293DA30752176482781963C03964F3409965B4800000000000000000000000000000000000000003B300006" />
          <BodyPropertiesMax version="4" age="38.22" weight="0.2794" build="0.3859" key="0008A004C000130CD7785A599B7D7B68BB5385A25293DA30752176482781963C03964F3409965B4800000000000000000000000000000000000000003B300006" />
        </face>
        <skills>
          <skill id="Athletics" value="90"/>
          <skill id="Riding" value="20"/>
          <skill id="OneHanded" value="130"/>
          <skill id="TwoHanded" value="40"/>
          <skill id="Polearm" value="80"/>
          <skill id="Bow" value="30"/>
          <skill id="Crossbow" value="30"/>
          <skill id="Throwing" value="80"/>
        </skills>
        <Equipments>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.western_spear_4_t3"/>
            <equipment slot="Item1" id="Item.vlandia_sword_2_t3"/>
            <equipment slot="Item2" id="Item.bracketed_heater_shield"/>
            <equipment slot="Head" id="Item.cervelliere_over_padded_cap"/>
            <equipment slot="Body" id="Item.mail_shirt"/>
            <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
            <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
          </EquipmentRoster>
          <EquipmentRoster>
            <equipment slot="Item0" id="Item.western_spear_4_t3"/>
            <equipment slot="Item1" id="Item.vlandia_axe_1_t3"/>
            <equipment slot="Item2" id="Item.bracketed_heater_shield"/>
            <equipment slot="Head" id="Item.cervelliere_over_padded_cap"/>
            <equipment slot="Body" id="Item.mail_shirt"/>
            <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
            <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
          </EquipmentRoster>
          <EquipmentRoster civilian="true">
            <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
            <equipment slot="Body" id="Item.padded_short_coat"/>
            <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
          </EquipmentRoster>
        </Equipments>
      </NPCCharacter>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_vigla_recruit']/upgrade_targets">
    <upgrade_targets>
      <xsl:copy-of select="@*|node()"/>
      <upgrade_target id="NPCCharacter.20250430220301614_CharacterObject_5409"/>
    </upgrade_targets>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_militia_veteran_spearman']/upgrade_targets">
    <upgrade_targets>
      <xsl:copy-of select="@*|node()"/>
      <upgrade_target id="NPCCharacter.tdTroop_V7D5GxB0000S5"/>
    </upgrade_targets>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_militia_veteran_spearman']/upgrade_targets">
    <upgrade_targets>
      <xsl:copy-of select="@*|node()"/>
      <upgrade_target id="NPCCharacter.tdTroop_V78MLmF0000wb"/>
    </upgrade_targets>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_militia_veteran_spearman']/upgrade_targets">
    <upgrade_targets>
      <xsl:copy-of select="@*|node()"/>
      <upgrade_target id="NPCCharacter.tdTroop_V7D4Anf0001Xv"/>
    </upgrade_targets>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_militia_veteran_spearman']/upgrade_targets">
    <upgrade_targets>
      <xsl:copy-of select="@*|node()"/>
      <upgrade_target id="NPCCharacter.tdTroop_V8Mx8jp00003k"/>
    </upgrade_targets>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_militia_veteran_spearman']/upgrade_targets">
    <upgrade_targets>
      <xsl:copy-of select="@*|node()"/>
      <upgrade_target id="NPCCharacter.tdTroop_V78OGkB0000n8"/>
    </upgrade_targets>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_militia_veteran_spearman']/upgrade_targets">
    <upgrade_targets>
      <xsl:copy-of select="@*|node()"/>
      <upgrade_target id="NPCCharacter.tdTroop_V78Kxy10001Q4"/>
    </upgrade_targets>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='looter']/upgrade_targets">
    <upgrade_targets>
      <xsl:copy-of select="@*|node()"/>
      <upgrade_target id="NPCCharacter.tdTroop_UvnVBIa0001Tg"/>
    </upgrade_targets>
  </xsl:template>
</xsl:stylesheet>