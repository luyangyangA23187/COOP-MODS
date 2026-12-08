
param(
    [string]$BannerlordRoot = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$ModDll = ''
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrEmpty($ModDll)) {
    $ModDll = Join-Path $repo 'mods\MultipleFix\stage\MultipleFix\bin\Win64_Shipping_Client\MultipleFix.dll'
}
if (-not (Test-Path $ModDll)) {
    throw "MultipleFix.dll not found: $ModDll (run mods\MultipleFix\build.ps1 first)"
}

$gameBin = Join-Path $BannerlordRoot 'bin\Win64_Shipping_Client'
$coopBin = Join-Path $BannerlordRoot 'Modules\Coop\bin\Win64_Shipping_Client'
$sandBoxBin = Join-Path $BannerlordRoot 'Modules\SandBox\bin\Win64_Shipping_Client'
if (-not (Test-Path (Join-Path $gameBin 'TaleWorlds.CampaignSystem.dll'))) {
    throw "game assemblies not found under $gameBin"
}

$logDir = Join-Path ([System.IO.Path]::GetTempPath()) ('multiplefix-selftest-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

$env:MULTIPLEFIX_LOG_DIR = $logDir

$resolver = [System.ResolveEventHandler] {
    param($sender, $eventArgs)
    $simple = (New-Object System.Reflection.AssemblyName($eventArgs.Name)).Name
    foreach ($dir in @($gameBin, $coopBin, $sandBoxBin)) {
        $candidate = Join-Path $dir ($simple + '.dll')
        if (Test-Path $candidate) {
            return [System.Reflection.Assembly]::LoadFrom($candidate)
        }
    }
    return $null
}
[System.AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)

foreach ($name in @('TaleWorlds.Library', 'TaleWorlds.Core', 'TaleWorlds.ObjectSystem',
                    'TaleWorlds.Localization', 'TaleWorlds.MountAndBlade', 'TaleWorlds.CampaignSystem')) {
    [void][System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin ($name + '.dll')))
}

# 必须预加载 Coop 的 0Harmony，否则验证不到真实加载顺序。
$harmonyPath = Join-Path $coopBin '0Harmony.dll'
if (Test-Path $harmonyPath) {
    [void][System.Reflection.Assembly]::LoadFrom($harmonyPath)
    Write-Host ("0Harmony: " + $harmonyPath) -ForegroundColor DarkGray
}

# 加载 GameInterface 才能覆盖 Coop 玩家判定；版本不兼容时只能跳过该路径。
$gameInterfacePath = Join-Path $coopBin 'GameInterface.dll'
if (Test-Path $gameInterfacePath) {
    try {
        [void][System.Reflection.Assembly]::LoadFrom($gameInterfacePath)
        Write-Host ("GameInterface: " + $gameInterfacePath) -ForegroundColor DarkGray
    } catch {
        Write-Host ("GameInterface load skipped: " + $_.Exception.Message) -ForegroundColor DarkYellow
    }
}
$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
Write-Host ("assembly: " + $asm.GetName().Name + " " + $asm.GetName().Version) -ForegroundColor DarkGray

$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'

$logFile = Join-Path $logDir 'multiple_fix.log'
$logType = $asm.GetType('CoopBridge.Log', $true)
$logType.GetMethod('Init', $flags).Invoke($null, [object[]]@([string]'MultipleFix', [string]$logFile, [bool]$true)) | Out-Null

$cfgType = $asm.GetType('MultipleFix.Config', $true)
$cfg = [Activator]::CreateInstance($cfgType, $true)
$cfgType.GetField('ClanPartyInitialTroops', $flags).SetValue($cfg, $true)
$cfgType.GetField('ClanPartyLocalRecruit', $flags).SetValue($cfg, $true)
$cfgType.GetField('ClanRecruitRadiusDays', $flags).SetValue($cfg, [float]1.5)
$cfgType.GetField('ClanRecruitMaxFill', $flags).SetValue($cfg, [float]0.95)
$cfgType.GetField('MercenaryCanCreateArmy', $flags).SetValue($cfg, $true)
$cfgType.GetField('PlayerClanNoGarrisonDonate', $flags).SetValue($cfg, $true)
$cfgType.GetField('NpcNoConscriptPlayerParties', $flags).SetValue($cfg, $true)

$subType = $asm.GetType('MultipleFix.MultipleFixSubModule', $true)
$subType.GetField('Cfg', $flags).SetValue($null, $cfg)

$featureType = $asm.GetType('MultipleFix.ClanRecruitFeature', $true)
$feature = [Activator]::CreateInstance($featureType, $true)
$enabled = $featureType.GetMethod('IsEnabled', $flags).Invoke($feature, [object[]]@([object]$cfg))
$ok = $featureType.GetMethod('TryEnable', $flags).Invoke($feature, [object[]]@())

$armyFeatureType = $asm.GetType('MultipleFix.MercenaryArmyFeature', $true)
$armyFeature = [Activator]::CreateInstance($armyFeatureType, $true)
$armyOk = $armyFeatureType.GetMethod('TryEnable', $flags).Invoke($armyFeature, [object[]]@())

Write-Host ""
if ($ok) { Write-Host "PASS: Harmony patch installed" -ForegroundColor Green }
else { Write-Host "FAIL: patch not installed (see log)" -ForegroundColor Red }
Write-Host ("IsEnabled() = " + $enabled)
Write-Host ""

$logFile = Join-Path $logDir 'multiple_fix.log'
if (Test-Path $logFile) {
    Write-Host "== multiple_fix.log ==" -ForegroundColor Cyan
    Get-Content $logFile -Encoding UTF8
}

$campaign = [System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin 'TaleWorlds.CampaignSystem.dll'))
$behaviorType = $campaign.GetType('TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors.AiVisitSettlementBehavior', $true)
$target = $behaviorType.GetMethod('FillSettlementsToVisitWithDistancesAsDays', $flags)
$harmonyAsm = $null
foreach ($a in [System.AppDomain]::CurrentDomain.GetAssemblies()) {
    if ($a.GetName().Name -eq '0Harmony') { $harmonyAsm = $a; break }
}
if ($null -eq $harmonyAsm) {
    Write-Host "0Harmony not loaded -> cannot verify" -ForegroundColor Red
    exit 1
}

$harmonyType = $harmonyAsm.GetType('HarmonyLib.Harmony', $true)
# Harmony 2.x 的实例方法 GetPatchedMethods() 只看本实例；要全局看用静态的 GetAllPatchedMethods()
$all = $harmonyType.GetMethod('GetAllPatchedMethods', [System.Reflection.BindingFlags]'Static,Public,NonPublic')
if ($null -ne $all) {
    $patchedMethods = $all.Invoke($null, [object[]]@())
} else {
    $harmony = [Activator]::CreateInstance($harmonyType, [object[]]@([string]'selftest'))
    $patchedMethods = $harmonyType.GetMethod('GetPatchedMethods', [Type[]]@()).Invoke($harmony, [object[]]@())
}
$isPatched = $false
foreach ($m in $patchedMethods) {
    if ($m -eq $target) { $isPatched = $true; break }
}
Write-Host ""
Write-Host ("target patched: " + $isPatched + "  ->  " + $target.DeclaringType.FullName + "." + $target.Name)

$modelType = $campaign.GetType('TaleWorlds.CampaignSystem.GameComponents.DefaultArmyManagementCalculationModel', $true)
$canCreateArmy = $modelType.GetMethod('CanPlayerCreateArmy', $flags)
$armyPatched = $false
foreach ($m in $patchedMethods) {
    if ($m -eq $canCreateArmy) { $armyPatched = $true; break }
}
Write-Host ("target patched: " + $armyPatched + "  ->  " + $canCreateArmy.DeclaringType.FullName + "." + $canCreateArmy.Name)

# IsUnderMercenaryService 是自动属性，补丁要反射写它的字段；字段名对不上就会是 null
$mercenaryField = $armyFeatureType.GetField('_mercenaryField', [System.Reflection.BindingFlags]'Static,NonPublic').GetValue($null)
if ($null -eq $mercenaryField) {
    Write-Host "Clan 雇佣兵字段: NOT FOUND (功能会自行跳过)" -ForegroundColor Red
} else {
    Write-Host ("Clan 雇佣兵字段: " + $mercenaryField.Name + " : " + $mercenaryField.FieldType.Name)
}

$clanType = $campaign.GetType('TaleWorlds.CampaignSystem.Clan', $true)
$kingdomType = $campaign.GetType('TaleWorlds.CampaignSystem.Kingdom', $true)
$fakeClan = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($clanType)
$fakeKingdom = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($kingdomType)
$clanType.GetField('_kingdom', [System.Reflection.BindingFlags]'Instance,NonPublic').SetValue($fakeClan, $fakeKingdom)

$isMercenary = $armyFeatureType.GetMethod('IsMercenaryClan', $flags)
$mercenaryFlagField = $clanType.GetField('<IsUnderMercenaryService>k__BackingField', [System.Reflection.BindingFlags]'Instance,NonPublic')
$mercTrue = $false
$mercFalse = $false
$mercNull = $false
if ($null -ne $mercenaryFlagField) {
    $mercenaryFlagField.SetValue($fakeClan, $true)
    $mercTrue = [bool]$isMercenary.Invoke($null, [object[]]@([object]$fakeClan))
    $mercenaryFlagField.SetValue($fakeClan, $false)
    $mercFalse = -not [bool]$isMercenary.Invoke($null, [object[]]@([object]$fakeClan))
}
$mercNull = -not [bool]$isMercenary.Invoke($null, [object[]]@($null))
Write-Host ("IsMercenaryClan: 雇佣兵->true? " + $mercTrue + " / 非雇佣兵->false? " + $mercFalse + " / null->false? " + $mercNull)

# 目标在客户端 ViewModelCollection；专用服务器无此程序集时只能跳过。
$vmAssembly = $null
try {
    $vmAssembly = [System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin 'TaleWorlds.CampaignSystem.ViewModelCollection.dll'))
    Write-Host ("ViewModelCollection: " + $vmAssembly.GetName().Name) -ForegroundColor DarkGray
} catch {
    Write-Host ("ViewModelCollection load skipped: " + $_.Exception.Message) -ForegroundColor DarkYellow
}

$siegeOk = $false
$siegePatched = @{
    Helper = $false
    Notification = $false
    Decisions = $false
}
$siegePredicate = $false
$siegeFeatureType = $asm.GetType('MultipleFix.SiegeDecisionFeature', $true)
if ($null -ne $vmAssembly) {
    $siegeFeature = [Activator]::CreateInstance($siegeFeatureType, $true)
    $siegeOk = [bool]$siegeFeatureType.GetMethod('TryEnable', $flags).Invoke($siegeFeature, [object[]]@())

    $helperType = $vmAssembly.GetType('TaleWorlds.CampaignSystem.ViewModelCollection.CampaignUIHelper', $true)
    $helperMethod = $helperType.GetMethod('GetMapScreenActionIsEnabledWithReason', $flags)
    $notifType = $vmAssembly.GetType('TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapNotificationTypes.KingdomVoteNotificationItemVM', $true)
    $notifMethod = $notifType.GetMethod('OnInspect', $flags)
    $decisionsType = $vmAssembly.GetType('TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.KingdomDecisionsVM', $true)
    $decisionsMethod = $decisionsType.GetMethod('HandleDecision', $flags)

    # GetAllPatchedMethods 是快照，必须在装完这批补丁之后重新取一次
    if ($null -ne $all) {
        $patchedMethods = $all.Invoke($null, [object[]]@())
    }
    foreach ($m in $patchedMethods) {
        if ($m -eq $helperMethod) { $siegePatched.Helper = $true }
        if ($m -eq $notifMethod) { $siegePatched.Notification = $true }
        if ($m -eq $decisionsMethod) { $siegePatched.Decisions = $true }
    }

    # 没有战役时 OnlySiegeBlocks() 必须安静地返回 false（不能抛异常）
    $onlySiege = $siegeFeatureType.GetMethod('OnlySiegeBlocks', $flags)
    try {
        $siegePredicate = -not [bool]$onlySiege.Invoke($null, [object[]]@())
    } catch {
        $siegePredicate = $false
        Write-Host ("OnlySiegeBlocks 抛异常: " + $_.Exception.InnerException.Message) -ForegroundColor Red
    }

    Write-Host ("target patched: " + $siegePatched.Helper + "  ->  CampaignUIHelper.GetMapScreenActionIsEnabledWithReason")
    Write-Host ("target patched: " + $siegePatched.Notification + "  ->  KingdomVoteNotificationItemVM.OnInspect")
    Write-Host ("target patched: " + $siegePatched.Decisions + "  ->  KingdomDecisionsVM.HandleDecision")
    Write-Host ("OnlySiegeBlocks() 无战役时安全返回 false: " + $siegePredicate)
}

$noDonateFeatureType = $asm.GetType('MultipleFix.PlayerClanNoGarrisonDonateFeature', $true)
$noDonateFeature = [Activator]::CreateInstance($noDonateFeatureType, $true)
$noDonateOk = $noDonateFeatureType.GetMethod('TryEnable', $flags).Invoke($noDonateFeature, [object[]]@())

$noConscriptFeatureType = $asm.GetType('MultipleFix.NpcNoConscriptPlayerPartiesFeature', $true)
$noConscriptFeature = [Activator]::CreateInstance($noConscriptFeatureType, $true)
$noConscriptOk = $noConscriptFeatureType.GetMethod('TryEnable', $flags).Invoke($noConscriptFeature, [object[]]@())

$garrisonType = $campaign.GetType('TaleWorlds.CampaignSystem.CampaignBehaviors.GarrisonTroopsCampaignBehavior', $true)
$leaveTroops = $garrisonType.GetMethod('LeaveTroopsToGarrison', $flags)
$armyType = $campaign.GetType('TaleWorlds.CampaignSystem.Army', $true)
$gatherMethod = $null
foreach ($m in $armyType.GetMethods($flags)) {
    if ($m.Name -ne 'Gather') { continue }
    $ps = $m.GetParameters()
    if ($ps.Length -eq 2 -and $ps[0].ParameterType.FullName -eq 'TaleWorlds.CampaignSystem.Settlements.Settlement') {
        $gatherMethod = $m
        break
    }
}

