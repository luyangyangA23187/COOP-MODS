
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

# 主 DLL 不得引用 Coop；服务端模块扫描会在依赖就绪前失败。
$mainAsm = [System.Reflection.Assembly]::LoadFrom($ModDll)
$mainRefs = @($mainAsm.GetReferencedAssemblies() | ForEach-Object { $_.Name })
$mainClean = ($mainRefs -notcontains 'Common') -and ($mainRefs -notcontains 'protobuf-net')
Write-Host ("主 DLL 是否还引用 Coop 程序集：Common=" + ($mainRefs -contains 'Common') + "  protobuf-net=" + ($mainRefs -contains 'protobuf-net') + "  -> " + $(if ($mainClean) { "干净" } else { "有问题" }))

$notifierType = $mainAsm.GetType('LivingCharacters.ClientNotifierBehavior', $true)
$serverActionType = $mainAsm.GetType('LivingCharacters.ClientNotifierBehavior+ServerAction', $true)
$formatAction = $notifierType.GetMethod('TryFormatAction', [System.Reflection.BindingFlags]'Static,NonPublic')
$actionTextOk = $null -ne $formatAction
$actionSpacingOk = $true
$defendTextOk = $true
foreach ($kind in @('drive_revenge', 'drive_hunt', 'drive_reinforce', 'drive_defend',
                    'tp_reinforce', 'tp_chivalry', 'tp_revenge', 'tp_betray', 'tp_loot', 'revenge_oath')) {
    $item = [Activator]::CreateInstance($serverActionType)
    $item.Kind = $kind
    $item.ActorId = 'missing_actor'
    $item.TargetId = 'missing_target'
    $item.ExtraId = 'missing_extra'
    $item.PlaceId = ''
    $formatArgs = New-Object object[] 3
    $formatArgs[0] = $item
    $shown = [bool]$formatAction.Invoke($null, $formatArgs)
    $message = [string]$formatArgs[1]
    if (-not $shown -or [string]::IsNullOrEmpty($message) -or -not $message.StartsWith('【')) {
        $actionTextOk = $false
        Write-Host ('  文案缺失：' + $kind) -ForegroundColor Red
    }
    if ($message -match '\s') {
        $actionSpacingOk = $false
        Write-Host ('  文案含多余空白：' + $kind + ' -> ' + $message) -ForegroundColor Red
    }
    if ($kind -eq 'drive_defend') {
        $defendTextOk = $message.Contains('正率军回防') -and -not $message.Contains('故土')
        if (-not $defendTextOk) { Write-Host ('  回防文案仍不合格：' + $message) -ForegroundColor Red }
    }
}
$spyItem = [Activator]::CreateInstance($serverActionType)
$spyItem.Kind = 'tp_spy'
$spyItem.ActorId = 'missing_actor'
$spyArgs = New-Object object[] 3
$spyArgs[0] = $spyItem
$spyBlocked = -not [bool]$formatAction.Invoke($null, $spyArgs)
Write-Host ('客户端战报文案：十类齐全=' + $actionTextOk + '；无多余空白=' + $actionSpacingOk + '；回防表述直白=' + $defendTextOk + '；间谍不播=' + $spyBlocked)

# 战报范围必须在本客户端入队前过滤：本势力 / 交战 / 同盟，且检查事件全部参与者与回防据点。
$notifierSource = Get-Content -LiteralPath (Join-Path $repo 'mods\LivingCharacters\Client\ClientNotifierBehavior.cs') -Raw
$actionScopeOk = $true
foreach ($contract in @(
    'if (!IsActionRelevant(actorId, targetId, extraId, placeId))',
    'faction == playerFaction',
    'faction.IsAtWarWith(playerFaction)',
    'playerKingdom.AlliedKingdoms',
    'IsRelatedHero(actorId, playerFaction)',
    'IsRelatedHero(targetId, playerFaction)',
    'IsRelatedHero(extraId, playerFaction)',
    'IsRelatedFaction(settlement.MapFaction, playerFaction)')) {
    if (-not $notifierSource.Contains($contract)) {
        $actionScopeOk = $false
        Write-Host ('  战报势力过滤缺失：' + $contract) -ForegroundColor Red
    }
}
Write-Host ('客户端战报范围：仅本势力/交战/同盟=' + $actionScopeOk)

