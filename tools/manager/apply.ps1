# coop-mods:begin/end 是 apply.ps1 识别 main/preload 注入块的唯一锚点。

param(
    [string]$Install = $env:COOP_MANAGER_ROOT,
    [switch]$Check,
    [switch]$Remove
)

$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$utf8 = New-Object System.Text.UTF8Encoding($false)
$markerBegin = '/* ==== coop-mods:begin ===='
$markerEnd = '/* ==== coop-mods:end ==== */'
$scriptTags = '<script src="./coop-mods-schema.js"></script><script src="./coop-mods.js"></script>'

function Fail($msg) {
    Write-Host ""
    Write-Host "[失败] $msg" -ForegroundColor Red
    exit 1
}

function Find-Install {
    $candidates = @()
    if ($Install) { $candidates += $Install }
    $candidates += 'D:\File\WorkSpace\dsh-im\coop-mods-workspace\COOP 1.5.7\DedicatedServer-v019'
    $candidates += 'D:\File\WorkSpace\dsh-im\coop-mods-workspace\COOP 1.4.8\DedicatedServer'
    if ($env:ProgramFiles) {
        $candidates += (Join-Path $env:ProgramFiles 'Steam\steamapps\workshop\content\261550\3770450698\DedicatedServer')
    }
    foreach ($c in $candidates) {
        if ($c -and (Test-Path (Join-Path $c 'resources\app\dist\index.html'))) { return $c }
    }
    return $null
}

function Read-Text([string]$path) {
    $bytes = [System.IO.File]::ReadAllBytes($path)
    $bom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
    $text = [System.Text.Encoding]::UTF8.GetString($bytes)
    if ($bom) { $text = $text.TrimStart([char]0xFEFF) }
    return @{ Text = $text; Bom = $bom }
}

function Write-Text([string]$path, [string]$text, [bool]$bom) {
    [System.IO.File]::WriteAllText($path, $text, (New-Object System.Text.UTF8Encoding($bom)))
}

$root = Find-Install
if (-not $root) { Fail "找不到管理器安装目录（resources\app\dist\index.html）。用 -Install <DedicatedServer 目录> 指定。" }

$appDir = Join-Path $root 'resources\app'
$dist = Join-Path $appDir 'dist'
$htmlPath = Join-Path $dist 'index.html'
$mainPath = Join-Path $appDir 'dist-electron\index.js'
$preloadPath = Join-Path $appDir 'dist-electron\index.mjs'
$ourJs = Join-Path $dist 'coop-mods.js'
$ourSchema = Join-Path $dist 'coop-mods-schema.js'
$hoiSound = Join-Path $dist 'hoi-declare-war.wav'

foreach ($p in @($htmlPath, $mainPath, $preloadPath)) {
    if (-not (Test-Path $p)) { Fail "缺少文件：$p" }
}

Write-Host "管理器目录: $root" -ForegroundColor DarkGray
Write-Host ""

function Remove-Injection {
    $html = Read-Text $htmlPath
    $inserted = $scriptTags + "`r`n  </body>"
    if ($html.Text.Contains($inserted)) {
        Write-Text $htmlPath ($html.Text.Replace($inserted, '</body>')) $html.Bom
        Write-Host "  - index.html: 移除 script 引用"
    } elseif ($html.Text.Contains($scriptTags)) {
        Write-Text $htmlPath ($html.Text.Replace($scriptTags, '')) $html.Bom
        Write-Host "  - index.html: 移除 script 引用（非标准插入位置）"
    }

    foreach ($path in @($mainPath, $preloadPath)) {
        $doc = Read-Text $path
        $pattern = '(?s)(\r?\n)*' + [regex]::Escape($markerBegin) + '.*?' + [regex]::Escape($markerEnd)
        if ($doc.Text -match $pattern) {
            $body = ([regex]::Replace($doc.Text, $pattern, '')).TrimEnd()
            # 尾部空白必须按注入前备份恢复，不能统一补换行。
            $tail = ''
            $bak = $path + '.bak-coopmods'
            if (Test-Path $bak) {
                $bakText = (Read-Text $bak).Text
                $m = [regex]::Match($bakText, '(\s*)$')
                if ($m.Success) { $tail = $m.Groups[1].Value }
            }
            Write-Text $path ($body + $tail) $doc.Bom
            Write-Host ("  - {0}: 移除注入块" -f (Split-Path $path -Leaf))
        }
    }

    foreach ($f in @($ourJs, $ourSchema, $hoiSound)) {
        if (Test-Path $f) { Remove-Item -LiteralPath $f -Force; Write-Host ("  - 删除 {0}" -f (Split-Path $f -Leaf)) }
    }
}

