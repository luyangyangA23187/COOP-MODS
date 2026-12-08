# LivingCharacters 性格世界种子离线自检。
# 验证旧档算法不变、未同步不冒充、同种子一致、异种子变化、保存恢复稳定、真随机只生成一次。

param(
    [string]$BannerlordRoot = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$ModDll = ''
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrEmpty($ModDll)) {
    $ModDll = Join-Path $repo 'mods\LivingCharacters\bin\Release\LivingCharacters.dll'
}
if (-not (Test-Path $ModDll)) { throw "not found: $ModDll (build LivingCharacters first)" }

$gameBin = Join-Path $BannerlordRoot 'bin\Win64_Shipping_Client'
$resolver = [System.ResolveEventHandler] {
    param($sender, $eventArgs)
    $simple = (New-Object System.Reflection.AssemblyName($eventArgs.Name)).Name
    $candidate = Join-Path $gameBin ($simple + '.dll')
    if (Test-Path $candidate) { return [System.Reflection.Assembly]::LoadFrom($candidate) }
    return $null
}
[System.AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)
foreach ($name in @('TaleWorlds.Library', 'TaleWorlds.Core', 'TaleWorlds.ObjectSystem',
                    'TaleWorlds.Localization', 'TaleWorlds.CampaignSystem')) {
    $path = Join-Path $gameBin ($name + '.dll')
    if (Test-Path $path) { [void][System.Reflection.Assembly]::LoadFrom($path) }
}

$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$state = $asm.GetType('LivingCharacters.PersonalityState', $true)
$traits = $asm.GetType('LivingCharacters.PersonalityTraits', $true)
$calculator = $asm.GetType('LivingCharacters.PersonalityCalculator', $true)
$logType = $asm.GetType('CoopBridge.Log', $true)
$logType.GetMethod('Init', $flags).Invoke($null, [object[]]@([string]'LCSeedSelfTest', [string]'', [bool]$false)) | Out-Null

$reset = $state.GetMethod('ResetSession', $flags)
$begin = $state.GetMethod('BeginNewCampaign', $flags)
$load = $state.GetMethod('LoadServer', $flags)
$applyClient = $state.GetMethod('ApplyClient', $flags)
$snapshot = $state.GetMethod('TrySnapshot', $flags)
$material = $state.GetMethod('Material', $flags)
$ready = $state.GetProperty('Ready', $flags)
$isSeeded = $state.GetProperty('IsSeeded', $flags)
$getIds = $traits.GetMethod('GetIds', $flags)
$jitter = $calculator.GetMethod('Jitter', $flags)
$heroIds = @('lord_1_1', 'lord_2_3', 'lord_3_7', 'lord_4_2', 'lord_5_9',
             'lord_6_4', 'lord_7_1', 'lord_8_5', 'hero_alpha', 'hero_beta',
             'hero_gamma', 'hero_delta', 'hero_epsilon', 'hero_omega')
$failures = 0

