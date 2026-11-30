# CoopBattleImmersion 离线自检：不启动游戏，验证映射表 / 配置解析 / 安全降级。
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-battleimmersion.ps1
#
# 验什么：
#   1) DLL 能在客户端运行时（.NET Framework 4.7.2，Windows PowerShell 自带）加载体；
#   2) 程序集**没有引用 HarmonyLib/0Harmony** —— 这是"零 Harmony 补丁、不与 Coop 的
#      OrderVoiceContextPatch 冲突"的机器可验证证据；
#   3) 配置解析：默认值 / 覆盖 / 未知键 / 上下界钳制；
#   4) 命令映射：OrderType → OrderKind、MovementOrderEnum → OrderKind；
#   5) 号角选择：人数阈值边界、撤退单列、人数不够静音；
#   6) 台词：中文文案与编队名；
#   7) 安全降级：没有 Mission 时 BattleHostProbe 返回 false、MissionEligibility 判定为否；
#   8) SubModule 真的重写了 OnMissionBehaviorInitialize；
#   9) CoopBridge 接入：Log/Env/Paths/Session/Cfg/CoopReflect 编进来了、配置真读 mod-config.json
#      的 battleImmersion 段、force_host 开关生效、服务器守卫写在源码里。
#
# 不启动战役、不改任何文件（日志写到临时目录）。

param(
    [string]$BannerlordRoot = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$ModDll = ''
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrEmpty($ModDll)) {
    $ModDll = Join-Path $repo 'mods\CoopBattleImmersion\stage\CoopBattleImmersion\bin\Win64_Shipping_Client\CoopBattleImmersion.dll'
}
if (-not (Test-Path $ModDll)) {
    throw "CoopBattleImmersion.dll not found: $ModDll (run mods\CoopBattleImmersion\build.ps1 first)"
}

$gameBin = Join-Path $BannerlordRoot 'bin\Win64_Shipping_Client'
if (-not (Test-Path (Join-Path $gameBin 'TaleWorlds.MountAndBlade.dll'))) {
    throw "game assemblies not found under $gameBin"
}

$logDir = Join-Path ([System.IO.Path]::GetTempPath()) ('battleimmersion-selftest-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$env:BATTLEIMMERSION_LOG_DIR = $logDir

# 配置改走 CoopBridge.Cfg（mod-config.json 优先），所以把 CoopData 也指到临时目录，
# 避免读到/写到线上配置，顺便验证 battleImmersion 段真能被 Config.Load 读到。
$coopData = Join-Path $logDir 'coopdata'
New-Item -ItemType Directory -Force -Path $coopData | Out-Null
$env:COOPDATA_DIR = $coopData
$jsonPath = Join-Path $coopData 'mod-config.json'
$jsonText = @'
{
  // 自检临时配置：battleImmersion 段应压过 ModuleData 里的默认文本
  "battleImmersion": {
    "player_horn_small": 7,
    "force_host": true,
    "debug_log": true
  }
}
'@
[System.IO.File]::WriteAllText($jsonPath, $jsonText, (New-Object System.Text.UTF8Encoding($false)))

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

foreach ($name in @('TaleWorlds.Library', 'TaleWorlds.Core', 'TaleWorlds.ObjectSystem',
                    'TaleWorlds.Localization', 'TaleWorlds.DotNet', 'TaleWorlds.Engine',
                    'TaleWorlds.MountAndBlade')) {
    [void][System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin ($name + '.dll')))
}

$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
Write-Host ("assembly: " + $asm.GetName().Name + " " + $asm.GetName().Version) -ForegroundColor DarkGray

$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$script:failures = 0
$script:checks = 0

function Check([string]$name, [bool]$condition, [string]$detail = '') {
    $script:checks++
    if ($condition) {
        Write-Host ("  PASS  " + $name + $(if ($detail) { "  [" + $detail + "]" } else { "" })) -ForegroundColor Green
    } else {
        $script:failures++
        Write-Host ("  FAIL  " + $name + $(if ($detail) { "  [" + $detail + "]" } else { "" })) -ForegroundColor Red
    }
}

