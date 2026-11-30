# LivingCharacters 事件通道离线自检：不启动游戏，只验证「消息能序列化 / 订阅收得到」。
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-lcipc.ps1
#
# 测的是 **LivingCharacters.Ipc.dll**（不是主 DLL）：消息类型与通道都在那个程序集里，
# 主 DLL 只在 Coop 的 Common 就绪后用 Assembly.LoadFrom 动态加载它。
#
# 做的事：
#   1) 加载游戏程序集 + Coop 的 Common/protobuf-net + LivingCharacters.Ipc.dll；
#   2) protobuf 往返 HeroEventsResponse（Coop 的 ProtoBufSerializer 用同一套 RuntimeTypeModel.Default）；
#   3) 用 EventsBridge.StartClient() 订阅，再用 Common.Messaging.MessageBroker.Instance.Publish()
#      发一条应答，然后 DrainUpdatedHeroes()/TryGet() 必须能取回内容
#      —— 这条链就是游戏里客户端收到服务端数据后刷新 UI 的那条；
#   4) 打印两个消息类型的 wire id（Coop 用类型全名哈希，双端必须一致）。
#
# 不启动游戏、不碰网络、不改任何文件（日志不写文件）。

param(
    [string]$BannerlordRoot = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$IpcDll = '',
    [string]$ModDll = ''
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrEmpty($IpcDll)) {
    $IpcDll = Join-Path $repo 'mods\LivingCharacters\stage\LivingCharacters\bin\Win64_Shipping_Client\LivingCharacters.Ipc.dll'
}
if ([string]::IsNullOrEmpty($ModDll)) {
    $ModDll = Join-Path $repo 'mods\LivingCharacters\stage\LivingCharacters\bin\Win64_Shipping_Client\LivingCharacters.dll'
}
foreach ($p in @($IpcDll, $ModDll)) {
    if (-not (Test-Path $p)) { throw "not found: $p (run mods\LivingCharacters\build.ps1 first)" }
}

$gameBin = Join-Path $BannerlordRoot 'bin\Win64_Shipping_Client'
$coopBin = Join-Path $BannerlordRoot 'Modules\Coop\bin\Win64_Shipping_Client'
foreach ($required in @('Common.dll', 'protobuf-net.dll', 'protobuf-net.Core.dll')) {
    if (-not (Test-Path (Join-Path $coopBin $required))) { throw "$required not found under $coopBin" }
}

$resolver = [System.ResolveEventHandler] {
    param($sender, $eventArgs)
    $simple = (New-Object System.Reflection.AssemblyName($eventArgs.Name)).Name
    foreach ($dir in @($gameBin, $coopBin)) {
        $candidate = Join-Path $dir ($simple + '.dll')
        if (Test-Path $candidate) { return [System.Reflection.Assembly]::LoadFrom($candidate) }
    }
    return $null
}
[System.AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)

foreach ($name in @('TaleWorlds.Library', 'TaleWorlds.Core', 'TaleWorlds.ObjectSystem',
                    'TaleWorlds.Localization', 'TaleWorlds.MountAndBlade', 'TaleWorlds.CampaignSystem')) {
    $path = Join-Path $gameBin ($name + '.dll')
    if (Test-Path $path) { [void][System.Reflection.Assembly]::LoadFrom($path) }
}
$commonAsm = [System.Reflection.Assembly]::LoadFrom((Join-Path $coopBin 'Common.dll'))
$protoAsm = [System.Reflection.Assembly]::LoadFrom((Join-Path $coopBin 'protobuf-net.dll'))
[void][System.Reflection.Assembly]::LoadFrom((Join-Path $coopBin 'protobuf-net.Core.dll'))
Write-Host ("Common: " + $commonAsm.GetName().Version + "   protobuf-net: " + $protoAsm.GetName().Version) -ForegroundColor DarkGray

