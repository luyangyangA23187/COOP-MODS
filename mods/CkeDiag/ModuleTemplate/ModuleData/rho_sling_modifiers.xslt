<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

	<!--
	  Give slings + sling bullets an ItemModifierGroup so they spawn with quality prefixes
	  (Cracked / Fine / Masterwork / Legendary ...) like bows, arrows and javelins, instead of
	  always rolling default stats. Matched by weapon class, so this one transform covers the
	  native slings (sling_wool / sling_braided / sling_reinforced), the native bullets
	  (sling_stoneammo / sling_chiseledammo / sling_leadammo) AND the Rhodok rho_sling_braided.
	    Sling launcher (weapon_class="Sling")      -> "bow" group  (damage / accuracy / speed)
	    Sling bullets  (weapon_class="SlingStone") -> "bolt" group (stack / damage; mundane ammo)
	-->

	<xsl:output omit-xml-declaration="yes"/>

	<!-- Identity transform: copy everything unchanged by default. -->
	<xsl:template match="@*|node()">
		<xsl:copy>
			<xsl:apply-templates select="@*|node()"/>
		</xsl:copy>
	</xsl:template>

	<!-- Sling launchers -> bow modifier group. -->
	<xsl:template match="Weapon[@weapon_class='Sling']">
		<xsl:copy>
			<xsl:apply-templates select="@*"/>
			<xsl:attribute name="modifier_group">bow</xsl:attribute>
			<xsl:apply-templates select="node()"/>
		</xsl:copy>
	</xsl:template>

	<!-- Sling bullets (ammo) -> bolt modifier group. -->
	<xsl:template match="Weapon[@weapon_class='SlingStone']">
		<xsl:copy>
			<xsl:apply-templates select="@*"/>
			<xsl:attribute name="modifier_group">bolt</xsl:attribute>
			<xsl:apply-templates select="node()"/>
		</xsl:copy>
	</xsl:template>

</xsl:stylesheet>
