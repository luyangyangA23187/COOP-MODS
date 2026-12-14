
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

        # 所有模组共享 SyncEnvelope；Kind 必须带模组命名空间，避免互相清 rev 或错派命令。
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

        $overflow = $readerType.GetMethod('Parse', [type[]]@([string])).Invoke($null, @('1:x2147483647:'))
        $readerType.GetMethod('Str', [type[]]@([string])).Invoke($overflow, @('')) | Out-Null
        $overflowSafe = $true
        try {
            $readerType.GetMethod('Str', [type[]]@([string])).Invoke($overflow, @('')) | Out-Null
        } catch {
            $overflowSafe = $false
        }
        Check '恶意长度不会溢出游标或抛出解析异常' ($overflowSafe -and [bool]$readerType.GetProperty('Malformed').GetValue($overflow, $null)) ''
    }

    if ($kernel) {
        $subscribedField = $kernel.GetField('_subscribed', $flags)
        if ($subscribedField) {
            $subscribedField.SetValue($null, $true)
            $kernel.GetMethod('ResetSession', $flags).Invoke($null, @('selftest'))
            Check '会话重置使同步订阅可重新建立' (-not [bool]$subscribedField.GetValue($null)) ''
        }

        $incomingType = $asm.GetType('CoopBridge.Sync.SyncKernel+Incoming')
        $handleCommand = $kernel.GetMethod('HandleCommand', $flags)
        $coopEnvType = $asm.GetType('CoopBridge.Env')
        $processSide = if ($coopEnvType) { $coopEnvType.GetField('_processSide', $flags) } else { $null }
        if ($incomingType -and $handleCommand -and $processSide) {
            $oldSide = $processSide.GetValue($null)
            try {
                $processSide.SetValue($null, [Enum]::ToObject($processSide.FieldType, 2))
                $incoming = [Activator]::CreateInstance($incomingType, $true)
                $incoming.Kind = 'selftest.spoof'
                $incoming.RequestId = 'spoof-request'
                $incoming.Actor = 'client-claimed-hero'
                $incoming.Peer = $null
                $rejected = $true
                try {
                    # 未知 peer 必须先拒绝，不能进入 null handler。
                    $handleCommand.Invoke($null, @($incoming, $null)) | Out-Null
                } catch {
                    $rejected = $false
                }
                Check '未知 peer 不能凭客户端 Actor 进入命令处理器' $rejected ''
            } finally {
                $processSide.SetValue($null, $oldSide)
            }
        }

        $dispatch = $kernel.GetMethod('Dispatch', $flags)
        $heartbeat = $kernel.GetMethod('Heartbeat', $flags)
        $epochField = $kernel.GetField('_epoch', $flags)
        $gotHelloField = $kernel.GetField('_gotHello', $flags)
        $needsResyncField = $kernel.GetField('_needsResync', $flags)
        $pendingType = $asm.GetType('CoopBridge.Sync.SyncKernel+Pending')
        $replyHandlerType = $asm.GetType('CoopBridge.Sync.SyncReplyHandler')
        $commandHandlerType = $asm.GetType('CoopBridge.Sync.SyncCommandHandler')
        $requestType = $asm.GetType('CoopBridge.Sync.SyncRequest')
        $stateEntries = $dispatch -and $heartbeat -and $epochField -and $gotHelloField `
            -and $needsResyncField -and $pendingType -and $replyHandlerType `
            -and $commandHandlerType -and $requestType -and $processSide `
            -and $incomingType -and $handleCommand -and $writerType
        Check 'Epoch/回执状态测试入口齐全' ([bool]$stateEntries) ''
        if ($stateEntries) {
            $pendings = $kernel.GetField('Pendings', $flags).GetValue($null)
            $seen = $kernel.GetField('Seen', $flags).GetValue($null)
            $oldSide = $processSide.GetValue($null)
            $oldEpoch = $epochField.GetValue($null)
            $oldGotHello = $gotHelloField.GetValue($null)
            $oldNeedsResync = $needsResyncField.GetValue($null)
            try {
                $processSide.SetValue($null, [Enum]::ToObject($processSide.FieldType, 1))
                $pendings.Clear()
                $seen.Clear()

                $newReplyCallback = {
                    param($calls)
                    $ok = [Linq.Expressions.Expression]::Parameter([bool], 'ok')
                    $reason = [Linq.Expressions.Expression]::Parameter([string], 'reason')
                    $add = [Linq.Expressions.Expression]::Call(
                        [Linq.Expressions.Expression]::Constant($calls),
                        $calls.GetType().GetMethod('Add'),
                        [Linq.Expressions.Expression[]]@($reason))
                    return [Linq.Expressions.Expression]::Lambda(
                        $replyHandlerType, $add,
                        [Linq.Expressions.ParameterExpression[]]@($ok, $reason)).Compile()
                }
                $addPending = {
                    param($requestId, $calls)
                    $pending = [Activator]::CreateInstance($pendingType, $true)
                    $pending.RequestId = $requestId
                    $pending.Kind = 'selftest.command'
                    $pending.Deadline = [DateTime]::UtcNow.AddMinutes(1)
                    $pending.Callback = & $newReplyCallback $calls
                    $pendings.Add($pending)
                }
                $newIncoming = {
                    param($kind, $requestId, $epoch)
                    $item = [Activator]::CreateInstance($incomingType, $true)
                    $item.Kind = $kind
                    $item.RequestId = $requestId
                    $item.Epoch = $epoch
                    $item.Actor = 'selftest-hero'
                    $item.Payload = ''
                    return $item
                }

                # 失败回执先于 hello：匹配的 pending 直接驱动采用新 epoch，不能采用旧业务结果。
                $calls = [Collections.Generic.List[string]]::new()
                $epochField.SetValue($null, 1)
                $gotHelloField.SetValue($null, $true)
                $needsResyncField.SetValue($null, $false)
                & $addPending 'epoch-reply-first' $calls
                $replyFirst = & $newIncoming 'selftest.command' 'epoch-reply-first' 2
                $replyFirst.Ok = $false
                $dispatch.Invoke($null, @($replyFirst)) | Out-Null
                $replyFirstOk = $epochField.GetValue($null) -eq 2 `
                    -and [bool]$needsResyncField.GetValue($null) `
                    -and $pendings.Count -eq 0 -and $calls.Count -eq 1 `
                    -and $calls[0].Contains('会话已经切换')
                Check '失败回执先到时立即结束旧 pending 并要求 resync' $replyFirstOk ''
                $helloAfterReply = & $newIncoming 'sync.hello' '' 2
                $dispatch.Invoke($null, @($helloAfterReply)) | Out-Null
                Check '同 epoch hello 不重复清理或取消 resync' `
                    ([bool]$needsResyncField.GetValue($null) -and $pendings.Count -eq 0 -and $calls.Count -eq 1) ''

                # hello 先于失败回执：hello 立即收尾；迟到的回执不得再次回调。
                $calls.Clear()
                $epochField.SetValue($null, 1)
                $gotHelloField.SetValue($null, $true)
                $needsResyncField.SetValue($null, $false)
                & $addPending 'epoch-hello-first' $calls
                $helloFirst = & $newIncoming 'sync.hello' '' 2
                $dispatch.Invoke($null, @($helloFirst)) | Out-Null
                $helloFirstOk = $epochField.GetValue($null) -eq 2 `
                    -and [bool]$needsResyncField.GetValue($null) `
                    -and $pendings.Count -eq 0 -and $calls.Count -eq 1
                Check 'hello 先到时立即结束旧 pending 并要求 resync' $helloFirstOk ''
                $lateReply = & $newIncoming 'selftest.command' 'epoch-hello-first' 2
                $lateReply.Ok = $false
                $dispatch.Invoke($null, @($lateReply)) | Out-Null
                Check 'hello 后的迟到回执不重复回调' ($calls.Count -eq 1 -and $pendings.Count -eq 0) ''

                # 必须真实尝试发送；无网络时保留需求，可发送时清除需求。
                $msgType = $asm.GetType('CoopBridge.Msg')
                $msgType.GetField('_reportedSend', $flags).SetValue($null, $false)
                $msgError = $msgType.GetProperty('LastError', $flags)
                $msgError.SetValue($null, $null)
                $kernel.GetField('_nextHeartbeat', $flags).SetValue($null, [DateTime]::MinValue)
                $heartbeat.Invoke($null, @()) | Out-Null
                $resyncAttempted = (-not [bool]$needsResyncField.GetValue($null)) `
                    -or (-not [string]::IsNullOrEmpty([string]$msgError.GetValue($null, $null)))
                Check 'AdoptEpoch 后 Heartbeat 独立尝试 resync' $resyncAttempted ([string]$msgError.GetValue($null, $null))

                $epochField.SetValue($null, 7)
                $pendings.Clear()
                $seen.Clear()
                $msgType.GetField('_reportedSend', $flags).SetValue($null, $false)
                $msgError.SetValue($null, $null)
                $unknown = & $newIncoming 'selftest.missing' 'missing-request' 7
                $handleCommand.Invoke($null, @($unknown, $null)) | Out-Null
                Check '未注册命令立即进入失败回执发送路径' `
                    (-not [string]::IsNullOrEmpty([string]$msgError.GetValue($null, $null))) ''
                $unknownCached = $seen['selftest-hero|missing-request']
                Check '未注册命令立即缓存失败回执' `
                    ($null -ne $unknownCached -and -not $unknownCached.Ok) ''
                if ($unknownCached) {
                    $unknownCached.Reason = 'cached-unknown'
                    $handleCommand.Invoke($null, @($unknown, $null)) | Out-Null
                    Check '未注册命令重发命中去重缓存' ($unknownCached.Reason -eq 'cached-unknown') ''
                } else {
                    Check '未注册命令重发命中去重缓存' $false '首次回执未进入 Seen'
                }

                $newThrowHandler = {
                    param($calls, $replyFirst)
                    $request = [Linq.Expressions.Expression]::Parameter($requestType, 'request')
                    $count = [Linq.Expressions.Expression]::Call(
                        [Linq.Expressions.Expression]::Constant($calls),
                        $calls.GetType().GetMethod('Add'),
                        [Linq.Expressions.Expression[]]@([Linq.Expressions.Expression]::Constant(1)))
                    # Expression::New 会被 PS 5.1 当成构造函数 new 解析，只能走 MethodInfo
                    $newMethod = [Linq.Expressions.Expression].GetMethods() | Where-Object {
                        $_.Name -ceq 'New' -and $_.GetParameters().Count -eq 2 -and
                        $_.GetParameters()[0].ParameterType -eq [System.Reflection.ConstructorInfo] -and
                        $_.GetParameters()[1].ParameterType -eq [System.Linq.Expressions.Expression[]]
                    } | Select-Object -First 1
                    $throw = [Linq.Expressions.Expression]::Throw(
                        $newMethod.Invoke($null, @(
                            [InvalidOperationException].GetConstructor([type[]]@([string])),
                            [Linq.Expressions.Expression[]]@([Linq.Expressions.Expression]::Constant('selftest boom')))))
                    if ($replyFirst) {
                        $writerAction = [Action`1].MakeGenericType($writerType)
                        $reply = [Linq.Expressions.Expression]::Call(
                            $request, $requestType.GetMethod('Reply', $flags),
                            [Linq.Expressions.Expression[]]@(
                                [Linq.Expressions.Expression]::Constant($true),
                                [Linq.Expressions.Expression]::Constant('first-ok'),
                                [Linq.Expressions.Expression]::Constant($null, $writerAction)))
                        $body = [Linq.Expressions.Expression]::Block(
                            [Linq.Expressions.Expression[]]@($count, $reply, $throw))
                    } else {
                        $body = [Linq.Expressions.Expression]::Block(
                            [Linq.Expressions.Expression[]]@($count, $throw))
                    }
                    return [Linq.Expressions.Expression]::Lambda(
                        $commandHandlerType, $body,
                        [Linq.Expressions.ParameterExpression[]]@($request)).Compile()
                }

                $throwCalls = [Collections.Generic.List[int]]::new()
                $throwHandler = & $newThrowHandler $throwCalls $false
                $throwing = & $newIncoming 'selftest.throw' 'throw-request' 7
                $handleCommand.Invoke($null, @($throwing, $throwHandler)) | Out-Null
                $throwCached = $seen['selftest-hero|throw-request']
                Check 'handler 首次 Reply 前异常立即缓存失败回执' `
                    ($throwCalls.Count -eq 1 -and $null -ne $throwCached -and -not $throwCached.Ok) ''
                if ($throwCached) {
                    $throwCached.Reason = 'cached-throw'
                    $handleCommand.Invoke($null, @($throwing, $throwHandler)) | Out-Null
                    Check '异常命令重发不重放 handler' `
                        ($throwCalls.Count -eq 1 -and $throwCached.Reason -eq 'cached-throw') ''
                } else {
                    Check '异常命令重发不重放 handler' $false '异常回执未进入 Seen'
                }

                $replyCalls = [Collections.Generic.List[int]]::new()
                $replyThenThrow = & $newThrowHandler $replyCalls $true
                $replied = & $newIncoming 'selftest.replied' 'replied-request' 7
                $handleCommand.Invoke($null, @($replied, $replyThenThrow)) | Out-Null
                $repliedCached = $seen['selftest-hero|replied-request']
                Check '已 Reply 后异常不覆盖首次回执' `
                    ($replyCalls.Count -eq 1 -and $null -ne $repliedCached -and $repliedCached.Ok -and $repliedCached.Reason -eq 'first-ok') ''
                if ($repliedCached) {
                    $repliedCached.Reason = 'cached-replied'
                    $handleCommand.Invoke($null, @($replied, $replyThenThrow)) | Out-Null
                    Check '已 Reply 命令重发仍走首次缓存且不重复执行' `
                        ($replyCalls.Count -eq 1 -and $repliedCached.Ok -and $repliedCached.Reason -eq 'cached-replied') ''
                } else {
                    Check '已 Reply 命令重发仍走首次缓存且不重复执行' $false '首次成功回执未进入 Seen'
                }
            } finally {
                $processSide.SetValue($null, $oldSide)
                $epochField.SetValue($null, $oldEpoch)
                $gotHelloField.SetValue($null, $oldGotHello)
                $needsResyncField.SetValue($null, $oldNeedsResync)
                $pendings.Clear()
                $seen.Clear()
            }
        }

        $receiveDoc = $kernel.GetMethod('ReceiveDoc', $flags)
        $retryDocs = $kernel.GetMethod('RetryDeferredDocs', $flags)
        $adoptEpoch = $kernel.GetMethod('AdoptEpoch', $flags)
        $resetSession = $kernel.GetMethod('ResetSession', $flags)
        $docType = $asm.GetType('CoopBridge.Sync.SyncDoc')
        $docResultType = $asm.GetType('CoopBridge.Sync.SyncDocResult')
        $docHandlerType = $asm.GetType('CoopBridge.Sync.SyncDocHandler')
        $docStateEntries = $receiveDoc -and $retryDocs -and $adoptEpoch -and $resetSession `
            -and $docType -and $docResultType -and $docHandlerType -and $readerType -and $processSide
        Check '文档结果与重试状态测试入口齐全' ([bool]$docStateEntries) ''
        if ($docStateEntries) {
            $revs = $kernel.GetField('Revs', $flags).GetValue($null)
            $parked = $kernel.GetField('Parked', $flags).GetValue($null)
            $deferredRetries = $kernel.GetField('DeferredRetries', $flags).GetValue($null)
            $holds = $kernel.GetField('Holds', $flags).GetValue($null)
            $docs = $kernel.GetField('Docs', $flags).GetValue($null)
            $oldSide = $processSide.GetValue($null)
            try {
                $processSide.SetValue($null, [Enum]::ToObject($processSide.FieldType, 1))
                $revs.Clear()
                $parked.Clear()
                $deferredRetries.Clear()
                $holds.Clear()
                $docs.Clear()

                $newSyncDoc = {
                    param($key, $rev, $payload)
                    $doc = [Activator]::CreateInstance($docType, $true)
                    $doc.Key = $key
                    $doc.Rev = $rev
                    $doc.Payload = $payload
                    $doc.Body = $readerType.GetMethod('Parse', [type[]]@([string])).Invoke($null, @($payload))
                    return $doc
                }
                $newDocHandler = {
                    param($results, $observed)
                    $doc = [Linq.Expressions.Expression]::Parameter($docType, 'doc')
                    $body = [Linq.Expressions.Expression]::Field($doc, $docType.GetField('Body', $flags))
                    $text = [Linq.Expressions.Expression]::Call(
                        $body, $readerType.GetMethod('Str', [type[]]@([string])),
                        [Linq.Expressions.Expression[]]@([Linq.Expressions.Expression]::Constant('')))
                    $add = [Linq.Expressions.Expression]::Call(
                        [Linq.Expressions.Expression]::Constant($observed),
                        $observed.GetType().GetMethod('Add'),
                        [Linq.Expressions.Expression[]]@($text))
                    $dequeue = [Linq.Expressions.Expression]::Call(
                        [Linq.Expressions.Expression]::Constant($results),
                        $results.GetType().GetMethod('Dequeue'))
                    $block = [Linq.Expressions.Expression]::Block(
                        [Linq.Expressions.Expression[]]@($add, $dequeue))
                    return [Linq.Expressions.Expression]::Lambda(
                        $docHandlerType, $block,
                        [Linq.Expressions.ParameterExpression[]]@($doc)).Compile()
                }
                $newResultQueue = {
                    $queueType = [Collections.Generic.Queue`1].MakeGenericType($docResultType)
                    # 空队列会被管道展开成「无输出」，前置逗号才能原样返回队列对象。
                    return ,[Activator]::CreateInstance($queueType)
                }
                $enqueueResult = {
                    param($results, $name)
                    $results.Enqueue([Enum]::Parse($docResultType, $name))
                }

                $docKey = 'selftest.doc'
                $payload = '7:payload'
                $observed = [Collections.Generic.List[string]]::new()
                $results = & $newResultQueue
                & $enqueueResult $results 'Deferred'
                & $enqueueResult $results 'Applied'
                $docs[$docKey] = & $newDocHandler $results $observed
                $receiveDoc.Invoke($null, @((& $newSyncDoc $docKey 1 $payload))) | Out-Null
                $deferredOk = $observed.Count -eq 1 -and $observed[0] -eq 'payload' `
                    -and (-not $revs.ContainsKey($docKey)) -and $parked[$docKey].Rev -eq 1 `
                    -and $deferredRetries.ContainsKey($docKey)
                $retryDocs.Invoke($null, @()) | Out-Null
                $deferredOk = $deferredOk -and $observed.Count -eq 1
                $deferredRetries[$docKey] = [DateTime]::UtcNow.AddSeconds(-1)
                $retryDocs.Invoke($null, @()) | Out-Null
                $deferredOk = $deferredOk -and $observed.Count -eq 2 -and $observed[1] -eq 'payload' `
                    -and $revs[$docKey] -eq 1 -and (-not $parked.ContainsKey($docKey)) `
                    -and (-not $deferredRetries.ContainsKey($docKey))
                $receiveDoc.Invoke($null, @((& $newSyncDoc $docKey 1 $payload))) | Out-Null
                Check 'Deferred 不进入 known，限频重试重建 Reader，Applied 才记 rev' `
                    ($deferredOk -and $observed.Count -eq 2) ''

                $rejectedResults = & $newResultQueue
                & $enqueueResult $rejectedResults 'Rejected'
                $docs[$docKey] = & $newDocHandler $rejectedResults $observed
                $receiveDoc.Invoke($null, @((& $newSyncDoc $docKey 2 $payload))) | Out-Null
                $receiveDoc.Invoke($null, @((& $newSyncDoc $docKey 2 $payload))) | Out-Null
                Check 'Rejected 永久拒绝并记 rev，重复文档不再调用 handler' `
                    ($revs[$docKey] -eq 2 -and $observed.Count -eq 3 -and (-not $parked.ContainsKey($docKey))) ''

                $holdResults = & $newResultQueue
                & $enqueueResult $holdResults 'Applied'
                $docs[$docKey] = & $newDocHandler $holdResults $observed
                $kernel.GetMethod('Hold', $flags).Invoke($null, @($docKey)) | Out-Null
                $receiveDoc.Invoke($null, @((& $newSyncDoc $docKey 3 $payload))) | Out-Null
                $receiveDoc.Invoke($null, @((& $newSyncDoc $docKey 4 $payload))) | Out-Null
                $heldOk = $observed.Count -eq 3 -and $revs[$docKey] -eq 2 -and $parked[$docKey].Rev -eq 4
                $kernel.GetMethod('Release', $flags).Invoke($null, @($docKey)) | Out-Null
                Check 'Hold 不记 rev，Release 只应用最新文档' `
                    ($heldOk -and $observed.Count -eq 4 -and $revs[$docKey] -eq 4 `
                        -and (-not $parked.ContainsKey($docKey))) ''

                $latestResults = & $newResultQueue
                & $enqueueResult $latestResults 'Deferred'
                & $enqueueResult $latestResults 'Deferred'
                $docs[$docKey] = & $newDocHandler $latestResults $observed
                $receiveDoc.Invoke($null, @((& $newSyncDoc $docKey 5 $payload))) | Out-Null
                $receiveDoc.Invoke($null, @((& $newSyncDoc $docKey 6 $payload))) | Out-Null
                $receiveDoc.Invoke($null, @((& $newSyncDoc $docKey 5 $payload))) | Out-Null
                $latestOk = $observed.Count -eq 6 -and $parked[$docKey].Rev -eq 6 -and $revs[$docKey] -eq 4
                $epochField.SetValue($null, 1)
                $adoptEpoch.Invoke($null, @(2, 'selftest')) | Out-Null
                Check 'Deferred 只保留最新 rev，AdoptEpoch 清掉未终结状态' `
                    ($latestOk -and $revs.Count -eq 0 -and $parked.Count -eq 0 `
                        -and $deferredRetries.Count -eq 0 -and $holds.Count -eq 0) ''

                $resetResults = & $newResultQueue
                & $enqueueResult $resetResults 'Deferred'
                $docs[$docKey] = & $newDocHandler $resetResults $observed
                $receiveDoc.Invoke($null, @((& $newSyncDoc $docKey 1 $payload))) | Out-Null
                $resetSession.Invoke($null, @('selftest-doc')) | Out-Null
                Check 'ResetSession 清除 Deferred、Hold 与已终结 rev' `
                    ($revs.Count -eq 0 -and $parked.Count -eq 0 -and $deferredRetries.Count -eq 0 `
                        -and $holds.Count -eq 0) ''
            } finally {
                $processSide.SetValue($null, $oldSide)
                $revs.Clear()
                $parked.Clear()
                $deferredRetries.Clear()
                $holds.Clear()
                $docs.Clear()
            }
        }

        $logType = $asm.GetType('CoopBridge.Log')
        Check 'CoopBridge.Log 类型存在' ($null -ne $logType) ''
        if ($logType) {
            $tempLog = Join-Path ([IO.Path]::GetTempPath()) ('coop-sync-log-' + [Guid]::NewGuid().ToString('N') + '.log')
            try {
                $init = $logType.GetMethod('Init', $flags)
                $info = $logType.GetMethod('Info', $flags)
                # 显式开 debug=true，避免本机没有 CoopData\mod_log_level.txt 时默认 Error 等级静默跳过 Info。
                $init.Invoke($null, [object[]]@([string]'selftest', [string]$tempLog, [bool]$true)) | Out-Null
                $big = [string]::new([char]'x', (4 * 1024 * 1024 + 128))
                $info.Invoke($null, [object[]]@([string]$big)) | Out-Null
                $info.Invoke($null, [object[]]@([string]'rotation-marker')) | Out-Null
                $rotated = $tempLog + '.1'
                $rotationOk = (Test-Path $rotated) -and (Test-Path $tempLog) `
                    -and ((Get-Item $rotated).Length -gt (4 * 1024 * 1024)) `
                    -and ((Get-Item $tempLog).Length -lt (4 * 1024 * 1024)) `
                    -and ((Get-Content $tempLog -Raw).Contains('rotation-marker'))
                Check '运行中超过 4MB 后实际轮转为 .1' $rotationOk $tempLog
            } catch {
                Check '运行中超过 4MB 后实际轮转为 .1' $false $_.Exception.Message
            } finally {
                $logType.GetField('_path', $flags).SetValue($null, $null)
                if (Test-Path $tempLog) { Remove-Item $tempLog -Force }
                if (Test-Path ($tempLog + '.1')) { Remove-Item ($tempLog + '.1') -Force }
            }
        }
    }
}

# 所有使用 Session 的模组都必须真正触发重置；只注册回调不会清理任何状态。
foreach ($m in @('AffixLoot', 'CoopBattleImmersion', 'CoopFamily', 'LivingCharacters', 'MultipleFix')) {
    $entry = Join-Path $repo ("mods\{0}\SubModule.cs" -f $m)
    $source = if (Test-Path $entry) { Get-Content $entry -Raw } else { '' }
    Check ("{0} 新战役触发 Session 重置" -f $m) ($source.Contains('Session.NotifyNewGame("game-start")')) ''
    Check ("{0} 战役结束触发 Session 重置" -f $m) ($source.Contains('Session.NotifyEnded("game-end")')) ''
}

$kernelSource = Get-Content (Join-Path $repo 'libs\CoopBridge\Sync\SyncKernel.cs') -Raw
Check '命令与回执统一检查当前 Epoch' ($kernelSource.Contains('item.Epoch == 0 || item.Epoch != _epoch')) ''
Check '客户端握手完成前不发送业务命令' ($kernelSource.Contains('!Env.IsServer && (_epoch == 0 || !_gotHello)')) ''

$uiSource = Get-Content (Join-Path $repo 'libs\CoopUiExtender\CoopUiExtender.cs') -Raw
$uiTickWired = [regex]::Match($uiSource, 'public static void Tick\(\).*?WatchSectionsFile\(now\);',
    [Text.RegularExpressions.RegexOptions]::Singleline)
Check 'CoopUiExtender.Tick 接入 sections 文件监视' $uiTickWired.Success ''

$harmonySource = Get-Content (Join-Path $repo 'libs\CoopBridge\HarmonyHost.cs') -Raw
$missingAssembly = [regex]::Match($harmonySource, 'if \(asm == null\)\s*\{(?<body>.*?)\}', [Text.RegularExpressions.RegexOptions]::Singleline)
Check '0Harmony 晚加载不会被永久标记为失败' ($missingAssembly.Success -and -not $missingAssembly.Groups['body'].Value.Contains('_failed = true')) ''

Write-Host ''
if ($script:fail -gt 0) {
    Write-Host ('selftest-sync FAILED: {0}/{1} 项失败' -f $script:fail, $script:count) -ForegroundColor Red
    exit 1
}
Write-Host ('selftest-sync OK: {0} 项全部通过' -f $script:count) -ForegroundColor Green
exit 0