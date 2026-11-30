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

# Event channel: separate assembly, the only place referencing Coop's Common/protobuf-net
# (see docs). Main DLL loads it dynamically once Common is in the AppDomain.
& $dotnet build (Join-Path $src 'Ipc\LivingCharacters.Ipc.csproj') -c Release --nologo -v minimal
if ($LASTEXITCODE -ne 0) { throw 'ipc build failed' }

$dllMain = Join-Path $src 'bin\Release\LivingCharacters.dll'
$dllIpc  = Join-Path $src 'Ipc\bin\Release\LivingCharacters.Ipc.dll'
if (-not (Test-Path $dllMain)) { throw "output missing: $dllMain" }
if (-not (Test-Path $dllIpc))  { throw "output missing: $dllIpc" }

Write-Host '== stage ==' -ForegroundColor Cyan
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
$clientBin = Join-Path $stage 'bin\Win64_Shipping_Client'
$serverBin = Join-Path $stage 'bin\Win64_Shipping_Server'
New-Item -ItemType Directory -Force -Path $clientBin | Out-Null
New-Item -ItemType Directory -Force -Path $serverBin | Out-Null

Copy-Item (Join-Path $src 'ModuleTemplate\SubModule.xml') (Join-Path $stage 'SubModule.xml')
Copy-Item $dllMain (Join-Path $clientBin 'LivingCharacters.dll')
Copy-Item $dllMain (Join-Path $serverBin 'LivingCharacters.dll')
Copy-Item $dllIpc  (Join-Path $clientBin 'LivingCharacters.Ipc.dll')
Copy-Item $dllIpc  (Join-Path $serverBin 'LivingCharacters.Ipc.dll')

# Hard requirement: both sides are byte-identical single-target DLLs.
$hClient = (Get-FileHash (Join-Path $clientBin 'LivingCharacters.dll') -Algorithm SHA256).Hash
$hServer = (Get-FileHash (Join-Path $serverBin 'LivingCharacters.dll') -Algorithm SHA256).Hash
if ($hClient -ne $hServer) { throw "client/server DLL differ: $hClient vs $hServer" }
$hIpcClient = (Get-FileHash (Join-Path $clientBin 'LivingCharacters.Ipc.dll') -Algorithm SHA256).Hash
$hIpcServer = (Get-FileHash (Join-Path $serverBin 'LivingCharacters.Ipc.dll') -Algorithm SHA256).Hash
if ($hIpcClient -ne $hIpcServer) { throw "client/server Ipc DLL differ: $hIpcClient vs $hIpcServer" }

Get-ChildItem $stage -Recurse -File | ForEach-Object {
    '{0,10}  {1}' -f $_.Length, $_.FullName.Substring($stage.Length + 1)
}
Write-Host "LivingCharacters.dll SHA256: $hClient" -ForegroundColor DarkGray
Write-Host "LivingCharacters.Ipc.dll SHA256: $hIpcClient" -ForegroundColor DarkGray

Write-Host '== done ==' -ForegroundColor Green
