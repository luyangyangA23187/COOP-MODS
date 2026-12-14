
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
$nativeBin = Join-Path $BannerlordRoot 'Modules\Native\bin\Win64_Shipping_Client'
if (-not (Test-Path (Join-Path $gameBin 'TaleWorlds.MountAndBlade.dll'))) {
    throw "game assemblies not found under $gameBin"
}

$logDir = Join-Path ([System.IO.Path]::GetTempPath()) ('battleimmersion-selftest-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$env:BATTLEIMMERSION_LOG_DIR = $logDir

# CoopData 必须指向临时目录，避免读写真实配置。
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
    if (-not (Test-Path $candidate)) {
        $candidate = Join-Path $nativeBin ($simple + '.dll')
    }
    if (Test-Path $candidate) {
        return [System.Reflection.Assembly]::LoadFrom($candidate)
    }
    return $null
}
[System.AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)

foreach ($name in @('TaleWorlds.Library', 'TaleWorlds.Core', 'TaleWorlds.ObjectSystem',
                    'TaleWorlds.Localization', 'TaleWorlds.DotNet', 'TaleWorlds.Engine',
                    'TaleWorlds.MountAndBlade', 'TaleWorlds.CampaignSystem', 'TaleWorlds.SaveSystem')) {
    [void][System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin ($name + '.dll')))
}
[void][System.Reflection.Assembly]::LoadFrom((Join-Path $nativeBin 'TaleWorlds.MountAndBlade.View.dll'))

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

Write-Host "`n[1] 程序集依赖" -ForegroundColor Cyan
$refs = @($asm.GetReferencedAssemblies() | ForEach-Object { $_.Name })
Check ("不引用 HarmonyLib（引用表: " + ($refs -join ', ') + ")") `
    (-not ($refs -contains '0Harmony') -and -not ($refs -contains 'HarmonyLib'))
Check "不引用 Coop 程序集（GameInterface / Missions / Coop.Core）" `
    (-not ($refs -contains 'GameInterface') -and -not ($refs -contains 'Missions') -and -not ($refs -contains 'Coop.Core'))

Write-Host "`n[2] 配置解析" -ForegroundColor Cyan
$cfgType = Get-Type 'CoopBattleImmersion.Config'
$parseMethod = $cfgType.GetMethod('ParseText', $flags)
if ($null -eq $parseMethod) { throw 'Config.ParseText not found' }

$args1 = [object[]]::new(2)
$args1[0] = "# 注释行`r`nenabled = false`r`nplayer_horn_small = 10`r`nunknown_key = 1`r`nshout_delay_min = 5`r`nshout_delay_max = 1`r`nauto_dismount = on`r`nbanner_enabled = on`r`nbanner_min_tier = 4`r`nbanner_small_ratio = 50`r`nbanner_large_scale = 2.5`r`nbanner_small_scale = 0.35`r`nbanner_big_threshold = 800`r`nbanner_ground_cleanup_seconds = 8"
$args1[1] = $null
$cfg = $parseMethod.Invoke($null, $args1)
$unknown = $args1[1]

Check "enabled = false 生效" ($cfgType.GetField('Enabled', $flags).GetValue($cfg) -eq $false)
Check "player_horn_small = 10 生效" ($cfgType.GetField('PlayerHornSmall', $flags).GetValue($cfg) -eq 10)
Check "auto_dismount = on 解析为 true" ($cfgType.GetField('AutoDismount', $flags).GetValue($cfg) -eq $true)
Check "banner_enabled = on 解析为 true" ($cfgType.GetField('BannerEnabled', $flags).GetValue($cfg) -eq $true)
Check "banner_min_tier = 4 生效" ($cfgType.GetField('BannerMinTier', $flags).GetValue($cfg) -eq 4)
Check "小旗比例生效" ($cfgType.GetField('BannerSmallRatio', $flags).GetValue($cfg) -eq 50)
Check "大小旗缩放倍数生效" (([math]::Abs([double]$cfgType.GetField('BannerLargeScale', $flags).GetValue($cfg) - 2.5) -lt 0.0001) -and ([math]::Abs([double]$cfgType.GetField('BannerSmallScale', $flags).GetValue($cfg) - 0.35) -lt 0.0001))
Check "大战场阈值与无主旗帜清理秒数生效" ($cfgType.GetField('BannerBigThreshold', $flags).GetValue($cfg) -eq 800 -and [math]::Abs([double]$cfgType.GetField('BannerGroundCleanupSeconds', $flags).GetValue($cfg) - 8) -lt 0.0001)
Check "shout_delay_max 被钳到 >= min" ($cfgType.GetField('ShoutDelayMax', $flags).GetValue($cfg) -eq 5)
Check ("未知键被收集: " + (@($unknown) -join ',')) ($null -ne $unknown -and @($unknown).Count -eq 1 -and @($unknown)[0] -like 'unknown_key*')

$defaults = [Activator]::CreateInstance($cfgType, $true)
Check "默认球员小号阈值 50" ($cfgType.GetField('PlayerHornSmall', $flags).GetValue($defaults) -eq 50)
Check "默认大号阈值 250" ($cfgType.GetField('PlayerHornLarge', $flags).GetValue($defaults) -eq 250)
Check "默认自动卸马关闭" ($cfgType.GetField('AutoDismount', $flags).GetValue($defaults) -eq $false)
Check "默认战场旗手开启" ($cfgType.GetField('BannerEnabled', $flags).GetValue($defaults) -eq $true)
Check "默认大旗尺寸 1.8、小旗 0.6" (([math]::Abs($cfgType.GetField('BannerLargeScale', $flags).GetValue($defaults) - 1.8) -lt 0.0001) -and ([math]::Abs($cfgType.GetField('BannerSmallScale', $flags).GetValue($defaults) - 0.6) -lt 0.0001))
Check "默认大战场阈值 1500、小旗比例 150、上限 1、落地 5 秒" ($cfgType.GetField('BannerBigThreshold', $flags).GetValue($defaults) -eq 1500 -and $cfgType.GetField('BannerBigSmallRatio', $flags).GetValue($defaults) -eq 150 -and $cfgType.GetField('BannerBigLargeMaxPerFormation', $flags).GetValue($defaults) -eq 1 -and [math]::Abs([double]$cfgType.GetField('BannerGroundCleanupSeconds', $flags).GetValue($defaults) - 5) -lt 0.0001)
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

$cfgCustom = [Activator]::CreateInstance($cfgType, $true)
$cfgType.GetField('PlayerHornSmall', $flags).SetValue($cfgCustom, [int]100)
Check "阈值改成 100 后 60 人静音" ($null -eq (HornPath $playerHorn 'Charge' 60 $cfgCustom))

Write-Host "`n[5] 台词与编队名" -ForegroundColor Cyan
$voiceText = $catalog.GetMethod('VoiceText', $flags)
$classText = $catalog.GetMethod('FormationClassText', $flags)
Check "Charge 台词" ($voiceText.Invoke($null, [object[]]@([System.Enum]::Parse($kindType, 'Charge'), '步兵')) -eq '步兵，冲锋！')
Check "Retreat 台词" ($voiceText.Invoke($null, [object[]]@([System.Enum]::Parse($kindType, 'Retreat'), '步兵')) -eq '全军撤退！')
Check "Face 无台词" ($null -eq $voiceText.Invoke($null, [object[]]@([System.Enum]::Parse($kindType, 'Face'), '步兵')))
Check "Infantry 编队名" ($classText.Invoke($null, [object[]]@([TaleWorlds.Core.FormationClass]::Infantry)) -eq '步兵')
Check "HorseArcher 编队名" ($classText.Invoke($null, [object[]]@([TaleWorlds.Core.FormationClass]::HorseArcher)) -eq '弓骑兵')

Write-Host "`n[6] 安全降级" -ForegroundColor Cyan
$probe = Get-Type 'CoopBattleImmersion.BattleHostProbe'
$isHostProp = $probe.GetProperty('IsLocalHost', $flags)
$hostValue = $isHostProp.GetValue($null, $null)
Check "无 mission 时 IsLocalHost = false（不抛异常）" ($hostValue -eq $false)

