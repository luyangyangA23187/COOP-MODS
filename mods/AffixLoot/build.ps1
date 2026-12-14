param(
    [switch]$SkipBuild,
    [switch]$SkipGen
)

# AffixLoot build script
#   powershell -NoProfile -ExecutionPolicy Bypass -File mods\AffixLoot\build.ps1
#
# 单目标 netstandard2.0：客户端与服务端是同一份 DLL（Coop 要求两端模块 id + 版本一致）。
# 构建前先跑 gen-modifiers.ps1，把 affix_defs.xml 展开成静态 ItemModifier 表。

$ErrorActionPreference = 'Stop'

$src    = $PSScriptRoot
$proj   = Join-Path $src 'AffixLoot.csproj'
$outDir = Join-Path $src 'out'
$modOut = Join-Path $src 'stage\AffixLoot'
$modData = Join-Path $src 'ModuleTemplate\ModuleData'

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'

if (-not $SkipGen) {
    if ($PSVersionTable.PSEdition -eq 'Core') {
        & pwsh -NoProfile -File (Join-Path $src 'gen-modifiers.ps1')
    } else {
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $src 'gen-modifiers.ps1')
    }
    if ($LASTEXITCODE -ne 0) { throw "词缀表生成失败（exit $LASTEXITCODE）" }
}

if (-not $SkipBuild) {
    $dotnet = & (Join-Path $src '..\..\tools\find-dotnet.ps1')
    Write-Host "dotnet: $dotnet" -ForegroundColor DarkGray
    & $dotnet build $proj -c Release -o $outDir --nologo
    if ($LASTEXITCODE -ne 0) { throw "build failed with exit code $LASTEXITCODE" }
}

$dll = Join-Path $outDir 'AffixLoot.dll'
if (-not (Test-Path $dll)) { throw "output dll missing: $dll" }

if (Test-Path $modOut) { Remove-Item $modOut -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'bin\Win64_Shipping_Client') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'bin\Win64_Shipping_Server') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'ModuleData') | Out-Null

Copy-Item $dll (Join-Path $modOut 'bin\Win64_Shipping_Client\AffixLoot.dll')
Copy-Item $dll (Join-Path $modOut 'bin\Win64_Shipping_Server\AffixLoot.dll')
Copy-Item (Join-Path $src 'ModuleTemplate\SubModule.xml') $modOut
Copy-Item (Join-Path $modData 'affix_defs.xml') (Join-Path $modOut 'ModuleData')
Copy-Item (Join-Path $modData 'affix_modifiers.xml') (Join-Path $modOut 'ModuleData')
Copy-Item (Join-Path $modData 'affix_items.xml') (Join-Path $modOut 'ModuleData')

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

$readme = Join-Path $src 'README.md'
if (Test-Path $readme) { Copy-Item $readme (Join-Path $modOut '安装说明.txt') }

Write-Output "module assembled: $modOut"
Get-ChildItem $modOut -Recurse -File | ForEach-Object { "{0}`t{1}" -f $_.FullName.Substring($modOut.Length + 1), $_.Length }
