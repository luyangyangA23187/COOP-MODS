<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

	<!--
	  Tournament blunt pieces -> weapon descriptions (hidden, for pre-made items).
	  Plus: Rhodok pikeshafts -> the Pike weapon descriptions only
	  (TwoHandedPolearm_Pike + TwoHandedPolearm_Bracing), matching spear_handle_7.
	-->

	<xsl:output omit-xml-declaration="yes"/>

	<!-- Identity transform. -->
	<xsl:template match="@*|node()">
		<xsl:copy>
			<xsl:apply-templates select="@*|node()"/>
		</xsl:copy>
	</xsl:template>

	<!-- 2H War Cleaver blade -> TwoHandedSword -->
	<xsl:template match="/WeaponDescriptions[1]/WeaponDescription[@id='TwoHandedSword']/AvailablePieces[1]">
		<xsl:copy>
			<xsl:copy-of select="@*" />
			<xsl:apply-templates select="node()" />
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_cleaver_blade_blunt</xsl:attribute></xsl:element>
		</xsl:copy>
	</xsl:template>

	<!-- Bandit Greataxe head + Gnarled Long Handle -> TwoHandedAxe -->
	<xsl:template match="/WeaponDescriptions[1]/WeaponDescription[@id='TwoHandedAxe']/AvailablePieces[1]">
		<xsl:copy>
			<xsl:copy-of select="@*" />
			<xsl:apply-templates select="node()" />
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_bandit_axe_head_blunt</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_gnarled_long_handle</xsl:attribute></xsl:element>
			<!-- Rhodok Longbill (cutting): hidden shortbill axehead (handle + ring pommel are native/NavalDLC, already slottable) -->
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_shortbill_axe_head</xsl:attribute></xsl:element>
		</xsl:copy>
	</xsl:template>

	<!-- Rhodok Glaive blade -> TwoHandedPolearm -->
	<xsl:template match="/WeaponDescriptions[1]/WeaponDescription[@id='TwoHandedPolearm']/AvailablePieces[1]">
		<xsl:copy>
			<xsl:copy-of select="@*" />
			<xsl:apply-templates select="node()" />
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_atgeir_head_blunt</xsl:attribute></xsl:element>
			<!-- Highland War Glaive head (2H-only, hidden, pre-made rholand_spear_t4) -->
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_highland_glaive_head</xsl:attribute></xsl:element>
			<!-- Rhodok Sarge Voulge head (hidden, weaker clone, pre-made Rho2_Glaive_polearm_noble) -->
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_sarge_voulge_head</xsl:attribute></xsl:element>
		</xsl:copy>
	</xsl:template>

	<!-- Rhodok Shortbill head -> Mace -->
	<xsl:template match="/WeaponDescriptions[1]/WeaponDescription[@id='Mace']/AvailablePieces[1]">
		<xsl:copy>
			<xsl:copy-of select="@*" />
			<xsl:apply-templates select="node()" />
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_bill_head_blunt</xsl:attribute></xsl:element>
		</xsl:copy>
	</xsl:template>

	<!-- Rhodok pikeshafts -> pike weapon descriptions -->
	<xsl:template match="/WeaponDescriptions[1]/WeaponDescription[@id='TwoHandedPolearm_Pike']/AvailablePieces[1]">
		<xsl:copy>
			<xsl:copy-of select="@*" />
			<xsl:apply-templates select="node()" />
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_5</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_6</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_8</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_13</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_13_2</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_19</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_19_2</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_20</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_21</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_22</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_23</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_24</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_25</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_26</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_27</xsl:attribute></xsl:element>
			<!-- All native polearm guards + pommels, so pikes can take any guard/pommel. -->
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_1</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_2</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_3</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_4</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_5</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_6</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_7</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_8</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_9</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_10</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_11</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_12</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_13</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_14</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_15</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_16</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_17</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_18</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_19</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_20</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_1</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_2</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_3</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_4</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_5</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_6</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_7</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_8</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_9</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_10</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_11</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_12</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_13</xsl:attribute></xsl:element>
		</xsl:copy>
	</xsl:template>

	<xsl:template match="/WeaponDescriptions[1]/WeaponDescription[@id='TwoHandedPolearm_Bracing']/AvailablePieces[1]">
		<xsl:copy>
			<xsl:copy-of select="@*" />
			<xsl:apply-templates select="node()" />
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_5</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_6</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_8</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_13</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_13_2</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_19</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_19_2</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_20</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_21</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_22</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_23</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_24</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_25</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_26</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">rho_spear_handle_27</xsl:attribute></xsl:element>
			<!-- All native polearm guards + pommels, so pikes can take any guard/pommel. -->
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_1</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_2</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_3</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_4</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_5</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_6</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_7</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_8</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_9</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_10</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_11</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_12</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_13</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_14</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_15</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_16</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_17</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_18</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_19</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_guard_20</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_1</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_2</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_3</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_4</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_5</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_6</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_7</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_8</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_9</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_10</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_11</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_12</xsl:attribute></xsl:element>
			<xsl:element name="AvailablePiece"><xsl:attribute name="id">spear_pommel_13</xsl:attribute></xsl:element>
		</xsl:copy>
	</xsl:template>

</xsl:stylesheet>