function Get-Type([string]$fullName) {
    $t = $asm.GetType($fullName, $false)
    if ($null -eq $t) { throw "type not found: $fullName" }
    return $t
}

# ── 1) 零 Harmony 依赖 ───────────────────────────────────────
Write-Host "`n[1] 程序集依赖" -ForegroundColor Cyan
$refs = @($asm.GetReferencedAssemblies() | ForEach-Object { $_.Name })
Check ("不引用 HarmonyLib（引用表: " + ($refs -join ', ') + ")") `
    (-not ($refs -contains '0Harmony') -and -not ($refs -contains 'HarmonyLib'))
Check "不引用 Coop 程序集（GameInterface / Missions / Coop.Core）" `
    (-not ($refs -contains 'GameInterface') -and -not ($refs -contains 'Missions') -and -not ($refs -contains 'Coop.Core'))

# ── 2) 配置解析 ─────────────────────────────────────────────
Write-Host "`n[2] 配置解析" -ForegroundColor Cyan
$cfgType = Get-Type 'CoopBattleImmersion.Config'
$parseMethod = $cfgType.GetMethod('ParseText', $flags)
if ($null -eq $parseMethod) { throw 'Config.ParseText not found' }

$args1 = [object[]]::new(2)
$args1[0] = "# 注释行`r`nenabled = false`r`nplayer_horn_small = 10`r`nunknown_key = 1`r`nshout_delay_min = 5`r`nshout_delay_max = 1`r`nauto_dismount = on"
$args1[1] = $null
$cfg = $parseMethod.Invoke($null, $args1)
$unknown = $args1[1]

Check "enabled = false 生效" ($cfgType.GetField('Enabled', $flags).GetValue($cfg) -eq $false)
Check "player_horn_small = 10 生效" ($cfgType.GetField('PlayerHornSmall', $flags).GetValue($cfg) -eq 10)
Check "auto_dismount = on 解析为 true" ($cfgType.GetField('AutoDismount', $flags).GetValue($cfg) -eq $true)
Check "shout_delay_max 被钳到 >= min" ($cfgType.GetField('ShoutDelayMax', $flags).GetValue($cfg) -eq 5)
Check ("未知键被收集: " + (@($unknown) -join ',')) ($null -ne $unknown -and @($unknown).Count -eq 1 -and @($unknown)[0] -like 'unknown_key*')

$defaults = [Activator]::CreateInstance($cfgType, $true)
Check "默认球员小号阈值 50" ($cfgType.GetField('PlayerHornSmall', $flags).GetValue($defaults) -eq 50)
Check "默认大号阈值 250" ($cfgType.GetField('PlayerHornLarge', $flags).GetValue($defaults) -eq 250)
Check "默认自动卸马关闭" ($cfgType.GetField('AutoDismount', $flags).GetValue($defaults) -eq $false)
Check "默认敌方号角 host-only" ($cfgType.GetField('EnemyHornsHostOnly', $flags).GetValue($defaults) -eq $true)
Check "默认开战号角开" ($cfgType.GetField('BattleStartHorn', $flags).GetValue($defaults) -eq $true)
Check "默认编队选中语音开" ($cfgType.GetField('FormationSelectVoice', $flags).GetValue($defaults) -eq $true)
Check "默认跳过敌方远程号角" ($cfgType.GetField('EnemyHornsSkipRanged', $flags).GetValue($defaults) -eq $true)
Check "默认骑马喊 Yell" ($cfgType.GetField('MountedShoutYell', $flags).GetValue($defaults) -eq $true)
Check "默认播报频率 25（对齐 N 网 Frequency=25）" ($cfgType.GetField('PopupFrequency', $flags).GetValue($defaults) -eq 25)
Check "默认配置文本含关键键" ((($cfgType.GetProperty('DefaultText', $flags).GetValue($null, $null)) -like '*auto_dismount = false*'))
# 打包用的默认配置模板必须和 Config.DefaultText 的键完全一致，否则两份配置会漂移
$templatePath = Join-Path (Split-Path -Parent $PSScriptRoot) 'mods\CoopBattleImmersion\ModuleTemplate\ModuleData\immersion_config.txt'
$templateKeysOk = $false
if (Test-Path $templatePath) {
    $templateKeys = @(Select-String -Path $templatePath -Pattern '^([a-z_0-9]+)\s*=' | ForEach-Object { $_.Matches[0].Groups[1].Value } | Sort-Object)
    $defaultText = [string]$cfgType.GetProperty('DefaultText', $flags).GetValue($null, $null)
    $defaultKeys = @([regex]::Matches($defaultText, '(?m)^([a-z_0-9]+)\s*=') | ForEach-Object { $_.Groups[1].Value } | Sort-Object)
    $templateKeysOk = (($templateKeys -join ',') -eq ($defaultKeys -join ','))
    Check ("打包默认配置与 Config.DefaultText 键一致（" + $templateKeys.Count + " 个键）") $templateKeysOk
} else {
    Check ("打包默认配置模板存在: " + $templatePath) $false
}