$ipcAsm = [System.Reflection.Assembly]::LoadFrom($IpcDll)
$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$bridge = $ipcAsm.GetType('LivingCharacters.Ipc.EventsBridge', $true)
$respType = $ipcAsm.GetType('LivingCharacters.Ipc.HeroEventsResponse', $true)
$reqType = $ipcAsm.GetType('LivingCharacters.Ipc.HeroEventsRequest', $true)
$seedRespType = $ipcAsm.GetType('LivingCharacters.Ipc.PersonalitySeedResponse', $true)
$seedReqType = $ipcAsm.GetType('LivingCharacters.Ipc.PersonalitySeedRequest', $true)
$actionType = $ipcAsm.GetType('LivingCharacters.Ipc.CharacterActionBroadcast', $true)

# 卫星只能通过 Transport 转调 CoopBridge.Msg；引用 LiteNetLib/GameInterface 会绕过中间层。
$transport = $ipcAsm.GetType('LivingCharacters.Ipc.Transport', $true)
$legacyGone = ($null -eq $ipcAsm.GetType('LivingCharacters.Ipc.CoopIpc', $false))
$ipcRefs = @($ipcAsm.GetReferencedAssemblies() | ForEach-Object { $_.Name })
$noBareNet = ($ipcRefs -notcontains 'LiteNetLib') -and ($ipcRefs -notcontains 'GameInterface')
Write-Host ('卫星结构：Transport=' + ($null -ne $transport) + '  CoopIpc 已删=' + $legacyGone + '  无 LiteNetLib/GameInterface=' + $noBareNet) -ForegroundColor DarkGray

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

# 高位为 1 的 64 位种子必须按十六进制字符串无损往返。
$seedResp = [Activator]::CreateInstance($seedRespType)
$seedResp.Mode = 1
$seedResp.Seed = 'fedcba9876543210'
$seedResp.Version = 1
$seedStream = New-Object System.IO.MemoryStream
$model.Serialize($seedStream, $seedResp)
$seedBytes = $seedStream.ToArray()
$seedBack = $model.Deserialize((New-Object System.IO.MemoryStream(,$seedBytes)), $null, $seedRespType)
$seedRoundTrip = ($seedBack.Mode -eq 1) -and ($seedBack.Seed -eq 'fedcba9876543210') -and ($seedBack.Version -eq 1)
Write-Host ("种子 protobuf 往返：" + $(if ($seedRoundTrip) { "OK" } else { "FAIL" }) + "  bytes=" + $seedBytes.Length)

# 服务端不得发送拼好的中文；客户端必须按本地 id 查名拼句。
$action = [Activator]::CreateInstance($actionType)
$action.Kind = 'tp_betray'
$action.ActorId = 'hero_third'
$action.TargetId = 'hero_betrayed'
$action.ExtraId = 'hero_joined'
$action.PlaceId = ''
$actionStream = New-Object System.IO.MemoryStream
$model.Serialize($actionStream, $action)
$actionBytes = $actionStream.ToArray()
$actionBack = $model.Deserialize((New-Object System.IO.MemoryStream(,$actionBytes)), $null, $actionType)
$actionRoundTrip = ($actionBack.Kind -eq 'tp_betray') -and ($actionBack.ActorId -eq 'hero_third') `
    -and ($actionBack.TargetId -eq 'hero_betrayed') -and ($actionBack.ExtraId -eq 'hero_joined') `
    -and ($actionBack.PlaceId -eq '')
Write-Host ("行为播报 protobuf 往返：" + $(if ($actionRoundTrip) { "OK" } else { "FAIL" }) + "  bytes=" + $actionBytes.Length)

$infoLog = New-Object System.Collections.ArrayList
$infoAction = [Action[string]] { param($m) [void]$infoLog.Add($m); Write-Host ("  [ipc] " + $m) -ForegroundColor DarkGray }
$errorAction = [Action[string]] { param($m) Write-Host ("  [ipc][ERR] " + $m) -ForegroundColor Red }
$startOk = [bool]$bridge.GetMethod('StartClient').Invoke($null, @($infoAction, $errorAction))
# 服务端那条也订上：订阅本身就会把 HeroEventsRequest 登记进 protobuf 模型（Msg.Subscribe 内部做），
# 所以这里走真实订阅路径而不是手调注册。
$startServerEvents = [bool]$bridge.GetMethod('StartServer').Invoke($null, @($infoAction, $errorAction))

$brokerType = $commonAsm.GetType('Common.Messaging.MessageBroker', $true)
$broker = $brokerType.GetProperty('Instance', [System.Reflection.BindingFlags]'Static,Public').GetValue($null)
$brokerType.GetMethod('Publish').MakeGenericMethod($respType).Invoke($broker, @($null, $resp))

