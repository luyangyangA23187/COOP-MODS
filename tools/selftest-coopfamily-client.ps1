# CoopFamily 客户端离线自检（不启动游戏）：验证百科「正妻 / 妾室」显示补丁能不能装上。
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-coopfamily-client.ps1
#
# 做的事：
#   1) 用客户端那套 .NET Framework 4.7.2 运行时（Windows PowerShell 本身就是）加载
#      游戏程序集 + Coop 的 0Harmony + 本模块的客户端 DLL（netstandard2.0）；
#   2) 反射调 ClientEncyclopediaPatch.TryInstall()；
#   3) 检查 Installed：为 true 说明两组补丁都真挂上了
#        · ClientEncyclopediaPatch：EncyclopediaHeroPageVM.Refresh（家族栏补妾室）
#          + ConversationHelper.GetHeroRelationToHeroTextShort（正妻/妾室称呼）
#        · SpouseSync：配偶文档 doc=spouse 的应用入口（客户端写 _spouse 的唯一路径）；
#          原来的 ClientPolygamyMirror 已整类删除，这里改成断言它**不存在** + 新入口存在
#        · MarryCommand：求婚/抢婚服务端命令（marry.request / marry.seize）与客户端发送入口
#        · FamilyRules 的纯规则（同性/近亲/子女上限）+ SpouseGraph 文档编解码往返
#   4) 反射调 ClientPolygamyPatches.Install()：三条原版对话条件补丁有没有挂上，
#      并把调情台词的选词规则（PickFlirtationLine）四种组合各验一遍——
#      这条纯文案补丁修的是「女玩家 × 女 NPC 却说『你还没有娶妻』」。
#   注：只验证"补丁挂得上 + 纯规则对"，不验证联机行为；行为要在真人客户端联机里看
#       CoopData\CoopFamily.log 的 `[sync] 配偶图应用 rev=...` 行（客户端）
#       与 `[sync] 配偶图发布(stage)` 行（服务端）。
#
# 不启动战役、不改任何文件（日志写到临时目录）。

param(
    [string]$BannerlordRoot = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$ModDll = ''
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrEmpty($ModDll)) {
    $ModDll = Join-Path $repo 'mods\CoopFamily\stage\CoopFamily\bin\Win64_Shipping_Client\CoopFamily.dll'
}
if (-not (Test-Path $ModDll)) {
    throw "CoopFamily.dll not found: $ModDll (run mods\CoopFamily\build.ps1 first)"
}

$gameBin = Join-Path $BannerlordRoot 'bin\Win64_Shipping_Client'
$coopBin = Join-Path $BannerlordRoot 'Modules\Coop\bin\Win64_Shipping_Client'
if (-not (Test-Path (Join-Path $gameBin 'TaleWorlds.CampaignSystem.dll'))) {
    throw "game assemblies not found under $gameBin"
}

$logDir = Join-Path ([System.IO.Path]::GetTempPath()) ('coopfamily-client-selftest-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

# 让模块的日志写进临时目录，别落到 stage / 正式 CoopData
# （CoopBridge.Paths：COOPDATA_DIR 改数据目录，COOPFAMILY_LOG_DIR 改日志目录）
$env:COOPDATA_DIR = $logDir
$env:COOPFAMILY_LOG_DIR = $logDir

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

# 按游戏自己的顺序加载依赖；百科页面 VM 在 ViewModelCollection 里
foreach ($name in @('TaleWorlds.Library', 'TaleWorlds.Core', 'TaleWorlds.ObjectSystem',
                    'TaleWorlds.Localization', 'TaleWorlds.MountAndBlade', 'TaleWorlds.CampaignSystem',
                    'TaleWorlds.CampaignSystem.ViewModelCollection')) {
    [void][System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin ($name + '.dll')))
}

# 真实游戏里 0Harmony 由 Coop 模块加载；这里手工模拟同样的前提
$harmonyPath = Join-Path $coopBin '0Harmony.dll'
if (-not (Test-Path $harmonyPath)) {
    throw "0Harmony not found: $harmonyPath"
}
[void][System.Reflection.Assembly]::LoadFrom($harmonyPath)

