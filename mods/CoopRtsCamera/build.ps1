param(
    [switch]$SkipBuild
)

# CoopRtsCamera 构建脚本
#   powershell -NoProfile -ExecutionPolicy Bypass -File mods\CoopRtsCamera\build.ps1
#
# 单目标 netstandard2.0：客户端与专用服务器用同一份 DLL，服务端只读配置就早退。

$ErrorActionPreference = 'Stop'

$src    = $PSScriptRoot
$proj   = Join-Path $src 'CoopRtsCamera.csproj'
$outDir = Join-Path $src 'out'
$modOut = Join-Path $src 'stage\CoopRtsCamera'

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'

if (-not $SkipBuild) {
    $dotnet = & (Join-Path $src '..\..\tools\find-dotnet.ps1')
    Write-Host "dotnet: $dotnet" -ForegroundColor DarkGray
    & $dotnet build $proj -c Release -o $outDir --nologo
    if ($LASTEXITCODE -ne 0) { throw "build failed with exit code $LASTEXITCODE" }
}

$dll = Join-Path $outDir 'CoopRtsCamera.dll'
if (-not (Test-Path $dll)) { throw "output dll missing: $dll" }

if (Test-Path $modOut) { Remove-Item $modOut -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'bin\Win64_Shipping_Client') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'bin\Win64_Shipping_Server') | Out-Null

Copy-Item $dll (Join-Path $modOut 'bin\Win64_Shipping_Client\CoopRtsCamera.dll')
Copy-Item $dll (Join-Path $modOut 'bin\Win64_Shipping_Server\CoopRtsCamera.dll')

# 同步信封 CoopSync.dll：本模组不启同步通道，但全仓约定双端各带同一份，package-all 会校验双端与跨模组同哈希。
$syncProj = Join-Path $src '..\..\libs\CoopSync\CoopSync.csproj'
$syncDll  = Join-Path $src '..\..\libs\CoopSync\bin\Release\CoopSync.dll'
$syncDotnet = & (Join-Path $src '..\..\tools\find-dotnet.ps1')
$syncLog = Join-Path $outDir 'coopsync-build.log'
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Force -Path $outDir | Out-Null }
& $syncDotnet build $syncProj -c Release --nologo -v quiet *> $syncLog
if ($LASTEXITCODE -ne 0) {
    Get-Content $syncLog -Tail 20 | ForEach-Object { Write-Host $_ }
    throw "CoopSync build failed ($LASTEXITCODE)"
}
if (-not (Test-Path $syncDll)) { throw "CoopSync.dll missing: $syncDll" }
Copy-Item $syncDll (Join-Path $modOut 'bin\Win64_Shipping_Client\CoopSync.dll') -Force
Copy-Item $syncDll (Join-Path $modOut 'bin\Win64_Shipping_Server\CoopSync.dll') -Force

Copy-Item (Join-Path $src 'ModuleTemplate\SubModule.xml') $modOut

# 服务端变体：SubModule.xml 里没有 <SubModules>，引擎不会加载 DLL（服务端没有 View 程序集）。
$srvOut = Join-Path $src 'stage\CoopRtsCamera.Server'
if (Test-Path $srvOut) { Remove-Item $srvOut -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $srvOut 'bin\Win64_Shipping_Server') | Out-Null
Copy-Item $dll (Join-Path $srvOut 'bin\Win64_Shipping_Server\CoopRtsCamera.dll')
Copy-Item $syncDll (Join-Path $srvOut 'bin\Win64_Shipping_Server\CoopSync.dll') -Force
Copy-Item (Join-Path $src 'ModuleTemplate\SubModule.Server.xml') (Join-Path $srvOut 'SubModule.xml')

if (Test-Path (Join-Path $src 'README.md')) {
    Copy-Item (Join-Path $src 'README.md') (Join-Path $modOut '安装说明.txt')
}

Write-Output "module assembled: $modOut"
Get-ChildItem $modOut -Recurse -File | ForEach-Object { "{0}`t{1}" -f $_.FullName.Substring($modOut.Length + 1), $_.Length }
