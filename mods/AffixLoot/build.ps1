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
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $src 'gen-modifiers.ps1')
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

$readme = Join-Path $src 'README.md'
if (Test-Path $readme) { Copy-Item $readme (Join-Path $modOut '安装说明.txt') }

Write-Output "module assembled: $modOut"
Get-ChildItem $modOut -Recurse -File | ForEach-Object { "{0}`t{1}" -f $_.FullName.Substring($modOut.Length + 1), $_.Length }

# ── Coop 卫星程序集（唯一引用 Coop Common.dll 的那一半）──────────────────────
# 主 DLL 不引用 Common（引用了会在模块加载的类型扫描阶段直接崩），
# 真正收发消息的代码在 AffixLoot.Coop.dll 里，运行时由 CoopNet 反射加载。
$coopDir  = Join-Path $src '..\AffixLoot.Coop'
$coopProj = Join-Path $coopDir 'AffixLoot.Coop.csproj'
$coopOut  = Join-Path $coopDir 'out'
$coopDll  = Join-Path $coopOut 'AffixLoot.Coop.dll'
if (Test-Path $coopProj) {
    if (-not $SkipBuild) {
        $dotnetExe = & (Join-Path $src '..\..\tools\find-dotnet.ps1')
        & $dotnetExe build $coopProj -c Release -o $coopOut --nologo | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "satellite build failed with exit code $LASTEXITCODE" }
    }
    if (Test-Path $coopDll) {
        Copy-Item $coopDll (Join-Path $modOut 'bin\Win64_Shipping_Client') -Force
        Copy-Item $coopDll (Join-Path $modOut 'bin\Win64_Shipping_Server') -Force
        Write-Output ("satellite: AffixLoot.Coop.dll ({0} bytes)" -f (Get-Item $coopDll).Length)
    } else {
        Write-Warning "satellite dll missing: $coopDll"
    }
}