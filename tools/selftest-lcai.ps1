# PM clamp：宣战 [0.3, 2.5]、议和 [0.4, 2.0]、进攻/防守 [0.4, 2.5]、劫掠 [0.2, 3.0]。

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
if (-not (Test-Path (Join-Path $gameBin 'TaleWorlds.CampaignSystem.dll'))) {
    throw "game assemblies not found under $gameBin"
}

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
                    'TaleWorlds.Localization', 'TaleWorlds.CampaignSystem')) {
    $path = Join-Path $gameBin ($name + '.dll')
    if (Test-Path $path) {
        try { [void][System.Reflection.Assembly]::LoadFrom($path) }
        catch { Write-Host ("skip " + $name + ": " + $_.Exception.Message) -ForegroundColor DarkYellow }
    }
}

$campAsm = [System.AppDomain]::CurrentDomain.GetAssemblies() |
    Where-Object { $_.GetName().Name -eq 'TaleWorlds.CampaignSystem' } | Select-Object -First 1
if ($null -eq $campAsm) { throw 'TaleWorlds.CampaignSystem not loaded' }

$failures = New-Object System.Collections.Generic.List[string]

Write-Host '== 1. 原版方法还在吗 ==' -ForegroundColor Cyan
$targets = @(
    @('TaleWorlds.CampaignSystem.GameComponents.DefaultDiplomacyModel', 'GetScoreOfDeclaringWar', 5, 'Single', '宣战'),
    @('TaleWorlds.CampaignSystem.GameComponents.DefaultDiplomacyModel', 'GetScoreOfDeclaringPeaceForClan', 5, 'Single', '议和'),
    @('TaleWorlds.CampaignSystem.GameComponents.DefaultDiplomacyModel', 'GetScoreOfClanToJoinKingdom', 2, 'Single', '投靠'),
    @('TaleWorlds.CampaignSystem.GameComponents.DefaultDiplomacyModel', 'GetEffectiveRelationChange', 3, 'Int32', '好感'),
    @('TaleWorlds.CampaignSystem.GameComponents.DefaultArmyManagementCalculationModel', 'CanLordCreateArmy', 2, 'Boolean', '军团否决'),
    @('TaleWorlds.CampaignSystem.GameComponents.DefaultAllianceModel', 'GetSupportScoreOfStartingAllianceForClan', 5, 'Single', '结盟'),
    @('TaleWorlds.CampaignSystem.GameComponents.DefaultAllianceModel', 'GetScoreOfJoiningWar', 5, 'Single', '参战'),
    @('TaleWorlds.CampaignSystem.GameComponents.DefaultTradeAgreementModel', 'GetScoreOfStartingTradeAgreement', 5, 'Single', '贸易协定'),
    @('TaleWorlds.CampaignSystem.GameComponents.DefaultTargetScoreCalculatingModel', 'CalculateOffensivePatrollingScoreForSettlement', 3, 'Single', '攻势巡逻'),
    @('TaleWorlds.CampaignSystem.GameComponents.DefaultTargetScoreCalculatingModel', 'CalculateDefensivePatrollingScoreForSettlement', 3, 'Single', '守势巡逻'),
    @('TaleWorlds.CampaignSystem.GameComponents.DefaultCombatSimulationModel', 'GetBattleAdvantage', 3, 'Void', '自动战斗'),
    @('TaleWorlds.CampaignSystem.GameComponents.DefaultPartyWageModel', 'GetTotalWage', 3, 'ExplainedNumber', '工资'),
    @('TaleWorlds.CampaignSystem.GameComponents.DefaultPartySizeLimitModel', 'GetPartyMemberSizeLimit', 3, 'ExplainedNumber', '带兵上限'),
    @('TaleWorlds.CampaignSystem.GameComponents.DefaultArmyManagementCalculationModel', 'CalculatePartyInfluenceCost', 2, 'Int32', '军团影响力')
)
foreach ($t in $targets) {
    $type = $campAsm.GetType($t[0])
    if ($null -eq $type) {
        Write-Host ("  MISS  " + $t[0] + "（类型不见了）") -ForegroundColor Red
        $failures.Add('type ' + $t[0])
        continue
    }
    $method = $type.GetMethod($t[1])
    if ($null -eq $method) {
        Write-Host ("  MISS  " + $type.Name + '.' + $t[1]) -ForegroundColor Red
        $failures.Add('method ' + $type.Name + '.' + $t[1])
        continue
    }
    $expectedReturn = $t[3]
    $actualReturn = $method.ReturnType.Name
    $paramCount = $method.GetParameters().Length
    $ok = ($actualReturn -eq $expectedReturn) -and ($paramCount -eq $t[2])
    $mark = 'DRIFT'
    $color = 'Red'
    if ($ok) { $mark = 'OK   '; $color = 'DarkGray' }
    Write-Host ("  $mark " + $type.Name + '.' + $t[1] + " -> " + $actualReturn + '(' + $paramCount + ' 参)  [' + $t[4] + ']') -ForegroundColor $color
    if (-not $ok) { $failures.Add('signature ' + $type.Name + '.' + $t[1]) }
}

