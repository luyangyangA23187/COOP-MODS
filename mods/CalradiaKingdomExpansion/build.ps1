param(
    [switch]$SkipBuild
)

# CalradiaKingdomExpansion 构建脚本
#   powershell -NoProfile -ExecutionPolicy Bypass -File mods\CalradiaKingdomExpansion\build.ps1
#
# 单目标 netstandard2.0：同一份 DLL 同时进 Client 与 Server 的 bin。
# 产物只含逻辑层（SubModule.xml + ModuleData + bin）；资产在 coop-assets\CalradiaKingdomExpansion，
# 由 install.ps1 挂目录联接。

$ErrorActionPreference = 'Stop'

$src    = $PSScriptRoot
$proj   = Join-Path $src 'CalradiaKingdomExpansion.csproj'
$outDir = Join-Path $src 'out'
$modOut = Join-Path $src 'stage\CalradiaKingdomExpansion'

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'

if (-not $SkipBuild) {
    $dotnet = & (Join-Path $src '..\..\tools\find-dotnet.ps1')
    Write-Host "dotnet: $dotnet" -ForegroundColor DarkGray
    & $dotnet build $proj -c Release -o $outDir --nologo
    if ($LASTEXITCODE -ne 0) { throw "build failed with exit code $LASTEXITCODE" }
}

$dll = Join-Path $outDir 'CalradiaKingdomExpansion.dll'
if (-not (Test-Path $dll)) { throw "output dll missing: $dll" }

if (Test-Path $modOut) { Remove-Item $modOut -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'bin\Win64_Shipping_Client') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'bin\Win64_Shipping_Server') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'ModuleData') | Out-Null

Copy-Item $dll (Join-Path $modOut 'bin\Win64_Shipping_Client\CalradiaKingdomExpansion.dll')
Copy-Item $dll (Join-Path $modOut 'bin\Win64_Shipping_Server\CalradiaKingdomExpansion.dll')
Copy-Item (Join-Path $src 'ModuleTemplate\SubModule.xml') $modOut
Copy-Item (Join-Path $src 'ModuleTemplate\ModuleData\*') (Join-Path $modOut 'ModuleData') -Recurse -Force

Write-Output "module assembled: $modOut"
