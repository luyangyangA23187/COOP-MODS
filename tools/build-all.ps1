
param([string]$Only)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$modsRoot = Join-Path $repo 'mods'
$dotnet = & (Join-Path $PSScriptRoot 'find-dotnet.ps1')
Write-Host "dotnet: $dotnet" -ForegroundColor DarkGray

$results = @()
$failed = 0

foreach ($mod in Get-ChildItem $modsRoot -Directory | Sort-Object Name) {
    if ($Only -and $mod.Name -ne $Only) { continue }
    if (-not $Only -and (Test-Path (Join-Path $mod.FullName 'build-skip.txt'))) {
        Write-Host "[skip] $($mod.Name): build-skip.txt" -ForegroundColor DarkGray
        continue
    }

    $script = Join-Path $mod.FullName 'build.ps1'
    if (-not (Test-Path $script)) {
        Write-Host "[skip] $($mod.Name): no build.ps1" -ForegroundColor DarkYellow
        continue
    }

    Write-Host ""
    Write-Host "== $($mod.Name) ==" -ForegroundColor Cyan
    $env:COOP_DOTNET = $dotnet
    try {
        if ($PSVersionTable.PSEdition -eq 'Core') {
            & pwsh -NoProfile -File $script
        } else {
            & powershell -NoProfile -ExecutionPolicy Bypass -File $script
        }
        if ($LASTEXITCODE -ne 0) { throw "exit code $LASTEXITCODE" }
        $results += [pscustomobject]@{ Mod = $mod.Name; Status = 'OK' }
    } catch {
        Write-Host "[FAIL] $($mod.Name): $_" -ForegroundColor Red
        $results += [pscustomobject]@{ Mod = $mod.Name; Status = "FAIL: $_" }
        $failed++
    }
}

if ($Only -and $results.Count -eq 0) { throw "no buildable module matched -Only $Only" }

Write-Host ""
$results | Format-Table -AutoSize

if ($failed -gt 0) { throw "$failed module(s) failed to build" }
Write-Host "all modules built" -ForegroundColor Green
