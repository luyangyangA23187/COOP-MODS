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

$env:COOPDATA_DIR = $logDir
# 自检断言在日志里找补丁行，显式把等级开到 debug（分发包默认 Error）。
$env:COOP_MOD_LOG = 'debug'
$env:COOPFAMILY_LOG_DIR = $logDir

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

foreach ($name in @('TaleWorlds.Library', 'TaleWorlds.Core', 'TaleWorlds.ObjectSystem',
                    'TaleWorlds.Localization', 'TaleWorlds.MountAndBlade', 'TaleWorlds.CampaignSystem',
                    'TaleWorlds.CampaignSystem.ViewModelCollection')) {
    [void][System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin ($name + '.dll')))
}

$harmonyPath = Join-Path $coopBin '0Harmony.dll'
if (-not (Test-Path $harmonyPath)) {
    throw "0Harmony not found: $harmonyPath"
}
[void][System.Reflection.Assembly]::LoadFrom($harmonyPath)

$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
Write-Host ("assembly: " + $asm.GetName().Name + " " + $asm.GetName().Version) -ForegroundColor DarkGray

$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$logType = $asm.GetType('CoopBridge.Log', $true)
$logFile = Join-Path $logDir 'CoopFamily.log'
$logType.GetMethod('Init', $flags).Invoke($null, [object[]]@('CoopFamily', [string]$logFile, $false)) | Out-Null

$encyclopediaType = $asm.GetType('CoopFamily.ClientEncyclopediaPatch', $true)
$encyclopediaType.GetMethod('TryInstall', $flags).Invoke($null, [object[]]@()) | Out-Null
$encyclopediaOk = [bool]$encyclopediaType.GetProperty('Installed', $flags).GetValue($null, $null)

# 客户端只能经 SpouseSync.ApplyEntries 裸写 _spouse；ClientPolygamyMirror 会与服务端争写，必须不存在。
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

    # 不启动战役也直接验证 handler 结果：合法空图等待 Campaign，损坏图永久拒绝。
    $campaignType = [TaleWorlds.CampaignSystem.Campaign]
    $campaignCurrent = $campaignType.GetProperty('Current', $flags)
    $oldCampaign = $campaignCurrent.GetValue($null, $null)
    try {
        $campaignCurrent.SetValue($null, $null, $null)
        $docType = $asm.GetType('CoopBridge.Sync.SyncDoc', $true)
        $readerType = $asm.GetType('CoopBridge.Sync.SyncReader', $true)
        $newDoc = {
            param($payload)
            $doc = [Activator]::CreateInstance($docType, $true)
            $doc.Key = 'spouse'
            $doc.Rev = 1
            $doc.Payload = $payload
            $doc.Body = $readerType.GetMethod('Parse', $flags).Invoke($null, @($payload))
            return $doc
        }
        $applyDoc = $spouseSyncType.GetMethod('ApplyDoc', $flags)
        # 编码是「长度:值」，条数 0 要写成 1:0；'0:' 是空串，解码成 -1 会被当成损坏图。
        $deferred = $applyDoc.Invoke($null, @((& $newDoc '1:0')))
        $rejected = $applyDoc.Invoke($null, @((& $newDoc '1:x')))
        $spouseSyncOk = $spouseSyncOk -and $deferred.ToString() -eq 'Deferred' -and $rejected.ToString() -eq 'Rejected'
        Write-Host ("  sync  空图无 Campaign=" + $deferred + "，损坏图=" + $rejected) -ForegroundColor DarkGray
    } finally {
        $campaignCurrent.SetValue($null, $oldCampaign, $null)
    }
}

# Kind 与槽位字面量是跨端契约，拼错会静默失效。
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

# Coop 客户端会吞掉 MarriageAction.Apply 且不发请求；客户端不得安装，服务端必须安装对应补丁。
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

# 只走 LC 对话入口：原版求婚条件补丁已删除，只保留聘礼价格归零（barter「同意」按钮）。
$legacyPoly = $asm.GetType('CoopFamily.ClientPolygamyPatches', $false)
$conditionsOk = ($null -eq $legacyPoly)

$barterType = $asm.GetType('CoopFamily.MarriageBarterPricePatch', $false)
$pickOk = ($null -ne $barterType)
if ($pickOk) {
    $barterType.GetMethod('Install', $flags).Invoke($null, [object[]]@()) | Out-Null
    $pickOk = [bool]$barterType.GetProperty('Installed', $flags).GetValue($null, $null)
}