# 主 DLL 只是为了确认它已经不引用 Coop（服务端模块扫描才不会炸）；这个测试不调用它。
$mainAsm = [System.Reflection.Assembly]::LoadFrom($ModDll)
$mainRefs = @($mainAsm.GetReferencedAssemblies() | ForEach-Object { $_.Name })
$mainClean = ($mainRefs -notcontains 'Common') -and ($mainRefs -notcontains 'protobuf-net')
Write-Host ("主 DLL 是否还引用 Coop 程序集：Common=" + ($mainRefs -contains 'Common') + "  protobuf-net=" + ($mainRefs -contains 'protobuf-net') + "  -> " + $(if ($mainClean) { "干净" } else { "有问题" }))

$ipcAsm = [System.Reflection.Assembly]::LoadFrom($IpcDll)
$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$bridge = $ipcAsm.GetType('LivingCharacters.Ipc.EventsBridge', $true)
$respType = $ipcAsm.GetType('LivingCharacters.Ipc.HeroEventsResponse', $true)
$reqType = $ipcAsm.GetType('LivingCharacters.Ipc.HeroEventsRequest', $true)

# 2026-11-30 重构后的结构断言（只加不减）：
#   1) 卫星里的收发门面叫 Transport（转调 CoopBridge.Msg），旧的 CoopIpc 必须已删除；
#   2) 卫星不得再引用 LiteNetLib / GameInterface（原来那份「反射取 INetwork + SendAll」就是从这里来的）。
$transport = $ipcAsm.GetType('LivingCharacters.Ipc.Transport', $true)
$legacyGone = ($null -eq $ipcAsm.GetType('LivingCharacters.Ipc.CoopIpc', $false))
$ipcRefs = @($ipcAsm.GetReferencedAssemblies() | ForEach-Object { $_.Name })
$noBareNet = ($ipcRefs -notcontains 'LiteNetLib') -and ($ipcRefs -notcontains 'GameInterface')
Write-Host ('卫星结构：Transport=' + ($null -ne $transport) + '  CoopIpc 已删=' + $legacyGone + '  无 LiteNetLib/GameInterface=' + $noBareNet) -ForegroundColor DarkGray

# ---- 1) protobuf 往返 ----
$resp = [Activator]::CreateInstance($respType)
$resp.HeroId = 'hero_test_1'
$resp.Lines = [string[]]@('· 处决了某人。', '· 打赢了一场仗。')
$resp.Total = 7
$model = [ProtoBuf.Meta.RuntimeTypeModel]::Default
$ms = New-Object System.IO.MemoryStream
$model.Serialize($ms, $resp)
$bytes = $ms.ToArray()
$back = $model.Deserialize((New-Object System.IO.MemoryStream(,$bytes)), $null, $respType)
$roundTrip = ($back.HeroId -eq 'hero_test_1') -and (@($back.Lines).Count -eq 2) -and ($back.Total -eq 7)
Write-Host ("protobuf 往返：" + $(if ($roundTrip) { "OK" } else { "FAIL" }) + "  bytes=" + $bytes.Length)

# ---- 2) 走一遍客户端订阅链路 ----
$infoLog = New-Object System.Collections.ArrayList
$infoAction = [Action[string]] { param($m) [void]$infoLog.Add($m); Write-Host ("  [ipc] " + $m) -ForegroundColor DarkGray }
$errorAction = [Action[string]] { param($m) Write-Host ("  [ipc][ERR] " + $m) -ForegroundColor Red }
$startOk = [bool]$bridge.GetMethod('StartClient').Invoke($null, @($infoAction, $errorAction))
# 服务端那条也订上：订阅本身就会把 HeroEventsRequest 登记进 protobuf 模型（Msg.Subscribe 内部做），
# 原来这步靠 CoopIpc.EnsureSerializable 手调，现在由真实订阅路径覆盖，断言更强。
$startServerEvents = [bool]$bridge.GetMethod('StartServer').Invoke($null, @($infoAction, $errorAction))

