param(
    [string]$Workspace = 'D:\File\WorkSpace\dsh-im\coop-mods-workspace',
    [string]$AssetRoot = '',
    [switch]$SkipAssets,
    [switch]$SkipData
)

# 从两个上游模组同步内容到本模组：
#   ModuleTemplate\ModuleData  —— 逻辑层 XML（罗多克原样 + 亚马逊基础包 + 扩张地图包的王国/氏族/定居点）
#   coop-assets\CalradiaKingdomExpansion —— 资产层（双方资产 + 扩张地图 + 距离缓存 + 服务器用精简场景）
# 上游 zip 不存在时先解压到 _scratch\upstream。冲突（同相对路径）一律报错，不静默覆盖。

$ErrorActionPreference = 'Stop'

$modRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$dataRoot = Join-Path $modRoot 'ModuleTemplate\ModuleData'
if (-not $AssetRoot) { $AssetRoot = Join-Path $Workspace 'coop-assets\CalradiaKingdomExpansion' }

$rho = Join-Path $Workspace 'reference\Rise of the Rhodoks'
$upstream = Join-Path $Workspace '_scratch\upstream'
$amz = Join-Path $upstream 'amazon-131\适配1.5.7Amazon_Kingdom1.3.1'
$map = Join-Path $upstream 'campaign-map'

function Ensure-Upstream {
    if ((Test-Path $amz) -and (Test-Path $map)) { return }
    $zipDir = Join-Path $Workspace 'reference\亚马逊'
    if (-not (Test-Path $amz)) {
        Write-Host '解压 适配1.5.7Amazon_Kingdom1.3.1.rar ...'
        & 7z x (Join-Path $zipDir '适配1.5.7Amazon_Kingdom1.3.1.rar') "-o$upstream\amazon-131" -y | Out-Null
    }
    if (-not (Test-Path $map)) {
        Write-Host '解压 亚马逊新定居点AmazonianCampaignMap.zip ...'
        & 7z x (Join-Path $zipDir '亚马逊新定居点AmazonianCampaignMap.zip') "-o$upstream\campaign-map" -y | Out-Null
    }
    if (-not (Test-Path $amz)) { throw "上游基础包解压失败：$amz" }
    if (-not (Test-Path $map)) { throw "上游扩张地图包解压失败：$map" }
}

