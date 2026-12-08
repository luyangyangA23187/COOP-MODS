# 同步层离线自检（不启动游戏）：
#   · 每个模组 stage 的双端都带同一份 CoopSync.dll；
#   · CoopSync.SyncEnvelope 的字段形状（主 DLL 靠反射读写，形状一变就静默失效）；
#   · CoopBridge.Sync.SyncWriter / SyncReader 编解码往返（中文、冒号、分号、换行、空串）；
#   · SyncKernel 的公开入口齐全；
#   · 模组主 DLL 不引用 Common / protobuf-net / CoopSync / Harmony（单目标化后的硬约束）。
#
# 用法：
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-sync.ps1
#   powershell ... -File tools\selftest-sync.ps1 -GameDir "D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord"

param(
    [string]$GameDir = '',
    [string]$CoopDir = '',
    [string]$Module = 'LivingCharacters'
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot

if (-not $GameDir) {
    $GameDir = if ($env:BANNERLORD_DIR) { $env:BANNERLORD_DIR } else { 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord' }
}
if (-not $CoopDir) { $CoopDir = Join-Path $GameDir 'Modules\Coop\bin\Win64_Shipping_Client' }

$global:probeDirs = @(
    (Join-Path $GameDir 'bin\Win64_Shipping_Client'),
    $CoopDir,
    (Join-Path $repo 'libs\CoopSync\bin\Release')
)

$resolver = [ResolveEventHandler]{
    param($sender, $request)
    $simple = ($request.Name -split ',')[0]
    foreach ($d in $global:probeDirs) {
        $p = Join-Path $d ($simple + '.dll')
        if (Test-Path $p) { return [Reflection.Assembly]::LoadFrom($p) }
    }
    return $null
}
[AppDomain]::CurrentDomain.add_AssemblyResolve($resolver) | Out-Null

$script:fail = 0
$script:count = 0
function Check([string]$name, [bool]$ok, [string]$detail = '') {
    $script:count++
    if ($ok) {
        Write-Host '[ok]   ' -NoNewline -ForegroundColor Green
        Write-Host $name
    } else {
        $script:fail++
        Write-Host '[FAIL] ' -NoNewline -ForegroundColor Red
        if ($detail) { Write-Host ($name + '  :: ' + $detail) } else { Write-Host $name }
    }
}

$flags = [Reflection.BindingFlags]::Public -bor [Reflection.BindingFlags]::NonPublic
$flags = $flags -bor [Reflection.BindingFlags]::Static -bor [Reflection.BindingFlags]::Instance

# ── 1. 每个模组双端都有 CoopSync.dll，且全仓同一份 ──────────────────────────
$mods = @('AffixLoot', 'CoopBattleImmersion', 'CoopFamily', 'HOI', 'LivingCharacters', 'MultipleFix')
$hashes = @{}
foreach ($m in $mods) {
    $stage = Join-Path $repo ("mods\{0}\stage\{0}" -f $m)
    foreach ($bin in @('Win64_Shipping_Client', 'Win64_Shipping_Server')) {
        $p = Join-Path $stage ("bin\{0}\CoopSync.dll" -f $bin)
        $exists = Test-Path $p
        Check ("{0}/{1} CoopSync.dll" -f $m, $bin) $exists $p
        if ($exists) { $hashes[(Get-FileHash $p -Algorithm SHA256).Hash] = $true }
    }
}
Check '六模组用的是同一份 CoopSync.dll' ($hashes.Count -eq 1) ('不同哈希数=' + $hashes.Count)

# ── 2. SyncEnvelope 字段形状 ────────────────────────────────────────────────
$syncDll = Join-Path $repo 'libs\CoopSync\bin\Release\CoopSync.dll'
Check 'libs\CoopSync 已构建' (Test-Path $syncDll) $syncDll
if (-not (Test-Path $syncDll)) {
    Write-Host ''
    Write-Host ('selftest-sync FAILED: {0} 项失败' -f $script:fail) -ForegroundColor Red
    exit 1
}

$syncAsm = [Reflection.Assembly]::LoadFrom($syncDll)
$envType = $syncAsm.GetType('CoopSync.SyncEnvelope')
Check 'CoopSync.SyncEnvelope 类型存在' ($null -ne $envType) ''
if ($envType) {
    $expected = [ordered]@{
        Kind      = 'String'
        RequestId = 'String'
        Epoch     = 'Int32'
        Actor     = 'String'
        Target    = 'String'
        Rev       = 'Int32'
        DocKey    = 'String'
        Payload   = 'String'
        Ok        = 'Boolean'
        Reason    = 'String'
    }
    foreach ($k in $expected.Keys) {
        $f = $envType.GetField($k, [Reflection.BindingFlags]::Public -bor [Reflection.BindingFlags]::Instance)
        $actual = if ($f) { $f.FieldType.Name } else { '字段不存在' }
        Check ("SyncEnvelope.{0}: {1}" -f $k, $expected[$k]) (($null -ne $f) -and ($actual -eq $expected[$k])) $actual
    }
    $isMessage = $false
    foreach ($i in $envType.GetInterfaces()) { if ($i.Name -eq 'IMessage') { $isMessage = $true } }
    Check 'SyncEnvelope 实现 Common.Messaging.IMessage' $isMessage ''
    $proto = @($envType.GetCustomAttributes($false) | Where-Object { $_.GetType().Name -eq 'ProtoContractAttribute' })
    Check 'SyncEnvelope 标了 ProtoContract' ($proto.Count -eq 1) ''
}

# ── 3. 模组主 DLL：内核入口 + 不引用 Coop 程序集 ─────────────────────────────
$modDll = Join-Path $repo ("mods\{0}\stage\{0}\bin\Win64_Shipping_Client\{0}.dll" -f $Module)
Check ("{0}.dll 已构建" -f $Module) (Test-Path $modDll) $modDll
if (Test-Path $modDll) {
    $asm = [Reflection.Assembly]::LoadFrom($modDll)
    $kernel = $asm.GetType('CoopBridge.Sync.SyncKernel')
    Check 'CoopBridge.Sync.SyncKernel 类型存在' ($null -ne $kernel) ''
    if ($kernel) {
        foreach ($m in @('Init', 'Tick', 'ResetSession', 'On', 'OnDoc', 'Send', 'Publish', 'Hold', 'Release', 'LastRev', 'ResolveHeroId')) {
            Check ("SyncKernel.{0}()" -f $m) ($null -ne $kernel.GetMethod($m, $flags)) ''
        }

        # 所有模组共享 SyncEnvelope，线上 Kind 必须带模组命名空间；否则 hello 会互相清 rev，
        # 命令也会派发到错误模组。这里直接验证过滤规则，不启动网络或游戏。
        $wireKind = $kernel.GetMethod('WireKind', $flags)
        $tryUnwireKind = $kernel.GetMethod('TryUnwireKind', $flags)
        Check '同步 Kind 命名空间入口齐全' ($null -ne $wireKind -and $null -ne $tryUnwireKind) ''
        if ($wireKind -and $tryUnwireKind) {
            $kernel.GetField('_tag', $flags).SetValue($null, 'multipleFix')
            $wired = [string]$wireKind.Invoke($null, @('sync.hello'))
            $ownArgs = @($wired, '')
            $own = [bool]$tryUnwireKind.Invoke($null, $ownArgs)
            $otherArgs = @('battleImmersion|sync.hello', '')
            $other = [bool]$tryUnwireKind.Invoke($null, $otherArgs)
            $legacyArgs = @('sync.hello', '')
            $legacy = [bool]$tryUnwireKind.Invoke($null, $legacyArgs)
            Check '本模组 hello 只还原业务 Kind' ($wired -eq 'multipleFix|sync.hello' -and $own -and $ownArgs[1] -eq 'sync.hello') ($wired + ' -> ' + $ownArgs[1])
            Check '其他模组 hello 被过滤' (-not $other) ''
            Check '未命名空间的旧消息被过滤' (-not $legacy) ''
        }
    }

    $writerType = $asm.GetType('CoopBridge.Sync.SyncWriter')
    $readerType = $asm.GetType('CoopBridge.Sync.SyncReader')
    Check 'CoopBridge.Sync.SyncWriter 类型存在' ($null -ne $writerType) ''
    Check 'CoopBridge.Sync.SyncReader 类型存在' ($null -ne $readerType) ''

    $bad = @()
    foreach ($r in $asm.GetReferencedAssemblies()) {
        if (@('Common', 'protobuf-net', 'protobuf-net.Core', 'CoopSync', '0Harmony', 'HarmonyLib') -contains $r.Name) { $bad += $r.Name }
    }
    Check '主 DLL 不引用 Common/protobuf/CoopSync/Harmony' ($bad.Count -eq 0) ($bad -join ',')

    # ── 4. 编解码往返 ───────────────────────────────────────────────────────
    if ($writerType -and $readerType) {
        $newline = [Environment]::NewLine
        $sampleText = '中文;带分隔符:和冒号'
        $sampleMultiline = ('第一行' + $newline + '第二行')
        $sampleList = [string[]]@('', '含;分号', $sampleMultiline)

        $writer = [Activator]::CreateInstance($writerType, $true)
        $writerType.GetMethod('Add', [type[]]@([string])).Invoke($writer, @($sampleText)) | Out-Null
        $writerType.GetMethod('Add', [type[]]@([int])).Invoke($writer, @(-42)) | Out-Null
        $writerType.GetMethod('Add', [type[]]@([bool])).Invoke($writer, @($true)) | Out-Null
        $writerType.GetMethod('AddList', [type[]]@([System.Collections.Generic.IEnumerable[string]])).Invoke($writer, @(, $sampleList)) | Out-Null
        $writerType.GetMethod('Add', [type[]]@([string])).Invoke($writer, @('')) | Out-Null

        $payload = $writerType.GetMethod('Encode').Invoke($writer, @())
        Check '编码非空' ([string]::IsNullOrEmpty($payload) -eq $false) ''

        $reader = $readerType.GetMethod('Parse', [type[]]@([string])).Invoke($null, @($payload))
        Check '负载没被标记为损坏' (-not $readerType.GetProperty('Malformed').GetValue($reader, $null)) ''
        Check '字符串往返（中文/冒号/分号）' ($readerType.GetMethod('Str', [type[]]@([string])).Invoke($reader, @('')) -eq $sampleText) ''
        Check '整数往返' ($readerType.GetMethod('Int', [type[]]@([int])).Invoke($reader, @(0)) -eq -42) ''
        Check '布尔往返' ($readerType.GetMethod('Bool', [type[]]@([bool])).Invoke($reader, @($false)) -eq $true) ''

        $items = $readerType.GetMethod('StrList').Invoke($reader, $null)
        $listOk = ($items.Count -eq $sampleList.Length) -and ($items[0] -eq '') -and ($items[1] -eq '含;分号') -and ($items[2] -eq $sampleMultiline)
        Check '列表往返（空串/分号/换行）' $listOk (($items | ForEach-Object { '[' + $_ + ']' }) -join ' ')

        Check '空串往返（不塌成 null）' ($readerType.GetMethod('Str', [type[]]@([string])).Invoke($reader, @('x')) -eq '') ''
        Check '读完且游标停在末尾' ([bool]$readerType.GetProperty('AtEnd').GetValue($reader, $null)) ''

        # 截断/写坏的负载必须被识别成损坏，而不是读出半份数据。
        $truncated = [string]$payload
        $truncated = $truncated.Substring(0, $truncated.Length - 3)
        $reader2 = $readerType.GetMethod('Parse', [type[]]@([string])).Invoke($null, @($truncated))
        $guard = 0
        while ((-not [bool]$readerType.GetProperty('AtEnd').GetValue($reader2, $null)) -and ($guard -lt 32)) {
            $readerType.GetMethod('Str', [type[]]@([string])).Invoke($reader2, @('')) | Out-Null
            $guard++
        }
        Check '截断负载被判为损坏' ([bool]$readerType.GetProperty('Malformed').GetValue($reader2, $null)) ''

        $bogus = $readerType.GetMethod('Parse', [type[]]@([string])).Invoke($null, @('99:ab'))
        $null = $readerType.GetMethod('Str', [type[]]@([string])).Invoke($bogus, @(''))
        Check '长度越界的负载被判为损坏' ([bool]$readerType.GetProperty('Malformed').GetValue($bogus, $null)) ''
    }
}

Write-Host ''
if ($script:fail -gt 0) {
    Write-Host ('selftest-sync FAILED: {0}/{1} 项失败' -f $script:fail, $script:count) -ForegroundColor Red
    exit 1
}
Write-Host ('selftest-sync OK: {0} 项全部通过' -f $script:count) -ForegroundColor Green
exit 0