$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
Write-Host ("assembly: " + $asm.GetName().Name + " " + $asm.GetName().Version) -ForegroundColor DarkGray

$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
# 日志走中间层 CoopBridge.Log：Init(tag, filePath, debug)；角色前缀 [S]/[C] 由 CoopBridge.Env 自动加
$logType = $asm.GetType('CoopBridge.Log', $true)
$logFile = Join-Path $logDir 'CoopFamily.log'
$logType.GetMethod('Init', $flags).Invoke($null, [object[]]@('CoopFamily', [string]$logFile, $false)) | Out-Null

$encyclopediaType = $asm.GetType('CoopFamily.ClientEncyclopediaPatch', $true)
$encyclopediaType.GetMethod('TryInstall', $flags).Invoke($null, [object[]]@()) | Out-Null
$encyclopediaOk = [bool]$encyclopediaType.GetProperty('Installed', $flags).GetValue($null, $null)

# ── 同步车道（2026-12-01：配偶状态改成「服务端整份文档 + 客户端只应用」）──
# ClientPolygamyMirror（Hero.set_Spouse 镜像 + 2 秒静默 + 回放比对）已整类删除。
# 现在客户端写配偶指针只有一条路：SpouseSync.ApplyDoc → ApplyEntries（裸写 _spouse，
# 不触发 setter 级联）；求婚/抢婚改成服务端命令 MarryCommand。
$mirrorOk = $true
if ($null -ne $asm.GetType('CoopFamily.ClientPolygamyMirror', $false)) {
    $mirrorOk = $false
    Write-Host '  FAIL  ClientPolygamyMirror 还在（客户端会和服务端抢着写配偶指针）' -ForegroundColor Red
}

$spouseSyncOk = $false
$spouseSyncType = $asm.GetType('CoopFamily.SpouseSync', $false)
if ($null -eq $spouseSyncType) {
    Write-Host '  FAIL  CoopFamily.SpouseSync 不存在（客户端没有应用配偶文档的入口）' -ForegroundColor Red
} else {
    $docKeyField = $spouseSyncType.GetField('DocKey', $flags)
    $docKey = if ($null -eq $docKeyField) { '<missing>' } else { [string]$docKeyField.GetRawConstantValue() }
    $hasInstall = ($null -ne $spouseSyncType.GetMethod('Install', $flags))
    $hasPublish = ($null -ne $spouseSyncType.GetMethod('PublishAll', $flags))
    $hasApplyDoc = ($null -ne $spouseSyncType.GetMethod('ApplyDoc', $flags))
    $hasApplyEntries = ($null -ne $spouseSyncType.GetMethod('ApplyEntries', $flags))
    $hasFindHero = ($null -ne $spouseSyncType.GetMethod('FindHero', $flags))
    $spouseSyncOk = ($docKey -eq 'spouse') -and $hasInstall -and $hasPublish -and $hasApplyDoc -and $hasApplyEntries -and $hasFindHero
    Write-Host ("  sync  SpouseSync DocKey=" + $docKey + " Install=" + $hasInstall + " PublishAll=" + $hasPublish +
        " ApplyDoc=" + $hasApplyDoc + " ApplyEntries=" + $hasApplyEntries + " FindHero=" + $hasFindHero) -ForegroundColor DarkGray
}

