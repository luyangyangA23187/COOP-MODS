param(
    [Parameter(Mandatory = $true)][string]$Mod,
    [switch]$SkipBuild
    ,
    # 只打资产包（<Mod>-v<ver>-assets.zip）：不重新构建、不读 stage 之外的东西，
    # 用于「逻辑没变、只有美术/音乐/语音变了」的更新。用户解压覆盖到 Modules\<Mod>\ 即可。
    [switch]$AssetsOnly,
    # 与上一版全量包做差集，额外产出 <Mod>-v<ver>-assets-delta.zip（只含 CRC 变化的资产）。
    [string]$DeltaFrom
)

# 单个模组的发行包（用户端「解压即用」，不跑脚本）：
#   <Mod>-v<ver>-coop.zip       默认包：只有逻辑（DLL/XML/SubModule.xml/安装说明），每次更新都发它
#   <Mod>-v<ver>-coop-full.zip  首装包：默认包 + assets.txt 列出的资产，只在首次安装/资产变更时发
# 两个包的根目录都是「模块目录」（RhodokDLC\SubModule.xml），解压到 Modules\ 即可。

$ErrorActionPreference = 'Stop'

if ($AssetsOnly) { $SkipBuild = $true }

$repo = Split-Path -Parent $PSScriptRoot
$modDir = Join-Path $repo "mods\$Mod"
if (-not (Test-Path $modDir)) { throw "module not found: $modDir" }

$subModule = Join-Path $modDir 'ModuleTemplate\SubModule.xml'
$version = $null
if (Test-Path $subModule) {
    $m = [regex]::Match((Get-Content $subModule -Raw -Encoding UTF8), '<Version value="v([^"]+)"')
    if ($m.Success) { $version = $m.Groups[1].Value }
}
if (-not $version) { throw "cannot read version from $subModule" }

if (-not $SkipBuild) {
    if ($PSVersionTable.PSEdition -eq 'Core') {
        & pwsh -NoProfile -File (Join-Path $modDir 'build.ps1')
    } else {
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $modDir 'build.ps1')
    }
    if ($LASTEXITCODE -ne 0) { throw "build failed" }
}

$stage = Join-Path $modDir "stage\$Mod"
if (-not (Test-Path $stage)) { throw "stage missing: $stage (run build.ps1)" }

$dist = Join-Path $repo 'dist'
$work = Join-Path $dist ("_pack_" + $Mod)
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Force -Path $work | Out-Null

Copy-Item -Path $stage -Destination $work -Recurse -Force
# 发行包给「只解压」的用户：不带 install.ps1/uninstall.ps1；安装说明.txt 由 build.ps1 放进 stage。