# 同相对路径冲突检测拷贝：目标已存在且内容不同则抛错。
$script:copied = 0
function Copy-Tree {
    param([string]$Source, [string]$Destination)
    if (-not (Test-Path $Source)) { throw "源目录不存在：$Source" }
    $srcRoot = (Get-Item $Source).FullName
    Get-ChildItem -LiteralPath $srcRoot -Recurse -File | ForEach-Object {
        $rel = $_.FullName.Substring($srcRoot.Length).TrimStart('\')
        $dst = Join-Path $Destination $rel
        if (Test-Path $dst) {
            $a = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
            $b = (Get-FileHash -LiteralPath $dst -Algorithm SHA256).Hash
            if ($a -ne $b) { throw "资产冲突：$rel" }
            return
        }
        $dir = Split-Path $dst -Parent
        if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
        Copy-Item -LiteralPath $_.FullName -Destination $dst -Force
        $script:copied++
    }
}

function Copy-Files {
    param([string]$SourceDir, [string[]]$Names, [string]$DestinationDir)
    if (-not (Test-Path $DestinationDir)) { New-Item -ItemType Directory -Path $DestinationDir -Force | Out-Null }
    foreach ($n in $Names) {
        $s = Join-Path $SourceDir $n
        if (-not (Test-Path $s)) { throw "上游文件不存在：$s" }
        Copy-Item -LiteralPath $s -Destination (Join-Path $DestinationDir $n) -Force
    }
}

# 罗多克 ModuleData：全部原样保留（除语言目录与说明文本）。
$rhoFiles = @(
    'bodyproperties.xml', 'heroes.xml', 'kingdoms.xml', 'lords.xml', 'module_strings.xml',
    'naval_partyTemplates.xml', 'partyTemplates.xml', 'Rhodok_characters.xml',
    'rhodok_education_character_templates.xml', 'rhodok_education_equipment_templates.xml',
    'rhodok_equipment_sets.xml', 'rhodok_service_characters.xml', 'rhodok_service_characters.xslt',
    'rhodok_tournament_characters.xml', 'rho_crafting_pieces.xml', 'rho_crafting_templates.xslt',
    'rho_items.xml', 'rho_mission_ships.xml', 'rho_naval_partyTemplates.xml', 'rho_ship_hulls.xml',
    'rho_ship_upgrade_pieces.xml', 'rho_skill_sets.xml', 'rho_sling_modifiers.xslt',
    'rho_wanderer_strings.xml', 'rho_weapons.xml', 'rho_weapon_descriptions.xslt',
    'settlements.xml', 'spclans.xml', 'spcultures.xml', 'wanderers.xml'
)

# 亚马逊基础包：不含 Amazonian_Settlements / Amazonian_Kingdom / Amazonian_Clans（由扩张包提供）。
$amzFiles = @(
    'Amazonian_Items.xml', 'Amazonian_Equipment.xml', 'Amazonian_Notables.xml',
    'Amazonian_Tournament_Equipment.xml', 'Amazonian_Culture.xml', 'Amazonian_Troops.xml',
    'Amazonian_Lords.xml', 'Amazonian_Heroes.xml', 'Amazonian_Wanderers.xml',
    'Amazonian_PartyTemplates.xml', 'Amazonian_BodyProperties.xml', 'Amazonian_SkillSets.xml',
    'global_strings.xml', 'Amazonian_CustomBattle_Culture.xml', 'Amazonian_CustomBattle_Commanders.xml'
)

Ensure-Upstream

if (-not $SkipData) {
    Write-Host '同步 ModuleData ...'
    if (Test-Path $dataRoot) { Remove-Item -LiteralPath $dataRoot -Recurse -Force }
    New-Item -ItemType Directory -Path $dataRoot -Force | Out-Null

    Copy-Files (Join-Path $rho 'ModuleData') $rhoFiles $dataRoot
    Copy-Files (Join-Path $amz 'ModuleData') $amzFiles $dataRoot
    Copy-Files (Join-Path $map 'ModuleData\Expansion\Common') @('Amazonian_Kingdom.xml', 'Amazonian_Clans.xml') $dataRoot
    Copy-Files (Join-Path $map 'ModuleData\Expansion\NavalDLC') @('Amazonian_Settlements.xml') $dataRoot

    # 语言：只留简体中文与英文；两边同名的 language_data.xml 合并成一条 LanguageData 挂两个文件。
    $cns = Join-Path $dataRoot 'Languages\CNs'
    $en = Join-Path $dataRoot 'Languages\EN'
    New-Item -ItemType Directory -Path $cns -Force | Out-Null
    New-Item -ItemType Directory -Path $en -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $rho 'ModuleData\Languages\CNs\std_Rhodoks-zho-CN.xml') -Destination (Join-Path $cns 'std_Rhodoks-zho-CN.xml') -Force
    Copy-Item -LiteralPath (Join-Path $amz 'ModuleData\Languages\CNS\std_module_strings_xml-cns.xml') -Destination (Join-Path $cns 'std_module_strings_xml-cns.xml') -Force
    Copy-Item -LiteralPath (Join-Path $rho 'ModuleData\Languages\std_Rhodoks.xml') -Destination (Join-Path $en 'std_Rhodoks.xml') -Force
    Copy-Item -LiteralPath (Join-Path $amz 'ModuleData\Languages\EN\std_module_strings_xml-eng.xml') -Destination (Join-Path $en 'std_module_strings_xml-eng.xml') -Force

    $utf8 = New-Object System.Text.UTF8Encoding($true)
    $cnsXml = @'
<?xml version="1.0" encoding="utf-8"?>
<LanguageData id="简体中文" name="简体中文" subtitle_extension="zh-HANS" supported_iso="zh-HANS,zh,zho,chi,zh-cn,zh-sg,chs,cns,zh-hans,zh-hant,zh-tw" under_development="false">
  <LanguageFile xml_path="CNs/std_Rhodoks-zho-CN.xml" />
  <LanguageFile xml_path="CNs/std_module_strings_xml-cns.xml" />
</LanguageData>
'@
    [System.IO.File]::WriteAllText((Join-Path $cns 'language_data.xml'), $cnsXml, $utf8)
    $enXml = @'
<?xml version="1.0" encoding="utf-8"?>
<LanguageData id="English" name="English" subtitle_extension="en-GB" supported_iso="en-GB,en-US,en,eng,en-us,en-gb,en-au,en-bz,en-ca,en-ie,en-jm,en-nz,en-za,en-tt" under_development="false">
  <LanguageFile xml_path="EN/std_Rhodoks.xml" />
  <LanguageFile xml_path="EN/std_module_strings_xml-eng.xml" />
</LanguageData>
'@
    [System.IO.File]::WriteAllText((Join-Path $en 'language_data.xml'), $enXml, $utf8)
    Write-Host ("ModuleData 完成：{0} 个 XML" -f (Get-ChildItem -LiteralPath $dataRoot -Recurse -File).Count)
}