$brokerType = $commonAsm.GetType('Common.Messaging.MessageBroker', $true)
$broker = $brokerType.GetProperty('Instance', [System.Reflection.BindingFlags]'Static,Public').GetValue($null)
$brokerType.GetMethod('Publish').MakeGenericMethod($respType).Invoke($broker, @($null, $resp))

$updated = [string[]]$bridge.GetMethod('DrainUpdatedHeroes').Invoke($null, $null)
$gotArgs = @('hero_test_1', $null)
$gotOk = [bool]$bridge.GetMethod('TryGet').Invoke($null, $gotArgs)
$lineCount = if ($null -ne $gotArgs[1]) { @($gotArgs[1]).Count } else { 0 }
Write-Host ("StartClient() -> " + $startOk + "   DrainUpdatedHeroes=" + (@($updated) -join ',') + "   TryGet=" + $gotOk + "（" + $lineCount + " 行）")

# ---- 3) wire id ----
$mapperType = $commonAsm.GetType('Common.Serialization.SerializableTypeMapper', $true)
$mapper = [Activator]::CreateInstance($mapperType)
$tryGetId = $mapperType.GetMethod('TryGetId')
foreach ($type in @($reqType, $respType)) {
    $idArgs = New-Object object[] 2
    $idArgs[0] = $type
    $ok = [bool]$tryGetId.Invoke($mapper, $idArgs)
    Write-Host ("wire id(" + $type.Name + ") -> " + $(if ($ok) { $idArgs[1] } else { '<未注册>' }))
}

# ---- 4) 改外观消息 + 通道（AppearanceRequest/Response、AppearanceBridge）----
$appReqType = $ipcAsm.GetType('LivingCharacters.Ipc.AppearanceRequest', $true)
$appRespType = $ipcAsm.GetType('LivingCharacters.Ipc.AppearanceResponse', $true)
$appBridge = $ipcAsm.GetType('LivingCharacters.Ipc.AppearanceBridge', $true)

$appReq = [Activator]::CreateInstance($appReqType)
$appReq.HeroId = 'hero_face_1'
$appReq.Key1 = [uint64]1
$appReq.Key2 = [uint64]2
$appReq.Key3 = [uint64]3
$appReq.Key4 = [uint64]4
$appReq.Key5 = [uint64]5
$appReq.Key6 = [uint64]6
$appReq.Key7 = [uint64]7
$appReq.Key8 = [uint64]18446744073709551615
$appReq.Weight = [single]0.25
$appReq.Build = [single]0.75
$appMs = New-Object System.IO.MemoryStream
$model.Serialize($appMs, $appReq)
$appReqBack = $model.Deserialize((New-Object System.IO.MemoryStream(,$appMs.ToArray())), $null, $appReqType)
$appRoundTrip = ($appReqBack.HeroId -eq 'hero_face_1') `
    -and ($appReqBack.Key1 -eq 1) -and ($appReqBack.Key8 -eq [uint64]18446744073709551615) `
    -and ([math]::Abs($appReqBack.Weight - 0.25) -lt 0.0001) -and ([math]::Abs($appReqBack.Build - 0.75) -lt 0.0001)

$appResp = [Activator]::CreateInstance($appRespType)
$appResp.HeroId = 'hero_face_1'
$appResp.Ok = $false
$appResp.Reason = '这个人已经不在了'
$appRespMs = New-Object System.IO.MemoryStream
$model.Serialize($appRespMs, $appResp)
$appRespBack = $model.Deserialize((New-Object System.IO.MemoryStream(,$appRespMs.ToArray())), $null, $appRespType)
$appRoundTrip = $appRoundTrip -and ($appRespBack.HeroId -eq 'hero_face_1') -and (-not $appRespBack.Ok) -and ($appRespBack.Reason -eq '这个人已经不在了')

