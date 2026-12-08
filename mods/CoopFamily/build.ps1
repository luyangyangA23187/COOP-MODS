# CoopFamily build script (ASCII only, PS 5.1 safe)
#   powershell -NoProfile -ExecutionPolicy Bypass -File mods\CoopFamily\build.ps1
#
# Single target: netstandard2.0 -> ONE DLL for both client and dedicated server.
# (Runtime split is CoopBridge.Env.IsServer / IsClient; Harmony comes from Coop.)
#
# Output goes to stage\CoopFamily\, copy the whole folder into Modules\.

$ErrorActionPreference = 'Stop'

$src    = $PSScriptRoot
$stage  = Join-Path $src 'stage\CoopFamily'
$dotnet = & (Join-Path $src '..\..\tools\find-dotnet.ps1')

Write-Host "== build ==" -ForegroundColor Cyan
Write-Host "dotnet: $dotnet" -ForegroundColor DarkGray
& $dotnet build (Join-Path $src 'CoopFamily.csproj') -c Release --nologo -v minimal
if ($LASTEXITCODE -ne 0) { throw "build failed" }

$dll = Join-Path $src 'bin\Release\netstandard2.0\CoopFamily.dll'
if (-not (Test-Path $dll)) { throw "output missing: $dll" }

Write-Host "== stage ==" -ForegroundColor Cyan
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'bin\Win64_Shipping_Client') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'bin\Win64_Shipping_Server') | Out-Null

Copy-Item (Join-Path $src 'ModuleTemplate\SubModule.xml') (Join-Path $stage 'SubModule.xml')
# 双端同一份文件：Coop 校验的是模块 id + 版本，不是哈希。
Copy-Item $dll (Join-Path $stage 'bin\Win64_Shipping_Client\CoopFamily.dll')
Copy-Item $dll (Join-Path $stage 'bin\Win64_Shipping_Server\CoopFamily.dll')

# 同步信封：全仓共用的自定义消息类型（libs\CoopSync）。运行时 SyncKernel 反射加载它，
# 缺这份 DLL 时同步会静默停用（日志里只有 "消息通道还没就绪"），所以这里必须一起拷，且两端同文件。
$syncProj = Join-Path $src '..\..\libs\CoopSync\CoopSync.csproj'
$syncDll  = Join-Path $src '..\..\libs\CoopSync\bin\Release\CoopSync.dll'
$syncDotnet = & (Join-Path $src '..\..\tools\find-dotnet.ps1')
& $syncDotnet build $syncProj -c Release --nologo -v quiet | Out-Null
if ($LASTEXITCODE -ne 0) { throw "CoopSync build failed ($LASTEXITCODE)" }
if (-not (Test-Path $syncDll)) { throw "CoopSync.dll missing: $syncDll" }
Copy-Item $syncDll (Join-Path (Join-Path $stage 'bin\Win64_Shipping_Client') 'CoopSync.dll') -Force
Copy-Item $syncDll (Join-Path (Join-Path $stage 'bin\Win64_Shipping_Server') 'CoopSync.dll') -Force

$readme = Join-Path $src 'release-docs\安装说明.txt'
if (Test-Path $readme) { Copy-Item $readme (Join-Path $stage '安装说明.txt') }

$clientHash = (Get-FileHash (Join-Path $stage 'bin\Win64_Shipping_Client\CoopFamily.dll') -Algorithm SHA256).Hash
$serverHash = (Get-FileHash (Join-Path $stage 'bin\Win64_Shipping_Server\CoopFamily.dll') -Algorithm SHA256).Hash
if ($clientHash -ne $serverHash) { throw "client/server DLL mismatch: $clientHash vs $serverHash" }

Get-ChildItem $stage -Recurse -File | ForEach-Object {
    "{0,10}  {1}" -f $_.Length, $_.FullName.Substring($stage.Length + 1)
}

Write-Host ("dll sha256: " + $clientHash) -ForegroundColor DarkGray
Write-Host "== done ==" -ForegroundColor Green
