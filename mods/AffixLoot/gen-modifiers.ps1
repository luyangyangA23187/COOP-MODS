param(
    [string]$Defs,
    [string]$Out
)

# 构建期生成静态词缀表：ModuleData\affix_defs.xml -> ModuleData\affix_modifiers.xml
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File mods\AffixLoot\gen-modifiers.ps1
#
# 为什么要构建期生成（而不是游戏里 new ItemModifier）：
#   1. Coop 给 ItemModifier 的构造器挂了补丁，运行时 new 出来的实例会被改写 id 成 Created_N，
#      之后业务再写 StringId 会被 StringId setter 补丁挡掉；
#   2. 库存/战利品/装备槽的同步全都用 MBObjectManager.GetObject<ItemModifier>(id) 反查，
#      运行时造的对象不在 MBObjectManager 里 -> 客户端静默变白板；
#   3. Coop 加入服务器时补登记 id 只扫 ItemModifierGroup.ItemModifiers，
#      不挂在任何组里的 modifier，后加入的玩家永远拿不到映射。
#   静态 XML 三条全绕开：id 启动时就定死、进 MBObjectManager、按 modifier_group 挂进组。
#
# 生成两类条目：
#   单条   al_<词缀>_r<档位>_<物品组>              掉落/商店/竞技场/锻造用（820 条）
#   组合   al_c_<物品组>_r<档位>_<词缀1>_<词缀2>…  附魔台用（条数 = 该档位的 pick）
# 组合必须构建期枚举：玩家"自选 2~5 条属性"在单体摸组里是运行时拼 modifier，
# 在我们的静态表里就是把每一种组合都写死在 XML 里。所以要把可选池压到 8 条以内
# （护甲 5 个组各有 24 条词缀，C(24,5)=42504，是整张表唯一会爆炸的地方，
#  用 affix_defs.xml 里的 pool="0" 把它们挡在池外）。

$ErrorActionPreference = 'Stop'

$src = $PSScriptRoot
if (-not $Defs) { $Defs = Join-Path $src 'ModuleTemplate\ModuleData\affix_defs.xml' }
if (-not $Out)  { $Out  = Join-Path $src 'ModuleTemplate\ModuleData\affix_modifiers.xml' }

if (-not (Test-Path $Defs)) { throw "词缀数据源不存在: $Defs" }

[xml]$doc = Get-Content -Raw -Encoding UTF8 $Defs

$rarities = @()
foreach ($r in $doc.AffixDefs.Rarities.Rarity) {
    $pick = 1
    if (-not [string]::IsNullOrWhiteSpace([string]$r.pick)) { $pick = [int]$r.pick }
    $rarities += [pscustomobject]@{
        Level   = [int]$r.level
        Key     = [string]$r.key
        Name    = [string]$r.name
        Color   = [string]$r.color
        Scale   = [double]::Parse($r.scale, [Globalization.CultureInfo]::InvariantCulture)
        Price   = [double]::Parse($r.price, [Globalization.CultureInfo]::InvariantCulture)
        Weight  = [double]::Parse($r.weight, [Globalization.CultureInfo]::InvariantCulture)
        Quality = [string]$r.quality
        Pick    = [Math]::Max(1, $pick)
    }
}
if ($rarities.Count -eq 0) { throw "没有解析到 Rarity 节点" }

# 物品组名必须和原版 item_modifiers_groups.xml 里的 id 一致；
# 引用时按原版写法带类型前缀（ItemModifier.Deserialize 用 ReadObjectReferenceFromXml，
# 它按 "." 切分类型与 id，没有点就抛 MBInvalidReferenceException）。
$knownGroups = @(
    'sword','axe','mace','polearm','cheap_weapon','bow','crossbow','arrow','bolt',
    'axe_throwing','knife_throwing','spear_dart_throwing','shield',
    'plate','chain','leather','cloth','cloth_unarmoured','horse',
    'banner'
)

# 逻辑组 → 写进 XML 的 ItemModifierGroup。
# banner 是**我们自己编的组**（原版战旗压根没有 modifier_group），而 ItemModifierGroup 是游戏数据对象，
# 新增它要往 ModuleData 里加一份 item_modifier_groups 并在 SubModule.xml 注册——为了少动游戏数据，
# 这里把 banner 的 modifier 挂到原版那个**没有任何物品在用**的 ItemModifierGroup.companion 上
# （items.xml 里没有一件物品是这个组，只有 3 条原版 modifier 引用它，不会跟谁抢）。
# ItemModifier 的组只影响"原版随机掷词缀"，战旗永远不会被随机掷，所以这层映射是安全的。
$groupAlias = @{
    'banner' = 'companion'
}

