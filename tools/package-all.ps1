# 打「全部模组」一体包：一个 zip，客机解压到 Modules\ 下就直接齐活。
#
# 用法：
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\package-all.ps1
#   powershell ... -File tools\package-all.ps1 -SkipBuild
#
# 产物：
#   dist\bundle\<Mod>\...                解压好的目录（可直接拷）
#   dist\coop-mods-<yyyyMMdd>.zip        上面这个目录的压缩包
#   dist\<Mod>-v<版本>-coop.zip          单模组包（只更新一个模组时用）
#
# zip 里没有多余的嵌套层：解压到
#   ...\Mount & Blade II Bannerlord\Modules\        → Modules\CoopFamily\...、Modules\MultipleFix\...
# 服务端同理解压到 ...\DedicatedServer\engine\Modules\。

param([switch]$SkipBuild)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$modsRoot = Join-Path $repo 'mods'
$dist = Join-Path $repo 'dist'
$bundle = Join-Path $dist 'bundle'
$utf8 = New-Object System.Text.UTF8Encoding($false)

if (-not (Test-Path $dist)) { New-Item -ItemType Directory -Force -Path $dist | Out-Null }
if (Test-Path $bundle) { Remove-Item $bundle -Recurse -Force }
New-Item -ItemType Directory -Force -Path $bundle | Out-Null

$mods = @()
foreach ($dir in Get-ChildItem $modsRoot -Directory | Sort-Object Name) {
    $subModule = Join-Path $dir.FullName 'ModuleTemplate\SubModule.xml'
    if (-not (Test-Path $subModule)) { continue }

    $version = ''
    $m = [regex]::Match((Get-Content $subModule -Raw -Encoding UTF8), '<Version value="v([^"]+)"')
    if ($m.Success) { $version = $m.Groups[1].Value }

    $mods += [pscustomobject]@{ Name = $dir.Name; Dir = $dir.FullName; Version = $version }
}

if ($mods.Count -eq 0) { throw "no modules found under $modsRoot" }

# --- 构建 -------------------------------------------------------------------
if (-not $SkipBuild) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'build-all.ps1')
    if ($LASTEXITCODE -ne 0) { throw "build-all failed" }
}

