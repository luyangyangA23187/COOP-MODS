param(
    [switch]$SkipBuild
)

# MultipleFix 构建脚本
#   powershell -NoProfile -ExecutionPolicy Bypass -File mods\MultipleFix\build.ps1
#
# 单目标 netstandard2.0：同一份 DLL 同时放到 Client / Server 两个 bin 目录
# （双端使用同一 DLL；客户端界面与服务端权威逻辑在运行时按 Env 分流）。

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

# 女性头部美化资源（原 xxFemaleHead 模块）：纯资源，无代码，只发 pack0.tpac。
# project.mbproj 把 ModuleData\skins.xml 登记成 soln_skins，引擎走原生合并链：对本模块先套
# ModuleData\skins.xslt（只替换女性皮肤的 face_meta_mesh/眉毛/脸贴图/deform_keys/constraints，其余节点
# 恒等复制，所以 Native、NavalDLC 等已合并进来的发型/纹身都留着），再合并 skins.xml。
# skins.xml 必须是空壳 `<skins/>`：里面再写一份皮肤就会被当增量并集追加一遍（发型/纹身翻倍）。
$assetOut = Join-Path $modOut 'AssetPackages'
New-Item -ItemType Directory -Force -Path $assetOut | Out-Null
Copy-Item (Join-Path $src 'ModuleTemplate\AssetPackages\*') $assetOut -Force
Copy-Item (Join-Path $src 'ModuleTemplate\ModuleData\skins.xml')  (Join-Path $modOut 'ModuleData') -Force
Copy-Item (Join-Path $src 'ModuleTemplate\ModuleData\skins.xslt') (Join-Path $modOut 'ModuleData') -Force
# project.mbproj 是引擎发现「本模块要合并这份皮肤文档」的入口（SubModule.xml 的 <Xmls> 走托管路径，对皮肤无效）。
Copy-Item (Join-Path $src 'ModuleTemplate\ModuleData\project.mbproj') (Join-Path $modOut 'ModuleData') -Force

# 同步信封：全仓共用的自定义消息类型（libs\CoopSync）。运行时 SyncKernel 反射加载它，
# 缺这份 DLL 时同步会静默停用（日志里只有 "消息通道还没就绪"），所以这里必须一起拷，且两端同文件。
$syncProj = Join-Path $src '..\..\libs\CoopSync\CoopSync.csproj'
$syncDll  = Join-Path $src '..\..\libs\CoopSync\bin\Release\CoopSync.dll'
$syncDotnet = & (Join-Path $src '..\..\tools\find-dotnet.ps1')
& $syncDotnet build $syncProj -c Release --nologo -v quiet | Out-Null
if ($LASTEXITCODE -ne 0) { throw "CoopSync build failed ($LASTEXITCODE)" }
if (-not (Test-Path $syncDll)) { throw "CoopSync.dll missing: $syncDll" }
Copy-Item $syncDll (Join-Path (Join-Path $modOut 'bin\Win64_Shipping_Client') 'CoopSync.dll') -Force
Copy-Item $syncDll (Join-Path (Join-Path $modOut 'bin\Win64_Shipping_Server') 'CoopSync.dll') -Force
Copy-Item (Join-Path $src 'README.md') (Join-Path $modOut '安装说明.txt')

# Limitless 的原生容量/性能组件随 MultipleFix 一起发布，不再要求安装独立 Limitless 模组。
$nativeOut = Join-Path $modOut 'System'
New-Item -ItemType Directory -Force -Path $nativeOut | Out-Null
Copy-Item (Join-Path $src 'Native\*') $nativeOut -Recurse -Force
foreach ($nativeFile in @('Limitless.Patcher.dll', 'Limitless.Injector.exe')) {
    if (-not (Test-Path (Join-Path $nativeOut $nativeFile))) { throw "native component missing: $nativeFile" }
}

Write-Output "module assembled: $modOut"
Get-ChildItem $modOut -Recurse -File | ForEach-Object { "{0}`t{1}" -f $_.FullName.Substring($modOut.Length + 1), $_.Length }