if ($null -ne $all) { $patchedMethods = $all.Invoke($null, [object[]]@()) }
$leavePatched = $false
$gatherPatched = $false
foreach ($m in $patchedMethods) {
    if ($null -ne $leaveTroops -and $m -eq $leaveTroops) { $leavePatched = $true }
    if ($null -ne $gatherMethod -and $m -eq $gatherMethod) { $gatherPatched = $true }
}
Write-Host ("target patched: " + $leavePatched + "  ->  GarrisonTroopsCampaignBehavior.LeaveTroopsToGarrison")
Write-Host ("target patched: " + $gatherPatched + "  ->  Army.Gather")

# 前缀健壮性：参数缺失时不能抛异常（AI tick 里跑的路径）
$leavePrefix = $noDonateFeatureType.GetMethod('Prefix', $flags)
$gatherPrefix = $noConscriptFeatureType.GetMethod('Prefix', $flags)
$leaveSafe = $false
$gatherSafe = $false
try {
    $leaveSafe = [bool]$leavePrefix.Invoke($null, [object[]]@($null))
} catch {
    Write-Host ("LeaveTroopsToGarrison.Prefix 抛异常: " + $_.Exception.InnerException.Message) -ForegroundColor Red
}
try {
    $gatherSafe = [bool]$gatherPrefix.Invoke($null, [object[]]@($null, $null))
} catch {
    Write-Host ("Army.Gather.Prefix 抛异常: " + $_.Exception.InnerException.Message) -ForegroundColor Red
}
Write-Host ("prefix 空参数安全返回 true: 捐兵=" + $leaveSafe + " / 征召=" + $gatherSafe)

$clanType2 = $campaign.GetType('TaleWorlds.CampaignSystem.Clan', $true)
$partyType = $campaign.GetType('TaleWorlds.CampaignSystem.Party.MobileParty', $true)
$coopPlayerClanType = $asm.GetType('MultipleFix.CoopPlayerClan', $true)
$isPlayerClanPartyMethod = $coopPlayerClanType.GetMethod('IsPlayerClanParty', $flags)
$isPlayerClanMethod = $coopPlayerClanType.GetMethod('IsPlayerClan', $flags)
$overrideField = $coopPlayerClanType.GetField('TestPlayerClanOverride', $flags)

$fakePlayerClan = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($clanType2)
$fakeOtherClan = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($clanType2)
$fakePlayerParty = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($partyType)
$partyType.GetProperty('ActualClan').SetValue($fakePlayerParty, $fakePlayerClan)

# 没有 Coop 玩家表时不能认成玩家家族（测试宿主没有战役）
$defaultJudge = [bool]$isPlayerClanPartyMethod.Invoke($null, [object[]]@([object]$fakePlayerParty))

$overrideField.SetValue($null, $fakePlayerClan)
$overrideJudge = [bool]$isPlayerClanPartyMethod.Invoke($null, [object[]]@([object]$fakePlayerParty))
$otherJudge = [bool]$isPlayerClanMethod.Invoke($null, [object[]]@([object]$fakeOtherClan))

$donateArgs = [object[]]::new(1)
$donateArgs[0] = [object[]]@([object]$fakePlayerParty)
$donateBlocked = -not [bool]$leavePrefix.Invoke($null, $donateArgs)

$callList = [System.Collections.Generic.List[TaleWorlds.CampaignSystem.Party.MobileParty]]::new()
$callList.Add($fakePlayerParty)
$removeMethod = $noConscriptFeatureType.GetMethod('RemovePlayerClanParties', $flags)
$removeArgs = [object[]]::new(1)
$removeArgs[0] = $callList
$removedCount = [int]$removeMethod.Invoke($null, $removeArgs)
$conscriptFiltered = ($removedCount -eq 1 -and $callList.Count -eq 0)

# 清掉钩子，别影响后面的 OnSubModuleLoad
$overrideField.SetValue($null, $null)

Write-Host ("玩家家族判定：默认=" + $defaultJudge + " / 强制后=" + $overrideJudge + " / 别的家族=" + $otherJudge)
Write-Host ("捐兵前缀拦住玩家家族部队: " + $donateBlocked + " / 征召名单剔除数: " + $removedCount + " / 名单清空: " + $conscriptFiltered)

Write-Host ""
Write-Host "== 新建家族部队补兵 ==" -ForegroundColor Cyan
$initialTroopsType = $asm.GetType('MultipleFix.ClanPartyInitialTroopsFeature', $true)
$initialTroopsFeature = [Activator]::CreateInstance($initialTroopsType, $true)
$initialTroopsInstalled = [bool]$initialTroopsType.GetMethod('TryEnable', $flags).Invoke($initialTroopsFeature, @())
$lordArgsType = $campaign.GetType('TaleWorlds.CampaignSystem.Party.PartyComponents.LordPartyComponent+InitializationArgs', $true)
$initialTroopsTarget = $lordArgsType.GetMethod('InitializeLordPartyProperties', $flags)
if ($null -ne $all) { $patchedMethods = $all.Invoke($null, [object[]]@()) }
$initialTroopsPatched = $patchedMethods -contains $initialTroopsTarget

$playerKindType = $asm.GetType('CoopBridge.PlayerKind', $true)
$kindUnknown = [Enum]::ToObject($playerKindType, 0)
$kindNotPlayer = [Enum]::ToObject($playerKindType, 1)
$kindPlayer = [Enum]::ToObject($playerKindType, 2)
$shouldUseTemplate = $initialTroopsType.GetMethod('ShouldUseTemplate', $flags)
$initialGateOk = [bool]$shouldUseTemplate.Invoke($null, @($false, $kindNotPlayer, $kindPlayer, $true)) `
    -and (-not [bool]$shouldUseTemplate.Invoke($null, @($true, $kindNotPlayer, $kindPlayer, $true))) `
    -and (-not [bool]$shouldUseTemplate.Invoke($null, @($false, $kindPlayer, $kindPlayer, $true))) `
    -and (-not [bool]$shouldUseTemplate.Invoke($null, @($false, $kindUnknown, $kindPlayer, $true))) `
    -and (-not [bool]$shouldUseTemplate.Invoke($null, @($false, $kindNotPlayer, $kindNotPlayer, $true))) `
    -and (-not [bool]$shouldUseTemplate.Invoke($null, @($false, $kindNotPlayer, $kindUnknown, $true))) `
    -and (-not [bool]$shouldUseTemplate.Invoke($null, @($false, $kindNotPlayer, $kindPlayer, $false)))
$initialPrefix = $initialTroopsType.GetMethod('Prefix', $flags)
$initialPrefixSafe = [bool]$initialPrefix.Invoke($null, @($null, $null, $null))
$eliteAdd = $initialTroopsType.GetMethod('AddEliteTroops', $flags)
$elitePick = $initialTroopsType.GetMethod('PickRandomTierSixTroop', $flags)
$eliteShapeOk = ($null -ne $eliteAdd) -and ($null -ne $elitePick) `
    -and ($eliteAdd.ReturnType -eq [void]) `
    -and ($elitePick.ReturnType.Name -eq 'CharacterObject')
$eliteCfgFileOk = (Get-Content -LiteralPath (Join-Path $repo 'mods\MultipleFix\ModuleTemplate\ModuleData\fix_config.txt') -Raw -Encoding UTF8).Contains('clan_party_elite_troops = 20')
$eliteSchemaOk = (Get-Content -LiteralPath (Join-Path $repo 'tools\manager\schema.json') -Raw -Encoding UTF8).Contains('"clan_party_elite_troops"')
$initialTroopsOk = $initialTroopsInstalled -and $initialTroopsPatched -and $initialGateOk -and $initialPrefixSafe `
    -and $eliteShapeOk -and $eliteCfgFileOk -and $eliteSchemaOk
Write-Host ("补丁安装=" + $initialTroopsInstalled + " / 目标已挂=" + $initialTroopsPatched `
    + " / 玩家主队、玩家英雄、NPC、Unknown、无模板均跳过=" + $initialGateOk + " / 空参数安全=" + $initialPrefixSafe `
    + " / 六阶精锐方法形状=" + $eliteShapeOk + " / 默认键写入配置模板=" + $eliteCfgFileOk + " / 管理器 schema=" + $eliteSchemaOk)

Write-Host ""
Write-Host "== 战场人数覆盖 ==" -ForegroundColor Cyan
$bsType = $asm.GetType('MultipleFix.BattleSizeFeature', $true)
$clampMethod = $bsType.GetMethod('Clamp', $flags)
$clampLow  = [int]$clampMethod.Invoke($null, [object[]]@([int]150))
$clampHigh = [int]$clampMethod.Invoke($null, [object[]]@([int]9000))
$clampMid  = [int]$clampMethod.Invoke($null, [object[]]@([int]1500))
$bsClampOk = ($clampLow -eq 200 -and $clampHigh -eq 6750 -and $clampMid -eq 1500)
Write-Host ("Clamp: 150->$clampLow / 9000->$clampHigh / 1500->$clampMid")

# COOPDATA_DIR 必须指到临时目录，绝不触碰真实 CoopData。
$env:COOPDATA_DIR = $logDir
$tmpModConfig = Join-Path $logDir 'mod-config.json'
$tmpModJson = '{"multipleFix":{"clan_party_initial_troops":false,"clan_party_elite_troops":33,"battle_size_override":true,"battle_size":5000,"battle_performance":false,"battle_animation_interval_ms":5000,"battle_managed_query_cache":true,"battle_formation_casualty_cache":true,"battle_horse_cleanup":false,"battle_horse_cleanup_delay_seconds":1000,"minimum_learning_rate":0.75,"mastery_enable":false,"mastery_companions":false,"mastery_ai_lords":false,"mastery_auto_companions":false,"mastery_auto_player":false,"mastery_start_offset":120,"mastery_level_step":0,"mastery_disable_safeguards":true,"skill_limit_display":false,"hero_list_markers":false}}'
[System.IO.File]::WriteAllText($tmpModConfig, $tmpModJson, (New-Object System.Text.UTF8Encoding($false)))
$loadMethod = $cfgType.GetMethod('Load', $flags)
$loadArgs = [object[]]::new(1)
$loadArgs[0] = $false
$bsCfgParsed = $loadMethod.Invoke($null, $loadArgs)
$initialCfgOk = (-not [bool]$cfgType.GetField('ClanPartyInitialTroops', $flags).GetValue($bsCfgParsed)) `
    -and [bool]$cfgType.GetField('ClanPartyInitialTroops', $flags).GetValue($cfg)
$eliteDefault = [int]$cfgType.GetField('ClanPartyEliteTroops', $flags).GetValue($cfg)
$eliteParsed = [int]$cfgType.GetField('ClanPartyEliteTroops', $flags).GetValue($bsCfgParsed)
$eliteCfgOk = ($eliteDefault -eq 20) -and ($eliteParsed -eq 33)
$initialCfgOk = $initialCfgOk -and $eliteCfgOk
$bsParsedValue = [int]$cfgType.GetField('BattleSize', $flags).GetValue($bsCfgParsed)
$bsParsedSwitch = [bool]$cfgType.GetField('BattleSizeOverride', $flags).GetValue($bsCfgParsed)
$bsParsedPerformance = [bool]$cfgType.GetField('BattlePerformance', $flags).GetValue($bsCfgParsed)
$bsParsedAnimation = [float]$cfgType.GetField('BattleAnimationIntervalMs', $flags).GetValue($bsCfgParsed)
$bsParsedHorseCleanup = [bool]$cfgType.GetField('BattleHorseCleanup', $flags).GetValue($bsCfgParsed)
$bsParsedHorseDelay = [float]$cfgType.GetField('BattleHorseCleanupDelaySeconds', $flags).GetValue($bsCfgParsed)
$bsParsedQueryCache = [bool]$cfgType.GetField('BattleManagedQueryCache', $flags).GetValue($bsCfgParsed)
$bsParsedFormationCache = [bool]$cfgType.GetField('BattleFormationCasualtyCache', $flags).GetValue($bsCfgParsed)
$bsDefaultExperimentsOff = (-not [bool]$cfgType.GetField('BattleManagedQueryCache', $flags).GetValue($cfg)) `
    -and (-not [bool]$cfgType.GetField('BattleFormationCasualtyCache', $flags).GetValue($cfg))
Write-Host ("配置解析: initial_troops 默认 true / false 可读取=$initialCfgOk / battle_size=5000 -> $bsParsedValue / override=$bsParsedSwitch / performance=$bsParsedPerformance / animation=$bsParsedAnimation / query_cache=$bsParsedQueryCache / formation_cache=$bsParsedFormationCache / horse_cleanup=$bsParsedHorseCleanup / horse_delay=$bsParsedHorseDelay")
$bsCfgOk = ($bsParsedValue -eq 5000 -and $bsParsedSwitch -and (-not $bsParsedPerformance) -and $bsParsedAnimation -eq 1000 `
    -and $bsParsedQueryCache -and $bsParsedFormationCache -and $bsDefaultExperimentsOff `
    -and (-not $bsParsedHorseCleanup) -and $bsParsedHorseDelay -eq 300)

$growthDefaultsOk = [float]$cfgType.GetField('MinimumLearningRate', $flags).GetValue($cfg) -eq [float]0.3 `
    -and [bool]$cfgType.GetField('MasteryEnable', $flags).GetValue($cfg) `
    -and [bool]$cfgType.GetField('MasteryCompanions', $flags).GetValue($cfg) `
    -and [bool]$cfgType.GetField('MasteryAiLords', $flags).GetValue($cfg) `
    -and [bool]$cfgType.GetField('MasteryAutoCompanions', $flags).GetValue($cfg) `
    -and [bool]$cfgType.GetField('MasteryAutoPlayer', $flags).GetValue($cfg) `
    -and [int]$cfgType.GetField('MasteryStartOffset', $flags).GetValue($cfg) -eq 0 `
    -and [int]$cfgType.GetField('MasteryLevelStep', $flags).GetValue($cfg) -eq 20 `
    -and (-not [bool]$cfgType.GetField('MasteryDisableSafeguards', $flags).GetValue($cfg)) `
    -and [bool]$cfgType.GetField('SkillLimitDisplay', $flags).GetValue($cfg) `
    -and [bool]$cfgType.GetField('HeroListMarkers', $flags).GetValue($cfg)
$growthParsedOk = [float]$cfgType.GetField('MinimumLearningRate', $flags).GetValue($bsCfgParsed) -eq 0.75 `
    -and (-not [bool]$cfgType.GetField('MasteryEnable', $flags).GetValue($bsCfgParsed)) `
    -and (-not [bool]$cfgType.GetField('MasteryCompanions', $flags).GetValue($bsCfgParsed)) `
    -and (-not [bool]$cfgType.GetField('MasteryAiLords', $flags).GetValue($bsCfgParsed)) `
    -and (-not [bool]$cfgType.GetField('MasteryAutoCompanions', $flags).GetValue($bsCfgParsed)) `
    -and (-not [bool]$cfgType.GetField('MasteryAutoPlayer', $flags).GetValue($bsCfgParsed)) `
    -and [int]$cfgType.GetField('MasteryStartOffset', $flags).GetValue($bsCfgParsed) -eq 100 `
    -and [int]$cfgType.GetField('MasteryLevelStep', $flags).GetValue($bsCfgParsed) -eq 1 `
    -and [bool]$cfgType.GetField('MasteryDisableSafeguards', $flags).GetValue($bsCfgParsed) `
    -and (-not [bool]$cfgType.GetField('SkillLimitDisplay', $flags).GetValue($bsCfgParsed)) `
    -and (-not [bool]$cfgType.GetField('HeroListMarkers', $flags).GetValue($bsCfgParsed))
$growthCfgOk = $growthDefaultsOk -and $growthParsedOk
Write-Host ("成长配置: 默认 0.30/精通/主角自动/UI=" + $growthDefaultsOk + " / JSON 与范围钳制=" + $growthParsedOk)

$slotType = $asm.GetType('MultipleFix.BattleSlotBudget', $true)
$costsMethod = $slotType.GetMethod('CompositionCosts', $flags)
$mountedCosts = [int[]]$costsMethod.Invoke($null, [object[]]@([int]2, [int]2))
$footCosts = [int[]]$costsMethod.Invoke($null, [object[]]@([int]2, [int]0))
$costShapeOk = ($mountedCosts.Length -eq 3 -and $mountedCosts[0] -eq 0 -and $mountedCosts[1] -eq 2 -and $mountedCosts[2] -eq 4 `
    -and $footCosts[1] -eq 1 -and $footCosts[2] -eq 2)
