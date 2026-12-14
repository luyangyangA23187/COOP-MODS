param(
    [ValidateSet('client', 'server', 'both')][string]$Target = 'both',
    [string]$ClientRoot = $env:BANNERLORD_ROOT,
    [string]$ServerRoot = $env:COOP_SERVER_ROOT,
    [switch]$NoAssets,
    [switch]$Uninstall
)

# 安装 CalradiaKingdomExpansion 的「逻辑」到游戏模块目录，并用目录联接挂上 coop-assets 里的「资产」。
#   powershell -File mods\CalradiaKingdomExpansion\install.ps1                 # 双端
#   powershell -File mods\CalradiaKingdomExpansion\install.ps1 -Target client  # 只装客户端
#   powershell -File mods\CalradiaKingdomExpansion\install.ps1 -Uninstall      # 卸载（摘联接 + 删模块目录，资产库不动）
#
# 只覆盖 SubModule.xml / ModuleData / bin；资产目录不拷贝、不删除，
# 已存在的真实资产目录会被跳过（不覆盖），联接由 coop-assets\link-assets.ps1 维护。

$ErrorActionPreference = 'Stop'

$src    = $PSScriptRoot
$stage  = Join-Path $src 'stage\CalradiaKingdomExpansion'
$assets = Join-Path $src '..\..\..\..\coop-assets'
$linker = Join-Path $assets 'link-assets.ps1'
# assets.txt 里 ! 前缀的目录只进发行包、不挂进模块目录（AssetSources 会让专用服务器 Rgl 崩溃）
$skipAssets = @()
$assetsTxt = Join-Path $src 'assets.txt'
if (Test-Path $assetsTxt) {
    $skipAssets = @(Get-Content $assetsTxt -Encoding UTF8 | ForEach-Object { $_.Trim() } | Where-Object { $_ -like '!*' } | ForEach-Object { $_.Substring(1) })
}
$id     = 'CalradiaKingdomExpansion'

if (-not (Test-Path (Join-Path $stage 'bin\Win64_Shipping_Client\RhodokDLC.dll')) -or
    -not (Test-Path (Join-Path $stage 'bin\Win64_Shipping_Client\AmazonKingdom.dll'))) {
    throw "没有编译产物，先跑 build.ps1: $stage"
}
if (-not (Test-Path $linker)) {
    throw "找不到资产挂载脚本: $linker"
}

if ([string]::IsNullOrWhiteSpace($ClientRoot)) {
    $ClientRoot = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord'
}
if ([string]::IsNullOrWhiteSpace($ServerRoot)) {
    $ServerRoot = Join-Path $src '..\..\..\DedicatedServer-v019'
}

$targets = @()
if ($Target -eq 'client' -or $Target -eq 'both') {
    $targets += @{ Name = 'client'; ModuleDir = (Join-Path $ClientRoot "Modules\$id") }
}
if ($Target -eq 'server' -or $Target -eq 'both') {
    $targets += @{ Name = 'server'; ModuleDir = (Join-Path $ServerRoot "engine\Modules\$id") }
}