# 资产来源：coop-assets\<模块 Id>\<assets.txt 里列的名字>。
# 发行包里必须有资产（游戏只认模块目录内的 AssetPackages/Music/...），但资产不进 stage，
# 所以这里直接从资产库打进 zip，既不用复制 833MB，也保证逻辑包和资产包由同一份内容生成。
$assetRoot = $null
$assetsTxt = Join-Path $modDir 'assets.txt'
$assetLines = @()
if (Test-Path $assetsTxt) { $assetLines = Get-Content $assetsTxt -Encoding UTF8 }
# assets.txt 可写 set=<资产库目录名>（默认等于模块 Id）：模块 Id 与上游资产目录名不一致时用。
$setName = $Mod
foreach ($l in $assetLines) {
    $t = $l.Trim()
    if ($t.StartsWith('set=')) { $setName = $t.Substring(4).Trim() }
}
if ($env:COOP_ASSETS_ROOT) {
    $assetRoot = $env:COOP_ASSETS_ROOT
} else {
    $ws = Split-Path -Parent (Split-Path -Parent $repo)
    $assetRoot = Join-Path $ws "coop-assets\$setName"
}
$assetFiles = New-Object System.Collections.Generic.List[object]
if (Test-Path $assetsTxt) {
    foreach ($line in $assetLines) {
        $name = $line.Trim().TrimStart('!')
        if (-not $name -or $name.StartsWith('#') -or $name.StartsWith('set=')) { continue }
        $p = Join-Path $assetRoot $name
        if (-not (Test-Path $p)) { throw "asset missing: $p (assets.txt: $name)" }
        if (Test-Path $p -PathType Container) {
            foreach ($f in Get-ChildItem $p -Recurse -File) {
                # 资产库里同时存在打包用的备份（.orig/.bak/.stub），不进发行包。
                if ($f.Name -match '\.(orig|bak|stub|tmp)$') { continue }
                $rel = $f.FullName.Substring($p.Length + 1).Replace('\', '/')
                $assetFiles.Add([pscustomobject]@{ Path = $f.FullName; Entry = ($Mod + '/' + $name + '/' + $rel); Size = $f.Length })
            }
        } else {
            $assetFiles.Add([pscustomobject]@{ Path = $p; Entry = ($Mod + '/' + $name); Size = (Get-Item $p).Length })
        }
    }
} elseif (Test-Path (Join-Path $assetRoot '_manifest.sha256')) {
    # 有资产库但没写 assets.txt：退化为只带清单，不发资产本体。
    $p = Join-Path $assetRoot '_manifest.sha256'
    $assetFiles.Add([pscustomobject]@{ Path = $p; Entry = '_manifest.sha256'; Size = (Get-Item $p).Length })
}

$codeFiles = New-Object System.Collections.Generic.List[object]
$workFull = (Resolve-Path $work).Path.TrimEnd('\')
foreach ($f in Get-ChildItem $workFull -Recurse -File) {
    $codeFiles.Add([pscustomobject]@{
        Path  = $f.FullName
        Entry = $f.FullName.Substring($workFull.Length + 1).Replace('\', '/')
        Size  = $f.Length
    })
}

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Write-ModuleZip {
    param([string]$ZipPath, [System.Collections.Generic.List[object]]$Files)
    if (Test-Path $ZipPath) { Remove-Item $ZipPath -Force }
    $archive = [System.IO.Compression.ZipFile]::Open($ZipPath, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($f in $Files) {
            # 大文件（资产）用 Fastest：tpac 已压缩，再 Optimal 只是白等几分钟。
            $level = if ($f.Size -gt 4194304) {
                [System.IO.Compression.CompressionLevel]::Fastest
            } else {
                [System.IO.Compression.CompressionLevel]::Optimal
            }
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $f.Path, $f.Entry, $level) | Out-Null
        }
    }
    finally {
        $archive.Dispose()
    }
}

# 默认发的是「逻辑包」<Mod>-v<ver>-coop.zip（只有 DLL/XML/说明）；
# 只有资产变更或首次安装才发 <Mod>-v<ver>-coop-full.zip（含 assets.txt 里的资产）。
# -AssetsOnly 只打资产包，不重写上面两个（否则会把 -DeltaFrom 的基准包覆盖掉）。
$zip = Join-Path $dist ("{0}-v{1}-coop.zip" -f $Mod, $version)
# 旧命名（-update.zip）不再生成，顺手清掉，避免两个更新包同时存在。
$legacy = Join-Path $dist ("{0}-v{1}-update.zip" -f $Mod, $version)
if (Test-Path $legacy) { Remove-Item $legacy -Force }

$zipFull = $null
if (-not $AssetsOnly) {
    Write-ModuleZip -ZipPath $zip -Files $codeFiles
    if ($assetFiles.Count -gt 0) {
        $fullFiles = New-Object System.Collections.Generic.List[object]
        foreach ($f in $codeFiles) { $fullFiles.Add($f) }
        foreach ($f in $assetFiles) { $fullFiles.Add($f) }
        $zipFull = Join-Path $dist ("{0}-v{1}-coop-full.zip" -f $Mod, $version)
        Write-ModuleZip -ZipPath $zipFull -Files $fullFiles
    }
}

function Get-ZipCrcMap {
    param([string]$ZipPath)
    $map = @{}
    if (-not (Test-Path $ZipPath)) { return $map }
    $sevenZip = (Get-Command 7z.exe -ErrorAction Stop).Source
    $lines = & $sevenZip l -slt -- $ZipPath | Select-Object -Skip 7
    $cur = $null
    foreach ($line in $lines) {
        if ($line -match '^Path = (.+)$') { $cur = $matches[1].Trim() }
        elseif ($line -match '^CRC = ([0-9A-Fa-f]{8})$' -and $cur) {
            $key = $cur.Replace('\', '/')
            if ($key.StartsWith("$Mod/")) { $key = $key.Substring($Mod.Length + 1) }
            $map[$key] = $matches[1].ToUpperInvariant()
        }
    }
    return $map
}

# 资产包：<Mod>-v<ver>-assets.zip —— 只有资产，解压覆盖到 Modules\<Mod>\。
# 给「逻辑没变、只有美术/音乐/语音变了」的更新用，避免用户重下 900MB 的逻辑+资产首装包。
$zipAssets = $null
$zipDelta = $null
if ($AssetsOnly -or $DeltaFrom) {
    if ($assetFiles.Count -eq 0) { throw "$Mod 的 assets.txt 没有列出资产，不能打资产包" }
    if (-not (Get-Command 7z.exe -ErrorAction SilentlyContinue)) { throw '需要 7z.exe 计算 CRC：scoop install 7zip' }
    $zipAssets = Join-Path $dist ("{0}-v{1}-assets.zip" -f $Mod, $version)
    Write-Host "打包资产包（$($assetFiles.Count) 个文件）..." -ForegroundColor DarkGray
    Write-ModuleZip -ZipPath $zipAssets -Files $assetFiles

    if ($DeltaFrom) {
        if (-not (Test-Path $DeltaFrom)) { throw "DeltaFrom 找不到: $DeltaFrom" }
        $baseCrc = Get-ZipCrcMap -ZipPath $DeltaFrom
        $newCrc = Get-ZipCrcMap -ZipPath $zipAssets
        $changed = New-Object System.Collections.Generic.List[object]
        foreach ($f in $assetFiles) {
            $key = $f.Entry.Substring($Mod.Length + 1)
            if (-not $baseCrc.ContainsKey($key) -or $baseCrc[$key] -ne $newCrc[$key]) { $changed.Add($f) }
        }
        if ($changed.Count -eq 0) {
            Write-Host "资产与基准包一致，不生成差集包。" -ForegroundColor Yellow
        } else {
            $zipDelta = Join-Path $dist ("{0}-v{1}-assets-delta.zip" -f $Mod, $version)
            Write-Host ("打包资产差集（{0}/{1} 个文件变化）..." -f $changed.Count, $assetFiles.Count) -ForegroundColor DarkGray
            Write-ModuleZip -ZipPath $zipDelta -Files $changed
        }
    }
}

Remove-Item $work -Recurse -Force

$assetBytes = 0
foreach ($f in $assetFiles) { $assetBytes += $f.Size }

Write-Host ""
if (-not $AssetsOnly) {
    Write-Host ("默认包(更新): {0}  ({1:N0} 字节, 只有逻辑)" -f $zip, (Get-Item $zip).Length) -ForegroundColor Green
}
if ($zipFull) {
    Write-Host ("首装包(全量): {0}  ({1:N0} 字节, 含资产 {2:N0} 字节)" -f $zipFull, (Get-Item $zipFull).Length, $assetBytes) -ForegroundColor Green
}
if ($zipAssets) {
    Write-Host ("资产包(全量): {0}  ({1:N0} 字节, 覆盖到 Modules\{2}\)" -f $zipAssets, (Get-Item $zipAssets).Length, $Mod) -ForegroundColor Green
}
if ($zipDelta) {
    Write-Host ("资产差集    : {0}  ({1:N0} 字节)" -f $zipDelta, (Get-Item $zipDelta).Length) -ForegroundColor Green
}
if (-not $AssetsOnly) {
    Write-Host ""
    Write-Host "默认包内容（前 20 条）:" -ForegroundColor Cyan
    $archive = [System.IO.Compression.ZipFile]::OpenRead($zip)
    $archive.Entries | Select-Object -First 20 | ForEach-Object { "{0,12}  {1}" -f $_.Length, $_.FullName }
    "entries = " + $archive.Entries.Count
    $archive.Dispose()
}