$findSize = $slotType.GetMethod('FindBattleSize', $flags)
$mountedFit = [int]$findSize.Invoke($null, [object[]]@([int]4, [int]2, [int]2, [int]2, [int]2, [float]1, [float]1, $mountedCosts, $mountedCosts))
$footFit = [int]$findSize.Invoke($null, [object[]]@([int]4, [int]2, [int]2, [int]2, [int]2, [float]1, [float]1, $footCosts, $footCosts))
$slotLogicOk = $costShapeOk -and $mountedFit -eq 2 -and $footFit -eq 4
Write-Host ("槽位预算: 全骑兵 4 槽->$mountedFit 人 / 全步兵 4 槽->$footFit 人 / 成本表=" + $costShapeOk)

# 跨端供兵成本必须按整侧人数外推，不能截到本机 reserve，否则 FindBattleSize 会压低 battleSize。
$defenderCosts68 = [int[]]$costsMethod.Invoke($null, [object[]]@([int]68, [int]0))
$attackerCosts497 = [int[]]$costsMethod.Invoke($null, [object[]]@([int]497, [int]100))
$scaledMethod = $slotType.GetMethod('ScaledCompositionCosts', $flags)
$scaledCosts = [int[]]$scaledMethod.Invoke($null, [object[]]@([int]979, [int]497, [int]100))
$incidentSize = [int]$findSize.Invoke($null, [object[]]@([int]6750, [int]68, [int]979, [int]68, [int]979, [float]1, [float]1, $defenderCosts68, $scaledCosts))
$truncatedSize = [int]$findSize.Invoke($null, [object[]]@([int]6750, [int]68, [int]979, [int]68, [int]979, [float]1, [float]1, $defenderCosts68, $attackerCosts497))
$limitedSize = [int]$findSize.Invoke($null, [object[]]@([int]600, [int]68, [int]979, [int]68, [int]979, [float]1, [float]1, $defenderCosts68, $attackerCosts497))
$crossSideOk = $scaledCosts.Length -eq 980 -and $scaledCosts[979] -eq 1176 `
    -and $incidentSize -eq 1047 -and $truncatedSize -eq 1047 -and $limitedSize -eq 500
Write-Host ("跨端供兵: 整侧 979 -> battleSize=" + $incidentSize + "（应 1047）/ 截短成本表 -> " + $truncatedSize + "（应 1047）/ 容量 600 -> " + $limitedSize + "（应 500）/ 外推成本[979]=" + $scaledCosts[979])

$nativeType = $asm.GetType('MultipleFix.BattleNative', $true)
$capacityDelegateType = $nativeType.GetNestedType('CapacityDelegate', [System.Reflection.BindingFlags]'NonPublic')
$dynamicCapacity = [Activator]::CreateInstance([System.Reflection.Emit.DynamicMethod], [object[]]@('SelftestCapacity', [uint32], [Type[]]@(), $nativeType.Module, $true))
$capacityIl = $dynamicCapacity.GetILGenerator()
$capacityIl.Emit([System.Reflection.Emit.OpCodes]::Ldc_I4, [int]6750)
$capacityIl.Emit([System.Reflection.Emit.OpCodes]::Ret)
$fakeCapacity = $dynamicCapacity.CreateDelegate($capacityDelegateType)
$nativeType.GetField('_capacity', $flags).SetValue($null, $fakeCapacity)
$nativeType.GetField('_module', $flags).SetValue($null, [IntPtr]::Zero)
$nativeType.GetField('_initialized', $flags).SetValue($null, $true)

$spawnBudgetType = $asm.GetType('MultipleFix.BattleSpawnBudget', $true)
$spawnBudgetInstalled = [bool]$spawnBudgetType.GetMethod('Install', $flags).Invoke($null, [object[]]@())
$spawnLogicType = [TaleWorlds.MountAndBlade.DefaultBattleMissionAgentSpawnLogic]
$spawnContextType = [TaleWorlds.MountAndBlade.MissionBattleSideSpawnContext]
$spawnTargets = @(
    $spawnLogicType.GetMethod('InitWithSinglePhase', $flags),
    $spawnContextType.GetMethod('GetReservedTroopQuota', $flags),
    $spawnContextType.GetMethod('SpawnTroops', $flags)
)
if ($null -ne $all) { $patchedMethods = $all.Invoke($null, [object[]]@()) }
$spawnPatchCount = 0
foreach ($spawnTarget in $spawnTargets) {
    if ($patchedMethods -contains $spawnTarget) { $spawnPatchCount++ }
}
$spawnBudgetOk = $spawnBudgetInstalled -and $spawnPatchCount -eq 3
Write-Host ("真实生成补丁安装=" + $spawnBudgetInstalled + " / 已挂目标=" + $spawnPatchCount + "/3")

$horseLogicType = $asm.GetType('MultipleFix.BattleHorseCleanupLogic', $true)
$horseAuthorityType = $asm.GetType('MultipleFix.BattleAuthority', $true)
$basicCandidate = $horseLogicType.GetMethod('BasicCandidate', $flags)
$horseRulesOk = [bool]$basicCandidate.Invoke($null, @($true, $true, [float]100, $false, $false)) `
    -and (-not [bool]$basicCandidate.Invoke($null, @($true, $true, [float]100, $true, $false))) `
    -and (-not [bool]$basicCandidate.Invoke($null, @($true, $true, [float]0, $false, $false))) `
    -and (-not [bool]$basicCandidate.Invoke($null, @($true, $false, [float]100, $false, $false))) `
    -and (-not [bool]$basicCandidate.Invoke($null, @($false, $true, [float]100, $false, $false))) `
    -and (-not [bool]$basicCandidate.Invoke($null, @($true, $true, [float]100, $false, $true)))
$hostMethod = $horseAuthorityType.GetMethod('IsLocalHost', $flags)
$missionAttach = $subType.GetMethod('OnMissionBehaviorInitialize', [System.Reflection.BindingFlags]'Instance,Public,DeclaredOnly')
$horseWiringOk = $horseLogicType.IsSubclassOf([TaleWorlds.MountAndBlade.MissionLogic]) `
    -and $null -ne $hostMethod -and $hostMethod.ReturnType -eq [bool] -and $null -ne $missionAttach
$horseOk = $horseRulesOk -and $horseWiringOk
Write-Host ("无人马清理: 候选规则=" + $horseRulesOk + " / Mission 与 host 接线=" + $horseWiringOk)

Write-Host ""
Write-Host "== 托管空间查询与编队伤亡缓存 ==" -ForegroundColor Cyan
$queryCacheType = $asm.GetType('MultipleFix.BattleAgentQueryCache', $true)
$formationCacheType = $asm.GetType('MultipleFix.BattleFormationCache', $true)
$queryCacheInstalled = [bool]$queryCacheType.GetMethod('Install', $flags).Invoke($null, @())
$formationCacheInstalled = [bool]$formationCacheType.GetMethod('Install', $flags).Invoke($null, @())
if ($null -ne $all) { $patchedMethods = $all.Invoke($null, [object[]]@()) }
$missionType = [TaleWorlds.MountAndBlade.Mission]
$queryTargetNames = @('GetNearbyAgentsAux', 'GetNearbyAgentsCountAux', 'GetClosestEnemyAgent', 'GetClosestAllyAgent', 'GetNearbyEnemyAgentCount')
$queryPatchCount = 0
foreach ($name in $queryTargetNames) {
    $candidates = @($missionType.GetMethods($flags) | Where-Object {
        $_.Name -eq $name -and (($name -notlike 'GetClosest*' -and $name -ne 'GetNearbyEnemyAgentCount') `
            -or $_.GetParameters()[0].ParameterType -eq [TaleWorlds.MountAndBlade.MBTeam])
    })
    $target = if ($candidates.Count -eq 1) { $candidates[0] } else { $null }
    if ($null -ne $target -and $patchedMethods -contains $target) { $queryPatchCount++ }
}
$indexLookupUntouched = $null -eq $queryCacheType.GetMethod('FindAgentWithIndexAuxPrefix', $flags)
$formationTarget = [TaleWorlds.MountAndBlade.Formation].GetMethod('OnUnitAddedOrRemoved', $flags)
$formationPatched = $null -ne $formationTarget -and $patchedMethods -contains $formationTarget
$tickAuthority = $horseAuthorityType.GetMethod('IsLocalHostForTick', $flags)
$managedRuntimeOk = $queryCacheInstalled -and $formationCacheInstalled -and $queryPatchCount -eq 5 `
    -and $indexLookupUntouched -and $formationPatched -and $null -ne $tickAuthority
Write-Host ("空间补丁=$queryPatchCount/5 / 索引查找未接管=$indexLookupUntouched / 编队补丁=$formationPatched / 时间片 host 判定=" + ($null -ne $tickAuthority))

# 功能是否注册进 AllFeatures（漏注册 = 配置写了也不生效）
$allFeatures = $subType.GetField('AllFeatures', $flags).GetValue($null)
$featureIds = @($allFeatures | ForEach-Object { $_.GetType().GetProperty('Id', $flags).GetValue($_, $null) })
$bsRegistered = $featureIds -contains 'battle_size_override'
$managedRegistered = ($featureIds -contains 'battle_managed_query_cache') `
    -and ($featureIds -contains 'battle_formation_casualty_cache')
