
param(
    [string]$BannerlordRoot = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$ModDll = ''
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrEmpty($ModDll)) {
    $ModDll = Join-Path $repo 'mods\LivingCharacters\stage\LivingCharacters\bin\Win64_Shipping_Client\LivingCharacters.dll'
}
if (-not (Test-Path $ModDll)) {
    throw "LivingCharacters.dll not found: $ModDll (run mods\LivingCharacters\build.ps1 first)"
}

$gameBin = Join-Path $BannerlordRoot 'bin\Win64_Shipping_Client'
$coopBin = Join-Path $BannerlordRoot 'Modules\Coop\bin\Win64_Shipping_Client'
if (-not (Test-Path (Join-Path $gameBin 'TaleWorlds.CampaignSystem.dll'))) {
    throw "game assemblies not found under $gameBin"
}

$logDir = Join-Path ([System.IO.Path]::GetTempPath()) ('lcguard-selftest-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

$env:LC_LOG_DIR = $logDir

$resolver = [System.ResolveEventHandler] {
    param($sender, $eventArgs)
    $simple = (New-Object System.Reflection.AssemblyName($eventArgs.Name)).Name
    foreach ($dir in @($gameBin, $coopBin)) {
        $candidate = Join-Path $dir ($simple + '.dll')
        if (Test-Path $candidate) {
            return [System.Reflection.Assembly]::LoadFrom($candidate)
        }
    }
    return $null
}
[System.AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)

foreach ($name in @('TaleWorlds.Library', 'TaleWorlds.Core', 'TaleWorlds.ObjectSystem',
                    'TaleWorlds.Localization', 'TaleWorlds.MountAndBlade', 'TaleWorlds.CampaignSystem',
                    'TaleWorlds.CampaignSystem.ViewModelCollection')) {
    $path = Join-Path $gameBin ($name + '.dll')
    if (Test-Path $path) { [void][System.Reflection.Assembly]::LoadFrom($path) }
}

$harmonyPath = Join-Path $coopBin '0Harmony.dll'
if (-not (Test-Path $harmonyPath)) { throw "0Harmony.dll not found: $harmonyPath" }
$harmonyAsm = [System.Reflection.Assembly]::LoadFrom($harmonyPath)
Write-Host ("0Harmony: " + $harmonyPath) -ForegroundColor DarkGray

$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
Write-Host ("assembly: " + $asm.GetName().Name + " " + $asm.GetName().Version) -ForegroundColor DarkGray

$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'

$logType = $asm.GetType('CoopBridge.Log', $true)
$guardLogFile = [string](Join-Path ([string]$logDir) 'LivingCharacters.log')
$logInitArgs = New-Object 'object[]' 3
$logInitArgs[0] = [string]'LC.guard'
$logInitArgs[1] = [string]$guardLogFile
$logInitArgs[2] = $false
$logType.GetMethod('Init', $flags).Invoke($null, $logInitArgs) | Out-Null

$cfgType = $asm.GetType('LivingCharacters.Config', $true)
$cfg = $cfgType.GetField('Current', $flags).GetValue($null)
if ($null -eq $cfg) {
    $cfg = [Activator]::CreateInstance($cfgType, $true)
    $cfgType.GetField('Current', $flags).SetValue($null, $cfg)
}
$cfgType.GetField('Enable', $flags).SetValue($cfg, $true)
$cfgType.GetField('GuardGameTexts', $flags).SetValue($cfg, $true)

$guardType = $asm.GetType('LivingCharacters.GameTextsGuard', $true)
$ok = [bool]$guardType.GetMethod('TryInstall', $flags).Invoke($null, @())
$installed = [bool]$guardType.GetProperty('Installed', $flags).GetValue($null, $null)
$lastError = [string]$guardType.GetField('LastError', $flags).GetValue($null)

$harmonyType = $harmonyAsm.GetType('HarmonyLib.Harmony', $true)
$getAll = $harmonyType.GetMethod('GetAllPatchedMethods', [System.Reflection.BindingFlags]'Static,Public')
$patched = @($getAll.Invoke($null, @()))

$csAsm = [System.AppDomain]::CurrentDomain.GetAssemblies() |
    Where-Object { $_.GetName().Name -eq 'TaleWorlds.CampaignSystem' } | Select-Object -First 1
$campaignType = $csAsm.GetType('TaleWorlds.CampaignSystem.Campaign', $true)
$onDestroy = $campaignType.GetMethod('OnDestroy', $flags)

$hit = $patched | Where-Object { $_ -ne $null -and $_.DeclaringType -eq $campaignType -and $_.Name -eq 'OnDestroy' } |
    Select-Object -First 1

$getInfo = $harmonyType.GetMethod('GetPatchInfo', [System.Reflection.BindingFlags]'Static,Public')

function Get-PatchCounts($method) {
    if ($null -eq $method) { return @(0, 0, @(), 0) }
    $hit = $patched | Where-Object { $_ -ne $null -and $_.DeclaringType -eq $method.DeclaringType -and $_.Name -eq $method.Name } |
        Select-Object -First 1
    if ($null -eq $hit) { return @(0, 0, @(), 0) }
    $info = $getInfo.Invoke($null, [object[]]@([System.Reflection.MethodBase]$hit))
    if ($null -eq $info) { return @(0, 0, @(), 0) }
    return @(@($info.Prefixes).Count, @($info.Postfixes).Count, @($info.Owners), @($info.Finalizers).Count)
}

$onDestroyCounts = Get-PatchCounts $onDestroy
$prefixCount = $onDestroyCounts[0]
$postfixCount = $onDestroyCounts[1]
$owners = $onDestroyCounts[2]

$coreAsm = [System.AppDomain]::CurrentDomain.GetAssemblies() |
    Where-Object { $_.GetName().Name -eq 'TaleWorlds.Core' } | Select-Object -First 1
$gameTextsType = $coreAsm.GetType('TaleWorlds.Core.GameTexts', $true)
$gameType = $coreAsm.GetType('TaleWorlds.Core.Game', $true)
$clearInstance = $gameTextsType.GetMethod('ClearInstance', [System.Reflection.BindingFlags]'Static,Public')
$initialize = $gameTextsType.GetMethod('Initialize', [System.Reflection.BindingFlags]'Static,Public')
$findText = $gameTextsType.GetMethod('FindText', [System.Reflection.BindingFlags]'Static,Public', $null, [Type[]]@([string], [string]), $null)
$gameDestroy = $gameType.GetMethod('Destroy', [System.Reflection.BindingFlags]'Instance,Public')

$clearCounts = Get-PatchCounts $clearInstance
$initCounts = Get-PatchCounts $initialize
$findCounts = Get-PatchCounts $findText
$destroyCounts = Get-PatchCounts $gameDestroy

# MapInfoVM 无参构造会触发 CampaignUIHelper 静态构造，必须预先确认文本健康。
$vmAsm = [System.AppDomain]::CurrentDomain.GetAssemblies() |
    Where-Object { $_.GetName().Name -eq 'TaleWorlds.CampaignSystem.ViewModelCollection' } | Select-Object -First 1
$mapInfoCtor = $null
$mapInfoCounts = @(0, 0, @())
if ($vmAsm -ne $null) {
    $mapInfoType = $vmAsm.GetType('TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapBar.MapInfoVM', $false)
    if ($mapInfoType -ne $null) {
        $mapInfoCtor = $mapInfoType.GetConstructor(
            [System.Reflection.BindingFlags]'Instance,Public', $null, [Type[]]@(), $null)
        $mapInfoCounts = Get-PatchCounts $mapInfoCtor
    }
}

# _gameTextManager 置空后 FindText 必须返回占位文本；CampaignUIHelper 静态构造正是崩溃入口。
$swallowOk = $false
$swallowValue = '<未执行>'
try {
    $mgrField = $gameTextsType.GetField('_gameTextManager', [System.Reflection.BindingFlags]'Static,NonPublic')
    if ($mgrField -ne $null -and $findText -ne $null) {
        $mgrField.SetValue($null, $null)
        $probe = $findText.Invoke($null, [object[]]@([string]'str_party_morale', [string]$null))
        $swallowValue = if ($null -eq $probe) { '<null>' } else { $probe.ToString() }
        $swallowOk = ($null -ne $probe) -and ($swallowValue -eq 'str_party_morale')
    } else {
        $swallowValue = '<字段或方法没找到>'
    }
} catch {
    $swallowValue = '<threw ' + $_.Exception.GetType().Name + '>'
}

# GameTexts 未初始化时预热也只能内部捕获，绝不能向外抛。
$warm = $null
try {
    $warm = [bool]$guardType.GetMethod('WarmupCampaignUIHelper', $flags).Invoke($null, @())
} catch {
    Write-Host ("WarmupCampaignUIHelper threw: " + $_.Exception.GetType().Name) -ForegroundColor Red
    $warm = $null
}

# Game.Current 为 null 必须跳过重建；此分支同时验证字段解析和 null 读取。
$restore = $null
try {
    $restore = [bool]$guardType.GetMethod('RestoreIfNeeded', $flags).Invoke($null, [object[]]@([string]'selftest'))
} catch {
    Write-Host ("RestoreIfNeeded threw: " + $_.Exception.GetType().Name) -ForegroundColor Red
}

Write-Host ""
Write-Host ("TryInstall() -> " + $ok)
Write-Host ("Installed    -> " + $installed + "   LastError='" + $lastError + "'")
Write-Host ("patched methods: " + $patched.Count)
Write-Host ("Campaign.OnDestroy        patched=" + ($prefixCount -ge 1) + "  prefixes=" + $prefixCount + " postfixes=" + $postfixCount)
Write-Host ("GameTexts.ClearInstance   prefixes=" + $clearCounts[0] + "  (拦截清空，必须是 1)")
Write-Host ("GameTexts.Initialize      postfixes=" + $initCounts[1] + "  (取证)")
Write-Host ("GameTexts.FindText        prefixes=" + $findCounts[0] + " finalizers=" + $findCounts[3] + "  (字段空时自愈 + 吞 NRE，各必须是 1)")
Write-Host ("Game.Destroy              prefixes=" + $destroyCounts[0] + " postfixes=" + $destroyCounts[1] + "  (取证)")
Write-Host ("MapInfoVM..ctor           prefixes=" + $mapInfoCounts[0] + "  (崩溃点前最后一道保险)")
Write-Host ("终结器探针（字段置空后查 FindText） -> " + $swallowValue + "  (预期 str_party_morale：NRE 被吞，不抛)")
Write-Host ("owners: " + ($owners -join ', '))
Write-Host ("WarmupCampaignUIHelper() -> " + $(if ($null -eq $warm) { '<threw>' } else { $warm }) + "  (本进程预期 False：GameTexts 未初始化，且不去碰 CampaignUIHelper)")
Write-Host ("RestoreIfNeeded() -> " + $(if ($null -eq $restore) { '<threw>' } else { $restore }) + "  (本进程预期 False：Game.Current 为空，日志应有『跳过重建』)")
Write-Host ""

$pass = $installed -and ($prefixCount -ge 1) -and ($postfixCount -ge 1) `
    -and ($clearCounts[0] -ge 1) -and ($initCounts[1] -ge 1) -and ($findCounts[0] -ge 1) `
    -and ($destroyCounts[0] -ge 1) -and ($destroyCounts[1] -ge 1) `
    -and ($mapInfoCounts[0] -ge 1)
if ($pass) {
    Write-Host "PASS: GameTexts guard installed on Campaign.OnDestroy + ClearInstance/FindText/Initialize/Game.Destroy + MapInfoVM..ctor" -ForegroundColor Green
} else {
    Write-Host "FAIL: guard patches not installed (see log below)" -ForegroundColor Red
}

$logFile = Join-Path $logDir 'LivingCharacters.log'
if (Test-Path $logFile) {
    Write-Host ""
    Write-Host "== LivingCharacters.log ==" -ForegroundColor Cyan
    Get-Content $logFile -Encoding UTF8
}

if (-not $pass) { exit 1 }
exit 0
