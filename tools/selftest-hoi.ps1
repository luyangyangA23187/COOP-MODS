
param(
    [string]$BannerlordRoot = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$ModDll = ''
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrEmpty($ModDll)) {
    $ModDll = Join-Path $repo 'mods\HOI\stage\HOI\bin\Win64_Shipping_Client\HOI.dll'
}
if (-not (Test-Path -LiteralPath $ModDll)) {
    throw "HOI.dll not found: $ModDll (run mods\HOI\build.ps1 first)"
}

$stageRoot = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $ModDll))
$gameBin = Join-Path $BannerlordRoot 'bin\Win64_Shipping_Client'
if (-not (Test-Path (Join-Path $gameBin 'TaleWorlds.CampaignSystem.dll'))) {
    throw "game assemblies not found under $gameBin"
}

$logDir = Join-Path ([System.IO.Path]::GetTempPath()) ('hoi-selftest-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$env:HOI_LOG_DIR = $logDir
$env:HOI_SKIP_SCALE = '1'

$failures = New-Object System.Collections.Generic.List[string]
function Check([bool]$ok, [string]$name, [string]$detail) {
    if ($ok) {
        Write-Host ("PASS  " + $name) -ForegroundColor Green
    } else {
        Write-Host ("FAIL  " + $name + "  " + $detail) -ForegroundColor Red
        $failures.Add($name + " | " + $detail)
    }
}

function Get-WavData([string]$path) {
    $b = [System.IO.File]::ReadAllBytes($path)
    $idx = 12
    while (($idx + 8) -le $b.Length) {
        $id = [System.Text.Encoding]::ASCII.GetString($b, $idx, 4)
        $size = [System.BitConverter]::ToInt32($b, $idx + 4)
        if ($id -eq 'data') {
            return @{ Offset = $idx + 8; Length = $size }
        }
        $idx += 8 + $size
    }
    return $null
}

$resolver = [System.ResolveEventHandler] {
    param($sender, $eventArgs)
    $simple = (New-Object System.Reflection.AssemblyName($eventArgs.Name)).Name
    $candidate = Join-Path $gameBin ($simple + '.dll')
    if (Test-Path $candidate) {
        return [System.Reflection.Assembly]::LoadFrom($candidate)
    }
    return $null
}
[System.AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)

foreach ($name in @('TaleWorlds.Library', 'TaleWorlds.DotNet', 'TaleWorlds.Core',
                    'TaleWorlds.Engine', 'TaleWorlds.ObjectSystem', 'TaleWorlds.Localization',
                    'TaleWorlds.MountAndBlade', 'TaleWorlds.CampaignSystem')) {
    [void][System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin ($name + '.dll')))
}

$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
Write-Host ("assembly: " + $asm.GetName().Name + " " + $asm.GetName().Version) -ForegroundColor DarkGray
$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'

$subType = $asm.GetType('HOI.HOISubModule', $true)
Check ($null -ne $subType) "HOI.HOISubModule type" "missing"

$subXmlPath = Join-Path $stageRoot 'SubModule.xml'
Check (Test-Path -LiteralPath $subXmlPath) "SubModule.xml exists" $subXmlPath
if (Test-Path -LiteralPath $subXmlPath) {
    [xml]$subXml = Get-Content -LiteralPath $subXmlPath -Raw -Encoding UTF8
    $moduleId = $subXml.Module.Id.value
    $moduleVersion = $subXml.Module.Version.value
    Check ($moduleId -eq 'HOI') "SubModule Id = HOI" ("got '" + $moduleId + "'")
    $csproj = [xml](Get-Content -LiteralPath (Join-Path $repo 'mods\HOI\HOI.csproj') -Raw -Encoding UTF8)
    $csprojVersion = $csproj.Project.PropertyGroup.Version
    Check ($moduleVersion -eq ('v' + $csprojVersion)) "SubModule version matches csproj" ("xml=" + $moduleVersion + " csproj=" + $csprojVersion)
}