Write-Host ''
Write-Host '== 2. 公式表（PM 档位）==' -ForegroundColor Cyan
$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
$vecType = $asm.GetType('LivingCharacters.PersonalityVector', $true)
$modType = $asm.GetType('LivingCharacters.PersonalityModifiers', $true)
if ($null -eq $modType) {
    $failures.Add('PersonalityModifiers missing')
    Write-Host '  PersonalityModifiers 不在 DLL 里' -ForegroundColor Red
}
else {
    function New-Vector([single]$agg, [single]$def, [single]$raid, [single]$dip,
                        [single]$eco, [single]$soc, [single]$cmb, [single]$risk,
                        [single]$loy, [single]$mer) {
        $v = [Activator]::CreateInstance($vecType)
        $vecType.GetField('Aggression').SetValue($v, $agg)
        $vecType.GetField('Defensiveness').SetValue($v, $def)
        $vecType.GetField('Raiding').SetValue($v, $raid)
        $vecType.GetField('Diplomacy').SetValue($v, $dip)
        $vecType.GetField('Economy').SetValue($v, $eco)
        $vecType.GetField('Social').SetValue($v, $soc)
        $vecType.GetField('Combat').SetValue($v, $cmb)
        $vecType.GetField('RiskTaking').SetValue($v, $risk)
        $vecType.GetField('Loyalty').SetValue($v, $loy)
        $vecType.GetField('Mercy').SetValue($v, $mer)
        return $v
    }

    function Invoke-Mod([string]$name, $arguments) {
        return [single]$modType.GetMethod($name).Invoke($null, $arguments)
    }

    # 每个域的实参形状不一样：带 weight 的是乘数，RelationSide / CreateArmy 只吃一个向量。
    function Get-Args([string]$name, $vector, [single]$weight) {
        if ($name -eq 'JoinKingdom') { return @($vector, [single]0.0, [single]0.0, $weight) }
        if ($name -eq 'RelationSide') { return @($vector) }
        if ($name -eq 'CreateArmy') { return @($vector) }
        return @($vector, $weight)
    }

    $high = New-Vector 1 1 1 1 1 1 1 1 1 1
    $low = New-Vector -1 -1 -1 -1 -1 -1 -1 -1 -1 -1
    $aggressive = New-Vector 1 -1 1 -1 -1 -1 1 1 -1 -1

    $cases = @(
        @('War', 'War', 0.3, 2.5),
        @('Peace', 'Peace', 0.4, 2.0),
        @('JoinKingdom', 'Join', 0.92, 1.08),
        @('RelationSide', 'RelationSide', 0.5, 1.8),
        @('CreateArmy', 'CreateArmy', 0.3, 2.0)
    )

    foreach ($case in $cases) {
        $methodName = $case[0]
        $min = [single]$case[2]
        $max = [single]$case[3]

        $hi = Invoke-Mod $methodName (Get-Args $methodName $high 1.0)
        $lo = Invoke-Mod $methodName (Get-Args $methodName $low 1.0)
        $off = Invoke-Mod $methodName (Get-Args $methodName $high 0.0)

        Write-Host ("  {0,-14} 全高={1:0.000}  全低={2:0.000}  weight=0 -> {3:0.000}" -f $case[1], $hi, $lo, $off)

        foreach ($value in @($hi, $lo)) {
            if ($value -lt ($min - 0.0005) -or $value -gt ($max + 0.0005)) {
                Write-Host ("    越界：期望 [{0}, {1}]，实际 {2}" -f $min, $max, $value) -ForegroundColor Red
                $failures.Add($methodName + ' range')
            }
        }

        # 只有真正的「乘数」在 weight=0 时必须等于 1.0。
        # RelationSide / CreateArmy 是单侧值，要过 Blend 才是乘数。
        if ($methodName -eq 'RelationSide') {
            $blended = Invoke-Mod 'Blend' @([single]$off, [single]0.0)
            if ([math]::Abs($blended - 1.0) -gt 0.0005) {
                Write-Host '    Blend(RelationSide, 0) 应该恒为 1.0' -ForegroundColor Red
                $failures.Add('RelationSide blend0')
            }
        }
        elseif ($methodName -ne 'CreateArmy') {
            if ([math]::Abs($off - 1.0) -gt 0.0005) {
                Write-Host '    weight=0 应该恒为 1.0' -ForegroundColor Red
                $failures.Add($methodName + ' weight0')
            }
        }
    }

    $extra = @(
        @('TroopGrowth', 0.5, 1.5),
        @('Wage', 0.7, 1.2),
        @('Recruitment', 0.5, 2.0),
        @('VoteSupport', 0.90, 1.10),
        @('BattleAdvantage', 0.3, 2.5)
    )
    foreach ($e in $extra) {
        if ($e[0] -eq 'BattleAdvantage') {
            $hi = Invoke-Mod $e[0] @($high, $true, [single]1.0, [single]1.0)
            $lo = Invoke-Mod $e[0] @($low, $true, [single]1.0, [single]1.0)
        }
        else {
            $hi = Invoke-Mod $e[0] @($high, [single]1.0)
            $lo = Invoke-Mod $e[0] @($low, [single]1.0)
        }
        Write-Host ("  {0,-14} 全高={1:0.000}  全低={2:0.000}  期望 [{3}, {4}]" -f $e[0], $hi, $lo, $e[1], $e[2])
        foreach ($value in @($hi, $lo)) {
            if ($value -lt ([single]$e[1] - 0.0005) -or $value -gt ([single]$e[2] + 0.0005)) {
                Write-Host '    越界' -ForegroundColor Red
                $failures.Add($e[0] + ' range')
            }
        }
    }

    # 结盟是 PM 的加项，不是乘数；范围为 ±25。
    $allianceHi = Invoke-Mod 'AllianceSupport' @($high, [single]1.0, [single]1.0, [single]1.0)
    $allianceLow = Invoke-Mod 'AllianceSupport' @($low, [single]-1.0, [single]-1.0, [single]1.0)
    Write-Host ("  AllianceSupport 全高={0:0.0}  全低={1:0.0}  期望 ±25 内" -f $allianceHi, $allianceLow)
    if ($allianceHi -gt 25.0005 -or $allianceHi -lt -25.0005 -or $allianceLow -gt 25.0005 -or $allianceLow -lt -25.0005) {
        $failures.Add('AllianceSupport range')
    }

    $targets2 = @(
        @('Besieger', 0.4, 2.5),
        @('Defender', 0.4, 2.5),
        @('Raider', 0.2, 3.0)
    )
    foreach ($t2 in $targets2) {
        $type = $campAsm.GetType('TaleWorlds.CampaignSystem.Army+ArmyTypes')
        $value = [System.Enum]::Parse($type, $t2[0])
        $result = Invoke-Mod 'Target' @($aggressive, $value, [single]1.0, [single]1.0, [single]1.0)
        Write-Host ("  Target({0,-9}) 好战向量={1:0.000}  期望区间 [{2}, {3}]" -f $t2[0], $result, $t2[1], $t2[2])
        if ($result -lt ([single]$t2[1] - 0.0005) -or $result -gt ([single]$t2[2] + 0.0005)) {
            Write-Host '    越界' -ForegroundColor Red
            $failures.Add('Target ' + $t2[0])
        }
    }

    $clamped = Invoke-Mod 'SafetyClamp' @([single]5.0, [single]2.5)
    Write-Host ("  SafetyClamp(5.0, 2.5) = {0:0.000}（期望 3.500）" -f $clamped)
    if ([math]::Abs($clamped - 3.5) -gt 0.0005) {
        $failures.Add('SafetyClamp')
    }
}