# force_host 仅测试；默认关闭，开启必须恒 true。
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
$isEligible = $eligibility.GetMethod('IsEligible', $flags)
Check "有 IsEligible(mission, allowSiege, out reason)：攻城可以开关" (
    $null -ne $isEligible -and $isEligible.GetParameters().Count -eq 3 -and
    $isEligible.GetParameters()[1].ParameterType -eq [bool])
$eligibilitySource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $repo 'mods\CoopBattleImmersion\Battle\MissionEligibility.cs')
Check "IsFieldBattle 保持只认野战（无参重载传 false）" ($eligibilitySource -match 'IsEligible\(mission, false, out reason\)')
$behaviorSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $repo 'mods\CoopBattleImmersion\Battle\ImmersionMissionBehavior.cs')
Check "攻城只在 banner_allow_siege 打开时才挂" (
    $eligibilitySource -match 'is SiegeDeploymentMissionController && !allowSiege' -and
    $behaviorSource -match 'IsEligible\(Mission\.Current, _cfg\.BannerAllowSiege, out reason\)')
$siegeConfigSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $repo 'mods\CoopBattleImmersion\Config.cs')
Check "banner_allow_siege 可配置且默认开" (
    $siegeConfigSource -match 'case "banner_allow_siege": return TryBool\(value, ref BannerAllowSiege\);' -and
    $siegeConfigSource -match 'public bool BannerAllowSiege = true;' -and
    $siegeConfigSource -match 'banner_allow_siege = true')

Write-Host "`n[7] SubModule 形状" -ForegroundColor Cyan
$subModuleType = Get-Type 'CoopBattleImmersion.BattleImmersionSubModule'
Check "SubModule 继承 MBSubModuleBase" ($subModuleType.BaseType.FullName -eq 'TaleWorlds.MountAndBlade.MBSubModuleBase')
$onMission = $subModuleType.GetMethod('OnMissionBehaviorInitialize', $flags)
Check "重写了 OnMissionBehaviorInitialize" ($null -ne $onMission -and $onMission.DeclaringType -eq $subModuleType)

$behaviorType = Get-Type 'CoopBattleImmersion.ImmersionMissionBehavior'
Check "行为继承 MissionBehavior" ($behaviorType.BaseType.FullName -eq 'TaleWorlds.MountAndBlade.MissionBehavior')
$behaviorTypeName = $behaviorType.GetField('_cfg', $flags)
Check "行为持有 Config 字段" ($null -ne $behaviorTypeName)

$bannerType = Get-Type 'CoopBattleImmersion.BannerBearerBehavior'
Check "旗手行为继承 MissionBehavior" ($bannerType.BaseType.FullName -eq 'TaleWorlds.MountAndBlade.MissionBehavior')
Check "不再保留克隆旗手入口（12:25 改调现成士兵）" ($null -eq $bannerType.GetMethod('SpawnOne', $flags))
$bannerSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $repo 'mods\CoopBattleImmersion\Battle\BannerBearerBehavior.cs')
Check "旗手 AfterStart 也遵守 banner_allow_siege" (
    $bannerSource -match 'MissionEligibility\.IsEligible\(mission, _cfg\.BannerAllowSiege, out reason\)' -and
    $bannerSource -notmatch 'MissionEligibility\.IsFieldBattle\(mission, out reason\)')
Check "收到权威计划后 host 迁移不再跑初始生成，但仍可装载新 rev" (
    $bannerSource -match '_receivedSmallPlan = true;' -and
    $bannerSource -match '!BattleHostProbe\.IsLocalHost\s*\r?\n\s*\|\| _receivedSmallPlan' -and
    $bannerSource -match 'LoadSmallBannerPlan\(\);' -and
    $bannerSource -notmatch '_receivedSmallPlan = true;\s*\r?\n\s*_state\.SpawnResolved = true;')
Check "防重复判断同时扫描普通武器槽和大旗槽" (
    $bannerSource -match 'EquipmentIndex\.WeaponItemBeginSlot' -and
    $bannerSource -match 'slot <= EquipmentIndex\.ExtraWeaponSlot')
Check "OnAgentBuild 仍保留大旗的延迟装备入口（现在只服务网络接收端）" (
    $null -ne $bannerType.GetMethod('OnAgentBuild', $flags) -and
    $bannerType.GetMethod('OnAgentBuild', $flags).DeclaringType -eq $bannerType -and
    $bannerSource -match 'if \(!IsLargeBanner\(element\.Item\)\)' -and
    $bannerSource -match 'EquipPendingLargeBanners\(\);')
Check "大旗改成挑现成士兵，武器换成单手剑+大旗，不再克隆（12:25 用户要求）" (
    $bannerSource -match 'List<Agent> largePicks = PickSpreadAgents\(largeCandidates, largeWanted\);' -and
    $bannerSource -match 'HashSet<Agent> largeSet = new HashSet<Agent>\(largePicks\);' -and
    $bannerSource -match 'if \(!EquipLargeBanner\(bearer, weapon\)\)' -and
    $bannerSource -match 'smallPicks\.RemoveAll\(' -and
    $bannerSource -match 'private static void PrepareLargeBannerBearer\(Agent agent\)' -and
    $bannerSource -match 'agent\.RemoveEquippedWeapon\(slot\);' -and
    $bannerSource -match 'vlandia_sword_1_t2' -and
    $bannerSource -match 'private static List<Agent> PickSpreadAgents\(List<Agent> candidates, int wanted\)' -and
    $bannerSource -match 'int index = \(int\)\(\(i \+ 0\.5f\) \* ordered\.Count / wanted\);' -and
    $bannerSource -notmatch 'Agent bearer = SpawnOne\(mission, source, item\);' -and
    $bannerSource -notmatch 'MaintainBearerFormationPositions|SwitchUnitLocations|TeleportToPosition|BearerMaxSwapAttempts|_bearerTargetFile')
Check "战场人数超阈值改用大战场旗帜预设，并按秒删除落地无主旗帜（12:40 用户要求）" ($bannerSource -match 'ResolveBannerCounts\(mission\.Agents\.Count, out smallRatio, out largeMax\);' -and $bannerSource -match '大战场预设已启用' -and $bannerSource -match 'CountLarge\(largeCandidates\.Count, largeMax, largeItems\.Count\);' -and $bannerSource -match 'CountUncapped\(candidates\.Count, smallRatio, smallItems\.Count\);' -and $bannerSource -match 'mission\.OnItemDrop \+= OnBannerItemDropped;' -and $bannerSource -match 'CleanupDroppedBanners\(\);' -and $bannerSource -match 'mission\.ActiveMissionObjects' -and $bannerSource -match 'item\.RequestDeletionOnNextTick\(\);' -and $bannerSource -match 'mission\.OnItemDrop -= OnBannerItemDropped;')
Check "小旗直接背挂现有士兵，不克隆、不清武器、不显式持旗" (
    $bannerSource -match 'if \(!EquipSmallBanner\(source, item, banner\)\)' -and
    $bannerSource -match '小旗已背挂到现有士兵' -and
    $bannerSource -notmatch 'Agent clone = SpawnOne\(mission, source, item, false\)')
Check "旗帜视觉与词缀解耦：造旗不取词缀、计划不带 ModifierId、两端都传 null" (
    $bannerSource -notmatch 'BannerAffixBridge' -and
    $bannerSource -notmatch 'billModifierId' -and
    $bannerSource -notmatch 'ResolveModifier\(' -and
    $bannerSource -match 'new MissionWeapon\(item, null, banner\)' -and
    $bannerSource -match 'EquipSmallBanner\(source, item, banner\)' -and
    (Get-Content -Raw -Encoding UTF8 -Path (Join-Path $repo 'mods\CoopBattleImmersion\Battle\SmallBannerSync.cs')) -notmatch 'ModifierId')
