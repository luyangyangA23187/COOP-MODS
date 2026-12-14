# LivingCharacters build (ASCII only, PS 5.1 safe)
#   powershell -NoProfile -ExecutionPolicy Bypass -File mods\LivingCharacters\build.ps1
# Output: stage\LivingCharacters\
#
# Single target: netstandard2.0. The SAME LivingCharacters.dll goes to
# bin\Win64_Shipping_Client and bin\Win64_Shipping_Server (runtime splits on
# CoopBridge.Env.IsServer). The script asserts both staged copies are identical.

$ErrorActionPreference = 'Stop'

$src    = $PSScriptRoot
$stage  = Join-Path $src 'stage\LivingCharacters'
$dotnet = & (Join-Path $src '..\..\tools\find-dotnet.ps1')

Write-Host '== build ==' -ForegroundColor Cyan
Write-Host "dotnet: $dotnet" -ForegroundColor DarkGray
& $dotnet build (Join-Path $src 'LivingCharacters.csproj') -c Release --nologo -v minimal
if ($LASTEXITCODE -ne 0) { throw 'build failed' }

$dllMain = Join-Path $src 'bin\Release\LivingCharacters.dll'
if (-not (Test-Path $dllMain)) { throw "output missing: $dllMain" }

Write-Host '== stage ==' -ForegroundColor Cyan
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
$clientBin = Join-Path $stage 'bin\Win64_Shipping_Client'
$serverBin = Join-Path $stage 'bin\Win64_Shipping_Server'
New-Item -ItemType Directory -Force -Path $clientBin | Out-Null
New-Item -ItemType Directory -Force -Path $serverBin | Out-Null

Copy-Item (Join-Path $src 'ModuleTemplate\SubModule.xml') (Join-Path $stage 'SubModule.xml')
Copy-Item $dllMain (Join-Path $clientBin 'LivingCharacters.dll')
Copy-Item $dllMain (Join-Path $serverBin 'LivingCharacters.dll')

# Client-only UI satellite: it references UIExtenderEx/Harmony, so it must live in the
# client bin only. SubModule.xml marks the entry DedicatedServerType=none; the server
# has no such file and skips it.
Write-Host '== client-ui ==' -ForegroundColor Cyan
$uiProj = Join-Path $src 'ClientUi\LivingCharacters.ClientUi.csproj'
& $dotnet build $uiProj -c Release --nologo -v quiet | Out-Null
if ($LASTEXITCODE -ne 0) { throw "client-ui build failed ($LASTEXITCODE)" }
$uiDll = Join-Path $src 'ClientUi\bin\Release\LivingCharacters.ClientUi.dll'
if (-not (Test-Path $uiDll)) { throw "client-ui output missing: $uiDll" }
Copy-Item $uiDll (Join-Path $clientBin 'LivingCharacters.ClientUi.dll') -Force

# 同步信封：全仓共用的自定义消息类型（libs\CoopSync）。运行时 SyncKernel 反射加载它，
# 缺这份 DLL 时同步会静默停用（日志里只有 "消息通道还没就绪"），所以这里必须一起拷，且两端同文件。
$syncProj = Join-Path $src '..\..\libs\CoopSync\CoopSync.csproj'
$syncDll  = Join-Path $src '..\..\libs\CoopSync\bin\Release\CoopSync.dll'
$syncDotnet = & (Join-Path $src '..\..\tools\find-dotnet.ps1')
& $syncDotnet build $syncProj -c Release --nologo -v quiet | Out-Null
if ($LASTEXITCODE -ne 0) { throw "CoopSync build failed ($LASTEXITCODE)" }
if (-not (Test-Path $syncDll)) { throw "CoopSync.dll missing: $syncDll" }
Copy-Item $syncDll (Join-Path $clientBin 'CoopSync.dll') -Force
Copy-Item $syncDll (Join-Path $serverBin 'CoopSync.dll') -Force

# Hard requirement: both sides are byte-identical single-target DLLs.
$hClient = (Get-FileHash (Join-Path $clientBin 'LivingCharacters.dll') -Algorithm SHA256).Hash
$hServer = (Get-FileHash (Join-Path $serverBin 'LivingCharacters.dll') -Algorithm SHA256).Hash
if ($hClient -ne $hServer) { throw "client/server DLL differ: $hClient vs $hServer" }

Get-ChildItem $stage -Recurse -File | ForEach-Object {
    '{0,10}  {1}' -f $_.Length, $_.FullName.Substring($stage.Length + 1)
}
Write-Host "LivingCharacters.dll SHA256: $hClient" -ForegroundColor DarkGray

Write-Host '== done ==' -ForegroundColor Green
