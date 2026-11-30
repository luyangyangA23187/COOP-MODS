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

# ---- 4) 装备/外观已改走 SyncKernel 命令（自定义消息与两个桥都已删除）----
# 2026-12-01 改造：Coop 自己会对 Equipment._itemSlots 的每次写入逐槽广播
# （EquipmentCollectionPatches → ItemSlotsArrayUpdated → NetworkUpdateItemSlots），
# 所以自建的装备同步（EquipmentSync/EquipmentSnapshotSync/CoopWriteGuard/EquipmentBridge）与
# 外观桥（AppearanceBridge/AppearanceMessages）全部删除，改成两条 C 命令：
#   equip.set / appearance.set —— 客户端提交、服务端校验归属后在游戏线程应用并回执。
# 这里断言的就是这两条命令的名字、归属规则（纯静态、无游戏类型）和服务端入口的形状。
$legacyTypes = @('LivingCharacters.Ipc.AppearanceBridge', 'LivingCharacters.Ipc.AppearanceRequest',
                 'LivingCharacters.Ipc.AppearanceResponse', 'LivingCharacters.Ipc.EquipmentBridge',
                 'LivingCharacters.Ipc.EquipmentRequest', 'LivingCharacters.Ipc.EquipmentResponse',
                 'LivingCharacters.Ipc.EquipmentApplied')
$bridgeGone = $true
foreach ($name in $legacyTypes) {
    if ($null -ne $ipcAsm.GetType($name, $false)) { $bridgeGone = $false; Write-Host ('  仍然存在：' + $name) -ForegroundColor Red }
}

$rulesReport = New-Object System.Collections.ArrayList
function Check-Rule([string]$label, [bool]$actual, [bool]$expected) {
    if ($actual -ne $expected) {
        Write-Host ('  FAIL ' + $label + ' -> ' + $actual + '（应为 ' + $expected + '）') -ForegroundColor Red
        return $false
    }
    [void]$rulesReport.Add($label)
    return $true
}

$syncCommands = $mainAsm.GetType('LivingCharacters.SyncCommands', $false)
$equipKind = if ($null -ne $syncCommands) { [string]$syncCommands.GetField('EquipSet', $flags).GetValue($null) } else { '<缺失>' }
$appearKind = if ($null -ne $syncCommands) { [string]$syncCommands.GetField('AppearanceSet', $flags).GetValue($null) } else { '<缺失>' }
$equipRules = $mainAsm.GetType('LivingCharacters.EquipmentRules', $false)
$equipCanEdit = if ($null -ne $equipRules) { $equipRules.GetMethod('CanEdit', $flags) } else { $null }
$appearRules = $mainAsm.GetType('LivingCharacters.AppearanceRules', $false)
$appearCanEdit = if ($null -ne $appearRules) { $appearRules.GetMethod('CanEdit', $flags) } else { $null }

$rulesOk = ($null -ne $syncCommands) -and ($equipKind -eq 'equip.set') -and ($appearKind -eq 'appearance.set')
if (-not $rulesOk) { Write-Host ('  FAIL 命令名：EquipSet=' + $equipKind + '  AppearanceSet=' + $appearKind) -ForegroundColor Red }
if (($null -eq $equipCanEdit) -or ($null -eq $appearCanEdit)) {
    $rulesOk = $false
    Write-Host '  FAIL EquipmentRules.CanEdit / AppearanceRules.CanEdit 不存在' -ForegroundColor Red
} else {
    # 装备归属：本人、或自己当队长的队伍成员；别人队伍里的英雄不行。
    $rulesOk = $rulesOk -and (Check-Rule 'equip.self' ([bool]$equipCanEdit.Invoke($null, @('hero_a', 'hero_a', $null))) $true)
    $rulesOk = $rulesOk -and (Check-Rule 'equip.partyMember' ([bool]$equipCanEdit.Invoke($null, @('hero_a', 'hero_b', 'hero_a'))) $true)
    $rulesOk = $rulesOk -and (Check-Rule 'equip.foreign' ([bool]$equipCanEdit.Invoke($null, @('hero_a', 'hero_b', 'hero_c'))) $false)
    $rulesOk = $rulesOk -and (Check-Rule 'equip.noPlayer' ([bool]$equipCanEdit.Invoke($null, @($null, 'hero_b', 'hero_c'))) $false)
    $rulesOk = $rulesOk -and (Check-Rule 'equip.noTarget' ([bool]$equipCanEdit.Invoke($null, @('hero_a', '', 'hero_a'))) $false)
    # 外观归属：本人或同家族；别人的家族不行。
    $rulesOk = $rulesOk -and (Check-Rule 'appear.self' ([bool]$appearCanEdit.Invoke($null, @('hero_a', 'hero_a', $false))) $true)
    $rulesOk = $rulesOk -and (Check-Rule 'appear.sameClan' ([bool]$appearCanEdit.Invoke($null, @('hero_a', 'hero_b', $true))) $true)
    $rulesOk = $rulesOk -and (Check-Rule 'appear.foreign' ([bool]$appearCanEdit.Invoke($null, @('hero_a', 'hero_b', $false))) $false)
    $rulesOk = $rulesOk -and (Check-Rule 'appear.noPlayer' ([bool]$appearCanEdit.Invoke($null, @('', 'hero_b', $true))) $false)
}

