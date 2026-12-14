param(
    [switch]$SkipBuild
)

# CalradiaKingdomExpansion build script
#   powershell -NoProfile -ExecutionPolicy Bypass -File mods\CalradiaKingdomExpansion\build.ps1
#
# 合并模组：先调两个源模组各自的 build.ps1，再把两份逻辑汇编进 stage。
# 资产（AssetPackages / Assets / GUI / Music / SceneObj / Videos）不在 stage 里，
# 安装时由 install.ps1 从 coop-assets\CalradiaKingdomExpansion 挂目录联接。

$ErrorActionPreference = 'Stop'

$src    = $PSScriptRoot
$modOut = Join-Path $src 'stage\CalradiaKingdomExpansion'
$rho    = Join-Path $src '..\RhodokDLC'
$amz    = Join-Path $src '..\AmazonKingdom'

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'

Write-Host '--- RhodokDLC ---' -ForegroundColor Cyan
& (Join-Path $rho 'build.ps1') -SkipBuild:$SkipBuild
if ($LASTEXITCODE -ne 0) { throw "RhodokDLC build failed ($LASTEXITCODE)" }

Write-Host '--- AmazonKingdom ---' -ForegroundColor Cyan
& (Join-Path $amz 'build.ps1') -SkipBuild:$SkipBuild
if ($LASTEXITCODE -ne 0) { throw "AmazonKingdom build failed ($LASTEXITCODE)" }

Write-Host '--- marker ---' -ForegroundColor Cyan
$dotnet = & (Join-Path $src '..\..\tools\find-dotnet.ps1')
$markerOut = Join-Path $src 'out'
& $dotnet build (Join-Path $src 'CalradiaKingdomExpansion.csproj') -c Release -o $markerOut --nologo
if ($LASTEXITCODE -ne 0) { throw "marker build failed ($LASTEXITCODE)" }
$markerDll = Join-Path $markerOut 'CalradiaKingdomExpansion.dll'
if (-not (Test-Path -LiteralPath $markerDll)) { throw "marker dll missing: $markerDll" }

$rhoBin = Join-Path $rho 'stage\RhodokDLC\bin'
$amzBin = Join-Path $amz 'stage\AmazonKingdom\bin'
foreach ($p in @(
        (Join-Path $rhoBin 'Win64_Shipping_Client\RhodokDLC.dll'),
        (Join-Path $amzBin 'Win64_Shipping_Client\AmazonKingdom.dll'),
        (Join-Path $rhoBin 'Win64_Shipping_Client\CoopSync.dll'))) {
    if (-not (Test-Path -LiteralPath $p)) { throw "源 stage 缺文件，先跑对应 build.ps1: $p" }
}

if (Test-Path $modOut) { Remove-Item $modOut -Recurse -Force }
foreach ($bin in @('Win64_Shipping_Client', 'Win64_Shipping_Server')) {
    New-Item -ItemType Directory -Force -Path (Join-Path $modOut "bin\$bin") | Out-Null
    Copy-Item (Join-Path $rhoBin "Win64_Shipping_Client\RhodokDLC.dll")     (Join-Path $modOut "bin\$bin") -Force
    Copy-Item (Join-Path $amzBin "Win64_Shipping_Client\AmazonKingdom.dll") (Join-Path $modOut "bin\$bin") -Force
    Copy-Item (Join-Path $rhoBin "Win64_Shipping_Client\CoopSync.dll")      (Join-Path $modOut "bin\$bin") -Force
    Copy-Item $markerDll (Join-Path $modOut "bin\$bin") -Force
}

Copy-Item (Join-Path $src 'ModuleTemplate\SubModule.xml') $modOut
Copy-Item (Join-Path $src 'README.md') (Join-Path $modOut '安装说明.txt')

robocopy (Join-Path $src 'ModuleTemplate\ModuleData') (Join-Path $modOut 'ModuleData') /E /NFL /NDL /NJH /NJS /R:1 /W:1 | Out-Null
if ($LASTEXITCODE -ge 8) { throw "copy ModuleData failed ($LASTEXITCODE)" }

Write-Output "module assembled: $modOut"
Get-ChildItem $modOut -Recurse -File | ForEach-Object { "{0}`t{1}" -f $_.FullName.Substring($modOut.Length + 1), $_.Length }
