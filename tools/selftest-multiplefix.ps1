# MultipleFix 离线自检：不启动游戏，只验证「补丁能不能装上」。
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-multiplefix.ps1
#
# 做的事：
#   1) 用客户端的那套 .NET Framework 4.7.2 运行时（Windows PowerShell 本身就是）加载
#      游戏程序集 + Coop 的 0Harmony + 我们的 MultipleFix.dll；
#   2) 反射构造 Config（打开 clan_party_local_recruit），塞进 SubModule.Cfg；
#   3) 调 ClanRecruitFeature.TryEnable()，看 Harmony 是否真的把 postfix 挂到了
#      AiVisitSettlementBehavior.FillSettlementsToVisitWithDistancesAsDays 上；
#   4) 调 MercenaryArmyFeature.TryEnable()，确认 DefaultArmyManagementCalculationModel.CanPlayerCreateArmy
#      也挂上了，并用一个「没有构造函数」的假 Clan 验证雇佣兵判定；
#   5) 调部队保护两个功能：确认 GarrisonTroopsCampaignBehavior.LeaveTroopsToGarrison /
#      Army.Gather 真的挂上，并用假 Clan / 假 MobileParty + TestPlayerClanOverride 钩子
#      验证「玩家家族部队被拦下 / 被征收名单剔除」；
#   6) 打印 multiple_fix.log。
#
# 不会启动战役、不会改任何文件（日志写到临时目录）。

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
if (-not (Test-Path (Join-Path $gameBin 'TaleWorlds.CampaignSystem.dll'))) {
    throw "game assemblies not found under $gameBin"
}

$logDir = Join-Path ([System.IO.Path]::GetTempPath()) ('multiplefix-selftest-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

# 让后面 OnSubModuleLoad 里的 Log.Init 也写到这里，别把 multiple_fix.log 落进 stage\ 被一起打包
$env:MULTIPLEFIX_LOG_DIR = $logDir

# 让程序集从游戏目录解析（Windows PowerShell 是 .NET Framework 4.7.2，和客户端一致）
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

# 先按游戏自己的顺序把要用到的程序集加载好
foreach ($name in @('TaleWorlds.Library', 'TaleWorlds.Core', 'TaleWorlds.ObjectSystem',
                    'TaleWorlds.Localization', 'TaleWorlds.MountAndBlade', 'TaleWorlds.CampaignSystem')) {
    [void][System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin ($name + '.dll')))
}

# 真实游戏里 0Harmony 由 Coop 模块加载；这里手工模拟同样的前提。
# 不预加载也能跑（MultipleFix 会自己从 Coop 模块目录找），但那测的不是实际加载顺序。
$harmonyPath = Join-Path $coopBin '0Harmony.dll'
if (Test-Path $harmonyPath) {
    [void][System.Reflection.Assembly]::LoadFrom($harmonyPath)
    Write-Host ("0Harmony: " + $harmonyPath) -ForegroundColor DarkGray
}

# 尽量把 Coop 的 GameInterface 也加载进来，好验证「玩家家族判定」走的是 Coop 而不是单机兜底。
# 加载失败不算错：那说明这台机器的 Coop 程序集版本不兼容本脚本，只是少验证一条路径。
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

# 日志类已经搬到 CoopBridge（源码级编进本模组）：签名是 Log.Init(tag, filePath, debug)。
$logFile = Join-Path $logDir 'multiple_fix.log'
$logType = $asm.GetType('CoopBridge.Log', $true)
$logType.GetMethod('Init', $flags).Invoke($null, [object[]]@([string]'MultipleFix', [string]$logFile, [bool]$true)) | Out-Null

$cfgType = $asm.GetType('MultipleFix.Config', $true)
$cfg = [Activator]::CreateInstance($cfgType, $true)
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

# 再独立确认一次：方法上确实挂着我们的 postfix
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

# ── 雇佣兵建军团 ──────────────────────────────────────────────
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

# 用一个「没有构造函数」的假 Clan 验证判定：有王国 + 雇佣兵 -> true；没有王国 / null -> false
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

# ── 围城中参与王国决策 ────────────────────────────────────────
# 目标在 TaleWorlds.CampaignSystem.ViewModelCollection（客户端 UI 程序集，专用服务器不加载）。
# 这台机器有游戏本体，能加载就顺带验证；加载不了只报警告，不判定失败。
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

# ── 玩家家族部队：不捐兵 / 不被 NPC 军团征召 ────────────────────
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

# GetAllPatchedMethods 是快照，必须在装完这批补丁之后重新取一次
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
    # __args = null（空数组/PowerShell 装箱问题不在这里测）
    $leaveSafe = [bool]$leavePrefix.Invoke($null, [object[]]@($null))
} catch {
    Write-Host ("LeaveTroopsToGarrison.Prefix 抛异常: " + $_.Exception.InnerException.Message) -ForegroundColor Red
}
try {
    # __instance = null
    $gatherSafe = [bool]$gatherPrefix.Invoke($null, [object[]]@($null, $null))
} catch {
    Write-Host ("Army.Gather.Prefix 抛异常: " + $_.Exception.InnerException.Message) -ForegroundColor Red
}
Write-Host ("prefix 空参数安全返回 true: 捐兵=" + $leaveSafe + " / 征召=" + $gatherSafe)

# ── 逻辑自检：假 Clan / 假 MobileParty + 自检钩子，验证两个前缀真的会拦 ──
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

# 自检钩子：强制这个家族 = 玩家家族
$overrideField.SetValue($null, $fakePlayerClan)
$overrideJudge = [bool]$isPlayerClanPartyMethod.Invoke($null, [object[]]@([object]$fakePlayerParty))
$otherJudge = [bool]$isPlayerClanMethod.Invoke($null, [object[]]@([object]$fakeOtherClan))