# 婚姻命令：Kind 名与槽位常量是跨端契约（服务端注册、客户端发，同一份 DLL），
# 拼错一个字符就是"选项点了没反应"，所以把字面值也钉住。
$marryOk = $false
$marryType = $asm.GetType('CoopFamily.MarryCommand', $false)
if ($null -eq $marryType) {
    Write-Host '  FAIL  CoopFamily.MarryCommand 不存在（客户端没法发求婚命令）' -ForegroundColor Red
} else {
    $kinds = @{}
    foreach ($n in @('RequestKind', 'SeizeKind')) {
        $f = $marryType.GetField($n, $flags)
        $kinds[$n] = if ($null -eq $f) { '<missing>' } else { [string]$f.GetRawConstantValue() }
    }
    $slots = @{}
    foreach ($n in @('SlotAuto', 'SlotPrimary', 'SlotConcubine')) {
        $f = $marryType.GetField($n, $flags)
        $slots[$n] = if ($null -eq $f) { -1 } else { [int]$f.GetRawConstantValue() }
    }
    $hasRequest = ($null -ne $marryType.GetMethod('Request', $flags))
    $hasInstall = ($null -ne $marryType.GetMethod('Install', $flags))
    $hasHandle = ($null -ne $marryType.GetMethod('Handle', $flags))
    $marryOk = ($kinds['RequestKind'] -eq 'marry.request') -and ($kinds['SeizeKind'] -eq 'marry.seize') -and
        ($slots['SlotAuto'] -eq 0) -and ($slots['SlotPrimary'] -eq 1) -and ($slots['SlotConcubine'] -eq 2) -and
        $hasRequest -and $hasInstall -and $hasHandle
    Write-Host ("  marry " + $kinds['RequestKind'] + " / " + $kinds['SeizeKind'] + " 槽位=" +
        $slots['SlotAuto'] + "/" + $slots['SlotPrimary'] + "/" + $slots['SlotConcubine'] +
        " Request=" + $hasRequest + " Install=" + $hasInstall + " Handle=" + $hasHandle) -ForegroundColor DarkGray
}

# ── 端别门：directproposal（InstantMarriagePatches）只在服务端安装 ──
# 客户端直接调 MarriageAction.Apply 会被 Coop 吞掉且不发请求，那套补丁在客户端永远跑不到；
# 客户端改走 marry.request 命令。这里按当前 Env 判：
#   客户端 → 必须"没装 + 打了跳过日志"；服务端 → 必须真装上。
$directOk = $false
$directType = $asm.GetType('CoopFamily.InstantMarriagePatches', $false)
if ($null -eq $directType) {
    Write-Host '  FAIL  CoopFamily.InstantMarriagePatches 不存在（服务端的求婚放行没有入口）' -ForegroundColor Red
} else {
    $envType = $asm.GetType('CoopBridge.Env', $false)
    $envIsServer = if ($null -eq $envType) { $false } else { [bool]$envType.GetProperty('IsServer', $flags).GetValue($null, $null) }
    $directType.GetMethod('Install', $flags).Invoke($null, [object[]]@()) | Out-Null
    $directInstalled = [bool]$directType.GetProperty('Installed', $flags).GetValue($null, $null)
    $gateLogged = $true
    if (-not $envIsServer) {
        $gateLogged = (Test-Path $logFile) -and (((Get-Content $logFile -Encoding UTF8) -join [Environment]::NewLine).Contains('仅服务端生效'))
    }
    $directOk = if ($envIsServer) { $directInstalled } else { (-not $directInstalled) -and $gateLogged }
    Write-Host ("  direct isServer=" + $envIsServer + " Installed=" + $directInstalled + " 跳过日志=" + $gateLogged) -ForegroundColor DarkGray
}

# ── 原版对话条件补丁（2026-11-28：多配偶放宽 + 调情台词按"对面性别"选词）──
# 调情那句原版只按**玩家**性别挑（玩家女 → 「大人，我注意到你还没有娶妻」），
# 隐含"对面一定是异性"。我们放行玩家参与的同性配对之后，女玩家 × 女 NPC 会拿到
# 男性视角的求婚词，所以补丁改成按**对面**性别挑原版词条。
# 这里既验补丁挂得上，也验选词规则的四种组合（纯函数，不用进战役）。
$polyPatchesType = $asm.GetType('CoopFamily.ClientPolygamyPatches', $true)
$polyPatchesType.GetMethod('Install', $flags).Invoke($null, [object[]]@()) | Out-Null
$conditionsOk = [bool]$polyPatchesType.GetProperty('Installed', $flags).GetValue($null, $null)

