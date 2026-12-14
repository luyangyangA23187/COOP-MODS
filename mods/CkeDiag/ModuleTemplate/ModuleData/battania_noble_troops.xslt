<?xml version="1.0" encoding="utf-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:output method="xml" indent="yes" omit-xml-declaration="yes"/>
  <xsl:template match="@*|node()">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
    </xsl:copy>
  </xsl:template>
  <!-- 巴旦名门骑手线：highborn_youth → 名门骑手 → 骑士 → 费奥纳骑士 → 费奥纳领军 -->
  <xsl:template match="NPCCharacters">
    <xsl:copy>
      <xsl:apply-templates select="@*|node()"/>
<NPCCharacter id="20250421201508806_CharacterObject_3744" default_group="HorseArcher" level="16" name="巴旦尼亚名门骑手" is_female="false" upgrade_requires="ItemCategory.horse" occupation="Soldier" culture="Culture.battania">
		<face>
			<BodyProperties version="4" age="24.29" weight="0.162" build="0.3657" key="00000004000002C00160000000116151100771100000100021111101800101000055200305111101000000000000000000000000000000000000000000A00000" />
			<BodyPropertiesMax version="4" age="40.57" weight="0.733" build="0.9645" key="0008C80A400035D4FF9FEEFFFFEEEEFEF9FF8EFFEFF7FFFFFEEFEFEE97FEFFEE08FEF0890FEEEFEE000000000000000000000000000000000000000001F89105" />
		</face>
		<skills>
			<skill id="Athletics" value="50" />
			<skill id="Riding" value="65" />
			<skill id="OneHanded" value="20" />
			<skill id="TwoHanded" value="40" />
			<skill id="Polearm" value="90" />
			<skill id="Bow" value="100" />
			<skill id="Crossbow" value="10" />
			<skill id="Throwing" value="10" />
		</skills>
		<upgrade_targets>
			<upgrade_target id="NPCCharacter.20250421202150629_CharacterObject_3746" />
		</upgrade_targets>
		<Equipments>
			<EquipmentRoster>
				<equipment slot="Item0" id="Item.composite_bow" />
				<equipment slot="Item1" id="Item.barbed_arrows" />
				<equipment slot="Item2" id="Item.barbed_arrows" />
				<equipment slot="Item3" id="Item.highland_spear_4_t4" />
				<equipment slot="Head" id="Item.helmet_with_faceguard" />
				<equipment slot="Cape" id="Item.battania_civil_cape" />
				<equipment slot="Body" id="Item.battanian_chainmail_armor_a" />
				<equipment slot="Gloves" id="Item.rough_tied_bracers" />
				<equipment slot="Leg" id="Item.battania_fur_boots" />
				<equipment slot="Horse" id="Item.battania_horse" />
				<equipment slot="HorseHarness" id="Item.battania_horse_harness" />
			</EquipmentRoster>
			<EquipmentRoster civilian="true">
				<equipment slot="Item0" id="Item.battania_sword_1_t2" />
				<equipment slot="Body" id="Item.burlap_waistcoat" />
				<equipment slot="Leg" id="Item.highland_leg_wrappings" />
			</EquipmentRoster>
		</Equipments>
	</NPCCharacter>
	
<NPCCharacter id="20250421202150629_CharacterObject_3746" default_group="HorseArcher" level="21" name="巴旦尼亚骑士" is_female="false" upgrade_requires="ItemCategory.war_horse" occupation="Soldier" culture="Culture.battania">
		<face>
			<BodyProperties version="4" age="24.29" weight="0.162" build="0.3657" key="00000004000002C00160000000116151100771100000100021111101800101000055200305111101000000000000000000000000000000000000000000A00000" />
			<BodyPropertiesMax version="4" age="40.57" weight="0.733" build="0.9645" key="0008C80A400035D4FF9FEEFFFFEEEEFEF9FF8EFFEFF7FFFFFEEFEFEE97FEFFEE08FEF0890FEEEFEE000000000000000000000000000000000000000001F89105" />
		</face>
		<skills>
			<skill id="Athletics" value="55" />
			<skill id="Riding" value="95" />
			<skill id="OneHanded" value="30" />
			<skill id="TwoHanded" value="55" />
			<skill id="Polearm" value="110" />
			<skill id="Bow" value="130" />
			<skill id="Crossbow" value="15" />
			<skill id="Throwing" value="15" />
		</skills>
		<upgrade_targets>
			<upgrade_target id="NPCCharacter.20250421203001959_CharacterObject_3748" />
		</upgrade_targets>
		<Equipments>
			<EquipmentRoster>
				<equipment slot="Item0" id="Item.composite_bow" />
				<equipment slot="Item1" id="Item.bodkin_arrows_b" />
				<equipment slot="Item2" id="Item.bodkin_arrows_b" />
				<equipment slot="Item3" id="Item.highland_spear_t2" />
				<equipment slot="Head" id="Item.tall_helmet" />
				<equipment slot="Cape" id="Item.bearskin" />
				<equipment slot="Body" id="Item.ranger_mail" />
				<equipment slot="Gloves" id="Item.battania_noble_bracers" />
				<equipment slot="Leg" id="Item.battania_fur_boots" />
				<equipment slot="Horse" id="Item.t2_battania_horse" />
				<equipment slot="HorseHarness" id="Item.battania_horse_harness_halfscaled" />
			</EquipmentRoster>
			<EquipmentRoster civilian="true">
				<equipment slot="Item0" id="Item.battania_sword_1_t2" />
				<equipment slot="Cape" id="Item.battania_scarf_a" />
				<equipment slot="Body" id="Item.battania_civil_a" />
				<equipment slot="Leg" id="Item.battania_fur_boots" />
			</EquipmentRoster>
		</Equipments>
	</NPCCharacter>
	