# 必须挂 MarriageAction.Apply；Coop 客户端 prefix 会跳过 ApplyInternal。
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
if ($applyInternalLeft) { $polygamyOk = $false }
if ($marriagePatched -ne 6) { $marriageOk = $false }
Write-Host ("  patch MarriageAction.Apply=" + $applyPatched + " 还挂 ApplyInternal=" + $applyInternalLeft +
    " DefaultMarriageModel 命中=" + $marriagePatched + "/6") -ForegroundColor DarkGray

# 原版 Virile 为 +30%，父母任一方生效且加在最终概率；自定义档位不得吞掉。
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

$rulesOk = $false
$rulesType = $asm.GetType('CoopFamily.FamilyRules', $false)
if ($null -eq $rulesType) {
    Write-Host '  FAIL  CoopFamily.FamilyRules 不存在（服务端判定没有入口）' -ForegroundColor Red
} else {
    $sameGender = $rulesType.GetMethod('CheckSameGender', $flags)
    $relatedRule = $rulesType.GetMethod('CheckRelated', $flags)
    $childLimit = $rulesType.GetMethod('CheckChildLimit', $flags)
    $perHeroLimit = $rulesType.GetMethod('CheckPerHeroChildLimit', $flags)
    $rulesOk = ($null -ne $sameGender) -and ($null -ne $relatedRule) -and ($null -ne $childLimit) -and ($null -ne $perHeroLimit)
    if (-not $rulesOk) {
        Write-Host '  FAIL  CheckSameGender / CheckRelated / CheckChildLimit / CheckPerHeroChildLimit 缺方法' -ForegroundColor Red
    } else {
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
            @{ m = $childLimit;  args = @(0, 0);                   pass = $false; label = '子女上限 0' },
            @{ m = $perHeroLimit; args = @(2, 2, 3);               pass = $true;  label = '父母各 2 个 / 单人上限 3' },
            @{ m = $perHeroLimit; args = @(3, 1, 3);               pass = $false; label = '母亲 3 个到顶' },
            @{ m = $perHeroLimit; args = @(1, 3, 3);               pass = $false; label = '父亲 3 个到顶（一夫多妻）' },
            @{ m = $perHeroLimit; args = @(9, 9, 0);               pass = $true;  label = '单人上限 0 = 关闭' }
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

$reviewFixesOk = $true
$heroType = [TaleWorlds.CampaignSystem.Hero]
$alreadyMarried = if ($null -eq $rulesType) { $null } else { $rulesType.GetMethod('AreAlreadyMarried', $flags) }
if ($null -eq $alreadyMarried) {
    $reviewFixesOk = $false
    Write-Host '  FAIL  FamilyRules.AreAlreadyMarried 不存在' -ForegroundColor Red
} else {
    $a = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($heroType)
    $b = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($heroType)
    $spouseField = $heroType.GetField('_spouse', [System.Reflection.BindingFlags]'Instance,NonPublic')
    $spouseField.SetValue($a, $b)
    $oneWay = [bool]$alreadyMarried.Invoke($null, [object[]]@($a, $b))
    $reverse = [bool]$alreadyMarried.Invoke($null, [object[]]@($b, $a))
    $spouseField.SetValue($a, $null)
    $cleared = [bool]$alreadyMarried.Invoke($null, [object[]]@($a, $b))
    if (-not ($oneWay -and $reverse -and (-not $cleared))) { $reviewFixesOk = $false }
    Write-Host ("  已有配偶：单向=" + $oneWay + " 反向查询=" + $reverse + " 清边后=" + $cleared) -ForegroundColor DarkGray

    $cfgType = $asm.GetType('CoopFamily.Config', $true)
    $currentField = $cfgType.GetField('Current', $flags)
    $oldCfg = $currentField.GetValue($null)
    try {
        $cfg = [Activator]::CreateInstance($cfgType, $true)
        $cfg.EnableDirectProposal = $false
        $currentField.SetValue($null, $cfg)
        $evaluate = $rulesType.GetMethod('EvaluateMarriageRequest', $flags)
        $evalArgs = [object[]]@($null, $null, 0, $false, $false)
        $reason = [string]$evaluate.Invoke($null, $evalArgs)
        if ($reason -notlike '*未开启直接求婚*') { $reviewFixesOk = $false }
        Write-Host ("  服务端 enableDirectProposal=false -> " + $reason) -ForegroundColor DarkGray
    } finally {
        $currentField.SetValue($null, $oldCfg)
    }
}

if ($null -ne $marryType) {
    $goldForOffer = $marryType.GetMethod('GoldRequiredForOffer', $flags)
    if ($null -eq $goldForOffer) {
        $reviewFixesOk = $false
    } else {
        $goldCases = @(
            @{ input = 0; expected = 0 }, @{ input = 125; expected = 0 },
            @{ input = -125; expected = 125 },
            @{ input = [int]::MinValue; expected = [int]::MaxValue })
        foreach ($c in $goldCases) {
            $actual = [int]$goldForOffer.Invoke($null, [object[]]@($c.input))
            if ($actual -ne $c.expected) { $reviewFixesOk = $false }
        }
        Write-Host '  聘礼：正/零 offer=0，负 offer 取绝对值，int.MinValue 安全封顶' -ForegroundColor DarkGray
    }
}

if ($null -ne $graphType) {
    $sizeValid = $graphType.GetMethod('IsSnapshotSizeValid', $flags)
    $trySnapshot = $graphType.GetMethod('TrySnapshot', $flags)
    if ($null -eq $sizeValid -or $null -eq $trySnapshot) {
        $reviewFixesOk = $false
    } else {
        foreach ($c in @(@(-1, $false), @(0, $true), @(5000, $true), @(5001, $false))) {
            $actual = [bool]$sizeValid.Invoke($null, [object[]]@($c[0]))
            if ($actual -ne $c[1]) { $reviewFixesOk = $false }
        }
        $snapshotArgs = [object[]]@($null)
        $snapshotOk = [bool]$trySnapshot.Invoke($null, $snapshotArgs)
        $emptySnapshot = $snapshotOk -and $null -ne $snapshotArgs[0] -and $snapshotArgs[0].Count -eq 0
        if (-not $emptySnapshot) { $reviewFixesOk = $false }
        Write-Host ("  快照：5000 接受/5001 拒绝；无 Campaign 返回完整空图=" + $emptySnapshot) -ForegroundColor DarkGray
    }
}

$polygamyType = $asm.GetType('CoopFamily.Polygamy', $true)
$removeEx = $polygamyType.GetMethod('RemoveExSpouse', $flags)
if ($null -eq $removeEx) {
    $reviewFixesOk = $false
} else {
    $hero = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($heroType)
    $ex = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($heroType)
    $exField = $heroType.GetField('_exSpouses', [System.Reflection.BindingFlags]'Instance,NonPublic')
    $listOpen = [System.AppDomain]::CurrentDomain.GetAssemblies() | ForEach-Object { $_.GetType('TaleWorlds.Library.MBList`1', $false) } | Where-Object { $null -ne $_ } | Select-Object -First 1
    $listType = $listOpen.MakeGenericType($heroType)
    $list = [Activator]::CreateInstance($listType)
    $exField.SetValue($hero, $list)
    $polygamyType.GetMethod('AddExSpouse', $flags).Invoke($null, [object[]]@($hero, $ex)) | Out-Null
    [void]$list.Add($ex) # Remove 必须清除所有重复前任。
    $removed = [bool]$removeEx.Invoke($null, [object[]]@($hero, $ex))
    if (-not $removed -or $list.Count -ne 0) { $reviewFixesOk = $false }
    Write-Host ("  ExSpouses 删除 helper：removed=" + $removed + " remaining=" + $list.Count) -ForegroundColor DarkGray
}

$selectPregnancy = $pregType.GetMethod('SelectPregnancyDuration', $flags)
if ($null -eq $selectPregnancy) {
    $reviewFixesOk = $false
} else {
    $baseFast = [float]$selectPregnancy.Invoke($null, [object[]]@($false, [float]90, [float]18))
    $custom = [float]$selectPregnancy.Invoke($null, [object[]]@($true, [float]90, [float]18))
    if ($baseFast -ne 18 -or $custom -ne 90) { $reviewFixesOk = $false }
    Write-Host ("  孕期：默认保留 base Fast=" + $baseFast + "；自定义=" + $custom) -ForegroundColor DarkGray
}

$syncRaw = [System.IO.File]::ReadAllText((Join-Path $repo 'mods\CoopFamily\SpouseSync.cs'))
$graphRaw = [System.IO.File]::ReadAllText((Join-Path $repo 'mods\CoopFamily\SpouseGraph.cs'))
$marryRaw = [System.IO.File]::ReadAllText((Join-Path $repo 'mods\CoopFamily\MarryCommand.cs'))
$polyPatchRaw = [System.IO.File]::ReadAllText((Join-Path $repo 'mods\CoopFamily\PolygamyPatches.cs'))
$sourceContracts = $syncRaw.Contains('return SyncDocResult.Deferred;') -and $syncRaw.Contains('return SyncDocResult.Rejected;') `
    -and (-not $syncRaw.Contains('_pendingRev')) -and (-not $syncRaw.Contains('_retryIn')) `
    -and $syncRaw.Contains('Polygamy.RemoveExSpouse(hero, exHero)') -and $syncRaw.Contains('Hero.AllAliveHeroes') `
    -and $graphRaw.Contains('entries = null;') -and $marryRaw.Contains('int gold = CalculateRequiredGold(actor, target);') `
    -and $marryRaw.Contains('new MarriageBarterable') -and $polyPatchRaw.Contains('if (!MarryCommand.IsApplyingCommand)') `
    -and [regex]::Matches($polyPatchRaw, 'PublishMarriage\("(?:afterMarriage|marriage-no-anchor|marriage-player-player)"\)').Count -eq 3
if (-not $sourceContracts) { $reviewFixesOk = $false }
Write-Host ("  接线契约：内核 Deferred + Ex 对账 + 原子快照 + 服务端聘礼 + 单次发布=" + $sourceContracts) -ForegroundColor DarkGray

# DialogueApi 与 LivingCharacters 反射桥是跨模组契约，签名漂移会静默断开。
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

    $lcDll = Join-Path $repo 'mods\LivingCharacters\stage\LivingCharacters\bin\Win64_Shipping_Client\LivingCharacters.dll'
    if (-not (Test-Path $lcDll)) {
        Write-Host ("  FAIL  找不到 LivingCharacters.dll（先跑 mods\LivingCharacters\build.ps1）：" + $lcDll) -ForegroundColor Red
    } else {
        $lcAsm = [System.Reflection.Assembly]::LoadFrom($lcDll)
        $lcLogType = $lcAsm.GetType('CoopBridge.Log', $true)
        $lcLogType.GetMethod('Init', $flags).Invoke($null, [object[]]@('LivingCharacters', [string](Join-Path $logDir 'LivingCharacters.log'), $false)) | Out-Null

        $bridgeType = $lcAsm.GetType('LivingCharacters.CoopFamilyBridge', $true)
        $bridgeOk = [bool]$bridgeType.GetProperty('Available', $flags).GetValue($null, $null)
        $bridgeArgs = New-Object 'object[]' 2
        $bridgeCanOffer = [bool]$bridgeType.GetMethod('CanOffer', $flags).Invoke($null, $bridgeArgs)
        Write-Host ("  bridge Available=" + $bridgeOk + " CanOffer(null,null)=" + $bridgeCanOffer) -ForegroundColor DarkGray
        if ($bridgeCanOffer) { $bridgeOk = $false }

        # 求婚/送礼入口必须挂进 LC 对话菜单；Block/When 委托非空，优先级高于返回行，台词不带菱形前缀。
        $dialogueType = $lcAsm.GetType('CoopDialogue.Dialogue', $true)
        $entryType = $lcAsm.GetType('LivingCharacters.DialogueEntry', $true)
        $entryType.GetMethod('RegisterAll', $flags).Invoke($null, [object[]]@()) | Out-Null
        $menus = $dialogueType.GetProperty('Menus', $flags).GetValue($null, $null)
        $talkMenu = $null
        foreach ($m in $menus) {
            if ($m.Id -eq 'talk') { $talkMenu = $m }
        }
        $marriageWired = $false
        $giftWired = $false
        $priorityOk = $true
        $diamondFree = $true
        if ($null -ne $talkMenu) {
            if ($talkMenu.EntryText -like '*◆*') { $diamondFree = $false }
            $startNode = $talkMenu.FindNode('start')
            if ($null -ne $startNode) {
                foreach ($o in $startNode.Options) {
                    if ($o.Priority -le $startNode.BackPriority) { $priorityOk = $false }
                    if ($null -ne $o.Text -and $o.Text -like '*◆*') { $diamondFree = $false }
                    if ($o.Text -like '*结为夫妻*') {
                        $marriageWired = ($null -ne $o.Block) -and ($null -ne $o.When)
                    }
                    if ($o.Text -like '*薄礼*') {
                        $giftWired = ($null -ne $o.Block)
                    }
                }
            }
        }
        $entryOk = ($null -ne $talkMenu) -and $marriageWired -and $giftWired -and $priorityOk -and $diamondFree
        Write-Host ("  talk 菜单=" + ($null -ne $talkMenu) + " 求婚=" + $marriageWired + " 送礼=" + $giftWired +
            " 优先级>返回=" + $priorityOk + " 无菱形=" + $diamondFree) -ForegroundColor DarkGray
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
if ($rulesOk) { Write-Host 'PASS: 婚姻规则纯逻辑正确（同性 / 近亲 / 家族与单人子女上限各档）' -ForegroundColor Green }
else { Write-Host 'FAIL: 婚姻规则纯逻辑不对（服务端会放行不该放行的婚事）' -ForegroundColor Red }
if ($graphOk) { Write-Host 'PASS: 配偶文档编解码往返一致（含中文 id / 空边 / 多妻）' -ForegroundColor Green }
else { Write-Host 'FAIL: 配偶文档编解码往返不一致（客户端会落错指针）' -ForegroundColor Red }
if ($conditionsOk) { Write-Host 'PASS: 原版求婚条件补丁已移除（只走 LC 对话入口）' -ForegroundColor Green }
else { Write-Host 'FAIL: 原版对话条件补丁没装上（同性求婚台词会退回原版男性视角）' -ForegroundColor Red }
if ($polygamyOk) { Write-Host 'PASS: 多配偶补丁已安装（Hero.get_Spouse 闸门 + MarriageAction.Apply，没有挂 ApplyInternal）' -ForegroundColor Green }
else { Write-Host 'FAIL: 多配偶补丁没挂对（结婚入口挂错方法 = 客户端永远不生效）' -ForegroundColor Red }
if ($marriageOk) { Write-Host 'PASS: 婚姻规则补丁已安装（DefaultMarriageModel 六个成员，玩家↔玩家仍由 Coop 接管）' -ForegroundColor Green }
else { Write-Host 'FAIL: 婚姻规则补丁没装全（少挂的方法会退回原版规则）' -ForegroundColor Red }
if ($pickOk) { Write-Host 'PASS: 聘礼价格归零补丁已安装（barter 同意按钮可用）' -ForegroundColor Green }
else { Write-Host 'FAIL: 调情台词选词规则不对（同性配对会拿到错性别的台词）' -ForegroundColor Red }
if ($virileOk) { Write-Host 'PASS: 「儿孙满堂」倍率正确（父母任一方有 → ×1.3，自定义概率档位也会叠）' -ForegroundColor Green }
else { Write-Host 'FAIL: 「儿孙满堂」倍率不对（自定义生育概率会吞掉这个天赋）' -ForegroundColor Red }
if ($dialogueOk) { Write-Host 'PASS: DialogueApi 契约 v1 完整（LocalPlayer/CanOffer/BlockReason/StartBarter）' -ForegroundColor Green }
else { Write-Host 'FAIL: DialogueApi 契约不完整（对话层会静默少一条求婚）' -ForegroundColor Red }
if ($bridgeOk) { Write-Host 'PASS: LivingCharacters 的反射桥已接上 CoopFamily.DialogueApi' -ForegroundColor Green }
else { Write-Host 'FAIL: 反射桥没接上（LivingCharacters 侧不会出现提亲选项）' -ForegroundColor Red }
if ($reviewFixesOk) { Write-Host 'PASS: 重复婚姻/服务端开关/聘礼/快照边界/Ex 删除/孕期与同步接线回归通过' -ForegroundColor Green }
else { Write-Host 'FAIL: 婚姻或配偶同步新增回归未通过' -ForegroundColor Red }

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
          $conditionsOk -and $pickOk -and $virileOk -and $dialogueOk -and $bridgeOk -and $polygamyOk -and $marriageOk -and $reviewFixesOk)) { exit 1 }
exit 0