$pickLine = $polyPatchesType.GetMethod('PickFlirtationLine', $flags)
# key = "对面是女:是不是'再给一次机会'" → 期望的本地化词条 id
$expectedLineIds = @{
    'True:False'  = '{=v1hC6Aem}'   # 女士，我是你最热忱的倾慕者。
    'False:False' = '{=bjJs0eeB}'   # 大人，我注意到你还没有娶妻。
    'True:True'   = '{=4iTaEZKg}'   # 我的女士，你能再给我一次证明自己的机会吗？
    'False:True'  = '{=2WnhUBMM}'   # 大人，你能再给我一次证明自己的机会吗？
}
$pickOk = ($null -ne $pickLine)
foreach ($key in $expectedLineIds.Keys) {
    $parts = $key.Split(':')
    $npcFemale = [bool]::Parse($parts[0])
    $anotherChance = [bool]::Parse($parts[1])
    $line = [string]$pickLine.Invoke($null, [object[]]@($npcFemale, $anotherChance))
    $ok = $line.StartsWith($expectedLineIds[$key])
    if (-not $ok) { $pickOk = $false }
    Write-Host ("  flirt 对面女=" + $npcFemale + " 再试=" + $anotherChance + " -> " + $line) -ForegroundColor DarkGray
}

# ── 服务端那两组补丁（双端同一份 DLL，这里顺带验证目标方法真的找得到）──
# 1) PolygamyPatches：Hero.get_Spouse（闸门）+ MarriageAction.Apply（多配偶入口）。
#    必须挂 Apply：Coop 的 RomanceActionPatches 在客户端把 Apply 整个 prefix 掉
#    （ApplyInternal 根本不会执行），挂 ApplyInternal 等于客户端永远不生效。
# 2) FamilyMarriagePatches：原版 DefaultMarriageModel 的六个成员。
$cfgType = $asm.GetType('CoopFamily.Config', $true)
$permissive = $cfgType.GetMethod('CreatePermissiveClientDefaults', $flags).Invoke($null, [object[]]@())
$cfgType.GetField('Current', $flags).SetValue($null, $permissive)

$polygamyType = $asm.GetType('CoopFamily.PolygamyPatches', $true)
$polygamyType.GetMethod('Install', $flags).Invoke($null, [object[]]@()) | Out-Null
$polygamyOk = [bool]$polygamyType.GetProperty('Installed', $flags).GetValue($null, $null)

$marriageType = $asm.GetType('CoopFamily.FamilyMarriagePatches', $true)
$marriageType.GetMethod('Install', $flags).Invoke($null, [object[]]@()) | Out-Null
$marriageOk = [bool]$marriageType.GetProperty('Installed', $flags).GetValue($null, $null)

$logText = if (Test-Path $logFile) { (Get-Content $logFile -Encoding UTF8) -join [Environment]::NewLine } else { '' }
$applyPatched = $logText.Contains('patch OK: MarriageAction.Apply')
$applyInternalLeft = $logText.Contains('MarriageAction.ApplyInternal')
$marriagePatched = ([regex]::Matches($logText, '\[marriage\] patch OK: DefaultMarriageModel\.')).Count
if (-not $applyPatched) { $polygamyOk = $false }
if ($applyInternalLeft) { $polygamyOk = $false }   # 不能再回到 ApplyInternal（客户端被 Coop 拦在 Apply）
if ($marriagePatched -ne 6) { $marriageOk = $false }
Write-Host ("  patch MarriageAction.Apply=" + $applyPatched + " 还挂 ApplyInternal=" + $applyInternalLeft +
    " DefaultMarriageModel 命中=" + $marriagePatched + "/6") -ForegroundColor DarkGray