# --- 组装 bundle -------------------------------------------------------------
$manifest = New-Object System.Collections.Generic.List[string]
$badModules = New-Object System.Collections.Generic.List[string]
# 模组名 -> 该模组目录里 CoopSync.dll 的哈希（六份必须一致）
$syncHashes = @{}
$manifest.Add("coop-mods 一体包")
$manifest.Add("打包时间: " + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'))
$manifest.Add("")

foreach ($mod in $mods) {
    $stage = Join-Path $mod.Dir "stage\$($mod.Name)"
    if (-not (Test-Path $stage)) { throw "stage missing for $($mod.Name): $stage" }

    $target = Join-Path $bundle $mod.Name
    Copy-Item -Path $stage -Destination $target -Recurse -Force

    $dllClient = Join-Path $target "bin\Win64_Shipping_Client\$($mod.Name).dll"
    $dllServer = Join-Path $target "bin\Win64_Shipping_Server\$($mod.Name).dll"
    $hash = ''
    $hashServer = ''
    if (Test-Path $dllClient) { $hash = (Get-FileHash $dllClient -Algorithm SHA256).Hash }
    if (Test-Path $dllServer) { $hashServer = (Get-FileHash $dllServer -Algorithm SHA256).Hash }

    # 同步信封 CoopSync.dll 是六个模组共用的同一个程序集（同一个 IMessage 类型）。
    # 各模组目录、双端都必须同字节：一旦出现两份定义，Msg.Subscribe 会挂到彼此看不见的类型上，
    # 表现是发送端正常、接收端一行日志都没有。所以这里逐个模块比哈希。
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
    # 单目标构建：双端必须是同一份 DLL。旧的双目标模组才会出现 mismatch。
    $sameDll = if ($hash -and $hashServer) { if ($hash -eq $hashServer) { 'same' } else { 'MISMATCH' } } else { '-' }
    if ($sameDll -eq 'MISMATCH') { $badModules += $mod.Name }

    $syncShort = if ($syncHash) { $syncHash.Substring(0, [Math]::Min(16, $syncHash.Length)) } else { '-' }
    $manifest.Add(("{0,-16} v{1,-8} client={2} server={3} dll={4} sha256={5} sync={6}" -f `
        $mod.Name, $mod.Version, $clientState, $serverState, $sameDll, $hash.Substring(0, [Math]::Min(16, $hash.Length)), $syncShort))
}

# 六个模组目录里的 CoopSync.dll 必须是同一个文件：它是全仓唯一的自定义消息类型，
# 出现两份定义时订阅会挂到彼此看不见的类型上（发送正常、接收零日志）。
$distinctSync = $syncHashes.Values | Where-Object { $_ } | Sort-Object -Unique
if ($distinctSync.Count -gt 1) {
    $badModules += "CoopSync 跨模组不一致($($distinctSync.Count) 份)"
    Write-Host ""
    Write-Host "[WARN] 六个模组里的 CoopSync.dll 不是同一份：" -ForegroundColor Red
    foreach ($k in ($syncHashes.Keys | Sort-Object)) {
        Write-Host ("  {0,-18} {1}" -f $k, ($(if ($syncHashes[$k]) { $syncHashes[$k].Substring(0, 16) } else { '-' })))
    }
}

$modNames = ($mods | ForEach-Object { $_.Name }) -join '、'
$modJson = '[' + (($mods | ForEach-Object { '"' + $_.Name + '"' }) -join ', ') + ']'
$modList = ($mods | ForEach-Object { '  · ' + $_.Name + '  v' + $_.Version }) -join "`r`n"

$readme = @"
Bannerlord Coop 模组一体包
==========================

这个压缩包里是本服务器用的全部模组（$($mods.Count) 个），解压即用，不需要跑脚本。

包含：
$modList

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
用新压缩包覆盖同名文件夹即可；双端要一起换。覆盖前先退游戏/关服务器
（DLL 被占用时覆盖会失败）。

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

# --- 压缩 -------------------------------------------------------------------
$stamp = Get-Date -Format 'yyyyMMdd'
$zip = Join-Path $dist "coop-mods-$stamp.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
# 自己写 zip 而不是用 Compress-Archive：PowerShell 5.1 的 Compress-Archive 会把条目名里的
# 目录分隔符写成反斜杠（ZIP 规范要求 '/'），部分解压工具会把它当成一个文件名，客户端就解不出目录结构。
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$bundleFull = (Resolve-Path $bundle).Path.TrimEnd('\')
$zipArchive = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in Get-ChildItem $bundleFull -Recurse -File) {
        $entryName = $file.FullName.Substring($bundleFull.Length + 1).Replace('\', '/')
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $zipArchive, $file.FullName, $entryName, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
}
finally {
    $zipArchive.Dispose()
}

# 清掉旧日期的一体包，避免客户端拿到过期版本
Get-ChildItem $dist -Filter 'coop-mods-*.zip' -File |
    Where-Object { $_.FullName -ne (Get-Item $zip).FullName } |
    Remove-Item -Force

# --- 单模组包（只更新一个模组时用），复用 package.ps1 ------------------------
foreach ($mod in $mods) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'package.ps1') -Mod $mod.Name -SkipBuild | Out-Null
}

if ($badModules.Count -gt 0) {
    # 双端 DLL 不一致时客户端和服务器跑的代码已经不同（Coop 只校验模块 id+版本，拦不住）
    Write-Host ""
    Write-Host ("[WARN] 双端 DLL 不一致: " + ($badModules -join "、")) -ForegroundColor Red
}

Write-Host ""
Write-Host "bundle dir : $bundle" -ForegroundColor Green
Write-Host ("bundle zip : {0}  ({1:N0} bytes)" -f $zip, (Get-Item $zip).Length) -ForegroundColor Green
Write-Host ""
Write-Host "== 版本.txt ==" -ForegroundColor Cyan
$manifest | ForEach-Object { Write-Host $_ }
Write-Host ""
Write-Host "== dist ==" -ForegroundColor Cyan
Get-ChildItem $dist -File | Sort-Object Name | ForEach-Object { "{0,10}  {1}" -f $_.Length, $_.Name }
