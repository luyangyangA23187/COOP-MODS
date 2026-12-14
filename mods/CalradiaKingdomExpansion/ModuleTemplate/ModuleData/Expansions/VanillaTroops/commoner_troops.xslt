<?xml version="1.0" encoding="utf-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:output method="xml" indent="yes" omit-xml-declaration="yes"/>
  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='looter']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="30"/>
        <skill id="Riding" value="0"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Item2" id="Item.throwing_stone"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v2"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.seax"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Body" id="Item.bandit_leather_water_flask"/>
        <equipment slot="Gloves" id="Item.armwraps"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_pickaxe_1_t1"/>
        <equipment slot="Head" id="Item.wrapped_headcloth"/>
        <equipment slot="Body" id="Item.vlandia_bandit_c"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Body" id="Item.torn_bandit_clothes"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_pickaxe_1_t1"/>
        <equipment slot="Head" id="Item.pilgrim_hood"/>
        <equipment slot="Body" id="Item.bandit_gambeson"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Item2" id="Item.throwing_stone"/>
        <equipment slot="Head" id="Item.pilgrim_hood"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.falchion_sword_t2"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v2"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_pitchfork_2_t1"/>
        <equipment slot="Head" id="Item.wrapped_headcloth"/>
        <equipment slot="Body" id="Item.vlandia_bandit_c"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.small_spurred_axe_t2"/>
        <equipment slot="Head" id="Item.wrapped_headcloth"/>
        <equipment slot="Body" id="Item.torn_bandit_clothes"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.falchion_sword_t2"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Head" id="Item.wrapped_headcloth"/>
        <equipment slot="Body" id="Item.bandit_gambeson"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_pitchfork_2_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Head" id="Item.wrapped_headcloth"/>
        <equipment slot="Body" id="Item.tattered_rags"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Head" id="Item.pilgrim_hood"/>
        <equipment slot="Body" id="Item.tattered_rags"/>
        <equipment slot="Gloves" id="Item.armwraps"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_pickaxe_1_t1"/>
        <equipment slot="Item2" id="Item.throwing_stone"/>
        <equipment slot="Body" id="Item.tattered_rags"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Item2" id="Item.throwing_stone"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_highborn_youth']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="20"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="5"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_ranger_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.battania_2hsword_1_t2"/>
        <equipment slot="Head" id="Item.battania_fur_helmet"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.armwraps"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_ranger_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.battania_2haxe_1_t2"/>
        <equipment slot="Head" id="Item.battania_fur_helmet"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.armwraps"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_highborn_warrior']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="30"/>
        <skill id="TwoHanded" value="90"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="10"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.lowland_longbow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.battania_2hsword_2_t3"/>
        <equipment slot="Head" id="Item.roughscale_helmet"/>
        <equipment slot="Cape" id="Item.battania_shoulder_furr"/>
        <equipment slot="Body" id="Item.battanian_chainmail_armor_b"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_hero']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="25"/>
        <skill id="OneHanded" value="60"/>
        <skill id="TwoHanded" value="110"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="130"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="15"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.lowland_longbow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_a"/>
        <equipment slot="Item2" id="Item.bodkin_arrows_a"/>
        <equipment slot="Item3" id="Item.battania_2hsword_3_t3"/>
        <equipment slot="Head" id="Item.ridged_northernhelm"/>
        <equipment slot="Cape" id="Item.battania_shoulder_furr"/>
        <equipment slot="Body" id="Item.battanian_chainmail_armor_d"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Cape" id="Item.battania_cloak"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.battania_woodland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_3_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.ragged_armwraps"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_fian']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="80"/>
        <skill id="TwoHanded" value="130"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="160"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="50"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_longbow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_a"/>
        <equipment slot="Item2" id="Item.bodkin_arrows_a"/>
        <equipment slot="Item3" id="Item.battania_2hsword_5_t4"/>
        <equipment slot="Head" id="Item.battania_earmuff_helmet_c"/>
        <equipment slot="Cape" id="Item.armored_bearskin"/>
        <equipment slot="Body" id="Item.battanian_scale_armor_b"/>
        <equipment slot="Gloves" id="Item.battania_noble_bracers"/>
        <equipment slot="Leg" id="Item.battania_warlord_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_longbow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_a"/>
        <equipment slot="Item2" id="Item.bodkin_arrows_a"/>
        <equipment slot="Item3" id="Item.battania_2hsword_5_t4"/>
        <equipment slot="Head" id="Item.battania_earmuff_helmet_d"/>
        <equipment slot="Cape" id="Item.armored_bearskin"/>
        <equipment slot="Body" id="Item.battanian_scale_armor_b"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_youth']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="15"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="20"/>
        <skill id="TwoHanded" value="5"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item1" id="Item.aserai_sword_1_t2"/>
        <equipment slot="Item2" id="Item.adarga"/>
        <equipment slot="Head" id="Item.trailed_desert_helmet"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item1" id="Item.aserai_mace_2_t2"/>
        <equipment slot="Item2" id="Item.adarga"/>
        <equipment slot="Head" id="Item.trailed_desert_helmet"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item1" id="Item.aserai_sword_2_t2"/>
        <equipment slot="Item2" id="Item.adarga"/>
        <equipment slot="Head" id="Item.trailed_desert_helmet"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.eastern_silk_clothing"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_faris']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="65"/>
        <skill id="Riding" value="100"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="110"/>
        <skill id="Bow" value="25"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_3_t4"/>
        <equipment slot="Item1" id="Item.large_adarga"/>
        <equipment slot="Item2" id="Item.eastern_javelin_3_t4"/>
        <equipment slot="Item3" id="Item.aserai_sword_3_t3"/>
        <equipment slot="Head" id="Item.brass_aserai_helmet_open"/>
        <equipment slot="Cape" id="Item.brass_scale_shoulders"/>
        <equipment slot="Body" id="Item.aserai_scale_armor_on_cloth"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.half_mail_and_plate_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.eastern_silk_clothing"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        <equipment slot="Horse" id="Item.t2_aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        <equipment slot="Horse" id="Item.t2_aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.tied_head_wrapping"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        <equipment slot="Horse" id="Item.t2_aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_veteran_faris']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="160"/>
        <skill id="OneHanded" value="140"/>
        <skill id="TwoHanded" value="50"/>
        <skill id="Polearm" value="130"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="90"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.FLSQQ"/>
        <equipment slot="Item1" id="Item.ornate_adarga"/>
        <equipment slot="Item2" id="Item.eastern_javelin_3_t4"/>
        <equipment slot="Item3" id="Item.aserai_sword_5_t4"/>
        <equipment slot="Head" id="Item.brass_aserai_helmet_closed"/>
        <equipment slot="Cape" id="Item.aserai_scale_shoulder_a"/>
        <equipment slot="Body" id="Item.aserai_scale_armor_on_chain"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.mail_and_plate_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.FLSQQ"/>
        <equipment slot="Item1" id="Item.ornate_adarga"/>
        <equipment slot="Item2" id="Item.eastern_javelin_3_t4"/>
        <equipment slot="Item3" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.brass_aserai_helmet_closed"/>
        <equipment slot="Cape" id="Item.aserai_scale_shoulder_a"/>
        <equipment slot="Body" id="Item.aserai_scale_armor_on_chain"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.mail_and_plate_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.eastern_silk_clothing"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        <equipment slot="Horse" id="Item.t2_aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.half_mail_and_plate_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        <equipment slot="Horse" id="Item.t2_aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.half_mail_and_plate_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.tied_head_wrapping"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        <equipment slot="Horse" id="Item.t2_aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.half_mail_and_plate_barding"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_mameluke_regular']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="70"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.aserai_sword_1_t2"/>
        <equipment slot="Item2" id="Item.bound_desert_round_shield"/>
        <equipment slot="Head" id="Item.loose_wrapped_desert_helmet"/>
        <equipment slot="Cape" id="Item.desert_leather_shoulderpad"/>
        <equipment slot="Body" id="Item.aserai_horseman_armor"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.aserai_axe_2_t2"/>
        <equipment slot="Item2" id="Item.bound_desert_round_shield"/>
        <equipment slot="Head" id="Item.loose_wrapped_desert_helmet"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.aserai_horseman_armor"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.aserai_sword_1_t2"/>
        <equipment slot="Item2" id="Item.bound_desert_round_shield"/>
        <equipment slot="Head" id="Item.loose_wrapped_desert_helmet"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.aserai_horseman_armor"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.eastern_silk_clothing"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.tied_head_wrapping"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_mameluke_cavalry']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="110"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.piercing_arrows"/>
        <equipment slot="Item2" id="Item.aserai_sword_3_t3"/>
        <equipment slot="Item3" id="Item.large_adarga"/>
        <equipment slot="Head" id="Item.desert_helmet_with_mail"/>
        <equipment slot="Cape" id="Item.a_aserai_scale_b_shoulder_b"/>
        <equipment slot="Body" id="Item.aserai_chain_plate_armor_b"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.half_mail_and_plate_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_2_t2"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.layered_robe"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_mameluke_heavy_cavalry']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="130"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="130"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_heavy_bow"/>
        <equipment slot="Item1" id="Item.yddcjj"/>
        <equipment slot="Item2" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Item3" id="Item.ornate_adarga"/>
        <equipment slot="Head" id="Item.emirs_helmet"/>
        <equipment slot="Cape" id="Item.a_aserai_scale_b_shoulder_b"/>
        <equipment slot="Body" id="Item.aserai_chain_plate_armor_a"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        <equipment slot="Horse" id="Item.t2_aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.half_mail_and_plate_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_2_t2"/>
        <equipment slot="Head" id="Item.turban"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_infantry']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="55"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_sword_3_t3"/>
        <equipment slot="Item1" id="Item.desert_oval_shield"/>
        <equipment slot="Item2" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item3" id="Item.eastern_javelin_2_t3"/>
        <equipment slot="Head" id="Item.pointed_skullcap_with_mail"/>
        <equipment slot="Cape" id="Item.a_aserai_scale_b_shoulder_d"/>
        <equipment slot="Body" id="Item.aserai_armor_02_b"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_sword_3_t3"/>
        <equipment slot="Item1" id="Item.desert_oval_shield"/>
        <equipment slot="Item2" id="Item.southern_spear_3_t3"/>
        <equipment slot="Item3" id="Item.eastern_javelin_2_t3"/>
        <equipment slot="Head" id="Item.pointed_skullcap_with_mail"/>
        <equipment slot="Cape" id="Item.a_aserai_scale_b_shoulder_d"/>
        <equipment slot="Body" id="Item.aserai_armor_02_b"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.eastern_silk_clothing"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.tied_head_wrapping"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_veteran_infantry']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="140"/>
        <skill id="TwoHanded" value="70"/>
        <skill id="Polearm" value="130"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Item1" id="Item.southern_oval_shield"/>
        <equipment slot="Item2" id="Item.eastern_spear_4_t4"/>
        <equipment slot="Item3" id="Item.eastern_javelin_3_t4"/>
        <equipment slot="Head" id="Item.southern_lord_helmet"/>
        <equipment slot="Cape" id="Item.a_aserai_scale_b_shoulder_a"/>
        <equipment slot="Body" id="Item.desert_scale_armor"/>
        <equipment slot="Gloves" id="Item.mail_mitten_h"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.desert_cap"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_mameluke_guard']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="110"/>
        <skill id="Riding" value="45"/>
        <skill id="OneHanded" value="60"/>
        <skill id="TwoHanded" value="100"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_2haxe_2_t4"/>
        <equipment slot="Item1" id="Item.southern_throwing_axe_1_t4"/>
        <equipment slot="Head" id="Item.brass_aserai_helmet_open"/>
        <equipment slot="Cape" id="Item.aserai_scale_shoulder_d"/>
        <equipment slot="Body" id="Item.aserai_chain_plate_armor_d"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.eastern_silk_clothing"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.tied_head_wrapping"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='mamluke_palace_guard']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="140"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="80"/>
        <skill id="TwoHanded" value="130"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="130"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_2haxe_2_t4"/>
        <equipment slot="Item1" id="Item.southern_throwing_axe_1_t4"/>
        <equipment slot="Head" id="Item.brass_aserai_helmet_closed"/>
        <equipment slot="Cape" id="Item.aserai_scale_shoulder_e"/>
        <equipment slot="Body" id="Item.aserai_chain_plate_armor_a"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.desert_cap"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.piercing_arrows"/>
        <equipment slot="Item2" id="Item.piercing_arrows"/>
        <equipment slot="Item3" id="Item.aserai_sword_3_t3"/>
        <equipment slot="Head" id="Item.pointed_skullcap_over_laced_coif"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.desert_robe_over_mail"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.piercing_arrows"/>
        <equipment slot="Item2" id="Item.piercing_arrows"/>
        <equipment slot="Item3" id="Item.aserai_mace_3_t3"/>
        <equipment slot="Head" id="Item.pointed_skullcap_over_mail"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.desert_robe_over_mail"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.eastern_silk_clothing"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.tied_head_wrapping"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_master_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="160"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.tribal_bow"/>
        <equipment slot="Item1" id="Item.piercing_arrows"/>
        <equipment slot="Item2" id="Item.piercing_arrows"/>
        <equipment slot="Item3" id="Item.aserai_sword_5_t4"/>
        <equipment slot="Head" id="Item.pointed_skullcap_with_mail"/>
        <equipment slot="Body" id="Item.aserai_archer_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.desert_cap"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_vigla_recruit']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="60"/>
        <skill id="TwoHanded" value="5"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="5"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t3"/>
        <equipment slot="Item1" id="Item.reinforced_flat_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_sword_1_t2"/>
        <equipment slot="Head" id="Item.imperial_mail_coif"/>
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_g"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t3"/>
        <equipment slot="Item1" id="Item.reinforced_flat_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_sword_1_t2"/>
        <equipment slot="Head" id="Item.imperial_open_mail_coif"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_g"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t3"/>
        <equipment slot="Item1" id="Item.reinforced_flat_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_sword_1_t2"/>
        <equipment slot="Head" id="Item.imperial_mail_coif"/>
        <equipment slot="Cape" id="Item.a_empire_plated_shoulder_a"/>
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_g"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_heavy_horseman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="110"/>
        <skill id="OneHanded" value="110"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="150"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="15"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_lance_2_t4"/>
        <equipment slot="Item1" id="Item.heavy_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leatherlame_feathered_spangenhelm_over_mail"/>
        <equipment slot="Cape" id="Item.a_pauldron_cape_c"/>
        <equipment slot="Body" id="Item.imperial_mail_over_leather"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.half_scale_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_lance_2_t4"/>
        <equipment slot="Item1" id="Item.heavy_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.feathered_spangenhelm_over_imperial_coif"/>
        <equipment slot="Cape" id="Item.a_pauldron_cape_c"/>
        <equipment slot="Body" id="Item.imperial_mail_over_leather"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.half_scale_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_lance_2_t4"/>
        <equipment slot="Item1" id="Item.heavy_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leatherlame_feathered_spangenhelm_over_leather"/>
        <equipment slot="Cape" id="Item.a_pauldron_cape_c"/>
        <equipment slot="Body" id="Item.imperial_mail_over_leather"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.half_scale_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.half_scale_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.half_scale_barding"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_cataphract']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="130"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="50"/>
        <skill id="Polearm" value="160"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_lance_3_t5"/>
        <equipment slot="Item1" id="Item.heavy_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_sword_5_t4"/>
        <equipment slot="Head" id="Item.imperial_goggled_helmet"/>
        <equipment slot="Cape" id="Item.imperial_lamellar_shoulders"/>
        <equipment slot="Body" id="Item.imperial_lamellar"/>
        <equipment slot="Gloves" id="Item.decorated_imperial_gauntlets"/>
        <equipment slot="Leg" id="Item.lamellar_plate_boots"/>
        <equipment slot="Horse" id="Item.t3_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.imperial_scale_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_lance_3_t5"/>
        <equipment slot="Item1" id="Item.heavy_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_mace_2_t4"/>
        <equipment slot="Head" id="Item.imperial_goggled_helmet"/>
        <equipment slot="Cape" id="Item.imperial_lamellar_shoulders"/>
        <equipment slot="Body" id="Item.imperial_lamellar"/>
        <equipment slot="Gloves" id="Item.decorated_imperial_gauntlets"/>
        <equipment slot="Leg" id="Item.lamellar_plate_boots"/>
        <equipment slot="Horse" id="Item.t3_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.imperial_scale_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_lance_3_t5"/>
        <equipment slot="Item1" id="Item.heavy_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_sword_4_t4"/>
        <equipment slot="Head" id="Item.imperial_goggled_helmet"/>
        <equipment slot="Cape" id="Item.imperial_lamellar_shoulders"/>
        <equipment slot="Body" id="Item.imperial_lamellar"/>
        <equipment slot="Gloves" id="Item.decorated_imperial_gauntlets"/>
        <equipment slot="Leg" id="Item.lamellar_plate_boots"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_equite']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="70"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="10"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="10"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_5_t4"/>
        <equipment slot="Item1" id="Item.light_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.ironlame_feathered_spangenhelm"/>
        <equipment slot="Cape" id="Item.a_khuzait_leather_shoulder_b_a"/>
        <equipment slot="Body" id="Item.eastern_studded_leather"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_cavalier_boots"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_5_t4"/>
        <equipment slot="Item1" id="Item.light_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_sword_3_t3"/>
        <equipment slot="Head" id="Item.ironlame_feathered_spangenhelm"/>
        <equipment slot="Cape" id="Item.a_khuzait_leather_shoulder_b_a"/>
        <equipment slot="Body" id="Item.eastern_studded_leather"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_cavalier_boots"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_vanguard']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="140"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="135"/>
        <skill id="Bow" value="25"/>
        <skill id="Crossbow" value="60"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_lance_2_t4"/>
        <equipment slot="Item1" id="Item.wide_heater_shield"/>
        <equipment slot="Item2" id="Item.vlandia_sword_4_t4"/>
        <equipment slot="Head" id="Item.visored_helmet_over_mail_coif"/>
        <equipment slot="Cape" id="Item.chainmail_shoulder_armor"/>
        <equipment slot="Body" id="Item.red_coat_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.t3_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.chain_horse_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        <equipment slot="Horse" id="Item.t2_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.halfchain_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        <equipment slot="Horse" id="Item.t2_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.halfchain_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        <equipment slot="Horse" id="Item.t2_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.halfchain_barding"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_cavalry']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="120"/>
        <skill id="OneHanded" value="90"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="110"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_lance_2_t4"/>
        <equipment slot="Item1" id="Item.small_flat_heater_shield"/>
        <equipment slot="Item2" id="Item.vlandia_sword_4_t4"/>
        <equipment slot="Head" id="Item.nasal_helmet_over_mail"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.vlandia_chainmail"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.halfchain_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        <equipment slot="Horse" id="Item.t2_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.light_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        <equipment slot="Horse" id="Item.t2_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.light_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        <equipment slot="Horse" id="Item.t2_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.light_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_falxman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="45"/>
        <skill id="OneHanded" value="60"/>
        <skill id="TwoHanded" value="100"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_2hsword_6"/>
        <equipment slot="Item1" id="Item.highland_throwing_axe_1_t2"/>
        <equipment slot="Head" id="Item.tall_helmet"/>
        <equipment slot="Cape" id="Item.battania_shoulder_strap_cloak"/>
        <equipment slot="Body" id="Item.buckled_wildsman_armor"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_2hsword_6"/>
        <equipment slot="Item1" id="Item.woodland_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.tall_helmet"/>
        <equipment slot="Cape" id="Item.battania_shoulder_strap"/>
        <equipment slot="Body" id="Item.buckled_wildsman_armor"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Cape" id="Item.battania_cloak"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.battania_woodland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_3_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.ragged_armwraps"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_veteran_falxman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="80"/>
        <skill id="TwoHanded" value="130"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="120"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_2hsword_4_t4"/>
        <equipment slot="Item1" id="Item.woodland_throwing_axe_1_t1"/>
        <equipment slot="Item2" id="Item.woodland_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.ridged_northernhelm"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.kilt_over_plated_leather"/>
        <equipment slot="Gloves" id="Item.battania_noble_bracers"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Cape" id="Item.battania_cloak"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.battania_woodland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_3_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.ragged_armwraps"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_raider']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="70"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_2hsword_1_t2"/>
        <equipment slot="Item1" id="Item.celtic_throwing_dagger"/>
        <equipment slot="Head" id="Item.battania_fur_helmet"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_2haxe_1_t2"/>
        <equipment slot="Item1" id="Item.celtic_throwing_dagger"/>
        <equipment slot="Head" id="Item.battania_fur_helmet"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_2haxe_1_t2"/>
        <equipment slot="Item1" id="Item.celtic_throwing_dagger"/>
        <equipment slot="Head" id="Item.battania_fur_helmet"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_berzerker']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="45"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="110"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="50"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_2haxe_1_t4"/>
        <equipment slot="Item1" id="Item.sturgia_sword_5_t4"/>
        <equipment slot="Head" id="Item.sturgian_helmet_open"/>
        <equipment slot="Body" id="Item.nordic_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_2haxe_1_t4"/>
        <equipment slot="Item1" id="Item.sturgia_sword_5_t4"/>
        <equipment slot="Head" id="Item.sturgian_helmet_open"/>
        <equipment slot="Body" id="Item.nordic_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.northern_brass_bracers"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_2haxe_1_t4"/>
        <equipment slot="Item1" id="Item.sturgia_sword_5_t4"/>
        <equipment slot="Head" id="Item.sturgian_helmet_open"/>
        <equipment slot="Body" id="Item.nordic_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_ulfhednar']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="150"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="80"/>
        <skill id="TwoHanded" value="150"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="130"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_2haxe_1_t4"/>
        <equipment slot="Item1" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Item2" id="Item.sturgia_sword_4_t4"/>
        <equipment slot="Head" id="Item.sturgian_helmet_closed"/>
        <equipment slot="Cape" id="Item.mail_shoulders"/>
        <equipment slot="Body" id="Item.sturgian_chainmale_longsleeve"/>
        <equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_2haxe_1_t4"/>
        <equipment slot="Item1" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Item2" id="Item.sturgia_sword_4_t4"/>
        <equipment slot="Head" id="Item.sturgian_helmet_closed"/>
        <equipment slot="Cape" id="Item.mail_shoulders"/>
        <equipment slot="Body" id="Item.sturgian_chainmale_longsleeve"/>
        <equipment slot="Gloves" id="Item.northern_brass_bracers"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="45"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_spear_2_t3"/>
        <equipment slot="Item1" id="Item.heavy_round_shield"/>
        <equipment slot="Item2" id="Item.sturgia_sword_4_t4"/>
        <equipment slot="Item3" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.sturgian_helmet_open"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.sturgian_chainmale_shortsleeve"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_spear_2_t3"/>
        <equipment slot="Item1" id="Item.heavy_round_shield"/>
        <equipment slot="Item2" id="Item.sturgia_axe_3_t3"/>
        <equipment slot="Item3" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.sturgian_helmet_open"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.sturgian_chainmale_shortsleeve"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_shock_troop']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="45"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="145"/>
        <skill id="Bow" value="75"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_sword_5_t5"/>
        <equipment slot="Item1" id="Item.YZKYM"/>
        <equipment slot="Item2" id="Item.sturgia_infantry_shield_a"/>
        <equipment slot="Head" id="Item.sturgian_helmet_b_close"/>
        <equipment slot="Cape" id="Item.brass_lamellar_shoulder_white"/>
        <equipment slot="Body" id="Item.sturgian_lamellar_fortified"/>
        <equipment slot="Gloves" id="northern_plated_gloves"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steel_mace_t3"/>
        <equipment slot="Item1" id="Item.YZKYM"/>
        <equipment slot="Item2" id="Item.sturgia_infantry_shield_a"/>
        <equipment slot="Head" id="Item.sturgian_helmet_b_close"/>
        <equipment slot="Cape" id="Item.brass_lamellar_shoulder_white"/>
        <equipment slot="Body" id="Item.sturgian_lamellar_fortified"/>
        <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_sword_4_t4"/>
        <equipment slot="Item1" id="Item.YZKYM"/>
        <equipment slot="Item2" id="Item.sturgia_infantry_shield_a"/>
        <equipment slot="Head" id="Item.sturgian_helmet_b_close"/>
        <equipment slot="Cape" id="Item.brass_lamellar_shoulder_white"/>
        <equipment slot="Body" id="Item.sturgian_lamellar_fortified"/>
        <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_veteran_warrior']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="130"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_4_t4"/>
        <equipment slot="Item1" id="Item.sturgia_infantry_shield_b"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t3"/>
        <equipment slot="Item3" id="Item.nord_throwing_axe_1_t3"/>
        <equipment slot="Head" id="Item.lendman_helmet_over_mail"/>
        <equipment slot="Cape" id="Item.nord_shoulder_a"/>
        <equipment slot="Body" id="Item.sturgian_lamellar_base"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_veteran_bowman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="120"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="140"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_b"/>
        <equipment slot="Item2" id="Item.bodkin_arrows_b"/>
        <equipment slot="Item3" id="Item.sturgia_sword_4_t4"/>
        <equipment slot="Head" id="Item.sturgian_helmet_b_open"/>
        <equipment slot="Body" id="Item.nordic_sloven_over_mail"/>
        <equipment slot="Gloves" id="Item.northern_brass_bracers"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_b"/>
        <equipment slot="Item2" id="Item.bodkin_arrows_b"/>
        <equipment slot="Item3" id="Item.sturgia_sword_5_t5"/>
        <equipment slot="Head" id="Item.sturgian_helmet_b_open"/>
        <equipment slot="Body" id="Item.nordic_sloven_over_mail"/>
        <equipment slot="Gloves" id="Item.northern_brass_bracers"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_hunter']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="60"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="80"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.mountain_hunting_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Head" id="Item.nasalhelm_over_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.mountain_hunting_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Head" id="Item.nasalhelm_over_leather"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.mountain_hunting_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.sturgia_sword_3_t3"/>
        <equipment slot="Head" id="Item.spangenhelm_with_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="50"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="25"/>
        <skill id="Throwing" value="45"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nordic_shortbow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.sturgia_sword_5_t4"/>
        <equipment slot="Head" id="Item.nasalhelm_over_mail"/>
        <equipment slot="Cape" id="Item.fur_cloak_b"/>
        <equipment slot="Body" id="Item.northern_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.northern_plated_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nordic_shortbow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.sturgia_axe_3_t3"/>
        <equipment slot="Head" id="Item.nasalhelm_over_mail"/>
        <equipment slot="Body" id="Item.northern_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.northern_plated_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nordic_shortbow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.sturgia_axe_3_t3"/>
        <equipment slot="Head" id="Item.nasalhelm_over_mail"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.northern_plated_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_hardened_brigand']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="100"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_spear_2_t3"/>
        <equipment slot="Item1" id="Item.western_riders_kite_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_2_t3"/>
        <equipment slot="Item3" id="Item.sturgia_sword_4_t4"/>
        <equipment slot="Head" id="Item.sturgia_heavy_cavalary_helmet"/>
        <equipment slot="Cape" id="Item.a_brass_lamellar_shoulder_white_b"/>
        <equipment slot="Body" id="Item.sturgian_lamellar_gambeson"/>
        <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.sturgia_horse"/>
        <equipment slot="HorseHarness" id="Item.northern_ring_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_spear_2_t3"/>
        <equipment slot="Item1" id="Item.western_riders_kite_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_2_t3"/>
        <equipment slot="Item3" id="Item.sturgia_axe_3_t3"/>
        <equipment slot="Head" id="Item.sturgia_heavy_cavalary_helmet"/>
        <equipment slot="Cape" id="Item.a_brass_lamellar_shoulder_white_b"/>
        <equipment slot="Body" id="Item.sturgian_lamellar_gambeson"/>
        <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.sturgia_horse"/>
        <equipment slot="HorseHarness" id="Item.northern_ring_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_horse_raider']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="130"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="130"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.YZKYM"/>
        <equipment slot="Item1" id="Item.ironrim_riders_kite_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_3_t4"/>
        <equipment slot="Item3" id="Item.sturgia_sword_5_t5"/>
        <equipment slot="Head" id="Item.northern_warlord_helmet"/>
        <equipment slot="Cape" id="Item.brass_lamellar_shoulder_white"/>
        <equipment slot="Body" id="Item.sturgian_lamellar_gambeson_heavy"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_sturgia_horse"/>
        <equipment slot="HorseHarness" id="Item.northern_ring_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.YZKYM"/>
        <equipment slot="Item1" id="Item.ironrim_riders_kite_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_3_t4"/>
        <equipment slot="Item3" id="Item.sturgia_axe_4_t4"/>
        <equipment slot="Head" id="Item.northern_warlord_helmet"/>
        <equipment slot="Cape" id="Item.brass_lamellar_shoulder_white"/>
        <equipment slot="Body" id="Item.sturgian_lamellar_gambeson_heavy"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_sturgia_horse"/>
        <equipment slot="HorseHarness" id="Item.northern_ring_barding"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='varyag_veteran']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="120"/>
        <skill id="TwoHanded" value="35"/>
        <skill id="Polearm" value="90"/>
        <skill id="Bow" value="25"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_sword_4_t4"/>
        <equipment slot="Item1" id="Item.heavy_round_shield"/>
        <equipment slot="Item2" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Item3" id="Item.YZKYM"/>
        <equipment slot="Head" id="Item.sturgian_helmet_open"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_sloven_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_sword_4_t4"/>
        <equipment slot="Item1" id="Item.heavy_round_shield"/>
        <equipment slot="Item2" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Item3" id="Item.YZKYM"/>
        <equipment slot="Head" id="Item.sturgian_helmet_open"/>
        <equipment slot="Body" id="Item.nordic_sloven_over_mail"/>
        <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_4_t4"/>
        <equipment slot="Item1" id="Item.heavy_round_shield"/>
        <equipment slot="Item2" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Item3" id="Item.YZKYM"/>
        <equipment slot="Head" id="Item.sturgian_helmet_open"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_sloven_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='druzhinnik']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="120"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="140"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_lance_1_t4"/>
        <equipment slot="Item1" id="Item.steel_druzhinnik_kite_shield"/>
        <equipment slot="Item2" id="Item.battle_axe_t4"/>
        <equipment slot="Item3" id="Item.northern_javelin_3_t4"/>
        <equipment slot="Head" id="Item.sturgian_helmet_b_open"/>
        <equipment slot="Cape" id="Item.brass_lamellar_shoulder_white"/>
        <equipment slot="Body" id="Item.sturgian_lamellar_base"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_sturgia_horse"/>
        <equipment slot="HorseHarness" id="Item.chain_horse_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_lance_1_t4"/>
        <equipment slot="Item1" id="Item.steel_druzhinnik_kite_shield"/>
        <equipment slot="Item2" id="Item.sturgia_sword_4_t4"/>
        <equipment slot="Item3" id="Item.northern_javelin_3_t4"/>
        <equipment slot="Head" id="Item.sturgian_helmet_b_open"/>
        <equipment slot="Cape" id="Item.brass_lamellar_shoulder_white"/>
        <equipment slot="Body" id="Item.sturgian_lamellar_base"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_sturgia_horse"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_oathsworn']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="130"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_spear_4_t4"/>
        <equipment slot="Item1" id="Item.highland_riders_shield"/>
        <equipment slot="Item2" id="Item.battania_axe_2_t4"/>
        <equipment slot="Item3" id="Item.woodland_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.ridged_northernhelm"/>
        <equipment slot="Cape" id="Item.battania_shoulder_furr"/>
        <equipment slot="Body" id="Item.battania_mercenary_armor"/>
        <equipment slot="Gloves" id="Item.northern_brass_bracers"/>
        <equipment slot="Leg" id="Item.battania_warlord_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_spear_4_t4"/>
        <equipment slot="Item1" id="Item.highland_riders_shield"/>
        <equipment slot="Item2" id="Item.battania_axe_2_t4"/>
        <equipment slot="Item3" id="Item.woodland_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.battania_earmuff_helmet_d"/>
        <equipment slot="Cape" id="Item.battania_shoulder_furr"/>
        <equipment slot="Body" id="Item.battania_mercenary_armor"/>
        <equipment slot="Gloves" id="Item.northern_brass_bracers"/>
        <equipment slot="Leg" id="Item.battania_warlord_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Cape" id="Item.battania_cloak"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.battania_woodland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_3_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.ragged_armwraps"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_picked_warrior']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="110"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="110"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="55"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_spear_3_t3"/>
        <equipment slot="Item1" id="Item.highland_scouts_shield"/>
        <equipment slot="Item2" id="Item.battania_noble_sword_2_t5"/>
        <equipment slot="Head" id="Item.battania_earmuff_helmet_c"/>
        <equipment slot="Cape" id="Item.battania_shoulder_strap_cloak"/>
        <equipment slot="Body" id="Item.battania_woodland_chainmail"/>
        <equipment slot="Gloves" id="Item.battania_noble_bracers"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_spear_3_t3"/>
        <equipment slot="Item1" id="Item.highland_scouts_shield"/>
        <equipment slot="Item2" id="Item.battania_noble_sword_2_t5"/>
        <equipment slot="Head" id="Item.battania_earmuff_helmet_a"/>
        <equipment slot="Body" id="Item.battania_woodland_chainmail"/>
        <equipment slot="Gloves" id="Item.battania_noble_bracers"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_spear_3_t3"/>
        <equipment slot="Item1" id="Item.highland_scouts_shield"/>
        <equipment slot="Item2" id="Item.battania_noble_sword_2_t5"/>
        <equipment slot="Head" id="Item.tall_helmet"/>
        <equipment slot="Cape" id="Item.battania_shoulder_strap_cloak"/>
        <equipment slot="Body" id="Item.battania_woodland_chainmail"/>
        <equipment slot="Gloves" id="Item.battania_noble_bracers"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_scout']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="45"/>
        <skill id="Riding" value="100"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_spear_3_t3"/>
        <equipment slot="Item1" id="Item.battania_targe_b"/>
        <equipment slot="Item2" id="Item.woodland_axe_t3"/>
        <equipment slot="Head" id="Item.helmet_with_faceguard"/>
        <equipment slot="Cape" id="Item.battania_cloak_furr"/>
        <equipment slot="Body" id="Item.battanian_scale_armor_b"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        <equipment slot="Horse" id="Item.battania_horse"/>
        <equipment slot="HorseHarness" id="Item.battania_horse_harness_halfscaled"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_spear_3_t3"/>
        <equipment slot="Item1" id="Item.battania_targe_b"/>
        <equipment slot="Item2" id="Item.battania_sword_3_t3"/>
        <equipment slot="Head" id="Item.helmet_with_faceguard"/>
        <equipment slot="Cape" id="Item.battania_shoulder_furr"/>
        <equipment slot="Body" id="Item.battanian_scale_armor_b"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        <equipment slot="Horse" id="Item.battania_horse"/>
        <equipment slot="HorseHarness" id="Item.battania_horse_harness_halfscaled"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_horseman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="130"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="130"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_spear_t2"/>
        <equipment slot="Item1" id="Item.battania_shield_targe_a"/>
        <equipment slot="Item2" id="Item.battania_axe_2_t4"/>
        <equipment slot="Head" id="Item.plumed_helmet"/>
        <equipment slot="Cape" id="Item.battania_warlord_pauldrons"/>
        <equipment slot="Body" id="Item.battania_warlord_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.battania_warlord_boots"/>
        <equipment slot="Horse" id="Item.t2_battania_horse"/>
        <equipment slot="HorseHarness" id="Item.battania_horse_harness_scaled"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_spear_t2"/>
        <equipment slot="Item1" id="Item.battania_shield_targe_a"/>
        <equipment slot="Item2" id="Item.battania_sword_4_t4"/>
        <equipment slot="Head" id="Item.plumed_helmet"/>
        <equipment slot="Cape" id="Item.battania_warlord_pauldrons"/>
        <equipment slot="Body" id="Item.battania_warlord_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.battania_warlord_boots"/>
        <equipment slot="Horse" id="Item.t2_battania_horse"/>
        <equipment slot="HorseHarness" id="Item.battania_horse_harness_scaled"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.burlap_waistcoat"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.rough_tied_boots"/>
        <equipment slot="Horse" id="Item.t2_battania_horse"/>
        <equipment slot="HorseHarness" id="Item.battania_horse_harness_halfscaled"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Head" id="Item.wrapped_headcloth"/>
        <equipment slot="Body" id="Item.studded_fur_armor"/>
        <equipment slot="Gloves" id="Item.roughtied_leather_bracers"/>
        <equipment slot="Leg" id="Item.turndown_leather_boots"/>
        <equipment slot="Horse" id="Item.t2_battania_horse"/>
        <equipment slot="HorseHarness" id="Item.battania_horse_harness_halfscaled"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Body" id="Item.burlap_waistcoat"/>
        <equipment slot="Gloves" id="Item.ragged_armwraps"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        <equipment slot="Horse" id="Item.t2_battania_horse"/>
        <equipment slot="HorseHarness" id="Item.battania_horse_harness_halfscaled"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_clanwarrior']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_1_t2" />
        <equipment slot="Item1" id="Item.battania_targe_b" />
        <equipment slot="Item2" id="Item.battania_sword_1_t2" />
        <equipment slot="Item3" id="Item.celtic_throwing_dagger" />
        <equipment slot="Head" id="Item.thinhide_coif" />
        <equipment slot="Cape" id="Item.battania_civil_cape" />
        <equipment slot="Body" id="Item.highland_cloth" />
        <equipment slot="Gloves" id="Item.armwraps" />
        <equipment slot="Leg" id="Item.battania_leather_boots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_2_t2" />
        <equipment slot="Item1" id="Item.battania_targe_b" />
        <equipment slot="Item2" id="Item.battania_mace_2_t2" />
        <equipment slot="Item3" id="Item.celtic_throwing_dagger" />
        <equipment slot="Head" id="Item.thinhide_coif" />
        <equipment slot="Cape" id="Item.battania_civil_cape" />
        <equipment slot="Body" id="Item.highland_cloth" />
        <equipment slot="Gloves" id="Item.armwraps" />
        <equipment slot="Leg" id="Item.battania_leather_boots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_2_t2" />
        <equipment slot="Item1" id="Item.battania_targe_b" />
        <equipment slot="Item2" id="Item.battania_axe_1_t2" />
        <equipment slot="Item3" id="Item.celtic_throwing_dagger" />
        <equipment slot="Head" id="Item.thinhide_coif" />
        <equipment slot="Cape" id="Item.battania_civil_cape" />
        <equipment slot="Body" id="Item.highland_cloth" />
        <equipment slot="Gloves" id="Item.armwraps" />
        <equipment slot="Leg" id="Item.battania_leather_boots" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Body" id="Item.battania_light_armor_b"/>
        <equipment slot="Gloves" id="Item.armwraps"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Body" id="Item.bandit_gambeson"/>
        <equipment slot="Gloves" id="Item.strapped_leather_bracers"/>
        <equipment slot="Leg" id="Item.turndown_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Head" id="Item.wrapped_headcloth"/>
        <equipment slot="Body" id="Item.bandit_gambeson"/>
        <equipment slot="Gloves" id="Item.guarded_armwraps"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_veteran_skirmisher']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="95"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="65"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="105"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_axe_t3"/>
        <equipment slot="Item1" id="Item.battania_large_shield_c"/>
        <equipment slot="Item2" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Item3" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Head" id="Item.battania_earmuff_helmet_d"/>
        <equipment slot="Cape" id="Item.rough_bearskin"/>
        <equipment slot="Body" id="Item.ranger_mail"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_sword_3_t3"/>
        <equipment slot="Item1" id="Item.battania_large_shield_c"/>
        <equipment slot="Item2" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Item3" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Head" id="Item.tall_helmet"/>
        <equipment slot="Cape" id="Item.rough_bearskin"/>
        <equipment slot="Body" id="Item.ranger_mail"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Cape" id="Item.battania_cloak"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.battania_woodland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_3_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.ragged_armwraps"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_wildling']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="140"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="125"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="135"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_noble_sword_2_t5"/>
        <equipment slot="Item1" id="Item.battania_large_shield_b"/>
        <equipment slot="Item2" id="Item.western_javelin_3_t4"/>
        <equipment slot="Item3" id="Item.western_javelin_3_t4"/>
        <equipment slot="Head" id="Item.ridged_northernhelm"/>
        <equipment slot="Cape" id="Item.fur_cloak_c"/>
        <equipment slot="Body" id="Item.battania_mercenary_armor"/>
        <equipment slot="Gloves" id="Item.battania_noble_bracers"/>
        <equipment slot="Leg" id="Item.battania_warlord_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_noble_sword_2_t5"/>
        <equipment slot="Item1" id="Item.battania_large_shield_b"/>
        <equipment slot="Item2" id="Item.western_javelin_3_t4"/>
        <equipment slot="Item3" id="Item.western_javelin_3_t4"/>
        <equipment slot="Head" id="Item.battania_earmuff_helmet_d"/>
        <equipment slot="Cape" id="Item.fur_cloak_c"/>
        <equipment slot="Body" id="Item.battania_mercenary_armor"/>
        <equipment slot="Gloves" id="Item.battania_noble_bracers"/>
        <equipment slot="Leg" id="Item.battania_warlord_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Cape" id="Item.battania_cloak"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.battania_woodland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_3_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.ragged_armwraps"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_mounted_skirmisher']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="130"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="150"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_sword_4_t4"/>
        <equipment slot="Item1" id="Item.battania_shield_targe_a"/>
        <equipment slot="Item2" id="Item.western_javelin_3_t4"/>
        <equipment slot="Item3" id="Item.western_javelin_3_t4"/>
        <equipment slot="Head" id="Item.ridged_northernhelm"/>
        <equipment slot="Cape" id="Item.fur_cloak_a"/>
        <equipment slot="Body" id="Item.western_scale_mail"/>
        <equipment slot="Gloves" id="Item.battania_warlord_bracers"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        <equipment slot="Horse" id="Item.t2_battania_horse"/>
        <equipment slot="HorseHarness" id="Item.battania_horse_harness_scaled"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_axe_2_t4"/>
        <equipment slot="Item1" id="Item.battania_shield_targe_a"/>
        <equipment slot="Item2" id="Item.western_javelin_3_t4"/>
        <equipment slot="Item3" id="Item.western_javelin_3_t4"/>
        <equipment slot="Head" id="Item.ridged_northernhelm"/>
        <equipment slot="Cape" id="Item.fur_cloak_a"/>
        <equipment slot="Body" id="Item.western_scale_mail"/>
        <equipment slot="Gloves" id="Item.battania_warlord_bracers"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        <equipment slot="Horse" id="Item.t2_battania_horse"/>
        <equipment slot="HorseHarness" id="Item.battania_horse_harness_scaled"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.burlap_waistcoat"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.rough_tied_boots"/>
        <equipment slot="Horse" id="Item.t2_battania_horse"/>
        <equipment slot="HorseHarness" id="Item.battania_horse_harness_halfscaled"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Head" id="Item.wrapped_headcloth"/>
        <equipment slot="Body" id="Item.studded_fur_armor"/>
        <equipment slot="Gloves" id="Item.roughtied_leather_bracers"/>
        <equipment slot="Leg" id="Item.turndown_leather_boots"/>
        <equipment slot="Horse" id="Item.t2_battania_horse"/>
        <equipment slot="HorseHarness" id="Item.battania_horse_harness_halfscaled"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Body" id="Item.burlap_waistcoat"/>
        <equipment slot="Gloves" id="Item.ragged_armwraps"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        <equipment slot="Horse" id="Item.t2_battania_horse"/>
        <equipment slot="HorseHarness" id="Item.battania_horse_harness_halfscaled"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_veteran_infantryman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="45"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_5_t4"/>
        <equipment slot="Item1" id="Item.reinforced_kite_shield"/>
        <equipment slot="Item2" id="Item.imperial_throwing_spear_1_t4"/>
        <equipment slot="Head" id="Item.heavy_nasalhelm_over_laced_cloth"/>
        <equipment slot="Cape" id="Item.imperial_studded_strip_shoulders"/>
        <equipment slot="Body" id="Item.empire_legion_a"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_5_t4"/>
        <equipment slot="Item1" id="Item.reinforced_kite_shield"/>
        <equipment slot="Item2" id="Item.imperial_throwing_spear_1_t4"/>
        <equipment slot="Head" id="Item.heavy_nasalhelm_over_imperial_leather"/>
        <equipment slot="Cape" id="Item.imperial_studded_strip_shoulders"/>
        <equipment slot="Body" id="Item.empire_legion_a"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_5_t4"/>
        <equipment slot="Item1" id="Item.reinforced_kite_shield"/>
        <equipment slot="Item2" id="Item.imperial_throwing_spear_1_t4"/>
        <equipment slot="Head" id="Item.heavy_nasalhelm_over_laced_cloth"/>
        <equipment slot="Cape" id="Item.varangian_bra_basic"/>
        <equipment slot="Body" id="Item.empire_legion_a"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_legionary']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="130"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="60"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_5_t4"/>
        <equipment slot="Item1" id="Item.stronger_reinforced_kite_shield"/>
        <equipment slot="Item2" id="Item.imperial_throwing_spear_1_t4"/>
        <equipment slot="Head" id="Item.empire_helmet_with_metal_strips"/>
        <equipment slot="Cape" id="Item.imperial_lamellar_shoulders"/>
        <equipment slot="Body" id="Item.lamellar_with_scale_skirt"/>
        <equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_mace_3_t4"/>
        <equipment slot="Item1" id="Item.stronger_reinforced_kite_shield"/>
        <equipment slot="Item2" id="Item.imperial_throwing_spear_1_t4"/>
        <equipment slot="Head" id="Item.empire_helmet_with_metal_strips"/>
        <equipment slot="Cape" id="Item.imperial_lamellar_shoulders"/>
        <equipment slot="Body" id="Item.lamellar_with_scale_skirt"/>
        <equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_menavliaton']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="45"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_polearm_1_t4"/>
        <equipment slot="Item1" id="Item.empire_sword_4_t4"/>
        <equipment slot="Head" id="Item.imperial_nasal_helm"/>
        <equipment slot="Cape" id="Item.varangian_bra_padded"/>
        <equipment slot="Body" id="Item.imperial_mail_over_leather"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_polearm_1_t4"/>
        <equipment slot="Item1" id="Item.empire_sword_4_t4"/>
        <equipment slot="Head" id="Item.leatherlame_nasalhelm_over_imperial_leather"/>
        <equipment slot="Cape" id="Item.varangian_bra_padded"/>
        <equipment slot="Body" id="Item.imperial_mail_over_leather"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_polearm_1_t4"/>
        <equipment slot="Item1" id="Item.empire_sword_4_t4"/>
        <equipment slot="Head" id="Item.leatherlame_nasalhelm_over_imperial_mail"/>
        <equipment slot="Cape" id="Item.varangian_bra_padded"/>
        <equipment slot="Body" id="Item.imperial_mail_over_leather"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_trained_infantryman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="30"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_2_t3" />
        <equipment slot="Item1" id="Item.qxtm" />
        <equipment slot="Item2" id="Item.studded_bound_kite_shield" />
        <equipment slot="Head" id="Item.imperial_mail_coif" />
        <equipment slot="Cape" id="Item.a_empire_plated_shoulder_a" />
        <equipment slot="Body" id="Item.imperial_padded_cloth" />
        <equipment slot="Gloves" id="Item.padded_mitten" />
        <equipment slot="Leg" id="Item.leather_cavalier_boots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_3_t3" />
        <equipment slot="Item1" id="Item.qxtm" />
        <equipment slot="Item2" id="Item.studded_bound_kite_shield" />
        <equipment slot="Head" id="Item.imperial_mail_coif" />
        <equipment slot="Cape" id="Item.empire_warrior_padded_armor_shoulder" />
        <equipment slot="Body" id="Item.imperial_padded_cloth" />
        <equipment slot="Gloves" id="Item.padded_mitten" />
        <equipment slot="Leg" id="Item.leather_cavalier_boots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_3_t3" />
        <equipment slot="Item1" id="Item.qxtm" />
        <equipment slot="Item2" id="Item.studded_bound_kite_shield" />
        <equipment slot="Head" id="Item.imperial_open_mail_coif" />
        <equipment slot="Cape" id="Item.a_empire_plated_shoulder_a" />
        <equipment slot="Body" id="Item.imperial_padded_cloth" />
        <equipment slot="Gloves" id="Item.padded_mitten" />
        <equipment slot="Leg" id="Item.leather_cavalier_boots" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_palatine_guard']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="140"/>
        <skill id="Crossbow" value="80"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_war_bow"/>
        <equipment slot="Item1" id="Item.arrow_emp_1_a"/>
        <equipment slot="Item2" id="Item.arrow_emp_1_a"/>
        <equipment slot="Item3" id="Item.empire_sword_4_t4"/>
        <equipment slot="Head" id="Item.empire_lord_helmet"/>
        <equipment slot="Cape" id="Item.a_battania_cloak_a"/>
        <equipment slot="Body" id="Item.legionary_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_veteran_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="45"/>
        <skill id="Throwing" value="45"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.arrow_emp_1_a"/>
        <equipment slot="Item2" id="Item.arrow_emp_1_a"/>
        <equipment slot="Item3" id="Item.empire_sword_3_t3"/>
        <equipment slot="Head" id="Item.leatherlame_roundkettle_over_imperial_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.empire_horseman_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.arrow_emp_1_a"/>
        <equipment slot="Item2" id="Item.arrow_emp_1_a"/>
        <equipment slot="Item3" id="Item.empire_sword_3_t3"/>
        <equipment slot="Head" id="Item.roundkettle_over_imperial_leather"/>
        <equipment slot="Body" id="Item.empire_horseman_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.arrow_emp_1_a"/>
        <equipment slot="Item2" id="Item.arrow_emp_1_a"/>
        <equipment slot="Item3" id="Item.empire_sword_3_t3"/>
        <equipment slot="Head" id="Item.ironlame_roundkettle_over_imperial_leather"/>
        <equipment slot="Body" id="Item.empire_horseman_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='bucellarii']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="120"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="140"/>
        <skill id="Crossbow" value="60"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_heavy_bow"/>
        <equipment slot="Item1" id="Item.arrow_emp_1_a"/>
        <equipment slot="Item2" id="Item.arrow_emp_1_a"/>
        <equipment slot="Item3" id="Item.empire_sword_5_t4"/>
        <equipment slot="Head" id="Item.heavy_nasalhelm_over_laced_cloth"/>
        <equipment slot="Cape" id="Item.studded_imperial_neckguard"/>
        <equipment slot="Body" id="Item.imperial_mail_vest"/>
        <equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.halfchain_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_heavy_bow"/>
        <equipment slot="Item1" id="Item.arrow_emp_1_a"/>
        <equipment slot="Item2" id="Item.arrow_emp_1_a"/>
        <equipment slot="Item3" id="Item.empire_sword_5_t4"/>
        <equipment slot="Head" id="Item.heavy_nasalhelm_over_imperial_leather"/>
        <equipment slot="Cape" id="Item.studded_imperial_neckguard"/>
        <equipment slot="Body" id="Item.imperial_mail_vest"/>
        <equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.halfchain_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_crossbowman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="100"/>
        <skill id="Throwing" value="45"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_g"/>
        <equipment slot="Item1" id="Item.bolt_e"/>
        <equipment slot="Item2" id="Item.empire_sword_3_t3"/>
        <equipment slot="Head" id="Item.leatherlame_roundkettle_over_imperial_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.imperial_mail_vest"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_g"/>
        <equipment slot="Item1" id="Item.bolt_e"/>
        <equipment slot="Item2" id="Item.empire_sword_3_t3"/>
        <equipment slot="Head" id="Item.roundkettle_over_imperial_leather"/>
        <equipment slot="Body" id="Item.imperial_mail_vest"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_g"/>
        <equipment slot="Item1" id="Item.bolt_e"/>
        <equipment slot="Item2" id="Item.empire_sword_3_t3"/>
        <equipment slot="Head" id="Item.ironlame_roundkettle_over_imperial_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.imperial_mail_vest"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_sergeant_crossbowman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="80"/>
        <skill id="Crossbow" value="130"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_d"/>
        <equipment slot="Item1" id="Item.bolt_d"/>
        <equipment slot="Item2" id="Item.empire_mace_2_t4"/>
        <equipment slot="Item3" id="Item.fortified_kite_shield"/>
        <equipment slot="Head" id="Item.ironlame_roundkettle_over_imperial_mail"/>
        <equipment slot="Cape" id="Item.imperial_studded_strip_shoulders"/>
        <equipment slot="Body" id="Item.imperial_mail_vest"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_d"/>
        <equipment slot="Item1" id="Item.bolt_d"/>
        <equipment slot="Item2" id="Item.empire_sword_5_t4"/>
        <equipment slot="Item3" id="Item.fortified_kite_shield"/>
        <equipment slot="Head" id="Item.leatherlame_roundkettle_over_imperial_mail"/>
        <equipment slot="Cape" id="Item.imperial_studded_strip_shoulders"/>
        <equipment slot="Body" id="Item.imperial_mail_vest"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_d"/>
        <equipment slot="Item1" id="Item.bolt_d"/>
        <equipment slot="Item2" id="Item.empire_mace_2_t4"/>
        <equipment slot="Item3" id="Item.fortified_kite_shield"/>
        <equipment slot="Head" id="Item.roundkettle_over_imperial_mail"/>
        <equipment slot="Cape" id="Item.imperial_studded_strip_shoulders"/>
        <equipment slot="Body" id="Item.imperial_mail_vest"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_knight']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="90"/>
        <skill id="Riding" value="100"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="110"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="45"/>
        <skill id="Throwing" value="15"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_lance_2_t4"/>
        <equipment slot="Item1" id="Item.wide_heater_shield"/>
        <equipment slot="Item2" id="Item.vlandia_mace_2_t4"/>
        <equipment slot="Head" id="Item.visored_helmet_over_laced_coif"/>
        <equipment slot="Body" id="Item.hauberk"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.t3_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.chain_horse_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_lance_2_t4"/>
        <equipment slot="Item1" id="Item.wide_heater_shield"/>
        <equipment slot="Item2" id="Item.vlandia_sword_4_t4"/>
        <equipment slot="Head" id="Item.visored_helmet_over_laced_coif"/>
        <equipment slot="Body" id="Item.hauberk"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.t3_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.chain_horse_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_lance_2_t4"/>
        <equipment slot="Item1" id="Item.wide_heater_shield"/>
        <equipment slot="Item2" id="Item.vlandia_sword_3_t4"/>
        <equipment slot="Head" id="Item.visored_helmet_over_laced_coif"/>
        <equipment slot="Body" id="Item.hauberk"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.t3_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.chain_horse_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        <equipment slot="Horse" id="Item.t3_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.chain_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        <equipment slot="Horse" id="Item.t3_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.chain_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        <equipment slot="Horse" id="Item.t3_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.chain_barding"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_champion']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="130"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="160"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="50"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_lance_2_t4"/>
        <equipment slot="Item1" id="Item.wide_heater_shield"/>
        <equipment slot="Item2" id="Item.vlandia_mace_2_t4"/>
        <equipment slot="Head" id="Item.full_helm_over_cloth_headwrap"/>
        <equipment slot="Cape" id="Item.pauldron_with_cape"/>
        <equipment slot="Body" id="Item.coat_of_plates_over_mail"/>
        <equipment slot="Gloves" id="Item.lordly_mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        <equipment slot="Horse" id="Item.t3_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.chain_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_lance_2_t4"/>
        <equipment slot="Item1" id="Item.wide_heater_shield"/>
        <equipment slot="Item2" id="Item.vlandia_sword_4_t4"/>
        <equipment slot="Head" id="Item.full_helm_over_cloth_headwrap"/>
        <equipment slot="Cape" id="Item.pauldron_with_cape"/>
        <equipment slot="Body" id="Item.coat_of_plates_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.t3_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.chain_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_lance_2_t4"/>
        <equipment slot="Item1" id="Item.wide_heater_shield"/>
        <equipment slot="Item2" id="Item.vlandia_axe_2_t4"/>
        <equipment slot="Head" id="Item.full_helm_over_cloth_headwrap"/>
        <equipment slot="Cape" id="Item.pauldron_with_cape"/>
        <equipment slot="Body" id="Item.coat_of_plates_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.t3_vlandia_horse"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_billman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="110"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="110"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="35"/>
        <skill id="Throwing" value="35"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.CGL"/>
        <equipment slot="Item1" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.peaked_helmet_over_padded_cloth"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.banded_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.CGL"/>
        <equipment slot="Item1" id="Item.vlandia_axe_1_t3"/>
        <equipment slot="Head" id="Item.peaked_helmet_over_padded_cloth"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.banded_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.CGL"/>
        <equipment slot="Item1" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.peaked_helmet_over_padded_cloth"/>
        <equipment slot="Body" id="Item.banded_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_voulgier']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="130"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="60"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_polearm_1_t5"/>
        <equipment slot="Item1" id="Item.large_franziskaa_axe_t3"/>
        <equipment slot="Item2" id="Item.western_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.peaked_helmet_over_mail_coif"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.white_coat_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_polearm_1_t5"/>
        <equipment slot="Item1" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Item2" id="Item.western_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.peaked_helmet_over_mail"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.white_coat_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_polearm_1_t5"/>
        <equipment slot="Item1" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Item2" id="Item.western_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.peaked_helmet_over_mail_coif"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.white_coat_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_pikeman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="145"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="130"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="45"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_pike_1_t5"/>
        <equipment slot="Item1" id="Item.vlandia_sword_4_t4"/>
        <equipment slot="Head" id="Item.peaked_helmet_over_mail"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.plated_leather_coat"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_pike_1_t5"/>
        <equipment slot="Item1" id="Item.vlandia_sword_3_t4"/>
        <equipment slot="Head" id="Item.peaked_helmet_over_mail"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.plated_leather_coat"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_swordsman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="45"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="45"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.vlandia_sword_3_t4"/>
        <equipment slot="Item2" id="Item.bracketed_heater_shield"/>
        <equipment slot="Head" id="Item.segmented_skullcap_over_mail_coif"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.mail_shirt"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Item2" id="Item.bracketed_heater_shield"/>
        <equipment slot="Head" id="Item.segmented_skullcap_over_mail_coif"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.mail_shirt"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.vlandia_sword_4_t4"/>
        <equipment slot="Item2" id="Item.bracketed_heater_shield"/>
        <equipment slot="Head" id="Item.segmented_skullcap_over_mail_coif"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.mail_shirt"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_light_cavalry']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="30"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="35"/>
        <skill id="Throwing" value="25"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.small_heater_shield"/>
        <equipment slot="Item2" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.nasal_helmet_over_laced_coif"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.sleeveless_padded_coat"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        <equipment slot="Horse" id="Item.vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.light_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.small_heater_shield"/>
        <equipment slot="Item2" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nasal_helmet_over_laced_coif"/>
        <equipment slot="Body" id="Item.sleeveless_padded_coat"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        <equipment slot="Horse" id="Item.vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.light_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        <equipment slot="Horse" id="Item.vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.light_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        <equipment slot="Horse" id="Item.vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.light_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        <equipment slot="Horse" id="Item.vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.light_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_sharpshooter']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="130"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_f"/>
        <equipment slot="Item1" id="Item.bolt_c"/>
        <equipment slot="Item2" id="Item.vlandia_sword_4_t4"/>
        <equipment slot="Item3" id="Item.pavise_shield"/>
        <equipment slot="Head" id="Item.kettle_hat_over_mail_coif"/>
        <equipment slot="Cape" id="Item.chainmail_shoulder_armor"/>
        <equipment slot="Body" id="Item.mail_shirt"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_hardened_crossbowman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="100"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_d"/>
        <equipment slot="Item1" id="Item.bolt_b"/>
        <equipment slot="Item2" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Item3" id="Item.pavise_shield"/>
        <equipment slot="Head" id="Item.kettle_helmet_over_mail"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.banded_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_d"/>
        <equipment slot="Item1" id="Item.bolt_b"/>
        <equipment slot="Item2" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Item3" id="Item.pavise_shield"/>
        <equipment slot="Head" id="Item.kettle_helmet_over_mail"/>
        <equipment slot="Body" id="Item.banded_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_crossbowman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="70"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_b"/>
        <equipment slot="Item1" id="Item.bolt_b"/>
        <equipment slot="Item2" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Head" id="Item.kettle_helmet_with_leather"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.padded_leather_shirt"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_b"/>
        <equipment slot="Item1" id="Item.bolt_b"/>
        <equipment slot="Item2" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Head" id="Item.kettle_helmet_with_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.padded_leather_shirt"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_levy_crossbowman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="5"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="15"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_b"/>
        <equipment slot="Item1" id="Item.bolt_a"/>
        <equipment slot="Item2" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Head" id="Item.open_padded_coif"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.leather_coat"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_b"/>
        <equipment slot="Item1" id="Item.bolt_a"/>
        <equipment slot="Item2" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Head" id="Item.laced_coif"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.leather_coat"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_b"/>
        <equipment slot="Item1" id="Item.bolt_a"/>
        <equipment slot="Item2" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Head" id="Item.open_padded_coif"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.leather_coat"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.padded_cap"/>
        <equipment slot="Body" id="Item.cloth_tunic"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Head" id="Item.open_padded_coif"/>
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='embers_of_flame_tier_3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="70"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.broad_arming_sword_t4"/>
        <equipment slot="Item1" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Item2" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Item3" id="Item.studded_round_shield"/>
        <equipment slot="Head" id="Item.nasal_helmet_with_mail"/>
        <equipment slot="Cape" id="Item.studded_imperial_neckguard"/>
        <equipment slot="Body" id="Item.red_coat_over_mail"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_torguud']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="45"/>
        <skill id="Riding" value="100"/>
        <skill id="OneHanded" value="55"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="25"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_heavy_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.khuzait_polearm_1_t4"/>
        <equipment slot="Item3" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Head" id="Item.plumed_nomad_helmet"/>
        <equipment slot="Cape" id="Item.leather_lamellar_shoulders"/>
        <equipment slot="Body" id="Item.leather_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_heavy_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.khuzait_polearm_1_t4"/>
        <equipment slot="Item3" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Head" id="Item.nomad_helmet"/>
        <equipment slot="Cape" id="Item.leather_lamellar_shoulders"/>
        <equipment slot="Body" id="Item.leather_lamellar_armor"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='villager_empire']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="30"/>
        <skill id="Riding" value="0"/>
        <skill id="OneHanded" value="30"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="0"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.cloth_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Head" id="Item.merchants_hat"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.tundra_tunic"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.hemp_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_pitchfork_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Head" id="Item.merchants_hat"/>
        <equipment slot="Body" id="Item.tunic_with_shoulder_pads"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Head" id="Item.merchants_hat"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Body" id="Item.burlap_waistcoat"/>
        <equipment slot="Gloves" id="Item.armwraps"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.cloth_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.cloth_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.merchants_hat"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.tundra_tunic"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.hemp_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.merchants_hat"/>
        <equipment slot="Body" id="Item.tunic_with_shoulder_pads"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.merchants_hat"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Body" id="Item.burlap_waistcoat"/>
        <equipment slot="Gloves" id="Item.armwraps"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.cloth_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='hidden_hand_tier_1']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.lowland_throwing_knife"/>
        <equipment slot="Item1" id="Item.lowland_throwing_knife"/>
        <equipment slot="Item2" id="Item.lowland_throwing_knife"/>
        <equipment slot="Item3" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Head" id="Item.pilgrim_hood"/>
        <equipment slot="Body" id="Item.patched_gambeson"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.lowland_throwing_knife"/>
        <equipment slot="Item1" id="Item.lowland_throwing_knife"/>
        <equipment slot="Item2" id="Item.lowland_throwing_knife"/>
        <equipment slot="Item3" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Head" id="Item.arming_coif"/>
        <equipment slot="Body" id="Item.patched_gambeson"/>
        <equipment slot="Gloves" id="Item.ragged_armwraps"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.lowland_throwing_knife"/>
        <equipment slot="Item1" id="Item.lowland_throwing_knife"/>
        <equipment slot="Item2" id="Item.lowland_throwing_knife"/>
        <equipment slot="Item3" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Head" id="Item.laced_cloth_coif"/>
        <equipment slot="Body" id="Item.layered_leather_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='embers_of_flame_tier_1']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="50"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="15"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="5"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.simple_back_sword_t2"/>
        <equipment slot="Item1" id="Item.bound_desert_round_shield"/>
        <equipment slot="Head" id="Item.pilgrim_hood"/>
        <equipment slot="Body" id="Item.padded_leather_shirt"/>
        <equipment slot="Gloves" id="Item.woven_leather_bracers"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.bandit_leather_water_flask"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='eleftheroi_tier_1']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="20"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="15"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_lance_2_t4"/>
        <equipment slot="Item1" id="Item.empire_mace_1_t2"/>
        <equipment slot="Item2" id="Item.light_horsemans_kite_shield"/>
        <equipment slot="Body" id="Item.bandit_gambeson"/>
        <equipment slot="Gloves" id="Item.studded_vambraces"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.bandit_saddle_steppe"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.bandit_leather_water_flask"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='villager_vlandia']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="30"/>
        <skill id="Riding" value="0"/>
        <skill id="OneHanded" value="30"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="0"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <xsl:copy-of select="Equipments"/>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='company_of_the_boar_tier_1']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="5"/>
        <skill id="Polearm" value="15"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="5"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_e"/>
        <equipment slot="Item1" id="Item.bolt_a"/>
        <equipment slot="Item2" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Item3" id="Item.small_heater_shield"/>
        <equipment slot="Head" id="Item.segmented_cervelliere_over_laced_coif"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.woven_leather_vest"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.padded_cap"/>
        <equipment slot="Body" id="Item.cloth_tunic"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Head" id="Item.open_padded_coif"/>
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='brotherhood_of_woods_tier_1']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="15"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="5"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.falchion_sword_t2"/>
        <equipment slot="Head" id="Item.cervelliere_over_arming_coif"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.padded_coat"/>
        <equipment slot="Gloves" id="Item.armwraps"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Head" id="Item.cervelliere_over_arming_coif"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.padded_coat"/>
        <equipment slot="Gloves" id="Item.armwraps"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.padded_cap"/>
        <equipment slot="Body" id="Item.cloth_tunic"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Head" id="Item.open_padded_coif"/>
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='villager_battania']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="30"/>
        <skill id="Riding" value="0"/>
        <skill id="OneHanded" value="30"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="0"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Cape" id="Item.battania_cloak"/>
        <equipment slot="Body" id="Item.battania_civil_a"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Cape" id="Item.battania_cloak"/>
        <equipment slot="Body" id="Item.battania_civil_b"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Body" id="Item.battania_civil_a"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_woodland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.battania_civil_a"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Item1" id="Item.throwing_stone"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.battania_civil_b"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.battania_civil_a"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.battania_civil_hood"/>
        <equipment slot="Cape" id="Item.battania_civil_cloak"/>
        <equipment slot="Body" id="Item.battania_civil_b"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Body" id="Item.battania_civil_b"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.battania_civil_hood"/>
        <equipment slot="Cape" id="Item.battania_civil_cloak"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_woodland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.battania_civil_cloak"/>
        <equipment slot="Body" id="Item.battania_civil_a"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.battania_civil_b"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Body" id="Item.battania_civil_a"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_woodland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.battania_cloak"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_woodland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Cape" id="Item.battania_cloak"/>
        <equipment slot="Body" id="Item.battania_civil_a"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.battania_cloak"/>
        <equipment slot="Body" id="Item.battania_civil_b"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Body" id="Item.battania_civil_b"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_woodland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.battania_civil_a"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.battania_civil_b"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='wolfskins_tier_1']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="50"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="15"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_ranger_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.battania_shield_targe_a"/>
        <equipment slot="Item3" id="Item.battania_sword_1_t2"/>
        <equipment slot="Head" id="Item.wolfhead"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.sleeveless_fur_coat"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_ranger_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.battania_shield_targe_a"/>
        <equipment slot="Item3" id="Item.battania_axe_1_t2"/>
        <equipment slot="Head" id="Item.wolfhead"/>
        <equipment slot="Cape" id="Item.fur_cloak_b"/>
        <equipment slot="Body" id="Item.rough_fur_armor"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Body" id="Item.battania_light_armor_b"/>
        <equipment slot="Gloves" id="Item.armwraps"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Body" id="Item.bandit_gambeson"/>
        <equipment slot="Gloves" id="Item.strapped_leather_bracers"/>
        <equipment slot="Leg" id="Item.turndown_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Head" id="Item.wrapped_headcloth"/>
        <equipment slot="Body" id="Item.bandit_gambeson"/>
        <equipment slot="Gloves" id="Item.guarded_armwraps"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='wolfskins_tier_2']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="80"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="80"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="10"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.lowland_longbow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.battania_large_shield_a"/>
        <equipment slot="Item3" id="Item.battania_axe_1_t2"/>
        <equipment slot="Head" id="Item.wolfhead"/>
        <equipment slot="Cape" id="Item.wolf_shoulder"/>
        <equipment slot="Body" id="Item.fur_armor_with_strap"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.lowland_longbow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.battania_large_shield_a"/>
        <equipment slot="Item3" id="Item.battania_sword_3_t3"/>
        <equipment slot="Head" id="Item.wolfhead"/>
        <equipment slot="Cape" id="Item.wolf_shoulder"/>
        <equipment slot="Body" id="Item.fur_armor_with_strap"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='wolfskins_tier_3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="120"/>
        <skill id="Riding" value="25"/>
        <skill id="OneHanded" value="110"/>
        <skill id="TwoHanded" value="50"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="130"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="15"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_yew_bow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_c"/>
        <equipment slot="Item2" id="Item.highland_scouts_shield"/>
        <equipment slot="Item3" id="Item.battania_axe_2_t4"/>
        <equipment slot="Head" id="Item.wolfhead"/>
        <equipment slot="Cape" id="Item.fur_cloak_c"/>
        <equipment slot="Body" id="Item.rough_fur_over_chain"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_warlord_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_longbow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_c"/>
        <equipment slot="Item2" id="Item.highland_scouts_shield"/>
        <equipment slot="Item3" id="Item.battania_axe_2_t4"/>
        <equipment slot="Head" id="Item.wolfhead"/>
        <equipment slot="Cape" id="Item.fur_cloak_c"/>
        <equipment slot="Body" id="Item.rough_fur_over_chain"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_warlord_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Cape" id="Item.battania_cloak"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.battania_woodland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_3_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.ragged_armwraps"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='skolderbrotva_tier_2']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="70"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_axe_t3"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_3_a"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t2"/>
        <equipment slot="Item3" id="Item.nord_sword_1_t2"/>
        <equipment slot="Head" id="Item.northern_goggled_helmet"/>
        <equipment slot="Cape" id="Item.bearskin"/>
        <equipment slot="Body" id="Item.scale_armor"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_axe_t3"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_3_a"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t2"/>
        <equipment slot="Item3" id="Item.nord_sword_1_t2"/>
        <equipment slot="Head" id="Item.sturgian_lord_helmet_b"/>
        <equipment slot="Cape" id="Item.nord_fur_shoulder"/>
        <equipment slot="Body" id="Item.scale_armor"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.strapped_jackboots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='villager_sturgia']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="30"/>
        <skill id="Riding" value="0"/>
        <skill id="OneHanded" value="30"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="0"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <xsl:copy-of select="Equipments"/>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='lakepike_tier_1']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="5"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="15"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.northern_round_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item3" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Head" id="Item.spangenhelm_with_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.layered_leather_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.northern_round_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item3" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Head" id="Item.spangenhelm_with_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_sloven_leather"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.northern_round_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item3" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Head" id="Item.spangenhelm_with_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.northern_round_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item3" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Head" id="Item.spangenhelm_with_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_sloven"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Body" id="Item.nordic_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_kheshig']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="130"/>
        <skill id="OneHanded" value="50"/>
        <skill id="TwoHanded" value="50"/>
        <skill id="Polearm" value="130"/>
        <skill id="Bow" value="160"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_heavy_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.khuzait_polearm_1_t4"/>
        <equipment slot="Item3" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Head" id="Item.spiked_helmet"/>
        <equipment slot="Cape" id="Item.a_brass_lamellar_shoulder_b"/>
        <equipment slot="Body" id="Item.eastern_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        <equipment slot="Horse" id="Item.t3_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.studded_steppe_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_steppe_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.khuzait_polearm_1_t4"/>
        <equipment slot="Item3" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Head" id="Item.spiked_helmet"/>
        <equipment slot="Cape" id="Item.a_brass_lamellar_shoulder_b"/>
        <equipment slot="Body" id="Item.eastern_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.footmans_wicker_shield"/>
        <equipment slot="Item2" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.plumed_fur_lined_helmet"/>
        <equipment slot="Cape" id="Item.a_khuzait_leather_shoulder_b_b"/>
        <equipment slot="Body" id="Item.eastern_stitched_leather_coat"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.footmans_wicker_shield"/>
        <equipment slot="Item2" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.plumed_fur_lined_helmet"/>
        <equipment slot="Cape" id="Item.a_khuzait_leather_shoulder_b_b"/>
        <equipment slot="Body" id="Item.eastern_stitched_leather_coat"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.footmans_wicker_shield"/>
        <equipment slot="Item2" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Head" id="Item.plumed_fur_lined_helmet"/>
        <equipment slot="Cape" id="Item.a_khuzait_leather_shoulder_b_b"/>
        <equipment slot="Body" id="Item.eastern_stitched_leather_coat"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.eastern_cap"/>
        <equipment slot="Body" id="Item.studded_leather_waistcoat"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_spear_infantry']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_throwing_spear_1_t3"/>
        <equipment slot="Item1" id="Item.stronger_footmans_wicker_shield"/>
        <equipment slot="Item2" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.plumed_nomad_helmet"/>
        <equipment slot="Cape" id="Item.leather_lamellar_shoulders"/>
        <equipment slot="Body" id="Item.khuzait_leather_stitched"/>
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_throwing_spear_1_t3"/>
        <equipment slot="Item1" id="Item.stronger_footmans_wicker_shield"/>
        <equipment slot="Item2" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.steppe_helmet"/>
        <equipment slot="Cape" id="Item.eastern_studded_shoulders"/>
        <equipment slot="Body" id="Item.khuzait_leather_stitched"/>
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_throwing_spear_1_t3"/>
        <equipment slot="Item1" id="Item.stronger_footmans_wicker_shield"/>
        <equipment slot="Item2" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.plumed_lamellar_helmet"/>
        <equipment slot="Cape" id="Item.leather_lamellar_shoulders"/>
        <equipment slot="Body" id="Item.khuzait_leather_stitched"/>
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.eastern_cap"/>
        <equipment slot="Body" id="Item.studded_leather_waistcoat"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_darkhan']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="130"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_throwing_spear_2_t4"/>
        <equipment slot="Item1" id="Item.steppe_guardian_shield"/>
        <equipment slot="Item2" id="Item.khuzait_sword_5_t4"/>
        <equipment slot="Head" id="Item.spiked_helmet_with_facemask"/>
        <equipment slot="Cape" id="Item.lamellar_shoulders"/>
        <equipment slot="Body" id="Item.brass_lamellar_over_mail"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_throwing_spear_2_t4"/>
        <equipment slot="Item1" id="Item.steppe_guardian_shield"/>
        <equipment slot="Item2" id="Item.khuzait_mace_2_t4"/>
        <equipment slot="Head" id="Item.spiked_helmet_with_facemask"/>
        <equipment slot="Cape" id="Item.lamellar_shoulders"/>
        <equipment slot="Body" id="Item.brass_lamellar_over_mail"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_throwing_spear_2_t4"/>
        <equipment slot="Item1" id="Item.steppe_guardian_shield"/>
        <equipment slot="Item2" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Head" id="Item.spiked_helmet_with_facemask"/>
        <equipment slot="Cape" id="Item.lamellar_shoulders"/>
        <equipment slot="Body" id="Item.brass_lamellar_over_mail"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.eastern_cap"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="100"/>
        <skill id="OneHanded" value="90"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="110"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="15"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_steppe_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.steppe_helmet"/>
        <equipment slot="Cape" id="Item.a_khuzait_leather_shoulder_b_b"/>
        <equipment slot="Body" id="Item.eastern_plated_leather_vest"/>
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_steppe_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.nomad_helmet"/>
        <equipment slot="Cape" id="Item.a_khuzait_leather_shoulder_b_b"/>
        <equipment slot="Body" id="Item.eastern_plated_leather_vest"/>
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_steppe_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.plumed_nomad_helmet"/>
        <equipment slot="Cape" id="Item.a_khuzait_leather_shoulder_b_b"/>
        <equipment slot="Body" id="Item.eastern_plated_leather_vest"/>
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.eastern_cap"/>
        <equipment slot="Body" id="Item.studded_leather_waistcoat"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_marksman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="130"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_war_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.plumed_lamellar_helmet"/>
        <equipment slot="Cape" id="Item.a_metal_lamellar_armor_shoulder_a"/>
        <equipment slot="Body" id="Item.leather_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.eastern_cap"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_lancer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="45"/>
        <skill id="Riding" value="100"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.khuzait_lance_1_t3"/>
        <equipment slot="Item1" id="Item.steppe_guardian_shield"/>
        <equipment slot="Item2" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.spiked_helmet"/>
        <equipment slot="Cape" id="Item.a_brass_lamellar_shoulder_a"/>
        <equipment slot="Body" id="Item.eastern_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        <equipment slot="Horse" id="Item.t3_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.eastern_cap"/>
        <equipment slot="Body" id="Item.studded_leather_waistcoat"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        <equipment slot="Horse" id="Item.t3_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        <equipment slot="Horse" id="Item.t3_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        <equipment slot="Horse" id="Item.t3_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_heavy_lancer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="150"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="130"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.khuzait_lance_2_t4"/>
        <equipment slot="Item1" id="Item.steppe_guardian_shield"/>
        <equipment slot="Item2" id="Item.khuzait_sword_4_t4"/>
        <equipment slot="Head" id="Item.eastern_vendel_helmet"/>
        <equipment slot="Cape" id="Item.brass_lamellar_shoulder"/>
        <equipment slot="Body" id="Item.brass_lamellar_over_mail"/>
        <equipment slot="Gloves" id="Item.khuzait_heavy_armor_bracer"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_horseman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="30"/>
        <skill id="Riding" value="70"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.decorated_steppe_shield"/>
        <equipment slot="Item2" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Head" id="Item.nomad_helmet"/>
        <equipment slot="Cape" id="Item.a_leather_lamellar_armor_shoulder_a"/>
        <equipment slot="Body" id="Item.leather_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.decorated_steppe_shield"/>
        <equipment slot="Item2" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Head" id="Item.plumed_nomad_helmet"/>
        <equipment slot="Cape" id="Item.a_leather_lamellar_armor_shoulder_a"/>
        <equipment slot="Body" id="Item.leather_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.eastern_cap"/>
        <equipment slot="Body" id="Item.studded_leather_waistcoat"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_horse_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="100"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_heavy_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.plumed_nomad_helmet"/>
        <equipment slot="Cape" id="Item.leather_lamellar_shoulders"/>
        <equipment slot="Body" id="Item.eastern_plated_leather_vest"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_heavy_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.steppe_helmet"/>
        <equipment slot="Cape" id="Item.leather_lamellar_shoulders"/>
        <equipment slot="Body" id="Item.eastern_plated_leather_vest"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_heavy_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.nomad_helmet"/>
        <equipment slot="Cape" id="Item.leather_lamellar_shoulders"/>
        <equipment slot="Body" id="Item.eastern_plated_leather_vest"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='skolderbrotva_tier_3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="110"/>
        <skill id="TwoHanded" value="110"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_twohanded_axe_1_t3"/>
        <equipment slot="Item1" id="Item.nord_sword_2_t3"/>
        <equipment slot="Item2" id="Item.nord_shield_tier_6_a"/>
        <equipment slot="Item3" id="Item.nord_spear_javelin_1_t3"/>
        <equipment slot="Head" id="Item.goggled_helmet_over_full_mail"/>
        <equipment slot="Cape" id="Item.bearskin"/>
        <equipment slot="Body" id="Item.nordic_hauberk"/>
        <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_twohanded_axe_1_t3"/>
        <equipment slot="Item1" id="Item.nord_sword_2_t3"/>
        <equipment slot="Item2" id="Item.nord_shield_tier_6_a"/>
        <equipment slot="Item3" id="Item.nord_spear_javelin_1_t3"/>
        <equipment slot="Head" id="Item.closed_goggled_helmet"/>
        <equipment slot="Cape" id="Item.nord_fur_shoulder"/>
        <equipment slot="Body" id="Item.norse_chainmail_pleatedtrousers"/>
        <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_twohanded_axe_1_t3"/>
        <equipment slot="Item1" id="Item.nord_sword_2_t3"/>
        <equipment slot="Item2" id="Item.nord_shield_tier_6_a"/>
        <equipment slot="Item3" id="Item.nord_spear_javelin_1_t3"/>
        <equipment slot="Head" id="Item.nordic_helmet"/>
        <equipment slot="Cape" id="Item.battania_cloak_furr"/>
        <equipment slot="Body" id="Item.decorated_nordic_hauberk"/>
        <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
        <equipment slot="Leg" id="Item.northern_plated_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sea_raiders_bandit']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.northern_spear_1_t2"/>
        <equipment slot="Item2" id="Item.northern_round_shield"/>
        <equipment slot="Item3" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.northern_spear_1_t2"/>
        <equipment slot="Item2" id="Item.northern_round_shield"/>
        <equipment slot="Item3" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.northern_spear_1_t2"/>
        <equipment slot="Item2" id="Item.northern_round_shield"/>
        <equipment slot="Item3" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.northern_spear_1_t2"/>
        <equipment slot="Item2" id="Item.northern_round_shield"/>
        <equipment slot="Item3" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sea_raiders_raider']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="0"/>
        <skill id="OneHanded" value="80"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.cleaver_sword_t3"/>
        <equipment slot="Item1" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Item2" id="Item.northern_round_shield"/>
        <equipment slot="Head" id="Item.lendman_helmet_over_mail"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.cleaver_sword_t3"/>
        <equipment slot="Item1" id="Item.northern_spear_3_t4"/>
        <equipment slot="Item2" id="Item.northern_round_shield"/>
        <equipment slot="Item3" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Head" id="Item.nasal_helmet_with_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Item1" id="Item.northern_spear_3_t4"/>
        <equipment slot="Item2" id="Item.northern_round_shield"/>
        <equipment slot="Item3" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Head" id="Item.nasalhelm_over_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Item1" id="Item.northern_spear_3_t4"/>
        <equipment slot="Item2" id="Item.northern_round_shield"/>
        <equipment slot="Item3" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Head" id="Item.lendman_helmet_over_mail"/>
        <equipment slot="Body" id="Item.decorated_nordic_hauberk"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.cleaver_sword_t3"/>
        <equipment slot="Item2" id="Item.northern_round_shield"/>
        <equipment slot="Item3" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Item1" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='desert_bandits_bandit']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="30"/>
        <skill id="TwoHanded" value="10"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="0"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_mace_1_t2"/>
        <equipment slot="Item1" id="Item.eastern_spear_1_t2"/>
        <equipment slot="Head" id="Item.tuareg"/>
        <equipment slot="Body" id="Item.aserai_civil_f"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_mace_1_t2"/>
        <equipment slot="Item1" id="Item.eastern_spear_1_t2"/>
        <equipment slot="Head" id="Item.turban"/>
        <equipment slot="Body" id="Item.layered_robe"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_mace_1_t2"/>
        <equipment slot="Item1" id="Item.eastern_spear_1_t2"/>
        <equipment slot="Head" id="Item.turban"/>
        <equipment slot="Body" id="Item.desert_robe"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_mace_1_t2"/>
        <equipment slot="Item1" id="Item.eastern_spear_1_t2"/>
        <equipment slot="Head" id="Item.turban"/>
        <equipment slot="Body" id="Item.desert_robe"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='ghilman_tier_2']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_steppe_bow" />
        <equipment slot="Item1" id="Item.steppe_arrows" />
        <equipment slot="Item2" id="Item.vlandia_lance_2_t4" />
        <equipment slot="Item3" id="Item.noyans_shield" />
        <equipment slot="Head" id="Item.brass_aserai_helmet_b_leather" />
        <equipment slot="Body" id="Item.aserai_archer_armor" />
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces" />
        <equipment slot="Leg" id="Item.mail_chausses" />
        <equipment slot="Horse" id="Item.aserai_horse" />
        <equipment slot="HorseHarness" id="Item.half_mail_and_plate_barding" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.eastern_silk_clothing"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.tied_head_wrapping"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='ghilman_tier_3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="105"/>
        <skill id="OneHanded" value="60"/>
        <skill id="TwoHanded" value="35"/>
        <skill id="Polearm" value="110"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="35"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_war_bow" />
        <equipment slot="Item1" id="Item.heavy_steppe_arrows" />
        <equipment slot="Item2" id="Item.vlandia_lance_2_t4" />
        <equipment slot="Item3" id="Item.steel_round_shield" />
        <equipment slot="Head" id="Item.southern_lord_helmet" />
        <equipment slot="Cape" id="Item.a_aserai_scale_b_shoulder_b" />
        <equipment slot="Body" id="Item.desert_scale_armor" />
        <equipment slot="Gloves" id="Item.plated_strip_gauntlets" />
        <equipment slot="Leg" id="Item.decorated_imperial_boots" />
        <equipment slot="Horse" id="Item.war_camel" />
        <equipment slot="HorseHarness" id="Item.camel_saddle_a" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.desert_cap"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='ghilman_tier_1']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="15"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="20"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="5"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_bow" />
        <equipment slot="Item1" id="Item.default_arrows" />
        <equipment slot="Item2" id="Item.empire_lance_1_t3" />
        <equipment slot="Item3" id="Item.tribal_steppe_shield" />
        <equipment slot="Head" id="Item.desert_headdress" />
        <equipment slot="Cape" id="Item.southern_shawl" />
        <equipment slot="Body" id="Item.eastern_silk_clothing" />
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers" />
        <equipment slot="Leg" id="Item.leather_boots" />
        <equipment slot="Horse" id="Item.aserai_horse" />
        <equipment slot="HorseHarness" id="Item.aseran_village_harness" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.aserai_civil_c_head"/>
        <equipment slot="Body" id="Item.aserai_civil_a"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Body" id="Item.aserai_civil_c"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.falchion_sword_t2"/>
        <equipment slot="Head" id="Item.tuareg"/>
        <equipment slot="Body" id="Item.aserai_civil_b"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='desert_bandits_raider']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="60"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="80"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="0"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <xsl:copy-of select="Equipments"/>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='company_of_the_boar_tier_2']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="70"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_b"/>
        <equipment slot="Item1" id="Item.bolt_a"/>
        <equipment slot="Item2" id="Item.vlandia_axe_1_t3"/>
        <equipment slot="Item3" id="Item.flat_heater_shield"/>
        <equipment slot="Head" id="Item.segmented_cervelliere_over_mail"/>
        <equipment slot="Cape" id="Item.padded_leather_shoulders"/>
        <equipment slot="Body" id="Item.sleeveless_padded_short_coat"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='company_of_the_boar_tier_3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="100"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_d"/>
        <equipment slot="Item1" id="Item.bolt_b"/>
        <equipment slot="Item2" id="Item.large_franziskaa_axe_t3"/>
        <equipment slot="Item3" id="Item.heavy_heater_shield"/>
        <equipment slot="Head" id="Item.segmented_cervelliere_over_mail_coif"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.banded_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='villager_aserai']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="30"/>
        <skill id="Riding" value="0"/>
        <skill id="OneHanded" value="30"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="0"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Head" id="Item.aserai_civil_d_hscarf"/>
        <equipment slot="Body" id="Item.aserai_civil_d"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Head" id="Item.aserai_civil_c_head"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.aserai_civil_c"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Head" id="Item.aserai_civil_hscarf_b"/>
        <equipment slot="Body" id="Item.aserai_civil_b"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_pitchfork_2_t1"/>
        <equipment slot="Head" id="Item.aserai_civil_e_hscarf"/>
        <equipment slot="Body" id="Item.aserai_civil_a"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_pitchfork_2_t1"/>
        <equipment slot="Head" id="Item.aserai_civil_e_hscarf"/>
        <equipment slot="Body" id="Item.aserai_civil_f"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Head" id="Item.desert_cap"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.aserai_civil_e"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Head" id="Item.aserai_civil_hscarf_b"/>
        <equipment slot="Body" id="Item.tassled_southern_robes"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Head" id="Item.tied_head_wrapping"/>
        <equipment slot="Body" id="Item.layered_robe"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Head" id="Item.turban"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.tassled_southern_robes"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.aserai_civil_d_hscarf"/>
        <equipment slot="Body" id="Item.aserai_civil_d"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Head" id="Item.aserai_civil_c_head"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.aserai_civil_c"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.aserai_civil_hscarf_b"/>
        <equipment slot="Body" id="Item.aserai_civil_b"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.aserai_civil_e_hscarf"/>
        <equipment slot="Body" id="Item.aserai_civil_a"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.aserai_civil_e_hscarf"/>
        <equipment slot="Body" id="Item.aserai_civil_f"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.desert_cap"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.aserai_civil_e"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.aserai_civil_hscarf_b"/>
        <equipment slot="Body" id="Item.layered_robe"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.tied_head_wrapping"/>
        <equipment slot="Body" id="Item.layered_robe"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.turban"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.tassled_southern_robes"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='beni_zilal_tier_1']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="10"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="30"/>
        <skill id="TwoHanded" value="5"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="50"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_javelin_1_t2"/>
        <equipment slot="Item1" id="Item.eastern_javelin_1_t2"/>
        <equipment slot="Item2" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item3" id="Item.aserai_sword_1_t2"/>
        <equipment slot="Head" id="Item.closed_desert_helmet"/>
        <equipment slot="Body" id="Item.aserai_horseman_armor"/>
        <equipment slot="Gloves" id="Item.studded_vambraces"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.bandit_saddle_desert"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_javelin_1_t2"/>
        <equipment slot="Item1" id="Item.eastern_javelin_1_t2"/>
        <equipment slot="Item2" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item3" id="Item.aserai_sword_1_t2"/>
        <equipment slot="Head" id="Item.closed_desert_helmet"/>
        <equipment slot="Cape" id="Item.aserai_horseman_shoulder"/>
        <equipment slot="Body" id="Item.aserai_horseman_armor"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.aserai_civil_c_head"/>
        <equipment slot="Body" id="Item.aserai_civil_a"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Body" id="Item.aserai_civil_c"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.falchion_sword_t2"/>
        <equipment slot="Head" id="Item.tuareg"/>
        <equipment slot="Body" id="Item.aserai_civil_b"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='jawwal_tier_1']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="180"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_spear_1_t2"/>
        <equipment slot="Item1" id="Item.eastern_wicker_shield"/>
        <equipment slot="Item2" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Item3" id="Item.eastern_javelin_1_t2"/>
        <equipment slot="Body" id="Item.battanian_savage_armor"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_spear_1_t2"/>
        <equipment slot="Item1" id="Item.eastern_wicker_shield"/>
        <equipment slot="Item2" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Item3" id="Item.eastern_javelin_1_t2"/>
        <equipment slot="Cape" id="Item.leopard_pelt"/>
        <equipment slot="Body" id="Item.battanian_savage_armor"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.eastern_spear_1_t2"/>
        <equipment slot="Item1" id="Item.eastern_wicker_shield"/>
        <equipment slot="Item2" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Item3" id="Item.eastern_javelin_1_t2"/>
        <equipment slot="Cape" id="Item.leopard_pelt"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='forest_bandits_bandit']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="20"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <xsl:copy-of select="Equipments"/>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='forest_people_tier_2']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="30"/>
        <skill id="TwoHanded" value="75"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="90"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nordic_shortbow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.battania_2haxe_1_t2"/>
        <equipment slot="Head" id="Item.wolfhead"/>
        <equipment slot="Cape" id="Item.wolf_shoulder"/>
        <equipment slot="Body" id="Item.buckled_wildsman_armor"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nordic_shortbow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.battania_2haxe_1_t2"/>
        <equipment slot="Head" id="Item.wolfhead"/>
        <equipment slot="Cape" id="Item.wolf_shoulder"/>
        <equipment slot="Body" id="Item.buckled_wildsman_armor"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='forest_bandits_raider']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="50"/>
        <skill id="Riding" value="0"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="70"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="70"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <xsl:copy-of select="Equipments"/>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='forest_people_tier_3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="110"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="45"/>
        <skill id="TwoHanded" value="90"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_longbow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.hooked_axe_t4"/>
        <equipment slot="Head" id="Item.bearhead"/>
        <equipment slot="Cape" id="Item.battania_cloak_furr"/>
        <equipment slot="Body" id="Item.battania_mercenary_armor"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='villager_khuzait']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="30"/>
        <skill id="Riding" value="0"/>
        <skill id="OneHanded" value="30"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="0"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Head" id="Item.fur_hood"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.khuzait_belt_leather"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Item1" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Head" id="Item.peaked_fur_hood"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat_b"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Head" id="Item.fur_hood"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat_b"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Body" id="Item.khuzait_civil_coat"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Body" id="Item.khuzait_belt_leather"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.fur_hood"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat_b"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.fur_hood"/>
        <equipment slot="Body" id="Item.khuzait_belt_leather"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Head" id="Item.peaked_fur_hood"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat_b"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.fur_hood"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.khuzait_belt_leather"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.fur_hood"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat_b"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.fur_hood"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.khuzait_belt_leather"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Head" id="Item.peaked_fur_hood"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat_b"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.fur_hood"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='karakhuzaits_tier_1']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="20"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="10"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="15"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.eastern_spear_1_t2"/>
        <equipment slot="Item3" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Cape" id="Item.steppe_leather_shoulders"/>
        <equipment slot="Body" id="Item.studded_steppe_leather"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.eastern_spear_1_t2"/>
        <equipment slot="Item3" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.decorated_nomad_cap"/>
        <equipment slot="Cape" id="Item.steppe_leather_shoulders"/>
        <equipment slot="Body" id="Item.studded_steppe_leather"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.eastern_spear_1_t2"/>
        <equipment slot="Item3" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Cape" id="Item.steppe_leather_shoulders"/>
        <equipment slot="Body" id="Item.studded_steppe_leather"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.bandit_saddle_desert"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.eastern_spear_1_t2"/>
        <equipment slot="Item3" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Body" id="Item.studded_steppe_leather"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.bandit_saddle_desert"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='embers_of_flame_tier_2']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="50"/>
        <skill id="OneHanded" value="110"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="65"/>
        <skill id="Bow" value="90"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="50"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.narrow_sword_t3"/>
        <equipment slot="Item1" id="Item.battania_shield_targe_a"/>
        <equipment slot="Head" id="Item.nasal_helmet_with_leather"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.imperial_padded_cloth"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='eleftheroi_tier_3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="45"/>
        <skill id="Riding" value="100"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_lance_2_t4"/>
        <equipment slot="Item1" id="Item.empire_mace_3_t4"/>
        <equipment slot="Item2" id="Item.steppe_guardian_shield"/>
        <equipment slot="Head" id="Item.plumed_fur_lined_helmet"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.khuzait_leather_stitched"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_cavalier_boots"/>
        <equipment slot="Horse" id="Item.storm_charger"/>
        <equipment slot="HorseHarness" id="Item.northern_noble_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='eleftheroi_tier_2']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="30"/>
        <skill id="Riding" value="70"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_lance_2_t4"/>
        <equipment slot="Item1" id="Item.light_mace_t3"/>
        <equipment slot="Item2" id="Item.tribal_steppe_shield"/>
        <equipment slot="Head" id="Item.plumed_fur_lined_helmet"/>
        <equipment slot="Cape" id="Item.bearskin"/>
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_f"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        <equipment slot="Horse" id="Item.charger"/>
        <equipment slot="HorseHarness" id="Item.light_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='beni_zilal_tier_3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="65"/>
        <skill id="Riding" value="110"/>
        <skill id="OneHanded" value="60"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="110"/>
        <skill id="Bow" value="25"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="95"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_javelin_3_t4"/>
        <equipment slot="Item1" id="Item.eastern_javelin_3_t4"/>
        <equipment slot="Item2" id="Item.southern_spear_3_t4"/>
        <equipment slot="Item3" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.desert_mail_coif" />
        <equipment slot="Cape" id="Item.stitched_leather_shoulders" />
        <equipment slot="Body" id="Item.stitched_leather_over_mail" />
        <equipment slot="Gloves" id="Item.mail_mitten_f" />
        <equipment slot="Leg" id="Item.plated_strip_boots" />
        <equipment slot="Horse" id="Item.t2_aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.half_mail_and_plate_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_javelin_3_t4"/>
        <equipment slot="Item1" id="Item.eastern_javelin_3_t4"/>
        <equipment slot="Item2" id="Item.southern_spear_3_t4"/>
        <equipment slot="Item3" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.desert_mail_coif" />
        <equipment slot="Body" id="Item.stitched_leather_over_mail" />
        <equipment slot="Gloves" id="Item.mail_mitten_f" />
        <equipment slot="Leg" id="Item.plated_strip_boots" />
        <equipment slot="Horse" id="Item.t2_aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.half_mail_and_plate_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.desert_cap"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='beni_zilal_tier_2']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="90"/>
        <skill id="OneHanded" value="30"/>
        <skill id="TwoHanded" value="10"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_javelin_2_t3"/>
        <equipment slot="Item1" id="Item.eastern_javelin_2_t3"/>
        <equipment slot="Item2" id="Item.eastern_spear_4_t4"/>
        <equipment slot="Item3" id="Item.aserai_sword_3_t3"/>
        <equipment slot="Head" id="Item.pointed_skullcap_over_cloth_headwrap"/>
        <equipment slot="Cape" id="Item.a_aserai_scale_b_shoulder_d"/>
        <equipment slot="Body" id="Item.ringed_desert_armor"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.desert_cloth_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_javelin_2_t3"/>
        <equipment slot="Item1" id="Item.eastern_javelin_2_t3"/>
        <equipment slot="Item2" id="Item.eastern_spear_4_t4"/>
        <equipment slot="Item3" id="Item.aserai_sword_3_t3"/>
        <equipment slot="Head" id="Item.pointed_skullcap_over_cloth_headwrap"/>
        <equipment slot="Cape" id="Item.a_aserai_scale_b_shoulder_b"/>
        <equipment slot="Body" id="Item.ringed_desert_armor"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.desert_cloth_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_javelin_2_t3"/>
        <equipment slot="Item1" id="Item.eastern_javelin_2_t3"/>
        <equipment slot="Item2" id="Item.eastern_spear_4_t4"/>
        <equipment slot="Item3" id="Item.aserai_sword_2_t2"/>
        <equipment slot="Head" id="Item.pointed_skullcap_over_cloth_headwrap"/>
        <equipment slot="Cape" id="Item.a_aserai_scale_b_shoulder_b"/>
        <equipment slot="Body" id="Item.ringed_desert_armor"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.desert_cloth_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.eastern_silk_clothing"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.tied_head_wrapping"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='hidden_hand_tier_3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="50"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="65"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="25"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_throwingknife_t5"/>
        <equipment slot="Item1" id="Item.empire_throwingknife_t5"/>
        <equipment slot="Item2" id="Item.empire_throwingknife_t5"/>
        <equipment slot="Item3" id="Item.empire_sword_5_t4"/>
        <equipment slot="Head" id="Item.full_helm_over_cloth_headwrap"/>
        <equipment slot="Cape" id="Item.empire_cape_a"/>
        <equipment slot="Body" id="Item.banded_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_throwingknife_t5"/>
        <equipment slot="Item1" id="Item.empire_throwingknife_t5"/>
        <equipment slot="Item2" id="Item.empire_throwingknife_t5"/>
        <equipment slot="Item3" id="Item.empire_sword_5_t4"/>
        <equipment slot="Head" id="Item.full_helm_over_cloth_headwrap"/>
        <equipment slot="Cape" id="Item.empire_cape_a"/>
        <equipment slot="Body" id="Item.banded_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.triangluar_spear_t3"/>
        <equipment slot="Item1" id="Item.empire_throwingknife_t5"/>
        <equipment slot="Item2" id="Item.stronger_reinforced_kite_shield"/>
        <equipment slot="Item3" id="Item.empire_sword_5_t4"/>
        <equipment slot="Head" id="Item.full_helm_over_cloth_headwrap"/>
        <equipment slot="Cape" id="Item.empire_cape_a"/>
        <equipment slot="Body" id="Item.banded_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='hidden_hand_tier_2']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.leafblade_throwing_knife"/>
        <equipment slot="Item1" id="Item.leafblade_throwing_knife"/>
        <equipment slot="Item2" id="Item.leafblade_throwing_knife"/>
        <equipment slot="Item3" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.imperial_open_mail_coif"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.basic_imperial_leather_armor"/>
        <equipment slot="Gloves" id="Item.woven_leather_bracers"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.leafblade_throwing_knife"/>
        <equipment slot="Item1" id="Item.leafblade_throwing_knife"/>
        <equipment slot="Item2" id="Item.leafblade_throwing_knife"/>
        <equipment slot="Item3" id="Item.narrow_sword_t3"/>
        <equipment slot="Head" id="Item.imperial_open_mail_coif"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.basic_imperial_leather_armor"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.leafblade_throwing_knife"/>
        <equipment slot="Item1" id="Item.leafblade_throwing_knife"/>
        <equipment slot="Item2" id="Item.leafblade_throwing_knife"/>
        <equipment slot="Item3" id="Item.narrow_sword_t3"/>
        <equipment slot="Head" id="Item.imperial_open_mail_coif"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.studded_leather_over_aketon"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.folded_town_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='legion_of_the_betrayed_tier_1']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.bound_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.western_javelin_1_t2"/>
        <equipment slot="Item3" id="Item.western_javelin_1_t2"/>
        <equipment slot="Head" id="Item.mail_coif"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_c"/>
        <equipment slot="Gloves" id="Item.padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.bandit_leather_water_flask"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='legion_of_the_betrayed_tier_2']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="30"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Item1" id="Item.reinforced_flat_kite_shield"/>
        <equipment slot="Item2" id="Item.western_javelin_2_t3"/>
        <equipment slot="Item3" id="Item.western_javelin_2_t3"/>
        <equipment slot="Head" id="Item.ironlame_feathered_spangenhelm"/>
        <equipment slot="Body" id="Item.imperial_mail_vest"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_3_t3"/>
        <equipment slot="Item1" id="Item.reinforced_flat_kite_shield"/>
        <equipment slot="Item2" id="Item.western_javelin_2_t3"/>
        <equipment slot="Item3" id="Item.western_javelin_2_t3"/>
        <equipment slot="Head" id="Item.ironlame_feathered_spangenhelm"/>
        <equipment slot="Body" id="Item.empire_horseman_armor"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='legion_of_the_betrayed_tier_3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="90"/>
        <skill id="Riding" value="45"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="50"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_4_t4"/>
        <equipment slot="Item1" id="Item.stronger_reinforced_kite_shield"/>
        <equipment slot="Item2" id="Item.imperial_throwing_spear_1_t4"/>
        <equipment slot="Head" id="Item.ironlame_feathered_spangenhelm_over_mail"/>
        <equipment slot="Cape" id="Item.pauldron_cape_a"/>
        <equipment slot="Body" id="Item.empire_legion_a"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='skolderbrotva_tier_1']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_1_t3"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t2"/>
        <equipment slot="Item3" id="Item.nord_hatchett_1_t2"/>
        <equipment slot="Head" id="Item.nasal_helmet"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Gloves" id="Item.studded_arm_guards"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Body" id="Item.nordic_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='brotherhood_of_woods_tier_3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="110"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.lowland_yew_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.vlandia_sword_3_t4"/>
        <equipment slot="Head" id="Item.kettle_helmet_with_leather"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.banded_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='brotherhood_of_woods_tier_2']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="80"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.lowland_longbow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.narrow_sword_t3"/>
        <equipment slot="Head" id="Item.cervelliere_over_cloth_headwrap"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.veteran_mercenary_armor"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_squire']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="30"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="45"/>
        <skill id="TwoHanded" value="10"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="10"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t3"/>
        <equipment slot="Item1" id="Item.morningstar_mace_t3"/>
        <equipment slot="Item2" id="Item.small_heater_shield"/>
        <equipment slot="Head" id="Item.segmented_skullcap_over_laced_coif"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        <equipment slot="Horse" id="Item.vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.light_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t3"/>
        <equipment slot="Item1" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Item2" id="Item.small_heater_shield"/>
        <equipment slot="Head" id="Item.segmented_skullcap_over_laced_coif"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        <equipment slot="Horse" id="Item.vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.light_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.padded_cap"/>
        <equipment slot="Body" id="Item.cloth_tunic"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        <equipment slot="Horse" id="Item.vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.light_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        <equipment slot="Horse" id="Item.vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.light_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Head" id="Item.open_padded_coif"/>
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        <equipment slot="Horse" id="Item.vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.light_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_gallant']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="30"/>
        <skill id="Riding" value="70"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="10"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.YWQQQ"/>
        <equipment slot="Item1" id="Item.small_heater_shield"/>
        <equipment slot="Item2" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.nasal_helmet_over_padded_cloth"/>
        <equipment slot="Body" id="Item.mail_shirt"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_cavalier_boots"/>
        <equipment slot="Horse" id="Item.t2_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        <equipment slot="Horse" id="Item.t2_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        <equipment slot="Horse" id="Item.t2_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        <equipment slot="Horse" id="Item.t2_vlandia_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_tribal_horseman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="30"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="45"/>
        <skill id="TwoHanded" value="10"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.aserai_sword_3_t3"/>
        <equipment slot="Item2" id="Item.bound_adarga"/>
        <equipment slot="Item3" id="Item.eastern_javelin_2_t3"/>
        <equipment slot="Head" id="Item.closed_desert_helmet"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_cavalier_boots"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.aserai_mace_3_t3"/>
        <equipment slot="Item2" id="Item.bound_adarga"/>
        <equipment slot="Item3" id="Item.eastern_javelin_2_t3"/>
        <equipment slot="Head" id="Item.closed_desert_helmet"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_cavalier_boots"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.eastern_silk_clothing"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        <equipment slot="Horse" id="Item.aserai_horse"/>
        <equipment slot="HorseHarness" id="Item.aseran_village_harness"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='karakhuzaits_tier_3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="100"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="110"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_war_bow" />
        <equipment slot="Item1" id="Item.steppe_arrows" />
        <equipment slot="Item2" id="Item.eastern_spear_5_t5" />
        <equipment slot="Item3" id="Item.ridged_sabre_sword_t4" />
        <equipment slot="Head" id="Item.plumed_nomad_helmet" />
        <equipment slot="Cape" id="Item.eastern_studded_shoulders" />
        <equipment slot="Body" id="Item.khuzait_leather_stitched" />
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces" />
        <equipment slot="Leg" id="Item.reinforced_suede_boots" />
        <equipment slot="Horse" id="Item.steppe_war_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.steppe_war_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.eastern_spear_4_t4"/>
        <equipment slot="Item3" id="Item.ridged_sabre_sword_t4"/>
        <equipment slot="Head" id="Item.plumed_nomad_helmet"/>
        <equipment slot="Cape" id="Item.eastern_studded_shoulders"/>
        <equipment slot="Body" id="Item.stitched_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.studded_vambraces"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        <equipment slot="Horse" id="Item.storm_charger"/>
        <equipment slot="HorseHarness" id="Item.steppe_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='karakhuzaits_tier_2']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="80"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_heavy_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.eastern_spear_2_t3"/>
        <equipment slot="Item3" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.nomad_helmet" />
        <equipment slot="Cape" id="Item.eastern_studded_shoulders" />
        <equipment slot="Body" id="Item.eastern_stitched_leather_coat" />
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces" />
        <equipment slot="Leg" id="Item.reinforced_suede_boots" />
        <equipment slot="Horse" id="Item.t2_khuzait_horse" />
        <equipment slot="HorseHarness" id="Item.steppe_harness" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.steppe_heavy_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.eastern_spear_2_t3"/>
        <equipment slot="Item3" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.plumed_fur_lined_helmet"/>
        <equipment slot="Cape" id="Item.eastern_studded_shoulders"/>
        <equipment slot="Body" id="Item.belted_leather_cuirass"/>
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='varyag']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_3_t3"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Item2" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.nasalhelm_over_mail"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.sturgian_chainmale_shortsleeve"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_3_t3"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Item2" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.nasalhelm_over_mail"/>
        <equipment slot="Body" id="Item.sturgian_chainmale_shortsleeve"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_sword_3_t3"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Item2" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.nasalhelm_over_mail"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.sturgian_chainmale_shortsleeve"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_noble_son']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="20"/>
        <skill id="TwoHanded" value="10"/>
        <skill id="Polearm" value="55"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="5"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.decorated_nomad_cap"/>
        <equipment slot="Body" id="Item.khuzait_sturdy_armor"/>
        <equipment slot="Gloves" id="Item.studded_vambraces"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Body" id="Item.khuzait_sturdy_armor"/>
        <equipment slot="Gloves" id="Item.studded_vambraces"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.peaked_fur_hood"/>
        <equipment slot="Body" id="Item.khuzait_sturdy_armor"/>
        <equipment slot="Gloves" id="Item.studded_vambraces"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_2_t2"/>
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_qanqli']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="70"/>
        <skill id="OneHanded" value="45"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="70"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="25"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Item3" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.plumed_fur_lined_helmet"/>
        <equipment slot="Body" id="Item.belted_leather_cuirass"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Item3" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.plumed_fur_lined_helmet"/>
        <equipment slot="Cape" id="Item.eastern_studded_shoulders"/>
        <equipment slot="Body" id="Item.belted_leather_cuirass"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Item3" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Body" id="Item.belted_leather_cuirass"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_warrior_son']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="60"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="25"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="5"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Item1" id="Item.western_riders_kite_shield"/>
        <equipment slot="Head" id="Item.spangenhelm_with_leather"/>
        <equipment slot="Cape" id="Item.padded_leather_shoulders"/>
        <equipment slot="Body" id="Item.northern_padded_cloth"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.western_riders_kite_shield"/>
        <equipment slot="Head" id="Item.spangenhelm_with_padded_cloth"/>
        <equipment slot="Cape" id="Item.padded_leather_shoulders"/>
        <equipment slot="Body" id="Item.northern_padded_cloth"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_sword_3_t3"/>
        <equipment slot="Item1" id="Item.western_riders_kite_shield"/>
        <equipment slot="Head" id="Item.spangenhelm_with_leather"/>
        <equipment slot="Cape" id="Item.padded_leather_shoulders"/>
        <equipment slot="Body" id="Item.northern_padded_cloth"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Body" id="Item.nordic_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_brigand']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="80"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.western_riders_kite_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item3" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Head" id="Item.nasalhelm_over_leather"/>
        <equipment slot="Body" id="Item.northern_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_armwraps"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Item1" id="Item.western_riders_kite_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item3" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Head" id="Item.nasalhelm_over_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_armwraps"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.western_riders_kite_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item3" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Head" id="Item.nasalhelm_over_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_armwraps"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='forest_people_tier_1']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="15"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.mountain_hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.woodland_axe_t3"/>
        <equipment slot="Head" id="Item.vlandia_bandit_cape_b"/>
        <equipment slot="Cape" id="Item.battania_woodland_cloak"/>
        <equipment slot="Body" id="Item.crude_leather_armor"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.highland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.mountain_hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.woodland_axe_t3"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.crude_leather_armor"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.highland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Body" id="Item.nordic_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='jawwal_tier_3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="80"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="130"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="140"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_spear_4_t5"/>
        <equipment slot="Item1" id="Item.steppe_guardian_shield"/>
        <equipment slot="Item2" id="Item.desert_long_sword_t4"/>
        <equipment slot="Item3" id="Item.northern_javelin_3_t4"/>
        <equipment slot="Head" id="Item.open_desert_helmet"/>
        <equipment slot="Body" id="Item.aserai_robe_c_chain"/>
        <equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.war_camel"/>
        <equipment slot="HorseHarness" id="Item.camel_saddle_b"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_spear_5_t5"/>
        <equipment slot="Item1" id="Item.steppe_guardian_shield"/>
        <equipment slot="Item2" id="Item.khuzait_mace_4_t5"/>
        <equipment slot="Item3" id="Item.northern_javelin_3_t4"/>
        <equipment slot="Head" id="Item.closed_desert_helmet"/>
        <equipment slot="Body" id="Item.aserai_robe_c_chain"/>
        <equipment slot="Gloves" id="Item.plated_strip_gauntlets"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.war_camel"/>
        <equipment slot="HorseHarness" id="Item.camel_saddle_b"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.eastern_spear_4_t4"/>
        <equipment slot="Item1" id="Item.stronger_eastern_wicker_shield"/>
        <equipment slot="Item2" id="Item.desert_long_sword_t4"/>
        <equipment slot="Item3" id="Item.eastern_javelin_1_t2"/>
        <equipment slot="Body" id="Item.layered_robe"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.war_camel"/>
        <equipment slot="HorseHarness" id="Item.camel_saddle"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.desert_cap"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.eastern_spear_4_t4"/>
        <equipment slot="Item1" id="Item.stronger_eastern_wicker_shield"/>
        <equipment slot="Item2" id="Item.desert_long_sword_t4"/>
        <equipment slot="Item3" id="Item.eastern_javelin_1_t2"/>
        <equipment slot="Body" id="Item.layered_robe"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.war_camel"/>
        <equipment slot="HorseHarness" id="Item.camel_saddle"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.desert_cap"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='jawwal_tier_2']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="110"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="110"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="110"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.triangluar_spear_t3"/>
        <equipment slot="Item1" id="Item.stronger_eastern_wicker_shield"/>
        <equipment slot="Item2" id="Item.desert_long_sword_t4"/>
        <equipment slot="Item3" id="Item.eastern_javelin_1_t2"/>
        <equipment slot="Cape" id="Item.leopard_pelt"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.camel"/>
        <equipment slot="HorseHarness" id="Item.camel_saddle"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.triangluar_spear_t3"/>
        <equipment slot="Item1" id="Item.stronger_footmans_wicker_shield"/>
        <equipment slot="Item2" id="Item.desert_long_sword_t4"/>
        <equipment slot="Item3" id="Item.eastern_javelin_1_t2"/>
        <equipment slot="Cape" id="Item.leopard_pelt"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.camel"/>
        <equipment slot="HorseHarness" id="Item.camel_saddle"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.triangluar_spear_t3"/>
        <equipment slot="Item1" id="Item.stronger_footmans_wicker_shield"/>
        <equipment slot="Item2" id="Item.desert_long_sword_t4"/>
        <equipment slot="Item3" id="Item.eastern_javelin_1_t2"/>
        <equipment slot="Head" id="Item.tight_head_scarf"/>
        <equipment slot="Cape" id="Item.leopard_pelt"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.camel"/>
        <equipment slot="HorseHarness" id="Item.camel_saddle"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sword_sisters_sister_t4']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="110"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="110"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="90"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.narrow_sword_t3"/>
        <equipment slot="Item1" id="Item.crossbow_b"/>
        <equipment slot="Item2" id="Item.bolt_b"/>
        <equipment slot="Item3" id="Item.ironrim_riders_kite_shield"/>
        <equipment slot="Cape" id="Item.a_battania_cloak_a"/>
        <equipment slot="Body" id="Item.eastern_studded_leather"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_3_t3"/>
        <equipment slot="Item1" id="Item.crossbow_b"/>
        <equipment slot="Item2" id="Item.bolt_b"/>
        <equipment slot="Item3" id="Item.ironrim_riders_kite_shield"/>
        <equipment slot="Body" id="Item.basic_imperial_leather_armor"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Item1" id="Item.crossbow_b"/>
        <equipment slot="Item2" id="Item.bolt_b"/>
        <equipment slot="Item3" id="Item.ironrim_riders_kite_shield"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='eastern_mounted_mercenary_t5']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="130"/>
        <skill id="OneHanded" value="140"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="140"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_war_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_4_t4"/>
        <equipment slot="Head" id="Item.sturgia_heavy_cavalary_helmet"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.sturgian_chainmale_longsleeve"/>
        <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        <equipment slot="Horse" id="Item.t3_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Head" id="Item.nordic_leather_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.layered_leather_tunic"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        <equipment slot="Horse" id="Item.noble_horse_eastern"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Head" id="Item.nordic_leather_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_padded_cloth"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        <equipment slot="Horse" id="Item.noble_horse_eastern"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_3_t3"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        <equipment slot="Horse" id="Item.noble_horse_eastern"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='eastern_mounted_mercenary_t4']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="100"/>
        <skill id="OneHanded" value="110"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="110"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_steppe_bow"/>
        <equipment slot="Item1" id="Item.khuzait_sword_5_t4"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.steppe_arrows"/>
        <equipment slot="Head" id="Item.imperial_mail_coif"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.sturgian_chainmale_shortsleeve"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_cavalier_boots"/>
        <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Head" id="Item.nordic_leather_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.layered_leather_tunic"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        <equipment slot="Horse" id="Item.noble_horse_eastern"/>
        <equipment slot="HorseHarness" id="Item.steppe_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Head" id="Item.nordic_leather_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_padded_cloth"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        <equipment slot="Horse" id="Item.noble_horse_eastern"/>
        <equipment slot="HorseHarness" id="Item.steppe_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_3_t3"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        <equipment slot="Horse" id="Item.noble_horse_eastern"/>
        <equipment slot="HorseHarness" id="Item.steppe_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sword_sisters_sister_infantry_t5']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="50"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="135"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_sword_3_t4"/>
        <equipment slot="Item1" id="Item.crossbow_d"/>
        <equipment slot="Item2" id="Item.bolt_b"/>
        <equipment slot="Item3" id="Item.wide_heater_shield"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.mail_shirt"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_sword_4_t4"/>
        <equipment slot="Item1" id="Item.crossbow_d"/>
        <equipment slot="Item2" id="Item.bolt_b"/>
        <equipment slot="Item3" id="Item.wide_heater_shield"/>
        <equipment slot="Body" id="Item.banded_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Item1" id="Item.crossbow_d"/>
        <equipment slot="Item2" id="Item.bolt_b"/>
        <equipment slot="Item3" id="Item.wide_heater_shield"/>
        <equipment slot="Body" id="Item.sturgian_chainmale_shortsleeve"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sword_sisters_sister_t5']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="130"/>
        <skill id="OneHanded" value="120"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="135"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_4_t4"/>
        <equipment slot="Item1" id="Item.crossbow_g"/>
        <equipment slot="Item2" id="Item.bolt_b"/>
        <equipment slot="Item3" id="Item.heavy_horsemans_kite_shield"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.imperial_mail_vest"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_cavalier_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Item1" id="Item.crossbow_g"/>
        <equipment slot="Item2" id="Item.bolt_b"/>
        <equipment slot="Item3" id="Item.heavy_horsemans_kite_shield"/>
        <equipment slot="Body" id="Item.imperial_mail_over_leather"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_cavalier_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_4_t4"/>
        <equipment slot="Item1" id="Item.crossbow_g"/>
        <equipment slot="Item2" id="Item.bolt_b"/>
        <equipment slot="Item3" id="Item.heavy_horsemans_kite_shield"/>
        <equipment slot="Body" id="Item.empire_horseman_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='western_mercenary_t5']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="145"/>
        <skill id="TwoHanded" value="90"/>
        <skill id="Polearm" value="140"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="60"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.fine_pike_t4"/>
        <equipment slot="Item1" id="Item.vlandia_sword_4_t4"/>
        <equipment slot="Head" id="Item.kettle_hat_over_mail_coif"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.legionary_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.fine_pike_t4"/>
        <equipment slot="Item1" id="Item.vlandia_sword_3_t4"/>
        <equipment slot="Head" id="Item.kettle_helmet_over_mail"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.sturgian_chainmale_longsleeve"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.fine_pike_t4"/>
        <equipment slot="Item1" id="Item.vlandia_sword_3_t4"/>
        <equipment slot="Head" id="Item.kettle_helmet_over_laced_coif"/>
        <equipment slot="Cape" id="Item.imperial_studded_strip_shoulders"/>
        <equipment slot="Body" id="Item.legionary_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='western_mercenary_t4']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="110"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="110"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="120"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="45"/>
        <skill id="Throwing" value="45"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.fine_pike_t4"/>
        <equipment slot="Item1" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.kettle_helmet_with_leather"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.mail_shirt"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.fine_pike_t4"/>
        <equipment slot="Item1" id="Item.vlandia_sword_3_t4"/>
        <equipment slot="Head" id="Item.kettle_helmet_over_padded_cap"/>
        <equipment slot="Body" id="Item.imperial_mail_vest"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.fine_pike_t4"/>
        <equipment slot="Item1" id="Item.vlandia_sword_3_t4"/>
        <equipment slot="Head" id="Item.kettle_hat_over_padded_cloth"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.banded_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='western_crossbow_t4']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="90"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="130"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_b"/>
        <equipment slot="Item1" id="Item.bolt_a"/>
        <equipment slot="Item2" id="Item.fortified_kite_shield"/>
        <equipment slot="Item3" id="Item.empire_sword_3_t3"/>
        <equipment slot="Head" id="Item.kettle_helmet_with_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.imperial_mail_vest"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='western_crossbow_t5']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="120"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="120"/>
        <skill id="TwoHanded" value="70"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="80"/>
        <skill id="Crossbow" value="160"/>
        <skill id="Throwing" value="50"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_d"/>
        <equipment slot="Item1" id="Item.bolt_c"/>
        <equipment slot="Item2" id="Item.empire_sword_4_t4"/>
        <equipment slot="Item3" id="Item.pavise_shield"/>
        <equipment slot="Head" id="Item.kettle_helmet_over_mail"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_sloven_over_mail"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='eastern_mercenary_t5']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="140"/>
        <skill id="TwoHanded" value="110"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.khuzait_mace_2_t4"/>
        <equipment slot="Item1" id="Item.steppe_guardian_shield"/>
        <equipment slot="Item2" id="Item.vlandia_2hsword_1_t5"/>
        <equipment slot="Head" id="Item.pointed_skullcap_with_mail"/>
        <equipment slot="Cape" id="Item.a_aserai_scale_b_shoulder_b"/>
        <equipment slot="Body" id="Item.leather_strips_over_padded_robe"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.khuzait_mace_2_t4"/>
        <equipment slot="Item1" id="Item.steppe_guardian_shield"/>
        <equipment slot="Item2" id="Item.vlandia_2hsword_1_t5"/>
        <equipment slot="Head" id="Item.pointed_skullcap_over_laced_coif"/>
        <equipment slot="Cape" id="Item.a_aserai_scale_b_shoulder_b"/>
        <equipment slot="Body" id="Item.leather_strips_over_padded_robe"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.khuzait_mace_2_t4"/>
        <equipment slot="Item1" id="Item.steppe_guardian_shield"/>
        <equipment slot="Item2" id="Item.vlandia_2hsword_1_t5"/>
        <equipment slot="Head" id="Item.pointed_skullcap_with_mail"/>
        <equipment slot="Cape" id="Item.a_aserai_scale_b_shoulder_d"/>
        <equipment slot="Body" id="Item.leather_strips_over_padded_robe"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.eastern_cap"/>
        <equipment slot="Body" id="Item.studded_leather_waistcoat"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='eastern_mercenary_t4']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="45"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_mace_2_t2"/>
        <equipment slot="Item1" id="Item.decorated_steppe_shield"/>
        <equipment slot="Item2" id="Item.southern_throwing_axe_1_t4"/>
        <equipment slot="Head" id="Item.closed_desert_helmet"/>
        <equipment slot="Cape" id="Item.khuzait_leather_pauldron"/>
        <equipment slot="Body" id="Item.khuzait_lamellar_strapped"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_mace_2_t2"/>
        <equipment slot="Item1" id="Item.decorated_steppe_shield"/>
        <equipment slot="Item2" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.open_desert_helmet"/>
        <equipment slot="Cape" id="Item.khuzait_leather_pauldron"/>
        <equipment slot="Body" id="Item.khuzait_lamellar_strapped"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.eastern_cap"/>
        <equipment slot="Body" id="Item.studded_leather_waistcoat"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="30"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.flat_heater_shield"/>
        <equipment slot="Item2" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.segmented_cervelliere_over_padded_cloth"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.flat_heater_shield"/>
        <equipment slot="Item2" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.segmented_cervelliere_over_laced_coif"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sword_sisters_sister_t3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="65"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="60"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Item1" id="Item.crossbow_e"/>
        <equipment slot="Item2" id="Item.bolt_b"/>
        <equipment slot="Body" id="Item.sleeveless_padded_coat"/>
        <equipment slot="Gloves" id="Item.padded_vambrace"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Item1" id="Item.crossbow_e"/>
        <equipment slot="Item2" id="Item.bolt_b"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.northern_padded_cloth"/>
        <equipment slot="Gloves" id="Item.padded_vambrace"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.crossbow_e"/>
        <equipment slot="Item2" id="Item.bolt_b"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.padded_coat"/>
        <equipment slot="Gloves" id="Item.padded_vambrace"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_trained_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="70"/>
        <skill id="Crossbow" value="30"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.mountain_hunting_bow" />
        <equipment slot="Item1" id="Item.barbed_arrows" />
        <equipment slot="Item2" id="Item.barbed_arrows" />
        <equipment slot="Item3" id="Item.empire_sword_1_t2" />
        <equipment slot="Head" id="Item.roundkettle_over_imperial_leather" />
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_e" />
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace" />
        <equipment slot="Leg" id="Item.leather_cavalier_boots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.mountain_hunting_bow" />
        <equipment slot="Item1" id="Item.barbed_arrows" />
        <equipment slot="Item2" id="Item.barbed_arrows" />
        <equipment slot="Item3" id="Item.empire_sword_7_t2" />
        <equipment slot="Head" id="Item.roundkettle_over_imperial_leather" />
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_e" />
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace" />
        <equipment slot="Leg" id="Item.leather_cavalier_boots" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_infantryman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.iron_spatha_sword_t2" />
        <equipment slot="Item1" id="Item.imperial_spear_t2" />
        <equipment slot="Item2" id="Item.reinforced_flat_kite_shield" />
        <equipment slot="Head" id="Item.laced_coif" />
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_a" />
        <equipment slot="Gloves" id="Item.padded_vambrace" />
        <equipment slot="Leg" id="Item.leather_cavalier_boots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_7_t2" />
        <equipment slot="Item1" id="Item.imperial_spear_t2" />
        <equipment slot="Item2" id="Item.reinforced_flat_kite_shield" />
        <equipment slot="Head" id="Item.open_padded_coif" />
        <equipment slot="Cape" id="Item.scarf" />
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_a" />
        <equipment slot="Leg" id="Item.leather_cavalier_boots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_7_t2" />
        <equipment slot="Item1" id="Item.imperial_spear_t2" />
        <equipment slot="Item2" id="Item.reinforced_flat_kite_shield" />
        <equipment slot="Head" id="Item.open_padded_coif" />
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_a" />
        <equipment slot="Gloves" id="Item.padded_vambrace" />
        <equipment slot="Leg" id="Item.leather_cavalier_boots" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.bandit_leather_water_flask"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_trained_warrior']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_spear_3_t3" />
        <equipment slot="Item1" id="Item.battania_large_shield_c" />
        <equipment slot="Item2" id="Item.battania_sword_2_t3" />
        <equipment slot="Head" id="Item.helmet_with_faceguard" />
        <equipment slot="Cape" id="Item.battania_shoulder_furr" />
        <equipment slot="Body" id="Item.battania_woodland_outfit" />
        <equipment slot="Gloves" id="Item.rough_tied_bracers" />
        <equipment slot="Leg" id="Item.battania_fur_boots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_spear_3_t3" />
        <equipment slot="Item1" id="Item.battania_large_shield_c" />
        <equipment slot="Item2" id="Item.battania_sword_3_t3" />
        <equipment slot="Head" id="Item.helmet_with_faceguard" />
        <equipment slot="Body" id="Item.battania_woodland_outfit" />
        <equipment slot="Gloves" id="Item.rough_tied_bracers" />
        <equipment slot="Leg" id="Item.battania_fur_boots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_spear_3_t3" />
        <equipment slot="Item1" id="Item.battania_large_shield_c" />
        <equipment slot="Item2" id="Item.battania_sword_3_t3" />
        <equipment slot="Head" id="Item.helmet_with_faceguard" />
        <equipment slot="Cape" id="Item.battania_shoulder_furr" />
        <equipment slot="Body" id="Item.battania_woodland_outfit" />
        <equipment slot="Gloves" id="Item.rough_tied_bracers" />
        <equipment slot="Leg" id="Item.battania_fur_boots" />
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_footman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_sword_1_t2"/>
        <equipment slot="Item1" id="Item.oval_shield"/>
        <equipment slot="Item2" id="Item.southern_spear_4_t3"/>
        <equipment slot="Head" id="Item.pointed_skullcap_over_laced_coif"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_mace_3_t3"/>
        <equipment slot="Item1" id="Item.oval_shield"/>
        <equipment slot="Item2" id="Item.southern_spear_4_t3"/>
        <equipment slot="Head" id="Item.pointed_skullcap_over_laced_coif"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_mace_3_t3"/>
        <equipment slot="Item1" id="Item.oval_shield"/>
        <equipment slot="Item2" id="Item.southern_spear_4_t3"/>
        <equipment slot="Head" id="Item.pointed_skullcap_over_laced_coif"/>
        <equipment slot="Cape" id="Item.desert_leather_shoulderpad"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.aserai_civil_c_head"/>
        <equipment slot="Body" id="Item.aserai_civil_a"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Body" id="Item.aserai_civil_c"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.falchion_sword_t2"/>
        <equipment slot="Head" id="Item.tuareg"/>
        <equipment slot="Body" id="Item.aserai_civil_b"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_recruit']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="20"/>
        <skill id="TwoHanded" value="10"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="5"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_sword_2_t2"/>
        <equipment slot="Item1" id="Item.adarga"/>
        <equipment slot="Head" id="Item.aserai_civil_e_hscarf"/>
        <equipment slot="Body" id="Item.layered_robe"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Item1" id="Item.adarga"/>
        <equipment slot="Head" id="Item.aserai_civil_c_head"/>
        <equipment slot="Body" id="Item.layered_robe"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item1" id="Item.adarga"/>
        <equipment slot="Head" id="Item.aserai_civil_e_hscarf"/>
        <equipment slot="Body" id="Item.layered_robe"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item1" id="Item.adarga"/>
        <equipment slot="Head" id="Item.aserai_civil_c_head"/>
        <equipment slot="Body" id="Item.layered_robe"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.aserai_civil_c_head"/>
        <equipment slot="Body" id="Item.aserai_civil_a"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Body" id="Item.aserai_civil_c"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.falchion_sword_t2"/>
        <equipment slot="Head" id="Item.tuareg"/>
        <equipment slot="Body" id="Item.aserai_civil_b"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.aserai_civil_c_head"/>
        <equipment slot="Body" id="Item.aserai_civil_a"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Body" id="Item.aserai_civil_c"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.falchion_sword_t2"/>
        <equipment slot="Head" id="Item.tuareg"/>
        <equipment slot="Body" id="Item.aserai_civil_b"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_nomad']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="15"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="20"/>
        <skill id="TwoHanded" value="5"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="15"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.khuzait_mace_1_t2"/>
        <equipment slot="Item1" id="Item.sling_wool"/>
        <equipment slot="Item2" id="Item.sling_stoneammo"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat_b"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Item1" id="Item.sling_wool"/>
        <equipment slot="Item2" id="Item.sling_stoneammo"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat_b"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Item1" id="Item.sling_wool"/>
        <equipment slot="Item2" id="Item.sling_stoneammo"/>
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_2_t2"/>
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_militia_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.imperial_spear_t2"/>
        <equipment slot="Item1" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Item2" id="Item.light_horsemans_kite_shield"/>
        <equipment slot="Body" id="Item.tunic_with_shoulder_pads"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.imperial_spear_t2"/>
        <equipment slot="Item1" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Item2" id="Item.light_horsemans_kite_shield"/>
        <equipment slot="Head" id="Item.laced_cloth_coif"/>
        <equipment slot="Body" id="Item.bandit_leather_water_flask"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.imperial_spear_t2"/>
        <equipment slot="Item1" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Item2" id="Item.light_horsemans_kite_shield"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.bandit_leather_water_flask"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.imperial_spear_t2"/>
        <equipment slot="Item1" id="Item.empire_mace_1_t2"/>
        <equipment slot="Item2" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Head" id="Item.laced_cloth_coif"/>
        <equipment slot="Body" id="Item.hemp_tunic"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_militia_veteran_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="30"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.imperial_spear_t2"/>
        <equipment slot="Item1" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item2" id="Item.studded_bound_kite_shield"/>
        <equipment slot="Head" id="Item.imperial_open_mail_coif"/>
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_b"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.imperial_spear_t2"/>
        <equipment slot="Item1" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item2" id="Item.studded_bound_kite_shield"/>
        <equipment slot="Head" id="Item.imperial_padded_coif"/>
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_c"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.imperial_spear_t2"/>
        <equipment slot="Item1" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item2" id="Item.studded_bound_kite_shield"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_d"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.imperial_spear_t2"/>
        <equipment slot="Item1" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item2" id="Item.reinforced_kite_shield"/>
        <equipment slot="Head" id="Item.imperial_padded_coif"/>
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_d"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_militia_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Body" id="Item.hemp_tunic"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Body" id="Item.peasant_costume"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Head" id="Item.merchants_hat"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Head" id="Item.merchants_hat"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_militia_veteran_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="100"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.small_spurred_axe_t2"/>
        <equipment slot="Head" id="Item.imperial_padded_coif"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_e"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.small_bit_axe_t2"/>
        <equipment slot="Head" id="Item.imperial_open_mail_coif"/>
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_a"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.small_spurred_axe_t2"/>
        <equipment slot="Head" id="Item.imperial_leather_coif"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.small_spurred_axe_t2"/>
        <equipment slot="Head" id="Item.imperial_leather_coif"/>
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_f"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_militia_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Head" id="Item.aserai_civil_e_hscarf"/>
        <equipment slot="Body" id="Item.aserai_civil_a"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Head" id="Item.aserai_civil_hscarf_b"/>
        <equipment slot="Body" id="Item.aserai_civil_e"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Head" id="Item.turban"/>
        <equipment slot="Body" id="Item.aserai_civil_d"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Head" id="Item.turban"/>
        <equipment slot="Body" id="Item.aserai_civil_d"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_militia_veteran_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="100"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <xsl:copy-of select="Equipments"/>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_militia_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_1_t2"/>
        <equipment slot="Item1" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item2" id="Item.battania_targe_b"/>
        <equipment slot="Body" id="Item.battania_civil_a"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_1_t2"/>
        <equipment slot="Item1" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Item2" id="Item.battania_targe_b"/>
        <equipment slot="Cape" id="Item.battania_cloak"/>
        <equipment slot="Body" id="Item.battania_civil_a"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_1_t2"/>
        <equipment slot="Item1" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item2" id="Item.battania_targe_b"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.battania_civil_b"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.northern_spear_1_t2"/>
        <equipment slot="Item1" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item2" id="Item.old_kite_shield"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.battania_civil_b"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.northern_spear_1_t2"/>
        <equipment slot="Item1" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item2" id="Item.old_kite_shield"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.battania_civil_b"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_militia_veteran_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="30"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_1_t2"/>
        <equipment slot="Item1" id="Item.battania_large_shield_c"/>
        <equipment slot="Item2" id="Item.battania_sword_1_t2"/>
        <equipment slot="Head" id="Item.leather_studdedhelm"/>
        <equipment slot="Cape" id="Item.battania_shoulder_strap"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_1_t2"/>
        <equipment slot="Item1" id="Item.battania_large_shield_c"/>
        <equipment slot="Item2" id="Item.falchion_sword_t2"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_1_t2"/>
        <equipment slot="Item1" id="Item.battania_large_shield_c"/>
        <equipment slot="Item2" id="Item.battania_sword_1_t2"/>
        <equipment slot="Head" id="Item.leather_studdedhelm"/>
        <equipment slot="Cape" id="Item.battania_shoulder_strap_cloak"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.military_fork_t2"/>
        <equipment slot="Item1" id="Item.battania_large_shield_c"/>
        <equipment slot="Item2" id="Item.battania_sword_1_t2"/>
        <equipment slot="Head" id="Item.leather_studdedhelm"/>
        <equipment slot="Cape" id="Item.battania_shoulder_strap_cloak"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_militia_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_ranger_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Head" id="Item.battania_civil_hood"/>
        <equipment slot="Body" id="Item.battania_civil_a"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_ranger_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_pickaxe_1_t1"/>
        <equipment slot="Head" id="Item.battania_civil_hood"/>
        <equipment slot="Body" id="Item.battania_civil_b"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.mountain_hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hammer_2_t1"/>
        <equipment slot="Body" id="Item.battania_civil_c"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.mountain_hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hammer_2_t1"/>
        <equipment slot="Body" id="Item.battania_civil_b"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_militia_veteran_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="100"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_ranger_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.battania_axe_1_t2"/>
        <equipment slot="Head" id="Item.battania_civil_hood"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.long_fur_coat"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_ranger_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.battania_axe_1_t2"/>
        <equipment slot="Head" id="Item.battania_civil_hood"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.long_fur_coat"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_ranger_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.battania_sword_1_t2"/>
        <equipment slot="Head" id="Item.battania_civil_hood"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.highland_ranger_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.battania_sword_1_t2"/>
        <equipment slot="Head" id="Item.battania_civil_hood"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_militia_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_spear_1_t2"/>
        <equipment slot="Item1" id="Item.bound_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.peasant_hammer_2_t1"/>
        <equipment slot="Head" id="Item.nordic_leather_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_spear_1_t2"/>
        <equipment slot="Item1" id="Item.bound_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Cape" id="Item.padded_leather_shoulders"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_spear_1_t2"/>
        <equipment slot="Item1" id="Item.bound_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.tundra_tunic"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.northern_spear_1_t2"/>
        <equipment slot="Item1" id="Item.viking_round_shield"/>
        <equipment slot="Item2" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Head" id="Item.nordic_leather_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.roughcloth_shortcoat"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.northern_spear_1_t2"/>
        <equipment slot="Item1" id="Item.viking_round_shield"/>
        <equipment slot="Item2" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Head" id="Item.nordic_leather_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.roughcloth_shortcoat"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_militia_veteran_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="30"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_spear_1_t2" />
        <equipment slot="Item1" id="Item.leather_bound_kite_shield" />
        <equipment slot="Item2" id="Item.small_bit_axe_t2" />
        <equipment slot="Head" id="Item.nasalhelm_over_leather" />
        <equipment slot="Cape" id="Item.scarf" />
        <equipment slot="Body" id="Item.nordic_sloven" />
        <equipment slot="Gloves" id="Item.guarded_armwraps" />
        <equipment slot="Leg" id="Item.highland_boots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_spear_1_t2" />
        <equipment slot="Item1" id="Item.leather_bound_kite_shield" />
        <equipment slot="Item2" id="Item.small_bit_axe_t2" />
        <equipment slot="Head" id="Item.nasalhelm_over_leather" />
        <equipment slot="Cape" id="Item.padded_leather_shoulders" />
        <equipment slot="Body" id="Item.nordic_sloven" />
        <equipment slot="Gloves" id="Item.guarded_armwraps" />
        <equipment slot="Leg" id="Item.highland_boots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_spear_1_t2" />
        <equipment slot="Item1" id="Item.leather_bound_kite_shield" />
        <equipment slot="Item2" id="Item.small_bit_axe_t2" />
        <equipment slot="Head" id="Item.roughhide_cap" />
        <equipment slot="Cape" id="Item.scarf" />
        <equipment slot="Body" id="Item.nordic_sloven" />
        <equipment slot="Gloves" id="Item.guarded_armwraps" />
        <equipment slot="Leg" id="Item.highland_boots" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.northern_spear_1_t2" />
        <equipment slot="Item1" id="Item.western_riders_kite_shield" />
        <equipment slot="Item2" id="Item.small_spurred_axe_t2" />
        <equipment slot="Head" id="Item.roughhide_cap" />
        <equipment slot="Cape" id="Item.battania_civil_cape" />
        <equipment slot="Body" id="Item.nordic_sloven" />
        <equipment slot="Gloves" id="Item.guarded_armwraps" />
        <equipment slot="Leg" id="Item.highland_leg_wrappings" />
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_militia_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item1" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item2" id="Item.desert_oval_shield"/>
        <equipment slot="Head" id="Item.aserai_civil_hscarf_a"/>
        <equipment slot="Body" id="Item.aserai_civil_a"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item1" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Item2" id="Item.desert_oval_shield"/>
        <equipment slot="Head" id="Item.aserai_civil_hscarf_b"/>
        <equipment slot="Body" id="Item.layered_robe"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item1" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item2" id="Item.desert_oval_shield"/>
        <equipment slot="Head" id="Item.aserai_civil_hscarf_a"/>
        <equipment slot="Body" id="Item.aserai_civil_e"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.eastern_spear_1_t2"/>
        <equipment slot="Item1" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item2" id="Item.desert_oval_shield"/>
        <equipment slot="Head" id="Item.open_desert_helmet"/>
        <equipment slot="Body" id="Item.aserai_civil_e"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_militia_veteran_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="30"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item1" id="Item.aserai_sword_2_t2"/>
        <equipment slot="Item2" id="Item.oval_shield"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item1" id="Item.aserai_sword_2_t2"/>
        <equipment slot="Item2" id="Item.oval_shield"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item1" id="Item.aserai_mace_2_t2"/>
        <equipment slot="Item2" id="Item.oval_shield"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.eastern_spear_1_t2"/>
        <equipment slot="Item1" id="Item.aserai_axe_2_t2"/>
        <equipment slot="Item2" id="Item.oval_shield"/>
        <equipment slot="Head" id="Item.open_desert_helmet"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_militia_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t3"/>
        <equipment slot="Item1" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item2" id="Item.bracketed_heater_shield"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.bandit_leather_water_flask"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t3"/>
        <equipment slot="Item1" id="Item.peasant_pickaxe_1_t1"/>
        <equipment slot="Item2" id="Item.bracketed_heater_shield"/>
        <equipment slot="Body" id="Item.bandit_leather_water_flask"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t3"/>
        <equipment slot="Item1" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Item2" id="Item.bracketed_heater_shield"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.western_spear_4_t3"/>
        <equipment slot="Item1" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Item2" id="Item.bracketed_heater_shield"/>
        <equipment slot="Item3" id="Item.falchion_sword_t2"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_militia_veteran_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="30"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t3"/>
        <equipment slot="Item1" id="Item.vlandia_axe_1_t3"/>
        <equipment slot="Item2" id="Item.bracketed_heater_shield"/>
        <equipment slot="Head" id="Item.arming_coif"/>
        <equipment slot="Body" id="Item.padded_coat"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t3"/>
        <equipment slot="Item1" id="Item.vlandia_axe_1_t3"/>
        <equipment slot="Item2" id="Item.bracketed_heater_shield"/>
        <equipment slot="Head" id="Item.open_padded_coif"/>
        <equipment slot="Body" id="Item.padded_short_coat"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t3"/>
        <equipment slot="Item1" id="Item.vlandia_axe_1_t3"/>
        <equipment slot="Item2" id="Item.bracketed_heater_shield"/>
        <equipment slot="Head" id="Item.arming_coif"/>
        <equipment slot="Body" id="Item.leather_coat"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.western_spear_2_t2"/>
        <equipment slot="Item1" id="Item.vlandia_axe_1_t3"/>
        <equipment slot="Item2" id="Item.bracketed_heater_shield"/>
        <equipment slot="Head" id="Item.open_padded_coif"/>
        <equipment slot="Body" id="Item.padded_leather_shirt"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_militia_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_a"/>
        <equipment slot="Item1" id="Item.bolt_a"/>
        <equipment slot="Item2" id="Item.bolt_a"/>
        <equipment slot="Item3" id="Item.peasant_pickaxe_1_t1"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.bandit_leather_water_flask"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_a"/>
        <equipment slot="Item1" id="Item.bolt_a"/>
        <equipment slot="Item2" id="Item.bolt_a"/>
        <equipment slot="Item3" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.long_hemp_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_a"/>
        <equipment slot="Item1" id="Item.bolt_a"/>
        <equipment slot="Item2" id="Item.bolt_a"/>
        <equipment slot="Item3" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.long_hemp_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.crossbow_a"/>
        <equipment slot="Item1" id="Item.bolt_a"/>
        <equipment slot="Item2" id="Item.bolt_a"/>
        <equipment slot="Item3" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_militia_veteran_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="100"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <xsl:copy-of select="Equipments"/>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_militia_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.khuzait_mace_1_t2"/>
        <equipment slot="Item2" id="Item.footmans_wicker_shield"/>
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat_b"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Item2" id="Item.footmans_wicker_shield"/>
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat_b"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item2" id="Item.footmans_wicker_shield"/>
        <equipment slot="Head" id="Item.peaked_fur_hood"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.eastern_spear_1_t2"/>
        <equipment slot="Item1" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item2" id="Item.battered_kite_shield"/>
        <equipment slot="Head" id="Item.peaked_fur_hood"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_militia_veteran_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="30"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Item2" id="Item.stronger_footmans_wicker_shield"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Cape" id="Item.eastern_studded_shoulders"/>
        <equipment slot="Body" id="Item.studded_steppe_leather"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.khuzait_mace_1_t2"/>
        <equipment slot="Item2" id="Item.stronger_footmans_wicker_shield"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Body" id="Item.crude_leather_armor"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Item1" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Item2" id="Item.stronger_footmans_wicker_shield"/>
        <equipment slot="Head" id="Item.fur_hood"/>
        <equipment slot="Body" id="Item.studded_steppe_leather"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.eastern_spear_1_t2"/>
        <equipment slot="Item1" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Item2" id="Item.stronger_footmans_wicker_shield"/>
        <equipment slot="Head" id="Item.fur_hood"/>
        <equipment slot="Body" id="Item.khuzait_sturdy_armor"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_militia_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_pickaxe_1_t1"/>
        <equipment slot="Head" id="Item.nomad_cap"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat_b"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.khuzait_civil_coat_b"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hammer_2_t1"/>
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_militia_veteran_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="100"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_mace_1_t2"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Body" id="Item.khuzait_sturdy_armor"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_mace_1_t2"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.steppe_heavy_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.khuzait_belt_leather"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_militia_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.roughcloth_shortcoat"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.peasant_hammer_2_t1"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_militia_veteran_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="100"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.small_spurred_axe_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.small_spurred_axe_t2"/>
        <equipment slot="Head" id="Item.northern_fur_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.heavy_nordic_tunic"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nordic_shortbow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.small_spurred_axe_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.small_spurred_axe_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.heavy_nordic_tunic"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_recruit']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="20"/>
        <skill id="TwoHanded" value="10"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="5"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="5"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_mace_1_t2"/>
        <equipment slot="Item1" id="Item.horsemans_heater_shield"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.sackcloth_tunic"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_mace_1_t2"/>
        <equipment slot="Item1" id="Item.horsemans_heater_shield"/>
        <equipment slot="Head" id="Item.padded_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.bandit_leather_water_flask"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Item1" id="Item.horsemans_heater_shield"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.bandit_leather_water_flask"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Item1" id="Item.horsemans_heater_shield"/>
        <equipment slot="Head" id="Item.padded_cap"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.sackcloth_tunic"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.padded_cap"/>
        <equipment slot="Body" id="Item.cloth_tunic"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Head" id="Item.open_padded_coif"/>
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_recruit']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="0"/>
        <skill id="OneHanded" value="20"/>
        <skill id="TwoHanded" value="10"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="5"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="10"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Item1" id="Item.battered_horsemans_kite_shield"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_shoulder_pads"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Item1" id="Item.battered_horsemans_kite_shield"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Item1" id="Item.battered_horsemans_kite_shield"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.bandit_leather_water_flask"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_recruit']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="20"/>
        <skill id="TwoHanded" value="10"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="5"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="10"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.old_horsemans_kite_shield"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.tundra_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Item1" id="Item.old_horsemans_kite_shield"/>
        <equipment slot="Body" id="Item.tundra_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.old_horsemans_kite_shield"/>
        <equipment slot="Body" id="Item.tundra_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Item1" id="Item.old_horsemans_kite_shield"/>
        <equipment slot="Body" id="Item.tundra_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Body" id="Item.nordic_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_volunteer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="20"/>
        <skill id="TwoHanded" value="10"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="5"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="10"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_maul_t1_2"/>
        <equipment slot="Cape" id="Item.battania_civil_cloak"/>
        <equipment slot="Body" id="Item.battania_civil_a"/>
        <equipment slot="Leg" id="Item.rough_tied_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_hatchet_1_t1"/>
        <equipment slot="Cape" id="Item.battania_civil_cloak"/>
        <equipment slot="Body" id="Item.battania_civil_a"/>
        <equipment slot="Leg" id="Item.rough_tied_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_mace_2_t2"/>
        <equipment slot="Cape" id="Item.battania_civil_cloak"/>
        <equipment slot="Body" id="Item.battania_civil_b"/>
        <equipment slot="Leg" id="Item.rough_tied_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.peasant_maul_t1_2"/>
        <equipment slot="Cape" id="Item.battania_civil_cloak"/>
        <equipment slot="Body" id="Item.battania_civil_b"/>
        <equipment slot="Leg" id="Item.rough_tied_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Body" id="Item.battania_light_armor_b"/>
        <equipment slot="Gloves" id="Item.armwraps"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Body" id="Item.bandit_gambeson"/>
        <equipment slot="Gloves" id="Item.strapped_leather_bracers"/>
        <equipment slot="Leg" id="Item.turndown_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Head" id="Item.wrapped_headcloth"/>
        <equipment slot="Body" id="Item.bandit_gambeson"/>
        <equipment slot="Gloves" id="Item.guarded_armwraps"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_tribal_warrior']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="15"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Item3" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.crude_leather_armor"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Item3" id="Item.eastern_spear_3_t3"/>
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.crude_leather_armor"/>
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_2_t2"/>
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_woodrunner']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_axe_1_t2"/>
        <equipment slot="Item1" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item2" id="Item.battania_targe_b"/>
        <equipment slot="Cape" id="Item.battania_shoulder_strap"/>
        <equipment slot="Body" id="Item.fur_armor_with_strap"/>
        <equipment slot="Gloves" id="Item.roughtied_leather_bracers"/>
        <equipment slot="Leg" id="Item.rough_tied_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Item1" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item2" id="Item.battania_targe_b"/>
        <equipment slot="Body" id="Item.studded_fur_armor"/>
        <equipment slot="Gloves" id="Item.roughtied_leather_bracers"/>
        <equipment slot="Leg" id="Item.rough_tied_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_axe_1_t2"/>
        <equipment slot="Item1" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item2" id="Item.battania_targe_b"/>
        <equipment slot="Cape" id="Item.battania_shoulder_strap_cloak"/>
        <equipment slot="Body" id="Item.fur_armor_with_strap"/>
        <equipment slot="Gloves" id="Item.roughtied_leather_bracers"/>
        <equipment slot="Leg" id="Item.rough_tied_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_axe_1_t2"/>
        <equipment slot="Item1" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item2" id="Item.battania_targe_b"/>
        <equipment slot="Body" id="Item.studded_fur_armor"/>
        <equipment slot="Gloves" id="Item.roughtied_leather_bracers"/>
        <equipment slot="Leg" id="Item.rough_tied_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Body" id="Item.battania_light_armor_b"/>
        <equipment slot="Gloves" id="Item.armwraps"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Body" id="Item.bandit_gambeson"/>
        <equipment slot="Gloves" id="Item.strapped_leather_bracers"/>
        <equipment slot="Leg" id="Item.turndown_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Head" id="Item.wrapped_headcloth"/>
        <equipment slot="Body" id="Item.bandit_gambeson"/>
        <equipment slot="Gloves" id="Item.guarded_armwraps"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_soldier']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_3_t3"/>
        <equipment slot="Item1" id="Item.heavy_round_shield"/>
        <equipment slot="Item2" id="Item.northern_spear_2_t3"/>
        <equipment slot="Head" id="Item.sturgian_helmet_base"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.leather_and_iron_plate_armor"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_sword_3_t3"/>
        <equipment slot="Item1" id="Item.heavy_round_shield"/>
        <equipment slot="Item2" id="Item.northern_spear_2_t3"/>
        <equipment slot="Head" id="Item.sturgian_helmet_base"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.leather_and_iron_plate_armor"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_3_t3"/>
        <equipment slot="Item1" id="Item.heavy_round_shield"/>
        <equipment slot="Item2" id="Item.northern_spear_2_t3"/>
        <equipment slot="Head" id="Item.sturgian_helmet_base"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.leather_and_iron_plate_armor"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.sturgia_boots_b"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_footman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="5"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="15"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t3" />
        <equipment slot="Item1" id="Item.flat_heater_shield" />
        <equipment slot="Item2" id="Item.vlandia_sword_1_t2" />
        <equipment slot="Head" id="Item.open_mail_coif" />
        <equipment slot="Cape" id="Item.hood" />
        <equipment slot="Body" id="Item.woven_leather_vest" />
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers" />
        <equipment slot="Leg" id="Item.leather_cavalier_boots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t3" />
        <equipment slot="Item1" id="Item.flat_heater_shield" />
        <equipment slot="Item2" id="Item.vlandia_sword_1_t2" />
        <equipment slot="Head" id="Item.open_mail_coif" />
        <equipment slot="Cape" id="Item.scarf" />
        <equipment slot="Body" id="Item.woven_leather_vest" />
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers" />
        <equipment slot="Leg" id="Item.leather_cavalier_boots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t3" />
        <equipment slot="Item1" id="Item.flat_heater_shield" />
        <equipment slot="Item2" id="Item.vlandia_sword_1_t2" />
        <equipment slot="Head" id="Item.open_mail_coif" />
        <equipment slot="Body" id="Item.woven_leather_vest" />
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers" />
        <equipment slot="Leg" id="Item.leather_cavalier_boots" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.padded_cap"/>
        <equipment slot="Body" id="Item.cloth_tunic"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Head" id="Item.open_padded_coif"/>
        <equipment slot="Body" id="Item.fine_town_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_tribesman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item1" id="Item.bound_desert_round_shield"/>
        <equipment slot="Item2" id="Item.aserai_mace_2_t2"/>
        <equipment slot="Head" id="Item.aserai_civil_d_hscarf"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item1" id="Item.bound_desert_round_shield"/>
        <equipment slot="Item2" id="Item.small_bit_axe_t2"/>
        <equipment slot="Head" id="Item.aserai_civil_d_hscarf"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.aserai_civil_c_head"/>
        <equipment slot="Body" id="Item.aserai_civil_a"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Body" id="Item.aserai_civil_c"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.falchion_sword_t2"/>
        <equipment slot="Head" id="Item.tuareg"/>
        <equipment slot="Body" id="Item.aserai_civil_b"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='forest_bandits_chief']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="110"/>
        <skill id="Riding" value="0"/>
        <skill id="OneHanded" value="120"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="150"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <xsl:copy-of select="Equipments"/>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sea_raiders_chief']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="110"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="160"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="80"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="120"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_4_t4"/>
        <equipment slot="Item2" id="Item.northern_round_shield"/>
        <equipment slot="Item3" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.northern_warlord_helmet"/>
        <equipment slot="Cape" id="Item.bearskin"/>
        <equipment slot="Body" id="Item.decorated_nordic_hauberk"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_4_t4"/>
        <equipment slot="Item2" id="Item.northern_round_shield"/>
        <equipment slot="Item3" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.lendman_helmet_over_mail"/>
        <equipment slot="Body" id="Item.nordic_hauberk"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_4_t4"/>
        <equipment slot="Item2" id="Item.northern_round_shield"/>
        <equipment slot="Item3" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.nasalhelm_over_leather"/>
        <equipment slot="Body" id="Item.sturgian_chainmale_shortsleeve"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_4_t4"/>
        <equipment slot="Item2" id="Item.northern_round_shield"/>
        <equipment slot="Item3" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.nasalhelm_over_mail"/>
        <equipment slot="Body" id="Item.nordic_hauberk"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_axe_4_t4"/>
        <equipment slot="Item2" id="Item.northern_round_shield"/>
        <equipment slot="Item3" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Body" id="Item.decorated_nordic_hauberk"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='desert_bandits_chief']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="120"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <xsl:copy-of select="Equipments"/>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_elite_menavliaton']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="130"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_polearm_1_t4"/>
        <equipment slot="Item1" id="Item.empire_sword_4_t4"/>
        <equipment slot="Item2" id="Item.imperial_throwing_spear_1_t4"/>
        <equipment slot="Head" id="Item.heavy_nasalhelm_over_imperial_leather"/>
        <equipment slot="Cape" id="Item.varangian_bra_mail"/>
        <equipment slot="Body" id="Item.imperial_lamellar_over_leather"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_heavy_horse_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="130"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="130"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_steppe_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_4_t4"/>
        <equipment slot="Head" id="Item.plumed_lamellar_helmet"/>
        <equipment slot="Cape" id="Item.lamellar_shoulders"/>
        <equipment slot="Body" id="Item.eastern_plated_leather"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.eastern_cap"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_woodsman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.heavy_nordic_tunic"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.heavy_nordic_tunic"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.heavy_nordic_tunic"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.heavy_nordic_tunic"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.heavy_nordic_tunic"/>
        <equipment slot="Gloves" id="Item.leather_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Body" id="Item.nordic_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='western_mercenary']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Item2" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Head" id="Item.cervelliere_over_padded_cap"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.padded_leather_shirt"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.triangluar_spear_t3"/>
        <equipment slot="Item1" id="Item.old_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.vlandia_axe_1_t3"/>
        <equipment slot="Head" id="Item.spangenhelm_with_leather"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.padded_coat"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.wrapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.worn_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.morningstar_mace_t3"/>
        <equipment slot="Head" id="Item.spangenhelm_with_leather"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_footman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="5"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="25"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.khuzait_mace_1_t2"/>
        <equipment slot="Item1" id="Item.footmans_wicker_shield"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Body" id="Item.belted_leather_cuirass"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.khuzait_mace_1_t2"/>
        <equipment slot="Item1" id="Item.footmans_wicker_shield"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.belted_leather_cuirass"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Item1" id="Item.footmans_wicker_shield"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Body" id="Item.belted_leather_cuirass"/>
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_2_t2"/>
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.steppe_robe"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_hunter']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="70"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.peaked_fur_hood"/>
        <equipment slot="Body" id="Item.khuzait_fortified_armor"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.fur_hood"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.khuzait_fortified_armor"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.khuzait_sword_1_t2"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Body" id="Item.khuzait_fortified_armor"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.eastern_cap"/>
        <equipment slot="Body" id="Item.studded_leather_waistcoat"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_skirmisher']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="70"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_sword_2_t2"/>
        <equipment slot="Item1" id="Item.hunting_bow"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.default_arrows"/>
        <equipment slot="Head" id="Item.tuareg"/>
        <equipment slot="Cape" id="Item.desert_leather_shoulderpad"/>
        <equipment slot="Body" id="Item.studded_leather_coat"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_sword_1_t2"/>
        <equipment slot="Item1" id="Item.hunting_bow"/>
        <equipment slot="Item2" id="Item.default_arrows"/>
        <equipment slot="Item3" id="Item.default_arrows"/>
        <equipment slot="Head" id="Item.tuareg"/>
        <equipment slot="Cape" id="Item.desert_leather_shoulderpad"/>
        <equipment slot="Body" id="Item.studded_leather_coat"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.eastern_silk_clothing"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.tied_head_wrapping"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.eastern_silk_clothing"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.tied_head_wrapping"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='lakepike_tier_3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="55"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="110"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="110"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battle_axe_t4"/>
        <equipment slot="Item1" id="Item.heavy_round_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_3_t4"/>
        <equipment slot="Item3" id="Item.northern_javelin_3_t4"/>
        <equipment slot="Head" id="Item.sturgian_helmet_closed"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_sloven_over_mail"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battle_axe_t4"/>
        <equipment slot="Item1" id="Item.heavy_round_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_3_t4"/>
        <equipment slot="Item3" id="Item.northern_javelin_3_t4"/>
        <equipment slot="Head" id="Item.closed_goggled_helmet"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_sloven_over_mail"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battle_axe_t4"/>
        <equipment slot="Item1" id="Item.heavy_round_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_3_t4"/>
        <equipment slot="Item3" id="Item.northern_javelin_3_t4"/>
        <equipment slot="Head" id="Item.nordic_helmet"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_hauberk"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battle_axe_t4"/>
        <equipment slot="Item1" id="Item.heavy_round_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_3_t4"/>
        <equipment slot="Item3" id="Item.northern_javelin_3_t4"/>
        <equipment slot="Head" id="Item.lendman_helmet_over_full_mail"/>
        <equipment slot="Cape" id="Item.mail_shoulders"/>
        <equipment slot="Body" id="Item.decorated_nordic_hauberk"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='eastern_mercenary']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_sword_3_t3"/>
        <equipment slot="Item1" id="Item.curved_round_shield"/>
        <equipment slot="Item2" id="Item.southern_throwing_axe_1_t4"/>
        <equipment slot="Head" id="Item.trailed_desert_helmet"/>
        <equipment slot="Body" id="Item.khuzait_fortified_armor"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_sword_4_t4"/>
        <equipment slot="Item1" id="Item.curved_round_shield"/>
        <equipment slot="Item2" id="Item.southern_throwing_axe_1_t4"/>
        <equipment slot="Head" id="Item.trailed_desert_helmet"/>
        <equipment slot="Body" id="Item.khuzait_fortified_armor"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.eastern_cap"/>
        <equipment slot="Body" id="Item.studded_leather_waistcoat"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.simple_sabre_sword_t2"/>
        <equipment slot="Head" id="Item.nomad_padded_hood"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.steppe_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_2_t3"/>
        <equipment slot="Body" id="Item.bandit_envelope_dress_v1"/>
        <equipment slot="Gloves" id="Item.eastern_wrapped_armguards"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_mameluke_soldier']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="50"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item1" id="Item.oval_shield"/>
        <equipment slot="Item2" id="Item.aserai_sword_1_t2"/>
        <equipment slot="Head" id="Item.open_desert_helmet"/>
        <equipment slot="Body" id="Item.studded_leather_coat"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item1" id="Item.oval_shield"/>
        <equipment slot="Item2" id="Item.aserai_sword_2_t2"/>
        <equipment slot="Head" id="Item.open_desert_helmet"/>
        <equipment slot="Body" id="Item.studded_leather_coat"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.southern_spear_4_t3"/>
        <equipment slot="Item1" id="Item.oval_shield"/>
        <equipment slot="Item2" id="Item.aserai_mace_1_t2"/>
        <equipment slot="Head" id="Item.open_desert_helmet"/>
        <equipment slot="Body" id="Item.studded_leather_coat"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.aserai_civil_c_head"/>
        <equipment slot="Body" id="Item.aserai_civil_a"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Body" id="Item.aserai_civil_c"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.falchion_sword_t2"/>
        <equipment slot="Head" id="Item.tuareg"/>
        <equipment slot="Body" id="Item.aserai_civil_b"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_sergeant']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="130"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="60"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_mace_2_t4"/>
        <equipment slot="Item1" id="Item.heavy_heater_shield"/>
        <equipment slot="Item2" id="Item.western_spear_4_t4"/>
        <equipment slot="Head" id="Item.visored_helmet_over_laced_coif"/>
        <equipment slot="Cape" id="Item.scale_shoulder_armor"/>
        <equipment slot="Body" id="Item.white_coat_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_sword_4_t4"/>
        <equipment slot="Item1" id="Item.heavy_heater_shield"/>
        <equipment slot="Item2" id="Item.western_spear_4_t4"/>
        <equipment slot="Head" id="Item.visored_helmet_over_laced_coif"/>
        <equipment slot="Cape" id="Item.scale_shoulder_armor"/>
        <equipment slot="Body" id="Item.white_coat_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_axe_2_t4"/>
        <equipment slot="Item1" id="Item.heavy_heater_shield"/>
        <equipment slot="Item2" id="Item.western_spear_4_t4"/>
        <equipment slot="Head" id="Item.visored_helmet_over_laced_coif"/>
        <equipment slot="Cape" id="Item.scale_shoulder_armor"/>
        <equipment slot="Body" id="Item.white_coat_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="15"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="15"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow" />
        <equipment slot="Item1" id="Item.range_arrows" />
        <equipment slot="Item2" id="Item.iron_spatha_sword_t2" />
        <equipment slot="Head" id="Item.arming_coif" />
        <equipment slot="Body" id="Item.leather_tunic" />
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers" />
        <equipment slot="Leg" id="Item.leather_cavalier_boots" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.iron_spatha_sword_t2"/>
        <equipment slot="Body" id="Item.tied_cloth_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.bandit_leather_water_flask"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='khuzait_raider']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="70"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="70"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Body" id="Item.khuzait_sturdy_armor"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.plumed_fur_lined_helmet"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.khuzait_sturdy_armor"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.peaked_fur_hood"/>
        <equipment slot="Body" id="Item.khuzait_sturdy_armor"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='lakepike_tier_2']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_3_t3"/>
        <equipment slot="Item1" id="Item.viking_round_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_2_t3"/>
        <equipment slot="Item3" id="Item.northern_javelin_2_t3"/>
        <equipment slot="Head" id="Item.nasal_helmet_with_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.leather_and_iron_plate_armor"/>
        <equipment slot="Gloves" id="Item.nord_casual_bracers"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_3_t3"/>
        <equipment slot="Item1" id="Item.viking_round_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_2_t3"/>
        <equipment slot="Item3" id="Item.northern_javelin_2_t3"/>
        <equipment slot="Head" id="Item.nasal_helmet_with_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.leather_and_iron_plate_armor"/>
        <equipment slot="Gloves" id="Item.studded_arm_guards"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_3_t3"/>
        <equipment slot="Item1" id="Item.viking_round_shield"/>
        <equipment slot="Item2" id="Item.northern_javelin_2_t3"/>
        <equipment slot="Item3" id="Item.northern_javelin_2_t3"/>
        <equipment slot="Head" id="Item.nasal_helmet_with_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.leather_and_iron_plate_armor"/>
        <equipment slot="Gloves" id="Item.splinted_bracers"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_skirmisher']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="50"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="50"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_axe_1_t2"/>
        <equipment slot="Item1" id="Item.battania_targe_b"/>
        <equipment slot="Item2" id="Item.western_javelin_1_t2"/>
        <equipment slot="Item3" id="Item.western_javelin_1_t2"/>
        <equipment slot="Head" id="Item.leather_studdedhelm_over_roughscale"/>
        <equipment slot="Cape" id="Item.bearskin"/>
        <equipment slot="Body" id="Item.rough_fur_armor"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_woodland_boots"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgian_warrior']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Head" id="Item.spangenhelm_with_padded_cloth"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Head" id="Item.spangenhelm_with_padded_cloth"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item1" id="Item.leather_bound_kite_shield"/>
        <equipment slot="Head" id="Item.spangenhelm_with_padded_cloth"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Body" id="Item.nordic_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='mountain_bandits_chief']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="120"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="100"/>
        <skill id="Polearm" value="110"/>
        <skill id="Bow" value="80"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="120"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <xsl:copy-of select="Equipments"/>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='steppe_bandits_chief']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="100"/>
        <skill id="OneHanded" value="110"/>
        <skill id="TwoHanded" value="50"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <xsl:copy-of select="Equipments"/>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_mameluke_axeman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_2haxe_1_t3" />
        <equipment slot="Item1" id="Item.desert_throwing_knife" />
        <equipment slot="Head" id="Item.trailed_desert_helmet" />
        <equipment slot="Cape" id="Item.desert_leather_shoulderpad" />
        <equipment slot="Body" id="Item.ringed_desert_armor" />
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers" />
        <equipment slot="Leg" id="Item.steppe_leather_boots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_2haxe_1_t3" />
        <equipment slot="Item1" id="Item.desert_throwing_knife" />
        <equipment slot="Head" id="Item.trailed_desert_helmet" />
        <equipment slot="Cape" id="Item.wrapped_scarf" />
        <equipment slot="Body" id="Item.ringed_desert_armor" />
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers" />
        <equipment slot="Leg" id="Item.steppe_leather_boots" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3" />
        <equipment slot="Head" id="Item.open_head_scarf" />
        <equipment slot="Body" id="Item.eastern_silk_clothing" />
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace" />
        <equipment slot="Leg" id="Item.wrapped_shoes" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3" />
        <equipment slot="Cape" id="Item.wrapped_scarf" />
        <equipment slot="Body" id="Item.short_padded_robe" />
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace" />
        <equipment slot="Leg" id="Item.wrapped_shoes" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3" />
        <equipment slot="Head" id="Item.tied_head_wrapping" />
        <equipment slot="Cape" id="Item.southern_shawl" />
        <equipment slot="Body" id="Item.desert_padded_cloth" />
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace" />
        <equipment slot="Leg" id="Item.wrapped_shoes" />
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_marine_t4']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="100"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.piercing_arrows"/>
        <equipment slot="Item2" id="Item.aserai_sword_3_t3"/>
        <equipment slot="Item3" id="Item.studded_round_shield"/>
        <equipment slot="Head" id="Item.brass_aserai_helmet_leather"/>
        <equipment slot="Body" id="Item.aserai_chain_plate_armor_c"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.piercing_arrows"/>
        <equipment slot="Item2" id="Item.aserai_mace_3_t3"/>
        <equipment slot="Item3" id="Item.studded_round_shield"/>
        <equipment slot="Head" id="Item.brass_aserai_helmet_leather"/>
        <equipment slot="Body" id="Item.aserai_chain_plate_armor_c"/>
        <equipment slot="Gloves" id="Item.studded_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.eastern_silk_clothing"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.tied_head_wrapping"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='aserai_marine_t5']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="50"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="140"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_war_bow"/>
        <equipment slot="Item1" id="Item.yddcjj"/>
        <equipment slot="Item2" id="Item.desert_round_shield"/>
        <equipment slot="Item3" id="Item.aserai_sword_6_t4"/>
        <equipment slot="Head" id="Item.brass_aserai_helmet_open"/>
        <equipment slot="Body" id="Item.aserai_chain_plate_armor_b"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_war_bow"/>
        <equipment slot="Item1" id="Item.yddcjj"/>
        <equipment slot="Item2" id="Item.desert_round_shield"/>
        <equipment slot="Item3" id="Item.bamboo_axe_t4"/>
        <equipment slot="Head" id="Item.brass_aserai_helmet_open"/>
        <equipment slot="Body" id="Item.aserai_chain_plate_armor_b"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.desert_cap"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_marine_t4']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="25"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="25"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Item1" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Item2" id="Item.woodland_axe_t3"/>
        <equipment slot="Item3" id="Item.battania_shield_targe_a"/>
        <equipment slot="Head" id="Item.helmet_with_faceguard"/>
        <equipment slot="Cape" id="Item.battania_shoulder_strap_cloak"/>
        <equipment slot="Body" id="Item.battanian_chainmail_armor_b"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Item1" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Item2" id="Item.battania_sword_3_t3"/>
        <equipment slot="Item3" id="Item.battania_shield_targe_a"/>
        <equipment slot="Head" id="Item.helmet_with_faceguard"/>
        <equipment slot="Cape" id="Item.battania_shoulder_strap"/>
        <equipment slot="Body" id="Item.battanian_chainmail_armor_b"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Cape" id="Item.battania_cloak"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.battania_woodland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_3_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.ragged_armwraps"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_marine_t5']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="50"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="140"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_javelin_3_t4"/>
        <equipment slot="Item1" id="Item.western_javelin_3_t4"/>
        <equipment slot="Item2" id="Item.battania_axe_2_t4"/>
        <equipment slot="Item3" id="Item.battania_large_shield_b"/>
        <equipment slot="Head" id="Item.celtic_helmet"/>
        <equipment slot="Cape" id="Item.battania_shoulder_furr"/>
        <equipment slot="Body" id="Item.battanian_chainmail_armor_c"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.battania_warlord_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_javelin_3_t4"/>
        <equipment slot="Item1" id="Item.western_javelin_3_t4"/>
        <equipment slot="Item2" id="Item.battania_sword_5_t5"/>
        <equipment slot="Item3" id="Item.battania_large_shield_b"/>
        <equipment slot="Head" id="Item.celtic_helmet"/>
        <equipment slot="Cape" id="Item.battania_shoulder_furr"/>
        <equipment slot="Body" id="Item.battanian_chainmail_armor_c"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='empire_marine_t3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.small_spurred_axe_t2"/>
        <equipment slot="Item1" id="Item.light_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.western_javelin_1_t2"/>
        <equipment slot="Item3" id="Item.western_javelin_1_t2"/>
        <equipment slot="Head" id="Item.arming_coif"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.small_spurred_axe_t2"/>
        <equipment slot="Item1" id="Item.light_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.western_javelin_1_t2"/>
        <equipment slot="Item3" id="Item.western_javelin_1_t2"/>
        <equipment slot="Head" id="Item.arming_coif"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.small_spurred_axe_t2"/>
        <equipment slot="Item1" id="Item.light_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.western_javelin_1_t2"/>
        <equipment slot="Item3" id="Item.western_javelin_1_t2"/>
        <equipment slot="Head" id="Item.arming_coif"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.studded_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='empire_marine_t4']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="15"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="45"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.tzkurion_axe_t3"/>
        <equipment slot="Item1" id="Item.studded_bound_kite_shield"/>
        <equipment slot="Item2" id="Item.DGQXBQ"/>
        <equipment slot="Item3" id="Item.DGQXBQ"/>
        <equipment slot="Head" id="Item.leatherlame_roundkettle_over_imperial_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.eastern_studded_leather"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.tzkurion_axe_t3"/>
        <equipment slot="Item1" id="Item.studded_bound_kite_shield"/>
        <equipment slot="Item2" id="Item.DGQXBQ"/>
        <equipment slot="Item3" id="Item.DGQXBQ"/>
        <equipment slot="Head" id="Item.leatherlame_roundkettle_over_imperial_leather"/>
        <equipment slot="Body" id="Item.eastern_studded_leather"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.tzkurion_axe_t3"/>
        <equipment slot="Item1" id="Item.studded_bound_kite_shield"/>
        <equipment slot="Item2" id="Item.DGQXBQ"/>
        <equipment slot="Item3" id="Item.DGQXBQ"/>
        <equipment slot="Head" id="Item.leatherlame_roundkettle_over_imperial_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.basic_imperial_leather_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.studded_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='empire_marine_t5']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="80"/>
        <skill id="Crossbow" value="60"/>
        <skill id="Throwing" value="130"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.imperial_axe_t3"/>
        <equipment slot="Item1" id="Item.fortified_kite_shield"/>
        <equipment slot="Item2" id="Item.DGBQ"/>
        <equipment slot="Item3" id="Item.DGBQ"/>
        <equipment slot="Head" id="Item.ironlame_feathered_spangenhelm_over_leather"/>
        <equipment slot="Cape" id="Item.imperial_studded_strip_shoulders"/>
        <equipment slot="Body" id="Item.empire_horseman_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.imperial_axe_t3"/>
        <equipment slot="Item1" id="Item.fortified_kite_shield"/>
        <equipment slot="Item2" id="Item.DGBQ"/>
        <equipment slot="Item3" id="Item.DGBQ"/>
        <equipment slot="Head" id="Item.ironlame_feathered_spangenhelm_over_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.empire_horseman_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.imperial_axe_t3"/>
        <equipment slot="Item1" id="Item.fortified_kite_shield"/>
        <equipment slot="Item2" id="Item.DGBQ"/>
        <equipment slot="Item3" id="Item.DGBQ"/>
        <equipment slot="Head" id="Item.ironlame_feathered_spangenhelm_over_leather"/>
        <equipment slot="Body" id="Item.empire_horseman_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.studded_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgia_marine_t3']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="30"/>
        <skill id="TwoHanded" value="70"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_mace_1_t3"/>
        <equipment slot="Item1" id="Item.lowland_throwing_knife"/>
        <equipment slot="Item2" id="Item.lowland_throwing_knife"/>
        <equipment slot="Head" id="Item.nasalhelm_over_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Gloves" id="Item.nord_casual_bracers"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_mace_1_t3"/>
        <equipment slot="Item1" id="Item.lowland_throwing_knife"/>
        <equipment slot="Item2" id="Item.lowland_throwing_knife"/>
        <equipment slot="Head" id="Item.nasalhelm_over_leather"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Gloves" id="Item.nord_casual_bracers"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgia_marine_t4']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="50"/>
        <skill id="OneHanded" value="60"/>
        <skill id="TwoHanded" value="100"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="25"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_mace_1_t3"/>
        <equipment slot="Item1" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Item2" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.nasalhelm_over_mail"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_lamellar_vest"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.northern_plated_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_mace_1_t3"/>
        <equipment slot="Item1" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Item2" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.nasalhelm_over_mail"/>
        <equipment slot="Body" id="Item.nordic_lamellar_vest"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.northern_plated_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='sturgia_marine_t5']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="60"/>
        <skill id="TwoHanded" value="130"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="130"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_mace_2_t4"/>
        <equipment slot="Item1" id="Item.nord_throwing_axe_1_t3"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t3"/>
        <equipment slot="Head" id="Item.sturgian_helmet_closed"/>
        <equipment slot="Cape" id="Item.bandit_hybrid_armor_shoulder_a"/>
        <equipment slot="Body" id="Item.sturgian_lamellar_gambeson_heavy"/>
        <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_marine_t4']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="45"/>
        <skill id="Polearm" value="45"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="100"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_b"/>
        <equipment slot="Item1" id="Item.bolt_b"/>
        <equipment slot="Item2" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Item3" id="Item.wide_heater_shield"/>
        <equipment slot="Head" id="Item.kettle_helmet_over_laced_coif"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_b"/>
        <equipment slot="Item1" id="Item.bolt_b"/>
        <equipment slot="Item2" id="Item.vlandia_axe_1_t3"/>
        <equipment slot="Item3" id="Item.wide_heater_shield"/>
        <equipment slot="Head" id="Item.kettle_helmet_over_laced_coif"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_b"/>
        <equipment slot="Item1" id="Item.bolt_b"/>
        <equipment slot="Item2" id="Item.vlandia_axe_1_t3"/>
        <equipment slot="Item3" id="Item.wide_heater_shield"/>
        <equipment slot="Head" id="Item.kettle_helmet_over_laced_coif"/>
        <equipment slot="Cape" id="Item.padded_leather_shoulders"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='vlandian_marine_t5']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="130"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_f"/>
        <equipment slot="Item1" id="Item.bolt_c"/>
        <equipment slot="Item2" id="Item.wide_heater_shield"/>
        <equipment slot="Item3" id="Item.large_franziskaa_axe_t3"/>
        <equipment slot="Head" id="Item.peaked_helmet_over_mail"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.mail_shirt"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_f"/>
        <equipment slot="Item1" id="Item.bolt_c"/>
        <equipment slot="Item2" id="Item.wide_heater_shield"/>
        <equipment slot="Item3" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.peaked_helmet_over_mail"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.mail_shirt"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_f"/>
        <equipment slot="Item1" id="Item.bolt_c"/>
        <equipment slot="Item2" id="Item.wide_heater_shield"/>
        <equipment slot="Item3" id="Item.large_franziskaa_axe_t3"/>
        <equipment slot="Head" id="Item.peaked_helmet_over_mail"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.mail_shirt"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='southern_pirates_bandit']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="10"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item1" id="Item.pirate_sword_1"/>
        <equipment slot="Item2" id="Item.studded_adarga"/>
        <equipment slot="Head" id="Item.pirate_a_head"/>
        <equipment slot="Body" id="Item.pirate_a"/>
        <equipment slot="Leg" id="Item.assassin_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.pirate_sword_3"/>
        <equipment slot="Item1" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item2" id="Item.studded_adarga"/>
        <equipment slot="Head" id="Item.pirate_tier_2_head"/>
        <equipment slot="Body" id="Item.southern_pirate_armor"/>
        <equipment slot="Leg" id="Item.assassin_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.pirate_sword_1"/>
        <equipment slot="Item1" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item2" id="Item.studded_adarga"/>
        <equipment slot="Head" id="Item.southern_pirate_head"/>
        <equipment slot="Body" id="Item.bandit_hybrid_armor_c"/>
        <equipment slot="Leg" id="Item.assassin_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.pirate_sword_3"/>
        <equipment slot="Item1" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item2" id="Item.studded_adarga"/>
        <equipment slot="Head" id="Item.southern_pirate_head"/>
        <equipment slot="Body" id="Item.southern_pirate_armor"/>
        <equipment slot="Leg" id="Item.assassin_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.pirate_sword_3"/>
        <equipment slot="Item1" id="Item.northern_javelin_1_t2"/>
        <equipment slot="Item3" id="Item.studded_adarga"/>
        <equipment slot="Head" id="Item.pirate_a_head"/>
        <equipment slot="Body" id="Item.southern_pirate_armor"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pirate_sword_2"/>
        <equipment slot="Item1" id="Item.western_javelin_1_t2"/>
        <equipment slot="Item3" id="Item.studded_adarga"/>
        <equipment slot="Head" id="Item.southern_pirate_head"/>
        <equipment slot="Body" id="Item.southern_pirate_armor"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='southern_pirates_raider']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="80"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Item1" id="Item.pirate_sword_4"/>
        <equipment slot="Item2" id="Item.large_adarga"/>
        <equipment slot="Head" id="Item.southern_pirate_turban"/>
        <equipment slot="Body" id="Item.pirate_tier_2_body"/>
        <equipment slot="Gloves" id="Item.nord_casual_bracers"/>
        <equipment slot="Leg" id="Item.strapped_jackboots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Item1" id="Item.pirate_axe"/>
        <equipment slot="Item2" id="Item.large_adarga"/>
        <equipment slot="Head" id="Item.tacky_bandit_helmet_c"/>
        <equipment slot="Body" id="Item.bandit_hybrid_armor_b"/>
        <equipment slot="Gloves" id="Item.nord_casual_bracers"/>
        <equipment slot="Leg" id="Item.strapped_jackboots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Item1" id="Item.pirate_axe_2"/>
        <equipment slot="Item2" id="Item.large_adarga"/>
        <equipment slot="Head" id="Item.tacky_bandit_helmet_c"/>
        <equipment slot="Body" id="Item.pirate_tier_2_body"/>
        <equipment slot="Gloves" id="Item.splinted_bracers"/>
        <equipment slot="Leg" id="Item.assassin_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Item1" id="Item.pirate_sword_4"/>
        <equipment slot="Item2" id="Item.large_adarga"/>
        <equipment slot="Head" id="Item.tacky_bandit_helmet"/>
        <equipment slot="Body" id="Item.bandit_hybrid_armor_a"/>
        <equipment slot="Gloves" id="Item.studded_arm_guards"/>
        <equipment slot="Leg" id="Item.strapped_jackboots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Item1" id="Item.pirate_sword_3"/>
        <equipment slot="Item2" id="Item.large_adarga"/>
        <equipment slot="Head" id="Item.southern_pirate_turban"/>
        <equipment slot="Body" id="Item.bandit_hybrid_armor_c"/>
        <equipment slot="Gloves" id="Item.nord_casual_bracers"/>
        <equipment slot="Leg" id="Item.nord_casual_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.western_javelin_2_t3"/>
        <equipment slot="Item1" id="Item.pirate_axe"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.pirate_tier_2_body"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='southern_pirates_chief']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="120"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="120"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_sword_5_t4" />
        <equipment slot="Item1" id="Item.generic_javelin_1_t3" />
        <equipment slot="Item2" id="Item.curved_round_shield" />
        <equipment slot="Head" id="Item.pirate_tier_3_head" />
        <equipment slot="Body" id="Item.pirate_tier_3_armor" />
        <equipment slot="Gloves" id="Item.studded_arm_guards" />
        <equipment slot="Leg" id="Item.mail_chausses" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.ridged_sabre_sword_t4" />
        <equipment slot="Item1" id="Item.generic_javelin_1_t3" />
        <equipment slot="Item2" id="Item.curved_round_shield" />
        <equipment slot="Head" id="Item.tacky_bandit_helmet_b" />
        <equipment slot="Body" id="Item.bandit_hybrid_armor_b" />
        <equipment slot="Gloves" id="Item.studded_arm_guards" />
        <equipment slot="Leg" id="Item.mail_chausses" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.pirate_sword_4" />
        <equipment slot="Item1" id="Item.generic_javelin_1_t3" />
        <equipment slot="Item2" id="Item.curved_round_shield" />
        <equipment slot="Head" id="Item.tacky_bandit_helmet" />
        <equipment slot="Cape" id="Item.leopard_pelt" />
        <equipment slot="Body" id="Item.bandit_hybrid_armor_b" />
        <equipment slot="Gloves" id="Item.khuzait_heavy_armor_bracer" />
        <equipment slot="Leg" id="Item.mail_chausses" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_sword_5_t4" />
        <equipment slot="Item1" id="Item.generic_javelin_1_t3" />
        <equipment slot="Item2" id="Item.curved_round_shield" />
        <equipment slot="Head" id="Item.tacky_bandit_helmet" />
        <equipment slot="Body" id="Item.pirate_tier_3_armor" />
        <equipment slot="Gloves" id="Item.studded_arm_guards" />
        <equipment slot="Leg" id="Item.northman_raider_boot" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.pirate_sword_4" />
        <equipment slot="Item1" id="Item.generic_javelin_1_t3" />
        <equipment slot="Item2" id="Item.curved_round_shield" />
        <equipment slot="Head" id="Item.pirate_tier_3_head" />
        <equipment slot="Body" id="Item.bandit_hybrid_armor_b" />
        <equipment slot="Gloves" id="Item.khuzait_heavy_armor_bracer" />
        <equipment slot="Leg" id="Item.plated_strip_boots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.ridged_sabre_sword_t4" />
        <equipment slot="Item1" id="Item.generic_javelin_1_t3" />
        <equipment slot="Item2" id="Item.curved_round_shield" />
        <equipment slot="Head" id="Item.tacky_bandit_helmet_b" />
        <equipment slot="Body" id="Item.bandit_hybrid_armor_a" />
        <equipment slot="Gloves" id="Item.studded_leather_vambraces" />
        <equipment slot="Leg" id="Item.plated_strip_boots" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item1" id="Item.pirate_sword_4"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.bandit_hybrid_armor_a"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_youngling']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="5"/>
        <skill id="OneHanded" value="20"/>
        <skill id="TwoHanded" value="10"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="5"/>
        <skill id="Crossbow" value="0"/>
        <skill id="Throwing" value="10"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_hatchett_3_t1"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_hatchett_3_t1"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Body" id="Item.heavy_nordic_tunic"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.naval_one_handed_axe_t1"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.nord_casual_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.naval_one_handed_axe_t1"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.heavy_nordic_tunic"/>
        <equipment slot="Leg" id="Item.nord_casual_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.nord_sword_1_t2"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.nord_sword_1_t2"/>
        <equipment slot="Body" id="Item.nord_casual_tunic"/>
        <equipment slot="Leg" id="Item.nord_casual_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.nord_sword_1_t2"/>
        <equipment slot="Body" id="Item.heavy_gambeson_armor"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_drengr']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="15"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_battle_axe_6_t2"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Item2" id="Item.nord_spear_1_t2"/>
        <equipment slot="Head" id="Item.bandit_hybrid_armor_helmet_a" />
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.heavy_gambeson_armor_plain"/>
        <equipment slot="Gloves" id="Item.splinted_bracers"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_battle_axe_6_t2"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Item2" id="Item.nord_spear_1_t2"/>
        <equipment slot="Head" id="Item.bandit_hybrid_armor_helmet_a" />
        <equipment slot="Body" id="Item.heavy_gambeson_armor_plain"/>
        <equipment slot="Leg" id="Item.improved_assassin_boot_q5"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_battle_axe_7_t2"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Item2" id="Item.nord_spear_2_t2"/>
        <equipment slot="Head" id="Item.bandit_hybrid_armor_helmet_a" />
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.heavy_gambeson_armor_plain"/>
        <equipment slot="Leg" id="Item.strapped_jackboots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.nord_sword_1_t2"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.nord_sword_1_t2"/>
        <equipment slot="Body" id="Item.nord_casual_tunic"/>
        <equipment slot="Leg" id="Item.nord_casual_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.nord_sword_1_t2"/>
        <equipment slot="Body" id="Item.heavy_gambeson_armor"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_axe_warrior']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="80"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="50"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_battle_axe_5_t3"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_3_a"/>
        <equipment slot="Item2" id="Item.nord_sword_1_t3"/>
        <equipment slot="Head" id="Item.nord_helmet_f"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.heavy_gambeson_armor"/>
        <equipment slot="Gloves" id="Item.splinted_bracers"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_battle_axe_4_t3"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_3_b"/>
        <equipment slot="Item2" id="Item.nord_sword_1_t3"/>
        <equipment slot="Head" id="Item.nord_helmet_f"/>
        <equipment slot="Body" id="Item.heavy_gambeson_armor"/>
        <equipment slot="Gloves" id="Item.studded_arm_guards"/>
        <equipment slot="Leg" id="Item.assassin_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_battle_axe_3_t4"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_3_a"/>
        <equipment slot="Item2" id="Item.nord_sword_1_t3"/>
        <equipment slot="Head" id="Item.nord_helmet_f"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.heavy_gambeson_armor"/>
        <equipment slot="Gloves" id="Item.nord_casual_bracers"/>
        <equipment slot="Leg" id="Item.strapped_jackboots"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_boandi']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="110"/>
        <skill id="TwoHanded" value="50"/>
        <skill id="Polearm" value="75"/>
        <skill id="Bow" value="35"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_battle_axe_3_t4"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_4_a"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t4"/>
        <equipment slot="Head" id="Item.nord_helmet_b"/>
        <equipment slot="Cape" id="Item.nord_fur_shoulder"/>
        <equipment slot="Body" id="Item.nordic_chainmail_c"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_battle_axe_2_t5"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_4_a"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_2_t4"/>
        <equipment slot="Head" id="Item.nord_helmet_b"/>
        <equipment slot="Cape" id="Item.nord_fur_shoulder"/>
        <equipment slot="Body" id="Item.nordic_chainmail_c"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_battle_axe_1_t5"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_4_b"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t4"/>
        <equipment slot="Head" id="Item.nord_helmet_b"/>
        <equipment slot="Cape" id="Item.fur_cape_b"/>
        <equipment slot="Body" id="Item.nordic_chainmail_c"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_berserkr']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="70"/>
        <skill id="OneHanded" value="140"/>
        <skill id="TwoHanded" value="100"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="130"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.berserkr_axe"/>
        <equipment slot="Item1" id="Item.nord_sword_2_t3"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_2_t4"/>
        <equipment slot="Item3" id="Item.nord_shield_tier_5_a"/>
        <equipment slot="Head" id="Item.berserker_helmet_reinforced"/>
        <equipment slot="Cape" id="Item.berserker_cloak"/>
        <equipment slot="Body" id="Item.northman_raider_armor"/>
        <equipment slot="Gloves" id="Item.bandit_hybrid_armor_gloves_a"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.berserkr_axe"/>
        <equipment slot="Item1" id="Item.nord_sword_4_t4"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_2_t4"/>
        <equipment slot="Item3" id="Item.nord_shield_tier_5_a"/>
        <equipment slot="Head" id="Item.berserker_helmet_reinforced"/>
        <equipment slot="Cape" id="Item.bearskin"/>
        <equipment slot="Body" id="Item.northman_raider_armor"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.berserkr_axe"/>
        <equipment slot="Item1" id="Item.nord_sword_4_t4"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_2_t4"/>
        <equipment slot="Item3" id="Item.nord_shield_tier_5_b"/>
        <equipment slot="Head" id="Item.berserker_helmet_reinforced"/>
        <equipment slot="Cape" id="Item.bearskin"/>
        <equipment slot="Body" id="Item.northman_raider_armor"/>
        <equipment slot="Gloves" id="Item.bandit_hybrid_armor_gloves_a"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_spear_warrior']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="50"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_1_t3"/>
        <equipment slot="Item1" id="Item.nord_sword_1_t2"/>
        <equipment slot="Item2" id="Item.nord_shield_tier_3_b"/>
        <equipment slot="Item3" id="Item.nord_spear_javelin_1_t3"/>
        <equipment slot="Head" id="nord_helmet_fa"/>
        <equipment slot="Cape" id="Item.nord_fur_shoulder"/>
        <equipment slot="Body" id="Item.double_belted_leather_armor"/>
        <equipment slot="Gloves" id="Item.studded_arm_guards"/>
        <equipment slot="Leg" id="Item.improved_assassin_boot_q5"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_1_t3"/>
        <equipment slot="Item1" id="Item.nord_sword_1_t2"/>
        <equipment slot="Item2" id="Item.nord_shield_tier_3_b"/>
        <equipment slot="Item3" id="Item.nord_spear_javelin_1_t3"/>
        <equipment slot="Head" id="Item.nord_helmet_fa"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.double_belted_leather_armor"/>
        <equipment slot="Gloves" id="Item.studded_arm_guards"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_2_t3"/>
        <equipment slot="Item1" id="Item.nord_sword_1_t2"/>
        <equipment slot="Item2" id="Item.nord_shield_tier_3_a"/>
        <equipment slot="Item3" id="Item.nord_spear_javelin_1_t3"/>
        <equipment slot="Head" id="Item.nord_helmet_fa"/>
        <equipment slot="Cape" id="Item.bandit_hybrid_armor_shoulder_a"/>
        <equipment slot="Body" id="Item.double_belted_leather_armor"/>
        <equipment slot="Gloves" id="Item.studded_arm_guards"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_ulfhednar']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="90"/>
        <skill id="Polearm" value="140"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="90"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_atgeir_1_t5"/>
        <equipment slot="Item1" id="Item.nord_sword_3_t4"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t2"/>
        <equipment slot="Head" id="Item.wolfhead_ulfhedinn"/>
        <equipment slot="Cape" id="Item.wolf_shoulder_ulfhedinn"/>
        <equipment slot="Body" id="Item.norse_chainmail_pleatedtrousers"/>
        <equipment slot="Gloves" id="Item.mail_mitten_g"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_atgeir_1_t5"/>
        <equipment slot="Item1" id="Item.nord_sword_3_t4"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t3"/>
        <equipment slot="Head" id="Item.wolfhead_ulfhedinn"/>
        <equipment slot="Cape" id="Item.wolf_shoulder_ulfhedinn"/>
        <equipment slot="Body" id="Item.norse_chainmail_pleatedtrousers"/>
        <equipment slot="Gloves" id="Item.mail_mitten_g"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_atgeir_1_t5"/>
        <equipment slot="Item1" id="Item.nord_sword_3_t4"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t4"/>
        <equipment slot="Head" id="Item.wolfhead_ulfhedinn"/>
        <equipment slot="Cape" id="Item.wolf_shoulder_ulfhedinn"/>
        <equipment slot="Body" id="Item.norse_chainmail_pleatedtrousers"/>
        <equipment slot="Gloves" id="Item.mail_mitten_g"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_vargr']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="50"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="70"/>
        <skill id="Polearm" value="110"/>
        <skill id="Bow" value="35"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_atgeir_1_t4" />
        <equipment slot="Item1" id="Item.nord_sword_1_t4" />
        <equipment slot="Item2" id="Item.lowland_throwing_knife" />
        <equipment slot="Head" id="Item.nord_helmet_e" />
        <equipment slot="Cape" id="Item.nord_fur_shoulder" />
        <equipment slot="Body" id="Item.nordic_hauberk" />
        <equipment slot="Gloves" id="Item.northman_wrist_armor" />
        <equipment slot="Leg" id="Item.mail_chausses" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_atgeir_1_t4" />
        <equipment slot="Item1" id="Item.nord_sword_1_t4" />
        <equipment slot="Item2" id="Item.leafblade_throwing_knife" />
        <equipment slot="Head" id="Item.nord_helmet_e" />
        <equipment slot="Cape" id="Item.nord_fur_shoulder" />
        <equipment slot="Body" id="Item.nordic_hauberk" />
        <equipment slot="Gloves" id="Item.northman_wrist_armor" />
        <equipment slot="Leg" id="Item.mail_chausses" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_atgeir_1_t5" />
        <equipment slot="Item1" id="Item.nord_sword_1_t4" />
        <equipment slot="Item2" id="Item.lowland_throwing_knife" />
        <equipment slot="Head" id="Item.nord_helmet_e" />
        <equipment slot="Cape" id="Item.nord_fur_shoulder" />
        <equipment slot="Body" id="Item.nordic_hauberk" />
        <equipment slot="Gloves" id="Item.northman_wrist_armor" />
        <equipment slot="Leg" id="Item.mail_chausses" />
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_skjaldbrestir']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="90"/>
        <skill id="TwoHanded" value="140"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="130"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_twohanded_axe_4_t5"/>
        <equipment slot="Item1" id="Item.nord_battle_axe_1_t5"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t4"/>
        <equipment slot="Head" id="Item.sturgian_lord_helmet_b"/>
        <equipment slot="Cape" id="Item.fur_cape_a"/>
        <equipment slot="Body" id="Item.nord_chainmail_armor"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.hybrid_armor_boots_b"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_twohanded_axe_4_t5"/>
        <equipment slot="Item1" id="Item.nord_battle_axe_1_t5"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t4"/>
        <equipment slot="Head" id="Item.northern_goggled_helmet"/>
        <equipment slot="Cape" id="Item.fur_cape_a"/>
        <equipment slot="Body" id="Item.nord_chainmail_armor"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.hybrid_armor_boots_b"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_twohanded_axe_4_t5"/>
        <equipment slot="Item1" id="Item.nord_battle_axe_1_t5"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t4"/>
        <equipment slot="Head" id="Item.goggled_helmet_over_mail"/>
        <equipment slot="Cape" id="Item.fur_cape_a"/>
        <equipment slot="Body" id="Item.nord_chainmail_armor"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.hybrid_armor_boots_b"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_hew-bearer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="50"/>
        <skill id="OneHanded" value="70"/>
        <skill id="TwoHanded" value="100"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="35"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="100"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_twohanded_axe_2_t4"/>
        <equipment slot="Item1" id="Item.nord_throwing_axe_1_t4"/>
        <equipment slot="Head" id="Item.nord_helmet_b"/>
        <equipment slot="Cape" id="Item.fur_cape_b"/>
        <equipment slot="Body" id="Item.nordic_hauberk"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.bandit_hybrid_armor_boots_a"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_twohanded_axe_2_t4"/>
        <equipment slot="Item1" id="Item.nord_throwing_axe_1_t2"/>
        <equipment slot="Head" id="Item.nord_helmet_b"/>
        <equipment slot="Cape" id="Item.fur_cape_b"/>
        <equipment slot="Body" id="Item.nordic_hauberk"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.bandit_hybrid_armor_boots_a"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_twohanded_axe_2_t4"/>
        <equipment slot="Item1" id="Item.nord_throwing_axe_2_t4"/>
        <equipment slot="Head" id="Item.nord_helmet_b"/>
        <equipment slot="Cape" id="Item.fur_cape_b"/>
        <equipment slot="Body" id="Item.nordic_hauberk"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.bandit_hybrid_armor_boots_a"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_huntsman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="10"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.mountain_hunting_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.nord_hatchett_3_t1"/>
        <equipment slot="Head" id="Item.wolfhead"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.pirate_tier_2_body"/>
        <equipment slot="Leg" id="Item.improved_assassin_boot_q5"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.mountain_hunting_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.nord_hatchett_2_t2"/>
        <equipment slot="Head" id="Item.wolfhead"/>
        <equipment slot="Body" id="Item.pirate_tier_2_body"/>
        <equipment slot="Leg" id="Item.strapped_jackboots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.mountain_hunting_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.nord_hatchett_3_t1"/>
        <equipment slot="Head" id="Item.wolfhead"/>
        <equipment slot="Body" id="Item.pirate_tier_2_body"/>
        <equipment slot="Gloves" id="Item.splinted_bracers"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_freeman_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="60"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="50"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nordic_shortbow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.nord_hatchett_2_t2"/>
        <equipment slot="Head" id="Item.berserker_helmet"/>
        <equipment slot="Cape" id="Item.bandit_hybrid_armor_shoulder_a"/>
        <equipment slot="Body" id="Item.double_belted_leather_armor"/>
        <equipment slot="Gloves" id="Item.splinted_bracers"/>
        <equipment slot="Leg" id="Item.strapped_jackboots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nordic_shortbow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.nord_hatchett_2_t2"/>
        <equipment slot="Head" id="Item.berserker_helmet"/>
        <equipment slot="Body" id="Item.double_belted_leather_armor"/>
        <equipment slot="Gloves" id="Item.nord_casual_bracers"/>
        <equipment slot="Leg" id="Item.assassin_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nordic_shortbow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.nord_sword_1_t2"/>
        <equipment slot="Head" id="Item.berserker_helmet"/>
        <equipment slot="Body" id="Item.double_belted_leather_armor"/>
        <equipment slot="Gloves" id="Item.splinted_bracers"/>
        <equipment slot="Leg" id="Item.strapped_jackboots"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_marksman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="110"/>
        <skill id="Crossbow" value="35"/>
        <skill id="Throwing" value="45"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_yew_bow" />
        <equipment slot="Item1" id="Item.barbed_arrows" />
        <equipment slot="Item2" id="Item.barbed_arrows" />
        <equipment slot="Item3" id="Item.nord_battle_axe_3_t4" />
        <equipment slot="Head" id="Item.nord_helmet_d" />
        <equipment slot="Cape" id="Item.bandit_hybrid_armor_shoulder_a" />
        <equipment slot="Body" id="Item.decorated_nordic_hauberk" />
        <equipment slot="Gloves" id="Item.nord_casual_bracers" />
        <equipment slot="Leg" id="Item.mail_chausses" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_yew_bow" />
        <equipment slot="Item1" id="Item.barbed_arrows" />
        <equipment slot="Item2" id="Item.barbed_arrows" />
        <equipment slot="Item3" id="Item.nord_sword_2_t3" />
        <equipment slot="Head" id="Item.nord_helmet_d" />
        <equipment slot="Cape" id="Item.bandit_hybrid_armor_shoulder_a" />
        <equipment slot="Body" id="Item.decorated_nordic_hauberk" />
        <equipment slot="Gloves" id="Item.studded_arm_guards" />
        <equipment slot="Leg" id="Item.mail_chausses" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_yew_bow" />
        <equipment slot="Item1" id="Item.barbed_arrows" />
        <equipment slot="Item2" id="Item.barbed_arrows" />
        <equipment slot="Item3" id="Item.nord_battle_axe_5_t3" />
        <equipment slot="Head" id="Item.nord_helmet_d" />
        <equipment slot="Cape" id="Item.bandit_hybrid_armor_shoulder_a" />
        <equipment slot="Body" id="Item.decorated_nordic_hauberk" />
        <equipment slot="Gloves" id="Item.splinted_bracers" />
        <equipment slot="Leg" id="Item.mail_chausses" />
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_skathi']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="70"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="70"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="140"/>
        <skill id="Crossbow" value="50"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_longbow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_a"/>
        <equipment slot="Item2" id="Item.nord_shield_tier_6_a"/>
        <equipment slot="Item3" id="Item.nord_battle_axe_1_t5"/>
        <equipment slot="Head" id="Item.nord_helmet_c"/>
        <equipment slot="Cape" id="Item.bandit_hybrid_armor_shoulder_a"/>
        <equipment slot="Body" id="Item.pirate_tier_3_armor"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_yew_bow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_a"/>
        <equipment slot="Item2" id="Item.nord_shield_tier_5_b"/>
        <equipment slot="Item3" id="Item.nord_battle_axe_5_t3"/>
        <equipment slot="Head" id="Item.nord_helmet_c"/>
        <equipment slot="Cape" id="Item.bandit_hybrid_armor_shoulder_a"/>
        <equipment slot="Body" id="Item.pirate_tier_3_armor"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_yew_bow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_a"/>
        <equipment slot="Item2" id="Item.nord_shield_tier_5_a"/>
        <equipment slot="Item3" id="Item.nord_sword_2_t3"/>
        <equipment slot="Head" id="Item.nord_helmet_c"/>
        <equipment slot="Cape" id="Item.northman_raider_shoulder"/>
        <equipment slot="Body" id="Item.pirate_tier_3_armor"/>
        <equipment slot="Gloves" id="Item.northman_wrist_armor"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_ungmann']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="40"/>
        <skill id="TwoHanded" value="20"/>
        <skill id="Polearm" value="35"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="5"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_2_t2" />
        <equipment slot="Item1" id="Item.nord_battle_axe_6_t2" />
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t2" />
        <equipment slot="Item3" id="Item.nord_shield_tier_3_b" />
        <equipment slot="Head" id="Item.nord_helmet_fa" />
        <equipment slot="Cape" id="Item.scarf" />
        <equipment slot="Body" id="Item.heavy_gambeson_armor_plain" />
        <equipment slot="Leg" id="Item.strapped_jackboots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_1_t2" />
        <equipment slot="Item1" id="Item.nord_battle_axe_7_t2" />
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t2" />
        <equipment slot="Item3" id="Item.nord_shield_tier_2_d" />
        <equipment slot="Head" id="Item.nord_helmet_fa" />
        <equipment slot="Cape" id="Item.scarf" />
        <equipment slot="Body" id="Item.heavy_gambeson_armor_plain" />
        <equipment slot="Leg" id="Item.strapped_jackboots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_2_t2" />
        <equipment slot="Item1" id="Item.nord_sword_1_t2" />
        <equipment slot="Item2" id="Item.nord_throwing_axe_1_t2" />
        <equipment slot="Item3" id="Item.nord_shield_tier_2_d" />
        <equipment slot="Head" id="Item.nord_helmet_fa" />
        <equipment slot="Cape" id="Item.bandit_hybrid_armor_shoulder_a" />
        <equipment slot="Body" id="Item.heavy_gambeson_armor_plain" />
        <equipment slot="Leg" id="Item.strapped_jackboots" />
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.nord_sword_1_t2"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.nord_sword_1_t2"/>
        <equipment slot="Body" id="Item.nord_casual_tunic"/>
        <equipment slot="Leg" id="Item.nord_casual_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.nord_sword_1_t2"/>
        <equipment slot="Body" id="Item.heavy_gambeson_armor"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_thegn']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="60"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_2_t3" />
        <equipment slot="Item1" id="Item.nord_battle_axe_5_t3" />
        <equipment slot="Item2" id="Item.nord_shield_tier_3_a" />
        <equipment slot="Item3" id="Item.nord_throwing_axe_1_t2" />
        <equipment slot="Head" id="Item.nord_helmet_da" />
        <equipment slot="Cape" id="Item.scarf" />
        <equipment slot="Body" id="Item.decorated_nordic_hauberk" />
        <equipment slot="Gloves" id="Item.studded_arm_guards" />
        <equipment slot="Leg" id="Item.strapped_jackboots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_2_t3" />
        <equipment slot="Item1" id="Item.nord_battle_axe_4_t3" />
        <equipment slot="Item2" id="Item.nord_shield_tier_3_a" />
        <equipment slot="Item3" id="Item.nord_throwing_axe_1_t2" />
        <equipment slot="Head" id="Item.nord_helmet_da" />
        <equipment slot="Cape" id="Item.scarf" />
        <equipment slot="Body" id="Item.decorated_nordic_hauberk" />
        <equipment slot="Gloves" id="Item.studded_arm_guards" />
        <equipment slot="Leg" id="Item.strapped_jackboots" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_1_t3" />
        <equipment slot="Item1" id="Item.nord_sword_1_t3" />
        <equipment slot="Item2" id="Item.nord_shield_tier_3_b" />
        <equipment slot="Item3" id="Item.nord_throwing_axe_1_t2" />
        <equipment slot="Head" id="Item.nord_helmet_da" />
        <equipment slot="Cape" id="Item.bandit_hybrid_armor_shoulder_a" />
        <equipment slot="Body" id="Item.decorated_nordic_hauberk" />
        <equipment slot="Gloves" id="Item.studded_arm_guards" />
        <equipment slot="Leg" id="Item.strapped_jackboots" />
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_jarlsmann']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="110"/>
        <skill id="TwoHanded" value="35"/>
        <skill id="Polearm" value="110"/>
        <skill id="Bow" value="35"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="110"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_1_t4"/>
        <equipment slot="Item1" id="Item.nord_battle_axe_4_t3"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_2_t4"/>
        <equipment slot="Item3" id="Item.nord_shield_tier_4_a"/>
        <equipment slot="Head" id="Item.nord_helmet_a" />
        <equipment slot="Cape" id="Item.fur_cape_b" />
        <equipment slot="Body" id="Item.nordic_chainmail_a" />
        <equipment slot="Gloves" id="Item.northman_wrist_armor" />
        <equipment slot="Leg" id="Item.mail_chausses" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_1_t4"/>
        <equipment slot="Item1" id="Item.nord_battle_axe_4_t3"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_2_t4"/>
        <equipment slot="Item3" id="Item.nord_shield_tier_4_a"/>
        <equipment slot="Head" id="Item.nord_helmet_c" />
        <equipment slot="Cape" id="Item.fur_cape_b" />
        <equipment slot="Body" id="Item.nordic_chainmail_a" />
        <equipment slot="Gloves" id="Item.northman_wrist_armor" />
        <equipment slot="Leg" id="Item.mail_chausses" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_2_t5"/>
        <equipment slot="Item1" id="Item.nord_battle_axe_4_t3"/>
        <equipment slot="Item2" id="Item.nord_throwing_axe_2_t4"/>
        <equipment slot="Item3" id="Item.nord_shield_tier_4_a"/>
        <equipment slot="Head" id="Item.nord_helmet_a" />
        <equipment slot="Cape" id="Item.fur_cape_b" />
        <equipment slot="Body" id="Item.nordic_chainmail_a" />
        <equipment slot="Gloves" id="Item.northman_wrist_armor" />
        <equipment slot="Leg" id="Item.mail_chausses" />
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_hirdmann']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="140"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="140"/>
        <skill id="TwoHanded" value="70"/>
        <skill id="Polearm" value="140"/>
        <skill id="Bow" value="45"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="140"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_2_t5" />
        <equipment slot="Item1" id="Item.nord_battle_axe_2_t5" />
        <equipment slot="Item2" id="Item.nord_shield_tier_5_a" />
        <equipment slot="Item3" id="Item.nord_throwing_axe_1_t5" />
        <equipment slot="Head" id="Item.goggled_helmet_over_mail" />
        <equipment slot="Cape" id="Item.northman_raider_shoulder" />
        <equipment slot="Body" id="Item.nord_king_armor_c" />
        <equipment slot="Gloves" id="Item.northman_wrist_armor" />
        <equipment slot="Leg" id="Item.bandit_hybrid_armor_boots_a" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_2_t5" />
        <equipment slot="Item1" id="Item.nord_sword_3_t5" />
        <equipment slot="Item2" id="Item.nord_shield_tier_5_a" />
        <equipment slot="Item3" id="Item.nord_throwing_axe_1_t5" />
        <equipment slot="Head" id="Item.goggled_helmet_over_mail" />
        <equipment slot="Cape" id="Item.northman_raider_shoulder" />
        <equipment slot="Body" id="Item.nord_king_armor_c" />
        <equipment slot="Gloves" id="Item.northman_wrist_armor" />
        <equipment slot="Leg" id="Item.bandit_hybrid_armor_boots_a" />
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_4_t5" />
        <equipment slot="Item1" id="Item.nord_battle_axe_3_t4" />
        <equipment slot="Item2" id="Item.nord_shield_tier_5_b" />
        <equipment slot="Item3" id="Item.nord_throwing_axe_2_t5" />
        <equipment slot="Head" id="Item.northern_goggled_helmet" />
        <equipment slot="Cape" id="Item.northman_raider_shoulder" />
        <equipment slot="Body" id="Item.nord_king_armor_c" />
        <equipment slot="Gloves" id="Item.northman_wrist_armor" />
        <equipment slot="Leg" id="Item.hybrid_armor_boots_b" />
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_militia_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="80"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="50"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_1_t2"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Item2" id="Item.nord_hatchett_1_t2"/>
        <equipment slot="Head" id="Item.nordic_leather_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Gloves" id="Item.nord_casual_bracers"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_1_t2"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Item2" id="Item.nord_hatchett_2_t2"/>
        <equipment slot="Body" id="Item.heavy_gambeson_armor"/>
        <equipment slot="Gloves" id="Item.studded_arm_guards"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_2_t2"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Item2" id="Item.nord_battle_axe_6_t2"/>
        <equipment slot="Head" id="Item.nordic_civilian_hat_fur_brim"/>
        <equipment slot="Cape" id="Item.nord_casual_cloak"/>
        <equipment slot="Body" id="Item.nord_casual_tunic"/>
        <equipment slot="Gloves" id="Item.nord_casual_bracers"/>
        <equipment slot="Leg" id="Item.strapped_jackboots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.nord_spear_2_t2"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Item2" id="Item.nord_battle_axe_7_t2"/>
        <equipment slot="Head" id="Item.nordic_civilian_hat"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.roughcloth_shortcoat"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_militia_veteran_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="50"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="50"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="50"/>
        <skill id="Crossbow" value="50"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_2_t2"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Item2" id="Item.nord_battle_axe_5_t3"/>
        <equipment slot="Head" id="Item.nasal_helmet"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_sloven"/>
        <equipment slot="Gloves" id="Item.studded_arm_guards"/>
        <equipment slot="Leg" id="Item.strapped_jackboots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_2_t2"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Item2" id="Item.nord_battle_axe_4_t3"/>
        <equipment slot="Head" id="Item.nasal_helmet"/>
        <equipment slot="Cape" id="Item.nord_fur_shoulder"/>
        <equipment slot="Body" id="Item.heavy_gambeson_armor"/>
        <equipment slot="Gloves" id="Item.splinted_bracers"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nord_spear_1_t2"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Item2" id="Item.nord_sword_1_t3"/>
        <equipment slot="Head" id="Item.nasal_helmet"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.pirate_tier_2_body"/>
        <equipment slot="Gloves" id="Item.nord_casual_bracers"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.nord_spear_1_t2"/>
        <equipment slot="Item1" id="Item.nord_shield_tier_2_d"/>
        <equipment slot="Item2" id="Item.nord_hatchett_2_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.heavy_gambeson_armor"/>
        <equipment slot="Gloves" id="Item.guarded_armwraps"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_militia_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="50"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="80"/>
        <skill id="Crossbow" value="80"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.nord_hatchett_3_t1"/>
        <equipment slot="Head" id="Item.nordic_civilian_hat_fur_brim"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.roughcloth_shortcoat"/>
        <equipment slot="Leg" id="Item.strapped_jackboots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.peasant_hammer_1_t1"/>
        <equipment slot="Head" id="Item.nordic_civilian_hat_fur_brim"/>
        <equipment slot="Body" id="Item.nord_casual_tunic"/>
        <equipment slot="Leg" id="Item.nord_casual_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.nord_hatchett_3_t1"/>
        <equipment slot="Head" id="Item.nordic_leather_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.peasant_hammer_2_t1"/>
        <equipment slot="Head" id="Item.nordic_civilian_hat"/>
        <equipment slot="Body" id="Item.heavy_gambeson_armor"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='nord_militia_veteran_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="80"/>
        <skill id="TwoHanded" value="50"/>
        <skill id="Polearm" value="50"/>
        <skill id="Bow" value="110"/>
        <skill id="Crossbow" value="110"/>
        <skill id="Throwing" value="110"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.nord_hatchett_3_t1"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Gloves" id="Item.studded_arm_guards"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.nord_hatchett_2_t2"/>
        <equipment slot="Head" id="Item.nordic_civilian_hat_fur_brim"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.heavy_nordic_tunic"/>
        <equipment slot="Gloves" id="Item.splinted_bracers"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.nordic_shortbow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.nord_hatchett_1_t2"/>
        <equipment slot="Head" id="Item.nordic_civilian_hat"/>
        <equipment slot="Body" id="Item.nord_casual_tunic"/>
        <equipment slot="Gloves" id="Item.nord_casual_bracers"/>
        <equipment slot="Leg" id="Item.nord_casual_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.hunting_bow"/>
        <equipment slot="Item1" id="Item.default_arrows"/>
        <equipment slot="Item2" id="Item.nord_battle_axe_7_t2"/>
        <equipment slot="Head" id="Item.nordic_civilian_hat_fur_brim"/>
        <equipment slot="Body" id="Item.heavy_nordic_tunic"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.strapped_jackboots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='villager_nord']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="20"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="30"/>
        <skill id="TwoHanded" value="10"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Head" id="Item.nordic_leather_cap"/>
        <equipment slot="Body" id="Item.nord_casual_tunic"/>
        <equipment slot="Leg" id="Item.strapped_jackboots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Head" id="Item.nordic_leather_cap"/>
        <equipment slot="Body" id="Item.heavy_gambeson_armor"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_2haxe_1_t1"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.heavy_nordic_tunic"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Cape" id="Item.nord_casual_cloak"/>
        <equipment slot="Body" id="Item.heavy_gambeson_armor"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.throwing_stone"/>
        <equipment slot="Item1" id="Item.peasant_polearm_1_t1"/>
        <equipment slot="Head" id="Item.nordic_civilian_hat_fur_brim"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.northman_raider_boot"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.nordic_civilian_hat"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.nordic_civilian_hat_fur_brim"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.northern_fur_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.heavy_nordic_coat"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.nordic_civilian_hat_fur_brim"/>
        <equipment slot="Body" id="Item.heavy_nordic_tunic"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.peasant_sickle_1_t1"/>
        <equipment slot="Body" id="Item.nordic_tunic"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.nordic_civilian_hat"/>
        <equipment slot="Cape" id="Item.nord_casual_cloak"/>
        <equipment slot="Body" id="Item.nord_casual_tunic"/>
        <equipment slot="Leg" id="Item.nord_casual_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.heavy_nordic_tunic"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.heavy_gambeson_armor"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.northern_fur_cap"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.heavy_nordic_coat"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Head" id="Item.fur_hat"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_packmaster']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="130"/>
        <skill id="OneHanded" value="140"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="130"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_war_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.empire_sword_3_t3"/>
        <equipment slot="Head" id="Item.ironlame_feathered_spangenhelm_over_mail"/>
        <equipment slot="Cape" id="Item.empire_plate_armor_shoulder_a"/>
        <equipment slot="Body" id="Item.basic_imperial_leather_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_war_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.ironlame_feathered_spangenhelm_over_leather"/>
        <equipment slot="Cape" id="Item.empire_plate_armor_shoulder_a"/>
        <equipment slot="Body" id="Item.basic_imperial_leather_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_war_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.light_mace_t3"/>
        <equipment slot="Head" id="Item.leatherlame_feathered_spangenhelm_over_leather"/>
        <equipment slot="Cape" id="Item.empire_plate_armor_shoulder_a"/>
        <equipment slot="Body" id="Item.basic_imperial_leather_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.mail_cavalier_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_fighter']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Item1" id="Item.reinforced_flat_kite_shield"/>
        <equipment slot="Head" id="Item.heavy_nasalhelm_over_laced_cloth"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.imperial_mail_over_stripped_leather"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_5_t4"/>
        <equipment slot="Item1" id="Item.studded_bound_kite_shield"/>
        <equipment slot="Head" id="Item.heavy_nasalhelm_over_imperial_leather"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.imperial_mail_over_stripped_leather"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_3_t3"/>
        <equipment slot="Item1" id="Item.reinforced_flat_kite_shield"/>
        <equipment slot="Head" id="Item.heavy_nasalhelm_over_imperial_leather"/>
        <equipment slot="Cape" id="Item.empire_warrior_padded_armor_shoulder"/>
        <equipment slot="Body" id="Item.imperial_mail_over_stripped_leather"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.studded_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_hellion']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="150"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="90"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_2haxe_2_t5"/>
        <equipment slot="Item1" id="Item.sturgia_axe_4_t4"/>
        <equipment slot="Item2" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.sturgian_helmet_b_close"/>
        <equipment slot="Cape" id="Item.rough_bearskin"/>
        <equipment slot="Body" id="Item.sturgian_lamellar_gambeson_heavy"/>
        <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.nordic_fur_cap"/>
        <equipment slot="Body" id="Item.nordic_padded_cloth"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_1_t2"/>
        <equipment slot="Head" id="Item.roughhide_cap"/>
        <equipment slot="Body" id="Item.northern_leather_vest"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_sword_2_t3"/>
        <equipment slot="Body" id="Item.northern_padded_gambeson"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_noble_horseman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="50"/>
        <skill id="Riding" value="90"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="100"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="30"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.light_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_sword_3_t3"/>
        <equipment slot="Head" id="Item.helmet_with_faceguard"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.eastern_studded_leather"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.light_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.helmet_with_faceguard"/>
        <equipment slot="Cape" id="Item.imperial_studded_strip_shoulders"/>
        <equipment slot="Body" id="Item.eastern_studded_leather"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.light_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.helmet_with_faceguard"/>
        <equipment slot="Cape" id="Item.empire_plate_armor_shoulder_a"/>
        <equipment slot="Body" id="Item.eastern_studded_leather"/>
        <equipment slot="Gloves" id="Item.lordly_padded_mitten"/>
        <equipment slot="Leg" id="Item.strapped_mail_chausses"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.studded_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_knight_trainee']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="90"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="80"/>
        <skill id="TwoHanded" value="90"/>
        <skill id="Polearm" value="40"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_2hsword_t4"/>
        <equipment slot="Item1" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.segmented_skullcap_over_mail_coif"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.banded_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_2hsword_t3"/>
        <equipment slot="Item1" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.segmented_skullcap_over_mail_coif"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.banded_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_2hsword_t3"/>
        <equipment slot="Item1" id="Item.vlandia_sword_3_t4"/>
        <equipment slot="Head" id="Item.segmented_skullcap_over_mail_coif"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.banded_leather_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_mounted_master_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="140"/>
        <skill id="OneHanded" value="140"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="130"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_steppe_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_4_t4"/>
        <equipment slot="Head" id="Item.plumed_lamellar_helmet"/>
        <equipment slot="Cape" id="Item.lamellar_shoulders"/>
        <equipment slot="Body" id="Item.eastern_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_steppe_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_4_t4"/>
        <equipment slot="Head" id="Item.plumed_lamellar_helmet"/>
        <equipment slot="Cape" id="Item.brass_lamellar_shoulder"/>
        <equipment slot="Body" id="Item.eastern_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_war_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_4_t4"/>
        <equipment slot="Head" id="Item.plumed_lamellar_helmet"/>
        <equipment slot="Cape" id="Item.a_leather_lamellar_armor_shoulder_a"/>
        <equipment slot="Body" id="Item.eastern_lamellar_armor"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.upturned_fur_cap"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.eastern_cap"/>
        <equipment slot="Body" id="Item.steppe_armor"/>
        <equipment slot="Gloves" id="Item.steppe_leather_vambraces"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        <equipment slot="Horse" id="Item.t2_khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_half_barding"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_spearmaster']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="150"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="150"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="60"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t4"/>
        <equipment slot="Item1" id="Item.vlandia_sword_4_t4"/>
        <equipment slot="Head" id="Item.segmented_skullcap_over_mail_coif"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.white_coat_over_mail"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t4"/>
        <equipment slot="Item1" id="Item.vlandia_mace_2_t4"/>
        <equipment slot="Head" id="Item.segmented_skullcap_over_mail_coif"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.white_coat_over_mail"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.vlandia_axe_2_t4"/>
        <equipment slot="Head" id="Item.segmented_skullcap_over_mail_coif"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.white_coat_over_mail"/>
        <equipment slot="Gloves" id="Item.mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_berserker']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="90"/>
        <skill id="Riding" value="20"/>
        <skill id="OneHanded" value="80"/>
        <skill id="TwoHanded" value="90"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_axe_t3"/>
        <equipment slot="Item1" id="Item.sturgia_axe_2_t2"/>
        <equipment slot="Item2" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.nasal_helmet_with_leather"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.sturgian_chainmale_shortsleeve"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.northern_axe_t3"/>
        <equipment slot="Item1" id="Item.battle_axe_t4"/>
        <equipment slot="Item2" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.nasal_helmet_with_leather"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.sturgian_chainmale_shortsleeve"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_warworn_crossbowman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="150"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_f"/>
        <equipment slot="Item1" id="Item.bolt_c"/>
        <equipment slot="Item2" id="Item.vlandia_axe_2_t4"/>
        <equipment slot="Item3" id="Item.pavise_shield"/>
        <equipment slot="Head" id="Item.nasal_helmet_over_mail"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.veteran_mercenary_armor"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_hunt_leader']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="140"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="50"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="160"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="50"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_war_bow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_b"/>
        <equipment slot="Item2" id="Item.bodkin_arrows_b"/>
        <equipment slot="Item3" id="Item.empire_mace_3_t4"/>
        <equipment slot="Head" id="Item.empire_lord_helmet"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.imperial_lamellar_over_leather"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_war_bow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_b"/>
        <equipment slot="Item2" id="Item.bodkin_arrows_b"/>
        <equipment slot="Item3" id="Item.imperial_axe_t3"/>
        <equipment slot="Head" id="Item.empire_lord_helmet"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.imperial_lamellar_over_leather"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.steppe_war_bow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_b"/>
        <equipment slot="Item2" id="Item.bodkin_arrows_b"/>
        <equipment slot="Item3" id="Item.empire_sword_4_t4"/>
        <equipment slot="Head" id="Item.ironlame_nasalhelm_over_imperial_cloth"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.imperial_lamellar_over_leather"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_raider']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="30"/>
        <skill id="Riding" value="90"/>
        <skill id="OneHanded" value="90"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="90"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.highland_spear_3_t3"/>
        <equipment slot="Item1" id="Item.battania_targe_b"/>
        <equipment slot="Item2" id="Item.battania_sword_4_t4"/>
        <equipment slot="Head" id="Item.bearhead"/>
        <equipment slot="Cape" id="Item.battania_civil_cape"/>
        <equipment slot="Body" id="Item.battanian_chainmail_armor_b"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        <equipment slot="Horse" id="Item.battania_horse_tournament"/>
        <equipment slot="HorseHarness" id="Item.battania_horse_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.burlap_waistcoat"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.rough_tied_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Head" id="Item.wrapped_headcloth"/>
        <equipment slot="Body" id="Item.studded_fur_armor"/>
        <equipment slot="Gloves" id="Item.roughtied_leather_bracers"/>
        <equipment slot="Leg" id="Item.turndown_leather_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Body" id="Item.burlap_waistcoat"/>
        <equipment slot="Gloves" id="Item.ragged_armwraps"/>
        <equipment slot="Leg" id="Item.ragged_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_fur_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_mounted_fighter']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="70"/>
        <skill id="Riding" value="140"/>
        <skill id="OneHanded" value="140"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="160"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="30"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t4"/>
        <equipment slot="Item1" id="Item.heavy_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_sword_5_t4"/>
        <equipment slot="Head" id="Item.leatherlame_feathered_spangenhelm_over_mail"/>
        <equipment slot="Cape" id="Item.imperial_studded_strip_shoulders"/>
        <equipment slot="Body" id="Item.lamellar_with_scale_skirt"/>
        <equipment slot="Gloves" id="Item.decorated_imperial_gauntlets"/>
        <equipment slot="Leg" id="Item.lamellar_plate_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.half_scale_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t4"/>
        <equipment slot="Item1" id="Item.heavy_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_sword_4_t4"/>
        <equipment slot="Head" id="Item.leatherlame_feathered_spangenhelm_over_mail"/>
        <equipment slot="Cape" id="Item.studded_imperial_neckguard"/>
        <equipment slot="Body" id="Item.lamellar_with_scale_skirt"/>
        <equipment slot="Gloves" id="Item.decorated_imperial_gauntlets"/>
        <equipment slot="Leg" id="Item.lamellar_plate_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.half_scale_barding"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_4_t4"/>
        <equipment slot="Item1" id="Item.heavy_horsemans_kite_shield"/>
        <equipment slot="Item2" id="Item.empire_mace_2_t4"/>
        <equipment slot="Head" id="Item.leatherlame_feathered_spangenhelm_over_mail"/>
        <equipment slot="Cape" id="Item.varangian_bra_basic"/>
        <equipment slot="Body" id="Item.lamellar_with_scale_skirt"/>
        <equipment slot="Gloves" id="Item.decorated_imperial_gauntlets"/>
        <equipment slot="Leg" id="Item.lamellar_plate_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.half_scale_barding"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        <equipment slot="Horse" id="Item.t2_empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_mounted_huntsman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="40"/>
        <skill id="Riding" value="100"/>
        <skill id="OneHanded" value="90"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="90"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="20"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.empire_sword_1_t2"/>
        <equipment slot="Head" id="Item.leatherlame_roundkettle"/>
        <equipment slot="Body" id="Item.eastern_studded_leather"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.empire_sword_1_t2"/>
        <equipment slot="Head" id="Item.ironlame_roundkettle_over_imperial_mail"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.eastern_studded_leather"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.empire_sword_1_t2"/>
        <equipment slot="Head" id="Item.imperial_nasal_helm"/>
        <equipment slot="Body" id="Item.eastern_studded_leather"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        <equipment slot="Horse" id="Item.empire_horse"/>
        <equipment slot="HorseHarness" id="Item.stripped_leather_harness"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_horse_archer']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="120"/>
        <skill id="OneHanded" value="110"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="120"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_steppe_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.peaked_fur_hood"/>
        <equipment slot="Body" id="Item.khuzait_lamellar_strapped"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
        <equipment slot="Leg" id="Item.khuzait_curved_boots"/>
        <equipment slot="Horse" id="Item.khuzait_horse"/>
        <equipment slot="HorseHarness" id="Item.steppe_harness"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_steppe_bow"/>
        <equipment slot="Item1" id="Item.steppe_arrows"/>
        <equipment slot="Item2" id="Item.steppe_arrows"/>
        <equipment slot="Item3" id="Item.khuzait_sword_3_t3"/>
        <equipment slot="Head" id="Item.fur_hood"/>
        <equipment slot="Body" id="Item.khuzait_lamellar_strapped"/>
        <equipment slot="Gloves" id="Item.eastern_plated_leather_vambraces"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_knight']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="145"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="145"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="60"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_2hsword_t4"/>
        <equipment slot="Item1" id="Item.vlandia_sword_4_t4"/>
        <equipment slot="Head" id="Item.vlandian_faceguard_helmet_a"/>
        <equipment slot="Cape" id="Item.pauldron_with_cape"/>
        <equipment slot="Body" id="Item.coat_of_plates_over_mail"/>
        <equipment slot="Gloves" id="Item.lordly_mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_2hsword_t4"/>
        <equipment slot="Item1" id="Item.empire_sword_5_t4"/>
        <equipment slot="Head" id="Item.vlandian_faceguard_helmet_a"/>
        <equipment slot="Cape" id="Item.pauldron_with_cape"/>
        <equipment slot="Body" id="Item.coat_of_plates_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_2hsword_t4"/>
        <equipment slot="Item1" id="Item.empire_sword_4_t4"/>
        <equipment slot="Head" id="Item.vlandian_faceguard_helmet_a"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.coat_of_plates_over_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_kern']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="100"/>
        <skill id="Riding" value="10"/>
        <skill id="OneHanded" value="120"/>
        <skill id="TwoHanded" value="50"/>
        <skill id="Polearm" value="50"/>
        <skill id="Bow" value="80"/>
        <skill id="Crossbow" value="60"/>
        <skill id="Throwing" value="110"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_mace_1_t3"/>
        <equipment slot="Item1" id="Item.battania_large_shield_b"/>
        <equipment slot="Item2" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Item3" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Head" id="Item.helmet_with_faceguard"/>
        <equipment slot="Cape" id="Item.battania_shoulder_strap"/>
        <equipment slot="Body" id="Item.ringed_desert_armor"/>
        <equipment slot="Gloves" id="Item.battania_noble_bracers"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_axe_t3"/>
        <equipment slot="Item1" id="Item.battania_large_shield_b"/>
        <equipment slot="Item2" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Item3" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Head" id="Item.battania_earmuff_helmet_d"/>
        <equipment slot="Cape" id="Item.battania_shoulder_strap"/>
        <equipment slot="Body" id="Item.ringed_desert_armor"/>
        <equipment slot="Gloves" id="Item.battania_noble_bracers"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_sword_1_t2"/>
        <equipment slot="Item1" id="Item.battania_large_shield_b"/>
        <equipment slot="Item2" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Item3" id="Item.generic_javelin_1_t3"/>
        <equipment slot="Head" id="Item.battania_earmuff_helmet_d_brnz"/>
        <equipment slot="Cape" id="Item.battania_shoulder_strap"/>
        <equipment slot="Body" id="Item.ringed_desert_armor"/>
        <equipment slot="Gloves" id="Item.battania_noble_bracers"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_guardian']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="50"/>
        <skill id="OneHanded" value="150"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="150"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_sword_6_t4"/>
        <equipment slot="Item1" id="Item.emirs_oval_shield"/>
        <equipment slot="Item2" id="Item.eastern_spear_4_t4"/>
        <equipment slot="Item3" id="Item.eastern_javelin_2_t3"/>
        <equipment slot="Head" id="Item.closed_desert_helmet_with_mail"/>
        <equipment slot="Cape" id="Item.a_aserai_scale_b_shoulder_c"/>
        <equipment slot="Body" id="Item.desert_lamellar"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.aserai_sword_4_t4"/>
        <equipment slot="Head" id="Item.desert_cap"/>
        <equipment slot="Body" id="Item.long_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_trained_bowman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="90"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="90"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="30"/>
        <skill id="Bow" value="90"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.aserai_mace_2_t2"/>
        <equipment slot="Head" id="Item.closed_desert_helmet"/>
        <equipment slot="Cape" id="Item.leopard_pelt"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.barbed_arrows"/>
        <equipment slot="Item3" id="Item.aserai_mace_2_t2"/>
        <equipment slot="Head" id="Item.closed_desert_helmet"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.rough_tied_bracers"/>
        <equipment slot="Leg" id="Item.eastern_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.open_head_scarf"/>
        <equipment slot="Body" id="Item.eastern_silk_clothing"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.short_sword_t3"/>
        <equipment slot="Cape" id="Item.wrapped_scarf"/>
        <equipment slot="Body" id="Item.short_padded_robe"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.broad_falchion_sword_t3"/>
        <equipment slot="Head" id="Item.tied_head_wrapping"/>
        <equipment slot="Cape" id="Item.southern_shawl"/>
        <equipment slot="Body" id="Item.desert_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_trained_huntsman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="120"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="100"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="70"/>
        <skill id="Bow" value="110"/>
        <skill id="Crossbow" value="15"/>
        <skill id="Throwing" value="40"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.small_bit_axe_t2"/>
        <equipment slot="Head" id="Item.imperial_open_mail_coif"/>
        <equipment slot="Cape" id="Item.empire_warrior_padded_armor_shoulder"/>
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_c"/>
        <equipment slot="Gloves" id="Item.padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.small_bit_axe_t2"/>
        <equipment slot="Head" id="Item.imperial_open_mail_coif"/>
        <equipment slot="Cape" id="Item.a_empire_plated_shoulder_a"/>
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_d"/>
        <equipment slot="Gloves" id="Item.padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.composite_bow"/>
        <equipment slot="Item1" id="Item.barbed_arrows"/>
        <equipment slot="Item2" id="Item.small_bit_axe_t2"/>
        <equipment slot="Head" id="Item.laced_coif"/>
        <equipment slot="Body" id="Item.empire_warrior_padded_armor_b"/>
        <equipment slot="Gloves" id="Item.padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Item1" id="Item.studded_bound_kite_shield"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_1_t2"/>
        <equipment slot="Body" id="Item.footmans_tunic"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_trained_spearman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="90"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="90"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="90"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.segmented_cervelliere_over_mail"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.padded_coat"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.segmented_cervelliere_over_mail"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.padded_coat"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.western_spear_3_t3"/>
        <equipment slot="Item1" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Head" id="Item.segmented_cervelliere_over_padded_cloth"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.padded_coat"/>
        <equipment slot="Gloves" id="Item.reinforced_padded_mitten"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_trained_crossbowman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="90"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="90"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="20"/>
        <skill id="Crossbow" value="100"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_b"/>
        <equipment slot="Item1" id="Item.bolt_a"/>
        <equipment slot="Item2" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Head" id="Item.segmented_cervelliere_over_padded_cloth"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.padded_leather_shirt"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_b"/>
        <equipment slot="Item1" id="Item.bolt_a"/>
        <equipment slot="Item2" id="Item.morningstar_mace_t3"/>
        <equipment slot="Head" id="Item.segmented_cervelliere_over_laced_coif"/>
        <equipment slot="Cape" id="Item.hood"/>
        <equipment slot="Body" id="Item.padded_leather_shirt"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.crossbow_b"/>
        <equipment slot="Item1" id="Item.bolt_a"/>
        <equipment slot="Item2" id="Item.vlandia_axe_1_t3"/>
        <equipment slot="Head" id="Item.segmented_skullcap_over_laced_coif"/>
        <equipment slot="Cape" id="Item.scarf"/>
        <equipment slot="Body" id="Item.padded_leather_shirt"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.long_woolen_tunic"/>
        <equipment slot="Leg" id="Item.strapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Body" id="Item.gambeson_b"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_1_t2"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.aketon"/>
        <equipment slot="Leg" id="Item.leather_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_guardsman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="80"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="90"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="90"/>
        <skill id="Bow" value="10"/>
        <skill id="Crossbow" value="20"/>
        <skill id="Throwing" value="30"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.aserai_sword_3_t3"/>
        <equipment slot="Item1" id="Item.oval_shield"/>
        <equipment slot="Item2" id="Item.southern_spear_4_t3"/>
        <equipment slot="Head" id="Item.loose_wrapped_desert_helmet"/>
        <equipment slot="Body" id="Item.imperial_padded_cloth"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.reinforced_suede_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.aserai_civil_c_head"/>
        <equipment slot="Body" id="Item.aserai_civil_a"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.pugio"/>
        <equipment slot="Head" id="Item.woven_turban"/>
        <equipment slot="Body" id="Item.aserai_civil_c"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.falchion_sword_t2"/>
        <equipment slot="Head" id="Item.tuareg"/>
        <equipment slot="Body" id="Item.aserai_civil_b"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_wilder']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="90"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="90"/>
        <skill id="TwoHanded" value="30"/>
        <skill id="Polearm" value="20"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="10"/>
        <skill id="Throwing" value="90"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_axe_3_t3"/>
        <equipment slot="Item1" id="Item.northern_round_shield"/>
        <equipment slot="Item2" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Item3" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.nasalhelm_over_mail"/>
        <equipment slot="Cape" id="Item.bearskin"/>
        <equipment slot="Body" id="Item.leather_and_iron_plate_armor"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_sword_4_t4"/>
        <equipment slot="Item1" id="Item.northern_round_shield"/>
        <equipment slot="Item2" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Item3" id="Item.northern_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.nasalhelm_over_mail"/>
        <equipment slot="Cape" id="Item.bearskin"/>
        <equipment slot="Body" id="Item.leather_and_iron_plate_armor"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.highland_leg_wrappings"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_warmonger']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="150"/>
        <skill id="Riding" value="40"/>
        <skill id="OneHanded" value="160"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="60"/>
        <skill id="Bow" value="60"/>
        <skill id="Crossbow" value="40"/>
        <skill id="Throwing" value="130"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.battania_axe_3_t5"/>
        <equipment slot="Item1" id="Item.battania_large_shield_a"/>
        <equipment slot="Item2" id="Item.woodland_throwing_axe_1_t1"/>
        <equipment slot="Item3" id="Item.woodland_throwing_axe_1_t1"/>
        <equipment slot="Head" id="Item.ridged_northernhelm"/>
        <equipment slot="Cape" id="Item.fur_cloak_a"/>
        <equipment slot="Body" id="Item.battania_warlord_armor"/>
        <equipment slot="Gloves" id="Item.northern_brass_bracers"/>
        <equipment slot="Leg" id="Item.battania_warlord_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Cape" id="Item.battania_cloak"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.buttoned_leather_bracers"/>
        <equipment slot="Leg" id="Item.battania_woodland_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_3_t3"/>
        <equipment slot="Head" id="Item.thinhide_coif"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.highland_gloves"/>
        <equipment slot="Leg" id="Item.battania_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.battania_sword_2_t3"/>
        <equipment slot="Cape" id="Item.green_hood"/>
        <equipment slot="Body" id="Item.battania_woodland_outfit"/>
        <equipment slot="Gloves" id="Item.ragged_armwraps"/>
        <equipment slot="Leg" id="Item.battania_fur_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_battlerider']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="60"/>
        <skill id="Riding" value="130"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="40"/>
        <skill id="Polearm" value="130"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="30"/>
        <skill id="Throwing" value="90"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_lance_1_t4"/>
        <equipment slot="Item1" id="Item.steel_druzhinnik_kite_shield"/>
        <equipment slot="Item2" id="Item.sturgia_axe_4_t4"/>
        <equipment slot="Head" id="Item.lendman_helmet_over_full_mail"/>
        <equipment slot="Cape" id="Item.brass_scale_shoulders"/>
        <equipment slot="Body" id="Item.northern_coat_of_plates"/>
        <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
        <equipment slot="Leg" id="Item.northern_plated_boots"/>
        <equipment slot="Horse" id="Item.t2_sturgia_horse"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_longbowman']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="140"/>
        <skill id="Riding" value="60"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="80"/>
        <skill id="Bow" value="150"/>
        <skill id="Crossbow" value="30"/>
        <skill id="Throwing" value="70"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_longbow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_a"/>
        <equipment slot="Item2" id="Item.bodkin_arrows_a"/>
        <equipment slot="Item3" id="Item.battania_sword_2_t3"/>
        <equipment slot="Head" id="Item.plumed_helmet"/>
        <equipment slot="Cape" id="Item.armored_bearskin"/>
        <equipment slot="Body" id="Item.battanian_scale_armor_a"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_longbow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_a"/>
        <equipment slot="Item2" id="Item.bodkin_arrows_a"/>
        <equipment slot="Item3" id="Item.woodland_axe_t3"/>
        <equipment slot="Head" id="Item.plumed_helmet"/>
        <equipment slot="Cape" id="Item.bearskin"/>
        <equipment slot="Body" id="Item.battanian_scale_armor_a"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.woodland_longbow"/>
        <equipment slot="Item1" id="Item.bodkin_arrows_a"/>
        <equipment slot="Item2" id="Item.bodkin_arrows_a"/>
        <equipment slot="Item3" id="Item.battania_axe_2_t4"/>
        <equipment slot="Head" id="Item.plumed_helmet"/>
        <equipment slot="Cape" id="Item.battania_shoulder_furr"/>
        <equipment slot="Body" id="Item.battanian_scale_armor_a"/>
        <equipment slot="Gloves" id="Item.reinforced_leather_vambraces"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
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
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='anti_imperial_conspiracy_boss']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="180"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="260"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="260"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="25"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.sturgia_noble_sword_1_t5"/>
        <equipment slot="Item1" id="Item.northern_spear_4_t5"/>
        <equipment slot="Item2" id="Item.sturgia_infantry_shield_b"/>
        <equipment slot="Head" id="Item.sturgian_helmet_b_open"/>
        <equipment slot="Cape" id="Item.battania_cloak_furr"/>
        <equipment slot="Body" id="Item.sturgian_lamellar_base"/>
        <equipment slot="Gloves" id="Item.northern_plated_gloves"/>
        <equipment slot="Leg" id="Item.northern_plated_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.sturgia_axe_4_t4"/>
        <equipment slot="Item1" id="Item.chivalric_kite_shield"/>
        <equipment slot="Body" id="Item.northern_tunic"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='imperial_conspiracy_boss']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="180"/>
        <skill id="Riding" value="80"/>
        <skill id="OneHanded" value="260"/>
        <skill id="TwoHanded" value="60"/>
        <skill id="Polearm" value="260"/>
        <skill id="Bow" value="30"/>
        <skill id="Crossbow" value="25"/>
        <skill id="Throwing" value="60"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.vlandia_noble_sword_3_t5"/>
        <equipment slot="Item1" id="Item.heavy_heater_shield"/>
        <equipment slot="Item2" id="Item.western_spear_5_t4"/>
        <equipment slot="Head" id="Item.western_plated_helmet"/>
        <equipment slot="Cape" id="Item.noble_pauldron_with_cape"/>
        <equipment slot="Body" id="Item.coat_of_plates_over_mail"/>
        <equipment slot="Gloves" id="Item.lordly_mail_mitten"/>
        <equipment slot="Leg" id="Item.mail_chausses"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_5_t4"/>
        <equipment slot="Body" id="Item.imperial_robes"/>
        <equipment slot="Leg" id="Item.wrapped_shoes"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Gloves" id="Item.guarded_padded_vambrace"/>
        <equipment slot="Leg" id="Item.leather_cavalier_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.stitched_leather_vest"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.vlandia_sword_2_t3"/>
        <equipment slot="Body" id="Item.leather_scale_armor"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='conspiracy_veteran_fighter']">
    <xsl:copy>
      <xsl:apply-templates select="@*"/>
      <xsl:copy-of select="face"/>
      <skills>
        <skill id="Athletics" value="130"/>
        <skill id="Riding" value="30"/>
        <skill id="OneHanded" value="130"/>
        <skill id="TwoHanded" value="80"/>
        <skill id="Polearm" value="130"/>
        <skill id="Bow" value="40"/>
        <skill id="Crossbow" value="60"/>
        <skill id="Throwing" value="80"/>
      </skills>
      <xsl:copy-of select="upgrade_targets"/>
      <Equipments _replaceWhileMerging="true">

        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_sword_5_t4"/>
        <equipment slot="Item1" id="Item.fortified_kite_shield"/>
        <equipment slot="Item2" id="Item.imperial_throwing_spear_1_t4"/>
        <equipment slot="Head" id="Item.heavy_nasalhelm_over_imperial_leather"/>
        <equipment slot="Cape" id="Item.studded_imperial_neckguard"/>
        <equipment slot="Body" id="Item.legionary_mail"/>
        <equipment slot="Gloves" id="Item.lordly_mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.empire_mace_3_t4"/>
        <equipment slot="Item1" id="Item.fortified_kite_shield"/>
        <equipment slot="Item2" id="Item.imperial_throwing_spear_1_t4"/>
        <equipment slot="Head" id="Item.ironlame_nasalhelm_over_imperial_mail"/>
        <equipment slot="Cape" id="Item.empire_plate_armor_shoulder_a"/>
        <equipment slot="Body" id="Item.legionary_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster>
        <equipment slot="Item0" id="Item.imperial_axe_t3"/>
        <equipment slot="Item1" id="Item.stronger_reinforced_kite_shield"/>
        <equipment slot="Item2" id="Item.imperial_throwing_spear_1_t4"/>
        <equipment slot="Head" id="Item.ironlame_nasalhelm_over_imperial_coif"/>
        <equipment slot="Cape" id="Item.imperial_studded_strip_shoulders"/>
        <equipment slot="Body" id="Item.legionary_mail"/>
        <equipment slot="Gloves" id="Item.reinforced_mail_mitten"/>
        <equipment slot="Leg" id="Item.plated_strip_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Leg" id="Item.strapped_leather_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.tunic_with_rolled_cloth"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.fine_town_boots"/>
        </EquipmentRoster>
        <EquipmentRoster civilian="true">
        <equipment slot="Item0" id="Item.empire_sword_2_t3"/>
        <equipment slot="Head" id="Item.leather_cap"/>
        <equipment slot="Body" id="Item.leather_tunic"/>
        <equipment slot="Gloves" id="Item.padded_mitten"/>
        <equipment slot="Leg" id="Item.empire_horseman_boots"/>
        </EquipmentRoster>

      </Equipments>
    </xsl:copy>
  </xsl:template>
</xsl:stylesheet>