$managedRuntimeOk = $managedRuntimeOk -and $managedRegistered
$initialTroopsRegistered = $featureIds -contains 'clan_party_initial_troops'
$initialTroopsOk = $initialTroopsOk -and $initialTroopsRegistered
Write-Host ("功能已注册: " + $bsRegistered + " / 托管实验=" + $managedRegistered `
    + " / 新建部队补兵=" + $initialTroopsRegistered + " | features: " + ($featureIds -join ', '))

$missionsDll = Join-Path $coopBin 'Missions.dll'
$bsTargetExists = $false
if (Test-Path $missionsDll) {
    $metaText = [System.Text.Encoding]::UTF8.GetString([System.IO.File]::ReadAllBytes($missionsDll))
    $bsTargetExists = ($metaText.Contains('BattleSizeProvider') -and $metaText.Contains('GetBattleSize'))
}
Write-Host ("Coop 目标存在（Missions.dll 元数据）: " + $bsTargetExists)

# 人数与容量 getter 必须真实安装到 Coop 已加载的同一份 Missions.dll。
$missionsLoaded = $false
if (Test-Path $missionsDll) {
    try {
        [void][System.Reflection.Assembly]::LoadFrom($missionsDll)
        $missionsLoaded = $true
    } catch {
        Write-Host ("Missions.dll 加载跳过: " + $_.Exception.GetBaseException().Message) -ForegroundColor DarkYellow
    }
}
$bsFeature = [Activator]::CreateInstance($bsType, $true)
$cfgType.GetField('BattleSizeOverride', $flags).SetValue($cfg, $true)
$cfgType.GetField('BattleSize', $flags).SetValue($cfg, [int]1500)
$subType.GetField('Cfg', $flags).SetValue($null, $cfg)
$bsInstalled = [bool]$bsType.GetMethod('TryEnable', $flags).Invoke($bsFeature, [object[]]@())
$capacityGetter = [TaleWorlds.MountAndBlade.DefaultBattleMissionAgentSpawnLogic].GetMethod('get_MaxNumberOfAgentsForMission', $flags)
if ($null -ne $all) { $patchedMethods = $all.Invoke($null, [object[]]@()) }
$bsRuntimeOk = (-not $missionsLoaded) -or ($bsInstalled -and ($patchedMethods -contains $capacityGetter))
if ($bsInstalled) {
    Write-Host ("战场人数与容量补丁已安装；容量 getter 已挂=" + ($patchedMethods -contains $capacityGetter)) -ForegroundColor Green
} else {
    Write-Host "SKIP: 本机 selftest 未加载 Coop 的 Missions.dll，实机仍须检查 [battle-size] 与 [battle-native] 日志" -ForegroundColor DarkYellow
}
Write-Host ""
Write-Host "== OnSubModuleLoad ==" -ForegroundColor Cyan
$sub = [Activator]::CreateInstance($subType, $true)
$subType.GetMethod('OnSubModuleLoad', [System.Reflection.BindingFlags]'Instance,NonPublic,Public').Invoke($sub, [object[]]@()) | Out-Null
Get-Content $logFile -Encoding UTF8 | Select-Object -Last 12
Write-Host ""
Write-Host "== 家族界面按钮（改外观 / 洗点） ==" -ForegroundColor Cyan
$clanOk = $false
try {
    $clanPanelType = $asm.GetType('MultipleFix.ClanPanelButtons', $false)
    $editorType = $asm.GetType('MultipleFix.AppearanceEditor', $false)
    $appearSyncType = $asm.GetType('MultipleFix.AppearanceSync', $false)
    $perkSyncType = $asm.GetType('MultipleFix.PerkResetSync', $false)
    $appearServerType = $asm.GetType('MultipleFix.AppearanceServer', $false)
    $perkServerType = $asm.GetType('MultipleFix.PerkResetServer', $false)
    $syncCommands = $asm.GetType('MultipleFix.SyncCommands', $false)
    $appearRules = $asm.GetType('MultipleFix.AppearanceRules', $false)
    $perkRules = $asm.GetType('MultipleFix.PerkResetRules', $false)
    $featureType = $asm.GetType('MultipleFix.ClanPanelFeature', $false)

    $typesOk = ($null -ne $clanPanelType) -and ($null -ne $editorType) -and ($null -ne $appearSyncType) `
        -and ($null -ne $perkSyncType) -and ($null -ne $appearServerType) -and ($null -ne $perkServerType) `
        -and ($null -ne $featureType)

    $kindOk = $false
    if ($null -ne $syncCommands) {
        $appearKind = [string]$syncCommands.GetField('AppearanceSet', $flags).GetValue($null)
        $perkKind = [string]$syncCommands.GetField('PerkReset', $flags).GetValue($null)
        $kindOk = ($appearKind -eq 'appearance.set') -and ($perkKind -eq 'perk.reset')
    }

    $shapeOk = $false
    if ($null -ne $appearServerType -and $null -ne $perkServerType) {
        $appearApply = $appearServerType.GetMethod('Apply', $flags)
        $perkApply = $perkServerType.GetMethod('Apply', $flags)
        $shapeOk = ($null -ne $appearServerType.GetMethod('Install', $flags)) `
            -and ($null -ne $perkServerType.GetMethod('Install', $flags)) `
            -and ($null -ne $appearApply) -and ($appearApply.ReturnType -eq [string]) `
            -and ($null -ne $perkApply) -and ($perkApply.ReturnType -eq [string]) `
            -and ((@($perkApply.GetParameters()).Count) -eq 1) `
            -and ($null -ne $perkServerType.GetMethod('HasAnythingToReset', $flags)) `
            -and ($null -ne $clanPanelType.GetMethod('TryInstall', $flags)) `
            -and ($null -ne $editorType.GetMethod('TryInstall', $flags))
    }

    # 完整洗点必须按原版 SetupDefaultPoints 的公式重建未分配池，而不是继承洗点前的缺口。
    $pointPoolsOk = $false
    if ($null -ne $perkServerType) {
        $attributeTotal = $perkServerType.GetMethod('GetAttributePointTotal', $flags)
        $focusTotal = $perkServerType.GetMethod('GetFocusPointTotal', $flags)
        $pointPoolsOk = ($null -ne $attributeTotal) -and ($null -ne $focusTotal) `
            -and ([int]$attributeTotal.Invoke($null, @(1, 15, 4)) -eq 15) `
            -and ([int]$focusTotal.Invoke($null, @(1, 5, 1)) -eq 5) `
            -and ([int]$attributeTotal.Invoke($null, @(27, 15, 4)) -eq 21) `
            -and ([int]$focusTotal.Invoke($null, @(27, 5, 1)) -eq 31) `
            -and ([int]$attributeTotal.Invoke($null, @(28, 15, 4)) -eq 21) `
            -and ([int]$focusTotal.Invoke($null, @(28, 5, 1)) -eq 32) `
            -and ([int]$attributeTotal.Invoke($null, @(29, 15, 4)) -eq 22) `
            -and ([int]$focusTotal.Invoke($null, @(29, 5, 1)) -eq 33)
    }

    $rulesOk = $false
    if ($null -ne $appearRules -and $null -ne $perkRules) {
        $appearCanEdit = $appearRules.GetMethod('CanEdit', $flags)
        $perkCanReset = $perkRules.GetMethod('CanReset', $flags)
        $rulesOk = ($null -ne $appearCanEdit) -and ($null -ne $perkCanReset) `
            -and (@($perkCanReset.GetParameters()).Count -eq 7) `
            -and ([bool]$appearCanEdit.Invoke($null, @('hero_a', 'hero_a', $false)) -eq $true) `
            -and ([bool]$appearCanEdit.Invoke($null, @('hero_a', 'hero_b', $true)) -eq $true) `
            -and ([bool]$appearCanEdit.Invoke($null, @('hero_a', 'hero_b', $false)) -eq $false) `
            -and ([bool]$appearCanEdit.Invoke($null, @('', 'hero_b', $true)) -eq $false) `
            -and ([bool]$perkCanReset.Invoke($null, @('hero_a', 'hero_a', $false, $false, $false, $false, $false)) -eq $true) `
            -and ([bool]$perkCanReset.Invoke($null, @('hero_a', 'hero_b', $true, $false, $true, $false, $false)) -eq $true) `
            -and ([bool]$perkCanReset.Invoke($null, @('hero_a', 'hero_b', $true, $true, $false, $false, $false)) -eq $true) `
            -and ([bool]$perkCanReset.Invoke($null, @('hero_a', 'hero_b', $false, $true, $true, $false, $false)) -eq $false) `
            -and ([bool]$perkCanReset.Invoke($null, @('hero_a', 'hero_b', $true, $true, $true, $true, $false)) -eq $false) `
            -and ([bool]$perkCanReset.Invoke($null, @('', 'hero_b', $true, $true, $true, $false, $false)) -eq $false) `
            -and (-not [bool]$perkCanReset.Invoke($null, @('hero_a', 'hero_b', $true, $true, $false, $false, $true))) `
            -and ([bool]$perkCanReset.Invoke($null, @('hero_a', 'hero_a', $false, $false, $false, $false, $true)) -eq $true)
    }

    $cfgFieldAppear = $cfgType.GetField('AppearanceEnable', $flags)
    $cfgFieldPerk = $cfgType.GetField('PerkResetEnable', $flags)
    $cfgOk = ($null -ne $cfgFieldAppear) -and ($null -ne $cfgFieldPerk) `
        -and ([bool]$cfgFieldAppear.GetValue($cfg)) -and ([bool]$cfgFieldPerk.GetValue($cfg))

    $clanRegistered = $featureIds -contains 'clan-panel-buttons'

# ClanPanelFeature.OnApplicationTick 必须调用 AppearanceEditor.Tick；漏接会导致保存不提交且按钮静默失效。
    $tickOk = $false
    if ($null -ne $featureType -and $null -ne $editorType) {
        $tickMethod = $featureType.GetMethod('OnApplicationTick', $flags)
        $editorTick = $editorType.GetMethod('Tick', $flags)
        if ($null -ne $tickMethod -and $null -ne $editorTick -and $tickMethod.DeclaringType -eq $featureType) {
            $il = $tickMethod.GetMethodBody().GetILAsByteArray()
            for ($i = 0; $i -lt ($il.Length - 4); $i++) {
                if ($il[$i] -ne 0x28 -and $il[$i] -ne 0x6F) { continue }   # call / callvirt
                $token = [BitConverter]::ToInt32($il, $i + 1)
                try {
                    $called = $featureType.Module.ResolveMethod($token)
                } catch {
                    $called = $null
                }
                if ($null -ne $called -and $called.Name -eq 'Tick' -and $called.DeclaringType -eq $editorType) {
                    $tickOk = $true
                    break
                }
            }
        }
    }

    $clanOk = $typesOk -and $kindOk -and $shapeOk -and $pointPoolsOk -and $rulesOk -and $cfgOk -and $clanRegistered -and $tickOk
    Write-Host ("类型齐=" + $typesOk + " 命令名=" + $kindOk + " 入口形状=" + $shapeOk `
        + " 等级点数公式=" + $pointPoolsOk + " 归属规则=" + $rulesOk + " 配置键=" + $cfgOk `
        + " 功能已注册=" + $clanRegistered + " Tick接线=" + $tickOk)
} catch {
    $clanOk = $false
    Write-Host ("  FAIL 家族界面按钮自检异常：" + $_.Exception.Message) -ForegroundColor Red
}