function GroupAttr([string]$group) {
    if ($groupAlias.ContainsKey($group)) { return $groupAlias[$group] }
    return $group
}

# 组合词缀**不做数值封顶**：几条词缀的数值就是单纯相加，再乘档位倍率。
# 想调强弱就调 affix_defs.xml 里的基础值或档位 scale，不要在这里偷偷夹一刀——
# 夹过之后"多叠一条"看不出提升，手感反而更怪。
$intStats = @('damage','speed','missile_speed','armor','hit_points','stack_count')
$facStats = @('horse_speed','maneuver','charge_damage','horse_hit_points')
$comboPriceStep = 0.25   # 每多一条词缀，售价倍率 +25%

# 每个物品组能表达哪些数值字段。
# 为什么要有这张表：护甲没有耐久、弓没有护甲、箭矢没有攻速——写错的字段不会报错，
# 只会变成"看起来有词缀、实际什么都没加"的空词条（线上就出现过：护甲上的"韧性"给了 hit_points）。
# 所以这里直接让构建失败，而不是把它写进表里。
$allowedStats = @{
    sword                = @('damage','speed','hit_points')
    axe                  = @('damage','speed','hit_points')
    mace                 = @('damage','speed','hit_points')
    polearm              = @('damage','speed','hit_points')
    cheap_weapon         = @('damage','speed','hit_points')
    bow                  = @('damage','speed','missile_speed')
    crossbow             = @('damage','speed','missile_speed')
    arrow                = @('damage','missile_speed','stack_count')
    bolt                 = @('damage','missile_speed','stack_count')
    axe_throwing         = @('damage','speed','missile_speed','stack_count')
    knife_throwing       = @('damage','speed','missile_speed','stack_count')
    spear_dart_throwing  = @('damage','speed','missile_speed','stack_count')
    shield               = @('armor','hit_points')
    plate                = @('armor')
    chain                = @('armor')
    leather              = @('armor')
    cloth                = @('armor')
    cloth_unarmoured     = @('armor')
    horse                = @('horse_speed','maneuver','charge_damage','horse_hit_points')
    # 战旗：什么都表达不出来（不参与攻击/护甲/耐久计算），只能用战役数值。
    # 写空数组就是让"给战旗写 damage/armor"这类错误在构建期直接报错。
    banner               = @()
}

$definitionCount = 0
$affixDefs = New-Object System.Collections.Generic.List[object]

foreach ($a in $doc.AffixDefs.Affixes.Affix) {
    $definitionCount++
    $id = [string]$a.id
    if ([string]::IsNullOrWhiteSpace($id)) { throw "有 Affix 缺少 id" }
    if ($id -match '_r[0-9]+') { throw "Affix id 不能包含 _r<数字>（会和 modifier id 的解析冲突）: $id" }
    if ($id.Contains('_')) { throw "Affix id 不能包含下划线（组合 id 用下划线分隔词缀）: $id" }

    $name = [string]$a.name
    if ([string]::IsNullOrWhiteSpace($name)) { throw "Affix $id 缺少 name" }

    $groups = @()
    foreach ($g in ([string]$a.groups).Split(',')) {
        $group = $g.Trim()
        if ([string]::IsNullOrWhiteSpace($group)) { continue }
        if ($knownGroups -notcontains $group) {
            throw "Affix $id 引用了未知物品组 '$group'（可用组：$($knownGroups -join ', ')）"
        }
        $groups += $group
    }
    if ($groups.Count -eq 0) { throw "Affix $id 没有物品组" }

    # 校验：这条词缀声明的每个数值字段，它的每个物品组都必须表达得出来
    foreach ($stat in @($intStats + $facStats)) {
        if ([string]::IsNullOrEmpty($a.GetAttribute($stat))) { continue }
        foreach ($group in $groups) {
            if ($allowedStats[$group] -notcontains $stat) {
                throw ("Affix $id 在物品组 '$group' 上写了 $stat —— 该组只能表达：$($allowedStats[$group] -join ', ')。" +
                       "这种词条在游戏里会变成'有名字但没效果'的空词缀。")
            }
        }
    }

    $poolRaw = ([string]$a.pool).Trim().ToLowerInvariant()
    $enchantable = -not ($poolRaw -eq '0' -or $poolRaw -eq 'false' -or $poolRaw -eq 'no')

    $affixDefs.Add([pscustomobject]@{
        Node        = $a
        Id          = $id
        Name        = $name
        Groups      = $groups
        Enchantable = $enchantable
    })
}