Write-Host ''
Write-Host '== 2b. 票权层（PM WarPeaceDecisionInfluence，加性 ±18）==' -ForegroundColor Cyan
$voteType = $asm.GetType('LivingCharacters.VoteInfluence')
if ($null -eq $voteType) {
    Write-Host '  VoteInfluence 不在 DLL 里' -ForegroundColor Red
    $failures.Add('VoteInfluence missing')
}
else {
    function Invoke-Vote([string]$name, $arguments) {
        return [single]$voteType.GetMethod($name).Invoke($null, [object[]]$arguments)
    }
    function Check-Points([string]$name, [single]$actual, [single]$expected) {
        $ok = [math]::Abs($actual - $expected) -le 0.01
        $mark = 'FAIL'
        if ($ok) { $mark = 'PASS' }
        Write-Host ("  {0}  {1,-18} 实际={2:0.00}  期望={3:0.00}" -f $mark, $name, $actual, $expected) -ForegroundColor $(if ($ok) { 'DarkGray' } else { 'Red' })
        if (-not $ok) { $script:failures.Add($name) }
    }

    # 全高向量：主战 +0.42*18 = 7.56，主和 -0.37*18 = -6.66。
    Check-Points 'War 全高' (Invoke-Vote 'War' @($high, [single]0.0, [single]0.0)) 7.56
    Check-Points 'War 全低' (Invoke-Vote 'War' @($low, [single]0.0, [single]0.0)) -7.56
    Check-Points 'Peace 全高' (Invoke-Vote 'Peace' @($high, [single]0.0, [single]0.0)) -6.66
    Check-Points 'Peace 全低' (Invoke-Vote 'Peace' @($low, [single]0.0, [single]0.0)) 6.66

    # 厌战 1.0 + 对敌好感 1.0：Peace 的 pull = (0.16+0.14)*22 = 6.6。
    Check-Points 'Peace 厌战+好感' (Invoke-Vote 'Peace' @($low, [single]1.0, [single]1.0)) 13.26
    # 好感取 5.0（非法值）验证 ±18 收口。
    Check-Points 'War 收口 -18' (Invoke-Vote 'War' @($low, [single]1.0, [single]5.0)) -18.0

    # 政策：全高向量 + 平等派权重 1 = 1.0*1.0*18 = 18；反号与「未执行」都要联动。
    Check-Points 'Policy 平等 通过' (Invoke-Vote 'Policy' @($high, [single]1.0, [single]0.0, [single]0.0, $true, $false)) 18.0
    Check-Points 'Policy 平等 否决' (Invoke-Vote 'Policy' @($high, [single]1.0, [single]0.0, [single]0.0, $false, $false)) -18.0
    Check-Points 'Policy 反号 通过' (Invoke-Vote 'Policy' @($high, [single]1.0, [single]0.0, [single]0.0, $true, $true)) -18.0
    Check-Points 'Policy 反号 否决' (Invoke-Vote 'Policy' @($high, [single]1.0, [single]0.0, [single]0.0, $false, $true)) 18.0

    Check-Points 'TownStress 最差' (Invoke-Vote 'TownStress' @([single]0.0, [single]0.0)) 1.0
    Check-Points 'TownStress 最好' (Invoke-Vote 'TownStress' @([single]100.0, [single]100.0)) 0.0
    Check-Points 'Instability 均值' (Invoke-Vote 'Instability' @([single]1.5, [int]2)) 0.75
    Check-Points 'Instability 无城' (Invoke-Vote 'Instability' @([single]0.0, [int]0)) 0.0
}

