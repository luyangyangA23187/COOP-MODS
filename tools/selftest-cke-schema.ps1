<#
.SYNOPSIS
用游戏自带 XmlSchemas 校验 CalradiaKingdomExpansion 的 ModuleData，并核对 XSLT 可编译性与关键 ID 完整性。
.PARAMETER ModuleDir
模块根目录（含 SubModule.xml 与 ModuleData）。
.PARAMETER GameRoot
游戏根目录，用来找 XmlSchemas。
#>
[CmdletBinding()]
param(
    [string]$ModuleDir = '',
    [string]$GameRoot  = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord'
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($ModuleDir)) {
    $ModuleDir = Join-Path (Split-Path -Parent $PSScriptRoot) 'mods/CalradiaKingdomExpansion/ModuleTemplate'
}
$xsdDir = Join-Path $GameRoot 'XmlSchemas'
$subModule = Join-Path $ModuleDir 'SubModule.xml'
$mdDir = Join-Path $ModuleDir 'ModuleData'
if (-not (Test-Path -LiteralPath $subModule)) { throw "找不到 $subModule" }
if (-not (Test-Path -LiteralPath $xsdDir)) { throw "找不到 $xsdDir" }

$map = [regex]::Matches([IO.File]::ReadAllText($subModule), '<XmlName\s+id="([^"]+)"\s+path="([^"]+)"')
if ($map.Count -eq 0) { throw 'SubModule.xml 里没有 XmlName' }

$script:errors = New-Object 'System.Collections.Generic.List[string]'
$handler = [System.Xml.Schema.ValidationEventHandler]{
    param($sender, $e)
    $line = 0
    if ($e.Exception -ne $null) { $line = $e.Exception.LineNumber }
    $script:errors.Add(('L{0,-5} {1}' -f $line, $e.Message))
}

function Test-XsltCompile {
    param([string]$Path)
    $xsl = New-Object System.Xml.Xsl.XslCompiledTransform
    $xsl.Load($Path)
}

$total = 0
$xsltCount = 0
$failed = 0
foreach ($m in $map) {
    $schemaId = $m.Groups[1].Value
    $rel = $m.Groups[2].Value
    $xmlPath = Join-Path $mdDir ($rel + '.xml')
    $xsltPath = Join-Path $mdDir ($rel + '.xslt')

    if (-not (Test-Path -LiteralPath $xmlPath)) {
        if (Test-Path -LiteralPath $xsltPath) {
            try {
                Test-XsltCompile $xsltPath
                $xsltCount++
                Write-Host ("xslt  {0,-32} {1}" -f $schemaId, $rel) -ForegroundColor Cyan
            } catch {
                $failed++
                Write-Host ("FAIL  {0,-32} {1}.xslt  ({2})" -f $schemaId, $rel, $_.Exception.Message) -ForegroundColor Red
            }
            continue
        }
        $failed++
        Write-Host ("MISS  {0,-32} {1}" -f $schemaId, $rel) -ForegroundColor Red
        continue
    }

    $xsdPath = Join-Path $xsdDir ($schemaId + '.xsd')
    if (-not (Test-Path -LiteralPath $xsdPath)) { Write-Host ("NOXSD {0,-32} {1}" -f $schemaId, $rel) -ForegroundColor Yellow; continue }

    $total++
    $script:errors.Clear()
    $settings = New-Object System.Xml.XmlReaderSettings
    $settings.ValidationType = [System.Xml.ValidationType]::Schema
    $settings.ValidationFlags = [System.Xml.Schema.XmlSchemaValidationFlags]::ReportValidationWarnings
    $settings.DtdProcessing = [System.Xml.DtdProcessing]::Ignore
    $ss = New-Object System.Xml.Schema.XmlSchemaSet
    [void]$ss.Add($null, $xsdPath)
    $settings.Schemas = $ss
    [void]$settings.add_ValidationEventHandler($handler)

    try {
        $reader = [System.Xml.XmlReader]::Create($xmlPath, $settings)
        try { while ($reader.Read()) { } } finally { $reader.Close() }
    } catch {
        $script:errors.Add('FATAL ' + $_.Exception.Message)
    }

    $uniq = $script:errors | Select-Object -Unique
    if ($uniq.Count -eq 0) {
        Write-Host ("ok    {0,-32} {1}" -f $schemaId, $rel) -ForegroundColor Green
    } else {
        $failed++
        Write-Host ("FAIL  {0,-32} {1}  ({2} 条)" -f $schemaId, $rel, $uniq.Count) -ForegroundColor Red
        $uniq | Select-Object -First 5 | ForEach-Object { Write-Host ('        ' + $_) }
    }

    # 若存在同路径 .xslt（例如空壳 XML 挂 XSLT），同时校验该 XSLT 可正常编译。
    if (Test-Path -LiteralPath $xsltPath) {
        try {
            Test-XsltCompile $xsltPath
            $xsltCount++
            Write-Host ("xslt+ {0,-32} {1}.xslt" -f $schemaId, $rel) -ForegroundColor Cyan
        } catch {
            $failed++
            Write-Host ("FAIL  {0,-32} {1}.xslt  ({2})" -f $schemaId, $rel, $_.Exception.Message) -ForegroundColor Red
        }
    }
}

# 核对创角、自定义战斗与原版兵种扩展的关键 id
$allText = (Get-ChildItem -LiteralPath $mdDir -Include '*.xml','*.xslt' -File -Recurse | ForEach-Object { [IO.File]::ReadAllText($_.FullName) }) -join "`n"
$requiredIds = @(
    'player_char_creation_show_rhodok',
    'player_char_creation_show_amazonian',
    'mother_char_creation_none_rhodok',
    'father_char_creation_none_rhodok',
    'mother_char_creation_none_amazonian',
    'father_char_creation_none_amazonian',
    'player_char_creation_rhodok_guard_m',
    'player_char_creation_rhodok_smith_m',
    'player_char_creation_amazonian_1_m',
    'commander_25',
    'amazonian_noble_1_1',
    'rhodok_veteran_spearman',
    'rhodok_crossbowman',
    'rhodok_knight',
    'rhodok_heavy_ship',
    'amazonian_veteran_servant_infantry',
    'amazonian_bowwoman',
    'amazonian_veteran_servant_horseman',
    'amazonian_horsearcher_trained',
    'FLSQQ',
    'DGYZF',
    'HYYYD',
    'yddcjj',
    '20250430220301614_CharacterObject_5409',
    '20250421201508806_CharacterObject_3744',
    '20250422211644088_CharacterObject_3756',
    'tdTroop_VHDrhca0002at',
    'tdTroop_V3oR0va0000kj',
    '20250508224343647_CharacterObject_2963'
)
foreach ($rid in $requiredIds) {
    if ($allText -notmatch ('id="' + [regex]::Escape($rid) + '"')) {
        $failed++
        Write-Host ("MISS-ID {0}" -f $rid) -ForegroundColor Red
    }
}

Write-Host ''
Write-Host ('校验 XML {0} 份 + XSLT {1} 份 + 关键 ID {2} 项，失败 {3} 项' -f $total, $xsltCount, $requiredIds.Count, $failed)
if ($failed -gt 0) { exit 1 }