# ── 生育概率上的天赋倍率（2026-11-28：自定义概率把「儿孙满堂」吞掉了）──
# 原版 DefaultPerks.Charm.Virile（中文「儿孙满堂」）是 +30%，父母任一方有都算，加在最终概率上。
# 以前 enableCustomPregnancy=true 时直接 return percent/100，天赋完全没生效；
# 现在自定义档位也要过 VirileMultiplier。这里验纯函数：无天赋 1.0，任一有 1.3。
$pregType = $asm.GetType('CoopFamily.FamilyPregnancyModel', $true)
$virile = $pregType.GetMethod('VirileMultiplier', $flags)
$virileOk = ($null -ne $virile)
if ($virileOk) {
    $m00 = [float]$virile.Invoke($null, [object[]]@($false, $false))
    $m10 = [float]$virile.Invoke($null, [object[]]@($true, $false))
    $m01 = [float]$virile.Invoke($null, [object[]]@($false, $true))
    $m11 = [float]$virile.Invoke($null, [object[]]@($true, $true))
    $virileOk = ([math]::Abs($m00 - 1.0) -lt 0.001) -and
                ([math]::Abs($m10 - 1.3) -lt 0.05) -and
                ([math]::Abs($m01 - 1.3) -lt 0.05) -and
                ([math]::Abs($m11 - 1.3) -lt 0.05)
    Write-Host ("  virile 无天赋=" + $m00 + " 母有=" + $m10 + " 父有=" + $m01 + " 双方有=" + $m11) -ForegroundColor DarkGray
}

# ── 规则纯逻辑（2026-12-01：婚姻判定全部搬到服务端，这里验不依赖战役的那几段）──
# FamilyRules.CheckXxx 只吃基元类型、不碰 TaleWorlds，所以能离线验；
# 服务端 EvaluateMarriageRequest 按顺序调它们，失败回执里的中文原因就是这些字符串。
# 返回 null = 通过，非空 = 玩家能看懂的原因。
$rulesOk = $false
$rulesType = $asm.GetType('CoopFamily.FamilyRules', $false)
if ($null -eq $rulesType) {
    Write-Host '  FAIL  CoopFamily.FamilyRules 不存在（服务端判定没有入口）' -ForegroundColor Red
} else {
    $sameGender = $rulesType.GetMethod('CheckSameGender', $flags)
    $relatedRule = $rulesType.GetMethod('CheckRelated', $flags)
    $childLimit = $rulesType.GetMethod('CheckChildLimit', $flags)
    $rulesOk = ($null -ne $sameGender) -and ($null -ne $relatedRule) -and ($null -ne $childLimit)
    if (-not $rulesOk) {
        Write-Host '  FAIL  CheckSameGender / CheckRelated / CheckChildLimit 缺方法' -ForegroundColor Red
    } else {
        # 同性：allow=? involvesPlayer=? —— 只对"玩家参与且配置允许"放行
        $ruleCases = @(
            @{ m = $sameGender;  args = @($false, $false, $true);  pass = $true;  label = '异性' },
            @{ m = $sameGender;  args = @($true,  $true,  $true);  pass = $true;  label = '同性+允许+玩家参与' },
            @{ m = $sameGender;  args = @($true,  $false, $true);  pass = $false; label = '同性+未开启' },
            @{ m = $sameGender;  args = @($true,  $true,  $false); pass = $false; label = '同性+允许+无玩家' },
            @{ m = $relatedRule; args = @($false, $false);         pass = $true;  label = '非近亲' },
            @{ m = $relatedRule; args = @($true,  $true);          pass = $true;  label = '近亲+允许' },
            @{ m = $relatedRule; args = @($true,  $false);         pass = $false; label = '近亲+未开启' },
            @{ m = $childLimit;  args = @(3, 30);                  pass = $true;  label = '子女 3/30' },
            @{ m = $childLimit;  args = @(30, 30);                 pass = $false; label = '子女 30/30 到顶' },
            @{ m = $childLimit;  args = @(0, 0);                   pass = $false; label = '子女上限 0' }
        )
        foreach ($c in $ruleCases) {
            $verdict = $c.m.Invoke($null, [object[]]$c.args)
            $isPass = ($null -eq $verdict)
            if ($isPass -ne $c.pass) { $rulesOk = $false }
            $shown = if ($isPass) { 'pass(null)' } else { 'reject(' + $verdict + ')' }
            Write-Host ("  rule  " + $c.label + " -> " + $shown) -ForegroundColor DarkGray
        }
    }
}