$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('<?xml version="1.0" encoding="utf-8"?>')
$lines.Add('<!--')
$lines.Add('  由 gen-modifiers.ps1 从 affix_defs.xml 生成，不要手改这个文件。')
$lines.Add('  改词缀请改 affix_defs.xml 后重新构建。')
$lines.Add('  单条：al_<词缀>_r<档位>_<物品组>')
$lines.Add('  组合：al_c_<物品组>_r<档位>_<词缀1>_<词缀2>…（条数 = 档位的 pick）')
$lines.Add('-->')
$lines.Add('<ItemModifiers>')

$entryCount = 0
$comboCount = 0
$seen = New-Object System.Collections.Generic.HashSet[string]

function Format-Float([double]$value) {
    return $value.ToString('0.####', [Globalization.CultureInfo]::InvariantCulture)
}

function Scale-Int([double]$base, [double]$scale) {
    if ($base -eq 0) { return 0 }
    $v = [Math]::Round($base * $scale, [MidpointRounding]::AwayFromZero)
    if ($v -gt 2147483647) { return 2147483647 }
    if ($v -lt -2147483648) { return -2147483648 }
    return [int]$v
}

function Scale-Factor([double]$base, [double]$scale) {
    # 倍率类（马）：1.0 = 不变，放大"偏离 1 的部分"
    if ($base -eq 0) { return 0.0 }
    return 1.0 + ($base - 1.0) * $scale
}

function Parse-Double([object]$node, [string]$attr) {
    $raw = $node.GetAttribute($attr)
    if ([string]::IsNullOrEmpty($raw)) { return $null }
    return [double]::Parse($raw, [Globalization.CultureInfo]::InvariantCulture)
}

