
param([string]$Preferred = $env:COOP_DOTNET)

$ErrorActionPreference = 'Stop'

function Test-Candidate([string]$path) {
    if ([string]::IsNullOrWhiteSpace($path)) { return $null }

    $full = $null
    try {
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { return $null }
        $full = (Resolve-Path -LiteralPath $path).Path
    } catch {
        return $null
    }

    # 必须能列出 SDK；仅有 dotnet.exe 不足以构建。
    try {
        $sdks = & $full --list-sdks 2>$null
        if ($LASTEXITCODE -eq 0 -and $sdks) { return $full }
    } catch { }

    return $null
}

function First-Working([string[]]$paths) {
    foreach ($p in $paths) {
        $hit = Test-Candidate $p
        if ($hit) { return $hit }
    }
    return $null
}

$hit = Test-Candidate $Preferred
if ($hit) { Write-Output $hit; return }

$cmd = Get-Command dotnet -ErrorAction SilentlyContinue
if ($cmd) {
    $hit = Test-Candidate $cmd.Source
    if ($hit) { Write-Output $hit; return }
}

$repo = Split-Path -Parent $PSScriptRoot
$parent = Split-Path -Parent $repo
$grandparent = Split-Path -Parent $parent

$homeDotnet = if ($env:HOME) { Join-Path $env:HOME '.dotnet/dotnet' } else { '' }
$hit = First-Working @(
    (Join-Path $parent 'tools\dotnet\dotnet.exe'),
    (Join-Path $grandparent 'tools\dotnet\dotnet.exe'),
    (Join-Path $repo '_build\dotnet\dotnet.exe'),
    (Join-Path $parent '_build\dotnet\dotnet.exe'),
    (Join-Path $grandparent 'coop-zh\_build\dotnet\dotnet.exe'),
    'C:\Program Files\dotnet\dotnet.exe',
    '/usr/local/share/dotnet/dotnet',
    '/opt/homebrew/bin/dotnet',
    '/usr/bin/dotnet',
    $homeDotnet
)
if ($hit) { Write-Output $hit; return }

throw 'No usable dotnet SDK found. Set COOP_DOTNET or install dotnet SDK.'