Write-Host ""
Write-Host "== 装备同步与防吞 ==" -ForegroundColor Cyan
$equipOk = $false
try {
    $syncCommands = $asm.GetType('MultipleFix.SyncCommands', $true)
    $equipRules = $asm.GetType('MultipleFix.EquipmentRules', $true)
    $equipServer = $asm.GetType('MultipleFix.EquipmentServer', $true)
    $equipSpec = $asm.GetType('MultipleFix.EquipmentSpec', $true)
    $equipHook = $asm.GetType('MultipleFix.EquipmentHook', $true)
    $equipCommands = $asm.GetType('MultipleFix.EquipmentCommands', $true)
    $protectionType = $asm.GetType('MultipleFix.EquipmentProtectionFeature', $true)
    $syncFeatureType = $asm.GetType('MultipleFix.EquipmentSyncFeature', $true)

    $equipKind = [string]$syncCommands.GetField('EquipSet', $flags).GetValue($null)
    $canEdit = $equipRules.GetMethod('CanEdit', $flags)
    $rulesOk = ($equipKind -eq 'equip.set') `
        -and [bool]$canEdit.Invoke($null, @('hero_a', 'hero_a', $null)) `
        -and [bool]$canEdit.Invoke($null, @('hero_a', 'hero_b', 'hero_a')) `
        -and (-not [bool]$canEdit.Invoke($null, @('hero_a', 'hero_b', 'hero_c'))) `
        -and (-not [bool]$canEdit.Invoke($null, @($null, 'hero_b', 'hero_c'))) `
        -and (-not [bool]$canEdit.Invoke($null, @('hero_a', '', 'hero_a')))

    $equipApply = $equipServer.GetMethod('Apply', $flags)
    $applyParams = @($equipApply.GetParameters())
    $shapeOk = ($equipApply.ReturnType -eq [string]) -and ($applyParams.Count -eq 2) `
        -and ($applyParams[0].ParameterType -eq [string]) -and ($applyParams[1].ParameterType -eq [string]) `
        -and ($null -ne $equipServer.GetMethod('Install', $flags)) `
        -and ($null -ne $equipSpec.GetMethod('Build', $flags)) `
        -and ($null -ne $equipHook.GetMethod('TryInstall', $flags)) `
        -and ($null -ne $equipCommands.GetMethod('Submit', $flags))

    $shouldRestore = $protectionType.GetMethod('ShouldRestoreClearedSlot', $flags)
    $conserveOk = [bool]$shouldRestore.Invoke($null, @($true, $false, $false)) `
        -and (-not [bool]$shouldRestore.Invoke($null, @($true, $false, $true))) `
        -and (-not [bool]$shouldRestore.Invoke($null, @($false, $false, $false))) `
        -and (-not [bool]$shouldRestore.Invoke($null, @($true, $true, $false)))

    $registered = ($featureIds -contains 'equipment-protection') `
        -and ($featureIds -contains 'equipment-sync') -and (-not ($featureIds -contains 'equip_trace')) `
        -and ($null -eq $asm.GetType('MultipleFix.EquipTraceFeature', $false))

    # 必须真实挂到 COOP 的基线恢复与整包覆盖入口，不能只验类名。
    $protection = [Activator]::CreateInstance($protectionType, $true)
    $protectionInstalled = [bool]$protectionType.GetMethod('TryEnable', $flags).Invoke($protection, @())
    $giAsm = [System.Reflection.Assembly]::LoadFrom((Join-Path $coopBin 'GameInterface.dll'))
    $refresherType = $giAsm.GetType('GameInterface.Services.Inventory.Interfaces.InventoryScreenRosterRefresher', $true)
    $restoreBackup = $refresherType.GetMethod('RestoreInventoryBackup', $flags)
    $inventoryType = $giAsm.GetType('GameInterface.Services.Inventory.Interfaces.InventoryLogicInterface', $true)
    $updateEquipment = $inventoryType.GetMethod('UpdateEquipmentWithData', $flags)
    if ($null -ne $all) { $patchedMethods = $all.Invoke($null, [object[]]@()) }
    $baselinePatched = $false
    $packetPatched = $false
    foreach ($m in $patchedMethods) {
        if ($m -eq $restoreBackup) { $baselinePatched = $true }
        if ($m -eq $updateEquipment) { $packetPatched = $true }
    }

    $item = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject([TaleWorlds.Core.ItemObject])
    $replacement = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject([TaleWorlds.Core.ItemObject])
    $element = [Activator]::CreateInstance([TaleWorlds.Core.EquipmentElement], @($item, $null, $null, $false))
    $replacementElement = [Activator]::CreateInstance([TaleWorlds.Core.EquipmentElement], @($replacement, $null, $null, $false))

    $battleType = [TaleWorlds.Core.Equipment+EquipmentType]::Battle
    $liveBattle = [Activator]::CreateInstance([TaleWorlds.Core.Equipment], @($battleType))
    $incomingBattle = [Activator]::CreateInstance([TaleWorlds.Core.Equipment], @($battleType))

    $specText = [string]$equipSpec.GetMethod('Build', $flags).Invoke($null, @($liveBattle, $null, $null))
    $parseSpec = $equipSpec.GetMethod('Parse', $flags, $null,
        [type[]]@([string], [bool[]].MakeByRefType()), $null)
    $roundTripArgs = @($specText, $null)
    $roundTrip = $parseSpec.Invoke($null, $roundTripArgs)
    $shortArgs = @($specText.Substring(0, $specText.Length - 2), $null)
    $duplicateParts = $specText.Split(';')
    $duplicateParts[1] = $duplicateParts[0]
    $duplicateArgs = @([string]::Join(';', $duplicateParts), $null)
    $extraSpec = $specText + ';0:0:-:'
    $extraArgs = @($extraSpec, $null)
    $emptyParts = $specText.Split(';')
    $emptyParts[1] = ''
    $emptyArgs = @([string]::Join(';', $emptyParts), $null)
    $specShapeOk = ($null -ne $roundTrip) -and ($roundTripArgs[1].Length -eq 36) `
        -and ($null -eq $parseSpec.Invoke($null, $shortArgs)) `
        -and ($null -eq $parseSpec.Invoke($null, $duplicateArgs)) `
        -and ($null -eq $parseSpec.Invoke($null, $extraArgs)) `
        -and ($null -eq $parseSpec.Invoke($null, $emptyArgs))
    $serverSource = Get-Content (Join-Path $repo 'mods\MultipleFix\Server\EquipmentServer.cs') -Raw
    $rejectBroadcast = [regex]::IsMatch($serverSource,
        'if \(changed == 0 && kept > 0\).*?BroadcastAuthoritativeEquipment\(hero, "equip.set.rejected"\)',
        [Text.RegularExpressions.RegexOptions]::Singleline)
    $hookSource = Get-Content (Join-Path $repo 'mods\MultipleFix\Client\EquipmentHook.cs') -Raw
    $holdWired = $hookSource.Contains('SyncKernel.Hold(EquipmentAuthoritySync.DocKey);') `
        -and $hookSource.Contains('SyncKernel.Release(EquipmentAuthoritySync.DocKey);') `
        -and $hookSource.Contains('_authorityHeld = false;')
    $shapeOk = $shapeOk -and $specShapeOk -and $rejectBroadcast -and $holdWired

    $equipmentFlags = [System.Reflection.BindingFlags]::Instance -bor [System.Reflection.BindingFlags]::NonPublic
    $slotsField = [TaleWorlds.Core.Equipment].GetField('_itemSlots', $equipmentFlags)
    $liveSlots = $slotsField.GetValue($liveBattle)
    $liveSlots[0] = $element
    $live = [TaleWorlds.Core.Equipment[]]@($liveBattle, $null, $null)
    $incoming = [TaleWorlds.Core.Equipment[]]@($incomingBattle)
    $conservePacket = $protectionType.GetMethod('ConserveIncomingEquipment', $flags)
    $kept = [int]$conservePacket.Invoke($null, @($null, $live, $incoming))
    $incomingSlots = $slotsField.GetValue($incomingBattle)
    $clearBlocked = ($kept -eq 1) -and [object]::ReferenceEquals($incomingSlots[0].Item, $item)
    $incomingSlots[0] = $replacementElement
    $keptReplacement = [int]$conservePacket.Invoke($null, @($null, $live, $incoming))
    $replacementAllowed = ($keptReplacement -eq 0) `
        -and [object]::ReferenceEquals($incomingSlots[0].Item, $replacement)
    $packetRuleOk = $clearBlocked -and $replacementAllowed

    # 槽到槽移动不经过背包：总数不变时不得把源槽补回去形成双份。
    # EquipmentElement 是值类型，PS 5.1 的 ::new() 取不到默认构造器
    $incomingSlots[0] = [System.Activator]::CreateInstance([TaleWorlds.Core.EquipmentElement])
    $incomingSlots[1] = $element
    $moveKept = [int]$conservePacket.Invoke($null, @($null, $live, $incoming))
    $moveWithoutDuplication = ($moveKept -eq 0) -and ($incomingSlots[0].Item -eq $null) `
        -and [object]::ReferenceEquals($incomingSlots[1].Item, $item)
    $packetRuleOk = $packetRuleOk -and $moveWithoutDuplication
    $protectionSourceForMoves = Get-Content (Join-Path $repo 'mods\MultipleFix\Features\Equipment\EquipmentProtectionFeature.cs') -Raw
    $occupancyMoveGuard = $protectionSourceForMoves.Contains('CountElement(occupancy.Slots, previous) <= CountElement(live, previous)')
    $packetRuleOk = $packetRuleOk -and $occupancyMoveGuard

    # equip.set 在写槽前验证完整槽位、原版槽位和真实卸下；移动不算真正卸下。
    if ($null -eq [TaleWorlds.ObjectSystem.MBObjectManager]::Instance) {
        [TaleWorlds.ObjectSystem.MBObjectManager]::Init()
    }
    $weaponA = [TaleWorlds.Core.ItemObject]::new('mf_selftest_weapon_a')
    $weaponB = [TaleWorlds.Core.ItemObject]::new('mf_selftest_weapon_b')
    $headArmor = [TaleWorlds.Core.ItemObject]::new('mf_selftest_head')
    $itemTypeProperty = [TaleWorlds.Core.ItemObject].GetProperty('ItemType', $flags)
    $itemTypeProperty.SetValue($weaponA, [TaleWorlds.Core.ItemObject+ItemTypeEnum]::OneHandedWeapon, $null)
    $itemTypeProperty.SetValue($weaponB, [TaleWorlds.Core.ItemObject+ItemTypeEnum]::OneHandedWeapon, $null)
    $itemTypeProperty.SetValue($headArmor, [TaleWorlds.Core.ItemObject+ItemTypeEnum]::HeadArmor, $null)
    $weaponElementA = [Activator]::CreateInstance([TaleWorlds.Core.EquipmentElement], @($weaponA, $null, $null, $false))
    $weaponElementB = [Activator]::CreateInstance([TaleWorlds.Core.EquipmentElement], @($weaponB, $null, $null, $false))
    $headElement = [Activator]::CreateInstance([TaleWorlds.Core.EquipmentElement], @($headArmor, $null, $null, $false))

    $validationBattle = [TaleWorlds.Core.Equipment]::new($battleType)
    $validationCivilian = [TaleWorlds.Core.Equipment]::new([TaleWorlds.Core.Equipment+EquipmentType]::Civilian)
    $validationStealth = [TaleWorlds.Core.Equipment]::new([TaleWorlds.Core.Equipment+EquipmentType]::Stealth)
    $validationLive = [TaleWorlds.Core.Equipment[]]@($validationBattle, $validationCivilian, $validationStealth)
    $validationSlots = $slotsField.GetValue($validationBattle)
    $desired = [TaleWorlds.Core.EquipmentElement[][]]::new(3)
    for ($kindIndex = 0; $kindIndex -lt 3; $kindIndex++) {
        $desired[$kindIndex] = [TaleWorlds.Core.EquipmentElement[]]::new([TaleWorlds.Core.Equipment]::EquipmentSlotLength)
    }
    $requestResolved = [bool[]]::new(3 * [TaleWorlds.Core.Equipment]::EquipmentSlotLength)
    for ($index = 0; $index -lt $requestResolved.Length; $index++) { $requestResolved[$index] = $true }
    $validateRequest = $equipServer.GetMethod('ValidateRequest', $flags)
    $resetValidation = {
        [Array]::Clear($validationSlots, 0, $validationSlots.Length)
        for ($kindIndex = 0; $kindIndex -lt 3; $kindIndex++) {
            [Array]::Clear($desired[$kindIndex], 0, $desired[$kindIndex].Length)
        }
    }
    $requestError = {
        param($bag)
        $callArgs = [object[]]::new(4)
        $callArgs[0] = $validationLive
        $callArgs[1] = $desired
        $callArgs[2] = $requestResolved
        $callArgs[3] = $bag
        return $validateRequest.Invoke($null, $callArgs)
    }

    & $resetValidation
    $bag = [TaleWorlds.CampaignSystem.Roster.ItemRoster]::new()
    [void]$bag.AddToCounts($weaponElementA, 1)
    $desired[0][0] = $weaponElementA
    $equipBeforeRosterAllowed = $null -eq (& $requestError $bag)

    & $resetValidation
    $desired[0][0] = $weaponElementA
    $equipAfterRosterAllowed = $null -eq (& $requestError ([TaleWorlds.CampaignSystem.Roster.ItemRoster]::new()))

    & $resetValidation
    $bag = [TaleWorlds.CampaignSystem.Roster.ItemRoster]::new()
    [void]$bag.AddToCounts($headElement, 1)
    $desired[0][0] = $headElement
    $illegalSlotError = & $requestError $bag
    $illegalSlotRejected = ($illegalSlotError -eq '装备请求包含不能放入该槽位的物品') `
        -and $null -eq $validationSlots[0].Item

    & $resetValidation
    $validationSlots[0] = $weaponElementA
    $bag = [TaleWorlds.CampaignSystem.Roster.ItemRoster]::new()
    [void]$bag.AddToCounts($weaponElementA, 1)
    $normalUnequipAllowed = $null -eq (& $requestError $bag)

    & $resetValidation
    $validationSlots[0] = $weaponElementA
    $allRefusedFails = ($null -ne (& $requestError ([TaleWorlds.CampaignSystem.Roster.ItemRoster]::new()))) `
        -and [object]::ReferenceEquals($validationSlots[0].Item, $weaponA)

    & $resetValidation
    $validationSlots[0] = $weaponElementA
    $desired[0][1] = $weaponElementA
    $crossSlotAllowed = $null -eq (& $requestError ([TaleWorlds.CampaignSystem.Roster.ItemRoster]::new()))

    & $resetValidation
    $validationSlots[0] = $weaponElementA
    $desired[1][0] = $weaponElementA
    $crossSetAllowed = $null -eq (& $requestError ([TaleWorlds.CampaignSystem.Roster.ItemRoster]::new()))

    & $resetValidation
    $validationSlots[0] = $weaponElementA
    $validationSlots[1] = $weaponElementB
    $desired[0][0] = $weaponElementB
    $desired[0][1] = $weaponElementA
    $swapAllowed = $null -eq (& $requestError ([TaleWorlds.CampaignSystem.Roster.ItemRoster]::new()))

    & $resetValidation
    $validationSlots[0] = $weaponElementA
    $validationSlots[1] = $weaponElementB
    $bag = [TaleWorlds.CampaignSystem.Roster.ItemRoster]::new()
    [void]$bag.AddToCounts($weaponElementA, 1)
    $desired[0][0] = $weaponElementB
    $bagReplacementAllowed = $null -eq (& $requestError $bag)

    & $resetValidation
    $validationSlots[0] = $weaponElementA
    $validationSlots[1] = $weaponElementA
    $desired[0][0] = $weaponElementA
    $desired[0][1] = $weaponElementA
    $existingDuplicatesAllowed = $null -eq (& $requestError ([TaleWorlds.CampaignSystem.Roster.ItemRoster]::new()))

    $requestValidationOk = $equipBeforeRosterAllowed -and $equipAfterRosterAllowed -and $illegalSlotRejected `
        -and $normalUnequipAllowed -and $allRefusedFails `
        -and $crossSlotAllowed -and $crossSetAllowed -and $swapAllowed `
        -and $bagReplacementAllowed -and $existingDuplicatesAllowed
    Write-Host ('equip.set 预校验: 两种穿上顺序=' + ($equipBeforeRosterAllowed -and $equipAfterRosterAllowed) `
        + ' 卸下=' + $normalUnequipAllowed + ' 交换=' + ($swapAllowed -and $bagReplacementAllowed) `
        + ' 跨槽/跨套=' + ($crossSlotAllowed -and $crossSetAllowed) `
        + ' 非法槽/全拒绝=' + ($illegalSlotRejected -and $allRefusedFails) `
        + ' 已有双份=' + $existingDuplicatesAllowed)

    # 异常整包之后先原值重写当前占用槽（只影响服务端内存），再广播真正的权威整包。
    # 原值重写不能跳过；空槽和未发生异常的正常卸装不进入这个事件队列。
    $reassert = $protectionType.GetMethod('ReassertOccupiedSlots', $flags)
    $authorityWrites = [int]$reassert.Invoke($null, @(, $live))
    $authorityOk = ($authorityWrites -eq 1) `
        -and [object]::ReferenceEquals($liveSlots[0].Item, $item)

    # Coop 逐槽补丁只换 stelem.ref，拦不到 Equipment.set_Item 的 stelem.any；客户端只能走原生 UpdateEquipmentClients 整包。
    # 必须验证 EquipmentData/UpdateEquipmentClients 构造器与 IObjectManager.TryGetId 形状。
    $broadcast = $protectionType.GetMethod('BroadcastAuthoritativeEquipment', $flags, $null,
        [type[]]@([TaleWorlds.CampaignSystem.Hero]), $null)
    $broadcastShape = ($null -ne $broadcast) -and ($broadcast.ReturnType -eq [bool]) `
        -and (@($broadcast.GetParameters()).Count -eq 1) `
        -and ($broadcast.GetParameters()[0].ParameterType -eq [TaleWorlds.CampaignSystem.Hero])
    $equipDataType = $giAsm.GetType('EquipmentData', $true)
    $equipDataCtor = if ($null -eq $equipDataType) { $null } else {
        $equipDataType.GetConstructor(@([TaleWorlds.Core.Equipment+EquipmentType], [TaleWorlds.Core.EquipmentElement[]]))
    }
    $updateClientsType = $giAsm.GetType('GameInterface.Services.Inventory.Messages.UpdateEquipmentClients', $true)
    $updateClientsCtor = $null
    if ($null -ne $equipDataType -and $null -ne $updateClientsType) {
        $equipDataArray = $equipDataType.MakeArrayType()
        $dictType = [System.Collections.Generic.Dictionary`2].MakeGenericType([string], $equipDataArray)
        $updateClientsCtor = $updateClientsType.GetConstructor(@($dictType, [string], [string]))
    }
    $objectManagerType = $giAsm.GetType('GameInterface.Services.ObjectManager.IObjectManager', $true)
    $tryGetId = if ($null -eq $objectManagerType) { $null } else {
        $objectManagerType.GetMethod('TryGetId', $flags, $null,
            [type[]]@([object], [string].MakeByRefType()), $null)
    }
    $protectionSource = Get-Content (Join-Path $repo 'mods\MultipleFix\Features\Equipment\EquipmentProtectionFeature.cs') -Raw
    $broadcastBody = [regex]::Match($protectionSource,
        'internal static bool BroadcastAuthoritativeEquipment\(Hero hero, string cause\)(?<body>.*?)private static bool TryBroadcastNativeEquipment',
        [Text.RegularExpressions.RegexOptions]::Singleline)
    $channelsDecoupled = $broadcastBody.Success `
        -and $broadcastBody.Groups['body'].Value.Contains('bool nativeSent = TryBroadcastNativeEquipment(hero, sets, cause);') `
        -and $broadcastBody.Groups['body'].Value.Contains('bool documentSent = EquipmentAuthoritySync.Publish(hero.StringId, sets, cause);') `
        -and $broadcastBody.Groups['body'].Value.Contains('return nativeSent || documentSent;')
    $broadcastOk = $broadcastShape -and ($null -ne $equipDataCtor) `
        -and ($null -ne $updateClientsCtor) -and ($null -ne $tryGetId) -and $channelsDecoupled

    # 兜底文档通道：客户端应用不依赖 Harmony，所以两端都要注册；校验 key 与三个入口签名。
    $authorityType = $asm.GetType('MultipleFix.EquipmentAuthoritySync', $false)
    $authorityDocKey = ''
    $authorityInstall = $null
    $authorityPublish = $null
    if ($null -ne $authorityType) {
        $docKeyField = $authorityType.GetField('DocKey')
        if ($null -ne $docKeyField) { $authorityDocKey = [string]$docKeyField.GetRawConstantValue() }
        $authorityInstall = $authorityType.GetMethod('Install', $flags, $null, [type[]]@(), $null)
        $authorityPublish = $authorityType.GetMethod('Publish', $flags, $null,
            [type[]]@([string], [TaleWorlds.Core.Equipment[]], [string]), $null)
    }
    $authorityDocOk = ($authorityDocKey -eq 'equip.auth') `
        -and ($null -ne $authorityInstall) -and ($authorityInstall.ReturnType -eq [void]) `
        -and ($null -ne $authorityPublish) -and ($authorityPublish.ReturnType -eq [bool])

    # 权威文档先完整解码：缺词缀保留槽，截断/多字段/空物品带词缀整份拒绝。
    $syncWriterType = $asm.GetType('CoopBridge.Sync.SyncWriter', $true)
    $syncReaderType = $asm.GetType('CoopBridge.Sync.SyncReader', $true)
    $makeAuthorityPayload = {
        param($pairCount, $itemId, $modifierId, $extra)
        $writer = [Activator]::CreateInstance($syncWriterType, $true)
        [void]$writer.Add('hero_selftest')
        for ($pairIndex = 0; $pairIndex -lt $pairCount; $pairIndex++) {
            if ($pairIndex -eq 0) {
                [void]$writer.Add($itemId)
                [void]$writer.Add($modifierId)
            } else {
                [void]$writer.Add('')
                [void]$writer.Add('')
            }
        }
        if ($extra) { [void]$writer.Add('extra') }
        return $writer.Encode()
    }
    $decodeAuthority = {
        param($payload)
        $reader = $syncReaderType.GetMethod('Parse', $flags).Invoke($null, @($payload))
        $decodeMethod = $authorityType.GetMethod('TryDecodePayload', $flags)
        $decodeArgs = [object[]]::new(5)
        $decodeArgs[0] = $reader
        $ok = [bool]$decodeMethod.Invoke($null, $decodeArgs)
        return [pscustomobject]@{
            Ok = $ok
            HeroId = [string]$decodeArgs[1]
            Resolved = $decodeArgs[3]
            Missing = [int]$decodeArgs[4]
        }
    }
    $authItem = [TaleWorlds.Core.ItemObject]::new('mf_selftest_auth_item')
    $manager = [TaleWorlds.ObjectSystem.MBObjectManager]::Instance
    $registerObject = @($manager.GetType().GetMethods($flags) | Where-Object {
        $_.Name -eq 'RegisterObject' -and -not $_.IsStatic -and $_.IsGenericMethodDefinition `
            -and $_.GetParameters().Count -eq 1
    })[0]
    if ($null -eq $registerObject) { throw 'MBObjectManager.RegisterObject<T> not found' }
    # RegisterObject<T> 只入对象表；GetObject<T>(id) 要 RegisterType<T> 建好类型索引才查得到（原版在载入 XML 时做）。
    $typeList = @($manager.GetType().GetMethods($flags) | Where-Object {
        $_.Name -eq 'GetObjectTypeList' -and $_.IsGenericMethodDefinition })[0]
    if ($null -ne $typeList -and $typeList.MakeGenericMethod([TaleWorlds.Core.ItemObject]).Invoke($manager, @()).Count -eq 0) {
        $registerType = @($manager.GetType().GetMethods($flags) | Where-Object {
            $_.Name -eq 'RegisterType' -and $_.IsGenericMethodDefinition `
                -and $_.GetParameters().Count -eq 5 })[0]
        if ($null -eq $registerType) { throw 'MBObjectManager.RegisterType<T> not found' }
        [void]$registerType.MakeGenericMethod([TaleWorlds.Core.ItemObject]).Invoke(
            $manager, @('ItemObject', 'Items', [uint32]0, $false, $false))
    }
    [void]$registerObject.MakeGenericMethod([TaleWorlds.Core.ItemObject]).Invoke($manager, @($authItem))

    $decodedMissingModifier = & $decodeAuthority (& $makeAuthorityPayload 36 $authItem.StringId 'mf_missing_modifier' $false)
    $decodedTruncated = & $decodeAuthority (& $makeAuthorityPayload 35 '' '' $false)
    $decodedExtra = & $decodeAuthority (& $makeAuthorityPayload 36 '' '' $true)
    $decodedOrphanModifier = & $decodeAuthority (& $makeAuthorityPayload 36 '' 'mf_orphan_modifier' $false)
    $authorityDecodeOk = $decodedMissingModifier.Ok -and $decodedMissingModifier.HeroId -eq 'hero_selftest' `
        -and (-not [bool]$decodedMissingModifier.Resolved[0]) -and $decodedMissingModifier.Missing -eq 1 `
        -and [bool]$decodedMissingModifier.Resolved[1] `
        -and (-not $decodedTruncated.Ok) -and (-not $decodedExtra.Ok) -and (-not $decodedOrphanModifier.Ok)
    $authorityDocOk = $authorityDocOk -and $authorityDecodeOk

    $multiheroOk = $false
    $kernelType = $asm.GetType('CoopBridge.Sync.SyncKernel', $true)
    $coopEnvType = $asm.GetType('CoopBridge.Env', $true)
    $processSide = $coopEnvType.GetField('_processSide', $flags)
    $oldSide = $processSide.GetValue($null)
    $campaignType = [TaleWorlds.CampaignSystem.Campaign]
    $campaignCurrent = $campaignType.GetProperty('Current', $flags)
    $oldCampaign = $campaignCurrent.GetValue($null, $null)
    $snapshots = $authorityType.GetField('Snapshots', $flags).GetValue($null)
    $heroOrder = $authorityType.GetField('HeroOrder', $flags).GetValue($null)
    $kernelRevs = $kernelType.GetField('Revs', $flags).GetValue($null)
    $docPayloads = $kernelType.GetField('DocPayloads', $flags).GetValue($null)
    try {
        $processSide.SetValue($null, [Enum]::ToObject($processSide.FieldType, 2))
        $kernelType.GetField('_tag', $flags).SetValue($null, 'multipleFix')
        $snapshots.Clear()
        $heroOrder.Clear()
        $kernelRevs.Remove('equip.auth') | Out-Null
        $docPayloads.Remove('equip.auth') | Out-Null

        # 客户端未知词缀必须保留槽位原值，不能清空。
        [void]$registerObject.MakeGenericMethod([TaleWorlds.Core.ItemObject]).Invoke($manager, @($weaponA))
        [void]$registerObject.MakeGenericMethod([TaleWorlds.Core.ItemObject]).Invoke($manager, @($weaponB))
        $missingModifier = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject([TaleWorlds.Core.ItemModifier])
        [TaleWorlds.Core.ItemModifier].GetProperty('StringId', $flags).SetValue(
            $missingModifier, 'mf_missing_modifier_apply', $null)
        $unknownModifierElement = [Activator]::CreateInstance(
            [TaleWorlds.Core.EquipmentElement], @($authItem, $missingModifier, $null, $false))

        $authorityBattleA = [TaleWorlds.Core.Equipment]::new($battleType)
        $authoritySlotsA = $slotsField.GetValue($authorityBattleA)
        $authoritySlotsA[0] = $weaponElementA
        $authoritySlotsA[1] = $unknownModifierElement
        $authorityLiveA = [TaleWorlds.Core.Equipment[]]@(
            $authorityBattleA,
            [TaleWorlds.Core.Equipment]::new([TaleWorlds.Core.Equipment+EquipmentType]::Civilian),
            [TaleWorlds.Core.Equipment]::new([TaleWorlds.Core.Equipment+EquipmentType]::Stealth))
        $authorityBattleB = [TaleWorlds.Core.Equipment]::new($battleType)
        $authoritySlotsB = $slotsField.GetValue($authorityBattleB)
        $authoritySlotsB[0] = $weaponElementB
        $authorityLiveB = [TaleWorlds.Core.Equipment[]]@(
            $authorityBattleB,
            [TaleWorlds.Core.Equipment]::new([TaleWorlds.Core.Equipment+EquipmentType]::Civilian),
            [TaleWorlds.Core.Equipment]::new([TaleWorlds.Core.Equipment+EquipmentType]::Stealth))

        $decodeDocument = {
            param($payload)
            $reader = $syncReaderType.GetMethod('Parse', $flags).Invoke($null, @($payload))
            $decodeArgs = [object[]]::new(3)
            $decodeArgs[0] = $reader
            $ok = [bool]$authorityType.GetMethod('TryDecodeDocument', $flags).Invoke($null, $decodeArgs)
            return [pscustomobject]@{ Ok = $ok; Heroes = $decodeArgs[1]; Error = [string]$decodeArgs[2] }
        }
        [void]$authorityPublish.Invoke($null, @('hero_a', $authorityLiveA, 'selftest-a'))
        $first = & $decodeDocument ([string]$docPayloads['equip.auth'])
        [void]$authorityPublish.Invoke($null, @('hero_b', $authorityLiveB, 'selftest-b'))
        $authorityPayload = [string]$docPayloads['equip.auth']
        $second = & $decodeDocument $authorityPayload
        $multiheroOk = $first.Ok -and $first.Heroes.Count -eq 1 -and $first.Heroes[0].HeroId -eq 'hero_a' `
            -and $second.Ok -and $second.Heroes.Count -eq 2 `
            -and $second.Heroes[0].HeroId -eq 'hero_a' -and $second.Heroes[1].HeroId -eq 'hero_b' `
            -and $second.Heroes[0].Sets[0][0].Item.StringId -eq $weaponA.StringId `
            -and $second.Heroes[1].Sets[0][0].Item.StringId -eq $weaponB.StringId `
            -and (-not [bool]$second.Heroes[0].Resolved[1])

        # AnswerResync 必须复用完整缓存，不能只补发单槽。
        $resyncWriter = [Activator]::CreateInstance($syncWriterType, $true)
        [void]$resyncWriter.Add(0)
        $incomingType = $asm.GetType('CoopBridge.Sync.SyncKernel+Incoming', $true)
        $resync = [Activator]::CreateInstance($incomingType, $true)
        $resync.Kind = 'sync.resync'
        $resync.Epoch = [int]$kernelType.GetProperty('Epoch', $flags).GetValue($null, $null)
        $resync.Payload = $resyncWriter.Encode()
        $kernelType.GetMethod('AnswerResync', $flags).Invoke($null, @($resync)) | Out-Null
        $resyncOk = [regex]::IsMatch((Get-Content $logFile -Raw -Encoding UTF8), 'resync .*补发 \d+/1')
        $multiheroOk = $multiheroOk -and $resyncOk

        $maxHeroes = [int]$authorityType.GetField('MaxHeroes', $flags).GetRawConstantValue()
        $storeSnapshot = $authorityType.GetMethod('StoreSnapshot', $flags)
        for ($i = 0; $i -le $maxHeroes; $i++) {
            $storeSnapshot.Invoke($null, @(('overflow_' + $i), '0:')) | Out-Null
        }
        $boundedOk = $snapshots.Count -eq $maxHeroes -and $heroOrder.Count -eq $maxHeroes `
            -and (-not $snapshots.ContainsKey('overflow_0')) -and $snapshots.ContainsKey('overflow_' + $maxHeroes)
        $multiheroOk = $multiheroOk -and $boundedOk

        $docType = $asm.GetType('CoopBridge.Sync.SyncDoc', $true)
        $doc = [Activator]::CreateInstance($docType, $true)
        $doc.Key = 'equip.auth'
        $doc.Rev = 2
        $doc.Payload = $authorityPayload
        $applyDoc = $authorityType.GetMethod('ApplyDoc', $flags)
        $campaignCurrent.SetValue($null, $null, $null)
        $doc.Body = $syncReaderType.GetMethod('Parse', $flags).Invoke($null, @($authorityPayload))
        $noCampaignResult = $applyDoc.Invoke($null, @($doc))
        $multiheroOk = $multiheroOk -and $noCampaignResult.ToString() -eq 'Deferred'

        # 未注册英雄必须 Deferred；依赖注册后同一文档必须转为 Applied。
        $processSide.SetValue($null, [Enum]::ToObject($processSide.FieldType, 1))
        $campaign = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($campaignType)
        $campaignManagerType = [TaleWorlds.CampaignSystem.CampaignObjectManager]
        $campaignManager = [Activator]::CreateInstance($campaignManagerType)
        $campaignType.GetProperty('CampaignObjectManager', $flags).SetValue($campaign, $campaignManager, $null)
        $campaignCurrent.SetValue($null, $campaign, $null)
        $campaignManagerType.GetMethod('InitializeManagerObjectLists', $flags).Invoke($campaignManager, @()) | Out-Null
        $aliveHeroes = $campaignManagerType.GetField('_aliveHeroes', $flags).GetValue($campaignManager)
        $heroType = [TaleWorlds.CampaignSystem.Hero]
        # Hero 的装备是私有自动属性（_battleEquipment 等），字段名带 <>k__BackingField
        $heroBattleEquip = $heroType.GetProperty('_battleEquipment', $flags)
        $heroCivilianEquip = $heroType.GetProperty('_civilianEquipment', $flags)
        $heroStealthEquip = $heroType.GetProperty('_stealthEquipment', $flags)
        $characterType = [TaleWorlds.CampaignSystem.CharacterObject]
        $newHero = {
            param($id)
            $hero = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($heroType)
            $character = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($characterType)
            $heroType.GetProperty('StringId', $flags).SetValue($hero, $id, $null)
            $heroType.GetField('_name', $flags).SetValue($hero, [TaleWorlds.Localization.TextObject]::new($id))
            $heroType.GetField('_characterObject', $flags).SetValue($hero, $character)
            $characterType.GetField('_heroObject', $flags).SetValue($character, $hero)
            $heroBattleEquip.SetValue($hero, [TaleWorlds.Core.Equipment]::new($battleType), $null)
            $heroCivilianEquip.SetValue($hero, [TaleWorlds.Core.Equipment]::new([TaleWorlds.Core.Equipment+EquipmentType]::Civilian), $null)
            $heroStealthEquip.SetValue($hero, [TaleWorlds.Core.Equipment]::new([TaleWorlds.Core.Equipment+EquipmentType]::Stealth), $null)
            return $hero
        }
        $heroA = & $newHero 'hero_a'
        [void]$aliveHeroes.Add($heroA)
        $heroABattle = $heroBattleEquip.GetValue($heroA, $null)
        $heroASlots = $slotsField.GetValue($heroABattle)
        $heroASlots[1] = $headElement
        $doc.Body = $syncReaderType.GetMethod('Parse', $flags).Invoke($null, @($authorityPayload))
        $missingBResult = $applyDoc.Invoke($null, @($doc))
        $deferredApplyOk = $missingBResult.ToString() -eq 'Deferred' `
            -and [object]::ReferenceEquals($heroASlots[0].Item, $weaponA) `
            -and [object]::ReferenceEquals($heroASlots[1].Item, $headArmor)

        $heroB = & $newHero 'hero_b'
        [void]$aliveHeroes.Add($heroB)
        $doc.Body = $syncReaderType.GetMethod('Parse', $flags).Invoke($null, @($authorityPayload))
        $appliedResult = $applyDoc.Invoke($null, @($doc))
        $heroBBattle = $heroBattleEquip.GetValue($heroB, $null)
        $heroBSlots = $slotsField.GetValue($heroBBattle)
        $delayedApplyOk = $appliedResult.ToString() -eq 'Applied' `
            -and [object]::ReferenceEquals($heroBSlots[0].Item, $weaponB) `
            -and [object]::ReferenceEquals($heroASlots[1].Item, $headArmor)
        $multiheroOk = $multiheroOk -and $deferredApplyOk -and $delayedApplyOk
        Write-Host ('  多英雄：连续发布=' + $second.Heroes.Count + '，resync=' + $resyncOk `
            + '，有界=' + $boundedOk + '，缺英雄 Deferred=' + $deferredApplyOk `
            + '，延迟全应用=' + $delayedApplyOk) -ForegroundColor DarkGray
    } finally {
        $campaignCurrent.SetValue($null, $oldCampaign, $null)
        $processSide.SetValue($null, $oldSide)
        $snapshots.Clear()
        $heroOrder.Clear()
        $kernelRevs.Remove('equip.auth') | Out-Null
        $docPayloads.Remove('equip.auth') | Out-Null
    }
    $authorityDocOk = $authorityDocOk -and $multiheroOk

    # 已知物品组 Exact 未命中时不得落到另一组的 Loose；无组时仍保留唯一候选归一。
    $identityType = $asm.GetType('MultipleFix.ItemIdentityFeature', $true)
    $identityType.GetField('_canonicalBuilt', $flags).SetValue($null, $true)
    $objectManager = [TaleWorlds.ObjectSystem.MBObjectManager]::Instance
    $getObjectTypeList = [TaleWorlds.ObjectSystem.MBObjectManager].GetMethod('GetObjectTypeList', $flags)
    $modifierList = $getObjectTypeList.MakeGenericMethod([TaleWorlds.Core.ItemModifier]).Invoke($objectManager, $null)
    $identityType.GetField('_indexedModifierCount', $flags).SetValue($null, $modifierList.Count)
    $identityExact = $identityType.GetField('Exact', $flags).GetValue($null)
    $identityLoose = $identityType.GetField('Loose', $flags).GetValue($null)
    $identityAmbiguous = $identityType.GetField('Ambiguous', $flags).GetValue($null)
    $identityExact.Clear()
    $identityLoose.Clear()
    $identityAmbiguous.Clear()
    $identitySource = [TaleWorlds.Core.ItemModifier]::new()
    $identityLooseModifier = [TaleWorlds.Core.ItemModifier]::new()
    $modifierName = [TaleWorlds.Localization.TextObject]::new('mf_selftest_same_modifier')
    [TaleWorlds.Core.ItemModifier].GetProperty('Name', $flags).SetValue($identitySource, $modifierName, $null)
    $statsOf = $identityType.GetMethod('StatsOf', $flags)
    $statsKey = [string]$statsOf.Invoke($null, @($identitySource))
    $identityLoose.Add('mf_selftest_same_modifier|' + $statsKey, $identityLooseModifier)
    $findCanonical = $identityType.GetMethod('FindCanonical', $flags)
    $crossGroup = $findCanonical.Invoke($null, @($identitySource, 'known_group'))
    $ungrouped = $findCanonical.Invoke($null, @($identitySource, $null))
    $identityGroupOk = $null -eq $crossGroup `
        -and [object]::ReferenceEquals($ungrouped, $identityLooseModifier)
    $identityType.GetMethod('ResetSession', $flags).Invoke($null, @())
    $identityResetOk = -not [bool]$identityType.GetField('_canonicalBuilt', $flags).GetValue($null) `
        -and $identityExact.Count -eq 0 -and $identityLoose.Count -eq 0 -and $identityAmbiguous.Count -eq 0

    $equipOk = $rulesOk -and $shapeOk -and $conserveOk -and $registered `
        -and $protectionInstalled -and $baselinePatched -and $packetPatched -and $packetRuleOk `
        -and $requestValidationOk -and $authorityOk -and $broadcastOk -and $authorityDocOk -and $identityGroupOk -and $identityResetOk
    Write-Host ('命令与归属=' + $rulesOk + ' 入口形状=' + $shapeOk + ' 守恒规则=' + $conserveOk `
        + ' 功能注册=' + $registered + ' 防吞补丁安装=' + $protectionInstalled `
        + ' RestoreInventoryBackup 已挂=' + $baselinePatched `
        + ' UpdateEquipmentWithData 已挂=' + $packetPatched + ' 整包拦截规则=' + $packetRuleOk `
        + ' equip.set 预校验=' + $requestValidationOk + ' 权威占用槽补发=' + $authorityOk `
        + ' 权威整包广播形状=' + $broadcastOk + ' 文档解码=' + $authorityDecodeOk `
        + ' 多英雄发布/补发/延迟应用=' + $multiheroOk `
        + ' 已知组禁止 Loose=' + $identityGroupOk + ' 会话索引清理=' + $identityResetOk)
} catch {
    $equipOk = $false
    Write-Host ('  FAIL 装备自检异常：' + $_.Exception.Message + ' @line ' + $_.InvocationInfo.ScriptLineNumber) -ForegroundColor Red
}

