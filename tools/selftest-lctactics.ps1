# LivingCharacters 离线自检：不启动游戏，验证「闸门挂得上、规则算得对、DLL 不越界」。
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-lctactics.ps1
#
# 做的事：
#   1) 用客户端那套 .NET Framework 运行时加载游戏程序集 + Coop 的 0Harmony + LivingCharacters.dll；
#   2) 检查 DLL 没有引用 HarmonyLib / 0Harmony / Common / CoopSync / protobuf / GameInterface；
#   3) 反射构造 Config，塞进 SubModule.Cfg，调 ScoreGate.Install()；
#   4) 用 Harmony 的 GetAllPatchedMethods 确认 PartyThinkParams.AddBehaviorScore 上真的挂上了；
#   5) 造一个未初始化的假 MobileParty + 真 PartyThinkParams，直接调 AddBehaviorScore，
#      确认 prefix 用 ref 真的把分改了（这是「in 参数能不能改」的唯一实证）；
#   6) 用真实 Army / MobileParty / Settlement 对象验证：普通行军军团不算威胁，围城/劫掠才算；
#   7) 逐条跑 TacticalRules 的四条规则（追击 / 谨慎 / 就近守城 / 围城不绕过）和边界；
#   8) 校验模块配置键与管理器 schema、读写清单一致；
#   9) 打印 LivingCharacters.log。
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

$logDir = Join-Path ([System.IO.Path]::GetTempPath()) ('lc-tactics-selftest-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$env:LC_LOG_DIR = $logDir

$resolver = [System.ResolveEventHandler] {
    param($sender, $eventArgs)
    $simple = (New-Object System.Reflection.AssemblyName($eventArgs.Name)).Name
    foreach ($dir in @($gameBin, $coopBin)) {
        $candidate = Join-Path $dir ($simple + '.dll')
        if (Test-Path $candidate) { return [System.Reflection.Assembly]::LoadFrom($candidate) }
    }
    return $null
}
[System.AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)

foreach ($name in @('TaleWorlds.Library', 'TaleWorlds.Core', 'TaleWorlds.ObjectSystem',
                    'TaleWorlds.Localization', 'TaleWorlds.MountAndBlade', 'TaleWorlds.CampaignSystem')) {
    [void][System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin ($name + '.dll')))
}

$harmonyPath = Join-Path $coopBin '0Harmony.dll'
if (-not (Test-Path $harmonyPath)) { throw "0Harmony.dll not found: $harmonyPath" }
[void][System.Reflection.Assembly]::LoadFrom($harmonyPath)

$gameInterfacePath = Join-Path $coopBin 'GameInterface.dll'
if (Test-Path $gameInterfacePath) {
    try { [void][System.Reflection.Assembly]::LoadFrom($gameInterfacePath) } catch { }
}

$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$campaign = [System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin 'TaleWorlds.CampaignSystem.dll'))

$failures = 0
function Check([string]$name, [bool]$ok, [string]$detail) {
    if ($ok) {
        Write-Host ("PASS  " + $name + $(if ($detail) { '  ' + $detail } else { '' })) -ForegroundColor Green
    } else {
        $script:failures++
        Write-Host ("FAIL  " + $name + $(if ($detail) { '  ' + $detail } else { '' })) -ForegroundColor Red
    }
}

Write-Host ("assembly: " + $asm.GetName().Name + ' ' + $asm.GetName().Version) -ForegroundColor DarkGray

# ── 1) 引用面：不许引用 Coop / Harmony / 同步信封 ──────────────────
$banned = @('HarmonyLib', '0Harmony', 'Common', 'CoopSync', 'protobuf-net', 'GameInterface')
$refs = @($asm.GetReferencedAssemblies() | ForEach-Object { $_.Name })
$bad = @($refs | Where-Object { $banned -contains $_ })
Check ('DLL 引用面干净（' + ($refs -join ',') + '）') ($bad.Count -eq 0) ($(if ($bad.Count -gt 0) { '越界: ' + ($bad -join ',') } else { '' }))

# ── 2) 初始化日志 + 配置 ─────────────────────────────────────────
$logFile = Join-Path $logDir 'LivingCharacters.log'
$logType = $asm.GetType('CoopBridge.Log', $true)
$logType.GetMethod('Init', $flags).Invoke($null, [object[]]@([string]'LivingCharacters', [string]$logFile, [bool]$true)) | Out-Null