# 捐兵前缀：玩家家族队伍必须返回 false（跳过捐兵）
$donateArgs = [object[]]::new(1)
$donateArgs[0] = [object[]]@([object]$fakePlayerParty)
$donateBlocked = -not [bool]$leavePrefix.Invoke($null, $donateArgs)

# 征召名单过滤：玩家家族队伍必须被剔掉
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

# ── 战场人数覆盖（Coop BattleSizeProvider）──────────────────────
Write-Host ""
Write-Host "== 战场人数覆盖 ==" -ForegroundColor Cyan
$bsType = $asm.GetType('MultipleFix.BattleSizeFeature', $true)
$clampMethod = $bsType.GetMethod('Clamp', $flags)
$clampLow  = [int]$clampMethod.Invoke($null, [object[]]@([int]150))
$clampHigh = [int]$clampMethod.Invoke($null, [object[]]@([int]2500))
$clampMid  = [int]$clampMethod.Invoke($null, [object[]]@([int]1500))
$bsClampOk = ($clampLow -eq 200 -and $clampHigh -eq 2000 -and $clampMid -eq 1500)
Write-Host ("Clamp: 150->$clampLow / 2500->$clampHigh / 1500->$clampMid")

# 配置解析（打补丁的人最容易在这写错上下界）
# 新签名是 Config.Load(out bool createdDefaultFile)：读 CoopData\mod-config.json 的 multipleFix 段。
# 用 COOPDATA_DIR 把 DataRoot 指到临时目录，再写一份 JSON 进去 —— 绝不碰真实 CoopData。
$env:COOPDATA_DIR = $logDir
$tmpModConfig = Join-Path $logDir 'mod-config.json'
$tmpModJson = '{"multipleFix":{"battle_size_override":true,"battle_size":5000}}'
[System.IO.File]::WriteAllText($tmpModConfig, $tmpModJson, (New-Object System.Text.UTF8Encoding($false)))
$loadMethod = $cfgType.GetMethod('Load', $flags)
$loadArgs = [object[]]::new(1)
$loadArgs[0] = $false
$bsCfgParsed = $loadMethod.Invoke($null, $loadArgs)
$bsParsedValue = [int]$cfgType.GetField('BattleSize', $flags).GetValue($bsCfgParsed)
$bsParsedSwitch = [bool]$cfgType.GetField('BattleSizeOverride', $flags).GetValue($bsCfgParsed)
Write-Host ("配置解析: battle_size=5000 -> $bsParsedValue / override=$bsParsedSwitch")
$bsCfgOk = ($bsParsedValue -eq 2000 -and $bsParsedSwitch)

# 功能是否注册进 AllFeatures（漏注册 = 配置写了也不生效）
$allFeatures = $subType.GetField('AllFeatures', $flags).GetValue($null)
$featureIds = @($allFeatures | ForEach-Object { $_.GetType().GetProperty('Id', $flags).GetValue($_, $null) })
$bsRegistered = $featureIds -contains 'battle_size_override'
Write-Host ("功能已注册: " + $bsRegistered + " | features: " + ($featureIds -join ', '))

# Coop 的 Missions.dll 里确实有这两个名字（本脚本不加载 Coop 程序集，只看元数据字符串）
$missionsDll = Join-Path $coopBin 'Missions.dll'
$bsTargetExists = $false
if (Test-Path $missionsDll) {
    $metaText = [System.Text.Encoding]::UTF8.GetString([System.IO.File]::ReadAllBytes($missionsDll))
    $bsTargetExists = ($metaText.Contains('BattleSizeProvider') -and $metaText.Contains('GetBattleSize'))
}
Write-Host ("Coop 目标存在（Missions.dll 元数据）: " + $bsTargetExists)

# 尝试真的装一次：本脚本没加载 Missions.dll，预期返回 False（SKIP），不能算失败
$bsFeature = [Activator]::CreateInstance($bsType, $true)
$cfgType.GetField('BattleSizeOverride', $flags).SetValue($cfg, $true)
$cfgType.GetField('BattleSize', $flags).SetValue($cfg, [int]1500)
$subType.GetField('Cfg', $flags).SetValue($null, $cfg)
$bsInstalled = [bool]$bsType.GetMethod('TryEnable', $flags).Invoke($bsFeature, [object[]]@())
if ($bsInstalled) {
    Write-Host "战场人数补丁已安装（本机加载了 Missions.dll）" -ForegroundColor Green
} else {
    Write-Host "SKIP: 本机 selftest 未加载 Coop 的 Missions.dll，补丁安装留给测试服冒烟验证（multiple_fix.log 会写「[battle-size] 补丁已安装: ...GetBattleSize」）" -ForegroundColor DarkYellow
}
# 4) 走一遍真实的模块加载入口 OnSubModuleLoad：读配置 + 启用功能 + 写日志
Write-Host ""
Write-Host "== OnSubModuleLoad ==" -ForegroundColor Cyan
$sub = [Activator]::CreateInstance($subType, $true)
$subType.GetMethod('OnSubModuleLoad', [System.Reflection.BindingFlags]'Instance,NonPublic,Public').Invoke($sub, [object[]]@()) | Out-Null
Get-Content $logFile -Encoding UTF8 | Select-Object -Last 12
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
if (-not $bsClampOk) { exit 1 }
if (-not $bsCfgOk) { exit 1 }
if (-not $bsRegistered) { exit 1 }
if (-not $bsTargetExists) { exit 1 }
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