<NPCCharacter id="20250421203001959_CharacterObject_3748" default_group="HorseArcher" level="26" name="巴旦尼亚费奥纳骑士" is_female="false" occupation="Soldier" culture="Culture.battania">
		<face>
			<BodyProperties version="4" age="24.29" weight="0.162" build="0.3657" key="00000004000002C00160000000116151100771100000100021111101800101000055200305111101000000000000000000000000000000000000000000A00000" />
			<BodyPropertiesMax version="4" age="40.57" weight="0.733" build="0.9645" key="0008C80A400035D4FF9FEEFFFFEEEEFEF9FF8EFFEFF7FFFFFEEFEFEE97FEFFEE08FEF0890FEEEFEE000000000000000000000000000000000000000001F89105" />
		</face>
		<skills>
			<skill id="Athletics" value="90" />
			<skill id="Riding" value="120" />
			<skill id="OneHanded" value="45" />
			<skill id="TwoHanded" value="80" />
			<skill id="Polearm" value="130" />
			<skill id="Bow" value="160" />
			<skill id="Crossbow" value="25" />
			<skill id="Throwing" value="40" />
		</skills>
		<upgrade_targets>
			<upgrade_target id="NPCCharacter.20250421203635754_CharacterObject_3750" />
		</upgrade_targets>
		<Equipments>
			<EquipmentRoster>
				<equipment slot="Item0" id="Item.steppe_heavy_bow" />
				<equipment slot="Item1" id="Item.bodkin_arrows_b" />
				<equipment slot="Item2" id="Item.bodkin_arrows_b" />
				<equipment slot="Item3" id="Item.battania_polearm_1_t5" />
				<equipment slot="Head" id="Item.battanian_plated_noble_helmet" />
				<equipment slot="Cape" id="Item.leopard_pelt" />
				<equipment slot="Body" id="Item.battanian_scale_armor_a" />
				<equipment slot="Gloves" id="Item.battania_noble_bracers" />
				<equipment slot="Leg" id="Item.plated_strip_boots" />
				<equipment slot="Horse" id="Item.t3_battania_horse" />
				<equipment slot="HorseHarness" id="Item.battania_horse_harness_scaled" />
			</EquipmentRoster>
			<EquipmentRoster civilian="true">
				<equipment slot="Item0" id="Item.battania_sword_1_t2" />
				<equipment slot="Cape" id="Item.battania_cloak" />
				<equipment slot="Body" id="Item.battania_light_armor_b" />
				<equipment slot="Leg" id="Item.battania_woodland_boots" />
			</EquipmentRoster>
		</Equipments>
	</NPCCharacter>
	
<NPCCharacter id="20250421203635754_CharacterObject_3750" default_group="HorseArcher" level="31" name="巴旦尼亚费奥纳领军" is_female="false" occupation="Soldier" culture="Culture.battania">
		<face>
			<BodyProperties version="4" age="24.29" weight="0.162" build="0.3657" key="00000004000002C00160000000116151100771100000100021111101800101000055200305111101000000000000000000000000000000000000000000A00000" />
			<BodyPropertiesMax version="4" age="40.57" weight="0.733" build="0.9645" key="0008C80A400035D4FF9FEEFFFFEEEEFEF9FF8EFFEFF7FFFFFEEFEFEE97FEFFEE08FEF0890FEEEFEE000000000000000000000000000000000000000001F89105" />
		</face>
		<skills>
			<skill id="Athletics" value="90" />
			<skill id="Riding" value="180" />
			<skill id="OneHanded" value="50" />
			<skill id="TwoHanded" value="75" />
			<skill id="Polearm" value="220" />
			<skill id="Bow" value="240" />
			<skill id="Crossbow" value="20" />
			<skill id="Throwing" value="35" />
		</skills>
		<Equipments>
			<EquipmentRoster>
				<equipment slot="Item0" id="Item.steppe_heavy_bow" />
				<equipment slot="Item1" id="Item.bodkin_arrows_b" />
				<equipment slot="Item2" id="Item.bodkin_arrows_b" />
				<equipment slot="Item3" id="Item.battania_polearm_1_t5" />
				<equipment slot="Head" id="Item.battanian_crowned_helmet" />
				<equipment slot="Cape" id="Item.battania_shoulder_furr" />
				<equipment slot="Body" id="Item.battania_noble_armor" />
				<equipment slot="Gloves" id="Item.northern_brass_bracers" />
				<equipment slot="Leg" id="Item.battania_warlord_boots" />
				<equipment slot="Horse" id="Item.t3_battania_horse" />
				<equipment slot="HorseHarness" id="Item.battania_horse_harness_scaled" />
			</EquipmentRoster>
			<EquipmentRoster civilian="true">
				<equipment slot="Item0" id="Item.battania_sword_1_t2" />
				<equipment slot="Cape" id="Item.battania_scarf_a" />
				<equipment slot="Body" id="Item.battania_civil_a" />
				<equipment slot="Leg" id="Item.battania_fur_boots" />
			</EquipmentRoster>
		</Equipments>
	</NPCCharacter>
	
    </xsl:copy>
  </xsl:template>
  <xsl:template match="NPCCharacter[@id='battanian_highborn_youth']/upgrade_targets">
    <upgrade_targets>
      <xsl:copy-of select="@*|node()"/>
      <upgrade_target id="NPCCharacter.20250421201508806_CharacterObject_3744"/>
    </upgrade_targets>
  </xsl:template>
</xsl:stylesheet>