$cfgType = $asm.GetType('LivingCharacters.TacticsConfig', $true)
$cfg = [Activator]::CreateInstance($cfgType, $true)
function SetCfg([string]$field, $value) {
    $cfgType.GetField($field, $flags).SetValue($cfg, $value)
}
SetCfg 'Enable' $true
SetCfg 'NoChaseFaster' $true
SetCfg 'ChaseSpeedMargin' ([float]0.05)
SetCfg 'ChasePenalty' ([float]0.25)
SetCfg 'Caution' ([float]1.0)
SetCfg 'CautionMinMult' ([float]0.1)
SetCfg 'DefendNearby' $true
SetCfg 'DefendNearbyBoost' ([float]0.6)
SetCfg 'SiegeNoBypass' $true
SetCfg 'BypassRatio' ([float]0.75)
SetCfg 'BypassPenalty' ([float]0.3)

$cfgType.GetField('Current', $flags).SetValue($null, $cfg)

$gateType = $asm.GetType('LivingCharacters.ScoreGate', $true)
$gateType.GetProperty('TestBypassSideCheck', $flags).SetValue($null, $true)

# ── 3) 装补丁 ───────────────────────────────────────────────────
$installed = [bool]$gateType.GetMethod('Install', $flags).Invoke($null, [object[]]@())
Check 'ScoreGate.Install() = true' $installed ([string]$gateType.GetField('LastError', $flags).GetValue($null))

# ── 4) 目标方法上确实挂着我们的 prefix ───────────────────────────
$thinkType = $campaign.GetType('TaleWorlds.CampaignSystem.PartyThinkParams', $true)
$target = $thinkType.GetMethod('AddBehaviorScore', $flags)
$harmonyAsm = $null
foreach ($a in [System.AppDomain]::CurrentDomain.GetAssemblies()) {
    if ($a.GetName().Name -eq '0Harmony') { $harmonyAsm = $a; break }
}
$harmonyType = $harmonyAsm.GetType('HarmonyLib.Harmony', $true)
$allPatched = $harmonyType.GetMethod('GetAllPatchedMethods', [System.Reflection.BindingFlags]'Static,Public,NonPublic').Invoke($null, [object[]]@())
$isPatched = $false
foreach ($m in $allPatched) { if ($m -eq $target) { $isPatched = $true; break } }
Check 'PartyThinkParams.AddBehaviorScore 已打补丁' $isPatched

$patchInfo = $harmonyType.GetMethod('GetPatchInfo', [System.Reflection.BindingFlags]'Static,Public,NonPublic').Invoke($null, [object[]]@($target))
$prefixOwner = ''
$prefixMethod = ''
if ($null -ne $patchInfo -and $null -ne $patchInfo.Prefixes -and $patchInfo.Prefixes.Count -gt 0) {
    $prefixOwner = [string]$patchInfo.Prefixes[0].owner
    $prefixMethod = [string]$patchInfo.Prefixes[0].PatchMethod.Name
}
Check ('prefix 归属 = ' + $prefixOwner + '/' + $prefixMethod) (($prefixOwner -eq 'LivingCharacters.TacticalScoreGate') -and ($prefixMethod -eq 'Prefix'))

# prefix 的参数形状：第一个是 ref ValueTuple<AIBehaviorData,float>，第二个是 PartyThinkParams
$prefixInfo = $gateType.GetMethod('Prefix', $flags)
$params = @($prefixInfo.GetParameters())
$elemName = ''
if ($params[1].ParameterType.IsByRef) { $elemName = $params[1].ParameterType.GetElementType().Name }
$firstIsParams = ($params[0].ParameterType.FullName -eq $thinkType.FullName)
$secondIsByRefTuple = ($params[1].ParameterType.IsByRef -and $elemName.StartsWith('ValueTuple'))
Check ('prefix 参数形状（PartyThinkParams + ref ' + $elemName + '）') ($firstIsParams -and $secondIsByRefTuple)

# ── 5) 端到端：假队伍 + 真 PartyThinkParams，确认分数真被改 ────────
$partyType = $campaign.GetType('TaleWorlds.CampaignSystem.Party.MobileParty', $true)
$dataType = $campaign.GetType('TaleWorlds.CampaignSystem.AIBehaviorData', $true)
$aiBehaviorType = $campaign.GetType('TaleWorlds.CampaignSystem.Party.AiBehavior', $true)
$navType = $campaign.GetType('TaleWorlds.CampaignSystem.Party.MobileParty+NavigationType', $true)
if ($null -eq $navType) { $navType = $campaign.GetType('TaleWorlds.CampaignSystem.Party.MobileParty+NavigationType', $false) }

$fakeSelf = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($partyType)
$fakeTarget = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($partyType)
$speedField = $partyType.GetField('_lastCalculatedSpeed', $flags)
if ($null -ne $speedField) {
    $speedField.SetValue($fakeSelf, [float]3.0)
    $speedField.SetValue($fakeTarget, [float]10.0)
}

