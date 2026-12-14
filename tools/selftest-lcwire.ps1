# PersonalityHooks 以方法名字符串反射；改名只产生 Warn 并永久关闭该域，编译不报错。

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$mod = Join-Path $root 'mods\LivingCharacters'
$fail = 0
$check = 0

function Ok($msg)   { Write-Host ("  OK    " + $msg) }
function Bad($msg)  { Write-Host ("  FAIL  " + $msg) -ForegroundColor Red; $script:fail++ }

Write-Host "== 1. Install 里点名的后置方法是否存在 =="

$hooksPath = Join-Path $mod 'Server\PersonalityHooks.cs'
$postfixPath = Join-Path $mod 'ModelPostfixes.cs'
$hooksRaw = [System.IO.File]::ReadAllText($hooksPath, [System.Text.Encoding]::UTF8)
$postfixRaw = [System.IO.File]::ReadAllText($postfixPath, [System.Text.Encoding]::UTF8)

$rx = [regex]'(?s)TryPatch\(\s*[A-Za-z_][\w.]*\s*,\s*"([^"]+)"\s*,\s*"([^"]+)"\s*,\s*([^,]+?)\s*,\s*"([^"]+)"\s*\)'
$matches = $rx.Matches($hooksRaw)
if ($matches.Count -lt 10) {
    Bad ("只匹配到 " + $matches.Count + " 个 TryPatch，正则可能已失效")
} else {
    Ok ("TryPatch 调用 " + $matches.Count + " 处")
}

$tagSeen = @{}
foreach ($m in $matches) {
    $check++
    $methodName = $m.Groups[1].Value
    $postfixName = $m.Groups[2].Value
    $tag = $m.Groups[4].Value
    if ($tagSeen.ContainsKey($tag)) {
        Bad ("tag 重复：" + $tag + "（记账会串，日志也分不清）")
    } else {
        $tagSeen[$tag] = $true
    }

    $inHooks = [regex]::IsMatch($hooksRaw, 'static\s+void\s+' + [regex]::Escape($postfixName) + '\s*\(')
    $inPostfix = [regex]::IsMatch($postfixRaw, 'static\s+void\s+' + [regex]::Escape($postfixName) + '\s*\(')
    if ($inHooks -or $inPostfix) {
        Ok ("域 " + $tag + " -> " + $postfixName + "（目标 " + $methodName + "）")
    } else {
        Bad ("域 " + $tag + " 的后置 " + $postfixName + " 找不到 —— 运行时会被静默跳过")
    }
}

foreach ($pair in @(
    @('troop_growth', 'TroopGrowthPostfix'),
    @('vote', 'VotePostfix')
)) {
    $check++
    if ([regex]::IsMatch($hooksRaw, 'static\s+void\s+' + [regex]::Escape($pair[1]) + '\s*\(')) {
        Ok ("域 " + $pair[0] + " -> " + $pair[1])
    } else {
        Bad ("域 " + $pair[0] + " 的后置 " + $pair[1] + " 不存在")
    }
}

foreach ($pair in @(
    # 前置逗号：PS 5.1 会把单元素嵌套数组展开成两个字符串，$pair[0] 变成 'S'
    , @('Server\ThirdPartyIntervention.cs', 'InitializePostfix')
)) {
    $check++
    $raw = [System.IO.File]::ReadAllText((Join-Path $mod $pair[0]), [System.Text.Encoding]::UTF8)
    if ([regex]::IsMatch($raw, '(static|void)\s+[\w<>\[\]\.]*\s*' + [regex]::Escape($pair[1]) + '\s*\(')) {
        Ok ($pair[0] + " -> " + $pair[1])
    } else {
        Bad ($pair[0] + " 里找不到 " + $pair[1])
    }
}

$check++
$lcBehaviorRaw = [System.IO.File]::ReadAllText((Join-Path $mod 'Server\LivingCharactersBehavior.cs'))
if ($lcBehaviorRaw.Contains('CampaignEvents.BeforeHeroesMarried.AddNonSerializedListener')) {
    Ok '婚姻记忆使用 BeforeHeroesMarried，不再给 Apply 挂拒绝也会执行的后置'
} else {
    Bad '婚姻成功事件没有接入 BeforeHeroesMarried'
}

Write-Host "== 2. Config 的键与管理器 schema 是否一一对应 =="

