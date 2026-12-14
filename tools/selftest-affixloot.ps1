
param(
    [string]$BannerlordRoot = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$ModDll = ''
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$modRoot = Join-Path $repo 'mods\AffixLoot'
if ([string]::IsNullOrEmpty($ModDll)) {
    $ModDll = Join-Path $modRoot 'stage\AffixLoot\bin\Win64_Shipping_Client\AffixLoot.dll'
}
if (-not (Test-Path $ModDll)) {
    throw "AffixLoot.dll not found: $ModDll (先跑 mods\AffixLoot\build.ps1)"
}

$defsPath = Join-Path $modRoot 'stage\AffixLoot\ModuleData\affix_defs.xml'
$modsPath = Join-Path $modRoot 'stage\AffixLoot\ModuleData\affix_modifiers.xml'
$itemsPath = Join-Path $modRoot 'stage\AffixLoot\ModuleData\affix_items.xml'
foreach ($p in @($defsPath, $modsPath, $itemsPath)) {
    if (-not (Test-Path $p)) { throw "模块数据缺失: $p (先跑 mods\AffixLoot\build.ps1)" }
}

$stageDir = Join-Path $modRoot 'stage\AffixLoot'
$gameBin = Join-Path $BannerlordRoot 'bin\Win64_Shipping_Client'
if (-not (Test-Path (Join-Path $gameBin 'TaleWorlds.CampaignSystem.dll'))) {
    throw "game assemblies not found under $gameBin"
}

$logDir = Join-Path ([System.IO.Path]::GetTempPath()) ('affixloot-selftest-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$env:AFFIXLOOT_LOG_DIR = $logDir

$resolver = [System.ResolveEventHandler] {
    param($sender, $eventArgs)
    $simple = (New-Object System.Reflection.AssemblyName($eventArgs.Name)).Name
    $candidate = Join-Path $gameBin ($simple + '.dll')
    if (Test-Path $candidate) { return [System.Reflection.Assembly]::LoadFrom($candidate) }
    return $null
}
[System.AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)

foreach ($name in @('TaleWorlds.Library', 'TaleWorlds.Core', 'TaleWorlds.ObjectSystem',
                    'TaleWorlds.Localization', 'TaleWorlds.MountAndBlade',
                    'TaleWorlds.DotNet', 'TaleWorlds.Engine', 'TaleWorlds.CampaignSystem')) {
    $path = Join-Path $gameBin ($name + '.dll')
    if (Test-Path $path) { [void][System.Reflection.Assembly]::LoadFrom($path) }
}

Write-Host "== 1. 加载模块 DLL ==" -ForegroundColor Cyan
$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
Write-Host ("AffixLoot.dll: " + $asm.GetName().Version)

$flags = [System.Reflection.BindingFlags]'Public,Static'
$flagsAll = [System.Reflection.BindingFlags]'Public,Static,NonPublic'
$logType = $asm.GetType('CoopBridge.Log', $true)
$logFile = Join-Path $logDir 'affix_loot.log'
[void]$logType.GetMethod('Init', $flagsAll).Invoke($null, [object[]]@('AffixLoot', [string]$logFile, $false))

Write-Host "== 2. 解析词缀数据源 ==" -ForegroundColor Cyan
$catalogType = $asm.GetType('AffixLoot.AffixCatalog', $true)
[void]$catalogType.GetMethod('Load', $flags).Invoke($null, [object[]]@([string]$defsPath))

$loaded = $catalogType.GetProperty('Loaded').GetValue($null)
$affixCount = $catalogType.GetProperty('AffixCount').GetValue($null)
$groupCount = $catalogType.GetProperty('KnownGroupCount').GetValue($null)
$singleExpected = $catalogType.GetProperty('ExpectedModifierCount').GetValue($null)
$loadError = $catalogType.GetProperty('LoadError').GetValue($null)

$rarityType = $asm.GetType('AffixLoot.RarityTable', $true)
$rarityCount = $rarityType.GetProperty('Count', $flags).GetValue($null)

Write-Host ("Loaded=" + $loaded + "  词缀=" + $affixCount + "  稀有度=" + $rarityCount + "  物品组=" + $groupCount + "  单条条目=" + $singleExpected)
if (-not $loaded) { throw ("词缀表加载失败: " + $loadError) }
if ($affixCount -lt 1) { throw "没有解析到任何词缀" }
if ($rarityCount -ne 4) { throw ("稀有度应当是 4 档，实际 " + $rarityCount) }

Write-Host "== 3. 按 defs 独立推算预期 id 集合 ==" -ForegroundColor Cyan
[xml]$defs = Get-Content -Raw -Encoding UTF8 $defsPath

$rarityList = @()
foreach ($r in $defs.AffixDefs.Rarities.Rarity) {
    $pick = 1
    if (-not [string]::IsNullOrWhiteSpace([string]$r.pick)) { $pick = [int]$r.pick }
    $rarityList += [pscustomobject]@{ Level = [int]$r.level; Pick = [Math]::Max(1, $pick) }
}

$defList = @()
foreach ($a in $defs.AffixDefs.Affixes.Affix) {
    $poolRaw = ([string]$a.pool).Trim().ToLowerInvariant()
    $enchantable = -not ($poolRaw -eq '0' -or $poolRaw -eq 'false' -or $poolRaw -eq 'no')
    $defList += [pscustomobject]@{
        Id          = [string]$a.id
        Name        = [string]$a.name
        Groups      = @(([string]$a.groups).Split(',') | ForEach-Object { $_.Trim() } | Where-Object { $_ })
        Enchantable = $enchantable
    }
}

function Combinations([int]$n, [int]$k) {
    if ($k -lt 0 -or $k -gt $n) { return [long]0 }
    if ($k -eq 0) { return [long]1 }
    [long]$r = 1
    for ($i = 1; $i -le $k; $i++) { $r = $r * ($n - $k + $i) / $i }
    return $r
}

$groups = @($defList | ForEach-Object { $_.Groups } | Sort-Object -Unique)
$expectedIds = New-Object System.Collections.Generic.HashSet[string]
$singleCount = 0
$comboCount = 0

foreach ($def in $defList) {
    foreach ($r in $rarityList) {
        foreach ($g in $def.Groups) {
            [void]$expectedIds.Add("al_$($def.Id)_r$($r.Level)_$g")
            $singleCount++
        }
    }
}

foreach ($g in $groups) {
    $pool = @($defList | Where-Object { $_.Enchantable -and ($_.Groups -contains $g) })
    $n = $pool.Count
    if ($n -eq 0) { continue }
    foreach ($r in $rarityList) {
        $pick = [Math]::Min($r.Pick, $n)
        if ($pick -le 1) { continue }
        # n <= 8，位掩码枚举组合，顺序和生成脚本一致（池内下标升序）
        for ($mask = 1; $mask -lt (1 -shl $n); $mask++) {
            $bits = 0
            $tmp = $mask
            while ($tmp -gt 0) { $bits += ($tmp -band 1); $tmp = $tmp -shr 1 }
            if ($bits -ne $pick) { continue }
            $parts = @()
            for ($i = 0; $i -lt $n; $i++) {
                if (($mask -band (1 -shl $i)) -ne 0) { $parts += $pool[$i].Id }
            }
            [void]$expectedIds.Add("al_c_" + $g + "_r" + $r.Level + "_" + ($parts -join '_'))
            $comboCount++
        }
    }
}

$expectedTotal = $singleCount + $comboCount
Write-Host ("推算：单条 " + $singleCount + " + 组合 " + $comboCount + " = " + $expectedTotal + " 条")
if ($singleCount -ne $singleExpected) {
    throw ("单条条目数与 DLL 报的 ExpectedModifierCount 不一致: " + $singleCount + " vs " + $singleExpected)
}

Write-Host "== 4. 逐条核对生成的 ItemModifier 表 ==" -ForegroundColor Cyan
[xml]$mods = Get-Content -Raw -Encoding UTF8 $modsPath
$nodes = @($mods.ItemModifiers.ItemModifier)
Write-Host ("条目数: " + $nodes.Count + "（预期 " + $expectedTotal + "）")
if ($nodes.Count -ne $expectedTotal) { throw "条目数与推算不符" }

$groupsXml = Join-Path $BannerlordRoot 'Modules\Native\ModuleData\item_modifiers_groups.xml'
if (-not (Test-Path $groupsXml)) { throw "找不到原版 item_modifiers_groups.xml: $groupsXml" }
[xml]$groupsDoc = Get-Content -Raw -Encoding UTF8 $groupsXml
$nativeGroups = @{}
foreach ($g in $groupsDoc.ItemModifierGroups.ItemModifierGroup) { $nativeGroups[[string]$g.id] = $true }
Write-Host ("原生物品组: " + $nativeGroups.Count + " 个")

$comboRe = [regex]'^al_c_(?<group>[a-z_]+?)_r(?<rarity>\d+)_(?<parts>[a-z0-9]+(?:_[a-z0-9]+)*)$'
$singleRe = [regex]'^al_(?!c_)(?<affix>.+?)_r(?<rarity>\d+)_(?<group>.+)$'

# 别名表必须与 gen-modifiers.ps1 的 $groupAlias 一致。
# banner 在原版无 ItemModifierGroup，必须复用闲置 companion；id 组与属性组因此不同。
$groupAlias = @{ 'banner' = 'companion' }
function ExpectedGroupAttr([string]$group) {
    if ($groupAlias.ContainsKey($group)) { return $groupAlias[$group] }
    return $group
}
$affixIdSet = @{}
foreach ($def in $defList) { $affixIdSet[$def.Id] = $true }

$seen = New-Object System.Collections.Generic.HashSet[string]
$bad = 0
$checkedCombo = 0

foreach ($n in $nodes) {
    $id = [string]$n.id
    if (-not $seen.Add($id)) { Write-Host ("  重复 id: " + $id) -ForegroundColor Red; $bad++ }
    if (-not $expectedIds.Contains($id)) { Write-Host ("  多出来的 id（defs 里推不出来）: " + $id) -ForegroundColor Red; $bad++ }

    $groupRef = [string]$n.modifier_group
    $bare = ''
    if (-not $groupRef.StartsWith('ItemModifierGroup.')) {
        Write-Host ("  组引用没有类型前缀: " + $id + " -> " + $groupRef) -ForegroundColor Red; $bad++
    } else {
        $bare = $groupRef.Substring('ItemModifierGroup.'.Length)
        if (-not $nativeGroups.ContainsKey($bare)) {
            Write-Host ("  未知物品组: " + $id + " -> " + $bare) -ForegroundColor Red; $bad++
        }
    }

    if ([string]::IsNullOrEmpty([string]$n.name)) { Write-Host ("  缺 name: " + $id) -ForegroundColor Red; $bad++ }
    if ([string]::IsNullOrEmpty([string]$n.price_factor)) { Write-Host ("  缺 price_factor: " + $id) -ForegroundColor Red; $bad++ }
    if ([string]::IsNullOrEmpty([string]$n.quality)) { Write-Host ("  缺 quality: " + $id) -ForegroundColor Red; $bad++ }
    if ([string]$n.loot_drop_score -ne '0') { Write-Host ("  loot_drop_score 不是 0: " + $id) -ForegroundColor Red; $bad++ }

    $cm = $comboRe.Match($id)
    if ($cm.Success) {
        $checkedCombo++
        if ($bare -ne (ExpectedGroupAttr $cm.Groups['group'].Value)) {
            Write-Host ("  组合 id 里的组与 modifier_group 不一致: " + $id) -ForegroundColor Red; $bad++
        }
        foreach ($part in $cm.Groups['parts'].Value.Split('_')) {
            if (-not $affixIdSet.ContainsKey($part)) {
                Write-Host ("  组合里的词缀不存在: " + $id + " -> " + $part) -ForegroundColor Red; $bad++
            }
        }
        foreach ($stat in @('damage','speed','missile_speed','armor','hit_points','stack_count')) {
            $raw = [string]$n.$stat
            if ([string]::IsNullOrEmpty($raw)) { continue }
            $parsed = 0
            if (-not [int]::TryParse($raw, [ref]$parsed)) {
                Write-Host ("  组合的 " + $stat + " 不是整数: " + $id + " = " + $raw) -ForegroundColor Red; $bad++
            }
        }
    } else {
        $sm = $singleRe.Match($id)
        if (-not $sm.Success) {
            Write-Host ("  id 不符合约定: " + $id) -ForegroundColor Red; $bad++
        } elseif ($bare -ne (ExpectedGroupAttr $sm.Groups['group'].Value)) {
            Write-Host ("  id 里的组与 modifier_group 不一致: " + $id) -ForegroundColor Red; $bad++
        }
    }
}

$missing = 0
foreach ($id in $expectedIds) {
    if (-not $seen.Contains($id)) {
        if ($missing -lt 5) { Write-Host ("  缺少 id: " + $id) -ForegroundColor Red }
        $missing++
    }
}
if ($missing -gt 0) { throw ("生成表缺 " + $missing + " 条") }
if ($bad -gt 0) { throw ("生成表有 " + $bad + " 处问题") }
Write-Host ("组合条目核对 " + $checkedCombo + " 条，全部在组引用/词缀/数值上限上通过")

Write-Host "== 5. AffixIds 往返验证 ==" -ForegroundColor Cyan
$idsType = $asm.GetType('AffixLoot.AffixIds', $true)
$build = $idsType.GetMethod('Build', $flags)
$tryParse = $idsType.GetMethod('TryParse', $flags)
$buildCombo = $idsType.GetMethod('BuildCombo', $flags)
$tryParseCombo = $idsType.GetMethod('TryParseCombo', $flags)

$samples = @(
    @{ affix = 'sharp'; rarity = 3; group = 'sword' },
    @{ affix = 'sharp'; rarity = 4; group = 'cloth_unarmoured' },
    @{ affix = 'command'; rarity = 1; group = 'cheap_weapon' },
    @{ affix = 'impale'; rarity = 2; group = 'spear_dart_throwing' }
)
foreach ($s in $samples) {
    $id = $build.Invoke($null, [object[]]@([string]$s.affix, [int]$s.rarity, [string]$s.group))
    $parsed = [object[]]@([string]$id, $null, [int]0, $null)
    if (-not $tryParse.Invoke($null, $parsed)) { throw ("TryParse 失败: " + $id) }
    if ($parsed[1] -ne $s.affix -or $parsed[2] -ne $s.rarity -or $parsed[3] -ne $s.group) {
        throw ("往返不一致: " + $id)
    }
    Write-Host ("  OK  单条 " + $id)
}

$comboSamples = @(
    @{ group = 'sword'; rarity = 3; parts = @('sharp', 'swift', 'sturdy', 'heavy') },
    @{ group = 'cloth_unarmoured'; rarity = 4; parts = @('solid', 'tough', 'light', 'heavyarmor', 'bodyguard') }
)
foreach ($s in $comboSamples) {
    $id = $buildCombo.Invoke($null, [object[]]@([string]$s.group, [int]$s.rarity, [string[]]$s.parts))
    if ([string]::IsNullOrEmpty($id)) { throw "BuildCombo 返回空" }
    if (-not $expectedIds.Contains($id)) { throw ("组合 id 不在生成的表里: " + $id) }

    $parsed = [object[]]@([string]$id, $null, [int]0, $null)
    if (-not $tryParseCombo.Invoke($null, $parsed)) { throw ("TryParseCombo 失败: " + $id) }
    if ($parsed[3] -ne $s.group -or $parsed[2] -ne $s.rarity) { throw ("组合往返不一致: " + $id) }
    $backParts = @($parsed[1])
    if (($backParts -join '_') -ne ($s.parts -join '_')) { throw ("组合词缀解析不一致: " + $id) }
    Write-Host ("  OK  组合 " + $id)

    $singleParsed = [object[]]@([string]$id, $null, [int]0, $null)
    if ($tryParse.Invoke($null, $singleParsed)) { throw ("单条 TryParse 不该接受组合 id: " + $id) }
}

Write-Host "== 6. 附魔池顺序 ==" -ForegroundColor Cyan
$getPool = $catalogType.GetMethod('GetPool', $flags)
$poolGroups = @('sword', 'cloth_unarmoured', 'arrow', 'horse')
foreach ($g in $poolGroups) {
    $pool = $getPool.Invoke($null, [object[]]@([string]$g))
    $got = @($pool | ForEach-Object { $_.Id })
    $want = @($defList | Where-Object { $_.Enchantable -and ($_.Groups -contains $g) } | ForEach-Object { $_.Id })
    if (($got -join ',') -ne ($want -join ',')) {
        throw ("物品组 " + $g + " 的附魔池顺序和 defs 不一致: " + ($got -join ',') + " vs " + ($want -join ','))
    }
    Write-Host ("  OK  " + $g + " 池 " + $got.Count + " 条: " + ($got -join ','))
}

# BuildTooltipLines 必须按档位缩放显示值，不能显示基础值而实际按倍率生效。
Write-Host "== 7. 战役数值（队伍上限）==" -ForegroundColor Cyan
$platePool = @($getPool.Invoke($null, [object[]]@([string]'plate')))
$commandDef = $platePool | Where-Object { $_.Id -eq 'command' } | Select-Object -First 1
if ($null -eq $commandDef) { throw "附魔池里找不到统御（command）" }

$baseParty = [double]$commandDef.Bonus.PartySize
if ([math]::Abs($baseParty - 1.0) -gt 0.001) { throw ("统御的稀有档队伍上限应当是 1，实际 " + $baseParty) }
Write-Host "  统御基础值（稀有）=1，档位表 1/5/10/25"

$tiers = @($rarityType.GetProperty('All', $flags).GetValue($null))
$ladder = @(1.0, 5.0, 10.0, 25.0)
$buildLines = $commandDef.GetType().GetMethod('BuildTooltipLines')
$index = 0
foreach ($tier in $tiers) {
    $expected = [int]$ladder[$index]
    $lines = @($buildLines.Invoke($commandDef, [object[]]@($tier)))
    $line = $lines | Where-Object { $_ -like '队伍上限*' } | Select-Object -First 1
    if ($null -eq $line) { throw ($tier.Name + " 档的 tooltip 里没有队伍上限这一行") }
    if ($line -ne ('队伍上限 +' + $expected)) {
        throw ($tier.Name + " 档 tooltip 应当是「队伍上限 +" + $expected + "」，实际是「" + $line + "」")
    }
    Write-Host ("  OK  " + $tier.Name + " → " + $line)
    $index++
}

$bonusType = $asm.GetType('AffixLoot.CampaignBonus', $true)
$rawBonus = [System.Activator]::CreateInstance($bonusType, $true)
$rawBonus.PartySize = 500.0
$cappedBonus = $rawBonus.Capped()
if ([double]$cappedBonus.PartySize -ne 250.0) {
    throw ("队伍上限的硬上限应当是 250，实际 " + $cappedBonus.PartySize)
}
Write-Host "  OK  硬上限：500 → 250"

Write-Host "== 8. 宝石物品 ==" -ForegroundColor Cyan
[xml]$items = Get-Content -Raw -Encoding UTF8 $itemsPath
$gemNodes = @($items.Items.Item)
if ($gemNodes.Count -ne 4) { throw ("宝石物品应当是 4 个，实际 " + $gemNodes.Count) }
for ($i = 1; $i -le 4; $i++) {
    $id = 'al_gem_' + $i
    $node = $gemNodes | Where-Object { [string]$_.id -eq $id }
    if ($null -eq $node) { throw ("缺少宝石物品: " + $id) }
    if ([string]$node.Type -ne 'Goods') { throw ($id + " 的 Type 应当是 Goods") }
    if ([string]::IsNullOrEmpty([string]$node.name)) { throw ($id + " 缺 name") }
    if ([string]::IsNullOrEmpty([string]$node.mesh)) { throw ($id + " 缺 mesh") }
}
Write-Host "  OK  4 档宝石（al_gem_1..4，Type=Goods）"

# enchant.* 必须由服务端解析对端归属，全量校验后一次提交；客户端只等回执。
Write-Host "== 9. 附魔同步（C 命令 enchant.*）==" -ForegroundColor Cyan
$apiType = $asm.GetType('AffixLoot.AffixLootApi', $true)
$syncType = $asm.GetType('AffixLoot.EnchantSync', $true)

foreach ($k in @('KindDisenchant', 'KindDisenchantAll', 'KindUpgrade', 'KindEnchant')) {
    $f = $syncType.GetField($k, $flags)
    if ($null -eq $f) { throw ("EnchantSync 缺少 Kind 常量 " + $k) }
    $v = [string]$f.GetRawConstantValue()
    if ($v -notmatch '^enchant\.') { throw ($k + " 的 kind 应当以 enchant. 开头，实际 " + $v) }
    Write-Host ("  OK  " + $k + " = " + $v)
}

foreach ($n in @('Install', 'RequestDisenchant', 'RequestDisenchantAll', 'RequestUpgrade', 'RequestEnchant',
                'CheckActor', 'CheckPartyOwner', 'CheckItems', 'CheckUpgradeLevel', 'CheckEnchantLevel',
                'ResolveRoster')) {
    if ($null -eq $syncType.GetMethod($n, $flagsAll)) { throw ("EnchantSync 缺少 " + $n) }
}
Write-Host "  OK  四个请求入口 + 归属/形状判定 + ResolveRoster 都在"

$checkActor = $syncType.GetMethod('CheckActor', $flagsAll)
$same = [string]$checkActor.Invoke($null, [object[]]@('hero_player', 'hero_player'))
if (-not [string]::IsNullOrEmpty($same)) { throw ("CheckActor 对同一个英雄应当放行，实际: " + $same) }
$diff = [string]$checkActor.Invoke($null, [object[]]@('hero_player', 'hero_other'))
if ([string]::IsNullOrEmpty($diff)) { throw "CheckActor 没有拒绝「请求 HeroId 与 peer 不符」" }
Write-Host ("  OK  请求 HeroId 与 peer 不符 → 拒绝：" + $diff)
$noPeer = [string]$checkActor.Invoke($null, [object[]]@($null, 'hero_player'))
if ([string]::IsNullOrEmpty($noPeer)) { throw "CheckActor 没有拒绝「服务端认不出对端」" }
Write-Host ("  OK  peer 解析失败 → 拒绝：" + $noPeer)

$checkOwner = $syncType.GetMethod('CheckPartyOwner', $flagsAll)
if ([string]::IsNullOrEmpty([string]$checkOwner.Invoke($null, [object[]]@('hero_player', 'hero_other')))) {
    throw "CheckPartyOwner 没有拒绝「部队不是本人的」"
}
if (-not [string]::IsNullOrEmpty([string]$checkOwner.Invoke($null, [object[]]@('hero_player', 'hero_player')))) {
    throw "CheckPartyOwner 对本人部队应当放行"
}
Write-Host "  OK  部队归属不是本人 → 拒绝；本人 → 放行"

$checkItems = $syncType.GetMethod('CheckItems', $flagsAll)
if ([string]::IsNullOrEmpty([string]$checkItems.Invoke($null, [object[]]@('', 512)))) { throw "CheckItems 没有拒绝空清单" }
if ([string]::IsNullOrEmpty([string]$checkItems.Invoke($null, [object[]]@('|mod_x', 512)))) { throw "CheckItems 没有拒绝缺物品 id 的条目" }
if ([string]::IsNullOrEmpty([string]$checkItems.Invoke($null, [object[]]@('sword_a|;sword_b|', 1)))) { throw "CheckItems 没有拒绝超过单次上限的清单" }
if (-not [string]::IsNullOrEmpty([string]$checkItems.Invoke($null, [object[]]@('sword_a|mod_x;sword_b|', 512)))) {
    throw "CheckItems 对合法清单应当放行"
}
Write-Host "  OK  物品清单形状校验（空清单 / 缺 id / 合法）"

$behaviorPath = Join-Path $repo 'mods\AffixLoot\Behaviors\EnchantBehavior.cs'
$behaviorText = Get-Content -Raw -Encoding UTF8 $behaviorPath
if ($behaviorText -match 'roster\.Count\s*&&\s*elements\.Count\s*<') {
    throw "EnchantBehavior 又给列表加了截断（roster.Count && elements.Count < N）"
}
foreach ($n in @('RequestDisenchant', 'RequestDisenchantAll', 'RequestUpgrade', 'RequestEnchant')) {
    if ($behaviorText -notmatch ('EnchantSync\.' + $n + '\(')) {
        throw ("EnchantBehavior 没有走 EnchantSync." + $n) 
    }
}
if ($behaviorText -match 'SatelliteBridge\.' -or $behaviorText -match 'AffixOp\.') {
    throw "EnchantBehavior 还在用已删除的卫星入口（SatelliteBridge/AffixOp）"
}
Write-Host "  OK  分解/附魔列表不再截断；四个操作都走 EnchantSync 命令，无一走旧卫星"

Write-Host "== 10. 战旗（banner）==" -ForegroundColor Cyan
$fallback = $catalogType.GetMethod('FallbackGroup', [System.Reflection.BindingFlags]'NonPublic,Static')
if ($null -eq $fallback) { throw "AffixCatalog 里找不到 FallbackGroup" }
$bannerEnum = [enum]::Parse($fallback.GetParameters()[0].ParameterType, 'Banner')
$mapped = [string]$fallback.Invoke($null, [object[]]@($bannerEnum))
if ($mapped -ne 'banner') { throw ("战旗应当映射到 banner 组，实际 " + $mapped) }
Write-Host "  OK  FallbackGroup(Banner) = banner"

$bannerMods = @($nodes | Where-Object { [string]$_.id -match '_r\d+_banner$' })
if ($bannerMods.Count -eq 0) { throw "生成表里没有 banner 组的 modifier" }
$badBanner = 0
foreach ($m in $bannerMods) {
    foreach ($stat in @('damage','speed','missile_speed','armor','hit_points','stack_count',
                       'horse_speed','maneuver','charge_damage','horse_hit_points')) {
        if (-not [string]::IsNullOrEmpty([string]$m.$stat)) {
            Write-Host ("  战旗词缀上不该有 " + $stat + ": " + $m.id) -ForegroundColor Red
            $badBanner++
        }
    }
}
if ($badBanner -gt 0) { throw "战旗词缀里带了物品数值字段（战旗不参与攻击/护甲计算，等于空词缀）" }
Write-Host ("  OK  " + $bannerMods.Count + " 条战旗词缀只带战役数值（没有伤害/护甲/耐久字段）")

Write-Host "== 11. 中间层迁移与 bug 结构约束 ==" -ForegroundColor Cyan

# 主 DLL 绝不能引用 Common（模块加载的类型扫描早于 Coop 的解析器，一引用就整模块失败），
# 也不能自带 0Harmony（和 Coop 的 MonoMod/Cecil 打架）。
$refNames = @($asm.GetReferencedAssemblies() | ForEach-Object { $_.Name })
if ($refNames -contains 'Common') { throw "AffixLoot.dll 引用了 Common.dll（整个模块会加载失败）" }
if ($refNames -contains '0Harmony' -or $refNames -contains 'HarmonyLib') {
    throw "AffixLoot.dll 自带 Harmony（会和 Coop 的 0Harmony 打架）"
}
foreach ($bad in @('protobuf-net', 'protobuf-net.Core', 'CoopSync', 'LiteNetLib')) {
    if ($refNames -contains $bad) {
        throw ("AffixLoot.dll 不该引用 " + $bad + "（同步走 SyncKernel 反射加载 CoopSync.SyncEnvelope，主 DLL 不带消息类型）")
    }
}
Write-Host ("  OK  主 DLL 未引用 Common/Harmony/protobuf-net/CoopSync；引用: " + ($refNames -join ', '))

foreach ($n in @('CoopBridge.Log', 'CoopBridge.Env', 'CoopBridge.Paths', 'CoopBridge.Cfg',
                'CoopBridge.CoopReflect', 'CoopBridge.HarmonyHost', 'CoopBridge.Session',
                'CoopBridge.Msg', 'CoopBridge.PlayerProbe')) {
    if ($null -eq $asm.GetType($n, $false)) { throw ("中间层类型缺失: " + $n) }
}
Write-Host "  OK  中间层 9 个类型都在（Log/Env/Paths/Cfg/CoopReflect/HarmonyHost/Session/Msg/PlayerProbe）"

foreach ($n in @('AffixLoot.Log', 'AffixLoot.CoopConfig', 'AffixLoot.HarmonyBridge',
                'AffixLoot.HarmonyReflect', 'AffixLoot.CoopNet')) {
    if ($null -ne $asm.GetType($n, $false)) { throw ("旧基础设施还在: " + $n + "（应改用 CoopBridge）") }
}

foreach ($n in @('AffixLoot.SatelliteBridge', 'AffixLoot.AffixOp')) {
    if ($null -ne $asm.GetType($n, $false)) { throw ($n + " 应当已删除（同步改走 SyncKernel 命令）") }
}
$satDir = Join-Path $repo 'mods\AffixLoot.Coop'
if (Test-Path $satDir) { throw "mods\AffixLoot.Coop 应当整目录删除（卫星只剩转发壳，没有第二个消息类型）" }
foreach ($side in @('Win64_Shipping_Client', 'Win64_Shipping_Server')) {
    foreach ($dll in @('AffixLoot.dll', 'CoopSync.dll')) {
        $path = Join-Path $stageDir ("bin\" + $side + "\" + $dll)
        if (-not (Test-Path $path)) { throw ("stage 缺少 " + $side + "\" + $dll) }
    }
    $satDll = Join-Path $stageDir ("bin\" + $side + "\AffixLoot.Coop.dll")
    if (Test-Path $satDll) { throw ("stage 里还留着卫星 DLL: " + $satDll) }
}
Write-Host "  OK  旧的 Log/CoopConfig/HarmonyBridge/CoopNet 已清掉；卫星目录/SatelliteBridge 已删除"

# 联机战利品只能走 Coop v0.1.7 的 OnCollectLootItems；双跑钩子会重复上词缀。
$hookType = $asm.GetType('AffixLoot.CoopLootHook', $false)
if ($null -ne $hookType) { throw "CoopLootHook 还在（与 Coop 派发的原版事件双跑，会重复上词缀）" }
$battleLootPath = Join-Path $repo 'mods\AffixLoot\Behaviors\BattleLootBehavior.cs'
$battleLootText = Get-Content -Raw -Encoding UTF8 $battleLootPath
if ($battleLootText -notmatch 'MapEventResultsInterface') {
    throw "BattleLootBehavior 的注释没有写清依据（MapEventResultsInterface 真的派发原版事件）"
}
if ($battleLootText -notmatch 'OnCollectLootItems\(') {
    throw "BattleLootBehavior 没有订阅/实现原版 OnCollectLootItems"
}
if ($battleLootText -match 'SourceCoopCasualties|SourceCoopItems|CoopLootHook\.') {
    throw "BattleLootBehavior 还留着双跑时代的来源标记/钩子引用"
}
Write-Host "  OK  战利品只有原版事件一条路；CoopLootHook 已删除，注释写明了 MapEventResultsInterface 的依据"

$battleModelsPath = Join-Path $repo 'mods\AffixLoot\Models\BattleModels.cs'
$battleModelsText = Get-Content -Raw -Encoding UTF8 $battleModelsPath
$battleModelType = $asm.GetType('AffixLoot.Models.AffixBattleRewardModel', $true)
$normalize = $battleModelType.GetMethod('NormalizeWeights', $flagsAll)
if ($null -eq $normalize) { throw '缺少战利品权重归一化入口' }
$pairType = [System.Collections.Generic.KeyValuePair`2].MakeGenericType([TaleWorlds.CampaignSystem.MapEvents.MapEventParty], [single])
$weightsType = [TaleWorlds.Library.MBList`1].MakeGenericType($pairType)
$weights = [Activator]::CreateInstance($weightsType)
[void]$weights.Add([Activator]::CreateInstance($pairType, [object[]]@($null, [single]1)))
[void]$weights.Add([Activator]::CreateInstance($pairType, [object[]]@($null, [single]1)))
[void]$normalize.Invoke($null, [object[]]@(,$weights))
$sum = 0.0
foreach ($pair in $weights) { $sum += $pair.Value }
if ([math]::Abs($sum - 1.0) -gt 0.0001 -or [math]::Abs($weights[0].Value - 0.5) -gt 0.0001) {
    throw "两个玩家权重应当各 0.5 且总合 1，实际 sum=$sum first=$($weights[0].Value)"
}
if ($battleModelsText -match 'working\[i\]\.Value < 1f' -or $battleModelsText -match 'Value \* perBody') {
    throw '战利品选择权重又被抬到 1 或乘每尸件数，会破坏归一化'
}
$countPatchType = $asm.GetType('AffixLoot.Models.BattleLootCountPatch', $true)
$resolveCount = $countPatchType.GetMethod('ResolveCount', $flagsAll)
$subModuleType = $asm.GetType('AffixLoot.AffixLootSubModule', $true)
$cfgField = $subModuleType.GetField('Cfg', $flagsAll)
$oldCfg = $cfgField.GetValue($null)
try {
    $testCfg = [Activator]::CreateInstance($asm.GetType('AffixLoot.Config', $true), $true)
    $testCfg.LootPerBodyMax = 3
    $cfgField.SetValue($null, $testCfg)
    if ([int]$resolveCount.Invoke($null, @([int]0)) -ne 3) { throw '每尸件数没有按配置覆盖玩家数量参数' }
    if ([int]$resolveCount.Invoke($null, @([int]::MinValue)) -ne [int]::MinValue) { throw 'AI 的 int.MinValue 哨兵不应被改写' }
} finally {
    $cfgField.SetValue($null, $oldCfg)
}
$affixEntrySource = Get-Content -Raw -Encoding UTF8 (Join-Path $modRoot 'SubModule.cs')
if ($battleModelsText -notmatch 'LootCasualtyCharacter' -or $battleModelsText -notmatch 'CoopResultsType' -or
    $affixEntrySource -notmatch 'BattleLootCountPatch\.Install\(_harmony\)') {
    throw '原版/Coop 每尸件数入口没有同时接线'
}
Write-Host '  OK  权重总合 1；玩家每尸件数按配置生效，AI 哨兵不变'

# 1.5.7 战场遗迹（BattleWreckageCampaignBehavior.AddLootedItem）复用 battle_* 词缀逻辑，且联机只在服务端掷点。
$wreckagePatchType = $asm.GetType('AffixLoot.BattleWreckageLootPatch', $true)
$wreckageTargetType = [TaleWorlds.CampaignSystem.Campaign].Assembly.GetType('TaleWorlds.CampaignSystem.CampaignBehaviors.BattleWreckageCampaignBehavior', $false)
if ($null -eq $wreckageTargetType) {
    throw '1.5.7 找不到 BattleWreckageCampaignBehavior'
}
$wreckageAddMethod = $wreckageTargetType.GetMethod('AddLootedItem', [System.Reflection.BindingFlags]'Instance,NonPublic', $null, [Type[]]@([TaleWorlds.CampaignSystem.Roster.ItemRoster]), $null)
if ($null -eq $wreckageAddMethod) {
    throw '找不到 BattleWreckageCampaignBehavior.AddLootedItem(ItemRoster)'
}
$wreckageSource = Get-Content -Raw -Encoding UTF8 (Join-Path $modRoot 'Patches\BattleWreckageLootPatch.cs')
if ($affixEntrySource -notmatch 'BattleWreckageLootPatch\.Install\(_harmony\)' -or
    $wreckageSource -notmatch 'Env\.IsCoopLoaded && !Env\.IsServer' -or
    $wreckageSource -notmatch 'BattleLootBehavior\.ApplyToRoster\(lootedItems, party, SourceWreckage\)') {
    throw '战场遗迹词缀补丁未正确接线、缺服务端守卫或未复用 ApplyToRoster'
}
Write-Host '  OK  1.5.7 战场遗迹 AddLootedItem 签名匹配、联机仅服务端掷点并复用 battle_* 配置'

# 竞技场发奖事务必须防重入，不能重复发奖。
$arenaType = $asm.GetType('AffixLoot.ArenaPrizePatch', $true)
$shouldAward = $arenaType.GetMethod('ShouldApplyCoopPrize', $flagsAll)
if (-not [bool]$shouldAward.Invoke($null, @($false, $true, $true)) -or
    [bool]$shouldAward.Invoke($null, @($true, $true, $true)) -or
    [bool]$shouldAward.Invoke($null, @($false, $false, $true)) -or
    [bool]$shouldAward.Invoke($null, @($false, $true, $false))) {
    throw 'Coop 竞技场 Prize 事务边界判定错误'
}
$containsStep = $arenaType.GetMethod('ContainsStep', $flagsAll)
$stepArgs = [object[]]::new(2)
$stepArgs[0] = [string[]]@('Leaderboard', 'Prize')
$stepArgs[1] = 'Prize'
if (-not [bool]$containsStep.Invoke($null, $stepArgs)) {
    throw '无法识别 Coop 已完成 Prize 步骤'
}
$arenaSource = Get-Content -Raw -Encoding UTF8 (Join-Path $modRoot 'Patches\ArenaPrizePatch.cs')
if ($affixEntrySource -notmatch 'RunCompletionTransactions' -or $arenaSource -notmatch 'FindIndexOfElement\(plain\)' -or
    $arenaSource -notmatch 'AddToCounts\(plain, -1\)' -or $arenaSource -notmatch 'AddToCounts\(prize, 1\)') {
    throw 'Coop 真人竞技场没有接权威事务，或不是一件白板换一件词缀'
}
Write-Host '  OK  真人竞技场只在 Prize 首次完成后替换一件；事务重入不重复发奖'

$craftSource = Get-Content -Raw -Encoding UTF8 (Join-Path $modRoot 'Behaviors\CraftingAffixBehavior.cs')
if ($craftSource -notmatch 'PlayerScope\.CoopAvailable' -or
    $craftSource.IndexOf('PlayerScope.CoopAvailable') -gt $craftSource.IndexOf('PartyBase.MainParty')) {
    throw '联机锻造必须在任何 MainParty/roster 改写前跳过'
}
if ($affixEntrySource -notmatch 'AddBattleAndAgentModels\(starter\);' -or
    $affixEntrySource -notmatch 'private static void AddBattleAndAgentModels' -or
    ([regex]::Matches($affixEntrySource, 'ReplaceModel<BattleRewardModel>')).Count -ne 1) {
    throw '战利品与 Agent 光环模型没有独立注册'
}
Write-Host '  OK  联机锻造跳过；战利品与 Agent 光环模型独立注册'

$enchantType = $asm.GetType('AffixLoot.EnchantLogic', $true)
foreach ($n in @('TryDisenchant', 'TryDisenchantAll', 'TryUpgrade', 'Enchant')) {
    if ($null -eq $enchantType.GetMethod($n, $flags)) { throw ("EnchantLogic 缺少 " + $n) }
}
foreach ($n in @('EnchantCostGems', 'EnchantUpgradeRatio', 'EnchantDisenchantYield')) {
    if ($null -eq $apiType.GetProperty($n, $flags)) { throw ("AffixLootApi 缺少 " + $n + "（服务端与单机同一份比例）") }
}
$enchantBehaviorText = Get-Content -Raw -Encoding UTF8 $behaviorPath
if ($enchantBehaviorText -match '(?m)^\s*private\s+static\s+void\s+TakeGems') {
    throw "EnchantBehavior 又自己实现了一套 TakeGems（应调用 EnchantLogic）"
}
if ($enchantBehaviorText -notmatch 'EnchantLogic\.TryDisenchant\(' -or
    $enchantBehaviorText -notmatch 'EnchantLogic\.TryDisenchantAll\(' -or
    $enchantBehaviorText -notmatch 'EnchantLogic\.TryUpgrade\(') {
    throw "EnchantBehavior 的分解/一键分解/合成没有走 EnchantLogic 的原子接口"
}
Write-Host "  OK  分解/一键分解/合成/附魔都收敛到 EnchantLogic（先校验后提交）"

# 所有输出/消耗宝石都必须在第一条 roster 写入之前预检。
$enchantSource = Get-Content -Raw -Encoding UTF8 (Join-Path $modRoot 'Core\EnchantLogic.cs')
$checkGemLevels = $enchantType.GetMethod('CheckGemLevels', $flagsAll)
if ($null -eq $checkGemLevels) { throw '缺少宝石档位预检' }
$gemArgs = [object[]]::new(1)
$gemArgs[0] = [int[]]@(1, 2)
$missingGem = [string]$checkGemLevels.Invoke($null, $gemArgs)
if ([string]::IsNullOrEmpty($missingGem) -or $missingGem -notmatch '未改动物品栏') {
    throw '缺宝石对象时没有在任何扣物前拒绝'
}
$start = $enchantSource.IndexOf('public static bool TryDisenchant(')
$check = $enchantSource.IndexOf('CheckGemLevels(levelAt.Values)', $start)
$write = $enchantSource.IndexOf('roster.AddToCounts', $start)
if ($start -lt 0 -or $check -lt $start -or $write -lt $check) { throw '单件分解先扣物后检查宝石' }
$start = $enchantSource.IndexOf('public static bool TryDisenchantAll(')
$check = $enchantSource.IndexOf('CheckGemLevels(gained.Keys)', $start)
$write = $enchantSource.IndexOf('roster.AddToCounts', $start)
if ($start -lt 0 -or $check -lt $start -or $write -lt $check) { throw '一键分解先扣物后检查宝石' }
$start = $enchantSource.IndexOf('public static bool TryUpgrade(')
$check = $enchantSource.IndexOf('CheckGemLevels(new[] { level, level + 1 })', $start)
$take = $enchantSource.IndexOf('TakeGems(roster', $start)
if ($start -lt 0 -or $check -lt $start -or $take -lt $check) { throw '宝石升级先扣低级宝石后检查高级宝石' }
$start = $enchantSource.IndexOf('public static bool Enchant(')
$oldModifierCheck = $enchantSource.IndexOf('if (!string.IsNullOrEmpty(oldModifierId) && oldModifier == null)', $start)
$target = $enchantSource.IndexOf('EquipmentElement target =', $start)
if ($start -lt 0 -or $oldModifierCheck -lt $start -or $target -lt $oldModifierCheck) { throw '旧词缀解析失败会退化成无词缀物品' }
$check = $enchantSource.IndexOf('CheckGemLevels(new[] { level })', $start)
$write = $enchantSource.IndexOf('roster.AddToCounts(target', $start)
if ($start -lt 0 -or $check -lt $start -or $write -lt $check) { throw '附魔先换装备后检查消耗宝石' }
Write-Host '  OK  分解/全分解/升级/附魔均在任何扣物前预检宝石'

$syncSourcePath = Join-Path $repo 'mods\AffixLoot\Core\EnchantSync.cs'
$syncSourceText = Get-Content -Raw -Encoding UTF8 $syncSourcePath
if ($syncSourceText -match 'MessageBroker\.Instance\.Subscribe' -or $syncSourceText -match 'network\.SendAll\(') {
    throw "EnchantSync 又自己订阅/广播了（收发统一走 CoopBridge.Sync.SyncKernel）"
}
if ($syncSourceText -notmatch 'SyncKernel\.On\(' -or $syncSourceText -notmatch 'SyncKernel\.Send\(') {
    throw "EnchantSync 没有走同步内核（SyncKernel.On/Send）"
}
if ($syncSourceText -notmatch 'SyncKernel\.ResolveHeroId\(') {
    throw "EnchantSync 没有用 ResolveHeroId 反查对端身份（bug4）"
}
if ($syncSourceText -notmatch 'CheckActor\(' -or $syncSourceText -notmatch 'CheckPartyOwner\(') {
    throw "EnchantSync 没有两段归属校验（身份 + 部队归属）"
}
if ($syncSourceText -notmatch 'lock \(CommitGate\)') {
    throw "EnchantSync 的校验+提交没有串行化（同一玩家并发两次会双花宝石）"
}
if ($syncSourceText -notmatch 'req\.Reply\(') {
    throw "EnchantSync 没有回执（客户端会一直等）"
}
Write-Host "  OK  同步内核命令 + ResolveHeroId 归属校验 + 两段判定 + CommitGate 串行 + 回执"

Write-Host "== 12. OSA 可选兼容 ==" -ForegroundColor Cyan
$osaType = $asm.GetType('AffixLoot.OsaCompatibility', $true)
$readOsaModule = $osaType.GetMethod('ReadModule', $flagsAll)
if ($null -eq $readOsaModule) { throw "OsaCompatibility 缺少 ReadModule" }

$osaFixture = Join-Path $logDir 'OpenSourceArmory'
[void][System.IO.Directory]::CreateDirectory((Join-Path $osaFixture 'ModuleData\armor'))
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$osaSubModule = @'
<?xml version="1.0" encoding="utf-8"?>
<Module>
  <Id value="OpenSourceArmory" />
  <Version value="v2.0.0.0" />
  <Xmls>
    <XmlNode><XmlName id="Items" path="armor/osa_items" /></XmlNode>
    <XmlNode><XmlName id="Items" path="armor/missing_items" /></XmlNode>
    <XmlNode><XmlName id="CraftingPieces" path="ignored" /></XmlNode>
  </Xmls>
</Module>
'@
$osaItems = @'
<?xml version="1.0" encoding="utf-8"?>
<Items>
  <Item id="fixture_helmet" Type="HeadArmor" />
  <Item id="fixture_helmet" Type="HeadArmor" />
  <Item id="fixture_sword" Type="OneHandedWeapon" />
</Items>
'@
[System.IO.File]::WriteAllText((Join-Path $osaFixture 'SubModule.xml'), $osaSubModule, $utf8NoBom)
[System.IO.File]::WriteAllText((Join-Path $osaFixture 'ModuleData\armor\osa_items.xml'), $osaItems, $utf8NoBom)
$osaManifest = $readOsaModule.Invoke($null, [object[]]@([string]$osaFixture))
if ($osaManifest.ModuleId -ne 'OpenSourceArmory') { throw "OSA 模块 id 解析错误: $($osaManifest.ModuleId)" }
if ($osaManifest.Version -ne 'v2.0.0.0') { throw "OSA 版本解析错误: $($osaManifest.Version)" }
if ($osaManifest.ItemFiles -ne 1 -or $osaManifest.MissingItemFiles -ne 1) {
    throw "OSA Items 文件统计错误: loaded=$($osaManifest.ItemFiles), missing=$($osaManifest.MissingItemFiles)"
}
if ($osaManifest.ItemIds.Count -ne 2 -or
    -not $osaManifest.ItemIds.Contains('fixture_helmet') -or
    -not $osaManifest.ItemIds.Contains('fixture_sword')) {
    throw "OSA 物品 id 读取/去重错误"
}
$missingManifest = $readOsaModule.Invoke($null, [object[]]@([string](Join-Path $logDir 'NotInstalled')))
if ($null -ne $missingManifest) { throw "不存在的 OSA 模块应当返回 null" }
Write-Host "  OK  SubModule 版本、Items 路径、重复 id、缺失文件与未安装分支"

foreach ($name in @('OpenSourceArmory', 'OpenSourceWeaponry', 'OpenSourceSaddlery')) {
    if ($refNames -contains $name) { throw "AffixLoot.dll 不该引用独立模块 " + $name }
}
$affixSubModuleXml = Get-Content -Raw -Encoding UTF8 (Join-Path $modRoot 'ModuleTemplate\SubModule.xml')
if ($affixSubModuleXml -match 'DependedModule[^>]+OpenSource') {
    throw "AffixLoot 不该把 OSA 写成硬依赖（没装 OSA 时也必须可运行）"
}
$affixSubModuleSource = Get-Content -Raw -Encoding UTF8 (Join-Path $modRoot 'SubModule.cs')
if ($affixSubModuleSource -notmatch 'OsaCompatibility\.ProbeRuntime\(\)') {
    throw "战役初始化完成后没有调用 OSA 审计"
}
Write-Host "  OK  无 OSA 程序集引用、无硬依赖；初始化审计已接线"

Write-Host "== 13. 编队光环 ==" -ForegroundColor Cyan
$auraSource = Get-Content -Raw -Encoding UTF8 (Join-Path $modRoot 'Models\FormationBannerAffixes.cs')
if ($auraSource -match 'Dictionary<Formation' -or $auraSource -match 'HashSet<Formation') {
    throw "编队光环又拿 Formation 当键了：Formation.GetHashCode 读 Team，实机会抛 IndexOutOfRange 把光环整条打死"
}
if ($auraSource -notmatch 'Dictionary<int, Entry> Cache' -or $auraSource -notmatch 'Dictionary<int, string> LastLog') {
    throw "编队光环的缓存/日志集合不是 int 键"
}
if ($auraSource -notmatch 'lock \(Gate\)') {
    throw "编队光环没有锁：Coop 会话线程重开 mission 时会和游戏线程抢 Dictionary/HashSet"
}
$cacheAt = $auraSource.IndexOf('Cache[key] = entry;')
$logAt = $auraSource.IndexOf('LogComputed(formation, total, note)')
if ($cacheAt -lt 0 -or $logAt -lt 0 -or $cacheAt -gt $logAt) {
    throw "编队光环先打日志后写缓存：日志一抛异常，算好的加成也跟着丢"
}
if ($auraSource -notmatch 'LogWarmupSeconds') {
    throw "编队光环缺少部署期日志预热：开局第一次查询会把「光环=空」写死"
}
    # 必须按结果签名变化记日志；插旗前会先算出“无大旗”，只记首次会永久沉默。
if ($auraSource -notmatch 'Signature\(total, note\)' -or $auraSource -notmatch 'LastLog\[key\] = signature;') {
    throw "编队光环改回「一局只记一次」了：部署期先算到空，插旗之后再也不会再记"
}
$sigAt = $auraSource.IndexOf('LastLog[key] = signature;')
if ($sigAt -lt 0 -or $sigAt -gt $logAt) {
    throw "编队光环先打日志后记签名：日志一抛异常就会每帧重记"
}
Write-Host "  OK  int 键 + Gate 锁 + 先缓存后日志 + 部署期不写空结果 + 结果变化才记"

# 非空光环锁定到编队覆灭为止：大旗手阵亡、旗子落地都不能掉。
if ($auraSource -notmatch 'Dictionary<int, FormationBonus> Locked') {
    throw "编队光环没有锁定表：大旗手一倒下光环就跟着没了"
}
if (([regex]::Matches($auraSource, 'ApplyLock\(key, total, ref note\)')).Count -ne 2) {
    throw "ApplyLock 必须同时用在引擎查询和主动快照两条路径：只改一条会让日志和实际加成对不上"
}
if ($auraSource -notmatch 'Locked\.Remove\(KeyOf\(formation\)\)') {
    throw "编队覆灭时没有解锁：编队被打光后光环会永远挂在这个坑位上"
}
if ($auraSource -notmatch 'Locked\.Clear\(\);') {
    throw "换局时没有清锁定：上一局的编队光环会被带进下一局"
}
Write-Host "  OK  非空光环锁定到编队覆灭（阵亡不掉、覆灭解锁、换局清空）"

# 必须直接读引擎快照，否则分不清日志生效与实际生效；弹药差值也要覆盖。
$modelSource = Get-Content -Raw -Encoding UTF8 (Join-Path $modRoot 'Models\AffixAgentStatCalculateModel.cs')
if ($modelSource -notmatch '实测快照') {
    throw "少了「实测快照」：只有我们自己算的加成日志，无法分辨日志生效与真的生效"
}
if ($modelSource -notmatch 'SyncAmmoBonus' -or $modelSource -notmatch 'AppliedAmmo') {
    throw "弹药只在 InitializeMissionEquipment 加一次：大旗插上时光环还是空的，箭矢/投掷物永远补不上"
}
if ($modelSource -notmatch 'AmmoRecord') {
    throw "没有记录弹药「加之前 → 加之后」：实测快照看不出弹药到底加没加"
}
if ($modelSource -notmatch 'SkillCeiling' -or $modelSource -match 'value > 330f') {
    throw "有效熟练度又被夹回 330：高熟练度兵（如 329 的费奥纳冠军）只能吃到 +1，光环等于被吃掉"
}
Write-Host "  OK  实测快照从引擎读回数值 + 弹药按差值后补 + 熟练度不夹 330"

$formationSource = Get-Content -Raw -Encoding UTF8 (Join-Path $modRoot 'Models\FormationBannerAffixes.cs')
if ($formationSource -notmatch 'formation\.Captain') {
    throw "光环没有从编队队长取旗：原版编队旗只来自队长自己的旗槽（GeneralsAndCaptainsAssignmentLogic:262）"
}
if ($formationSource -match 'ApplyActionOnEachUnit') {
    throw "还在遍历编队成员取旗：普通成员背的旗不参与光环（原版只看队长）"
}
if ($formationSource -match 'RYB_malfoy_banner_') {
    throw "光环还在认 CBI 的大旗 id：应只认 IsBannerItem，不能依赖视觉模组的物品"
}
if ($formationSource -notmatch 'BannerComponent != null') {
    throw "判旗少了 BannerComponent 校验：原版是 IsBannerItem && BannerComponent != null（Mission.cs:4250）"
}
if ($formationSource -notmatch 'BattleEquipment') {
    throw "没有优先读队长战役侧装备：英雄 spawn 时旗已被清出 SpawnEquipment（Mission.cs:4253），只有战役侧带词缀"
}
if (Test-Path (Join-Path $repo 'libs\CoopBridge\BannerAffixBridge.cs')) {
    throw "BannerAffixBridge 应该已删除：AffixLoot 不再向 CoopBattleImmersion 注入词缀"
}
if (Test-Path (Join-Path $modRoot 'Models\BannerAffixSource.cs')) {
    throw "BannerAffixSource 应该已删除：光环不再扫描编队成员"
}
$subModuleSource = Get-Content -Raw -Encoding UTF8 (Join-Path $modRoot 'SubModule.cs')
if ($subModuleSource -match 'BannerAffixSource') {
    throw "SubModule 还在调 BannerAffixSource.Install()"
}
Write-Host "  OK  光环只读队长旗槽（战役侧优先）+ 跨模组桥与注入文件已删除"

Write-Host "== 14. 日志 ==" -ForegroundColor Cyan
$logFile = Join-Path $logDir 'affix_loot.log'
if (Test-Path $logFile) { Get-Content $logFile -Encoding UTF8 | ForEach-Object { "  " + $_ } }

Write-Host ""
$summary = "selftest 通过：单条 " + $singleCount + " + 组合 " + $comboCount + " = " + $expectedTotal + " 条 modifier，附魔池顺序、id 约定、数值合法性、队伍上限 tooltip/上限、宝石物品与 OSA 可选清单解析全部自洽"
Write-Host $summary -ForegroundColor Green