# ── 3) 命令映射 ─────────────────────────────────────────────
Write-Host "`n[3] 命令映射" -ForegroundColor Cyan
$catalog = Get-Type 'CoopBattleImmersion.OrderCatalog'
$kindType = Get-Type 'CoopBattleImmersion.OrderKind'
$classify = $catalog.GetMethod('Classify', $flags)
$fromMovement = $catalog.GetMethod('FromMovementOrder', $flags)

function Kind([string]$name) {
    return [System.Enum]::Parse($kindType, $name) | ForEach-Object { $_.ToString() }
}

$orderCharge = [TaleWorlds.MountAndBlade.OrderType]::Charge
$orderMove = [TaleWorlds.MountAndBlade.OrderType]::Move
$orderRetreat = [TaleWorlds.MountAndBlade.OrderType]::Retreat
$orderArrangement = [TaleWorlds.MountAndBlade.OrderType]::ArrangementLoose
$orderFire = [TaleWorlds.MountAndBlade.OrderType]::FireAtWill
$orderUnknown = [TaleWorlds.MountAndBlade.OrderType]::Transfer

Check "OrderType.Charge -> Charge" ($classify.Invoke($null, [object[]]@($orderCharge)).ToString() -eq 'Charge')
Check "OrderType.Move -> Move" ($classify.Invoke($null, [object[]]@($orderMove)).ToString() -eq 'Move')
Check "OrderType.Retreat -> Retreat" ($classify.Invoke($null, [object[]]@($orderRetreat)).ToString() -eq 'Retreat')
Check "OrderType.ArrangementLoose -> Arrange" ($classify.Invoke($null, [object[]]@($orderArrangement)).ToString() -eq 'Arrange')
Check "OrderType.FireAtWill -> Fire" ($classify.Invoke($null, [object[]]@($orderFire)).ToString() -eq 'Fire')
Check "OrderType.Transfer -> None（不配音）" ($classify.Invoke($null, [object[]]@($orderUnknown)).ToString() -eq 'None')

$mvCharge = [TaleWorlds.MountAndBlade.MovementOrder+MovementOrderEnum]::Charge
$mvFollow = [TaleWorlds.MountAndBlade.MovementOrder+MovementOrderEnum]::Follow
$mvStop = [TaleWorlds.MountAndBlade.MovementOrder+MovementOrderEnum]::Stop
Check "MovementOrderEnum.Charge -> Charge" ($fromMovement.Invoke($null, [object[]]@($mvCharge)).ToString() -eq 'Charge')
Check "MovementOrderEnum.Follow -> Follow" ($fromMovement.Invoke($null, [object[]]@($mvFollow)).ToString() -eq 'Follow')
Check "MovementOrderEnum.Stop -> Stand" ($fromMovement.Invoke($null, [object[]]@($mvStop)).ToString() -eq 'Stand')

# ── 4) 号角阈值 ─────────────────────────────────────────────
Write-Host "`n[4] 号角阈值" -ForegroundColor Cyan
$playerHorn = $catalog.GetMethod('PlayerHornPath', $flags)
$enemyHorn = $catalog.GetMethod('EnemyHornPath', $flags)