$cfgRaw = [System.IO.File]::ReadAllText((Join-Path $mod 'Config.cs'), [System.Text.Encoding]::UTF8)
$cfgKeys = @([regex]::Matches($cfgRaw, 'case\s+"([a-z_0-9]+)"\s*:') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
# 战术子配置在独立类里读取，但键仍属于 livingCharacters 段；纳入同一份 schema 契约。
$tacticsRaw = [System.IO.File]::ReadAllText((Join-Path $mod 'Server\Tactics\TacticsConfig.cs'), [System.Text.Encoding]::UTF8)
$tacticsKeys = @([regex]::Matches($tacticsRaw, 'Get(?:Bool|Float)\("(ai_tactics[a-z_0-9]*)"') |
    ForEach-Object { $_.Groups[1].Value })
$cfgKeys = @($cfgKeys + $tacticsKeys | Sort-Object -Unique)

$schemaPath = Join-Path $root 'tools\manager\schema.json'
$schemaRaw = [System.IO.File]::ReadAllText($schemaPath, [System.Text.Encoding]::UTF8)
$idx = $schemaRaw.IndexOf('"livingCharacters"')
if ($idx -lt 0) {
    Bad 'schema.json 里找不到 livingCharacters 段'
    $schemaKeys = @()
} else {
    # 扫描必须止于 livingCharacters 段尾，避免把 hoi/affixLoot 键算进来。
    $rest = $schemaRaw.Substring($idx + 1)
    $next = [regex]::Match($rest, '\r?\n    "[A-Za-z0-9_]+"\s*:\s*\{')
    $end = if ($next.Success) { $idx + 1 + $next.Index } else { $schemaRaw.Length }
    $section = $schemaRaw.Substring($idx, $end - $idx)
    $schemaKeys = @([regex]::Matches($section, '"key"\s*:\s*"([a-z_0-9]+)"') |
        ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
}

Ok ("Config 键 " + $cfgKeys.Count + " 个；schema 键 " + $schemaKeys.Count + " 个")

$onlyCfg = @($cfgKeys | Where-Object { $schemaKeys -notcontains $_ })
$onlySchema = @($schemaKeys | Where-Object { $cfgKeys -notcontains $_ })

$check++
if ($onlyCfg.Count -eq 0 -and $onlySchema.Count -eq 0) {
    Ok '两侧键集合完全一致'
} else {
    if ($onlyCfg.Count -gt 0) { Bad ("管理器里缺（只能手改 JSON）：" + ($onlyCfg -join ', ')) }
    if ($onlySchema.Count -gt 0) { Bad ("schema 里有、Config 不认：" + ($onlySchema -join ', ')) }
}

Write-Host "== 3. 语义一致性抽查 =="

$check++
$exhRaw = [System.IO.File]::ReadAllText((Join-Path $mod 'Server\WarExhaustion.cs'), [System.Text.Encoding]::UTF8)
if ([regex]::IsMatch($exhRaw, 'AiWarExhaustion\b')) {
    Ok 'WarExhaustion 里检查了 ai_war_exhaustion 开关'
} else {
    Bad 'WarExhaustion 只看 AiWarExhaustionScale，不看 ai_war_exhaustion（关掉仍在累积）'
}

$check++
$personalityReads = @([regex]::Matches($cfgRaw + $hooksRaw, 'PersonalityEnable') |
    ForEach-Object { $_.Value })
if ($personalityReads.Count -gt 0) {
    Ok 'personality_enable 有读取点（文案已声明它只管目标评分与百科）'
} else {
    Bad 'personality_enable 没有任何读取点'
}

# 不只比键名：schema 的 min/max 必须和 Config.GetFloat 的实际 clamp 相同。
$schemaDoc = $schemaRaw | ConvertFrom-Json
foreach ($key in @('personality_weight', 'ai_max_delta')) {
    $check++
    $field = $schemaDoc.sections.livingCharacters.fields | Where-Object { $_.key -eq $key } | Select-Object -First 1
    $match = [regex]::Match($cfgRaw, 'case\s+"' + $key + '"\s*:\s*cfg\.\w+\s*=\s*s\.GetFloat\(key,\s*cfg\.\w+,\s*(?<min>\d+(?:\.\d+)?)f,\s*(?<max>\d+(?:\.\d+)?)f\)')
    $same = $null -ne $field -and $match.Success
    if ($same) {
        $runtimeMin = [double]::Parse($match.Groups['min'].Value, [System.Globalization.CultureInfo]::InvariantCulture)
        $runtimeMax = [double]::Parse($match.Groups['max'].Value, [System.Globalization.CultureInfo]::InvariantCulture)
        $same = $runtimeMin -eq [double]$field.min -and $runtimeMax -eq [double]$field.max
    }
    if ($same) { Ok ("$key schema/runtime 范围一致") } else { Bad ("$key schema/runtime 范围不一致") }
}
$modifiersRaw = [System.IO.File]::ReadAllText((Join-Path $mod 'PersonalityModifiers.cs'))
$check++
if ($modifiersRaw -match 'DefaultMaxDelta\s*=\s*2\.5f' -and ($schemaDoc.sections.livingCharacters.fields | Where-Object { $_.key -eq 'ai_max_delta' }).default -eq 2.5) {
    Ok 'ai_max_delta 默认 2.5 在公式表与 schema 一致'
} else {
    Bad 'ai_max_delta 默认值漂移'
}

Write-Host "== 4. 对话层接线（2026-11-27 从 CoopFamily 搬过来）=="

$dlgDir = Join-Path $mod 'Dialogue'
$entryPath = Join-Path $dlgDir 'DialogueEntry.cs'
if (-not (Test-Path $entryPath)) {
    Bad 'Dialogue\DialogueEntry.cs 不存在（统一入口没了）'
} else {
    $entryRaw = [System.IO.File]::ReadAllText($entryPath, [System.Text.Encoding]::UTF8)

    $check++
    if ($entryRaw -match 'Dialogue\.Configure\("lc"\)') {
        Ok '统一入口设置了前缀 lc（行 id 都是 lc.*，不会和原版/别的 mod 撞）'
    } else {
        Bad '统一入口没有 Configure("lc")'
    }

    $check++
    if ($entryRaw -match 'Dialogue\.MeProvider\s*=') {
        Ok '统一入口设置了 MeProvider（Coop 下不能裸用 Hero.MainHero）'
    } else {
        Bad '统一入口没有设置 MeProvider'
    }

    # 每个 Dialogue\*Dialogue.cs 都必须被 RegisterAll 调用，否则写了等于没写
    $dialogueFiles = @(Get-ChildItem -LiteralPath $dlgDir -Filter '*Dialogue.cs' |
        Where-Object { $_.Name -ne 'DialogueEntry.cs' })
    foreach ($file in $dialogueFiles) {
        $check++
        $classMatch = [regex]::Match(
            [System.IO.File]::ReadAllText($file.FullName, [System.Text.Encoding]::UTF8),
            'class\s+([A-Za-z_]\w*Dialogue)\b')
        if (-not $classMatch.Success) {
            Bad ($file.Name + ' 里找不到 XxxDialogue 类')
            continue
        }
        $className = $classMatch.Groups[1].Value
        if ([regex]::IsMatch($entryRaw, [regex]::Escape($className) + '\.Register\(\)')) {
            Ok ('入口挂了 ' + $className + '（' + $file.Name + '）')
        } else {
            Bad ($className + ' 没在 DialogueEntry.RegisterAll 里注册 —— 定义了也不会出现')
        }
    }

    # 「门槛不满足要置灰，不许再藏」：求婚选项必须是 option.Block，而不是 When 直接把门槛藏掉
    $marriagePath = Join-Path $dlgDir 'MarriageDialogue.cs'
    if (Test-Path $marriagePath) {
        $check++
        $marriageRaw = [System.IO.File]::ReadAllText($marriagePath, [System.Text.Encoding]::UTF8)
        if ($marriageRaw -match 'option\.Block\s*=') {
            Ok '求婚选项用 option.Block（置灰 + 悬停提示），不再整条藏掉'
        } else {
            Bad '求婚选项没有 option.Block —— 门槛不满足时又会"选项直接消失"'
        }

        $check++
        if ($marriageRaw.Contains('StartBarter') -and -not ($marriageRaw -match '\.Outcome\(')) {
            Ok '求婚走 StartBarter 的异步回执，不按上一次 barter 结果显示成败'
        } else {
            Bad '异步求婚仍可能按上一次 barter 结果显示成功/失败'
        }
    }

    # 领主对话只留一条入口，子项必须挂到 TalkDialogue.Start 上
    $talkPath = Join-Path $dlgDir 'TalkDialogue.cs'
    $check++
    if ((Test-Path $talkPath) -and ($entryRaw -match 'TalkDialogue\.Register\(\)') -and ($entryRaw -match 'TalkDialogue\.Commit\(\)')) {
        Ok '领主对话走统一入口 TalkDialogue（子项挂完再 Commit）'
    } else {
        Bad '缺少统一入口 TalkDialogue，或 RegisterAll 没有先 Register 再 Commit'
    }
}

# 共享库必须真把「可点条件」交给原版；漏了第 8 个参数 = 永远可点（置灰失效且没有报错）
$check++
$behaviorPath = Join-Path $root 'libs\CoopDialogue\DialogueBehavior.cs'
$behaviorRaw = [System.IO.File]::ReadAllText($behaviorPath, [System.Text.Encoding]::UTF8)
$addPlayerLines = [regex]::Matches($behaviorRaw, 'starter\.AddPlayerLine\(').Count
$playerLineCalls = [regex]::Matches($behaviorRaw, 'starter\.AddPlayerLine\((?s).*?\);')
$noClickable = 0
foreach ($call in $playerLineCalls) {
    if ($call.Value -notmatch '(?s),\s*[A-Za-z_]*Clickable\(') { $noClickable++ }
}
if ($addPlayerLines -gt 0 -and $noClickable -eq 0 -and $playerLineCalls.Count -eq $addPlayerLines) {
    Ok ('AddPlayerLine ' + $addPlayerLines + ' 处全部带了可点条件委托（置灰 / tooltip 真的接上了）')
} else {
    Bad ('AddPlayerLine ' + $addPlayerLines + ' 处，缺可点条件 ' + $noClickable + ' 处（漏了第 8 个参数 = 永远可点）')
}

# CoopFamily 必须彻底退出对话层（否则两边都会注册，出现重复选项）
$check++
$cfModulePath = Join-Path $root 'mods\CoopFamily\SubModule.cs'
$cfModuleRaw = [System.IO.File]::ReadAllText($cfModulePath, [System.Text.Encoding]::UTF8)
$cfCsprojRaw = [System.IO.File]::ReadAllText((Join-Path $root 'mods\CoopFamily\CoopFamily.csproj'),
    [System.Text.Encoding]::UTF8)
$cfLeaks = @()
if ($cfModuleRaw -match 'FamilyDialogues') { $cfLeaks += 'SubModule 还引用 FamilyDialogues' }
if ($cfModuleRaw -match 'CoopDialogue\.Dialogue\.Install') { $cfLeaks += 'SubModule 还安装对话框架' }
if ($cfCsprojRaw -match '<Compile\s+Include="[^"]*libs\\CoopDialogue') { $cfLeaks += 'csproj 还编进 CoopDialogue' }
if ($cfLeaks.Count -eq 0) {
    Ok 'CoopFamily 已完全退出对话层（只留机制）'
} else {
    Bad ('CoopFamily 还留着对话代码：' + ($cfLeaks -join '；'))
}

# 跨模组契约：反射桥点名的四个方法必须和 DialogueApi 的公开方法一一对上
$check++
$apiPath = Join-Path $root 'mods\CoopFamily\DialogueApi.cs'
$apiRaw = [System.IO.File]::ReadAllText($apiPath, [System.Text.Encoding]::UTF8)
$apiMethods = @([regex]::Matches($apiRaw, 'public static [\w<>\[\]\.]+\s+([A-Za-z]\w*)\s*\(') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
$bridgeRaw = [System.IO.File]::ReadAllText((Join-Path $dlgDir 'CoopFamilyBridge.cs'),
    [System.Text.Encoding]::UTF8)
$bridgeMethods = @([regex]::Matches($bridgeRaw, 'GetMethod\("([A-Za-z]\w*)"') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
$missing = @($bridgeMethods | Where-Object { $apiMethods -notcontains $_ })
if ($missing.Count -eq 0 -and $bridgeMethods.Count -ge 4) {
    Ok ('契约对齐：桥调用 ' + $bridgeMethods.Count + ' 个方法，DialogueApi 都有（' + ($bridgeMethods -join ', ') + '）')
} else {
    Bad ('契约对不上：桥要的方法 DialogueApi 缺 ' + ($missing -join ', '))
}

Write-Host ''
if ($fail -eq 0) {
    Write-Host ("PASS: " + $check + " 项检查全部通过（后置方法都在、Config 与 schema 一致、开关语义抽查通过、对话层接线正确）")
    exit 0
} else {
    Write-Host ("FAIL: " + $fail + " 项不通过（共 " + $check + " 项）") -ForegroundColor Red
    exit 1
}
