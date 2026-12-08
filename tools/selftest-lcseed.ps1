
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
# 会话重建统一走 Session.OnReset 注册的 OnSessionReset，GameStart 与 ResetSession 共用同一个回调。
$resetWired = [regex]::Matches($subModuleText, 'Session\.OnReset\("livingCharacters", OnSessionReset\)').Count -ge 1 `
    -and [regex]::Matches($subModuleText, 'PersonalityState\.ResetSession\(\)').Count -ge 1
Check '双端每次 GameStart/ResetSession 清世界状态' $resetWired
Check '服务端 AI 等世界状态就绪后再装' ($bootstrapText.Contains('if (!PersonalityState.Ready)'))
Check '人格驱动和第三方介入都接入会话 Reset' ($subModuleText.Contains('PersonalityDrivePatch.ResetSession()') -and $subModuleText.Contains('ThirdPartyIntervention.ResetSession()'))
Check '记忆引用与内存都绑定 campaignId' ($behaviorText.Contains('IsSameCampaign(_lastMemRefCampaignId, campaignId)') -and $behaviorText.Contains('else if (IsSameCampaign(_memoryCampaignId, campaignId))'))

Write-Host '== 8. 记忆 campaignId / 空库 / 裁剪 ==' -ForegroundColor Cyan
$behaviorType = $asm.GetType('LivingCharacters.LivingCharactersBehavior', $true)
$sameCampaign = $behaviorType.GetMethod('IsSameCampaign', $flags)
Check 'campaignId 相同才允许保留/沿用' ([bool]$sameCampaign.Invoke($null, @('A', 'A')) `
    -and (-not [bool]$sameCampaign.Invoke($null, @('A', 'B'))) `
    -and (-not [bool]$sameCampaign.Invoke($null, @($null, $null))))

$archiveType = $asm.GetType('LivingCharacters.MemoryArchive', $true)
$archiveSave = $archiveType.GetMethod('TrySave', $flags)
$archiveLoad = $archiveType.GetMethod('TryLoad', $flags)
$oldStoreDir = [Environment]::GetEnvironmentVariable('LC_STORE_DIR')
$tempStore = Join-Path ([System.IO.Path]::GetTempPath()) ('lc-store-selftest-' + [guid]::NewGuid().ToString('N'))
try {
    [Environment]::SetEnvironmentVariable('LC_STORE_DIR', $tempStore)
    $emptyToken = [string]$archiveSave.Invoke($null, [object[]]@('campaign-empty', '', 0))
    $emptyArgs = [object[]]@($emptyToken, $null, $null)
    $emptyOk = [bool]$archiveLoad.Invoke($null, $emptyArgs)
    Check '空记忆库写入后可按摘要读回空正文' ($emptyOk -and $emptyArgs[1] -ceq '') ([string]$emptyArgs[2])

    $payload = "observer|subject|raid|-0.5|1|12.5|summary||`n"
    $token = [string]$archiveSave.Invoke($null, [object[]]@('campaign-nonempty', $payload, 1))
    $loadArgs = [object[]]@($token, $null, $null)
    $loaded = [bool]$archiveLoad.Invoke($null, $loadArgs)
    Check '非空记忆库往返保持逐字一致' ($loaded -and $loadArgs[1] -ceq $payload) ([string]$loadArgs[2])
} finally {
    [Environment]::SetEnvironmentVariable('LC_STORE_DIR', $oldStoreDir)
    if (Test-Path $tempStore) { Remove-Item -LiteralPath $tempStore -Recurse -Force }
}

$storeType = $asm.GetType('LivingCharacters.MemoryStore', $true)
$store = $storeType.GetField('Instance', $flags).GetValue($null)
$import = $storeType.GetMethod('Import', $flags)
$rows = New-Object System.Text.StringBuilder
for ($i = 0; $i -lt 100; $i++) {
    $strength = ($i / 1000).ToString('0.000', [System.Globalization.CultureInfo]::InvariantCulture)
    [void]$rows.Append("observer|subject|kind_$i|$strength|1|$i|summary||`n")
}
$import.Invoke($store, @($rows.ToString()))
$records = $storeType.GetField('_records', $flags).GetValue($store)
$strengths = @($records.Values | ForEach-Object { $_.Strength })
$minStrength = [float]($strengths | Measure-Object -Minimum).Minimum
Check '同 pair 100 条正确裁到 48 条' ($records.Count -eq 48)
Check '裁剪保留最强 48 条而不是隔项跳过' ([math]::Abs($minStrength - 0.052) -lt 0.0002) ("min=$minStrength")
$storeType.GetMethod('Clear', $flags).Invoke($store, $null)

if ($failures -eq 0) {
    Write-Host 'selftest-lcseed OK: 旧档兼容、世界随机、双端复算与存档恢复全部通过。' -ForegroundColor Green
    exit 0
}
Write-Host ("selftest-lcseed FAIL: " + $failures + ' 项失败') -ForegroundColor Red
exit 1