Check "小旗按 Coop Agent GUID 生成计划并在接收端解析目标" (
    $bannerSource -match 'CoopMissionAccess\.TryGetAgentId\(mission, source, out agentId\)' -and
    $bannerSource -match 'SmallBannerSync\.Send\(plan, delegate' -and
    $bannerSource -match 'CoopMissionAccess\.TryGetAgent\(mission, agentId, out agent\)' -and
    $bannerSource -match 'new Banner\(entry\.BannerCode\)')
Check "旗帜计划仅在服务端确认后清除，失败与超时保留重试" (
    $bannerSource -match 'if \(ok && ReferenceEquals\(_outgoingSmallPlan, plan\)\)' -and
    $bannerSource -match '_smallPlanInFlight = false;' -and
    $bannerSource -match '_nextSmallPlanAttempt = _elapsed \+ \(ok \? 1f : 5f\);')
$subModuleSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $repo 'mods\CoopBattleImmersion\SubModule.cs')
$visualSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $repo 'mods\CoopBattleImmersion\Battle\BannerWeaponVisuals.cs')
Check "BannerFix 必需的布料模拟在装备旗帜前开启" (
    $bannerSource -match 'mission\.Scene\.SetClothSimulationState\(true\)' -and
    $bannerSource.IndexOf('SetClothSimulationState(true)') -lt $bannerSource.IndexOf('EquipPendingLargeBanners()'))
Check "每次装备旗帜前都重新开启布料模拟" (
    $bannerSource -match 'EnsureClothSimulation\(weapon\.Item\.StringId\)' -and
    $bannerSource -match 'EnsureClothSimulation\(item\.StringId\)' -and
    $bannerSource.IndexOf('EnsureClothSimulation(weapon.Item.StringId)') -lt $bannerSource.IndexOf('agent.EquipWeaponWithNewEntity(EquipmentIndex.ExtraWeaponSlot, ref weapon)'))
Check "布料可见性掩码修正接入大旗/小旗正式装备路径，探针仍不参与正式运行" (
    $bannerSource -match 'ReapplyClothVisibilityMasks\(\);' -and
    $bannerSource -match 'TrackClothVisibilityMask\(agent, weapon\.Item\.StringId\)' -and
    $bannerSource -match 'TrackClothVisibilityMask\(agent, item\.StringId\)' -and
    $bannerSource.IndexOf('TrackClothVisibilityMask(agent, weapon.Item.StringId)') -gt $bannerSource.IndexOf('agent.EquipWeaponWithNewEntity(EquipmentIndex.ExtraWeaponSlot, ref weapon)') -and
    $bannerSource -match 'DumpWeaponEntity\(target\.Agent, target\.ItemId\)' -and
    $bannerSource -match 'ExpireAt = _elapsed \+ ClothMaskRecheckSeconds' -and
    $bannerSource -notmatch 'RefreshAgentRenderer\(agent,' -and
    $bannerSource -notmatch 'BannerRenderProbe\.(Tick|Reset)\(' -and
    $subModuleSource -notmatch 'BannerSpawnDiagnostics\.Install\(\)')
Check "小旗 tableau 材质处理保留原回调并只处理 spear_banner 网格" (
    $subModuleSource -match 'BannerWeaponVisuals\.Install\(Cfg\)' -and
    $visualSource -match 'MissionWeapon\.OnGetWeaponDataHandler = Handler' -and
    $visualSource -match '_original\.Invoke\(ref data, weapon, isFemale, banner, batched\)' -and
    $visualSource -match 'IndexOf\("spear_banner", StringComparison\.OrdinalIgnoreCase\)' -and
    $visualSource -match 'BannerVisualExtensions\.GetTableauTextureSmall')
Check "大小旗都不绕过原生 WeaponData 构建或自造 tableau 材质" (
    $visualSource -notmatch 'PopulateModuleBannerData|CreateTableauMaterial' -and
    $visualSource -match 'private static void OnGetWeaponData[\s\S]*?_original\.Invoke')
Check "交给引擎建实体的子网格与材质引用全部释放（与 BannerFix 一致）" (
    $visualSource -match 'GetMeshAtIndex\(i\)' -and
    $visualSource -match '\(\(NativeObject\)mesh\)\.ManualInvalidate\(\)' -and
    $visualSource -match '\(\(NativeObject\)material\)\.ManualInvalidate\(\)' -and
    $visualSource -match 'StartsWith\("RYB_small_", StringComparison\.Ordinal\)')
Check "tableau 材质改用原版旗布样本重建，不再整面替换成裸材质副本" (
    $visualSource -notmatch 'ApplyVanillaMaterialProbe|CreateVanillaMaterialCopy|VanillaBannerMaterialName|VanillaPoleMaterialName' -and
    $visualSource -match 'VanillaSampleItemId = "standard_of_fury_t1"' -and
    $visualSource -match 'private static Material CreateVanillaTableauMaterial\(Banner banner, string sampleItemId\)' -and
    $visualSource -match 'string materialSample = item\.StringId\.StartsWith\("RYB_malfoy_banner_", StringComparison\.Ordinal\)' -and
    $visualSource -match 'CreateVanillaTableauMaterial\(banner, materialSample\)' -and
    $visualSource -match 'data\.TableauMaterial = tableauOverride' -and
    $visualSource -match 'GetMaterialShaderFlagMask\("use_tableau_blending", true\)' -and
    $visualSource -match 'SetTexture\(Material\.MBTextureType\.DiffuseMap2, texture\)' -and
    $visualSource -match 'DumpVisualData\(item, data, banner, batched, meshCount\)')
Check "小旗改用原版旗网格渲染（RYB 网格在武器实体里不渲染，02:10/02:35）" (
    $visualSource -match 'internal static void SwapToVanillaFlagMesh\(ref WeaponData data, string itemId\)' -and
    $visualSource -match 'data\.WeaponMesh = mesh' -and
    $visualSource -match '\(\(NativeObject\)replaced\)\.ManualInvalidate\(\)' -and
    $visualSource -match 'RYB_small_[\s\S]{0,600}?SwapToVanillaFlagMesh\(ref data, item\.StringId\)' -and
    $visualSource -match 'data\.ScaleFactor = SmallBannerScale' -and
    $visualSource -match 'private static float SmallBannerScale' -and $visualSource -match '_cfg\.BannerSmallScale' -and
    $visualSource -notmatch 'ApplyVanillaMeshForTest|MeshSwapItemId')
Check "大旗换用帝国第三档横杆吊旗网格并放大到 1.8 倍（04:31 用户选定，选型展台已撤）" (
    $visualSource -match 'RYB_malfoy_banner_[\s\S]{0,1500}?SwapToVanillaFlagMesh\(ref data, item\.StringId, LargeBannerSampleItemId\)' -and
    $visualSource -match 'private const string LargeBannerSampleItemId = "standard_of_discipline_t3"' -and
    $visualSource -match 'data\.ScaleFactor = LargeBannerScale' -and
    $visualSource -match 'private static float LargeBannerScale' -and $visualSource -match '_cfg\.BannerLargeScale' -and
    $visualSource -notmatch 'BuildHangingBannerMesh|CreateRodMesh|CreateHangingClothMesh|TryGetTableauUvRect|GetPixelData|TryDumpTableauTexture|SaveToFile|HangingPole|HangingBar|HangingCloth|SwapToRybMeshForTest|MeshTestCarrierItemId' -and
    $bannerSource -notmatch 'ShapeTest|banner-shape')
Check "大旗与小旗都按正面横向等间隔挑人，小旗不重复占用大旗手" (
    $bannerSource -match 'PickSpreadAgents\(largeCandidates, largeWanted\)' -and
    $bannerSource -match 'PickSpreadAgents\(candidates, smallWanted\)' -and
    $bannerSource -match 'HashSet<Agent> largeSet = new HashSet<Agent>\(largePicks\);' -and
    $bannerSource -match 'smallPicks\.RemoveAll\(')
