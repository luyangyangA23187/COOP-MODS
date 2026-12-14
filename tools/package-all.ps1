
param([switch]$SkipBuild)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$modsRoot = Join-Path $repo 'mods'
$dist = Join-Path $repo 'dist'
$bundle = Join-Path $dist 'bundle'
$bundleUpd = Join-Path $dist 'bundle-update'
$utf8 = New-Object System.Text.UTF8Encoding($false)

if (-not (Test-Path $dist)) { New-Item -ItemType Directory -Force -Path $dist | Out-Null }
if (Test-Path $bundle) { Remove-Item $bundle -Recurse -Force }
if (Test-Path $bundleUpd) { Remove-Item $bundleUpd -Recurse -Force }
New-Item -ItemType Directory -Force -Path $bundle | Out-Null
New-Item -ItemType Directory -Force -Path $bundleUpd | Out-Null

$mods = @()
foreach ($dir in Get-ChildItem $modsRoot -Directory | Sort-Object Name) {
    $subModule = Join-Path $dir.FullName 'ModuleTemplate\SubModule.xml'
    if (-not (Test-Path $subModule)) { continue }
    # package-skip.txt：只作构建/合并源的模组，不单独发（例如已被合并进 CalradiaKingdomExpansion 的两个源模组）。
    if (Test-Path (Join-Path $dir.FullName 'package-skip.txt')) {
        Write-Host ("跳过打包: " + $dir.Name) -ForegroundColor DarkGray
        continue
    }

    $version = ''
    $m = [regex]::Match((Get-Content $subModule -Raw -Encoding UTF8), '<Version value="v([^"]+)"')
    if ($m.Success) { $version = $m.Groups[1].Value }

    $mods += [pscustomobject]@{ Name = $dir.Name; Dir = $dir.FullName; Version = $version }
}

if ($mods.Count -eq 0) { throw "no modules found under $modsRoot" }

if (-not $SkipBuild) {
    if ($PSVersionTable.PSEdition -eq 'Core') {
        & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'build-all.ps1')
    } else {
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'build-all.ps1')
    }
    if ($LASTEXITCODE -ne 0) { throw "build-all failed" }
}