if (-not $SkipAssets) {
    Write-Host '同步资产 ...'
    if (-not (Test-Path $AssetRoot)) { New-Item -ItemType Directory -Path $AssetRoot -Force | Out-Null }

    foreach ($d in @('AssetPackages', 'Assets', 'GUI')) { Copy-Tree (Join-Path $rho $d) (Join-Path $AssetRoot $d) }
    foreach ($d in @('Assets', 'AssetSources', 'GUI', 'RuntimeDataCache')) { Copy-Tree (Join-Path $amz $d) (Join-Path $AssetRoot $d) }

    # 音乐：两个上游都用 Music\soundtrack.xml 且 ModuleIdPrefix 都是 2048，主题 id 1 撞车。
    # 以罗多克工程为底，把亚马逊主题改号后并入；亚马逊的战役 mp3 歌单没有播放器，不带。
    $music = Join-Path $AssetRoot 'Music'
    if (Test-Path $music) { Remove-Item -LiteralPath $music -Recurse -Force }
    New-Item -ItemType Directory -Path $music -Force | Out-Null
    Copy-Tree (Join-Path $rho 'Music\PC') (Join-Path $music 'PC')
    Copy-Tree (Join-Path $amz 'Music\PC') (Join-Path $music 'PC')
    [xml]$sx = Get-Content -LiteralPath (Join-Path $rho 'Music\soundtrack.xml') -Raw
    [xml]$ax = Get-Content -LiteralPath (Join-Path $amz 'Music\soundtrack.xml') -Raw
    $used = @($sx.PsaiProject.Themes.Theme | ForEach-Object { [int]$_.Id })
    $newId = 1
    while ($used -contains $newId) { $newId++ }
    $theme = $sx.ImportNode($ax.PsaiProject.Themes.Theme, $true)
    $theme.Id = $newId.ToString()
    foreach ($seg in $theme.Groups.Group.Segments.Segment) { $seg.ThemeId = $newId.ToString() }
    $sx.PsaiProject.Themes.AppendChild($theme) | Out-Null
    $sw = New-Object System.IO.StringWriter
    $xw = New-Object System.Xml.XmlTextWriter($sw)
    $xw.Formatting = 'Indented'
    $sx.WriteContentTo($xw)
    [System.IO.File]::WriteAllText((Join-Path $music 'soundtrack.xml'), $sw.ToString(), (New-Object System.Text.UTF8Encoding($true)))
    Write-Host ("亚马逊音乐主题并入为 id {0}" -f $newId)

    # 扩张地图：完整场景给客户端；服务器读不动带实体的场景，另生成一份去掉实体的精简场景。
    $mainMap = Join-Path $AssetRoot 'SceneObj\Main_map'
    if (Test-Path $mainMap) { Remove-Item -LiteralPath $mainMap -Recurse -Force }
    Copy-Tree (Join-Path $map 'SceneObj\Main_map') $mainMap

    $sceneText = [System.IO.File]::ReadAllText((Join-Path $mainMap 'scene.xscene'))
    $stripped = [regex]::Replace($sceneText, '(?s)<entities>.*?</entities>', '<entities></entities>')

    function Get-EntityPosition {
        param([string]$Text, [string]$Name)
        $m = [regex]::Match($Text, '<game_entity name="' + [regex]::Escape($Name) + '"[^>]*>\s*<transform position="([^"]+)"')
        if (-not $m.Success) { throw "场景里找不到实体 $Name" }
        return ($m.Groups[1].Value -split ',' | ForEach-Object { [double]$_.Trim() })
    }
    $bMin = Get-EntityPosition $sceneText 'border_min'
    $bMax = Get-EntityPosition $sceneText 'border_max'
    $rect = [regex]::Match($sceneText, '<flora_bounding_rect min="[^"]*" max="([^"]+)"')
    if (-not $rect.Success) { throw '场景里找不到 flora_bounding_rect' }
    $ts = ($rect.Groups[1].Value -split ',' | ForEach-Object { [double]$_.Trim() })
    $extents = @"
{
  "borderMin": [
    $($bMin[0]),
    $($bMin[1])
  ],
  "borderMax": [
    $($bMax[0]),
    $($bMax[1])
  ],
  "borderMaxHeight": $($bMax[2]),
  "terrainSize": [
    $($ts[0]),
    $($ts[1])
  ]
}
"@
    [System.IO.File]::WriteAllText((Join-Path $mainMap 'extents.json'), $extents, (New-Object System.Text.UTF8Encoding($false)))

    $dsMap = Join-Path $AssetRoot 'SceneObj\Main_map_ds'
    if (Test-Path $dsMap) { Remove-Item -LiteralPath $dsMap -Recurse -Force }
    New-Item -ItemType Directory -Path $dsMap -Force | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $dsMap 'scene.xscene'), $stripped, (New-Object System.Text.UTF8Encoding($false)))
    foreach ($f in @('atmosphere.xml', 'terrain.bin', 'navmesh.bin', 'flora.bin', 'flowmap.dds', 'river_triangles.bin', 'extents.json')) {
        Copy-Item -LiteralPath (Join-Path $mainMap $f) -Destination (Join-Path $dsMap $f) -Force
    }

    # 距离缓存按 NavigationType 命名，服务器与客户端都从 ModuleData\DistanceCaches 读。
    $cache = Join-Path $AssetRoot 'ModuleData\DistanceCaches'
    if (Test-Path $cache) { Remove-Item -LiteralPath $cache -Recurse -Force }
    Copy-Tree (Join-Path $map 'ModuleData\DistanceCaches') $cache

    Write-Host ("资产完成：新增 {0} 个文件 -> {1}" -f $script:copied, $AssetRoot)
    Write-Host ("地图范围：borderMin=({0},{1}) borderMax=({2},{3}) maxHeight={4} terrain=({5},{6})" -f $bMin[0], $bMin[1], $bMax[0], $bMax[1], $bMax[2], $ts[0], $ts[1])
}
