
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
# 与 package-all 一致：ZIP 条目必须使用 '/'，不能依赖 PowerShell 5.1 的 Compress-Archive。
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$workFull = (Resolve-Path $work).Path.TrimEnd('\')
$zipArchive = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in Get-ChildItem $workFull -Recurse -File) {
        $entryName = $file.FullName.Substring($workFull.Length + 1).Replace('\', '/')
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $zipArchive, $file.FullName, $entryName, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
}
finally {
    $zipArchive.Dispose()
}
Remove-Item $work -Recurse -Force

Write-Host ""
Write-Host "package: $zip" -ForegroundColor Green
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead($zip)
$archive.Entries | ForEach-Object { "{0,8}  {1}" -f $_.Length, $_.FullName }
$archive.Dispose()
