# CoopFamily uninstaller (ASCII only)
# usage: powershell -NoProfile -ExecutionPolicy Bypass -File uninstall.ps1
$ErrorActionPreference = 'Continue'

$serverRoot = 'D:\Games\steam\steamapps\workshop\content\261550\3770450698\DedicatedServer'
$gameRoot   = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord'
$docs       = [Environment]::GetFolderPath('MyDocuments')

if (-not (Test-Path $serverRoot)) {
    $alt = Join-Path $gameRoot 'Modules\Coop\DedicatedServer'
    if (Test-Path $alt) { $serverRoot = $alt }
}

$serverModule = Join-Path $serverRoot 'engine\Modules\CoopFamily'
$clientModule = Join-Path $gameRoot 'Modules\CoopFamily'
$serverConfig = Join-Path $docs 'Mount and Blade II Bannerlord\CoopData\DedicatedServer\server-config.json'
$launcherData = Join-Path $docs 'Mount and Blade II Bannerlord\Configs\LauncherData.xml'

foreach ($target in @($serverModule, $clientModule)) {
    if (Test-Path $target) {
        Remove-Item $target -Recurse -Force -ErrorAction SilentlyContinue
        if (Test-Path $target) {
            Write-Warning "could not remove $target (server still running?)"
        } else {
            Write-Host "removed $target"
        }
    }
}

if (Test-Path $serverConfig) {
    $bytes = [System.IO.File]::ReadAllBytes($serverConfig)
    $text  = [System.Text.Encoding]::UTF8.GetString($bytes)
    $new = $text -replace '\s*,\s*"CoopFamily"', '' -replace '"CoopFamily"\s*,\s*', ''
    if ($new -ne $text) {
        [System.IO.File]::WriteAllText($serverConfig, $new, (New-Object System.Text.UTF8Encoding($false)))
        Write-Host 'server-config.json: CoopFamily removed from "modules"'
    }
}

if (Test-Path $launcherData) {
    $bytes = [System.IO.File]::ReadAllBytes($launcherData)
    $text  = [System.Text.Encoding]::UTF8.GetString($bytes)
    $pattern = '(?s)\s*<UserModData>\s*<Id>CoopFamily</Id>.*?</UserModData>'
    $new = [regex]::Replace($text, $pattern, '')
    if ($new -ne $text) {
        [System.IO.File]::WriteAllText($launcherData, $new, (New-Object System.Text.UTF8Encoding($false)))
        Write-Host 'LauncherData.xml: CoopFamily entry removed'
    }
}

Write-Host 'DONE. The "familyRules" block in mod-config.json is left untouched (harmless).'