Write-Host ""
Write-Host "== 学习效率 / 技能精通 / 角色界面 ==" -ForegroundColor Cyan
$growthOk = $false
try {
    $devModelType = $asm.GetType('MultipleFix.FixCharacterDevelopmentModel', $true)
    $rateMethod = $devModelType.GetMethod('CalculateLearningRate', $flags)
    $rateParams = @($rateMethod.GetParameters())
    $rateShapeOk = $rateMethod.DeclaringType -eq $devModelType -and $rateMethod.IsVirtual `
        -and $rateMethod.ReturnType.FullName -eq 'TaleWorlds.CampaignSystem.ExplainedNumber' `
        -and $rateParams.Count -eq 5 `
        -and $rateParams[0].ParameterType.Name -eq 'IReadOnlyPropertyOwner`1' `
        -and $rateParams[1].ParameterType -eq [int] -and $rateParams[2].ParameterType -eq [int] `
        -and $rateParams[3].ParameterType -eq [TaleWorlds.Core.SkillObject] `
        -and $rateParams[4].ParameterType -eq [bool] -and $rateParams[4].HasDefaultValue

    Write-Host ("CalculateLearningRate: declaring=" + $rateMethod.DeclaringType.Name `
        + " virtual=" + $rateMethod.IsVirtual + " return=" + $rateMethod.ReturnType.FullName `
        + " params=" + (($rateParams | ForEach-Object { $_.ParameterType.Name + "(default=" + $_.HasDefaultValue + ")" }) -join ', '))

    # 原经验已含倍率因子时仍须精确乘配置倍率，不能重复加算。
    $xpNumber = [TaleWorlds.CampaignSystem.ExplainedNumber]::new([float]100, $false, $null)
    $xpNumber.AddFactor([float]0.5, $null)
    $xpScaleType = $asm.GetType('MultipleFix.XpScale', $true)
    $xpScaleSource = Get-Content (Join-Path $repo 'mods\MultipleFix\Features\Progression\Models.cs') -Raw
    $playerScopeWired = $xpScaleSource.Contains('PlayerProbe.Of(hero.Clan) == PlayerKind.Player')
    $scaleExplained = $xpScaleType.GetMethod('ScaleExplained', $flags)
    $xpArgs = [object[]]::new(2)
    $xpArgs[0] = $xpNumber
    $xpArgs[1] = [float]3
    $scaleExplained.Invoke($null, $xpArgs) | Out-Null
    $scaledXp = [TaleWorlds.CampaignSystem.ExplainedNumber]$xpArgs[0]
    $explainedScaleOk = [Math]::Abs($scaledXp.ResultNumber - 450) -lt 0.001
    Write-Host ('ExplainedNumber 倍率: 100 +50% ×3 -> ' + $scaledXp.ResultNumber + '（应 450）')

    $masteryRules = $asm.GetType('MultipleFix.MasteryRules', $true)
    $requiredLevel = $masteryRules.GetMethod('RequiredLevel', $flags, $null,
        [Type[]]@([int], [int], [int], [int], [int], [bool]), $null)
    $masteryFirst = [int]$requiredLevel.Invoke($null, @([int]250, [int]10, [int]0, [int]0, [int]20, $false))
    $masteryLast = [int]$requiredLevel.Invoke($null, @([int]250, [int]10, [int]10, [int]0, [int]20, $false))
    $masteryMonotonic = $true
    $masteryWithinSafeguard = $true
    $previous = -1
    for ($tier = 0; $tier -le 10; $tier++) {
        $required = [int]$requiredLevel.Invoke($null, @([int]250, [int]10, [int]$tier, [int]0, [int]20, $false))
        if ($required -lt $previous) { $masteryMonotonic = $false }
        if ($required -gt 330) { $masteryWithinSafeguard = $false }
        $previous = $required
    }
    $masteryUncappedFirst = [int]$requiredLevel.Invoke($null, @([int]250, [int]10, [int]0, [int]0, [int]20, $true))
    $masteryUncappedLast = [int]$requiredLevel.Invoke($null, @([int]250, [int]10, [int]10, [int]0, [int]20, $true))
    $masteryUncappedOk = $masteryUncappedFirst -eq 250 -and $masteryUncappedLast -eq 450
    $masteryHighOffsetFirst = [int]$requiredLevel.Invoke($null, @([int]250, [int]10, [int]0, [int]100, [int]20, $false))
    $masteryHighOffsetLast = [int]$requiredLevel.Invoke($null, @([int]250, [int]10, [int]10, [int]100, [int]20, $false))
    $masteryHighOffsetUncapped = [int]$requiredLevel.Invoke($null, @([int]250, [int]10, [int]0, [int]100, [int]20, $true))
    $masteryHighOffsetOk = $masteryHighOffsetFirst -eq 330 -and $masteryHighOffsetLast -eq 330 `
        -and $masteryHighOffsetUncapped -eq 350
    $thresholdsOk = $masteryFirst -eq 250 -and $masteryLast -eq 330 `
        -and $masteryMonotonic -and $masteryWithinSafeguard -and $masteryUncappedOk -and $masteryHighOffsetOk
    Write-Host ('高偏移保护: 保护开启 250+100 -> ' + $masteryHighOffsetFirst + '/' + $masteryHighOffsetLast `
        + '（应 330/330）；关闭首阶 -> ' + $masteryHighOffsetUncapped + '（应 350）')

    # IsAutoAssign 必须读 MasteryAutoPlayer；RequiredLevel 必须把 MasteryDisableSafeguards 传给纯数值重载。
    $readsConfigField = {
        param($method, $fieldName)
        if ($null -eq $method) { return $false }
        $body = $method.GetMethodBody()
        if ($null -eq $body) { return $false }
        $il = $body.GetILAsByteArray()
        for ($i = 0; $i -lt ($il.Length - 4); $i++) {
            if ($il[$i] -ne 0x7B) { continue }   # ldfld
            $token = [BitConverter]::ToInt32($il, $i + 1)
            try { $field = $masteryRules.Module.ResolveField($token) } catch { $field = $null }
            if ($null -ne $field -and $field.Name -eq $fieldName) { return $true }
        }
        return $false
    }
    $autoPlayerWired = & $readsConfigField ($masteryRules.GetMethod('IsAutoAssign', $flags)) 'MasteryAutoPlayer'
    $requiredLevelHero = $masteryRules.GetMethod('RequiredLevel', $flags, $null,
        [Type[]]@([TaleWorlds.CampaignSystem.Hero],
                  [TaleWorlds.CampaignSystem.CharacterDevelopment.PerkObject]), $null)
    $safeguardsWired = & $readsConfigField $requiredLevelHero 'MasteryDisableSafeguards'
    $masteryWiringOk = $autoPlayerWired -and $safeguardsWired
    Write-Host ("精通接线: IsAutoAssign 读主角开关=" + $autoPlayerWired `
        + " / RequiredLevel 读保护开关=" + $safeguardsWired)

    $syncCommands = $asm.GetType('MultipleFix.SyncCommands', $true)
    $masteryKind = [string]$syncCommands.GetField('PerkMastery', $flags).GetValue($null)
    $masteryServer = $asm.GetType('MultipleFix.MasteryServer', $true)
    $masterySync = $asm.GetType('MultipleFix.MasterySync', $true)
    $masteryApply = $masteryServer.GetMethod('Apply', $flags)
    $applyParams = @($masteryApply.GetParameters())
    $masterySyncSource = Get-Content (Join-Path $repo 'mods\MultipleFix\Client\MasterySync.cs') -Raw -Encoding UTF8
    $masteryCompletionWired = [regex]::IsMatch($masterySyncSource,
        'Submitted\.Remove\(key\);\s+if \(!quiet\)\s+\{\s+Notify\("已精通')
    $masteryShapeOk = $masteryCompletionWired `
        -and $masteryKind -eq 'perk.mastery' `
        -and $null -ne $masteryServer.GetMethod('Install', $flags) `
        -and $null -ne $masterySync.GetMethod('Submit', $flags) `
        -and $null -ne $masterySync.GetMethod('ResetSession', $flags) `
        -and $masteryApply.ReturnType -eq [string] -and $applyParams.Count -eq 2 `
        -and $applyParams[0].ParameterType -eq [TaleWorlds.CampaignSystem.Hero] `
        -and $applyParams[1].ParameterType -eq [TaleWorlds.CampaignSystem.CharacterDevelopment.PerkObject]

    # 精通复用洗点归属：本人、同队、族长可以；普通同家族成员和其他玩家不能越权。
    $canReset = $asm.GetType('MultipleFix.PerkResetRules', $true).GetMethod('CanReset', $flags)
    $masteryPermissionOk = [bool]$canReset.Invoke($null, @('hero_a', 'hero_a', $false, $false, $false, $false, $false)) `
        -and [bool]$canReset.Invoke($null, @('hero_a', 'hero_b', $true, $false, $true, $false, $false)) `
        -and [bool]$canReset.Invoke($null, @('hero_a', 'hero_b', $true, $true, $false, $false, $false)) `
        -and (-not [bool]$canReset.Invoke($null, @('hero_a', 'hero_b', $true, $false, $false, $false, $false))) `
        -and (-not [bool]$canReset.Invoke($null, @('hero_a', 'hero_b', $true, $true, $true, $true, $false))) `
        -and (-not [bool]$canReset.Invoke($null, @('hero_a', 'hero_b', $true, $true, $false, $false, $true)))

    $uiTargets = @()
    $characterDeveloperType = $vmAssembly.GetType(
        'TaleWorlds.CampaignSystem.ViewModelCollection.CharacterDeveloper.CharacterDeveloperVM', $true)
    $skillVmType = $vmAssembly.GetType(
        'TaleWorlds.CampaignSystem.ViewModelCollection.CharacterDeveloper.SkillVM', $true)
    $perkVmType = $vmAssembly.GetType(
        'TaleWorlds.CampaignSystem.ViewModelCollection.CharacterDeveloper.PerkVM', $true)
    $uiTargets += $characterDeveloperType.GetMethod('RefreshCharacterSelector', $flags)
    $uiTargets += $characterDeveloperType.GetMethod('OnFinalize', $flags)
    $uiTargets += $skillVmType.GetMethod('RefreshWithCurrentValues', $flags)
    $uiTargets += $skillVmType.GetMethod('RefreshNumOfUnopenedPerks', $flags)
    $uiTargets += $perkVmType.GetMethod('RefreshState', $flags)
    $uiTargets += $perkVmType.GetMethod('ExecuteStartSelection', $flags)

    $widgetsPath = Join-Path $gameBin 'TaleWorlds.MountAndBlade.GauntletUI.Widgets.dll'
    $widgetsAssembly = [System.Reflection.Assembly]::LoadFrom($widgetsPath)
    $barType = $widgetsAssembly.GetType(
        'TaleWorlds.MountAndBlade.GauntletUI.Widgets.CharacterDeveloper.PerkSelectionBarWidget', $true)
    $uiTargets += $barType.GetMethod('OnLateUpdate', $flags)
    [void][System.Reflection.Assembly]::LoadFrom((Join-Path $sandBoxBin 'SandBox.GauntletUI.dll'))
    $uiTargetsOk = $uiTargets.Count -eq 7 -and @($uiTargets | Where-Object { $null -eq $_ }).Count -eq 0

    $characterUiType = $asm.GetType('MultipleFix.CharacterScreenPatches', $true)
    $uiInstalled = [bool]$characterUiType.GetMethod('TryInstall', $flags).Invoke($null, @())
    if ($null -ne $all) { $patchedMethods = $all.Invoke($null, [object[]]@()) }
    $uiPatchCount = 0
    foreach ($uiTarget in $uiTargets) {
        if ($null -ne $uiTarget -and $patchedMethods -contains $uiTarget) { $uiPatchCount++ }
    }
    $uiPatchOk = $uiTargetsOk -and $uiInstalled -and $uiPatchCount -eq 7

    # Skills.Add/Clear/Add 必须覆盖 ListChanged 重入；回调中退订同一事件会修改列表并抛异常。
    $heroMarkersOk = $false
    try {
        $markersType = $asm.GetType('MultipleFix.HeroListMarkers', $true)
        $rowType = $markersType.GetNestedType('Row', [System.Reflection.BindingFlags]'NonPublic')
        $heroItemType = $vmAssembly.GetType(
            'TaleWorlds.CampaignSystem.ViewModelCollection.CharacterDeveloper.CharacterDeveloperHeroItemVM', $true)
        $coreVmAssembly = [System.Reflection.Assembly]::LoadFrom(
            (Join-Path $gameBin 'TaleWorlds.Core.ViewModelCollection.dll'))
        $selectorItemType = $coreVmAssembly.GetType(
            'TaleWorlds.Core.ViewModelCollection.Selector.SelectorItemVM', $true)
        $skillListType = [TaleWorlds.Library.MBBindingList`1].MakeGenericType($skillVmType)
        $trackedSkillsType = [System.Collections.Generic.List`1].MakeGenericType($skillVmType)
        $skillList = [Activator]::CreateInstance($skillListType)
        $trackedSkills = [Activator]::CreateInstance($trackedSkillsType)
        $heroItem = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($heroItemType)
        $selectorItem = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($selectorItemType)
        $row = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($rowType)
        $heroItemType.GetField('_skills', [System.Reflection.BindingFlags]'Instance,NonPublic').SetValue($heroItem, $skillList)
        $rowType.GetField('_hero', $flags).SetValue($row, $heroItem)
        $rowType.GetField('_selector', $flags).SetValue($row, $selectorItem)
        $rowType.GetField('_skills', $flags).SetValue($row, $trackedSkills)
        $rowType.GetField('_skillList', $flags).SetValue($row, $skillList)
        $onSkillList = $rowType.GetMethod('OnSkillList', $flags)
        $listHandler = [Delegate]::CreateDelegate([TaleWorlds.Library.ListChangedEventHandler], $row, $onSkillList)
        $skillListType.GetEvent('ListChanged').AddEventHandler($skillList, $listHandler)
        $addSkill = $skillListType.GetMethod('Add')
        $skill1 = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($skillVmType)
        $skill2 = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($skillVmType)
        $addSkill.Invoke($skillList, @($skill1))
        $addSkill.Invoke($skillList, @($skill2))
        $twoAddsOk = $trackedSkills.Count -eq 2
        $skillListType.GetMethod('Clear').Invoke($skillList, @())
        $resetOk = $trackedSkills.Count -eq 0
        $skill3 = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($skillVmType)
        $addSkill.Invoke($skillList, @($skill3))
        $heroMarkersOk = $twoAddsOk -and $resetOk -and $trackedSkills.Count -eq 1
        Write-Host ("角色提醒事件重放: 连续 Add=" + $twoAddsOk + " / Clear=" + $resetOk `
            + " / Clear 后 Add=" + ($trackedSkills.Count -eq 1))
    } catch {
        Write-Host ("  FAIL 角色提醒事件重放：" + $_.Exception.GetBaseException().Message) -ForegroundColor Red
    }

    $growthRegistered = ($featureIds -contains 'mastery') -and ($featureIds -contains 'character-screen')
    $forbiddenRefs = @($asm.GetReferencedAssemblies() | Where-Object {
        $_.Name -in @('0Harmony', 'Common', 'CoopSync', 'UIExtenderEx')
    })
    $dependencyOk = $forbiddenRefs.Count -eq 0

    $growthOk = $growthCfgOk -and $rateShapeOk -and $explainedScaleOk -and $playerScopeWired -and $thresholdsOk `
        -and $masteryWiringOk -and $masteryShapeOk -and $masteryPermissionOk -and $uiPatchOk -and $heroMarkersOk `
        -and $growthRegistered -and $dependencyOk
    Write-Host ("学习效率重写形状=" + $rateShapeOk + " / 经验精确倍乘=" + $explainedScaleOk `
        + " / 玩家家族判定=" + $playerScopeWired + " / 阈值、单调、保护与高偏移=" + $thresholdsOk)
    Write-Host ("perk.mastery 与入口形状=" + $masteryShapeOk + " / 服务端归属权限=" + $masteryPermissionOk)
    Write-Host ("角色 UI 目标=" + $uiTargetsOk + " / 已安装=" + $uiInstalled + " / 已挂=" + $uiPatchCount + "/7")
    Write-Host ("功能注册=" + $growthRegistered + " / 主 DLL 无禁止编译期依赖=" + $dependencyOk)
} catch {
    $growthOk = $false
    Write-Host ('  FAIL 成长/角色界面自检异常：' + $_.Exception.GetBaseException().Message) -ForegroundColor Red
}

if (-not $isPatched) { exit 1 }
if (-not $ok) { exit 1 }
if (-not $armyOk) { exit 1 }
if (-not $armyPatched) { exit 1 }
if (-not $mercTrue -or -not $mercFalse -or -not $mercNull) { exit 1 }
if (-not $noDonateOk) { exit 1 }
if (-not $noConscriptOk) { exit 1 }
if (-not $leavePatched) { exit 1 }
if (-not $gatherPatched) { exit 1 }
if (-not $leaveSafe -or -not $gatherSafe) { exit 1 }
if (-not $overrideJudge) { exit 1 }
if ($otherJudge) { exit 1 }
if (-not $donateBlocked) { exit 1 }
if (-not $conscriptFiltered) { exit 1 }
if (-not $initialTroopsOk) { exit 1 }
if (-not $initialCfgOk) { exit 1 }
if (-not $bsClampOk) { exit 1 }
if (-not $bsCfgOk) { exit 1 }
if (-not $growthCfgOk) { exit 1 }
if (-not $slotLogicOk) { exit 1 }
if (-not $crossSideOk) { exit 1 }
if (-not $spawnBudgetOk) { exit 1 }
if (-not $horseOk) { exit 1 }
if (-not $managedRuntimeOk) { exit 1 }
if (-not $bsRegistered) { exit 1 }
if (-not $bsTargetExists) { exit 1 }
if (-not $bsRuntimeOk) { exit 1 }
if (-not $clanOk) { exit 1 }
if (-not $equipOk) { exit 1 }
if (-not $growthOk) { exit 1 }
if ($null -ne $vmAssembly) {
    if (-not $siegeOk) { exit 1 }
    if (-not $siegePatched.Helper) { exit 1 }
    if (-not $siegePatched.Notification) { exit 1 }
    if (-not $siegePatched.Decisions) { exit 1 }
    if (-not $siegePredicate) { exit 1 }
} else {
    Write-Host "WARN: 没有加载到 ViewModelCollection，围城投票那三条补丁未验证" -ForegroundColor DarkYellow
}
exit 0