Write-Host ''
Write-Host '== 2c. 联动特质（PM InternalLinkedTraitCatalog，65% 一条）==' -ForegroundColor Cyan
$linkedType = $asm.GetType('LivingCharacters.LinkedTraits')
if ($null -eq $linkedType) {
    Write-Host '  LinkedTraits 不在 DLL 里' -ForegroundColor Red
    $failures.Add('LinkedTraits missing')
}
else {
    $flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
    $count = [int]$linkedType.GetProperty('Count').GetValue($null)
    Write-Host ("  目录条数 = {0}（期望 19）" -f $count)
    if ($count -ne 19) { $failures.Add('LinkedTraits count') }

    # Legacy 档下 Material 就是 StringId，不用真起战役就能验分布与确定性。
    $stateType = $asm.GetType('LivingCharacters.PersonalityState', $true)
    $loaded = [bool]$stateType.GetMethod('LoadServer', $flags).Invoke($null, [object[]]@([int]0, [string]'', [int]0))
    $nameOf = $linkedType.GetMethod('NameOf', $flags)
    $picked = 0
    $unstable = 0
    $sample = 400
    for ($i = 0; $i -lt $sample; $i++) {
        $id = 'lt_hero_' + $i
        $name = [string]$nameOf.Invoke($null, [object[]]@($id))
        if ($name.Length -gt 0) {
            $picked++
        }
        if (-not ($name -ceq [string]$nameOf.Invoke($null, [object[]]@($id)))) { $unstable++ }
    }
    $ratio = $picked / $sample
    Write-Host ("  Legacy 就绪={0}  400 人命中 {1} 人（{2:0.000}，期望 0.65±0.08），重复计算不一致 {3} 人" -f $loaded, $picked, $ratio, $unstable)
    if (-not $loaded) { $failures.Add('LinkedTraits state') }
    if ([math]::Abs($ratio - 0.65) -gt 0.08) { $failures.Add('LinkedTraits ratio') }
    if ($unstable -ne 0) { $failures.Add('LinkedTraits stable') }

    $describe = [string]$asm.GetType('LivingCharacters.PersonalityTraits', $true).GetMethod('Describe', $flags).Invoke($null, [object[]]@('lt_hero_0'))
    Write-Host ("  Describe(lt_hero_0) = '{0}'" -f $describe)
}