$think = [Activator]::CreateInstance($thinkType, [object[]]@([object]$fakeSelf))
$data = [Activator]::CreateInstance($dataType)
$dataType.GetField('Party', $flags).SetValue($data, $fakeTarget)
$dataType.GetField('AiBehavior', $flags).SetValue($data, [Enum]::Parse($aiBehaviorType, 'GoAroundParty'))
if ($null -ne $navType) {
    $dataType.GetField('NavigationType', $flags).SetValue($data, [Enum]::Parse($navType, 'Default'))
}
else {
    $dataType.GetField('NavigationType', $flags).SetValue($data, [Activator]::CreateInstance($dataType.GetField('NavigationType', $flags).FieldType))
}

$addMethod = $thinkType.GetMethod('AddBehaviorScore', $flags)
$tupleType = $addMethod.GetParameters()[0].ParameterType.GetElementType()
$tuple = [Activator]::CreateInstance($tupleType, [object[]]@([object]$data, [float]5.0))
$addMethod.Invoke($think, [object[]]@([object]$tuple))

$scores = $thinkType.GetProperty('AIBehaviorScores', $flags).GetValue($think)
$gotScore = [float]-1
if ($null -ne $scores -and $scores.Count -gt 0) { $gotScore = [float]$scores[0].Item2 }
Check ('端到端改分 5.00 -> ' + $gotScore.ToString('0.###') + '（期望 1.25）') ([math]::Abs($gotScore - 1.25) -lt 0.001)

# ── 6) 军团目标：普通行军不算攻击威胁，围城 / 劫掠才算 ───────────
$armyType = $campaign.GetType('TaleWorlds.CampaignSystem.Army', $true)
$armyKindType = $campaign.GetType('TaleWorlds.CampaignSystem.Army+ArmyTypes', $true)
$settlementType = $campaign.GetType('TaleWorlds.CampaignSystem.Settlements.Settlement', $true)
$fakeArmy = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($armyType)
$fakeSettlement = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($settlementType)
# 这些对象未走原版构造函数，直接填纯数据字段，避免属性 setter 触碰未初始化的 Campaign。
$partyType.GetField('_army', $flags).SetValue($fakeSelf, $fakeArmy)
$armyType.GetField('<LeaderParty>k__BackingField', $flags).SetValue($fakeArmy, $fakeSelf)
$armyType.GetField('_aiBehaviorObject', $flags).SetValue($fakeArmy, $fakeSettlement)
$armyKindField = $armyType.GetField('<ArmyType>k__BackingField', $flags)
$targetOf = $asm.GetType('LivingCharacters.Situation', $true).GetMethod('TargetOf', $flags)

$armyKindField.SetValue($fakeArmy, [Enum]::Parse($armyKindType, 'Patrolling'))
$patrollingTarget = $targetOf.Invoke($null, [object[]]@($fakeSelf))
Check '普通行军军团的聚落目标不算威胁' ($null -eq $patrollingTarget) ''

$armyKindField.SetValue($fakeArmy, [Enum]::Parse($armyKindType, 'Besieger'))
$besiegerTarget = $targetOf.Invoke($null, [object[]]@($fakeSelf))
Check '围城军团的聚落目标算威胁' ([object]::ReferenceEquals($fakeSettlement, $besiegerTarget)) ''

$armyKindField.SetValue($fakeArmy, [Enum]::Parse($armyKindType, 'Raider'))
$raiderTarget = $targetOf.Invoke($null, [object[]]@($fakeSelf))
Check '劫掠军团的聚落目标算威胁' ([object]::ReferenceEquals($fakeSettlement, $raiderTarget)) ''

# ── 7) 四条规则逐条跑 ───────────────────────────────────────────
$factsType = $asm.GetType('LivingCharacters.TacticalFacts', $true)
$rulesType = $asm.GetType('LivingCharacters.TacticalRules', $true)
$evaluate = $rulesType.GetMethod('Evaluate', $flags)

function NewFacts([string]$behavior, [hashtable]$fields) {
    $f = [Activator]::CreateInstance($factsType)
    $factsType.GetField('Behavior', $flags).SetValue($f, [Enum]::Parse($aiBehaviorType, $behavior))
    foreach ($k in $fields.Keys) { $factsType.GetField($k, $flags).SetValue($f, $fields[$k]) }
    return $f
}
function EvalMult($facts) {
    $outcome = $evaluate.Invoke($null, [object[]]@($facts, [object]$cfg))
    return [float]$outcome.GetType().GetField('Mult', $flags).GetValue($outcome)
}
function CheckMult([string]$name, [double]$expected, $facts) {
    $m = EvalMult $facts
    Check ($name + ' => ' + $m.ToString('0.####')) ([math]::Abs($m - $expected) -lt 0.001) ('期望 ' + $expected)
}

