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
#        · ClientPolygamyMirror：Hero.set_Spouse（把 Coop 同步来的换配偶消息
#          落定成「第一个是正妻、后面是妾室」）
#   4) 反射调 ClientPolygamyPatches.Install()：三条原版对话条件补丁有没有挂上，
#      并把调情台词的选词规则（PickFlirtationLine）四种组合各验一遍——
#      这条纯文案补丁修的是「女玩家 × 女 NPC 却说『你还没有娶妻』」。
#   注：只验证"补丁挂得上 + 选词规则对"，不验证行为；行为要在真人客户端联机里看
#       CoopData\CoopFamily.log 的 `[ui] spouse mirror applied` 行。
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

$mirrorType = $asm.GetType('CoopFamily.ClientPolygamyMirror', $true)
$mirrorType.GetMethod('TryInstall', $flags).Invoke($null, [object[]]@()) | Out-Null
$mirrorOk = [bool]$mirrorType.GetProperty('Installed', $flags).GetValue($null, $null)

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
if ($mirrorOk) { Write-Host 'PASS: 客户端多配偶镜像已安装（Hero.set_Spouse）' -ForegroundColor Green }
else { Write-Host 'FAIL: 多配偶镜像没装上（看下面的日志）' -ForegroundColor Red }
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

if (-not ($encyclopediaOk -and $mirrorOk -and $conditionsOk -and $pickOk -and $virileOk -and $dialogueOk -and $bridgeOk -and $polygamyOk -and $marriageOk)) { exit 1 }
exit 0