Write-Host ''
Write-Host '== 3. 第三方介入（PM 的 8 档动作）==' -ForegroundColor Cyan

$tpShapes = @(
    @('TaleWorlds.CampaignSystem.MapEvents.MapEvent', 'Position', 'P', '战场坐标（扫半径用）'),
    @('TaleWorlds.CampaignSystem.MapEvents.MapEvent', 'AttackerSide', 'P', '攻方'),
    @('TaleWorlds.CampaignSystem.MapEvents.MapEvent', 'DefenderSide', 'P', '守方'),
    @('TaleWorlds.CampaignSystem.MapEvents.MapEvent', 'IsPlayerMapEvent', 'P', '玩家参战判定'),
    @('TaleWorlds.CampaignSystem.MapEvents.MapEvent', 'CanPartyJoinBattle', 'M', '原版站队规则'),
    @('TaleWorlds.CampaignSystem.MapEvents.MapEvent', 'GetMapEventSide', 'M', '取一边'),
    @('TaleWorlds.CampaignSystem.MapEvents.MapEventSide', 'LeaderParty', 'P', '一边的队长'),
    @('TaleWorlds.CampaignSystem.MapEvents.MapEventSide', 'Parties', 'P', '改士气要遍历它'),
    @('TaleWorlds.CampaignSystem.Party.MobileParty', 'SetMoveEngageParty', 'M', '下移动令'),
    @('TaleWorlds.CampaignSystem.Party.MobileParty', 'StartFindingLocatablesAroundPosition', 'M', '半径搜索'),
    @('TaleWorlds.CampaignSystem.CampaignEvents', 'MapEventStarted', 'P', '开场事件'),
    @('TaleWorlds.CampaignSystem.CampaignEvents', 'OnPartyAddedToMapEventEvent', 'P', '部队进场（中途加入 / 应验）'),
    @('TaleWorlds.CampaignSystem.CampaignEvents', 'HourlyTickEvent', 'P', '每小时核在飞订单'),
    @('TaleWorlds.CampaignSystem.Party.MobileParty', 'TargetParty', 'P', '核单：移动令还在不在'),
    @('TaleWorlds.CampaignSystem.Party.MobileParty', 'DefaultBehavior', 'P', '核单：行为是不是 EngageParty')
)
foreach ($s in $tpShapes) {
    $t = $campAsm.GetType($s[0])
    if ($null -eq $t) {
        Write-Host ("  MISS  " + $s[0] + "（类型不见了）") -ForegroundColor Red
        $failures.Add('tp type ' + $s[0])
        continue
    }
    $member = $null
    if ($s[2] -eq 'P') { $member = $t.GetProperty($s[1]) } else { $member = $t.GetMethod($s[1]) }
    if ($null -eq $member) {
        Write-Host ("  MISS  " + $t.Name + '.' + $s[1] + "  [" + $s[3] + ']') -ForegroundColor Red
        $failures.Add('tp member ' + $t.Name + '.' + $s[1])
    }
    else {
        Write-Host ("  OK    " + $t.Name + '.' + $s[1] + "  [" + $s[3] + ']') -ForegroundColor DarkGray
    }
}