if ($Remove) {
    Write-Host "== 撤销注入 ==" -ForegroundColor Cyan
    Remove-Injection
    Write-Host ""
    Write-Host "已还原。重启管理器生效。" -ForegroundColor Green
    exit 0
}

$html = Read-Text $htmlPath
$main = Read-Text $mainPath
$preload = Read-Text $preloadPath

$hasHtml = $html.Text.Contains($scriptTags)
$hasMain = $main.Text.Contains($markerBegin)
$hasPreload = $preload.Text.Contains($markerBegin)

Write-Host "== 当前状态 ==" -ForegroundColor Cyan
Write-Host ("  index.html script  : {0}" -f $(if ($hasHtml) { '已注入' } else { '未注入' }))
Write-Host ("  preload bridge     : {0}" -f $(if ($hasPreload) { '已注入' } else { '未注入' }))
Write-Host ("  main IPC           : {0}" -f $(if ($hasMain) { '已注入' } else { '未注入' }))
Write-Host ""

if ($Check) {
    if ($hasHtml -and $hasMain -and $hasPreload) { Write-Host "完整注入。" -ForegroundColor Green; exit 0 }
    Write-Host "尚未完整注入，去掉 -Check 运行即可应用。" -ForegroundColor Yellow
    exit 0
}

$lock = Join-Path $root 'BannerlordCoopServerManager.exe'
$running = Get-Process -Name 'BannerlordCoopServerManager' -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "[警告] 管理器正在运行，注入后需要完全退出再启动才生效。" -ForegroundColor Yellow
}

foreach ($path in @($htmlPath, $mainPath, $preloadPath)) {
    $backup = $path + '.bak-coopmods'
    if (-not (Test-Path $backup)) {
        Copy-Item -LiteralPath $path -Destination $backup
        Write-Host ("  backup: {0}" -f (Split-Path $backup -Leaf)) -ForegroundColor DarkGray
    }
}

Copy-Item -LiteralPath (Join-Path $here 'coop-mods.js') -Destination $ourJs -Force
$schemaText = Get-Content -LiteralPath (Join-Path $here 'schema.json') -Raw -Encoding UTF8
Write-Text $ourSchema ("window.__COOP_MODS_SCHEMA__ = " + $schemaText.Trim() + ";") $false
Write-Host "  + 拷入 coop-mods.js / coop-mods-schema.js" -ForegroundColor Green

$hoiSrc = Join-Path $here '..\..\mods\HOI\ModuleTemplate\ModuleSounds\declare_war_source.wav'
if (Test-Path -LiteralPath $hoiSrc) {
    Copy-Item -LiteralPath $hoiSrc -Destination $hoiSound -Force
    Write-Host "  + 拷入 HOI 试听音频 hoi-declare-war.wav" -ForegroundColor Green
} else {
    Write-Host "  ! 没找到 HOI 试听音频（跳过）：$hoiSrc" -ForegroundColor DarkYellow
}

$html = Read-Text $htmlPath
if (-not $html.Text.Contains($scriptTags)) {
    if ($html.Text -match '</body>') {
        $newHtml = $html.Text -replace '</body>', ($scriptTags + "`r`n  </body>")
    } else {
        $newHtml = $html.Text + "`r`n" + $scriptTags
    }
    Write-Text $htmlPath $newHtml $html.Bom
    Write-Host "  + index.html: 追加 script 引用" -ForegroundColor Green
}

$preload = Read-Text $preloadPath
if (-not $preload.Text.Contains($markerBegin)) {
    $block = Get-Content -LiteralPath (Join-Path $here 'preload-append.js') -Raw -Encoding UTF8
    $eol = if ($preload.Text.Contains("`r`n")) { "`r`n" } else { "`n" }
    Write-Text $preloadPath ($preload.Text.TrimEnd() + $eol + $eol + $block) $preload.Bom
    Write-Host "  + preload: 追加 window.coopMods 桥" -ForegroundColor Green
}

$main = Read-Text $mainPath
if (-not $main.Text.Contains($markerBegin)) {
    $block = Get-Content -LiteralPath (Join-Path $here 'main-append.js') -Raw -Encoding UTF8
    $eol = if ($main.Text.Contains("`r`n")) { "`r`n" } else { "`n" }
    Write-Text $mainPath ($main.Text.TrimEnd() + $eol + $eol + $block) $main.Bom
    Write-Host "  + main: 追加 IPC（读写 mod-config.json 自定义段）" -ForegroundColor Green
}

Write-Host ""
Write-Host "== 注入完成 ==" -ForegroundColor Green
Write-Host "完全退出管理器（托盘 → 退出管理器）后重新启动，左侧导航会多出「模组增强」。" -ForegroundColor Cyan
Write-Host "撤销：powershell -File tools\manager\apply.ps1 -Remove" -ForegroundColor DarkGray
