param(
    [string]$ModDll = ''
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrEmpty($ModDll)) {
    $ModDll = Join-Path $repo 'mods\LivingCharacters\stage\LivingCharacters\bin\Win64_Shipping_Client\LivingCharacters.dll'
}
if (-not (Test-Path $ModDll)) {
    throw "LivingCharacters.dll not found: $ModDll (run mods\LivingCharacters\build.ps1 first)"
}

$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
Write-Host ("assembly: " + $asm.GetName().Name + " " + $asm.GetName().Version) -ForegroundColor DarkGray

$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
function Get-LoadedTypes($assembly) {
    try { return @($assembly.GetTypes()) }
    catch [System.Reflection.ReflectionTypeLoadException] {
        return @($_.Exception.Types | Where-Object { $null -ne $_ })
    }
}
$fail = New-Object System.Collections.Generic.List[string]
function Check($name, $cond, $detail) {
    if ($cond) {
        Write-Host ("  OK   " + $name) -ForegroundColor Green
    } else {
        Write-Host ("  FAIL " + $name + "  " + $detail) -ForegroundColor Red
        $fail.Add($name)
    }
}

Write-Host ''
Write-Host '== 1. 主 DLL 依赖面（不许引用 Coop / protobuf） ==' -ForegroundColor Cyan
$refNames = @($asm.GetReferencedAssemblies() | ForEach-Object { $_.Name })
$forbidden = @('Common', 'protobuf-net', '0Harmony', 'Coop', 'GameInterface', 'MonoMod')
foreach ($f in $forbidden) {
    $hit = @($refNames | Where-Object { $_ -eq $f -or $_ -like ($f + '.*') })
    Check ("不引用 " + $f) ($hit.Count -eq 0) ("实际引用: " + ($hit -join ', '))
}

Write-Host ''
Write-Host '== 2. 通道入口（LcSync） ==' -ForegroundColor Cyan
$syncType = $asm.GetType('LivingCharacters.LcSync', $false)
Check 'LcSync 类型存在' ($null -ne $syncType) '类型不存在'
if ($null -ne $syncType) {
    foreach ($m in @('TryInstallServer', 'TryInstallClient', 'TickServer', 'TickClient', 'Request',
                     'TryGet', 'DrainUpdatedHeroes', 'BroadcastAction', 'ResetSession')) {
        Check ("LcSync." + $m) ($null -ne $syncType.GetMethod($m, $flags)) '方法缺失'
    }
}

Write-Host ''
Write-Host '== 3. 旧 IPC 彻底移除 ==' -ForegroundColor Cyan
$ipcTypes = @(Get-LoadedTypes $asm | Where-Object { $_.FullName -like 'LivingCharacters.Ipc*' -or $_.Name -eq 'IpcBridge' })
Check '主 DLL 里没有 Ipc 类型' ($ipcTypes.Count -eq 0) (($ipcTypes | ForEach-Object { $_.FullName }) -join ', ')
$ipcDir = Join-Path $repo 'mods\LivingCharacters\Ipc'
Check 'Ipc\ 目录已删除' (-not (Test-Path $ipcDir)) $ipcDir
$stageDir = Split-Path -Parent $ModDll
Check 'stage 里没有 LivingCharacters.Ipc.dll' (-not (Test-Path (Join-Path $stageDir 'LivingCharacters.Ipc.dll'))) $stageDir

Write-Host ''
Write-Host '== 4. 内核回执带负载 ==' -ForegroundColor Cyan
$kernel = $asm.GetType('CoopBridge.Sync.SyncKernel', $false)
Check 'SyncKernel 类型存在' ($null -ne $kernel) '类型不存在'
if ($null -ne $kernel) {
    Check 'SyncKernel.SendEx' ($null -ne $kernel.GetMethod('SendEx', $flags)) '方法缺失'
    $exDelegate = @(Get-LoadedTypes $asm | Where-Object { $_.Name -eq 'SyncReplyHandlerEx' })
    Check 'SyncReplyHandlerEx 委托' ($exDelegate.Count -eq 1) ('命中 ' + $exDelegate.Count)
}

Write-Host ''
Write-Host '== 5. 调用点接线（源码断言） ==' -ForegroundColor Cyan
function ReadSrc($rel) { Get-Content -Raw -Encoding UTF8 (Join-Path $repo $rel) }
$sub = ReadSrc 'mods\LivingCharacters\SubModule.cs'
$boot = ReadSrc 'mods\LivingCharacters\Server\ServerBootstrap.cs'
$hist = ReadSrc 'mods\LivingCharacters\Client\EncyclopediaHistoryPatch.cs'
$sect = ReadSrc 'mods\LivingCharacters\Client\EncyclopediaSectionPatch.cs'
$act = ReadSrc 'mods\LivingCharacters\Server\ActionBroadcast.cs'
Check 'SubModule 每帧 TickServer' ($sub.Contains('LcSync.TickServer();')) '未接线'
Check 'SubModule 客户端安装步' ($sub.Contains('LcSync.TryInstallClient()')) '未接线'
Check 'SubModule 每帧 TickClient' ($sub.Contains('LcSync.TickClient()')) '未接线'
Check 'SubModule 会话重置' ($sub.Contains('LcSync.ResetSession()')) '未接线'
Check 'ServerBootstrap 安装服务端' ($boot.Contains('LcSync.TryInstallServer()')) '未接线'
Check '百科事件请求' ($hist.Contains('LcSync.Request(heroId);')) '未接线'
Check '百科事件取缓存' ($hist.Contains('LcSync.TryGet(heroId, out lines)')) '未接线'
Check '百科分区脏英雄' ($sect.Contains('LcSync.DrainUpdatedHeroes()')) '未接线'
Check '播报发送' ($act.Contains('LcSync.BroadcastAction(')) '未接线'
$left = @()
foreach ($rel in @('mods\LivingCharacters\SubModule.cs', 'mods\LivingCharacters\Server\ServerBootstrap.cs',
                   'mods\LivingCharacters\Server\ActionBroadcast.cs',
                   'mods\LivingCharacters\Client\EncyclopediaHistoryPatch.cs',
                   'mods\LivingCharacters\Client\EncyclopediaSectionPatch.cs')) {
    if ((ReadSrc $rel) -match 'IpcBridge') { $left += $rel }
}
Check '源码里没有 IpcBridge 残留' ($left.Count -eq 0) ($left -join ', ')

Write-Host ''
if ($fail.Count -eq 0) {
    Write-Host 'PASS: LC 跨端通道已全部走 SyncKernel，旧 IPC 卫星程序集与反射桥已移除' -ForegroundColor Green
    exit 0
}
Write-Host ('FAIL: ' + $fail.Count + ' 项失败：' + ($fail -join ' / ')) -ForegroundColor Red
exit 1