$inputsType = $asm.GetType('LivingCharacters.PersonalityModifiers+ThirdPartyInputs')
$decisionType = $asm.GetType('LivingCharacters.PersonalityModifiers+ThirdPartyDecision')
if ($null -eq $inputsType -or $null -eq $decisionType) {
    Write-Host '  ThirdPartyInputs / ThirdPartyDecision 不在 DLL 里' -ForegroundColor Red
    $failures.Add('tp types')
}
else {
    # 用一个脚本作用域变量喂“恒定掷骰”，避免 PS 闭包语义踩坑。
    $script:__tpRoll = 0.5
    $constantRoll = [System.Func[single]]{ param() return [single]$script:__tpRoll }

    function New-ThirdPartyInputs([hashtable]$values) {
        $i = [Activator]::CreateInstance($inputsType)
        foreach ($key in $values.Keys) {
            $field = $inputsType.GetField($key)
            if ($null -eq $field) { throw "ThirdPartyInputs 没有字段 $key" }
            if ($key -eq 'Vector') { $field.SetValue($i, $values[$key]) }
            elseif ($values[$key] -is [bool]) { $field.SetValue($i, [bool]$values[$key]) }
            elseif ($values[$key] -is [single]) { $field.SetValue($i, [single]$values[$key]) }
            else { $field.SetValue($i, [int]$values[$key]) }
        }
        return $i
    }

    function Invoke-Decide($inputs, [single]$roll) {
        $script:__tpRoll = $roll
        return $modType.GetMethod('DecideThirdParty').Invoke($null, @($inputs, $constantRoll))
    }

    $tpCases = @(
        @('什么都不是', @{}, 0.5, 'Watch', 'None'),
        @('怯懦（掷中）', @{ Coward = $true }, 0.5, 'Flee', 'None'),
        @('怯懦（掷不中）', @{ Coward = $true }, 0.9, 'Watch', 'None'),
        @('倒戈·两边都帮过他', @{ Traitor = $true; HelpedByAttacker = $true; HelpedByDefender = $true }, 0.3, 'Betray', 'Attacker'),
        @('倒戈·只有攻方帮过他', @{ Traitor = $true; HelpedByAttacker = $true }, 0.3, 'Betray', 'Defender'),
        @('复仇·被攻方害过', @{ HarmedByAttacker = $true }, 0.1, 'Revenge', 'Defender'),
        @('复仇·被守方害过', @{ HarmedByDefender = $true }, 0.1, 'Revenge', 'Attacker'),
        @('报恩增援·守方帮过他', @{ Grateful = $true; HelpedByDefender = $true }, 0.9, 'Reinforce', 'Defender'),
        @('侠义·荣誉', @{ Chivalrous = $true }, 0.1, 'Chivalry', 'Defender'),
        @('侠义·豪爽', @{ Heroic = $true }, 0.1, 'Chivalry', 'Defender'),
        @('间谍', @{ Spymaster = $true }, 0.1, 'Spy', 'Attacker'),
        @('趁火打劫', @{ Ruthless = $true }, 0.1, 'Loot', 'Defender'),
        @('优先级：怯懦 > 倒戈', @{ Coward = $true; Traitor = $true; HelpedByAttacker = $true; HelpedByDefender = $true }, 0.3, 'Flee', 'None'),
        @('优先级：倒戈 > 复仇', @{ Traitor = $true; HelpedByAttacker = $true; HelpedByDefender = $true; HarmedByAttacker = $true }, 0.1, 'Betray', 'Attacker'),
        @('优先级：复仇 > 增援', @{ HarmedByAttacker = $true; Grateful = $true; HelpedByDefender = $true }, 0.1, 'Revenge', 'Defender'),
        @('优先级：增援 > 侠义', @{ Grateful = $true; HelpedByAttacker = $true; Chivalrous = $true }, 0.9, 'Reinforce', 'Attacker')
    )

    foreach ($c in $tpCases) {
        $inputs = New-ThirdPartyInputs $c[1]
        $d = Invoke-Decide $inputs ([single]$c[2])
        $action = $decisionType.GetField('Action').GetValue($d).ToString()
        $side = $decisionType.GetField('JoinSide').GetValue($d).ToString()
        $ok = ($action -eq $c[3]) -and ($side -eq $c[4])
        $mark = 'FAIL'
        $color = 'Red'
        if ($ok) { $mark = 'OK  '; $color = 'DarkGray' }
        Write-Host ("  $mark {0,-22} 掷={1:0.00} -> {2}/{3}（期望 {4}/{5}）" -f $c[0], $c[2], $action, $side, $c[3], $c[4]) -ForegroundColor $color
        if (-not $ok) { $failures.Add('tp decide ' + $c[0]) }
    }

    # 掷骰传 null 时必须安全返回「观望」，不能抛（战役没就绪时可能走到这条）。
    $safe = $modType.GetMethod('DecideThirdParty').Invoke($null, @((New-ThirdPartyInputs @{ Traitor = $true }), $null))
    $safeAction = $decisionType.GetField('Action').GetValue($safe).ToString()
    Write-Host ("  null 掷骰 -> " + $safeAction + "（期望 Watch）")
    if ($safeAction -ne 'Watch') { $failures.Add('tp null roll') }
}

Write-Host '== 3b. 组合人格（PM TraitCombinationSystem）=='

$comboType = $asm.GetType('LivingCharacters.PersonalityCombos', $true)
$comboEnum = $asm.GetType('LivingCharacters.PersonalityCombo', $true)
$detect = $comboType.GetMethod('Detect', [type[]]@([int], [int], [int], [int], [int], [System.Func[string, bool]]))
$combatBonus = $comboType.GetMethod('CombatBonus', [type[]]@($comboEnum))
$defenseBonus = $comboType.GetMethod('DefenseBonus', [type[]]@($comboEnum, [bool]))
$describe = $comboType.GetMethod('Describe', [type[]]@($comboEnum))

$script:__tags = @()
$tagLookup = [System.Func[string, bool]] { param($t) return ($script:__tags -contains $t) }