CheckMult '追击更快的部队' 0.25 (NewFacts 'GoAroundParty' @{ TargetIsParty = $true; OurSpeed = [float]3; TheirSpeed = [float]10 })
CheckMult '追慢的部队不罚' 1.0 (NewFacts 'GoAroundParty' @{ TargetIsParty = $true; OurSpeed = [float]10; TheirSpeed = [float]3 })
CheckMult '兵力悬殊的围城' 0.1 (NewFacts 'BesiegeSettlement' @{ TargetIsSettlement = $true; OurStrength = [float]100; EnemyStrength = [float]1000 })
CheckMult '兵力占优的围城' 1.0 (NewFacts 'BesiegeSettlement' @{ TargetIsSettlement = $true; OurStrength = [float]2000; EnemyStrength = [float]100 })
CheckMult '被威胁聚落的巡逻' 1.6 (NewFacts 'PatrolAroundPoint' @{ TargetIsSettlement = $true; TargetIsOwnFaction = $true; ThreatLevel = [float]1 })
CheckMult '没威胁的巡逻' 1.0 (NewFacts 'PatrolAroundPoint' @{ TargetIsSettlement = $true; TargetIsOwnFaction = $true; ThreatLevel = [float]0 })
CheckMult '敌方港口进攻巡逻不吃守城加成' 1.0 (NewFacts 'PatrolAroundPoint' @{ TargetIsSettlement = $true; TargetIsOwnFaction = $false; ThreatLevel = [float]1 })
CheckMult '要绕过的围城' 0.3 (NewFacts 'BesiegeSettlement' @{ TargetIsSettlement = $true; OurStrength = [float]2000; EnemyStrength = [float]100; TargetDistance = [float]100; ClosestHostileFortDistance = [float]20 })
CheckMult '已经围上的不罚' 1.0 (NewFacts 'BesiegeSettlement' @{ TargetIsSettlement = $true; OurStrength = [float]2000; EnemyStrength = [float]100; TargetDistance = [float]100; ClosestHostileFortDistance = [float]20; AlreadyEngagedTarget = $true })
CheckMult '普通行军不介入' 1.0 (NewFacts 'GoToSettlement' @{ TargetIsSettlement = $true; OurStrength = [float]10; EnemyStrength = [float]1000 })

SetCfg 'Enable' $false
CheckMult '总开关关闭' 1.0 (NewFacts 'BesiegeSettlement' @{ TargetIsSettlement = $true; OurStrength = [float]100; EnemyStrength = [float]1000; TargetDistance = [float]100; ClosestHostileFortDistance = [float]1 })
SetCfg 'Enable' $true

# ── 8) 配置契约与合并边界 ────────────────────────────────────────
$schema = Get-Content (Join-Path $repo 'tools\manager\schema.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$schemaKeys = @($schema.sections.livingCharacters.fields | ForEach-Object { $_.key })
$tacticalSchemaKeys = @($schemaKeys | Where-Object { $_ -like 'ai_tactics*' })
Check 'LivingCharacters schema 含 12 个战术键' ($tacticalSchemaKeys.Count -eq 12) ($tacticalSchemaKeys -join ',')
Check '独立 warCouncil 配置页已移除' ($null -eq $schema.sections.warCouncil) ''
Check '独立 WarCouncil 模块定义已移除' (-not (Test-Path (Join-Path $repo 'mods\WarCouncil\ModuleTemplate\SubModule.xml'))) ''
$mainHook = [System.IO.File]::ReadAllText((Join-Path $repo 'tools\manager\main-append.js'))
$uiHook = [System.IO.File]::ReadAllText((Join-Path $repo 'tools\manager\coop-mods.js'))
Check '管理器主进程仍读旧 warCouncil 段用于迁移' ($mainHook.Contains("'warCouncil'")) ''
Check '管理器界面把旧值映射进 LivingCharacters' ($uiHook.Contains('mergedLivingValues') -and $uiHook.Contains("enable: 'ai_tactics'")) ''
$driveRaw = [System.IO.File]::ReadAllText((Join-Path $repo 'mods\LivingCharacters\Server\PersonalityDrivePatch.cs'))
Check '人格驱动读取同一战术意见但保留越权' ($driveRaw.Contains('TacticalRules.Evaluate') -and $driveRaw.Contains('本次由性格越权')) ''

# ── 9) 日志 ─────────────────────────────────────────────────────
Write-Host ''
Write-Host '== LivingCharacters.log ==' -ForegroundColor Cyan
if (Test-Path $logFile) { Get-Content $logFile -Encoding UTF8 }

Write-Host ''
if ($failures -gt 0) {
    Write-Host ("FAILED: " + $failures + ' 项') -ForegroundColor Red
    exit 1
}
Write-Host 'ALL PASS' -ForegroundColor Green
exit 0
