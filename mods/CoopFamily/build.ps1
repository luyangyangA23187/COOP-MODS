# CoopFamily 构建脚本（ASCII only, PS 5.1 safe）
#   powershell -NoProfile -ExecutionPolicy Bypass -File mods\CoopFamily\build.ps1
#
# 双目标：
#   netstandard2.0 -> 客户端（.NET Framework 4.7.2 也能加载；Harmony 走反射）
#   net6.0         -> 专用服务器（编译期引用 Coop 自带的 0Harmony，做真正的补丁）
#
# 产物落在 stage\CoopFamily\，可直接整目录拷到 Modules\ 下。

$ErrorActionPreference = 'Stop'

$src    = $PSScriptRoot
$stage  = Join-Path $src 'stage\CoopFamily'
$dotnet = & (Join-Path $src '..\..\tools\find-dotnet.ps1')

Write-Host "== build ==" -ForegroundColor Cyan
Write-Host "dotnet: $dotnet" -ForegroundColor DarkGray
& $dotnet build (Join-Path $src 'CoopFamily.csproj') -c Release --nologo -v minimal
if ($LASTEXITCODE -ne 0) { throw "build failed" }

$dllClient = Join-Path $src 'bin\Release\netstandard2.0\CoopFamily.dll'
$dllServer = Join-Path $src 'bin\Release\net6.0\CoopFamily.dll'
if (-not (Test-Path $dllClient)) { throw "output missing: $dllClient" }
if (-not (Test-Path $dllServer)) { throw "output missing: $dllServer" }

Write-Host "== stage ==" -ForegroundColor Cyan
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'bin\Win64_Shipping_Client') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'bin\Win64_Shipping_Server') | Out-Null

Copy-Item (Join-Path $src 'ModuleTemplate\SubModule.xml') (Join-Path $stage 'SubModule.xml')
Copy-Item $dllClient (Join-Path $stage 'bin\Win64_Shipping_Client\CoopFamily.dll')
Copy-Item $dllServer (Join-Path $stage 'bin\Win64_Shipping_Server\CoopFamily.dll')

$readme = Join-Path $src 'release-docs\安装说明.txt'
if (Test-Path $readme) { Copy-Item $readme (Join-Path $stage '安装说明.txt') }

Get-ChildItem $stage -Recurse -File | ForEach-Object {
    "{0,10}  {1}" -f $_.Length, $_.FullName.Substring($stage.Length + 1)
}

Write-Host "== done ==" -ForegroundColor Green