# ── 第一遍：每条词缀 × 每档 = 一条单条 modifier ────────────────────────────
foreach ($def in $affixDefs) {
    $a = $def.Node
    foreach ($r in $rarities) {
        foreach ($group in $def.Groups) {
            $modifierId = "al_$($def.Id)_r$($r.Level)_$group"
            if (-not $seen.Add($modifierId)) { throw "重复的 modifier id: $modifierId" }

            $attrs = New-Object System.Collections.Generic.List[string]
            $attrs.Add("id=`"$modifierId`"")
            $attrs.Add("modifier_group=`"ItemModifierGroup.$(GroupAttr $group)`"")
            # 名字里带档位文字：Gauntlet 的 TextWidget 颜色是共享 Brush，直接改会把所有物品名一起染色，
            # 所以改用"档位·词缀名+物品名"这种可靠写法，任何界面都能看到稀有度。
            $attrs.Add("name=`"{=al_$($def.Id)_r$($r.Level)}$($r.Name)的$($def.Name){ITEMNAME}`"")

            foreach ($stat in $intStats) {
                $base = Parse-Double $a $stat
                if ($null -eq $base) { continue }
                $val = Scale-Int $base $r.Scale
                if ($val -ne 0) { $attrs.Add("$stat=`"$val`"") }
            }
            foreach ($stat in $facStats) {
                $base = Parse-Double $a $stat
                if ($null -eq $base) { continue }
                $val = Scale-Factor $base $r.Scale
                if ([Math]::Abs($val - 1.0) -gt 0.0005) { $attrs.Add("$stat=`"$(Format-Float $val)`"") }
            }

            $attrs.Add("price_factor=`"$(Format-Float $r.Price)`"")
            $attrs.Add("quality=`"$($r.Quality)`"")
            # 关掉原版随机掉落：词缀只由本模组按规则投放，不让 GetRandomItemModifierLootScoreBased 抽到
            $attrs.Add('loot_drop_score="0"')
            $attrs.Add('production_drop_score="0"')

            $lines.Add('  <ItemModifier ' + ($attrs -join ' ') + ' />')
            $entryCount++
        }
    }
}

# ── 第二遍：组合词缀（只由附魔台产出）──────────────────────────────────────
# 每个组的可选池 = 该组里 pool 不为 0 的词缀，顺序就是 affix_defs.xml 里的先后顺序。
# id 里词缀的排列也必须按这个顺序，否则同一组合会出现多个 id、以后调池子还会漂移。
$comboSkipped = New-Object System.Collections.Generic.List[string]
$comboClamped = New-Object System.Collections.Generic.List[string]

foreach ($group in $knownGroups) {
    $pool = @()
    foreach ($def in $affixDefs) {
        if ($def.Enchantable -and ($def.Groups -contains $group)) { $pool += $def }
    }
    if ($pool.Count -eq 0) { continue }
    $n = $pool.Count

    foreach ($r in $rarities) {
        # 池子不够时按池子大小收（箭矢/盾/投掷只有 3 条，神话要 5 条就只能是"全都要"），
        # 宁可这一档少几条可选，也不要整档没有组合可做。
        $k = [Math]::Min($r.Pick, $n)
        if ($k -le 1) { continue }          # 蓝色档就是单条，复用第一遍的表
        if ($k -lt $r.Pick) {
            $comboClamped.Add("$group/r$($r.Level)（池只有 $n 条，按 $k 条生成）")
        }

        # n <= 8，直接用位掩码枚举组合，天然按池内下标升序，id 稳定
        for ($mask = 1; $mask -lt (1 -shl $n); $mask++) {
            $bits = 0
            $tmp = $mask
            while ($tmp -gt 0) { $bits += ($tmp -band 1); $tmp = $tmp -shr 1 }
            if ($bits -ne $k) { continue }

            $combo = @()
            for ($i = 0; $i -lt $n; $i++) {
                if (($mask -band (1 -shl $i)) -ne 0) { $combo += $pool[$i] }
            }

            $idParts = ($combo | ForEach-Object { $_.Id }) -join '_'
            $modifierId = "al_c_$group`_r$($r.Level)_$idParts"
            if (-not $seen.Add($modifierId)) { throw "重复的组合 modifier id: $modifierId" }

            $intSum = @{}
            foreach ($stat in $intStats) { $intSum[$stat] = 0.0 }
            $facProd = @{}
            $facSeen = @{}
            foreach ($stat in $facStats) { $facProd[$stat] = 1.0; $facSeen[$stat] = $false }

            foreach ($c in $combo) {
                foreach ($stat in $intStats) {
                    $v = Parse-Double $c.Node $stat
                    if ($null -ne $v) { $intSum[$stat] += $v }
                }
                foreach ($stat in $facStats) {
                    $v = Parse-Double $c.Node $stat
                    if ($null -ne $v) { $facSeen[$stat] = $true; $facProd[$stat] = $facProd[$stat] * $v }
                }
            }

            $comboName = ($combo | ForEach-Object { $_.Name }) -join '·'
            $attrs = New-Object System.Collections.Generic.List[string]
            $attrs.Add("id=`"$modifierId`"")
            $attrs.Add("modifier_group=`"ItemModifierGroup.$(GroupAttr $group)`"")
            $attrs.Add("name=`"{=$modifierId}$($r.Name)的$comboName{ITEMNAME}`"")

            foreach ($stat in $intStats) {
                if ($intSum[$stat] -eq 0) { continue }
                $val = Scale-Int $intSum[$stat] $r.Scale
                if ($val -ne 0) { $attrs.Add("$stat=`"$val`"") }
            }
            foreach ($stat in $facStats) {
                if (-not $facSeen[$stat]) { continue }
                $val = 1.0 + ($facProd[$stat] - 1.0) * $r.Scale
                if ([Math]::Abs($val - 1.0) -gt 0.0005) { $attrs.Add("$stat=`"$(Format-Float $val)`"") }
            }

            $price = $r.Price * (1.0 + $comboPriceStep * ($k - 1))
            $attrs.Add("price_factor=`"$(Format-Float $price)`"")
            $attrs.Add("quality=`"$($r.Quality)`"")
            $attrs.Add('loot_drop_score="0"')
            $attrs.Add('production_drop_score="0"')

            $lines.Add('  <ItemModifier ' + ($attrs -join ' ') + ' />')
            $entryCount++
            $comboCount++
        }
    }
}

$lines.Add('</ItemModifiers>')

$utf8Bom = New-Object System.Text.UTF8Encoding($true)
[System.IO.File]::WriteAllLines($Out, $lines, $utf8Bom)

Write-Host "[affix] 生成 $Out"
Write-Host "[affix] 词缀 $definitionCount 条 × 稀有度 $($rarities.Count) 档 -> 单条 $(($entryCount - $comboCount)) 条 + 组合 $comboCount 条 = 合计 $entryCount 条"
if ($comboSkipped.Count -gt 0) {
    Write-Host ("[affix] 以下组/档位池子不够，没生成组合：" + ($comboSkipped -join '，'))
}
if ($comboClamped.Count -gt 0) {
    Write-Host ("[affix] 池子偏小的组已按池子大小收敛条数：" + ($comboClamped -join '，'))
}