Check "带长杆武器的母体选择对应 r 小旗变体" (
    $bannerSource -match 'SelectSmallBannerVariant\(source, item\)' -and
    $bannerSource -match 'WeaponClass\.OneHandedPolearm' -and
    $bannerSource -match 'WeaponClass\.TwoHandedPolearm' -and
    $bannerSource -match 'WeaponClass\.LowGripPolearm' -and
    $bannerSource -match 'item\.StringId \+ "r"')
$reflectType = Get-Type 'CoopBridge.CoopReflect'
$scopeFactory = $reflectType.GetMethod('CreateTransientEquipmentScope', $flags)
Check "CoopBridge 提供返回 IDisposable 的临时装备作用域工厂" (
    $null -ne $scopeFactory -and $scopeFactory.ReturnType -eq [IDisposable])
$effectType = Get-Type 'CoopBattleImmersion.BannerVisualEffect'
$effectId = [string]$effectType.GetField('Id', $flags).GetRawConstantValue()
Check "纯视觉 BannerEffect 使用固定 id" ($effectId -eq 'CoopVisualOnly')
$subModuleSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $repo 'mods\CoopBattleImmersion\SubModule.cs')
Check "OnGameStart 在旗帜 XML 加载前注册零增益效果" (
    $subModuleSource -match 'OnGameStart' -and $subModuleSource -match 'BannerVisualEffect\.EnsureRegistered\(\)')
$bannerItemsPath = Join-Path $repo 'mods\CoopBattleImmersion\ModuleTemplate\ModuleData\banner_items.xml'
[xml]$bannerItemsXml = Get-Content -Raw -Encoding UTF8 -Path $bannerItemsPath
$largeBanners = @($bannerItemsXml.Items.Item | Where-Object { $_.id -like 'RYB_malfoy_banner_*' })
Check "18 个大旗都引用有效零增益 id 且等级为 1" (
    $largeBanners.Count -eq 18 -and
    @($largeBanners | Where-Object { $_.ItemComponent.Banner.effect -ne 'CoopVisualOnly' -or $_.ItemComponent.Banner.banner_level -ne '1' }).Count -eq 0)
$smallBanners = @($bannerItemsXml.Items.Item | Where-Object { $_.id -match '^RYB_small_[0-8]$' })
$reversedBanners = @($bannerItemsXml.Items.Item | Where-Object { $_.id -match '^RYB_small_[0-8]r$' })
Check "9 种基础小旗与 9 个长杆背挂变体均已内置" (
    $smallBanners.Count -eq 9 -and $reversedBanners.Count -eq 9 -and
    @($reversedBanners | Where-Object { $_.item_holsters -ne 'polearm_back_2:polearm_back' }).Count -eq 0)
$variantPairsOk = $true
foreach ($reversed in $reversedBanners) {
    $base = $smallBanners | Where-Object { $_.id -eq $reversed.id.TrimEnd('r') } | Select-Object -First 1
    if ($null -eq $base -or $reversed.mesh -ne $base.mesh -or
        $reversed.ItemComponent.Weapon.OuterXml -ne $base.ItemComponent.Weapon.OuterXml -or
        $reversed.Flags.OuterXml -ne $base.Flags.OuterXml) {
        $variantPairsOk = $false
    }
}
Check "r 变体只反转背挂槽，网格、武器和 Flags 与基础小旗一致" $variantPairsOk

# 不得携带 RYB TPAC/RuntimeDataCache；大小旗必须使用原版网格。
$templateRoot = Join-Path $repo 'mods\CoopBattleImmersion\ModuleTemplate'
Check "模组模板不再携带 RYB 的 AssetPackages / RuntimeDataCache" (
    -not (Test-Path (Join-Path $templateRoot 'AssetPackages')) -and
    -not (Test-Path (Join-Path $templateRoot 'RuntimeDataCache')))
$requiredMeshes = @($bannerItemsXml.Items.Item | ForEach-Object { $_.mesh } | Sort-Object -Unique)
$vanillaBannerXml = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $BannerlordRoot 'Modules\SandBoxCore\ModuleData\items\banners.xml')
$unknownMeshes = @($requiredMeshes | Where-Object { $vanillaBannerXml -notmatch ('mesh="' + [regex]::Escape($_) + '"') })
Check ("全部物品网格名都指向原版 banners.xml（缺: " + ($unknownMeshes -join ',') + "）") ($unknownMeshes.Count -eq 0)
Check "大旗指向 empire_tier_3_banner、小旗指向 battania_tier_1_banner" (
    @($bannerItemsXml.Items.Item | Where-Object { $_.id -like 'RYB_malfoy_banner_*' -and $_.mesh -ne 'empire_tier_3_banner' }).Count -eq 0 -and
    @($bannerItemsXml.Items.Item | Where-Object { $_.id -like 'RYB_small_*' -and $_.mesh -ne 'battania_tier_1_banner' }).Count -eq 0)
Check "旗帜物品不带 prefab（与参考 mod 的物品定义一致）" (
    @($bannerItemsXml.Items.Item | Where-Object { $_.prefab }).Count -eq 0)
$stageModuleRoot = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $ModDll))
Check "构建产物不携带 AssetPackages / RuntimeDataCache" (
    -not (Test-Path (Join-Path $stageModuleRoot 'AssetPackages')) -and
    -not (Test-Path (Join-Path $stageModuleRoot 'RuntimeDataCache')))
$configSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $repo 'mods\CoopBattleImmersion\Config.cs')
$schemaSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $repo 'tools\manager\schema.json')
$templateSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $repo 'mods\CoopBattleImmersion\ModuleTemplate\ModuleData\immersion_config.txt')
Check "全场旗手硬上限已从代码、配置和管理器删除" (
    ($bannerSource + $configSource + $schemaSource + $templateSource + $subModuleSource) -notmatch 'BannerTotalMax|banner_total_max')
$countLarge = $bannerType.GetMethod('CountLarge', $flags)
$countUncapped = $bannerType.GetMethod('CountUncapped', $flags)
Check "大旗每个编队固定一面，与人数无关（2026-12-06 17:12 用户要求）" (
    $null -ne $countLarge -and
    $countLarge.Invoke($null, @(250, 1, 18)) -eq 1 -and
    $countLarge.Invoke($null, @(3, 1, 18)) -eq 1 -and
    $countLarge.Invoke($null, @(0, 1, 18)) -eq 0 -and
    $countLarge.Invoke($null, @(250, 0, 18)) -eq 0)
Check "大旗不再按比例取整（CountFor 已删除，改走 largeCandidates）" (
    $bannerSource -notmatch 'CountFor\(' -and
    $bannerSource -match 'CountLarge\(largeCandidates\.Count, largeMax, largeItems\.Count\)' -and
    $bannerSource -match 'CollectCandidates\(mission, formation, 0\)')
Check "小旗每 50 人一面、没有每编队上限（2026-12-06 用户要求）" (
    $null -ne $countUncapped -and
    $countUncapped.Invoke($null, @(250, 50, 9)) -eq 5 -and
    $countUncapped.Invoke($null, @(49, 50, 9)) -eq 0 -and
    $countUncapped.Invoke($null, @(250, 0, 9)) -eq 0)
Check "小旗每编队上限已从代码、配置、管理器和模板删除" (
    ($bannerSource + $configSource + $schemaSource + $templateSource) -notmatch 'BannerSmallMaxPerFormation|banner_small_max_per_formation' -and
    $bannerSource -match 'CountUncapped\(candidates\.Count, smallRatio, smallItems\.Count\);')

Write-Host "`n[7.1] 小旗计划同步" -ForegroundColor Cyan
$smallSyncSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $repo 'mods\CoopBattleImmersion\Battle\SmallBannerSync.cs')
$missionAccessType = Get-Type 'CoopBridge.CoopMissionAccess'
Check "中间层提供实例 id 与 Agent GUID 双向查询" (
    $null -ne $missionAccessType.GetMethod('InstanceId', $flags) -and
    $null -ne $missionAccessType.GetMethod('TryGetAgentId', $flags) -and
    $null -ne $missionAccessType.GetMethod('TryGetAgent', $flags))
