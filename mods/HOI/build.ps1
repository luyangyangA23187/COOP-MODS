param(
    [switch]$SkipBuild
)

# HOI build script
#   powershell -NoProfile -ExecutionPolicy Bypass -File mods\HOI\build.ps1
#
# Single target netstandard2.0: the same DLL goes to both Client and Server bin
# folders. The server loads it too (Coop requires the same module set) and only
# logs war declarations; audio is client-side.

$ErrorActionPreference = 'Stop'

$src    = $PSScriptRoot
$proj   = Join-Path $src 'HOI.csproj'
$outDir = Join-Path $src 'out'
$modOut = Join-Path $src 'stage\HOI'

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'

if (-not $SkipBuild) {
    $dotnet = & (Join-Path $src '..\..\tools\find-dotnet.ps1')
    Write-Host "dotnet: $dotnet" -ForegroundColor DarkGray
    & $dotnet build $proj -c Release -o $outDir --nologo
    if ($LASTEXITCODE -ne 0) { throw "build failed with exit code $LASTEXITCODE" }
}

$dll = Join-Path $outDir 'HOI.dll'
if (-not (Test-Path $dll)) { throw "output dll missing: $dll" }

if (Test-Path $modOut) { Remove-Item $modOut -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'bin\Win64_Shipping_Client') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'bin\Win64_Shipping_Server') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'ModuleData') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $modOut 'ModuleSounds') | Out-Null

Copy-Item $dll (Join-Path $modOut 'bin\Win64_Shipping_Client\HOI.dll')
Copy-Item $dll (Join-Path $modOut 'bin\Win64_Shipping_Server\HOI.dll')
Copy-Item (Join-Path $src 'ModuleTemplate\SubModule.xml') $modOut
Copy-Item (Join-Path $src 'ModuleTemplate\ModuleData\*') (Join-Path $modOut 'ModuleData')
Copy-Item (Join-Path $src 'ModuleTemplate\ModuleSounds\*') (Join-Path $modOut 'ModuleSounds')
Copy-Item (Join-Path $src 'README.md') (Join-Path $modOut '安装说明.txt')

Write-Output "module assembled: $modOut"
Get-ChildItem $modOut -Recurse -File | ForEach-Object { "{0}`t{1}" -f $_.FullName.Substring($modOut.Length + 1), $_.Length }
