
param(
    [string]$Install = $env:COOP_MANAGER_ROOT,
    [switch]$Apply,
    [switch]$Revert
)

$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot

function Fail($msg) { Write-Host ""; Write-Host "[失败] $msg" -ForegroundColor Red; exit 1 }

function Find-Install {
    $candidates = @()
    if ($Install) { $candidates += $Install }
    $candidates += @(
        'D:\Games\steam\steamapps\workshop\content\261550\3770450698\DedicatedServer',
        (Join-Path $env:ProgramFiles 'Steam\steamapps\workshop\content\261550\3770450698\DedicatedServer')
    )
    foreach ($c in $candidates) {
        if ($c -and (Test-Path (Join-Path $c 'resources\app\dist\index.html'))) { return $c }
    }
    return $null
}

$root = Find-Install
if (-not $root) { Fail "找不到管理器安装目录。用 -Install <DedicatedServer 目录> 指定。" }

$appDir = Join-Path $root 'resources\app'
$htmlPath = Join-Path $appDir 'dist\index.html'
$html = Get-Content -LiteralPath $htmlPath -Raw -Encoding UTF8
$jsName = ([regex]::Match($html, 'assets/(index-[^"'']+\.js)')).Groups[1].Value
$cssName = ([regex]::Match($html, 'assets/(index-[^"'']+\.css)')).Groups[1].Value
if (-not $jsName) { Fail "index.html 里找不到 index-*.js" }

$targets = @(
    (Join-Path $appDir ('dist\assets\' + $jsName)),
    (Join-Path $appDir 'dist-electron\index.js'),
    (Join-Path $appDir 'resources\commands.json')
)
if ($cssName) { $targets += (Join-Path $appDir ('dist\assets\' + $cssName)) }

if ($Revert) {
    $n = 0
    foreach ($t in $targets) {
        $bak = $t + '.bak-zh'
        if (Test-Path $bak) { Copy-Item -LiteralPath $bak -Destination $t -Force; Write-Host ("  还原 {0}" -f (Split-Path $t -Leaf)); $n++ }
    }
    if ($n -eq 0) { Write-Host "没有找到 *.bak-zh 备份。" -ForegroundColor Yellow }
    else { Write-Host "已还原 $n 个文件，重启管理器生效。" -ForegroundColor Green }
    exit 0
}

if (Get-Process -Name 'BannerlordCoopServerManager' -ErrorAction SilentlyContinue) {
    Write-Host "[提示] 管理器正在运行，写入后需要完全退出再启动。" -ForegroundColor Yellow
}

$args = @((Join-Path $here 'zh-replay.js'), $root)
if ($Apply) { $args += '--apply' } else { $args += '--check' }

& node @args
if ($LASTEXITCODE -ne 0) { Fail "zh-replay.js 执行失败（退出码 $LASTEXITCODE）" }