Check "小旗使用固定文档 key，并在会话重置时清理" (
    $smallSyncSource -match 'DocKey = "cbi.small-banners"' -and
    $smallSyncSource -match 'Session\.OnReset' -and
    $smallSyncSource -match 'Plans\.Clear\(\)' -and
    $smallSyncSource -match 'BattleOrder\.Clear\(\)')
Check "服务端校验请求者、保存整份计划并发布，客户端注册 OnDoc" (
    $smallSyncSource -match 'string\.IsNullOrEmpty\(request\.Actor\)' -and
    $smallSyncSource -match 'SyncKernel\.On\(RequestKind, HandleRequest\)' -and
    $smallSyncSource -match 'SyncKernel\.OnDoc\(DocKey, ApplyDoc\)' -and
    $smallSyncSource -match 'SyncKernel\.Publish\(DocKey')
Check "小旗文档 handler 明确区分永久拒绝与成功应用" (
    $smallSyncSource -match 'SyncDocResult ApplyDoc\(SyncDoc doc\)' -and
    $smallSyncSource -match 'return SyncDocResult\.Rejected;' -and
    $smallSyncSource -match 'return SyncDocResult\.Applied;')
Check "SubModule 初始化并逐帧派发同步内核" (
    $subModuleSource -match 'SyncKernel\.Init\("battleImmersion"\)' -and
    $subModuleSource -match 'SmallBannerSync\.Install\(\)' -and
    $subModuleSource -match 'SyncKernel\.Tick\(\)')

$smallEntryType = Get-Type 'CoopBattleImmersion.SmallBannerEntry'
$smallPlanType = Get-Type 'CoopBattleImmersion.SmallBannerPlan'
$smallEntry = [Activator]::CreateInstance($smallEntryType, $true)
$entryGuid = [guid]'12345678-1234-1234-1234-123456789abc'
$smallEntryType.GetField('AgentId', $flags).SetValue($smallEntry, $entryGuid.ToString())
$smallEntryType.GetField('ItemId', $flags).SetValue($smallEntry, 'RYB_small_3r')
$smallEntryType.GetField('BannerCode', $flags).SetValue($smallEntry, '1.2.3.4|测试:旗帜')
$smallPlan = [Activator]::CreateInstance($smallPlanType, $true)
$smallPlanType.GetField('InstanceId', $flags).SetValue($smallPlan, 'battle-instance-1')
$smallPlanType.GetField('Entries', $flags).GetValue($smallPlan).Add($smallEntry)
$encodedPlan = [string]$smallPlanType.GetMethod('Encode', $flags).Invoke($smallPlan, [object[]]@())
$decodedPlan = $smallPlanType.GetMethod('Decode', $flags).Invoke($null, [object[]]@($encodedPlan))
$decodedEntries = $smallPlanType.GetField('Entries', $flags).GetValue($decodedPlan)
$decodedEntry = $decodedEntries[0]
Check "小旗计划可无损往返（含 GUID、r 变体、中文与分隔符）" (
    $null -ne $decodedPlan -and
    $smallPlanType.GetField('InstanceId', $flags).GetValue($decodedPlan) -eq 'battle-instance-1' -and
    $decodedEntries.Count -eq 1 -and
    $smallEntryType.GetField('AgentId', $flags).GetValue($decodedEntry) -eq $entryGuid.ToString() -and
    $smallEntryType.GetField('ItemId', $flags).GetValue($decodedEntry) -eq 'RYB_small_3r' -and
    $smallEntryType.GetField('BannerCode', $flags).GetValue($decodedEntry) -eq '1.2.3.4|测试:旗帜')

$smallSyncType = Get-Type 'CoopBattleImmersion.SmallBannerSync'
$syncDocType = Get-Type 'CoopBridge.Sync.SyncDoc'
$syncWriterType = Get-Type 'CoopBridge.Sync.SyncWriter'
$syncReaderType = Get-Type 'CoopBridge.Sync.SyncReader'
$smallDocWriter = [Activator]::CreateInstance($syncWriterType, $true)
[void]$smallDocWriter.AddList([string[]]@($encodedPlan))
$smallDocPayload = $smallDocWriter.Encode()
$smallDoc = [Activator]::CreateInstance($syncDocType, $true)
$smallDoc.Key = 'cbi.small-banners'
$smallDoc.Rev = 1
$smallDoc.Payload = $smallDocPayload
$smallDoc.Body = $syncReaderType.GetMethod('Parse', $flags).Invoke($null, @($smallDocPayload))
$plans = $smallSyncType.GetField('Plans', $flags).GetValue($null)
$battleOrder = $smallSyncType.GetField('BattleOrder', $flags).GetValue($null)
$plans.Clear()
$battleOrder.Clear()
$smallApply = $smallSyncType.GetMethod('ApplyDoc', $flags)
$smallApplied = $smallApply.Invoke($null, @($smallDoc))
$smallAppliedOk = $smallApplied.ToString() -eq 'Applied' -and $plans.Count -eq 1 `
    -and $plans.ContainsKey('battle-instance-1') -and $battleOrder.Count -eq 1
$badDocWriter = [Activator]::CreateInstance($syncWriterType, $true)
[void]$badDocWriter.AddList([string[]]@('not-a-plan'))
$badDoc = [Activator]::CreateInstance($syncDocType, $true)
$badDoc.Key = 'cbi.small-banners'
$badDoc.Rev = 2
$badDoc.Payload = $badDocWriter.Encode()
$badDoc.Body = $syncReaderType.GetMethod('Parse', $flags).Invoke($null, @($badDoc.Payload))
$smallRejected = $smallApply.Invoke($null, @($badDoc))
Check "小旗文档 Applied 替换计划，Rejected 不破坏现有计划" (
    $smallAppliedOk -and $smallRejected.ToString() -eq 'Rejected' -and $plans.Count -eq 1)
$plans.Clear()
$battleOrder.Clear()

# 词缀已与小旗计划解耦：字段形状固定为 3 个，网络帧随之缩短。
$entryFields = @($smallEntryType.GetFields($flags) | ForEach-Object { $_.Name } | Sort-Object)
Check "SmallBannerEntry 只有 AgentId/ItemId/BannerCode 三个字段（词缀已解耦）" (
    ($entryFields -join ',') -eq 'AgentId,BannerCode,ItemId')

# 最长合法 ItemId（128 字节上限）仍能穿过网络编解码。
$longItemId = 'RYB_small_' + ('x' * 118)
$smallEntryType.GetField('ItemId', $flags).SetValue($smallEntry, $longItemId)
$longPayload = [string]$smallEntryType.GetMethod('Encode', $flags).Invoke($smallEntry, [object[]]@())
$longDecoded = $smallEntryType.GetMethod('Decode', $flags).Invoke($null, [object[]]@($longPayload))
Check "最长合法小旗 ItemId（128）可穿过编解码" (
    $null -ne $longDecoded -and $smallEntryType.GetField('ItemId', $flags).GetValue($longDecoded) -eq $longItemId)

$smallEntryType.GetField('AgentId', $flags).SetValue($smallEntry, 'not-a-guid')
$badEntryPayload = [string]$smallEntryType.GetMethod('Encode', $flags).Invoke($smallEntry, [object[]]@())
$decodedBadEntry = $smallEntryType.GetMethod('Decode', $flags).Invoke($null, [object[]]@($badEntryPayload))
Check "非法 Agent GUID 被整条拒绝" ($null -eq $decodedBadEntry)

Write-Host "`n[8] CoopBridge 接入" -ForegroundColor Cyan
$bridgeTypes = @('CoopBridge.Log', 'CoopBridge.Env', 'CoopBridge.Paths', 'CoopBridge.Session',
                 'CoopBridge.Cfg', 'CoopBridge.CfgSection', 'CoopBridge.CoopReflect')
