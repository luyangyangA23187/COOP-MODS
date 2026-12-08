# 把 stage\LivingCharacters 装到「客户端」和「专用服务器」两处。
#
#   powershell -File mods\LivingCharacters\install.ps1            # 两边都装
#   powershell -File mods\LivingCharacters\install.ps1 -ClientOnly
#   powershell -File mods\LivingCharacters\install.ps1 -Check     # 只看现在的哈希
#
# 注意：
#   · 游戏 / 专用服务器**运行中会锁住 DLL**，先关掉再装；
#   · 两边的 DLL 必须是同一个构建（Coop 会校验模块 id + 版本，DLL 不一致会加入失败/行为不一致）；
#   · 这里只复制文件，不改任何配置。

param(
    [string]$BannerlordRoot = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$ServerRoot = 'D:\Games\steam\steamapps\workshop\content\261550\3770450698\DedicatedServer',
    [switch]$ClientOnly,
    [switch]$ServerOnly,
    [switch]$Check
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$stage = Join-Path $repo 'stage\LivingCharacters'
if (-not (Test-Path $stage)) {
    $stage = Join-Path $PSScriptRoot 'stage\LivingCharacters'
}
if (-not (Test-Path $stage)) { throw "stage 目录不存在，先跑 mods\LivingCharacters\build.ps1" }

$clientModule = Join-Path $BannerlordRoot 'Modules\LivingCharacters'
$serverModule = Join-Path $ServerRoot 'engine\Modules\LivingCharacters'

function Show-Hash([string]$path) {
    if (-not (Test-Path $path)) { return "  (缺失) $path" }
    $f = Get-Item $path
    $h = (Get-FileHash $path -Algorithm SHA256).Hash.Substring(0, 16)
    return ("  {0,7}  {1}  {2}" -f $f.Length, $h, $path)
}

$clientDll = Join-Path $stage 'bin\Win64_Shipping_Client\LivingCharacters.dll'
$serverDll = Join-Path $stage 'bin\Win64_Shipping_Server\LivingCharacters.dll'
$clientIpc = Join-Path $stage 'bin\Win64_Shipping_Client\LivingCharacters.Ipc.dll'
$serverIpc = Join-Path $stage 'bin\Win64_Shipping_Server\LivingCharacters.Ipc.dll'
# 跨端同步消息（equip.set / appearance.set / perk.reset 都靠它）。必须和主 DLL 放在同一个 bin 目录里，
# 模块加载期 `SyncKernel` 会从主 DLL 所在目录 `Assembly.LoadFrom` 它；漏了这一份，同步命令全变空操作。
$clientSync = Join-Path $stage 'bin\Win64_Shipping_Client\CoopSync.dll'
$serverSync = Join-Path $stage 'bin\Win64_Shipping_Server\CoopSync.dll'
$subModule = Join-Path $stage 'SubModule.xml'

if (-not (Test-Path -LiteralPath $clientSync) -or -not (Test-Path -LiteralPath $serverSync)) {
    throw "stage 里缺 CoopSync.dll（先跑 tools\build-all.ps1 -Only LivingCharacters）"
}

if ($Check) {
    Write-Host '== stage ==' -ForegroundColor Cyan
    Show-Hash $clientDll | Write-Host
    Show-Hash $serverDll | Write-Host
    Show-Hash $clientSync | Write-Host
    Write-Host '== 客户端 ==' -ForegroundColor Cyan
    Show-Hash (Join-Path $clientModule 'bin\Win64_Shipping_Client\LivingCharacters.dll') | Write-Host
    Show-Hash (Join-Path $clientModule 'bin\Win64_Shipping_Client\LivingCharacters.Ipc.dll') | Write-Host
    Show-Hash (Join-Path $clientModule 'bin\Win64_Shipping_Client\CoopSync.dll') | Write-Host
    Write-Host '== 服务端 ==' -ForegroundColor Cyan
    Show-Hash (Join-Path $serverModule 'bin\Win64_Shipping_Server\LivingCharacters.dll') | Write-Host
    Show-Hash (Join-Path $serverModule 'bin\Win64_Shipping_Server\LivingCharacters.Ipc.dll') | Write-Host
    Show-Hash (Join-Path $serverModule 'bin\Win64_Shipping_Server\CoopSync.dll') | Write-Host
    exit 0
}

function Install-Side([string]$label, [string]$moduleDir, [string]$dll, [string]$ipc, [string]$sync, [string]$binSub) {
    $targetBin = Join-Path $moduleDir $binSub
    New-Item -ItemType Directory -Force -Path $targetBin | Out-Null
    Copy-Item -LiteralPath $dll -Destination (Join-Path $targetBin 'LivingCharacters.dll') -Force
    if (Test-Path $ipc) {
        Copy-Item -LiteralPath $ipc -Destination (Join-Path $targetBin 'LivingCharacters.Ipc.dll') -Force
    }
    Copy-Item -LiteralPath $sync -Destination (Join-Path $targetBin 'CoopSync.dll') -Force
    Copy-Item -LiteralPath $subModule -Destination (Join-Path $moduleDir 'SubModule.xml') -Force
    Write-Host ("已安装 " + $label + " -> " + $moduleDir) -ForegroundColor Green
}

try {
    if (-not $ServerOnly) { Install-Side '客户端' $clientModule $clientDll $clientIpc $clientSync 'bin\Win64_Shipping_Client' }
    if (-not $ClientOnly) { Install-Side '服务端' $serverModule $serverDll $serverIpc $serverSync 'bin\Win64_Shipping_Server' }
} catch [System.IO.IOException] {
    Write-Host ""
    Write-Host ("DLL 被占用（游戏或专用服务器还在跑）：" + $_.Exception.Message) -ForegroundColor Red
    Write-Host "先把游戏和 DedicatedServer 都关掉，再跑一次这个脚本。" -ForegroundColor Yellow
    exit 1
}

Write-Host ""
Write-Host '== 安装后核对 ==' -ForegroundColor Cyan
Write-Host '  注意：客户端是 netstandard2.0、服务端是 net6.0，**两个哈希本来就不同**，别拿哈希互相比较。' -ForegroundColor DarkGray
Write-Host '  Coop 校验的是 SubModule.xml 里的模块 id + Version（两边必须都是 v0.1.0）。' -ForegroundColor DarkGray
Show-Hash (Join-Path $clientModule 'bin\Win64_Shipping_Client\LivingCharacters.dll') | Write-Host
Show-Hash (Join-Path $clientModule 'bin\Win64_Shipping_Client\CoopSync.dll') | Write-Host
Show-Hash (Join-Path $serverModule 'bin\Win64_Shipping_Server\LivingCharacters.dll') | Write-Host
Show-Hash (Join-Path $serverModule 'bin\Win64_Shipping_Server\CoopSync.dll') | Write-Host
exit 0