$msXmlPath = Join-Path $stageRoot 'ModuleData\module_sounds.xml'
Check (Test-Path -LiteralPath $msXmlPath) "module_sounds.xml exists" $msXmlPath
$soundNode = $null
$wavPath = $null
if (Test-Path -LiteralPath $msXmlPath) {
    [xml]$msXml = Get-Content -LiteralPath $msXmlPath -Raw -Encoding UTF8
    $soundNode = $msXml.base.module_sounds.module_sound | Where-Object { $_.name -eq 'hoi/declare_war' } | Select-Object -First 1
    Check ($null -ne $soundNode) "module_sound hoi/declare_war declared" ""
    if ($null -ne $soundNode) {
        Check ($soundNode.sound_category -eq 'ui') "sound_category = ui" ("got '" + $soundNode.sound_category + "'")
        Check ($soundNode.is_2d -eq 'true') "is_2d = true" ("got '" + $soundNode.is_2d + "'")
        $wavPath = Join-Path $stageRoot ('ModuleSounds\' + $soundNode.path)
        Check (Test-Path -LiteralPath $wavPath) "sound file exists" $wavPath
    }
}

# project.mbproj 必须列出音效 XML，否则引擎不加载。
$mbprojPath = Join-Path $stageRoot 'ModuleData\project.mbproj'
Check (Test-Path -LiteralPath $mbprojPath) "project.mbproj exists" $mbprojPath
if (Test-Path -LiteralPath $mbprojPath) {
    [xml]$mbproj = Get-Content -LiteralPath $mbprojPath -Raw -Encoding UTF8
    $soundFile = $mbproj.base.file | Where-Object { $_.type -eq 'module_sound' } | Select-Object -First 1
    Check ($null -ne $soundFile) "project.mbproj lists a module_sound file" "no <file type='module_sound'>"
    if ($null -ne $soundFile) {
        Check ($soundFile.name -eq 'ModuleData/module_sounds.xml') "project.mbproj points at ModuleData/module_sounds.xml" ("got '" + $soundFile.name + "'")
    }
}

if ($null -ne $wavPath -and (Test-Path -LiteralPath $wavPath)) {
    $bytes = [System.IO.File]::ReadAllBytes($wavPath)
    $isRiff = ([System.Text.Encoding]::ASCII.GetString($bytes, 0, 4) -eq 'RIFF') -and
              ([System.Text.Encoding]::ASCII.GetString($bytes, 8, 4) -eq 'WAVE')
    Check $isRiff "wav RIFF/WAVE header" "not a RIFF WAVE file"

    $channels = 0
    $rate = 0
    $bits = 0
    $idx = 12
    $fmtIdx = -1
    $dataSize = 0
    while (($idx + 8) -le $bytes.Length) {
        $chunkId = [System.Text.Encoding]::ASCII.GetString($bytes, $idx, 4)
        $chunkSize = [System.BitConverter]::ToUInt32($bytes, $idx + 4)
        if ($chunkId -eq 'fmt ') { $fmtIdx = $idx; }
        if ($chunkId -eq 'data') { $dataSize = $chunkSize; break }
        $idx += 8 + $chunkSize
    }
    Check ($fmtIdx -ge 0) "wav fmt chunk" "missing"
    if ($fmtIdx -ge 0) {
        $channels = [System.BitConverter]::ToUInt16($bytes, $fmtIdx + 10)
        $rate = [System.BitConverter]::ToUInt32($bytes, $fmtIdx + 12)
        $bits = [System.BitConverter]::ToUInt16($bytes, $fmtIdx + 22)
    }
    Check ($channels -eq 2) "wav channels = 2" ("got " + $channels)
    Check ($rate -eq 44100) "wav sample rate = 44100" ("got " + $rate)
    Check ($bits -eq 16) "wav bits = 16" ("got " + $bits)

    $duration = 0.0
    if (($dataSize -gt 0) -and ($rate -gt 0) -and ($channels -gt 0) -and ($bits -gt 0)) {
        $duration = $dataSize / ($rate * $channels * ($bits / 8.0))
    }
    Check (($duration -gt 5.0) -and ($duration -lt 6.0)) "wav duration ~5.5s" ("got " + $duration + "s")
}

$sourcePath = Join-Path $stageRoot 'ModuleSounds\declare_war_source.wav'
Check (Test-Path -LiteralPath $sourcePath) "unscaled source wav exists" $sourcePath
if (Test-Path -LiteralPath $sourcePath) {
    try {
        $scaledPath = Join-Path $logDir 'scaled_50.wav'
        $wavType = $asm.GetType('HOI.WavVolume', $true)
        $callArgs = [object[]]@([string]$sourcePath, [string]$scaledPath, [float]0.5, [string]$null)
        $scaledOk = $wavType.GetMethod('Apply', $flags).Invoke($null, $callArgs)
        Check ($scaledOk -eq $true) "WavVolume.Apply(50%)" ([string]$callArgs[3])

        $srcData = Get-WavData $sourcePath
        $scaledData = Get-WavData $scaledPath
        $srcPeak = 0
        $scaledPeak = 0
        $srcBytes = [System.IO.File]::ReadAllBytes($sourcePath)
        $scaledBytes = [System.IO.File]::ReadAllBytes($scaledPath)
        for ($i = 0; $i -lt $srcData.Length; $i += 2) {
            $a = [math]::Abs([int][System.BitConverter]::ToInt16($srcBytes, $srcData.Offset + $i))
            if ($a -gt $srcPeak) { $srcPeak = $a }
        }
        for ($i = 0; $i -lt $scaledData.Length; $i += 2) {
            $a = [math]::Abs([int][System.BitConverter]::ToInt16($scaledBytes, $scaledData.Offset + $i))
            if ($a -gt $scaledPeak) { $scaledPeak = $a }
        }
        $ratio = if ($srcPeak -gt 0) { $scaledPeak / $srcPeak } else { 0 }
        Check (($ratio -gt 0.45) -and ($ratio -lt 0.55)) "scaled peak ~= 50%" ("ratio=" + [math]::Round($ratio, 3))
    } catch {
        Check $false "WavVolume.Apply(50%)" ($_.Exception.Message + " @ " + $_.ScriptStackTrace)
    }
}

$cfgType = $asm.GetType('HOI.HoiConfig', $true)
$oldCoop = $env:COOP_DATA_DIR
$oldOverride = $env:COOPDATA_DIR
try {
    $coopDir = Join-Path $logDir 'CoopData-manager'
    $overrideDir = Join-Path $logDir 'CoopData-override'
    New-Item -ItemType Directory -Force -Path $coopDir, $overrideDir | Out-Null
    $coopJson = '{"hoi":{"war_sound_enabled":false,"war_sound_volume":35}}'
    $overrideJson = '{"hoi":{"war_sound_enabled":true,"war_sound_volume":65}}'
    [System.IO.File]::WriteAllText((Join-Path $coopDir 'mod-config.json'), $coopJson, (New-Object System.Text.UTF8Encoding($false)))
    [System.IO.File]::WriteAllText((Join-Path $overrideDir 'mod-config.json'), $overrideJson, (New-Object System.Text.UTF8Encoding($false)))

    $env:COOP_DATA_DIR = $coopDir
    $env:COOPDATA_DIR = $null
    $cfgObj = $cfgType.GetMethod('Load', $flags).Invoke($null, [object[]]@())
    $cfgEnabled = $cfgType.GetField('WarSoundEnabled', $flags).GetValue($cfgObj)
    $cfgVolume = $cfgType.GetField('WarSoundVolume', $flags).GetValue($cfgObj)
    Check (($cfgEnabled -eq $false) -and ($cfgVolume -eq 35)) "HoiConfig reads manager COOP_DATA_DIR" ("enabled=" + $cfgEnabled + " volume=" + $cfgVolume)

    $env:COOPDATA_DIR = $overrideDir
    $cfgObj = $cfgType.GetMethod('Load', $flags).Invoke($null, [object[]]@())
    $cfgEnabled = $cfgType.GetField('WarSoundEnabled', $flags).GetValue($cfgObj)
    $cfgVolume = $cfgType.GetField('WarSoundVolume', $flags).GetValue($cfgObj)
    Check (($cfgEnabled -eq $true) -and ($cfgVolume -eq 65)) "COOPDATA_DIR overrides COOP_DATA_DIR" ("enabled=" + $cfgEnabled + " volume=" + $cfgVolume)
} catch {
    Check $false "HoiConfig shared path compatibility" $_.Exception.Message
} finally {
    $env:COOP_DATA_DIR = $oldCoop
    $env:COOPDATA_DIR = $oldOverride
}
$parseVolume = $cfgType.GetMethod('ParseVolume', $flags)
Check ([int]$parseVolume.Invoke($null, @('0.5', 70)) -eq 50) "legacy fractional volume remains supported" ""
Check ([int]$parseVolume.Invoke($null, @('150', 70)) -eq 100) "volume clamped to 100" ""
$configSource = Get-Content -Raw -Encoding UTF8 (Join-Path $repo 'mods\HOI\HoiConfig.cs')
Check ($configSource -notmatch 'CandidateJsonPaths|ApplyJsonValues|Regex') "HOI private JSON parser removed" ""

# SoundEvent ownership: every created event is either retained for delayed release or released immediately.
$warSoundSource = Get-Content -Raw -Encoding UTF8 (Join-Path $repo 'mods\HOI\WarSound.cs')
Check ($warSoundSource -match 'PlayOwnedSound\(created' -and $warSoundSource -match 'PlayOwnedSound\(external' -and
    $warSoundSource -match 'finally' -and $warSoundSource -match 'if \(!retained\)' -and
    $warSoundSource -match 'ReleaseSound\(soundEvent\)' -and $warSoundSource -match 'PlayingSounds\.Add') `
    "created sound success/failure release ownership" ""
Check ($warSoundSource -match 'ReleaseFinishedSounds\(\);' -and $warSoundSource -match 'ReleaseAllSounds\(\);') `
    "sound tick and Stop release paths" ""

$kingdomType = [System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin 'TaleWorlds.CampaignSystem.dll')).GetType('TaleWorlds.CampaignSystem.Kingdom', $true)
$ifactionType = [System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin 'TaleWorlds.CampaignSystem.dll')).GetType('TaleWorlds.CampaignSystem.IFaction', $true)
$engineAsm = [System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin 'TaleWorlds.Engine.dll'))
$soundEventType = $engineAsm.GetType('TaleWorlds.Engine.SoundEvent', $true)
$mbAsm = [System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin 'TaleWorlds.MountAndBlade.dll'))
$coreAsm = [System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin 'TaleWorlds.Core.dll'))