$missingBridge = @($bridgeTypes | Where-Object { $null -eq $asm.GetType($_, $false) })
Check ("CoopBridge 源码级编入（Log/Env/Paths/Session/Cfg/CfgSection/CoopReflect，缺: " + ($missingBridge -join ',') + ")") ($missingBridge.Count -eq 0)

$envType = $asm.GetType('CoopBridge.Env', $false)
$isServerProp = if ($null -ne $envType) { $envType.GetProperty('IsServer', $flags) } else { $null }
Check "CoopBridge.Env.IsServer 是 bool 属性（服务器分流用）" ($null -ne $isServerProp -and $isServerProp.PropertyType -eq [bool])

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

# 缺 battleImmersion 段必须回退 ModuleData 模板；模板已存在时不得重复生成。
$emptyCoop = Join-Path $logDir 'coopdata-empty'
New-Item -ItemType Directory -Force -Path $emptyCoop | Out-Null
$env:COOPDATA_DIR = $emptyCoop
$fallbackArgs = [object[]]::new(1)
$fallbackCfg = $loadMethod.Invoke($null, $fallbackArgs)
Check "段缺失时退回 ModuleData 模板: player_horn_small = 50" ($cfgType.GetField('PlayerHornSmall', $flags).GetValue($fallbackCfg) -eq 50)
Check "模板已存在时 created = false（不重复生成）" ($fallbackArgs[0] -eq $false)

# 本机音画必须有服务器守卫；host-only 功能必须判 host。
$modDir = Join-Path $repo 'mods\CoopBattleImmersion'
$behaviorSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $modDir 'Battle\ImmersionMissionBehavior.cs')
Check "行为用 Env.IsServer 早退（服务器不播音画）" ($behaviorSource -match 'Env\.IsServer')
Check "行为持有 _server 守卫字段" ($behaviorType.GetField('_server', $flags) -ne $null -and $behaviorSource -match '_server')
$hornSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $modDir 'Battle\HornPlayer.cs')
Check "HornPlayer.Play 带服务器兜底守卫" ($hornSource -match 'Env\.IsServer')
Check "3D 号角 invalid/失败/异常释放，成功才保留到延时释放" (
    $hornSource -match 'bool retained = false;' -and
    $hornSource -match 'finally' -and
    $hornSource -match '!retained && soundEvent != null' -and
    $hornSource -match 'retained = true;' -and
    $hornSource -match '_playing\.Add')
$shoutSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $modDir 'Battle\ShoutPlayer.cs')
Check "ShoutPlayer.QueueCharge 带服务器兜底守卫" ($shoutSource -match 'Env\.IsServer')
$probeSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $modDir 'Battle\BattleHostProbe.cs')
Check "host 判定走 CoopReflect（无裸 Type.GetType / GetProperty 调用）" (
    ($probeSource -match 'CoopReflect\.FindType') -and
    ($probeSource -notmatch 'Type\.GetType\(') -and
    ($probeSource -notmatch '\.GetProperty\('))
Check "host 判定失败会写「按非 host 处理」" ($probeSource -match '按非 host 处理')

Write-Host "`n[9] 增量色板与颜色持久化" -ForegroundColor Cyan
$stageRoot = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $ModDll))
$xmlPath = Join-Path $stageRoot 'ModuleData\banner_icons.xml'
Check "stage 含增量 banner_icons.xml" (Test-Path -LiteralPath $xmlPath)
$sourceXml = Join-Path $modDir 'ModuleTemplate\ModuleData\banner_icons.xml'
Check "stage 色板与正式源码逐字节一致" (
    (Test-Path -LiteralPath $sourceXml) -and
    (Get-FileHash -LiteralPath $xmlPath -Algorithm SHA256).Hash -eq (Get-FileHash -LiteralPath $sourceXml -Algorithm SHA256).Hash)

$xsdPath = Join-Path $BannerlordRoot 'XmlSchemas\BannerIcons.xsd'
if ((Test-Path -LiteralPath $xmlPath) -and (Test-Path -LiteralPath $xsdPath)) {
    try {
        $schemas = New-Object System.Xml.Schema.XmlSchemaSet
        [void]$schemas.Add($null, $xsdPath)
        $settings = New-Object System.Xml.XmlReaderSettings
        $settings.ValidationType = [System.Xml.ValidationType]::Schema
        $settings.Schemas = $schemas
        $schemaErrors = New-Object System.Collections.Generic.List[string]
        $handler = [System.Xml.Schema.ValidationEventHandler] { param($s, $e) $schemaErrors.Add($e.Severity.ToString() + ': ' + $e.Message) }
        $settings.add_ValidationEventHandler($handler)
        $reader = [System.Xml.XmlReader]::Create($xmlPath, $settings)
        while ($reader.Read()) { }
        $reader.Close()
        Check "色板通过游戏 BannerIcons.xsd" ($schemaErrors.Count -eq 0) ([string]::Join('; ', $schemaErrors))
    } catch {
        Check "色板通过游戏 BannerIcons.xsd" $false $_.Exception.Message
    }
} else {
    Check "游戏 BannerIcons.xsd 与色板均存在" $false ($xsdPath + ' / ' + $xmlPath)
}

$colorDoc = New-Object System.Xml.XmlDocument
$colorDoc.Load($xmlPath)
$root = $colorDoc.DocumentElement
$firstChild = $null
foreach ($node in $root.ChildNodes) { $firstChild = $node; break }
Check "base 首子节点是 BannerIconData" ($null -ne $firstChild -and $firstChild.NodeType -eq 'Element' -and $firstChild.Name -eq 'BannerIconData')
Check "色板没有会顶掉首子节点的 XML 注释" ($colorDoc.SelectNodes('//comment()').Count -eq 0)
$colors = @($colorDoc.GetElementsByTagName('Color'))
$ids = @($colors | ForEach-Object { [int]$_.GetAttribute('id') })
Check "保留原 55 条新增颜色" ($colors.Count -eq 55) ("count=" + $colors.Count)
Check "颜色 id 连续为 1000..1054" (($ids -join ',') -eq ((1000..1054) -join ','))
Check "颜色 id 无重复" (@($ids | Group-Object | Where-Object Count -gt 1).Count -eq 0)
$badColor = @($colors | Where-Object {
    $_.GetAttribute('hex') -notmatch '^0x[0-9a-fA-F]{8}$' -or
    ($_.GetAttribute('player_can_choose_for_background') -ne 'true' -and $_.GetAttribute('player_can_choose_for_sigil') -ne 'true')
})
Check "每条颜色 hex 合法且至少一个列表可选" ($badColor.Count -eq 0)
$stockXml = Join-Path $BannerlordRoot 'Modules\Native\ModuleData\banner_icons.xml'
if (Test-Path -LiteralPath $stockXml) {
    $stockDoc = New-Object System.Xml.XmlDocument
    $stockDoc.Load($stockXml)
    $stockIds = @($stockDoc.GetElementsByTagName('Color') | ForEach-Object { [int]$_.GetAttribute('id') })
    Check "新增 id 与 Native 原版完全不重叠" (@($ids | Where-Object { $stockIds -contains $_ }).Count -eq 0)
} else {
    Check "Native 原版色板存在" $false $stockXml
}

$stageSub = Join-Path $stageRoot 'SubModule.xml'
[xml]$subXml = Get-Content -LiteralPath $stageSub -Raw -Encoding UTF8
$xmlNodes = @($subXml.Module.Xmls.XmlNode)
$bannerNode = $xmlNodes | Where-Object { $_.XmlName.id -eq 'BannerIcons' } | Select-Object -First 1
Check "SubModule 声明 BannerIcons -> banner_icons" ($null -ne $bannerNode -and $bannerNode.XmlName.path -eq 'banner_icons')
Check "BannerIcons 不限 GameType（双端均加载）" ($null -ne $bannerNode -and $null -eq $bannerNode.IncludedGameTypes)
$serverNone = @($subXml.Module.SubModules.SubModule.Tags.Tag | Where-Object { $_.key -eq 'DedicatedServerType' -and $_.value -eq 'none' })
Check "服务端不再被 DedicatedServerType=none 排除" ($serverNone.Count -eq 0)
$csproj = [xml](Get-Content -LiteralPath (Join-Path $modDir 'CoopBattleImmersion.csproj') -Raw -Encoding UTF8)
$csprojVersion = [string]$csproj.Project.PropertyGroup.Version
Check "csproj / SubModule / 程序集版本一致" (
    $subXml.Module.Version.value -eq ('v' + $csprojVersion) -and
    $asm.GetName().Version.ToString() -eq ($csprojVersion + '.0'))