$comboCases = @(
    @('凡人',           @(0, 0, 0, 0, 0),                    @(),                        1.00, 1.00),
    @('有勇有谋',        @(1, 0, 0, 0, 1),                    @(),                        1.20, 1.15),
    @('铁血屠夫+有勇有谋', @(1, -1, 0, 0, 1),                  @(),                        1.35, 1.15),
    @('仁义之师',        @(0, 1, 1, 0, 0),                    @(),                        1.10, 1.12),
    @('战神+天选之人',    @(2, 0, 0, 0, 0),                    @('pm_legend','pm_ironwill'), 1.65, 1.00),
    @('兵法大师',        @(0, 0, 0, 0, 1),                    @('pm_tactician','pm_strategist'), 1.30, 1.20),
    @('明君+忠诚卫士',    @(0, 0, 1, 1, 1),                    @(),                        1.08, 1.25),
    @('守财奴(无数值)',   @(0, 0, 0, -1, 1),                   @(),                        1.00, 1.00)
)
foreach ($case in $comboCases) {
    $script:__tags = $case[2]
    $inputs = $case[1]
    $flags = $detect.Invoke($null, @($inputs[0], $inputs[1], $inputs[2], $inputs[3], $inputs[4], $tagLookup))
    $c = [double]$combatBonus.Invoke($null, @($flags))
    $d = [double]$defenseBonus.Invoke($null, @($flags, ($script:__tags -contains 'pm_defender')))
    $name = $describe.Invoke($null, @($flags))
    $ok = ([math]::Abs($c - $case[3]) -lt 0.001) -and ([math]::Abs($d - $case[4]) -lt 0.001)
    $mark = 'FAIL'; $color = 'Red'
    if ($ok) { $mark = 'OK  '; $color = 'DarkGray' }
    Write-Host ("  $mark {0,-18} -> {1,-22} 战斗 x{2:0.00} 守备 x{3:0.00}（期望 {4:0.00}/{5:0.00}）" -f $case[0], $name, $c, $d, $case[3], $case[4]) -ForegroundColor $color
    if (-not $ok) { $failures.Add('combo ' + $case[0]) }
}

# 上限：所有加项叠满也不能超过 2.0（PM 的 clamp）
$script:__tags = @('pm_legend','pm_ironwill','pm_tactician','pm_strategist','pm_defender','pm_ambitious')
$maxFlags = $detect.Invoke($null, @(2, -1, -1, -1, 1, $tagLookup))
$maxCombat = [double]$combatBonus.Invoke($null, @($maxFlags))
$maxDefense = [double]$defenseBonus.Invoke($null, @($maxFlags, $true))
Write-Host ("  range 满配 -> 战斗 x{0:0.00}（clamp 到 2.00）守备 x{1:0.00}（pm_defender+有勇有谋+兵法大师）" -f $maxCombat, $maxDefense)
if ([math]::Abs($maxCombat - 2.0) -gt 0.001) { $failures.Add('combo combat clamp') }
if ([math]::Abs($maxDefense - 1.65) -gt 0.001) { $failures.Add('combo defense clamp') }

# CombatCommand 必须按 PM 顺序先乘后夹，上限 2.2。
$cc = $modType.GetMethod('CombatCommand')
$vType = $asm.GetType('LivingCharacters.PersonalityVector', $true)
$hv = [System.Activator]::CreateInstance($vType)
$hv.Combat = 1.0; $hv.Aggression = 1.0; $hv.RiskTaking = 1.0
$plain = [double]$cc.Invoke($null, @($hv, [single]1.0))
$boosted = [double]$cc.Invoke($null, @($hv, [single]2.0))
Write-Host ("  CombatCommand 无组合 x{0:0.000} / 组合 x2 -> x{1:0.000}（应顶到 2.2）" -f $plain, $boosted)
if ([math]::Abs($boosted - 2.2) -gt 0.001) { $failures.Add('combo combatcommand clamp') }
if ($boosted -le $plain) { $failures.Add('combo combatcommand order') }