$updated = [string[]]$bridge.GetMethod('DrainUpdatedHeroes').Invoke($null, $null)
$gotArgs = @('hero_test_1', $null)
$gotOk = [bool]$bridge.GetMethod('TryGet').Invoke($null, $gotArgs)
$lineCount = if ($null -ne $gotArgs[1]) { @($gotArgs[1]).Count } else { 0 }
Write-Host ("StartClient() -> " + $startOk + "   DrainUpdatedHeroes=" + (@($updated) -join ',') + "   TryGet=" + $gotOk + "（" + $lineCount + " 行）")

# Poller 只排队，主线程 Drain 按 peer 应答；应答必须由 TryTake 单次消费。
$seedPeer = New-Object object
$seedReq = [Activator]::CreateInstance($seedReqType)
$seedReq.Protocol = 1
$brokerType.GetMethod('Publish').MakeGenericMethod($seedReqType).Invoke($broker, @($seedPeer, $seedReq))
$seedDrainArgs = New-Object object[] 1
$seedRequestCount = [int]$bridge.GetMethod('DrainSeedRequests').Invoke($null, $seedDrainArgs)
$seedRequestOk = ($seedRequestCount -eq 1) -and ([object]::ReferenceEquals($seedDrainArgs[0][0], $seedPeer))
$brokerType.GetMethod('Publish').MakeGenericMethod($seedRespType).Invoke($broker, @($null, $seedResp))
$seedTakeArgs = New-Object object[] 3
$seedTakeOk = [bool]$bridge.GetMethod('TryTakeSeed').Invoke($null, $seedTakeArgs)
$seedTakeOk = $seedTakeOk -and ($seedTakeArgs[0] -eq 1) -and ($seedTakeArgs[1] -eq 'fedcba9876543210') -and ($seedTakeArgs[2] -eq 1)
$seedTakeSecond = [bool]$bridge.GetMethod('TryTakeSeed').Invoke($null, (New-Object object[] 3))
Write-Host ("世界种子请求/应答：request=" + $seedRequestOk + " response=" + $seedTakeOk + " 只消费一次=" + (-not $seedTakeSecond))

# 行为播报：网络回调只入队，DrainActions 交给主 DLL 后必须只消费一次，字段顺序与 IpcBridge 对齐。
$brokerType.GetMethod('Publish').MakeGenericMethod($actionType).Invoke($broker, @($null, $action))
$actionRows = [string[][]]$bridge.GetMethod('DrainActions').Invoke($null, $null)
$actionDrainOk = ($actionRows.Length -eq 1) -and ($actionRows[0].Length -eq 5) `
    -and ($actionRows[0][0] -eq 'tp_betray') -and ($actionRows[0][1] -eq 'hero_third') `
    -and ($actionRows[0][2] -eq 'hero_betrayed') -and ($actionRows[0][3] -eq 'hero_joined') `
    -and ($actionRows[0][4] -eq '')
$actionRowsSecond = [string[][]]$bridge.GetMethod('DrainActions').Invoke($null, $null)
$actionDrainOnce = $actionRowsSecond.Length -eq 0
Write-Host ("行为播报订阅/Drain：fields=" + $actionDrainOk + " 只消费一次=" + $actionDrainOnce)

$bridge.GetMethod('ResetAll').Invoke($null, $null)
$startClientAgain = [bool]$bridge.GetMethod('StartClient').Invoke($null, @($infoAction, $errorAction))
$startServerAgain = [bool]$bridge.GetMethod('StartServer').Invoke($null, @($infoAction, $errorAction))
$reconnectPeer = New-Object object
$reconnectReq = [Activator]::CreateInstance($reqType)
$reconnectReq.HeroId = 'hero_second_session'
$brokerType.GetMethod('Publish').MakeGenericMethod($reqType).Invoke($broker, @($reconnectPeer, $reconnectReq))
$reconnectDrainArgs = [object[]]@($null, $null)
$reconnectCount = [int]$bridge.GetMethod('DrainRequests').Invoke($null, $reconnectDrainArgs)
$bootstrapRaw = [System.IO.File]::ReadAllText((Join-Path $repo 'mods\LivingCharacters\Server\ServerBootstrap.cs'))
$subModuleRaw = [System.IO.File]::ReadAllText((Join-Path $repo 'mods\LivingCharacters\SubModule.cs'))
$ipcIndex = $bootstrapRaw.IndexOf('bool ipcOk = IpcBridge.TryInstallServer();')
$installedIndex = $bootstrapRaw.IndexOf('if (Installed)')
$bootstrapReconnectOk = $ipcIndex -ge 0 -and $installedIndex -gt $ipcIndex `
    -and $bootstrapRaw.Contains('if (!ipcOk)') -and $subModuleRaw.Contains('_bootstrap.Rearm()')