$paletteType = Get-Type 'CoopBattleImmersion.PaletteCheck'
$firstId = [int]$paletteType.GetField('FirstOwnId', $flags).GetRawConstantValue()
Check "PaletteCheck.FirstOwnId 与 XML 对齐" ($firstId -eq 1000)
try {
    $shipped = [int]$paletteType.GetMethod('ShippedColorCount', $flags).Invoke($null, [object[]]@())
    Check "PaletteCheck 能读全部 55 条" ($shipped -eq 55) ("got=" + $shipped)
    $paletteType.GetMethod('Tick', $flags).Invoke($null, [object[]]@()) | Out-Null
    $paletteType.GetMethod('Reset', $flags).Invoke($null, [object[]]@()) | Out-Null
    Check "无战役时 PaletteCheck.Tick/Reset 不抛异常" $true
} catch {
    Check "PaletteCheck 运行期方法不抛异常" $false $_.Exception.Message
}

$store = Get-Type 'CoopBattleImmersion.BannerColorStore'
$entryType = Get-Type 'CoopBattleImmersion.BannerColorEntry'
$entry = [Activator]::CreateInstance($entryType)
$entryType.GetField('ClanId', $flags).SetValue($entry, 'clan_player')
$entryType.GetField('Background', $flags).SetValue($entry, [System.UInt32]::MaxValue)
$entryType.GetField('Icon', $flags).SetValue($entry, [System.UInt32]2864434397)
$encoded = [string]$store.GetMethod('Encode', $flags).Invoke($null, [object[]]@($entry))
Check "颜色记录编码为固定十六进制" ($encoded -eq 'clan_player|FFFFFFFF|AABBCCDD') $encoded
$decodeArgs = [object[]]@($encoded, $null)
$decodedOk = [bool]$store.GetMethod('TryDecode', $flags).Invoke($null, $decodeArgs)
$decoded = $decodeArgs[1]
Check "颜色记录可无损往返" ($decodedOk -and $entryType.GetField('ClanId', $flags).GetValue($decoded) -eq 'clan_player' -and $entryType.GetField('Background', $flags).GetValue($decoded) -eq [System.UInt32]::MaxValue -and $entryType.GetField('Icon', $flags).GetValue($decoded) -eq [System.UInt32]2864434397)
$badArgs = [object[]]@('clan_player|xyz|00000000', $null)
Check "坏颜色记录被拒绝" (-not [bool]$store.GetMethod('TryDecode', $flags).Invoke($null, $badArgs))

$replace = $store.GetMethod('ReplaceFrom', $flags)
$snapshot = $store.GetMethod('Snapshot', $flags)
$dupes = New-Object 'System.Collections.Generic.List[string]'
$dupes.Add('clan_a|00000001|00000003')
$dupes.Add('bad-record')
$dupes.Add('clan_a|00000002|00000004')
$invalid = [int]$replace.Invoke($null, [object[]]@(,$dupes.PSObject.BaseObject))
$saved = [System.Collections.Generic.List[string]]$snapshot.Invoke($null, [object[]]@())
Check "同家族保留最后一条且跳过坏记录" ($invalid -eq 1 -and $saved.Count -eq 1 -and $saved[0] -eq 'clan_a|00000002|00000004')

$many = New-Object 'System.Collections.Generic.List[string]'
for ($i = 0; $i -lt 300; $i++) { $many.Add(('c' + $i + '|00000001|00000002')) }
[void]$replace.Invoke($null, [object[]]@(,$many.PSObject.BaseObject))
$saved = [System.Collections.Generic.List[string]]$snapshot.Invoke($null, [object[]]@())
$maxRecords = [int]$store.GetField('MaxRecords', $flags).GetRawConstantValue()
Check "存档记录最多 256 条" ($maxRecords -eq 256 -and $saved.Count -eq 256) ("count=" + $saved.Count)
Check "超上限只丢最旧记录" ($saved[0].StartsWith('c44|') -and $saved[255].StartsWith('c299|'))
Check "记录总长度远离存档 int16 上限" (([string]::Join("`n", $saved)).Length -lt 32767)
$store.GetMethod('Reset', $flags).Invoke($null, [object[]]@()) | Out-Null

$patch = Get-Type 'CoopBattleImmersion.BannerColorPersistence'
$target = [TaleWorlds.CampaignSystem.Clan].GetMethod('UpdateBannerColor', $flags, $null, [Type[]]@([System.UInt32], [System.UInt32]), $null)
Check "Harmony 目标签名存在: Clan.UpdateBannerColor(uint,uint)" ($null -ne $target)
$postfix = $patch.GetMethod('UpdateBannerColorPostfix', $flags)
$postParams = if ($null -ne $postfix) { @($postfix.GetParameters()) } else { @() }
Check "postfix 形状为 (Clan,uint,uint)" ($postParams.Count -eq 3 -and $postParams[0].ParameterType -eq [TaleWorlds.CampaignSystem.Clan] -and $postParams[1].ParameterType -eq [System.UInt32] -and $postParams[2].ParameterType -eq [System.UInt32])
$behavior = Get-Type 'CoopBattleImmersion.BannerColorBehavior'
Check "颜色行为继承 CampaignBehaviorBase" ($behavior.BaseType.FullName -eq 'TaleWorlds.CampaignSystem.CampaignBehaviorBase')
Check "颜色行为实现 SyncData 与 RegisterEvents" ($null -ne $behavior.GetMethod('SyncData', $flags) -and $null -ne $behavior.GetMethod('RegisterEvents', $flags))
$source = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $modDir 'BannerColorPersistence.cs')
Check "存档键固定且恢复监听 OnGameLoadFinished" ($source.Contains('CBI_BannerColorRecords') -and $source.Contains('CampaignEvents.OnGameLoadFinishedEvent.AddNonSerializedListener'))
Check "恢复同时处理 Kingdom 与 ClanOriginalBanner" ($source.Contains('set_PrimaryBannerColor') -and $source.Contains('set_SecondaryBannerColor') -and $source.Contains('clan.ClanOriginalBanner'))
Check "SubModule 注册颜色行为并始终安装记录补丁" ($subModuleType.GetMethod('OnGameStart', $flags) -ne $null)

Check "本地颜色记录文件落在 CoopData 下" ($source.Contains('banner-colors.txt') -and $source.Contains('Paths.DataRoot') -and $source.Contains('CoopBattleImmersion'))
Check "颜色记录有本地读写入口" ($null -ne $store.GetMethod('SaveToDisk', $flags) -and $null -ne $store.GetMethod('LoadFromDisk', $flags) -and $null -ne $store.GetMethod('MergeFrom', $flags))
Check "恢复与本地文件合并共用 MergeFrom" ($source.Contains('return MergeFrom(encoded);') -and $source.Contains('int invalid = BannerColorStore.MergeFrom(records);'))
Check "客户端记录本机、服务端记录真人玩家家族，恢复时不回写" ($null -ne $patch.GetMethod('ShouldRecordClan', $flags) -and $source.Contains('if (_applying || !ShouldRecordClan(__instance))') -and $source.Contains('if (Env.IsServer)') -and $source.Contains('PlayerProbe.Of(clan) == PlayerKind.Player') -and $source.Contains('BannerColorStore.SaveToDisk();'))
Check "本地文件仅客户端读写，服务端只恢复当前存档" ([regex]::IsMatch($source, 'if \(Env.IsClient\)\s*\{\s*BannerColorStore.LoadFromDisk\(\);') -and [regex]::IsMatch($source, 'if \(Env.IsClient\)\s*\{\s*BannerColorStore.SaveToDisk\(\);') -and $source.Contains('BannerColorPersistence.RestoreAll();'))
Check "有王国时底色沿用王国色，只恢复徽记色" ($source.Contains('kingdom == null ? entry.Background : clan.Color') -and $source.Contains('if (kingdom == null)'))
Check "记录日志不受 debug_log 开关影响" ($source.Contains('Log.Info("[banner-color] 记录 "'))