function HornPath($method, [string]$kindName, [int]$units, $cfgObj) {
    $kindVal = [System.Enum]::Parse($kindType, $kindName)
    $result = $method.Invoke($null, [object[]]@($kindVal, $units, $cfgObj))
    return $result
}

Check "我方 40 人 < 50 => 静音" ($null -eq (HornPath $playerHorn 'Charge' 40 $defaults))
Check "我方 60 人 => 小号 move" ((HornPath $playerHorn 'Charge' 60 $defaults) -eq 'event:/ui/mission/horns/move')
Check "我方 300 人 => 大号 attack" ((HornPath $playerHorn 'Charge' 300 $defaults) -eq 'event:/ui/mission/horns/attack')
Check "我方撤退无视人数 => retreat" ((HornPath $playerHorn 'Retreat' 1 $defaults) -eq 'event:/ui/mission/horns/retreat')
Check "我方移动 300 人 => move（不用冲锋号）" ((HornPath $playerHorn 'Move' 300 $defaults) -eq 'event:/ui/mission/horns/move')
Check "Face 类命令不配音" ($null -eq (HornPath $playerHorn 'Face' 300 $defaults))
Check "敌方 20 人 < 30 => 静音" ($null -eq (HornPath $enemyHorn 'Charge' 20 $defaults))
Check "敌方 40 人 => alerts/attack" ((HornPath $enemyHorn 'Charge' 40 $defaults) -eq 'event:/alerts/horns/attack')
Check "敌方 200 人非冲锋 => alerts/attack" ((HornPath $enemyHorn 'Move' 200 $defaults) -eq 'event:/alerts/horns/attack')
Check "敌方 40 人移动 => alerts/move" ((HornPath $enemyHorn 'Move' 40 $defaults) -eq 'event:/alerts/horns/move')
Check "敌方撤退 => alerts/retreat" ((HornPath $enemyHorn 'Retreat' 5 $defaults) -eq 'event:/alerts/horns/retreat')

$startHorn = $catalog.GetMethod('StartHornPath', $flags)
Check "开战号角（我方）= ui/attack" ($startHorn.Invoke($null, [object[]]@($false)) -eq 'event:/ui/mission/horns/attack')
Check "开战号角（敌方）= alerts/attack" ($startHorn.Invoke($null, [object[]]@($true)) -eq 'event:/alerts/horns/attack')

$rangedHelper = $catalog.GetMethod('IsRangedOrHorseArcher', $flags)
Check "弓兵属于敌方远程降噪范围" ($rangedHelper.Invoke($null, [object[]]@([TaleWorlds.Core.FormationClass]::Ranged)) -eq $true)
Check "弓骑兵属于敌方远程降噪范围" ($rangedHelper.Invoke($null, [object[]]@([TaleWorlds.Core.FormationClass]::HorseArcher)) -eq $true)
Check "步兵不属于远程降噪范围" ($rangedHelper.Invoke($null, [object[]]@([TaleWorlds.Core.FormationClass]::Infantry)) -eq $false)

# 自定义阈值
$cfgCustom = [Activator]::CreateInstance($cfgType, $true)
$cfgType.GetField('PlayerHornSmall', $flags).SetValue($cfgCustom, [int]100)
Check "阈值改成 100 后 60 人静音" ($null -eq (HornPath $playerHorn 'Charge' 60 $cfgCustom))

# ── 5) 台词 ─────────────────────────────────────────────────
Write-Host "`n[5] 台词与编队名" -ForegroundColor Cyan
$voiceText = $catalog.GetMethod('VoiceText', $flags)
$classText = $catalog.GetMethod('FormationClassText', $flags)
Check "Charge 台词" ($voiceText.Invoke($null, [object[]]@([System.Enum]::Parse($kindType, 'Charge'), '步兵')) -eq '步兵，冲锋！')
Check "Retreat 台词" ($voiceText.Invoke($null, [object[]]@([System.Enum]::Parse($kindType, 'Retreat'), '步兵')) -eq '全军撤退！')
Check "Face 无台词" ($null -eq $voiceText.Invoke($null, [object[]]@([System.Enum]::Parse($kindType, 'Face'), '步兵')))
Check "Infantry 编队名" ($classText.Invoke($null, [object[]]@([TaleWorlds.Core.FormationClass]::Infantry)) -eq '步兵')
Check "HorseArcher 编队名" ($classText.Invoke($null, [object[]]@([TaleWorlds.Core.FormationClass]::HorseArcher)) -eq '弓骑兵')

