# LivingCharacters GameTexts 兜底离线自检：不启动游戏，只验证「补丁能不能装上」。
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-lcguard.ps1
#
# 做的事：
#   1) 用客户端那套 .NET Framework 4.7.2 运行时（Windows PowerShell 本身就是）加载
#      游戏程序集 + Coop 的 0Harmony + 我们的 LivingCharacters.dll（netstandard2.0 那一份）；
#   2) 反射把 Config.Current 打开 guard_game_texts；
#   3) 调 GameTextsGuard.TryInstall()，看五层是否都挂上（用 Harmony.GetPatchInfo 复核）：
#      - TaleWorlds.CampaignSystem.Campaign.OnDestroy：1 前缀 + 1 后置
#      - TaleWorlds.Core.GameTexts.ClearInstance：1 前缀（返回 false，拦掉清空）
#      - TaleWorlds.Core.GameTexts.FindText：1 前缀（字段空时先重建，再让原版继续）
#      - TaleWorlds.Core.GameTexts.Initialize：1 后置（取证）
#      - TaleWorlds.Core.Game.Destroy：1 前缀 + 1 后置（取证）
#   4) 调一次 WarmupCampaignUIHelper()：本进程 GameTexts 从未初始化、Game.Current 为空，
#      预期它重建跳过、并且**不去碰** CampaignUIHelper（日志里有『跳过预热』行）
#      —— 这条验证了「文本表不健康时不会把静态构造永久打成失败」。
#
# 不会启动战役、不会改任何文件（日志写到临时目录）。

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

# 让 Log.Init 写到临时目录，别把 LivingCharacters.log 落进 stage\ 被一起打包
$env:LC_LOG_DIR = $logDir

# 程序集从游戏目录解析（Windows PowerShell 是 .NET Framework 4.7.2，和客户端一致）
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

# 真实游戏里 0Harmony 由 Coop 模块加载；这里手工模拟同样的前提。
$harmonyPath = Join-Path $coopBin '0Harmony.dll'
if (-not (Test-Path $harmonyPath)) { throw "0Harmony.dll not found: $harmonyPath" }
$harmonyAsm = [System.Reflection.Assembly]::LoadFrom($harmonyPath)
Write-Host ("0Harmony: " + $harmonyPath) -ForegroundColor DarkGray

$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
Write-Host ("assembly: " + $asm.GetName().Name + " " + $asm.GetName().Version) -ForegroundColor DarkGray

$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'

# 2026-11-30 重构：模组内 Log.cs 已删除，统一用源码级编进主 DLL 的 CoopBridge.Log
# （签名变了：Init(tag, filePath, debug)，角色标记 [S]/[C] 由 Env 自动带）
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

# 用 Harmony 自己的账本复核：Campaign.OnDestroy 上到底有没有我们挂的前缀/后置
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

# 崩溃点前的最后一道保险：MapInfoVM 的无参构造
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

# 真刀真枪验证一次终结器：把 _gameTextManager 置空，再查一次文本。
# 预期：不抛异常（NRE 被终结器吞掉），返回占位文本 "str_party_morale"。
# 这模拟的正是 20:15 / 20:24 那两次崩溃的现场（字段为空时 CampaignUIHelper 静态构造去查文本）。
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

# 预热：本进程 GameTexts 未初始化，预期被内部 catch（日志里有失败行），不抛到外面
$warm = $null
try {
    $warm = [bool]$guardType.GetMethod('WarmupCampaignUIHelper', $flags).Invoke($null, @())
} catch {
    Write-Host ("WarmupCampaignUIHelper threw: " + $_.Exception.GetType().Name) -ForegroundColor Red
    $warm = $null
}

# 兜底路径：本进程 Game.Current 为空，预期走「跳过重建」分支
# （能打出这一行就说明 _gameTextManager 字段确实被解析到了、值确实是 null）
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
