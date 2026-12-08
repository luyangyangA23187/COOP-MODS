
param(
    [Parameter(Mandatory = $true)][string]$Mod,
    [Parameter(Mandatory = $true)][string]$Version
)

$ErrorActionPreference = 'Stop'

if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Version must look like 1.2.3 (got '$Version')"
}

$repo = Split-Path -Parent $PSScriptRoot
$modDir = Join-Path $repo "mods\$Mod"
if (-not (Test-Path $modDir)) { throw "module not found: $modDir" }

$utf8 = New-Object System.Text.UTF8Encoding($false)
$changed = @()

$csproj = Get-ChildItem $modDir -Filter '*.csproj' | Select-Object -First 1
if ($csproj) {
    $text = [System.IO.File]::ReadAllText($csproj.FullName)
    $before = $text

    $text = [regex]::Replace($text, '<Version>[^<]*</Version>', "<Version>$Version</Version>")
    $text = [regex]::Replace($text, '<AssemblyVersion>[^<]*</AssemblyVersion>', "<AssemblyVersion>$Version.0</AssemblyVersion>")
    $text = [regex]::Replace($text, '<FileVersion>[^<]*</FileVersion>', "<FileVersion>$Version.0</FileVersion>")

    if ($text -notmatch '<Version>') {
        $text = $text -replace '(\s*)</PropertyGroup>', "`$1  <Version>$Version</Version>`$1  <AssemblyVersion>$Version.0</AssemblyVersion>`$1  <FileVersion>$Version.0</FileVersion>`$1</PropertyGroup>"
    }

    if ($text -ne $before) {
        [System.IO.File]::WriteAllText($csproj.FullName, $text, $utf8)
        $changed += $csproj.Name
    }
} else {
    Write-Warning "no .csproj under $modDir"
}

$subModule = Join-Path $modDir 'ModuleTemplate\SubModule.xml'
if (Test-Path $subModule) {
    $text = [System.IO.File]::ReadAllText($subModule)
    $new = [regex]::Replace($text, '<Version value="[^"]*"\s*/>', "<Version value=`"v$Version`" />")
    if ($new -ne $text) {
        [System.IO.File]::WriteAllText($subModule, $new, $utf8)
        $changed += 'ModuleTemplate\SubModule.xml'
    }
} else {
    Write-Warning "no ModuleTemplate\SubModule.xml under $modDir"
}

if ($changed.Count -eq 0) {
    Write-Host "nothing changed (already $Version?)" -ForegroundColor DarkYellow
} else {
    Write-Host "$Mod -> $Version  ($($changed -join ', '))" -ForegroundColor Green
    Write-Host "next: update CHANGELOG.md, then: git tag $Mod-v$Version" -ForegroundColor DarkGray
}