# ── 6) 安全降级（没有 Mission 时）────────────────────────────
Write-Host "`n[6] 安全降级" -ForegroundColor Cyan
$probe = Get-Type 'CoopBattleImmersion.BattleHostProbe'
$isHostProp = $probe.GetProperty('IsLocalHost', $flags)
$hostValue = $isHostProp.GetValue($null, $null)
Check "无 mission 时 IsLocalHost = false（不抛异常）" ($hostValue -eq $false)

# force_host 只给测试用：默认关，手动打开时必须恒 true（否则联机里没法验证 host-only 功能）
$forceField = $probe.GetField('ForceHost', $flags)
Check "默认 force_host = false" ($null -ne $forceField -and $forceField.GetValue($null) -eq $false)
if ($null -ne $forceField) {
    $forceField.SetValue($null, $true)
    Check "force_host = true 时 IsLocalHost = true（测试开关）" ($isHostProp.GetValue($null, $null) -eq $true)
    $forceField.SetValue($null, $false)
    Check "force_host 改回 false 后重新按非 host 处理" ($isHostProp.GetValue($null, $null) -eq $false)
}

$eligibility = Get-Type 'CoopBattleImmersion.MissionEligibility'
$isFieldBattle = $eligibility.GetMethod('IsFieldBattle', $flags)
$argsE = [object[]]::new(2)
$argsE[0] = $null
$argsE[1] = $null
$result = $isFieldBattle.Invoke($null, $argsE)
Check "mission = null => 不挂载" ($result -eq $false)
Check ("拒绝原因: " + $argsE[1]) ($argsE[1] -eq 'mission=null')

# ── 7) SubModule 形状 ───────────────────────────────────────
Write-Host "`n[7] SubModule 形状" -ForegroundColor Cyan
$subModuleType = Get-Type 'CoopBattleImmersion.BattleImmersionSubModule'
Check "SubModule 继承 MBSubModuleBase" ($subModuleType.BaseType.FullName -eq 'TaleWorlds.MountAndBlade.MBSubModuleBase')
$onMission = $subModuleType.GetMethod('OnMissionBehaviorInitialize', $flags)
Check "重写了 OnMissionBehaviorInitialize" ($null -ne $onMission -and $onMission.DeclaringType -eq $subModuleType)

$behaviorType = Get-Type 'CoopBattleImmersion.ImmersionMissionBehavior'
Check "行为继承 MissionBehavior" ($behaviorType.BaseType.FullName -eq 'TaleWorlds.MountAndBlade.MissionBehavior')
$behaviorTypeName = $behaviorType.GetField('_cfg', $flags)
Check "行为持有 Config 字段" ($null -ne $behaviorTypeName)

# ── 8) CoopBridge 接入 ──────────────────────────────────────
Write-Host "`n[8] CoopBridge 接入" -ForegroundColor Cyan
$bridgeTypes = @('CoopBridge.Log', 'CoopBridge.Env', 'CoopBridge.Paths', 'CoopBridge.Session',
                 'CoopBridge.Cfg', 'CoopBridge.CfgSection', 'CoopBridge.CoopReflect')
$missingBridge = @($bridgeTypes | Where-Object { $null -eq $asm.GetType($_, $false) })
Check ("CoopBridge 源码级编入（Log/Env/Paths/Session/Cfg/CfgSection/CoopReflect，缺: " + ($missingBridge -join ',') + ")") ($missingBridge.Count -eq 0)

$envType = $asm.GetType('CoopBridge.Env', $false)
$isServerProp = if ($null -ne $envType) { $envType.GetProperty('IsServer', $flags) } else { $null }
Check "CoopBridge.Env.IsServer 是 bool 属性（服务器分流用）" ($null -ne $isServerProp -and $isServerProp.PropertyType -eq [bool])

