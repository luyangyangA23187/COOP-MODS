<?xml version="1.0" encoding="utf-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
	<xsl:output omit-xml-declaration="yes" indent="yes" />

	<!--
	  Mercenary Guilds gives every company a captain (mm_boss_<clan>). It adds the Iron Thistle and Sons of
	  Beinland captains itself, but only when this module is ALREADY loaded - an XSLT only sees what was
	  merged before it. When Mercenary Guilds (standalone or inside Nightmare Sails - Ultimate Edition) loads
	  first, this file adds the same two captains instead, so the load order of the two mods does not matter.
	  mm_player_t3 = "Mercenary Guilds' troops are in the document". The blocks are copied verbatim from
	  MercenaryGuilds\ModuleData\troops.xslt - same ids, so they can never exist twice. Without Mercenary
	  Guilds nothing is added. Sits on this slot because it runs after Rhodok_characters.xml is merged.
	-->

	<xsl:template match="@*|node()">
		<xsl:copy>
			<xsl:apply-templates select="@*|node()" />
		</xsl:copy>
	</xsl:template>

	<xsl:template match="NPCCharacters">
		<xsl:copy>
			<xsl:apply-templates select="@*|node()" />

			<xsl:if test="NPCCharacter[@id='mm_player_t3'] and NPCCharacter[@id='iron_thistle_thorn'] and not(NPCCharacter[@id='mm_boss_company_iron_thistle'])">
				<NPCCharacter id="mm_boss_company_iron_thistle" name="{{=!}}Iron Thistle Captain" level="31" occupation="Bandit" default_group="Ranged" culture="Culture.rhodok">
					<face><face_key_template value="BodyProperty.fighter_rhodok" /></face>
					<skills>
						<skill id="Athletics" value="200" />
						<skill id="Riding" value="100" />
						<skill id="OneHanded" value="120" />
						<skill id="TwoHanded" value="110" />
						<skill id="Polearm" value="210" />
						<skill id="Crossbow" value="180" />
						<skill id="Throwing" value="100" />
					</skills>
					<upgrade_targets></upgrade_targets>
					<Equipments>
						<EquipmentSet id="iron_thistle_leader_bat" />
						<EquipmentSet id="iron_thistle_hero_bat" />
					</Equipments>
				</NPCCharacter>
			</xsl:if>

			<xsl:if test="NPCCharacter[@id='mm_player_t3'] and NPCCharacter[@id='bein_sons_veteran'] and not(NPCCharacter[@id='mm_boss_bein_sons'])">
				<NPCCharacter id="mm_boss_bein_sons" name="{{=!}}Sons of Beinland Captain" level="31" occupation="Bandit" default_group="Infantry" culture="Culture.nord">
					<face><face_key_template value="BodyProperty.fighter_nord_veteran" /></face>
					<skills>
						<skill id="Athletics" value="200" />
						<skill id="Riding" value="90" />
						<skill id="OneHanded" value="160" />
						<skill id="TwoHanded" value="210" />
						<skill id="Polearm" value="110" />
						<skill id="Bow" value="90" />
						<skill id="Throwing" value="200" />
					</skills>
					<upgrade_targets></upgrade_targets>
					<Equipments>
						<EquipmentSet id="bein_sons_leader_bat" />
						<EquipmentSet id="bein_sons_hero_bat" />
					</Equipments>
				</NPCCharacter>
			</xsl:if>
		</xsl:copy>
	</xsl:template>
</xsl:stylesheet>