Check ($null -ne $kingdomType.GetProperty('All', [System.Reflection.BindingFlags]'Static,Public')) "Kingdom.All" "missing"
Check ($null -ne $kingdomType.GetMethod('IsAtWarWith', [Type[]]@($ifactionType))) "Kingdom.IsAtWarWith(IFaction)" "missing"
Check ($null -ne $soundEventType.GetMethod('GetEventIdFromString', [Type[]]@([string]))) "SoundEvent.GetEventIdFromString(string)" "missing"
Check ($null -ne $soundEventType.GetMethod('PlaySound2D', [Type[]]@([int]))) "SoundEvent.PlaySound2D(int)" "missing"
Check ($null -ne $mbAsm.GetType('TaleWorlds.MountAndBlade.Mission', $true).GetProperty('Current', [System.Reflection.BindingFlags]'Static,Public')) "Mission.Current" "missing"
Check ($null -ne $coreAsm.GetType('TaleWorlds.Core.GameStateManager', $true).GetProperty('Current', [System.Reflection.BindingFlags]'Static,Public')) "GameStateManager.Current" "missing"
Check ($null -ne $mbAsm.GetType('TaleWorlds.MountAndBlade.GameNetwork', $true).GetProperty('IsDedicatedServer', [System.Reflection.BindingFlags]'Static,Public')) "GameNetwork.IsDedicatedServer" "missing"

