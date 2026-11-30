# 打发布包：把 stage\<Mod>\ 和安装脚本压成一个可直接分发的 zip。
#
# 用法：
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\package.ps1 -Mod CoopFamily
#   powershell ... -File tools\package.ps1 -Mod MultipleFix -SkipBuild
#
# 产物：dist\<Mod>-v<版本>-coop.zip（dist\ 已 gitignore）
# 版本号来自 ModuleTemplate\SubModule.xml 的 <Version value="vX.Y.Z"/>。

param(
    [Parameter(Mandatory = $true)][string]$Mod,
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'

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
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $modDir 'build.ps1')
    if ($LASTEXITCODE -ne 0) { throw "build failed" }
}

$stage = Join-Path $modDir "stage\$Mod"
if (-not (Test-Path $stage)) { throw "stage missing: $stage (run build.ps1)" }

$dist = Join-Path $repo 'dist'
$work = Join-Path $dist ("_pack_" + $Mod)
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Force -Path $work | Out-Null

Copy-Item -Path $stage -Destination $work -Recurse -Force
foreach ($script in @('install.ps1', 'uninstall.ps1')) {
    $p = Join-Path $modDir $script
    if (Test-Path $p) { Copy-Item $p $work }
}

$zip = Join-Path $dist ("{0}-v{1}-coop.zip" -f $Mod, $version)
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $work '*') -DestinationPath $zip -CompressionLevel Optimal
Remove-Item $work -Recurse -Force

Write-Host ""
Write-Host "package: $zip" -ForegroundColor Green
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead($zip)
$archive.Entries | ForEach-Object { "{0,8}  {1}" -f $_.Length, $_.FullName }
$archive.Dispose()