# ── 配偶文档编解码往返（整图单 key 的 payload：条数 + 每条 [英雄, 正妻, 妾室列表, 已故列表]）──
# 全是字符串处理，不碰战役对象；中文 id / 空列表 / 多妻都要能原样回来。
$graphOk = $false
$graphType = $asm.GetType('CoopFamily.SpouseGraph', $false)
if ($null -eq $graphType) {
    Write-Host '  FAIL  CoopFamily.SpouseGraph 不存在（配偶文档没有编解码）' -ForegroundColor Red
} else {
    $roundTrip = $graphType.GetMethod('RoundTripCheck', $flags)
    if ($null -eq $roundTrip) {
        Write-Host '  FAIL  SpouseGraph.RoundTripCheck 不存在' -ForegroundColor Red
    } else {
        $graphOk = $true
        $graphCases = @(
            @{ hero = 'hero_player'; primary = 'hero_wife1'; conc = @('hero_wife2', 'hero_wife3'); ex = @('hero_dead1'); label = '一正妻+两妾+一已故' },
            @{ hero = 'hero_lonely'; primary = '';           conc = @();                       ex = @();             label = '无配偶边' },
            @{ hero = '英雄_中文';   primary = '妻子_一';     conc = @('妾室_二');              ex = @();             label = '中文 id' }
        )
        foreach ($c in $graphCases) {
            $args = [object[]]@([string]$c.hero, [string]$c.primary, [string[]]$c.conc, [string[]]$c.ex, [string]$null)
            $ok = [bool]$roundTrip.Invoke($null, $args)
            $detail = [string]$args[4]
            if (-not $ok) { $graphOk = $false }
            Write-Host ("  graph " + $c.label + " -> " + $ok + "  " + $detail) -ForegroundColor DarkGray
        }
    }
}