Write-Host '== 3c. 背刺到场结算接线 =='
# 背刺必须经正常入场与小时核单共用的完成口；自检必须锁定实际调用点，不能只验方法存在。
$tpSourcePath = Join-Path $repo 'mods\LivingCharacters\Server\ThirdPartyIntervention.cs'
$tpSource = Get-Content -LiteralPath $tpSourcePath -Raw
$arrivalContracts = @(
    @('正常入场走完成口', 'CompleteArrival(order, party, battle, false);'),
    @('小时核单走完成口', 'CompleteArrival(order, party, battle, true);'),
    @('背刺士气不在下单时结算', '&& decision.Action != PersonalityModifiers.ThirdPartyAction.Betray'),
    @('背刺记忆不在下单时结算', 'if (decision.Action != PersonalityModifiers.ThirdPartyAction.Betray)'),
    @('到场后才结算士气', 'ApplyBetrayMorale(order, battle);'),
    @('到场后才写记忆', 'RecordMemory(order.Third, decision, order.ExpectedSide,')
)
foreach ($contract in $arrivalContracts) {
    $ok = $tpSource.Contains($contract[1])
    Write-Host ('  ' + $(if ($ok) { 'OK  ' } else { 'FAIL' }) + ' ' + $contract[0]) -ForegroundColor $(if ($ok) { 'DarkGray' } else { 'Red' })
    if (-not $ok) { $failures.Add('arrival ' + $contract[0]) }
}
$spySilent = $tpSource -match 'case PersonalityModifiers\.ThirdPartyAction\.Spy:\s*break;'
Write-Host ('  ' + $(if ($spySilent) { 'OK  ' } else { 'FAIL' }) + ' 间谍不发送到站播报') -ForegroundColor $(if ($spySilent) { 'DarkGray' } else { 'Red' })
if (-not $spySilent) { $failures.Add('arrival spy silent') }

Write-Host '== 3d. 会话 Reset / Pending 去重 / 补丁失败 =='
$privateFlags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$driveType = $asm.GetType('LivingCharacters.PersonalityDrivePatch', $true)
$lastDriven = $driveType.GetField('LastDrivenHour', $privateFlags).GetValue($null)
$lastDriven.Add('party_old', [float]1000)
$driveType.GetMethod('ResetSession', $privateFlags).Invoke($null, $null)
if ($lastDriven.Count -ne 0) { $failures.Add('drive reset') }
Write-Host ('  人格驱动旧时间戳清理：remaining=' + $lastDriven.Count)

$tpType = $asm.GetType('LivingCharacters.ThirdPartyIntervention', $true)
$pending = [System.Collections.IDictionary]$tpType.GetField('Pending', $privateFlags).GetValue($null)
$handled = $tpType.GetField('Handled', $privateFlags).GetValue($null)
$pending.Add('party_old', $null)
[void]$handled.Add('battle_old')
$tpType.GetMethod('ResetSession', $privateFlags).Invoke($null, $null)
if ($pending.Count -ne 0 -or $handled.Count -ne 0) { $failures.Add('third-party reset') }
if (-not $tpSource.Contains('Pending.ContainsKey(PartyId(party))')) { $failures.Add('third-party pending dedup') }
Write-Host ('  第三方 Pending/Handled 清理=' + ($pending.Count -eq 0 -and $handled.Count -eq 0) + '；候选 Pending 去重接线=' + $tpSource.Contains('Pending.ContainsKey(PartyId(party))'))

$behaviorRaw = Get-Content -LiteralPath (Join-Path $repo 'mods\LivingCharacters\Server\LivingCharactersBehavior.cs') -Raw
$bootstrapRaw = Get-Content -LiteralPath (Join-Path $repo 'mods\LivingCharacters\Server\ServerBootstrap.cs') -Raw
$marriageEventOk = $behaviorRaw.Contains('CampaignEvents.BeforeHeroesMarried.AddNonSerializedListener') `
    -and -not $bootstrapRaw.Contains('MarriagePatch.Install') `
    -and -not (Test-Path (Join-Path $repo 'mods\LivingCharacters\Server\MarriagePatch.cs'))
if (-not $marriageEventOk) { $failures.Add('marriage success event') }
Write-Host ('  婚姻只经 BeforeHeroesMarried 成功事件=' + $marriageEventOk)

$patchChecks = @(
    'Server\TargetScorePatch.cs', 'Server\PersonalityDrivePatch.cs', 'Server\ThirdPartyIntervention.cs',
    'Server\PersonalityHooks.cs')
foreach ($relative in $patchChecks) {
    $raw = Get-Content -LiteralPath (Join-Path (Join-Path $repo 'mods\LivingCharacters') $relative) -Raw
    $ok = $raw.Contains('if (!harmony.Patch')
    if (-not $ok) { $failures.Add('patch false ' + $relative) }
    Write-Host ('  Patch=false 不记成功：' + $relative + '=' + $ok)
}

Write-Host ''
if ($failures.Count -eq 0) {
    Write-Host 'PASS: 原版决策方法形状没变；公式全部落在 PM 的档位内，weight=0 恒为 1.0；第三方介入 8 档动作与优先级与 PM 一致；背刺士气/记忆由正常入场与小时核单共同延迟到实际到场；间谍不播；组合人格边界与顺序；票权层照 PM 1.0.4 加性与 ±18 封顶；联动特质 65% 命中率可复算' -ForegroundColor Green
    exit 0
}
Write-Host ('FAIL: ' + ($failures -join '; ')) -ForegroundColor Red
exit 1
