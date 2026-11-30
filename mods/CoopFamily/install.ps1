# CoopFamily installer (ASCII only; Chinese docs live in 安装说明.txt)
# usage: powershell -NoProfile -ExecutionPolicy Bypass -File install.ps1
$ErrorActionPreference = 'Stop'

$here = Split-Path -Parent $MyInvocation.MyCommand.Path

# --- locate paths -----------------------------------------------------------
# 换机器时可以先用环境变量覆盖：COOP_SERVER_ROOT / BANNERLORD_ROOT
$serverRoot = if ($env:COOP_SERVER_ROOT) { $env:COOP_SERVER_ROOT } else { 'D:\Games\steam\steamapps\workshop\content\261550\3770450698\DedicatedServer' }
$gameRoot   = if ($env:BANNERLORD_ROOT) { $env:BANNERLORD_ROOT } else { 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord' }
$docs       = [Environment]::GetFolderPath('MyDocuments')

if (-not (Test-Path $serverRoot)) {
    # fall back to the copy shipped inside the Coop game module
    $alt = Join-Path $gameRoot 'Modules\Coop\DedicatedServer'
    if (Test-Path $alt) { $serverRoot = $alt }
}
if (-not (Test-Path $serverRoot)) { throw "dedicated server folder not found" }
if (-not (Test-Path $gameRoot))   { throw "game folder not found" }

$serverModule = Join-Path $serverRoot 'engine\Modules\CoopFamily'
$clientModule = Join-Path $gameRoot 'Modules\CoopFamily'
$serverConfig = Join-Path $docs 'Mount and Blade II Bannerlord\CoopData\DedicatedServer\server-config.json'
$launcherData = Join-Path $docs 'Mount and Blade II Bannerlord\Configs\LauncherData.xml'

# --- guard: refuse to overwrite a running server ---------------------------
$locked = Join-Path $serverModule 'bin\Win64_Shipping_Server\CoopFamily.dll'
if (Test-Path $locked) {
    try {
        $fs = [System.IO.File]::Open($locked, 'Open', 'ReadWrite', 'None')
        $fs.Close()
    } catch {
        throw "server is running (CoopFamily.dll is locked). Stop the server and the launcher first."
    }
}

# --- copy module files ------------------------------------------------------
# 发布包里的布局是 <包>\CoopFamily；仓库里构建产物在 stage\CoopFamily
$srcModule = Join-Path $here 'CoopFamily'
if (-not (Test-Path $srcModule)) { $srcModule = Join-Path $here 'stage\CoopFamily' }
if (-not (Test-Path $srcModule)) { throw "payload missing: $srcModule (run build.ps1 first)" }

foreach ($target in @($serverModule, $clientModule)) {
    if (-not (Test-Path $target)) { New-Item -ItemType Directory -Force -Path $target | Out-Null }
    Copy-Item (Join-Path $srcModule '*') $target -Recurse -Force
    Write-Host "installed module -> $target"
}

# --- enable on the dedicated server ----------------------------------------
function Read-Utf8PreserveBom([string]$path) {
    $bytes = [System.IO.File]::ReadAllBytes($path)
    $text  = [System.Text.Encoding]::UTF8.GetString($bytes)
    return @{ Text = $text; Bom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) }
}

if (Test-Path $serverConfig) {
    $doc = Read-Utf8PreserveBom $serverConfig
    $text = $doc.Text

    if ($text -notmatch '"CoopFamily"') {
        $pattern = '("modules"\s*:\s*\[)([^\]]*)(\])'
        $m = [regex]::Match($text, $pattern)
        if (-not $m.Success) {
            Write-Warning 'could not find "modules" in server-config.json; add "CoopFamily" manually'
        } else {
            $inner = $m.Groups[2].Value.Trim()
            $newInner = if ($inner.Length -eq 0) { '"CoopFamily"' } else { $inner + ', "CoopFamily"' }
            $text = $text.Substring(0, $m.Index) + $m.Groups[1].Value + $newInner + $m.Groups[3].Value + $text.Substring($m.Index + $m.Length)
            [System.IO.File]::WriteAllText($serverConfig, $text, (New-Object System.Text.UTF8Encoding($false)))
            Write-Host 'server-config.json: CoopFamily added to "modules"'
        }
    } else {
        Write-Host 'server-config.json: already lists CoopFamily'
    }
} else {
    Write-Warning "server-config.json not found: $serverConfig"
}

# --- enable on the client launcher -----------------------------------------
if (Test-Path $launcherData) {
    $doc = Read-Utf8PreserveBom $launcherData
    $text = $doc.Text

    if ($text -notmatch '<Id>CoopFamily</Id>') {
        $block = @"
      <UserModData>
        <Id>CoopFamily</Id>
        <LastKnownVersion>v1.0.0</LastKnownVersion>
        <IsSelected>true</IsSelected>
      </UserModData>
"@
        $anchor = '<Id>MultipleFix</Id>'
        $idx = $text.IndexOf($anchor)
        if ($idx -lt 0) {
            Write-Warning 'could not find MultipleFix entry in LauncherData.xml; enable CoopFamily in the launcher Mods tab manually'
        } else {
            $end = $text.IndexOf('</UserModData>', $idx)
            if ($end -lt 0) { throw 'malformed LauncherData.xml' }
            $end += '</UserModData>'.Length
            $text = $text.Substring(0, $end) + "`r`n" + $block.TrimEnd() + $text.Substring($end)
            [System.IO.File]::WriteAllText($launcherData, $text, (New-Object System.Text.UTF8Encoding($false)))
            Write-Host 'LauncherData.xml: CoopFamily enabled'
        }
    } else {
        Write-Host 'LauncherData.xml: CoopFamily already present'
    }
} else {
    Write-Warning "LauncherData.xml not found: $launcherData"
}

Write-Host ''
Write-Host 'DONE. Config keys live in:' -ForegroundColor Green
Write-Host ("  " + (Join-Path $docs 'Mount and Blade II Bannerlord\CoopData\mod-config.json') + '  -> "familyRules"')
Write-Host 'Restart the server for changes to take effect.'