# ── 对话层契约（2026-11-27：对话搬到 LivingCharacters，本模组只留机制）──
# 这里验两件事：
#   1) CoopFamily.DialogueApi 的形状没变（ApiVersion=1、四个方法、Describe 能跑）；
#   2) LivingCharacters 的反射桥**真的能认出来**（两边一起装才有的功能，最容易悄悄坏）。
$dialogueOk = $false
$bridgeOk = $false
$apiType = $asm.GetType('CoopFamily.DialogueApi', $false)
if ($null -eq $apiType) {
    Write-Host '  FAIL  CoopFamily.DialogueApi 不存在（对话层的机制入口丢了）' -ForegroundColor Red
} else {
    $versionField = $apiType.GetField('ApiVersion', $flags)
    $version = if ($null -eq $versionField) { -1 } else { [int]$versionField.GetRawConstantValue() }
    $missing = @()
    foreach ($m in @('LocalPlayer', 'CanOffer', 'BlockReason', 'StartBarter', 'Describe')) {
        if ($null -eq $apiType.GetMethod($m, $flags)) { $missing += $m }
    }
    $twoHeroArgs = New-Object 'object[]' 2
    $canOfferNull = [bool]$apiType.GetMethod('CanOffer', $flags).Invoke($null, $twoHeroArgs)
    $describe = [string]$apiType.GetMethod('Describe', $flags).Invoke($null, [object[]]@())
    $dialogueOk = ($version -eq 1) -and ($missing.Count -eq 0) -and ($null -ne $describe) -and (-not $canOfferNull)
    Write-Host ("  api  DialogueApi v" + $version + " 方法缺=" + ($missing -join ',') + "；CanOffer(null,null)=" + $canOfferNull) -ForegroundColor DarkGray
    Write-Host ("  api  " + $describe) -ForegroundColor DarkGray

    # 跨模组：把 LivingCharacters 客户端 DLL 也加载进来，看桥能不能接上
    $lcDll = Join-Path $repo 'mods\LivingCharacters\stage\LivingCharacters\bin\Win64_Shipping_Client\LivingCharacters.dll'
    if (-not (Test-Path $lcDll)) {
        Write-Host ("  FAIL  找不到 LivingCharacters.dll（先跑 mods\LivingCharacters\build.ps1）：" + $lcDll) -ForegroundColor Red
    } else {
        $lcAsm = [System.Reflection.Assembly]::LoadFrom($lcDll)
        # 日志同样走中间层 CoopBridge.Log（源码级编进每个模组，所以类型在各自的程序集里）
        $lcLogType = $lcAsm.GetType('CoopBridge.Log', $true)
        $lcLogType.GetMethod('Init', $flags).Invoke($null, [object[]]@('LivingCharacters', [string](Join-Path $logDir 'LivingCharacters.log'), $false)) | Out-Null

        $bridgeType = $lcAsm.GetType('LivingCharacters.CoopFamilyBridge', $true)
        $bridgeOk = [bool]$bridgeType.GetProperty('Available', $flags).GetValue($null, $null)
        $bridgeArgs = New-Object 'object[]' 2
        $bridgeCanOffer = [bool]$bridgeType.GetMethod('CanOffer', $flags).Invoke($null, $bridgeArgs)
        Write-Host ("  bridge Available=" + $bridgeOk + " CanOffer(null,null)=" + $bridgeCanOffer) -ForegroundColor DarkGray
        if ($bridgeCanOffer) { $bridgeOk = $false }

        # 统一标记必须插在 `{=!}` 后面（否则前半段会被当成待查的本地化词条）
        $dialogueType = $lcAsm.GetType('CoopDialogue.Dialogue', $true)
        $marker = [string]$dialogueType.GetField('Marker', $flags).GetValue($null)
        $markedSample = [string]$dialogueType.GetMethod('Marked', $flags).Invoke(
            $null, [object[]]@('{=!}测试台词'))
        $markerOk = ($markedSample -eq ('{=!}' + $marker + '测试台词'))
        Write-Host ("  marker=「" + $marker + "」 Marked({=!}测试台词)=" + $markedSample) -ForegroundColor DarkGray
        if (-not $markerOk) { $bridgeOk = $false }

        # 统一入口真的注册上了东西，而且那一条是「可置灰」的（Block 委托非空）
        $entryType = $lcAsm.GetType('LivingCharacters.DialogueEntry', $true)
        $entryType.GetMethod('RegisterAll', $flags).Invoke($null, [object[]]@()) | Out-Null
        $definitions = $dialogueType.GetProperty('Definitions', $flags).GetValue($null, $null)
        $count = 0
        $blockWired = $false
        $textHasMarker = $false
        foreach ($d in $definitions) {
            $count++
            if ($null -ne $d.Block) { $blockWired = $true }
            if ($d.PlayerText -like ('*' + $marker + '*')) { $textHasMarker = $true }
            Write-Host ("  def  " + $dialogueType.GetMethod('FullId', $flags).Invoke($null, [object[]]@($d)) +
                " anchors=" + $d.Anchors.Count + " block=" + ($null -ne $d.Block) +
                " text=" + $d.PlayerText) -ForegroundColor DarkGray
        }
        $entryOk = ($count -eq 1) -and $blockWired -and $textHasMarker
        Write-Host ("  entry 定义数=" + $count + " 有置灰委托=" + $blockWired + " 台词带标记=" + $textHasMarker) -ForegroundColor DarkGray
        if (-not $entryOk) { $bridgeOk = $false }
    }
}