$manifest = New-Object System.Collections.Generic.List[string]
$badModules = New-Object System.Collections.Generic.List[string]
$assetMods = New-Object System.Collections.Generic.List[string]
$syncHashes = @{}
$manifest.Add("coop-mods 一体包")
$manifest.Add("打包时间: " + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'))
$manifest.Add("")

foreach ($mod in $mods) {
    $stage = Join-Path $mod.Dir "stage\$($mod.Name)"
    if (-not (Test-Path $stage)) { throw "stage missing for $($mod.Name): $stage" }

    $target = Join-Path $bundle $mod.Name
    Copy-Item -Path $stage -Destination $target -Recurse -Force

    # 更新包目录只拷 stage（纯逻辑），首装包目录再补资产 —— 用户更新时不会重下/重解 833MB。
    $updTarget = Join-Path $bundleUpd $mod.Name
    Copy-Item -Path $stage -Destination $updTarget -Recurse -Force

    $assetsTxt = Join-Path $mod.Dir 'assets.txt'
    if (Test-Path $assetsTxt) {
        $assetLines = Get-Content $assetsTxt -Encoding UTF8
        # assets.txt 可写 set=<资产库目录名>（默认等于模块 Id）：模块 Id 和上游目录名不一致时用。
        $setName = $mod.Name
        foreach ($l in $assetLines) {
            $t = $l.Trim()
            if ($t.StartsWith('set=')) { $setName = $t.Substring(4).Trim() }
        }
        $assetRoot = $env:COOP_ASSETS_ROOT
        if (-not $assetRoot) {
            $assetRoot = Join-Path (Split-Path -Parent (Split-Path -Parent $repo)) "coop-assets\$setName"
        }
        foreach ($line in $assetLines) {
            $name = $line.Trim()
            if (-not $name -or $name.StartsWith('#') -or $name.StartsWith('set=')) { continue }
            $p = Join-Path $assetRoot $name
            if (-not (Test-Path $p)) { throw "asset missing: $p (assets.txt of $($mod.Name))" }
            if (Test-Path $p -PathType Container) {
                # 资产库里的打包备份（.orig/.bak/.stub）不进发行包。
                robocopy $p (Join-Path $target $name) /E /XF *.orig *.bak *.stub *.tmp /NFL /NDL /NJH /NJS /R:1 /W:1 | Out-Null
                if ($LASTEXITCODE -ge 8) { throw "copy asset $name of $($mod.Name) failed ($LASTEXITCODE)" }
            }
            else {
                Copy-Item $p (Join-Path $target $name) -Force
            }
        }
        $assetMods.Add($mod.Name)
    }

    $dllClient = Join-Path $target "bin\Win64_Shipping_Client\$($mod.Name).dll"
    $dllServer = Join-Path $target "bin\Win64_Shipping_Server\$($mod.Name).dll"
    $hash = ''
    $hashServer = ''
    if (Test-Path $dllClient) { $hash = (Get-FileHash $dllClient -Algorithm SHA256).Hash }
    if (Test-Path $dllServer) { $hashServer = (Get-FileHash $dllServer -Algorithm SHA256).Hash }

    # CoopSync.dll 是六个模组共用的同一个 IMessage 类型，各模组目录与双端都必须同字节：
    # 出现两份定义时 Msg.Subscribe 会挂到彼此看不见的类型上，表现为发送端正常、接收端零日志。
    $syncClient = Join-Path $target "bin\Win64_Shipping_Client\CoopSync.dll"
    $syncServer = Join-Path $target "bin\Win64_Shipping_Server\CoopSync.dll"
    $syncHash = ''
    if (Test-Path $syncClient) { $syncHash = (Get-FileHash $syncClient -Algorithm SHA256).Hash }
    $syncHashServer = ''
    if (Test-Path $syncServer) { $syncHashServer = (Get-FileHash $syncServer -Algorithm SHA256).Hash }
    if (-not $syncHash -or -not $syncHashServer) {
        $badModules += "$($mod.Name)(缺 CoopSync.dll)"
    } elseif ($syncHash -ne $syncHashServer) {
        $badModules += "$($mod.Name)(CoopSync 双端不一致)"
    }
    $syncHashes[$mod.Name] = $syncHash

    $clientState = if (Test-Path $dllClient) { 'yes' } else { 'MISSING' }
    $serverState = if (Test-Path $dllServer) { 'yes' } else { 'MISSING' }
    # 单目标构建：双端必须是同一份 DLL。
    $sameDll = if ($hash -and $hashServer) { if ($hash -eq $hashServer) { 'same' } else { 'MISMATCH' } } else { '-' }
    if (-not $hash -or -not $hashServer) { $badModules += "$($mod.Name)(缺主 DLL)" }
    if ($sameDll -eq 'MISMATCH') { $badModules += $mod.Name }

    $syncShort = if ($syncHash) { $syncHash.Substring(0, [Math]::Min(16, $syncHash.Length)) } else { '-' }
    $hashShort = if ($hash) { $hash.Substring(0, [Math]::Min(16, $hash.Length)) } else { '-' }
    $manifest.Add(("{0,-16} v{1,-8} client={2} server={3} dll={4} sha256={5} sync={6}" -f `
        $mod.Name, $mod.Version, $clientState, $serverState, $sameDll, $hashShort, $syncShort))
    if ($assetMods -contains $mod.Name) {
        $manifest.Add("  ↑ 含发行资产（只在首装包，不进更新包）")
    }
}

$distinctSync = $syncHashes.Values | Where-Object { $_ } | Sort-Object -Unique
if ($distinctSync.Count -gt 1) {
    $badModules += "CoopSync 跨模组不一致($($distinctSync.Count) 份)"
    Write-Host ""
    Write-Host "[WARN] 六个模组里的 CoopSync.dll 不是同一份：" -ForegroundColor Red
    foreach ($k in ($syncHashes.Keys | Sort-Object)) {
        Write-Host ("  {0,-18} {1}" -f $k, ($(if ($syncHashes[$k]) { $syncHashes[$k].Substring(0, 16) } else { '-' })))
    }
}

if ($badModules.Count -gt 0) {
    throw ("模组产物校验失败: " + ($badModules -join '、'))
}

$modNames = ($mods | ForEach-Object { $_.Name }) -join '、'
$modJson = '[' + (($mods | ForEach-Object { '"' + $_.Name + '"' }) -join ', ') + ']'
$modList = ($mods | ForEach-Object { '  · ' + $_.Name + '  v' + $_.Version }) -join "`r`n"

$assetNote = ''
if ($assetMods.Count -gt 0) {
    $assetNote = @"

注意：本包是首装包，内含 $($assetMods -join '、') 的完整资产（所以体积很大）。
之后只改逻辑时发的是 coop-mods-<日期>.zip（默认包，只有几十 MB），解压覆盖即可；
本包只在首次安装或资产变动时才需要。
"@
}

$readme = @"
Bannerlord Coop 模组一体包
==========================

这个压缩包里是本服务器用的全部模组（$($mods.Count) 个），解压即用，不需要跑脚本。

包含：
$modList
$assetNote

怎么装（客户端和服务器都要装同一份！双端版本必须完全一致，否则进不去）
------------------------------------------------------------------
1. 完全退出游戏 / 关闭服务器。
2. 把压缩包里的**文件夹**整个解压到：

     客户端： ...\steamapps\common\Mount & Blade II Bannerlord\Modules\
     服务器： ...\DedicatedServer\engine\Modules\

   解压完应该是：
     Modules\CoopFamily\SubModule.xml
     Modules\LivingCharacters\SubModule.xml
     ...
   注意：不要多套一层（Modules\CoopFamily\CoopFamily\... 是错的），
   也不要解压到 Documents 里的存档目录。

3. 客户端：启动器「模组」页把下面这些全部勾选（顺序放在 Coop 之后）：
   $modNames

4. 服务器：把下面这些加进 server-config.json 的 "modules"（保留原有的 xxFemaleHead 等）：
   "modules": $modJson

   注意：服务器引擎目录里也要有这些文件夹；少一个客户端就会报
   "Server does not support module ..." 或 "Wrong version of module ..."。

5. 启动，进档生效，不需要开新档。

HOI 宣战音效的音量
-------------------
· 管理器「模组配置 → HOI 宣战音效」可调 0-100 并试听；保存后重启游戏/服务器生效。
· 没装管理器补丁的客户端，改 Modules\HOI\ModuleData\hoi_config.txt 的 war_sound_volume。
· 默认 70%。

升级
----
· 纯逻辑更新：用 coop-mods-<日期>.zip 覆盖解压（默认包，不含 Rhodok 资产，只有几十 MB）。
· 首次安装 / 资产更新：用 coop-mods-<日期>-full.zip 覆盖解压。
双端要一起换；覆盖前先退游戏/关服务器（DLL 被占用时覆盖会失败）。
解压工具覆盖时不会删除包里没有的文件，所以默认包不会清掉已装好的资产目录。

里面还有什么
------------
· 版本.txt      每个模组的版本号与 DLL 哈希，排查"两端版本不一致"时看这个
· 安装说明.txt  本文件
· 每个模组目录里的 安装说明.txt / README 是该模组的详细说明（配置键、日志、自检）

出问题先看
----------
· 联机报 "Wrong version of module" = 两端版本不一致；"module ... is required" = 某端没装
· 各模组自己的日志：Modules\<模组>\*.log 或 CoopData\*.log
"@

[System.IO.File]::WriteAllText((Join-Path $bundle '安装说明.txt'), $readme, $utf8)
[System.IO.File]::WriteAllText((Join-Path $bundle '版本.txt'), ($manifest -join "`r`n") + "`r`n", $utf8)

$readmeUpd = @"
Bannerlord Coop 模组默认包（只有逻辑，不含 Rhodok 资产）
======================================================

这是默认发的包：解压覆盖即可（解压到 Modules\ 下，双端一起换）。
首次安装或资产有变动时，请改用 coop-mods-<日期>-full.zip（含 Rise of the Rhodoks 的资产）。
本包不含资产，覆盖后已装的资产目录保持原样。

包含：
$modList
"@
[System.IO.File]::WriteAllText((Join-Path $bundleUpd '安装说明.txt'), $readmeUpd, $utf8)
[System.IO.File]::WriteAllText((Join-Path $bundleUpd '版本.txt'), ($manifest -join "`r`n") + "`r`n", $utf8)

$stamp = Get-Date -Format 'yyyyMMdd'

# 自己写 zip 而不是用 Compress-Archive：PowerShell 5.1 会把条目名里的目录分隔符写成反斜杠
# （ZIP 规范要求 '/'），部分解压工具会把它当成一个文件名，客户端就解不出目录结构。
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Write-BundleZip {
    param([string]$RootDir, [string]$ZipPath)
    if (Test-Path $ZipPath) { Remove-Item $ZipPath -Force }
    $rootFull = (Resolve-Path $RootDir).Path.TrimEnd('\')
    $zipArchive = [System.IO.Compression.ZipFile]::Open($ZipPath, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in Get-ChildItem $rootFull -Recurse -File) {
            $entryName = $file.FullName.Substring($rootFull.Length + 1).Replace('\', '/')
            # 资产（tpac/music/video）本身已压缩，用 Fastest 省时间；逻辑文件用 Optimal。
            $level = if ($file.Length -gt 4194304) {
                [System.IO.Compression.CompressionLevel]::Fastest
            } else {
                [System.IO.Compression.CompressionLevel]::Optimal
            }
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $zipArchive, $file.FullName, $entryName, $level) | Out-Null
        }
    }
    finally {
        $zipArchive.Dispose()
    }
}

$zip = Join-Path $dist "coop-mods-$stamp.zip"
$zipFull = Join-Path $dist "coop-mods-$stamp-full.zip"
# 默认发的是更新包（只有逻辑）；首装包名字带 -full，只在首次安装/资产变更时发。
Write-BundleZip -RootDir $bundleUpd -ZipPath $zip
Write-BundleZip -RootDir $bundle -ZipPath $zipFull

$newZips = @((Get-Item $zip).FullName, (Get-Item $zipFull).FullName)
Get-ChildItem $dist -Filter 'coop-mods-*.zip' -File |
    Where-Object { $newZips -notcontains $_.FullName } |
    Remove-Item -Force

foreach ($mod in $mods) {
    if ($PSVersionTable.PSEdition -eq 'Core') {
        & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'package.ps1') -Mod $mod.Name -SkipBuild | Out-Null
    } else {
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'package.ps1') -Mod $mod.Name -SkipBuild | Out-Null
    }
    if ($LASTEXITCODE -ne 0) { throw "package failed for $($mod.Name) ($LASTEXITCODE)" }
}

Write-Host ""
Write-Host "bundle dir : $bundle" -ForegroundColor Green
Write-Host ("默认包(更新): {0}  ({1:N0} bytes)" -f $zip, (Get-Item $zip).Length) -ForegroundColor Green
Write-Host ("首装包(全量): {0}  ({1:N0} bytes)" -f $zipFull, (Get-Item $zipFull).Length) -ForegroundColor Green
if ($assetMods.Count -gt 0) {
    Write-Host ("资产模组   : " + ($assetMods -join '、')) -ForegroundColor DarkGray
}
Write-Host ""
Write-Host "== 版本.txt ==" -ForegroundColor Cyan
$manifest | ForEach-Object { Write-Host $_ }
Write-Host ""
Write-Host "== dist ==" -ForegroundColor Cyan
Get-ChildItem $dist -File | Sort-Object Name | ForEach-Object { "{0,10}  {1}" -f $_.Length, $_.Name }