# 配置走 CoopBridge.Cfg：Load 只剩 (out bool created) 一个重载，段名 battleImmersion
$loadMethod = $cfgType.GetMethod('Load', $flags)
$loadParams = if ($null -ne $loadMethod) { @($loadMethod.GetParameters()) } else { @() }
Check "Config.Load(out bool created) 单参数（旧 path 重载已删）" (
    $null -ne $loadMethod -and $loadParams.Count -eq 1 -and
    $loadParams[0].IsOut -and $loadParams[0].ParameterType -eq [bool].MakeByRefType())

$loadArgs = [object[]]::new(1)
$loadCfg = $loadMethod.Invoke($null, $loadArgs)
Check "mod-config.json 的 battleImmersion 段优先: player_horn_small = 7" ($cfgType.GetField('PlayerHornSmall', $flags).GetValue($loadCfg) -eq 7)
Check "同一段读到 force_host = true" ($cfgType.GetField('ForceHost', $flags).GetValue($loadCfg) -eq $true)
Check "同一段读到 debug_log = true" ($cfgType.GetField('DebugLog', $flags).GetValue($loadCfg) -eq $true)
Check "读到 JSON 段时不算首次生成（created = false）" ($loadArgs[0] -eq $false)

# 线上最常见的路径：mod-config.json 里没有 battleImmersion 段 -> 退回 ModuleData 模板。
# 用一个空的 CoopData 目录验证，顺便确认不会在“模板已存在”时又生成一份。
$emptyCoop = Join-Path $logDir 'coopdata-empty'
New-Item -ItemType Directory -Force -Path $emptyCoop | Out-Null
$env:COOPDATA_DIR = $emptyCoop
$fallbackArgs = [object[]]::new(1)
$fallbackCfg = $loadMethod.Invoke($null, $fallbackArgs)
Check "段缺失时退回 ModuleData 模板: player_horn_small = 50" ($cfgType.GetField('PlayerHornSmall', $flags).GetValue($fallbackCfg) -eq 50)
Check "模板已存在时 created = false（不重复生成）" ($fallbackArgs[0] -eq $false)

# 服务器守卫与 host 判定必须写在源码里（本机音画不得在服务器执行）
$modDir = Join-Path $repo 'mods\CoopBattleImmersion'
$behaviorSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $modDir 'Battle\ImmersionMissionBehavior.cs')
Check "行为用 Env.IsServer 早退（服务器不播音画）" ($behaviorSource -match 'Env\.IsServer')
Check "行为持有 _server 守卫字段" ($behaviorType.GetField('_server', $flags) -ne $null -and $behaviorSource -match '_server')
$hornSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $modDir 'Battle\HornPlayer.cs')
Check "HornPlayer.Play 带服务器兜底守卫" ($hornSource -match 'Env\.IsServer')
$shoutSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $modDir 'Battle\ShoutPlayer.cs')
Check "ShoutPlayer.QueueCharge 带服务器兜底守卫" ($shoutSource -match 'Env\.IsServer')
$probeSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $modDir 'Battle\BattleHostProbe.cs')
Check "host 判定走 CoopReflect（无裸 Type.GetType / GetProperty 调用）" (
    ($probeSource -match 'CoopReflect\.FindType') -and
    ($probeSource -notmatch 'Type\.GetType\(') -and
    ($probeSource -notmatch '\.GetProperty\('))
Check "host 判定失败会写「按非 host 处理」" ($probeSource -match '按非 host 处理')

# ── 汇总 ───────────────────────────────────────────────────
Write-Host ""
if ($script:failures -eq 0) {
    Write-Host ("全部通过：" + $script:checks + " 项检查") -ForegroundColor Green
    Write-Host ("日志目录: " + $logDir) -ForegroundColor DarkGray
    exit 0
} else {
    Write-Host ("失败 " + $script:failures + " / " + $script:checks + " 项") -ForegroundColor Red
    Write-Host ("日志目录: " + $logDir) -ForegroundColor DarkGray
    exit 1
}