Write-Host ''
if ($encyclopediaOk) { Write-Host 'PASS: 百科多配偶显示补丁已安装（家族栏 + 正妻/妾室称呼）' -ForegroundColor Green }
else { Write-Host 'FAIL: 百科补丁没装上（看下面的日志）' -ForegroundColor Red }
if ($mirrorOk) { Write-Host 'PASS: ClientPolygamyMirror 已删除（客户端不再和服务端抢着写配偶指针）' -ForegroundColor Green }
else { Write-Host 'FAIL: ClientPolygamyMirror 还在（双权威会互相覆盖）' -ForegroundColor Red }
if ($spouseSyncOk) { Write-Host 'PASS: 配偶文档入口完整（doc=spouse：Install / PublishAll / ApplyDoc / ApplyEntries）' -ForegroundColor Green }
else { Write-Host 'FAIL: SpouseSync 入口不全（客户端应用不了服务端的配偶图）' -ForegroundColor Red }
if ($marryOk) { Write-Host 'PASS: 婚姻命令就绪（marry.request / marry.seize + 槽位 0/1/2）' -ForegroundColor Green }
else { Write-Host 'FAIL: 婚姻命令缺失或 Kind 名不一致（求婚点了没反应）' -ForegroundColor Red }
if ($directOk) { Write-Host 'PASS: directproposal 端别门正确（只有服务端装，客户端走命令）' -ForegroundColor Green }
else { Write-Host 'FAIL: directproposal 端别门不对（客户端会白装一套跑不到的补丁 / 服务端反而没装）' -ForegroundColor Red }
if ($rulesOk) { Write-Host 'PASS: 婚姻规则纯逻辑正确（同性 / 近亲 / 子女上限各档）' -ForegroundColor Green }
else { Write-Host 'FAIL: 婚姻规则纯逻辑不对（服务端会放行不该放行的婚事）' -ForegroundColor Red }
if ($graphOk) { Write-Host 'PASS: 配偶文档编解码往返一致（含中文 id / 空边 / 多妻）' -ForegroundColor Green }
else { Write-Host 'FAIL: 配偶文档编解码往返不一致（客户端会落错指针）' -ForegroundColor Red }
if ($conditionsOk) { Write-Host 'PASS: 原版对话条件补丁已安装（未婚放宽 ×2 + 调情台词按对面性别）' -ForegroundColor Green }
else { Write-Host 'FAIL: 原版对话条件补丁没装上（同性求婚台词会退回原版男性视角）' -ForegroundColor Red }
if ($polygamyOk) { Write-Host 'PASS: 多配偶补丁已安装（Hero.get_Spouse 闸门 + MarriageAction.Apply，没有挂 ApplyInternal）' -ForegroundColor Green }
else { Write-Host 'FAIL: 多配偶补丁没挂对（结婚入口挂错方法 = 客户端永远不生效）' -ForegroundColor Red }
if ($marriageOk) { Write-Host 'PASS: 婚姻规则补丁已安装（DefaultMarriageModel 六个成员，玩家↔玩家仍由 Coop 接管）' -ForegroundColor Green }
else { Write-Host 'FAIL: 婚姻规则补丁没装全（少挂的方法会退回原版规则）' -ForegroundColor Red }
if ($pickOk) { Write-Host 'PASS: 调情台词选词规则四种组合全对（同性：女女用「女士…」、男男用「大人…娶妻」）' -ForegroundColor Green }
else { Write-Host 'FAIL: 调情台词选词规则不对（同性配对会拿到错性别的台词）' -ForegroundColor Red }
if ($virileOk) { Write-Host 'PASS: 「儿孙满堂」倍率正确（父母任一方有 → ×1.3，自定义概率档位也会叠）' -ForegroundColor Green }
else { Write-Host 'FAIL: 「儿孙满堂」倍率不对（自定义生育概率会吞掉这个天赋）' -ForegroundColor Red }
if ($dialogueOk) { Write-Host 'PASS: DialogueApi 契约 v1 完整（LocalPlayer/CanOffer/BlockReason/StartBarter）' -ForegroundColor Green }
else { Write-Host 'FAIL: DialogueApi 契约不完整（对话层会静默少一条求婚）' -ForegroundColor Red }
if ($bridgeOk) { Write-Host 'PASS: LivingCharacters 的反射桥已接上 CoopFamily.DialogueApi' -ForegroundColor Green }
else { Write-Host 'FAIL: 反射桥没接上（LivingCharacters 侧不会出现提亲选项）' -ForegroundColor Red }

$logFile = Join-Path $logDir 'CoopFamily.log'
if (Test-Path $logFile) {
    Write-Host '== CoopFamily.log ==' -ForegroundColor Cyan
    Get-Content $logFile -Encoding UTF8
}

$lcLogFile = Join-Path $logDir 'LivingCharacters.log'
if (Test-Path $lcLogFile) {
    Write-Host '== LivingCharacters.log（对话层）==' -ForegroundColor Cyan
    Get-Content $lcLogFile -Encoding UTF8
}

if (-not ($encyclopediaOk -and $mirrorOk -and $spouseSyncOk -and $marryOk -and $directOk -and $rulesOk -and $graphOk -and
          $conditionsOk -and $pickOk -and $virileOk -and $dialogueOk -and $bridgeOk -and $polygamyOk -and $marriageOk)) { exit 1 }
exit 0