# 客户端：订阅应答 → 成功/失败都进队列 → Drain 取得到
$appStartClient = [bool]$appBridge.GetMethod('StartClient').Invoke($null, @($infoAction, $errorAction))
$brokerType.GetMethod('Publish').MakeGenericMethod($appRespType).Invoke($broker, @($null, $appResp))
$failures = [string[]]$appBridge.GetMethod('DrainFailures').Invoke($null, $null)
$appResp2 = [Activator]::CreateInstance($appRespType)
$appResp2.HeroId = 'hero_face_2'
$appResp2.Ok = $true
$appResp2.Reason = ''
$brokerType.GetMethod('Publish').MakeGenericMethod($appRespType).Invoke($broker, @($null, $appResp2))
$appliedIds = [string[]]$appBridge.GetMethod('DrainApplied').Invoke($null, $null)
$clientOk = $appStartClient -and (@($failures).Count -eq 1) -and ($failures[0] -eq 'hero_face_1|这个人已经不在了') `
    -and (@($appliedIds).Count -eq 1) -and ($appliedIds[0] -eq 'hero_face_2')

# 服务端：订阅请求 → ApplyPending 在"游戏线程"里调 applier → 回包（这里没有网络，只要 applier 被调到）
$appStartServer = [bool]$appBridge.GetMethod('StartServer').Invoke($null, @($infoAction, $errorAction))
# `Publish(source, message)` 的 source 就是回包用的对端（MessagePayload.Who）。真实联机里是 NetPeer，
# 这里没有网络，给个非 null 的占位对象即可（回包那一步 TrySendToPeer 会安全地返回 false）。
$fakePeer = New-Object object
$brokerType.GetMethod('Publish').MakeGenericMethod($appReqType).Invoke($broker, @($fakePeer, $appReq))
$queueCount = @($appBridge.GetField('Queue', $flags).GetValue($null)).Count
Write-Host ("  StartServer=" + $appStartServer + "  请求入队=" + $queueCount)
$applied = New-Object System.Collections.ArrayList
$applierType = [System.Func`5].MakeGenericType(@([string], [uint64[]], [single], [single], [string]))
$applier = [System.Management.Automation.LanguagePrimitives]::ConvertTo(
    {
        param($id, $keys, $w, $b)
        [void]$applied.Add(($id + ':' + $keys.Length + ':' + $w + ':' + $b))
        return $null
    }, $applierType)
$handled = [int]$appBridge.GetMethod('ApplyPending').Invoke($null, @($applier))
$serverOk = $appStartServer -and ($handled -eq 1) -and (@($applied).Count -eq 1) -and ($applied[0] -like 'hero_face_1:8:*')
Write-Host ("  服务端诊断：StartServer=" + $appStartServer + "  ApplyPending 处理=" + $handled + "  applier 收到=" + (@($applied) -join ','))
Write-Host ("改外观消息：protobuf 往返=" + $appRoundTrip + "  客户端订阅=" + $clientOk + "  服务端处理=" + $serverOk + "  回包=" + (@($failures) -join ','))
foreach ($type in @($appReqType, $appRespType)) {
    $idArgs = New-Object object[] 2
    $idArgs[0] = $type
    $ok = [bool]$tryGetId.Invoke($mapper, $idArgs)
    Write-Host ("wire id(" + $type.Name + ") -> " + $(if ($ok) { $idArgs[1] } else { '<未注册>' }))
}

$pass = $roundTrip -and $mainClean -and ($null -ne $transport) -and $legacyGone -and $noBareNet -and $startOk -and $startServerEvents -and ($updated -contains 'hero_test_1') -and $gotOk -and ($lineCount -eq 2) `
    -and $appRoundTrip -and $clientOk -and $serverOk
if ($pass) {
    Write-Host "PASS: 主 DLL 无 Coop 依赖；卫星无 CoopIpc/LiteNetLib/GameInterface（收发只走 Transport→CoopBridge.Msg）；事件消息可序列化、MessageBroker 订阅→缓存→Drain 链路可用；改外观消息可序列化、服务端处理与客户端回包链路可用" -ForegroundColor Green
    exit 0
}
Write-Host "FAIL: 事件通道自检未通过" -ForegroundColor Red
exit 1