foreach ($t in $targets) {
    $moduleDir = [System.IO.Path]::GetFullPath($t.ModuleDir)
    Write-Host "=== $($t.Name): $moduleDir ===" -ForegroundColor Cyan

    if ($Uninstall) {
        # 只删自己的模块目录：先摘联接（不跟随），再校验 SubModule.xml 的 Id，最后删目录。
        if (-not (Test-Path -LiteralPath $moduleDir)) {
            Write-Host '  不存在，跳过'
            continue
        }
        $sub = Join-Path $moduleDir 'SubModule.xml'
        if (-not (Test-Path -LiteralPath $sub)) { throw "缺 SubModule.xml，不是我们的模块目录，拒绝删除: $moduleDir" }
        $found = ([xml][System.IO.File]::ReadAllText($sub)).Module.Id
        if ($found -ne $id) { throw "SubModule.xml 的 Id 是 '$found'，拒绝删除: $moduleDir" }
        & $linker -AssetSet $id -ModuleDir $moduleDir -Remove
        if ($t.Name -eq 'client') {
            # 摘掉 Amazon_Kingdom 别名（上游 tpac 运行时读 <游戏>\Modules\Amazon_Kingdom\AssetSources）
            $aliasRoot = Join-Path $ClientRoot 'Modules\Amazon_Kingdom'
            $aliasLink = Join-Path $aliasRoot 'AssetSources'
            if (Test-Path -LiteralPath $aliasLink) { cmd /c rmdir "$aliasLink" | Out-Null }
            if ((Test-Path -LiteralPath $aliasRoot) -and -not (Get-ChildItem -LiteralPath $aliasRoot -Force)) {
                Remove-Item -LiteralPath $aliasRoot -Force
            }
        }
        Remove-Item -LiteralPath $moduleDir -Recurse -Force
        Write-Host '  已卸载（逻辑 + 联接；coop-assets 里的资产未动）'
        continue
    }

    if (-not (Test-Path (Join-Path $moduleDir '..'))) {
        throw "游戏模块目录不存在，先确认路径: $moduleDir"
    }
    New-Item -ItemType Directory -Force -Path $moduleDir | Out-Null

    Copy-Item (Join-Path $stage 'SubModule.xml') (Join-Path $moduleDir 'SubModule.xml') -Force

    # /XJ：不跟随联接，避免把资产库当成待镜像目录删掉
    robocopy (Join-Path $stage 'bin') (Join-Path $moduleDir 'bin') /MIR /XJ /NFL /NDL /NJH /NJS /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "copy bin failed ($LASTEXITCODE): $moduleDir" }
    robocopy (Join-Path $stage 'ModuleData') (Join-Path $moduleDir 'ModuleData') /MIR /XJ /NFL /NDL /NJH /NJS /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "copy ModuleData failed ($LASTEXITCODE): $moduleDir" }

    if (-not $NoAssets) {
        # 恒用 -Replace：解压过首装包时把真实资产目录删掉、换回联接；资产库那份永远权威
        & $linker -AssetSet $id -ModuleDir $moduleDir -Replace -Skip $skipAssets

        if ($t.Name -eq 'client') {
            # 上游亚马逊 tpac 里烘焙的是 $BASE/Modules/Amazon_Kingdom/AssetSources/GauntletUI/<png>，
            # 引擎运行时按这个路径读源图。模块改名后该目录不存在，必须建回这个别名联接，
            # 否则亚马逊的两个精灵分类整类加载失败（创角/百科/自定义战斗全黑）。
            $aliasRoot = Join-Path $ClientRoot 'Modules\Amazon_Kingdom'
            $aliasLink = Join-Path $aliasRoot 'AssetSources'
            New-Item -ItemType Directory -Force -Path $aliasRoot | Out-Null
            if (-not (Test-Path -LiteralPath $aliasLink)) {
                cmd /c mklink /J "$aliasLink" "$(Join-Path $assets "$id\AssetSources")" | Out-Null
            }
        }
    }

    foreach ($dll in @('RhodokDLC.dll', 'AmazonKingdom.dll', 'CoopSync.dll')) {
        $hash = (Get-FileHash (Join-Path $moduleDir "bin\Win64_Shipping_Client\$dll") -Algorithm SHA256).Hash
        Write-Host ("  {0,-20} sha256 = {1}..." -f $dll, $hash.Substring(0, 16))
    }
    Get-ChildItem $moduleDir -Force | Where-Object { $_.Attributes -band [System.IO.FileAttributes]::ReparsePoint } | ForEach-Object {
        Write-Host ("  junction   " + $_.Name + " -> " + ($_.Target -join ','))
    }
}

Write-Host 'done.' -ForegroundColor Green
