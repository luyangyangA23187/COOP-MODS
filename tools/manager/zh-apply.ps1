# 汉化「字典重放」：Coop 更新后，把英文重新换成中文（不需要等新补丁）。
#
#   powershell -File tools\manager\zh-apply.ps1            # 只检查（推荐先跑）
#   powershell -File tools\manager\zh-apply.ps1 -Apply     # 写入（自动备份 *.bak-zh）
#   powershell -File tools\manager\zh-apply.ps1 -Revert    # 从 *.bak-zh 还原
#
# 原理：不再整份替换 bundle + SHA 校验，而是拿字典对**当前版本**的文件做字符串字面量替换、
# 按命令 id 合并指令目录；命中不了会写 zh-missed-*.txt，补词条即可。
#
# 注意：这套只管 UI/指令的汉化；模组配置页是我们自己的 tab（apply.ps1 注入），不在这里。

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
