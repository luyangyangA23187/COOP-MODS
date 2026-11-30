param(
    [switch]$SkipBuild
)

# MultipleFix 构建脚本
#   powershell -NoProfile -ExecutionPolicy Bypass -File mods\MultipleFix\build.ps1
#
# 单目标 netstandard2.0：同一份 DLL 同时放到 Client / Server 两个 bin 目录
# （本模块没有服务端专属代码，服务端和客户端跑的是同一份逻辑）。

$ErrorActionPreference = 'Stop'

$src    = $PSScriptRoot
$proj   = Join-Path $src 'MultipleFix.csproj'
$outDir = Join-Path $src 'out'
$modOut = Join-Path $src 'stage\MultipleFix'

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'

if (-not $SkipBuild) {
    $dotnet = & (Join-Path $src '..\..\tools\find-dotnet.ps1')
    Write-Host "dotnet: $dotnet" -ForegroundColor DarkGray
    & $dotnet build $proj -c Release -o $outDir --nologo
    if ($LASTEXITCODE -ne 0) { throw "build failed with exit code $LASTEXITCODE" }
}

$dll = Join-Path $outDir 'MultipleFix.dll'
if (-not (Test-Path $dll)) { throw "output dll missing: $dll" }

if (Test-Path $modOut) { Remove-Item $modOut -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'bin\Win64_Shipping_Client') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'bin\Win64_Shipping_Server') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'ModuleData') | Out-Null

Copy-Item $dll (Join-Path $modOut 'bin\Win64_Shipping_Client\MultipleFix.dll')
Copy-Item $dll (Join-Path $modOut 'bin\Win64_Shipping_Server\MultipleFix.dll')
Copy-Item (Join-Path $src 'ModuleTemplate\SubModule.xml') $modOut
Copy-Item (Join-Path $src 'ModuleTemplate\ModuleData\fix_config.txt') (Join-Path $modOut 'ModuleData')
Copy-Item (Join-Path $src 'README.md') (Join-Path $modOut '安装说明.txt')

Write-Output "module assembled: $modOut"
Get-ChildItem $modOut -Recurse -File | ForEach-Object { "{0}`t{1}" -f $_.FullName.Substring($modOut.Length + 1), $_.Length }