function Check([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { Write-Host ("PASS  " + $name + $(if ($detail) { '  ' + $detail } else { '' })) -ForegroundColor Green }
    else { $script:failures++; Write-Host ("FAIL  " + $name + $(if ($detail) { '  ' + $detail } else { '' })) -ForegroundColor Red }
}
function Ready { return [bool]$script:ready.GetValue($null) }
function Material([string]$id) { return [string]$script:material.Invoke($null, @($id)) }
function Ids([string]$id) { return (@($script:getIds.Invoke($null, @($id))) -join ',') }
function Signature {
    $rows = foreach ($id in $script:heroIds) { $id + '=' + (Ids $id) }
    return ($rows -join ';')
}
function LoadWorld([int]$mode, [string]$seed, [int]$version) {
    return [bool]$script:load.Invoke($null, @($mode, $seed, $version))
}
function ApplyWorld([int]$mode, [string]$seed, [int]$version) {
    return [bool]$script:applyClient.Invoke($null, @($mode, $seed, $version))
}
function TakeSnapshot {
    $args = New-Object object[] 3
    $ok = [bool]$script:snapshot.Invoke($null, $args)
    return [string]([int]$ok) + '|' + $args[0] + '|' + $args[1] + '|' + $args[2]
}
function Jitter([string]$key) { return [float]$script:jitter.Invoke($null, @($key)) }

Write-Host '== 1. 旧档保持原算法 ==' -ForegroundColor Cyan
$legacyLoaded = LoadWorld 0 '' 0
$legacySignature = Signature
Check '旧档快照被接受' ($legacyLoaded -and (Ready) -and (-not [bool]$isSeeded.GetValue($null)))
Check 'Legacy 键材料就是原 StringId' ((Material 'lord_1_1') -ceq 'lord_1_1')
Check 'Legacy 自定义特质重复计算稳定' ($legacySignature -ceq (Signature))
Check 'Legacy 抖动仍使用原 StringId' ((Jitter (Material 'lord_1_1')) -eq (Jitter 'lord_1_1'))

Write-Host '== 2. 未同步不冒用旧性格 ==' -ForegroundColor Cyan
$reset.Invoke($null, $null)
Check '换会话后进入 pending' (-not (Ready))
Check 'pending 不提供自定义特质' ([string]::IsNullOrEmpty((Ids 'lord_1_1')))
Check 'pending 键材料为空且抖动为零' (([string]::IsNullOrEmpty((Material 'lord_1_1'))) -and ((Jitter '') -eq 0))

Write-Host '== 3. 种子存档/双端复算 ==' -ForegroundColor Cyan
$seedA = '0123456789abcdef'
$seedB = 'fedcba9876543210'
Check '种子 A 加载成功' (LoadWorld 1 $seedA 1)
$signatureA = Signature
$snapshotA = TakeSnapshot
Check '种子 A 快照字段正确' ($snapshotA -ceq ('1|1|' + $seedA + '|1')) $snapshotA
Check '种子 A 重复计算稳定' ($signatureA -ceq (Signature))
$reset.Invoke($null, $null)
Check '读档恢复种子 A 后逐英雄一致' ((LoadWorld 1 $seedA 1) -and ($signatureA -ceq (Signature)))
$reset.Invoke($null, $null)
Check '客户端采用同一快照后逐英雄一致' ((ApplyWorld 1 $seedA 1) -and ($signatureA -ceq (Signature)))
Check '种子键包含算法版本与世界种子' ((Material 'lord_1_1') -ceq ('LCPS1|' + $seedA + '|lord_1_1'))

Write-Host '== 4. 换世界会变化，恢复世界不变 ==' -ForegroundColor Cyan
Check '种子 B 加载成功' (LoadWorld 1 $seedB 1)
$signatureB = Signature
Check '两个世界种子不会给整批领主同一套特质' ($signatureA -cne $signatureB)
Check '切回种子 A 精确恢复' ((ApplyWorld 1 $seedA 1) -and ($signatureA -ceq (Signature)))
Check '切回旧档精确恢复' ((LoadWorld 0 '' 0) -and ($legacySignature -ceq (Signature)))

Write-Host '== 5. 真随机只在新战役生成 ==' -ForegroundColor Cyan
$begin.Invoke($null, $null)
$newSnapshot1 = TakeSnapshot
$newSignature1 = Signature
$begin.Invoke($null, $null)
$newSnapshot2 = TakeSnapshot
Check '两次新战役生成不同的非零 64 位种子' (($newSnapshot1 -cne $newSnapshot2) -and ($newSnapshot1 -match '^1\|1\|[0-9a-f]{16}\|1$') -and ($newSnapshot2 -match '^1\|1\|[0-9a-f]{16}\|1$')) ($newSnapshot1 + ' / ' + $newSnapshot2)
$parts1 = $newSnapshot1.Split('|')
$reset.Invoke($null, $null)
Check '随机世界读档后仍逐英雄一致' ((LoadWorld ([int]$parts1[1]) $parts1[2] ([int]$parts1[3])) -and ($newSignature1 -ceq (Signature)))

Write-Host '== 6. 坏数据明确拒绝 ==' -ForegroundColor Cyan
$badZero = LoadWorld 1 '0000000000000000' 1
$zeroPending = -not (Ready)
$badVersion = LoadWorld 1 $seedA 99
$versionPending = -not (Ready)
$badMode = ApplyWorld 7 $seedA 1
Check '零种子被拒绝且保持 pending' ((-not $badZero) -and $zeroPending)
Check '未知算法版本被拒绝且保持 pending' ((-not $badVersion) -and $versionPending)
Check '未知模式被拒绝且保持 pending' ((-not $badMode) -and (-not (Ready)))
Check '坏数据后可恢复旧档' ((LoadWorld 0 '' 0) -and ($legacySignature -ceq (Signature)))

Write-Host '== 7. 存档和生命周期接线 ==' -ForegroundColor Cyan
$behaviorFile = Join-Path $repo 'mods\LivingCharacters\Server\LivingCharactersBehavior.cs'
$subModuleFile = Join-Path $repo 'mods\LivingCharacters\SubModule.cs'
$bootstrapFile = Join-Path $repo 'mods\LivingCharacters\Server\ServerBootstrap.cs'
$behaviorText = [System.IO.File]::ReadAllText($behaviorFile)
$subModuleText = [System.IO.File]::ReadAllText($subModuleFile)
$bootstrapText = [System.IO.File]::ReadAllText($bootstrapFile)
$keysOk = ($behaviorText.Contains('LC_PersonalityMode') -and $behaviorText.Contains('LC_PersonalitySeed') -and $behaviorText.Contains('LC_PersonalityVersion'))
Check '三个小字段进入 SyncData' $keysOk
Check '只有新战役事件生成种子' ($behaviorText.Contains('PersonalityState.BeginNewCampaign()'))
Check '双端每次 GameStart/ResetSession 清世界状态' ([regex]::Matches($subModuleText, 'PersonalityState\.ResetSession\(\)').Count -ge 2)
Check '服务端 AI 等世界状态就绪后再装' ($bootstrapText.Contains('if (!PersonalityState.Ready)'))

if ($failures -eq 0) {
    Write-Host 'selftest-lcseed OK: 旧档兼容、世界随机、双端复算与存档恢复全部通过。' -ForegroundColor Green
    exit 0
}
Write-Host ("selftest-lcseed FAIL: " + $failures + ' 项失败') -ForegroundColor Red
exit 1