Write-Host "`n[战斗规则] Combat\ 四条规则" -ForegroundColor Cyan
$combatConfigType = Get-Type 'CoopBattleImmersion.CombatConfig'
$parseCombat = $combatConfigType.GetMethod('ParseText', $flags)
$combatText = "enabled = true`nstagger_shock_threshold = 7`ncouch_break_min_shield_damage = 150`ncouch_break_radius = 6.5`nspear_crush_shield_chance = 80`nspear_crush_large_shield_chance = 25`ncharge_damage_enabled = true`ncharge_damage_multiplier = 2.5`nbogus_combat_key = 1"
$combatArgs = [object[]]::new(2)
$combatArgs[0] = $combatText
$combatCfg = $parseCombat.Invoke($null, $combatArgs)
Check "CombatConfig 解析（力度阈值 / 盾伤阈值 / 半径 / 破防概率 / 冲撞倍率）" `
    ($null -ne $combatCfg -and [math]::Abs($combatCfg.StaggerShockThreshold - 7) -lt 0.001 -and $combatCfg.CouchMinShieldDamage -eq 150 -and [math]::Abs($combatCfg.CouchRadius - 6.5) -lt 0.001 -and $combatCfg.SpearCrushShieldChance -eq 80 -and $combatCfg.SpearCrushLargeShieldChance -eq 25 -and $combatCfg.ChargeDamageEnabled -and [math]::Abs($combatCfg.ChargeDamageMultiplier - 2.5) -lt 0.001)
Check "CombatConfig 报出未知键" ($null -ne $combatArgs[1] -and @($combatArgs[1]).Count -eq 1)

$agentType = [TaleWorlds.MountAndBlade.Agent]
$blowType = [TaleWorlds.MountAndBlade.Blow]
$acdType = [TaleWorlds.MountAndBlade.AttackCollisionData]
$handleBlow = $agentType.GetMethod('HandleBlow', $flags, $null, [Type[]]@($blowType.MakeByRefType(), $acdType.MakeByRefType()), $null)
Check "Harmony 目标存在: Agent.HandleBlow(ref Blow, in AttackCollisionData)" ($null -ne $handleBlow)
$shieldDamaged = $agentType.GetMethod('OnShieldDamaged', $flags, $null, [Type[]]@([TaleWorlds.Core.EquipmentIndex], [int]), $null)
Check "Harmony 目标存在: Agent.OnShieldDamaged(EquipmentIndex,int)" ($null -ne $shieldDamaged)

$mcmh = [TaleWorlds.MountAndBlade.MissionCombatMechanicsHelper]
$crushSig = [Type[]]@(
    $agentType, $agentType, [TaleWorlds.MountAndBlade.CombatCollisionResult], [int], [bool],
    [TaleWorlds.Core.StrikeType], [TaleWorlds.MountAndBlade.Agent+UsageDirection], [single], [single],
    [bool], [bool], [bool],
    [single].MakeByRefType(), [single].MakeByRefType(), [bool].MakeByRefType(), [bool].MakeByRefType()
)
$defendTarget = $mcmh.GetMethod('GetDefendCollisionResults', $flags, $null, $crushSig, $null)
Check "Harmony 目标存在: GetDefendCollisionResults(16 参，含 ref crushedThrough)" ($null -ne $defendTarget)

$blowDamageSig = [Type[]]@(
    [TaleWorlds.MountAndBlade.AttackInformation].MakeByRefType(), $acdType.MakeByRefType(),
    [TaleWorlds.Core.WeaponComponentData], [TaleWorlds.Core.DamageTypes], [single], [int], [bool],
    [int].MakeByRefType(), [int].MakeByRefType(), [bool].MakeByRefType()
)
$blowDamage = $mcmh.GetMethod('ComputeBlowDamage', $flags, $null, $blowDamageSig, $null)
Check "Harmony 目标存在: ComputeBlowDamage(10 参，含 out inflictedDamage)" ($null -ne $blowDamage)

Check "补丁类齐备（Stagger / ShieldDamage / Crush / Charge）" `
    ($null -ne (Get-Type 'CoopBattleImmersion.Combat.StaggerFeature+StaggerPatch') -and
     $null -ne (Get-Type 'CoopBattleImmersion.Combat.CouchBreakFeature+ShieldDamagePatch') -and
     $null -ne (Get-Type 'CoopBattleImmersion.Combat.SpearCrushFeature+CrushPatch') -and
     $null -ne (Get-Type 'CoopBattleImmersion.Combat.ChargeDamageFeature+ChargePatch'))

$subSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $modDir 'SubModule.cs')
Check "SubModule 安装战斗规则并加 MissionBehavior" `
    ($subSource.Contains('Combat.CombatSetup.Install();') -and $subSource.Contains('Combat.CombatSetup.OnMissionBehaviorInitialize(mission);') -and $subSource.Contains('Combat.CombatSetup.OnSessionReset();'))
$setupSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $modDir 'Combat\CombatSetup.cs')
Check "服务端只读配置、补丁只在客户端装" `
    ($setupSource.Contains('if (Env.IsServer)') -and $setupSource.Contains('StaggerFeature.Install(_rules)') -and $setupSource.Contains('CouchBreakFeature.Install(_rules)') -and $setupSource.Contains('SpearCrushFeature.Install(_rules)') -and $setupSource.Contains('ChargeDamageFeature.Install(_rules)'))
$combatCfgSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $modDir 'Combat\CombatConfig.cs')
Check "配置段 battleImmersionCombat、模板 combat_config.txt" `
    ($combatCfgSource.Contains('Cfg.Load("battleImmersionCombat"') -and $combatCfgSource.Contains('"combat_config.txt"'))
$couchSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $modDir 'Combat\CouchBreakFeature.cs')
Check "击倒动作通道自检（Fall / StrikeKnockBack）" `
    ($couchSource.Contains('Agent.ActionCodeType.Fall') -and $couchSource.Contains('Agent.ActionCodeType.StrikeKnockBack') -and $couchSource.Contains('GetCurrentActionType(0)'))
Check "击倒那 1 点伤害立刻还原" ($couchSource.Contains('victim.Health = healthBefore'))
$staggerSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $modDir 'Combat\StaggerFeature.cs')
Check "硬直那 1 点伤害立刻还原（用 __state 传参防重入）" ($staggerSource.Contains('__instance.Health = __state'))
$chargeSource = Get-Content -Raw -Encoding UTF8 -Path (Join-Path $modDir 'Combat\ChargeDamageFeature.cs')
Check "冲撞倍率默认关、默认 1.0、不带战役 2.5 系数" `
    ($combatCfgSource.Contains('ChargeDamageEnabled = false') -and $combatCfgSource.Contains('ChargeDamageMultiplier = 1f') -and
     -not $chargeSource.Contains('Campaign') -and $chargeSource.Contains('IsHorseCharge'))
Check "Charge 与 Couch 补丁正确挂在 Postfix（prefixName 传 null）" `
    ($chargeSource.Contains('typeof(ChargePatch), null, "Postfix"') -and $couchSource.Contains('typeof(ShieldDamagePatch), null, "Postfix"'))
Check "破盾找骑手只认敌对队伍（IsEnemyOf）" ($couchSource.Contains('IsEnemyOf(victim.Team)'))
Check "跨场战斗复位硬直与破盾冷却" `
    ($couchSource.Contains('_lastKnockTime = -1000f') -and $staggerSource.Contains('Cooldowns.Clear()') -and $setupSource.Contains('StaggerFeature.Clear()'))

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