$watcherType = $asm.GetType('HOI.WarWatcher', $true)
$isOnMap = $watcherType.GetMethod('IsOnMap', $flags).Invoke($null, [object[]]@())
Check ($isOnMap -eq $false) "IsOnMap() false without campaign" ("got " + $isOnMap)
try {
    $watcherType.GetMethod('Start', $flags).Invoke($null, [object[]]@()) | Out-Null
    $watcherType.GetMethod('Tick', $flags).Invoke($null, [object[]]@()) | Out-Null
    $watcherType.GetMethod('Stop', $flags).Invoke($null, [object[]]@()) | Out-Null
    Check $true "WarWatcher Start/Tick/Stop no campaign" ""
} catch {
    Check $false "WarWatcher Start/Tick/Stop no campaign" $_.Exception.Message
}

try {
    $warPairType = $asm.GetType('HOI.WarPair', $true)
    $stringIdField = $kingdomType.GetField('<StringId>k__BackingField', [System.Reflection.BindingFlags]'Instance,NonPublic')
    if ($null -eq $stringIdField) {
        $stringIdField = $kingdomType.BaseType.GetField('<StringId>k__BackingField', [System.Reflection.BindingFlags]'Instance,NonPublic')
    }
    $fakeA = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($kingdomType)
    $fakeB = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($kingdomType)
    $stringIdField.SetValue($fakeA, 'kingdom_a')
    $stringIdField.SetValue($fakeB, 'kingdom_b')
    $ctor = $warPairType.GetConstructor([Type[]]@($kingdomType, $kingdomType))
    $pair = $ctor.Invoke([object[]]@($fakeA, $fakeB))

    $hashType = [System.Collections.Generic.HashSet``1].MakeGenericType([Type[]]@($warPairType))
    $empty = [Activator]::CreateInstance($hashType)
    $current = [Activator]::CreateInstance($hashType)
    [void]$current.Add($pair)

    $find = $watcherType.GetMethod('FindNewPairs', $flags)
    $added = $find.Invoke($null, [object[]]@($empty, $current))
    $again = $find.Invoke($null, [object[]]@($current, $current))
    Check (($added.Count -eq 1) -and ($again.Count -eq 0)) "WarPair diff (1 new, 0 duplicate)" ("added=" + $added.Count + " again=" + $again.Count)
} catch {
    Check $false "WarPair diff" ($_.Exception.Message + " @ " + $_.ScriptStackTrace)
}

try {
    $sub = [Activator]::CreateInstance($subType, $true)
    $subType.GetMethod('OnSubModuleLoad', $flags).Invoke($sub, [object[]]@()) | Out-Null
    Check $true "OnSubModuleLoad no throw" ""
} catch {
    Check $false "OnSubModuleLoad no throw" $_.Exception.Message
}

Write-Host ""
$logFile = Join-Path $logDir 'hoi.log'
if (Test-Path $logFile) {
    Write-Host "== hoi.log ==" -ForegroundColor Cyan
    Get-Content $logFile -Encoding UTF8
}

Write-Host ""
if ($failures.Count -eq 0) {
    Write-Host "ALL CHECKS PASSED" -ForegroundColor Green
    exit 0
} else {
    Write-Host ("FAILED: " + $failures.Count + " check(s)") -ForegroundColor Red
    foreach ($f in $failures) { Write-Host ("  - " + $f) -ForegroundColor Red }
    exit 1
}