$equipServer = $mainAsm.GetType('LivingCharacters.EquipmentServer', $false)
$appearServer = $mainAsm.GetType('LivingCharacters.AppearanceServer', $false)
$equipApply = if ($null -ne $equipServer) { $equipServer.GetMethod('Apply', $flags) } else { $null }
$appearApply = if ($null -ne $appearServer) { $appearServer.GetMethod('Apply', $flags) } else { $null }
$installOk = ($null -ne $equipServer) -and ($null -ne $equipServer.GetMethod('Install', $flags)) -and ($null -ne $appearServer) -and ($null -ne $appearServer.GetMethod('Install', $flags))
$applyOk = ($null -ne $equipApply) -and ($null -ne $appearApply) -and $installOk
if ($applyOk) {
    $ep = @($equipApply.GetParameters())
    $ap = @($appearApply.GetParameters())
    $applyOk = ($ep.Count -eq 2) -and ($ep[0].ParameterType -eq [string]) -and ($ep[1].ParameterType -eq [string]) `
        -and ($equipApply.ReturnType -eq [string]) `
        -and ($ap.Count -eq 4) -and ($ap[0].ParameterType -eq [string]) `
        -and ($ap[1].ParameterType -eq [uint64[]]) -and ($ap[2].ParameterType -eq [single]) `
        -and ($ap[3].ParameterType -eq [single]) -and ($appearApply.ReturnType -eq [string])
}
Write-Host ('装备/外观命令：EquipSet=' + $equipKind + '  AppearanceSet=' + $appearKind)
Write-Host ('  归属规则通过 ' + @($rulesReport).Count + ' 例：' + (@($rulesReport) -join '  '))
Write-Host ('  旧桥与旧消息已删除=' + $bridgeGone + '   服务端 Apply/Install 形状对得上=' + $applyOk)
if (-not $applyOk) { Write-Host '  FAIL EquipmentServer/AppearanceServer 的 Apply/Install 形状不对' -ForegroundColor Red }

$pass = $roundTrip -and $mainClean -and ($null -ne $transport) -and $legacyGone -and $noBareNet -and $startOk -and $startServerEvents -and ($updated -contains 'hero_test_1') -and $gotOk -and ($lineCount -eq 2) `
    -and $rulesOk -and $bridgeGone -and $applyOk
if ($pass) {
    Write-Host "PASS: 主 DLL 无 Coop 依赖；卫星无 CoopIpc/LiteNetLib/GameInterface（收发只走 Transport→CoopBridge.Msg）；事件消息可序列化、MessageBroker 订阅→缓存→Drain 链路可用；装备/外观已改走 equip.set / appearance.set（旧桥与旧消息已删除，归属规则与两个服务端入口形状正确）" -ForegroundColor Green
    exit 0
}
Write-Host "FAIL: 事件通道自检未通过" -ForegroundColor Red
exit 1
