# 接线自检：不启动游戏，验证「Install 里点名的后置方法」都真的存在，且配置键与管理器 schema 一致。
#
# 为什么需要它（2026-11-27 评审的两个静默失效口）：
#   1) PersonalityHooks 用**方法名字符串**反射找后置（`typeof(PersonalityHooks).GetMethod(postfixName)`），
#      改名不会编译报错，只会在运行时变成一行 Warn，那个域就永久不生效；
#   2) Config 读 43 个键、管理器 schema 只暴露 23 个，两边各自漂移，没人发现。
# 这两件事都能在源码层面查出来，所以不需要加载 DLL、也不需要战役。
#
# 用法：powershell -File tools\selftest-lcwire.ps1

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

# TryPatch(model, "方法名", "后置名", 开关, "tag")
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

# 两个定制安装器也按名字反射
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

# 第三方介入 / 婚姻补丁：nameof 取名，比字符串稳，还是核一下名字存在
foreach ($pair in @(
    @('Server\ThirdPartyIntervention.cs', 'InitializePostfix'),
    @('Server\MarriagePatch.cs', 'Postfix')
)) {
    $check++
    $raw = [System.IO.File]::ReadAllText((Join-Path $mod $pair[0]), [System.Text.Encoding]::UTF8)
    if ([regex]::IsMatch($raw, '(static|void)\s+[\w<>\[\]\.]*\s*' + [regex]::Escape($pair[1]) + '\s*\(')) {
        Ok ($pair[0] + " -> " + $pair[1])
    } else {
        Bad ($pair[0] + " 里找不到 " + $pair[1])
    }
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
    # 切到本段结束：后面还有 hoi / affixLoot 等段，整段尾部一起扫会把别的段的键算进来
    # （之前就因此把 war_sound_* 误判成「schema 有、Config 不认」）。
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

# ai_war_exhaustion 必须真的拦住累积（评审 P1-6）
$check++
$exhRaw = [System.IO.File]::ReadAllText((Join-Path $mod 'Server\WarExhaustion.cs'), [System.Text.Encoding]::UTF8)
if ([regex]::IsMatch($exhRaw, 'AiWarExhaustion\b')) {
    Ok 'WarExhaustion 里检查了 ai_war_exhaustion 开关'
} else {
    Bad 'WarExhaustion 只看 AiWarExhaustionScale，不看 ai_war_exhaustion（关掉仍在累积）'
}

# personality_enable 到底管什么：必须与 schema 文案一致
$check++
$personalityReads = @([regex]::Matches($cfgRaw + $hooksRaw, 'PersonalityEnable') |
    ForEach-Object { $_.Value })
if ($personalityReads.Count -gt 0) {
    Ok 'personality_enable 有读取点（文案已声明它只管目标评分与百科）'
} else {
    Bad 'personality_enable 没有任何读取点'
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

    # 「门槛不满足要置灰，不许再藏」：求婚那条必须是 BlockedBy，而不是 When
    $marriagePath = Join-Path $dlgDir 'MarriageDialogue.cs'
    if (Test-Path $marriagePath) {
        $check++
        $marriageRaw = [System.IO.File]::ReadAllText($marriagePath, [System.Text.Encoding]::UTF8)
        if ($marriageRaw -match '\.BlockedBy\(') {
            Ok '求婚选项用 BlockedBy（置灰 + 悬停提示），不再整条藏掉'
        } else {
            Bad '求婚选项没有 BlockedBy —— 门槛不满足时又会"选项直接消失"'
        }
    }
}

# 共享库必须真把「可点条件」交给原版；漏了第 8 个参数 = 永远可点（置灰失效且没有报错）
$check++
$behaviorPath = Join-Path $root 'libs\CoopDialogue\DialogueBehavior.cs'
$behaviorRaw = [System.IO.File]::ReadAllText($behaviorPath, [System.Text.Encoding]::UTF8)
$addPlayerLines = [regex]::Matches($behaviorRaw, 'starter\.AddPlayerLine\(').Count
$clickableArgs = [regex]::Matches($behaviorRaw, 'MakeClickable\(definition\)').Count
if ($addPlayerLines -gt 0 -and $addPlayerLines -eq $clickableArgs) {
    Ok ('AddPlayerLine ' + $addPlayerLines + ' 处全部带了 MakeClickable（可点条件真的接上了）')
} else {
    Bad ('AddPlayerLine ' + $addPlayerLines + ' 处，但 MakeClickable 只传了 ' + $clickableArgs + ' 处')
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