$reconnectOk = $startClientAgain -and $startServerAgain -and $reconnectCount -eq 1 -and $bootstrapReconnectOk
Write-Host ("第二会话 IPC：客户端=" + $startClientAgain + " 服务端=" + $startServerAgain +
    " 单请求入队=" + $reconnectCount + " bootstrap 接线=" + $bootstrapReconnectOk)

$historyRaw = [System.IO.File]::ReadAllText((Join-Path $repo 'mods\LivingCharacters\Client\EncyclopediaHistoryPatch.cs'))
$requestIndex = $historyRaw.IndexOf('IpcBridge.Request(heroId);')
$cacheIndex = $historyRaw.IndexOf('IpcBridge.TryGet(heroId, out lines)')
$cacheRefreshOk = $requestIndex -ge 0 -and $cacheIndex -gt $requestIndex
Write-Host ('百科有缓存时也先进入桥内冷却请求=' + $cacheRefreshOk)

$mapperType = $commonAsm.GetType('Common.Serialization.SerializableTypeMapper', $true)
$mapper = [Activator]::CreateInstance($mapperType)
$tryGetId = $mapperType.GetMethod('TryGetId')
foreach ($type in @($reqType, $respType, $seedReqType, $seedRespType, $actionType)) {
    $idArgs = New-Object object[] 2
    $idArgs[0] = $type
    $ok = [bool]$tryGetId.Invoke($mapper, $idArgs)
    Write-Host ("wire id(" + $type.Name + ") -> " + $(if ($ok) { $idArgs[1] } else { '<未注册>' }))
}

$legacyTypes = @('LivingCharacters.Ipc.AppearanceBridge', 'LivingCharacters.Ipc.AppearanceRequest',
                 'LivingCharacters.Ipc.AppearanceResponse', 'LivingCharacters.Ipc.EquipmentBridge',
                 'LivingCharacters.Ipc.EquipmentRequest', 'LivingCharacters.Ipc.EquipmentResponse',
                 'LivingCharacters.Ipc.EquipmentApplied')
$bridgeGone = $true
foreach ($name in $legacyTypes) {
    if ($null -ne $ipcAsm.GetType($name, $false)) { $bridgeGone = $false; Write-Host ('  仍然存在：' + $name) -ForegroundColor Red }
}

$movedTypes = @('LivingCharacters.SyncCommands', 'LivingCharacters.EquipmentRules',
                'LivingCharacters.EquipmentServer', 'LivingCharacters.EquipmentHook',
                'LivingCharacters.EquipmentCommands', 'LivingCharacters.EquipmentSpec',
                'LivingCharacters.EquipmentOverwriteGuard', 'LivingCharacters.AppearanceServer',
                'LivingCharacters.PerkResetServer')
$movedTypesGone = $true
foreach ($name in $movedTypes) {
    if ($null -ne $mainAsm.GetType($name, $false)) { $movedTypesGone = $false; Write-Host ('  旧类型仍然存在：' + $name) -ForegroundColor Red }
}
Write-Host ('旧桥已删除=' + $bridgeGone + '；角色状态写命令已全部迁出=' + $movedTypesGone)

$pass = $roundTrip -and $seedRoundTrip -and $actionRoundTrip -and $mainClean -and $actionTextOk -and $actionSpacingOk -and $defendTextOk -and $spyBlocked -and $actionScopeOk -and ($null -ne $transport) -and $legacyGone -and $noBareNet `
    -and $startOk -and $startServerEvents -and ($updated -contains 'hero_test_1') -and $gotOk `
    -and ($lineCount -eq 2) -and $seedRequestOk -and $seedTakeOk -and (-not $seedTakeSecond) `
    -and $actionDrainOk -and $actionDrainOnce -and $bridgeGone -and $movedTypesGone -and $reconnectOk -and $cacheRefreshOk
if ($pass) {
    Write-Host 'PASS: 主 DLL 无 Coop 依赖；事件、世界状态与行为播报的序列化、订阅、排队和缓存链路可用；旧角色状态写功能已迁出。' -ForegroundColor Green
    exit 0
}
Write-Host 'FAIL: 事件/世界状态通道或迁移边界自检未通过' -ForegroundColor Red
exit 1
