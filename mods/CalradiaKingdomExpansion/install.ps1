param(
    [ValidateSet('client', 'server', 'both')]
    [string]$Target = 'both',
    [switch]$Uninstall,
    [string]$BannerlordRoot = '',
    [string]$ServerRoot = '',
    [string]$AssetRoot = ''
)

# CalradiaKingdomExpansion 安装脚本
#   逻辑层（stage）拷进模块目录，资产层挂目录联接（junction）到 coop-assets\CalradiaKingdomExpansion。
#   客户端：bin + ModuleData（含 DistanceCaches）+ AssetPackages / Assets / GUI / Music / SceneObj。
#   服务端：bin + ModuleData（含 DistanceCaches）+ SceneObj（不装客户端贴图/GUI/音频，避免原生崩溃）。
#   不要挂 AssetSources 与 RuntimeDataCache（出现 AssetSources 会让引擎改读无像素 stub）。

$ErrorActionPreference = 'Stop'

$src = $PSScriptRoot
$stage = Join-Path $src 'stage\CalradiaKingdomExpansion'
$workspace = [System.IO.Path]::GetFullPath((Join-Path $src '..\..\..\..'))

if (-not $AssetRoot) { $AssetRoot = Join-Path $workspace 'coop-assets\CalradiaKingdomExpansion' }
if (-not $BannerlordRoot) {
    $BannerlordRoot = if ($env:BANNERLORD_ROOT) { $env:BANNERLORD_ROOT } else { 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord' }
}
if (-not $ServerRoot) {
    $ServerRoot = if ($env:COOP_SERVER_ROOT) { $env:COOP_SERVER_ROOT } else { Join-Path $workspace 'COOP 1.5.7\DedicatedServer-v019' }
}

$clientAssetDirs = @('AssetPackages', 'Assets', 'GUI', 'Music', 'SceneObj')

function Remove-Link {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return }
    $item = Get-Item -LiteralPath $Path -Force
    if ($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) {
        # rmdir 只删联接本身；PowerShell 5.1 的 Remove-Item -Recurse 可能穿透联接删资产库。
        cmd /c rmdir "$Path" | Out-Null
    }
}

function Assert-NotLocked {
    param([string]$Dir)
    foreach ($sub in @('bin\Win64_Shipping_Client\CalradiaKingdomExpansion.dll', 'bin\Win64_Shipping_Server\CalradiaKingdomExpansion.dll')) {
        $p = Join-Path $Dir $sub
        if (-not (Test-Path -LiteralPath $p)) { continue }
        try {
            $fs = [System.IO.File]::Open($p, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
            $fs.Close()
        }
        catch {
            throw "目标 DLL 正被占用（请先退出游戏或专用服务器）：$p"
        }
    }
}

function Remove-Module {
    param([string]$Dir)
    if (-not (Test-Path -LiteralPath $Dir)) { return }
    Assert-NotLocked $Dir
    # 先把顶层、ModuleData 与 SceneObj 下的所有目录联接全部摘干净，再删普通文件。
    foreach ($sub in @('', 'ModuleData', 'SceneObj')) {
        $scan = if ($sub) { Join-Path $Dir $sub } else { $Dir }
        if (-not (Test-Path -LiteralPath $scan)) { continue }
        $scanItem = Get-Item -LiteralPath $scan -Force
        if ($scanItem.Attributes -band [System.IO.FileAttributes]::ReparsePoint) {
            Remove-Link $scan
            continue
        }
        Get-ChildItem -LiteralPath $scan -Force -ErrorAction SilentlyContinue | ForEach-Object {
            if ($_.Attributes -band [System.IO.FileAttributes]::ReparsePoint) {
                Remove-Link $_.FullName
            }
        }
    }
    Remove-Item -LiteralPath $Dir -Recurse -Force
}

function New-Link {
    param([string]$Link, [string]$TargetPath)
    if (-not (Test-Path -LiteralPath $TargetPath)) { throw "资产目录不存在：$TargetPath（先跑 tools\sync-upstream.ps1）" }
    cmd /c mklink /J "$Link" "$TargetPath" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "挂联接失败：$Link" }
}

function Install-Module {
    param([string]$Dir, [string]$Role)
    if (-not (Test-Path $stage)) { throw "先跑 build.ps1：$stage 不存在" }
    Remove-Module $Dir
    New-Item -ItemType Directory -Path $Dir -Force | Out-Null
    Copy-Item (Join-Path $stage '*') $Dir -Recurse -Force

    if ($Role -eq 'client') {
        foreach ($d in $clientAssetDirs) { New-Link (Join-Path $Dir $d) (Join-Path $AssetRoot $d) }
        New-Link (Join-Path $Dir 'ModuleData\DistanceCaches') (Join-Path $AssetRoot 'ModuleData\DistanceCaches')
    }
    else {
        # 服务端必须也挂 DistanceCaches，否则新定居点（亚马逊/罗多克）会缓存未命中，
        # 退回原生 Scene.GetPathBetweenAIFaces 在无头服务端触发 0xC0000005。
        New-Link (Join-Path $Dir 'ModuleData\DistanceCaches') (Join-Path $AssetRoot 'ModuleData\DistanceCaches')
        # 服务端把精简场景 Main_map_ds 映射为 SceneObj\Main_map，保证文件夹名与 scene.xscene 内 name="Main_map" 一致。
        $sceneRoot = Join-Path $Dir 'SceneObj'
        New-Item -ItemType Directory -Path $sceneRoot -Force | Out-Null
        New-Link (Join-Path $sceneRoot 'Main_map') (Join-Path $AssetRoot 'SceneObj\Main_map_ds')
    }

    Write-Output "installed ($Role): $Dir"
    Get-ChildItem -LiteralPath $Dir | ForEach-Object {
        $link = if ($_.Attributes -band [System.IO.FileAttributes]::ReparsePoint) { ' -> ' + $_.Target } else { '' }
        '  {0}{1}' -f $_.Name, $link
    }
}

$entries = @()
if ($Target -eq 'client' -or $Target -eq 'both') {
    $entries += @{ Role = 'client'; Dir = (Join-Path $BannerlordRoot 'Modules\CalradiaKingdomExpansion') }
}
if ($Target -eq 'server' -or $Target -eq 'both') {
    $entries += @{ Role = 'server'; Dir = (Join-Path $ServerRoot 'engine\Modules\CalradiaKingdomExpansion') }
}

foreach ($entry in $entries) {
    if ($Uninstall) {
        Remove-Module $entry.Dir
        Write-Output "removed ($($entry.Role)): $($entry.Dir)"
    }
    else {
        Install-Module -Dir $entry.Dir -Role $entry.Role
    }
}
