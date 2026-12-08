param(
    [switch]$SkipBuild
)

# CoopBattleImmersion 构建脚本
#   powershell -NoProfile -ExecutionPolicy Bypass -File mods\CoopBattleImmersion\build.ps1
#
# 单目标 netstandard2.0：客户端与专用服务器用同一份 DLL。
# 服务端加载色板与颜色存档行为；战场音画/旗手仍由 Env.IsServer 分流，不在服务端挂载。

$ErrorActionPreference = 'Stop'

$src    = $PSScriptRoot
$proj   = Join-Path $src 'CoopBattleImmersion.csproj'
$outDir = Join-Path $src 'out'
$modOut = Join-Path $src 'stage\CoopBattleImmersion'

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'

if (-not $SkipBuild) {
    $dotnet = & (Join-Path $src '..\..\tools\find-dotnet.ps1')
    Write-Host "dotnet: $dotnet" -ForegroundColor DarkGray
    & $dotnet build $proj -c Release -o $outDir --nologo
    if ($LASTEXITCODE -ne 0) { throw "build failed with exit code $LASTEXITCODE" }
}

$dll = Join-Path $outDir 'CoopBattleImmersion.dll'
if (-not (Test-Path $dll)) { throw "output dll missing: $dll" }

if (Test-Path $modOut) { Remove-Item $modOut -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'bin\Win64_Shipping_Client') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'bin\Win64_Shipping_Server') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'ModuleData') | Out-Null

Copy-Item $dll (Join-Path $modOut 'bin\Win64_Shipping_Client\CoopBattleImmersion.dll')
Copy-Item $dll (Join-Path $modOut 'bin\Win64_Shipping_Server\CoopBattleImmersion.dll')
Copy-Item (Join-Path $src 'ModuleTemplate\SubModule.xml') $modOut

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

# 默认配置与大小旗物品定义一起进包。
$templateData = Join-Path $src 'ModuleTemplate\ModuleData'
if (Test-Path $templateData) {
    Copy-Item -Path (Join-Path $templateData '*') -Destination (Join-Path $modOut 'ModuleData') -Recurse -Force
}
# 2026-12-06 12:25：不再携带 RaiseYourBanner 的网格/贴图资源（88 个 TPAC 约 4MB + 65 个
# RuntimeDataCache 约 510MB）。大旗小旗的物品 XML 已直接指向原版网格，模组只剩 DLL 与 XML。
# 若模板里又出现这两个目录（说明有人把资源放回来），构建时明确报错，避免体积悄悄涨回 500MB。
$templatePackages = Join-Path $src 'ModuleTemplate\AssetPackages'
$templateCache = Join-Path $src 'ModuleTemplate\RuntimeDataCache'
if ((Test-Path $templatePackages) -or (Test-Path $templateCache)) {
    throw "unexpected banner assets under ModuleTemplate: $templatePackages / $templateCache"
}
Copy-Item (Join-Path $src 'README.md') (Join-Path $modOut '安装说明.txt')

Write-Output "module assembled: $modOut"
Get-ChildItem $modOut -Recurse -File | ForEach-Object { "{0}`t{1}" -f $_.FullName.Substring($modOut.Length + 1), $_.Length }
