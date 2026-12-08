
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
$nativeBin = Join-Path $BannerlordRoot 'Modules\Native\bin\Win64_Shipping_Client'
$coopBin = Join-Path $BannerlordRoot 'Modules\Coop\bin\Win64_Shipping_Client'
if (-not (Test-Path (Join-Path $gameBin 'TaleWorlds.Engine.GauntletUI.dll'))) {
    throw "game UI assemblies not found under $gameBin"
}

$logDir = Join-Path ([System.IO.Path]::GetTempPath()) ('lcsection-selftest-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$env:LC_LOG_DIR = $logDir

$resolver = [System.ResolveEventHandler] {
    param($sender, $eventArgs)
    $simple = (New-Object System.Reflection.AssemblyName($eventArgs.Name)).Name
    foreach ($dir in @($gameBin, $nativeBin, $coopBin)) {
        $candidate = Join-Path $dir ($simple + '.dll')
        if (Test-Path $candidate) {
            return [System.Reflection.Assembly]::LoadFrom($candidate)
        }
    }
    return $null
}
[System.AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)

$loadOrder = @(
    'TaleWorlds.Library', 'TaleWorlds.Core', 'TaleWorlds.ObjectSystem', 'TaleWorlds.Localization',
    'TaleWorlds.MountAndBlade', 'TaleWorlds.InputSystem', 'TaleWorlds.TwoDimension',
    'TaleWorlds.ScreenSystem', 'TaleWorlds.GauntletUI', 'TaleWorlds.GauntletUI.Data',
    'TaleWorlds.Engine.GauntletUI', 'TaleWorlds.MountAndBlade.GauntletUI',
    'TaleWorlds.MountAndBlade.GauntletUI.Widgets',
    'TaleWorlds.CampaignSystem',
    'TaleWorlds.CampaignSystem.ViewModelCollection', 'TaleWorlds.Core.ViewModelCollection'
)
foreach ($name in $loadOrder) {
    $path = Join-Path $gameBin ($name + '.dll')
    if (Test-Path $path) {
        try { [void][System.Reflection.Assembly]::LoadFrom($path) }
        catch { Write-Host ("skip " + $name + ": " + $_.Exception.Message) -ForegroundColor DarkYellow }
    }
}

$harmonyPath = Join-Path $coopBin '0Harmony.dll'
if (-not (Test-Path $harmonyPath)) { throw "0Harmony.dll not found: $harmonyPath" }
$harmonyAsm = [System.Reflection.Assembly]::LoadFrom($harmonyPath)
Write-Host ("0Harmony: " + $harmonyPath) -ForegroundColor DarkGray

$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
Write-Host ("assembly: " + $asm.GetName().Name + " " + $asm.GetName().Version) -ForegroundColor DarkGray

$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'

$bridgeLog = $asm.GetType('CoopBridge.Log', $true)
$bridgePaths = $asm.GetType('CoopBridge.Paths', $true)
$logPath = [string]$bridgePaths.GetMethod('LogFile', $flags).Invoke($null, [object[]]@([string]'LivingCharacters.log', [string]'LC'))
$bridgeLog.GetMethod('Init', $flags).Invoke($null, [object[]]@([string]'LC', $logPath, [bool]$false)) | Out-Null

$cfgType = $asm.GetType('LivingCharacters.Config', $true)
$cfg = $cfgType.GetField('Current', $flags).GetValue($null)
if ($null -eq $cfg) {
    $cfg = [Activator]::CreateInstance($cfgType, $true)
    $cfgType.GetField('Current', $flags).SetValue($null, $cfg)
}
$cfgType.GetField('Enable', $flags).SetValue($cfg, $true)
$cfgType.GetField('EncyclopediaSection', $flags).SetValue($cfg, $true)
$cfgType.GetField('EncyclopediaEvents', $flags).SetValue($cfg, $true)

$sectionType = $asm.GetType('LivingCharacters.EncyclopediaSectionPatch', $true)
$ok = [bool]$sectionType.GetMethod('TryInstall', $flags).Invoke($null, @())
$installed = [bool]$sectionType.GetProperty('Installed', $flags).GetValue($null, $null)
$lastError = [string]$sectionType.GetField('LastError', $flags).GetValue($null)

$harmonyType = $harmonyAsm.GetType('HarmonyLib.Harmony', $true)
$getAll = $harmonyType.GetMethod('GetAllPatchedMethods', [System.Reflection.BindingFlags]'Static,Public')
$patched = @($getAll.Invoke($null, @()))

$engineAsm = [System.AppDomain]::CurrentDomain.GetAssemblies() |
    Where-Object { $_.GetName().Name -eq 'TaleWorlds.Engine.GauntletUI' } | Select-Object -First 1
$layerType = $engineAsm.GetType('TaleWorlds.Engine.GauntletUI.GauntletLayer', $true)
$loadMovieAux = $layerType.GetMethod('LoadMovieAux', [System.Reflection.BindingFlags]'Instance,NonPublic')

$vmAsm = [System.AppDomain]::CurrentDomain.GetAssemblies() |
    Where-Object { $_.GetName().Name -eq 'TaleWorlds.CampaignSystem.ViewModelCollection' } | Select-Object -First 1
$heroPageType = $vmAsm.GetType('TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Pages.EncyclopediaHeroPageVM', $true)
$refresh = $heroPageType.GetMethod('Refresh', [System.Reflection.BindingFlags]'Instance,Public')

$getInfo = $harmonyType.GetMethod('GetPatchInfo', [System.Reflection.BindingFlags]'Static,Public')
function Get-PatchCounts($method) {
    if ($null -eq $method) { return @(0, 0, @()) }
    $hit = $patched | Where-Object { $_ -ne $null -and $_.DeclaringType -eq $method.DeclaringType -and $_.Name -eq $method.Name } |
        Select-Object -First 1
    if ($null -eq $hit) { return @(0, 0, @()) }
    $info = $getInfo.Invoke($null, [object[]]@([System.Reflection.MethodBase]$hit))
    if ($null -eq $info) { return @(0, 0, @()) }
    return @(@($info.Prefixes).Count, @($info.Postfixes).Count, @($info.Owners))
}

$loadCounts = Get-PatchCounts $loadMovieAux
$refreshCounts = Get-PatchCounts $refresh

$rendererType = $asm.GetType('CoopUiExtender.SectionRenderer', $false)
$extenderType = $asm.GetType('CoopUiExtender.CoopUiExtender', $false)
$themeOk = $false
$themeError = '<no SectionRenderer>'
$sectionCount = -1
if ($null -ne $rendererType) {
    $themeOk = [bool]$rendererType.GetMethod('ValidateTheme', $flags).Invoke($null, @())
    $themeError = [string]$rendererType.GetField('LastError', $flags).GetValue($null)
}
if ($null -ne $extenderType) {
    $specsField = $extenderType.GetField('Specs', $flags)
    if ($null -ne $specsField) { $sectionCount = @($specsField.GetValue($null)).Count }
}

$sig = '<not found>'
if ($null -ne $loadMovieAux) {
    $ps = @($loadMovieAux.GetParameters() | ForEach-Object { $_.ParameterType.Name + ' ' + $_.Name })
    $sig = $loadMovieAux.ReturnType.Name + ' LoadMovieAux(' + ($ps -join ', ') + ')'
}

Write-Host ""
Write-Host ("TryInstall() -> " + $ok)
Write-Host ("Installed    -> " + $installed + "   LastError='" + $lastError + "'")
Write-Host ("LoadMovieAux -> " + $sig)
Write-Host ("  prefixes=" + $loadCounts[0] + " postfixes=" + $loadCounts[1] + " owners=" + ($loadCounts[2] -join ', '))
Write-Host ("HeroPageVM.Refresh prefixes=" + $refreshCounts[0] + " postfixes=" + $refreshCounts[1] + " owners=" + ($refreshCounts[2] -join ', ') + "  (新架构不再挂这里，仅观察)")
Write-Host ("原版分区控件可解析 -> " + $themeOk + "   LastError='" + $themeError + "'")
Write-Host ("已登记分区数 -> " + $sectionCount + "（期望 >= 1：人格倾向；「近期事件」走原版列表，不登记分区）")

# 无战役时 Hero.Find 失败必须回退服务端原文，不能抛出或显示乱码。
$eventTextOk = $false
$eventTextDetail = '<no HeroEventText>'
$textType = $asm.GetType('LivingCharacters.HeroEventText', $false)
if ($null -ne $textType) {
    $format = $textType.GetMethod('Format', $flags)
    $plainLine = [string]$format.Invoke($null, [object[]]@('· 暂无相关事件'))
    $fallbackLine = [string]$format.Invoke($null, [object[]]@('@1|released|npc_a|npc_b|||Wusur of the Jawwal 释放了 Hashan。'))
    $eventTextOk = ($plainLine -eq '· 暂无相关事件') -and ($fallbackLine -eq '· Wusur of the Jawwal 释放了 Hashan。')
    $eventTextDetail = "plain='" + $plainLine + "'  fallback='" + $fallbackLine + "'"
}
Write-Host ("事件文本解析 -> " + $eventTextOk + "   " + $eventTextDetail)

$historyInstalled = $false
$historyError = '<no EncyclopediaHistoryPatch>'
try {
    $histType = $asm.GetType('LivingCharacters.EncyclopediaHistoryPatch', $false)
    if ($null -ne $histType) {
        $historyInstalled = [bool]$histType.GetMethod('TryInstall', $flags).Invoke($null, @())
        $historyError = [string]$histType.GetField('LastError', $flags).GetValue($null)
        if ($historyInstalled -and $null -ne $refresh) {
            # 安装后必须重新取补丁清单，旧快照不含新补丁。
            $patched = @($getAll.Invoke($null, @()))
            if ((Get-PatchCounts $refresh)[1] -lt 1) { $historyInstalled = $false }
        }
    }
} catch {
    $historyError = $_.Exception.Message
}
$refreshPostfixes = (Get-PatchCounts $refresh)[1]
Write-Host ("原版 History 注入 -> " + $historyInstalled + "   LastError='" + $historyError + "'   (HeroPageVM.Refresh postfixes=" + $refreshPostfixes + ")")

# 原版 GetReasonForEnmity 仅含被杀/被侮辱；记忆积怨必须走该补丁的第三来源。
$enmityOk = $false
$enmityDetail = '<no EnmityDialoguePatch>'
try {
    $enmityType = $asm.GetType('LivingCharacters.EnmityDialoguePatch', $false)
    if ($null -ne $enmityType) {
        $enmityOk = [bool]$enmityType.GetMethod('TryInstall', $flags).Invoke($null, @())
        $enmityDetail = [string]$enmityType.GetField('LastError', $flags).GetValue($null)
        $csAsm = [System.AppDomain]::CurrentDomain.GetAssemblies() |
            Where-Object { $_.GetName().Name -eq 'TaleWorlds.CampaignSystem' } | Select-Object -First 1
        if ($null -ne $csAsm) {
            $talkType = $csAsm.GetType('TaleWorlds.CampaignSystem.CampaignBehaviors.LordConversationsCampaignBehavior', $false)
            if ($null -ne $talkType) {
                $enmityMethod = $talkType.GetMethod('GetReasonForEnmity',
                    [System.Reflection.BindingFlags]'Instance,Public')
                if ($null -ne $enmityMethod) {
                    $patched = @($getAll.Invoke($null, @()))
                    $enmityOk = $enmityOk -and ((Get-PatchCounts $enmityMethod)[1] -ge 1)
                    $enmityDetail = $enmityDetail + "  postfixes=" + (Get-PatchCounts $enmityMethod)[1]
                }
            }
        }
    }
} catch {
    $enmityDetail = $_.Exception.Message
}
Write-Host ("恩怨对话注入 -> " + $enmityOk + "   " + $enmityDetail)

Write-Host ""

$pass = $installed -and ($loadCounts[1] -ge 1) -and $themeOk -and ($sectionCount -ge 1) -and $eventTextOk -and $historyInstalled -and $enmityOk
if ($pass) {
    Write-Host "PASS: UI 扩展层已装到 LoadMovieAux，原版分区控件可解析，人格倾向分区已登记，事件文本解析/兜底正常，原版 History 注入已挂，恩怨对话已挂（改外观/洗点在 MultipleFix，见 selftest-multiplefix.ps1）" -ForegroundColor Green
} else {
    Write-Host "FAIL: UI 扩展层没装好（看下面的日志）" -ForegroundColor Red
}

$logFile = Join-Path $logDir 'LivingCharacters.log'
if (Test-Path $logFile) {
    Write-Host ""
    Write-Host "== LivingCharacters.log ==" -ForegroundColor Cyan
    Get-Content $logFile -Encoding UTF8
}

if (-not $pass) { exit 1 }
exit 0
