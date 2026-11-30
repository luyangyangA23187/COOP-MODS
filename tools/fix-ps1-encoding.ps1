# 统一仓库内所有 .ps1 的编码与行尾，并检查语法。
#
# 背景：Windows PowerShell 5.1 按 ANSI 读无 BOM 的脚本，中文注释会吞掉下一行；
#       只写 LF 行尾时 here-string 与行尾续行也容易解析失败。
#       VSCode、git autocrlf、各种编辑器都可能把 BOM 抹掉，所以提供这个一键修复。
#
# 用法：
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\fix-ps1-encoding.ps1
#   powershell ... -File tools\fix-ps1-encoding.ps1 -Check     # 只报告，不改文件

param([switch]$Check)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$utf8Bom = New-Object System.Text.UTF8Encoding($true)
$lf = [string][char]10
$bad = 0
$fixed = 0

$files = Get-ChildItem $repo -Recurse -File -Filter *.ps1 |
    Where-Object { $_.FullName -notmatch '\\(bin|obj|stage|dist|node_modules)\\' }

foreach ($f in $files) {
    $bytes = [System.IO.File]::ReadAllBytes($f.FullName)
    $hasBom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
    $text = [System.IO.File]::ReadAllText($f.FullName, [System.Text.Encoding]::UTF8)
    $text = $text.TrimStart([char]0xFEFF)

    $hasReplacement = $text.Contains([char]0xFFFD)
    $loneLf = $text -match '(?<!\r)\n'

    $problems = @()
    if (-not $hasBom) { $problems += '缺 UTF-8 BOM' }
    if ($hasReplacement) { $problems += '含替换字符 U+FFFD，可能已被错误编码' }
    if ($loneLf) { $problems += '含 LF 单独行尾' }

    $errs = $null
    [System.Management.Automation.Language.Parser]::ParseFile($f.FullName, [ref]$null, [ref]$errs) | Out-Null
    if ($errs -and $errs.Count -gt 0) { $problems += ('语法错误: ' + $errs[0].Message) }

    if ($problems.Count -eq 0) { continue }

    $rel = $f.FullName.Substring($repo.Length + 1)
    $bad++
    Write-Host ('[bad] {0}  ({1})' -f $rel, ($problems -join '; ')) -ForegroundColor Yellow

    if ($Check) { continue }

    $arr = $text -split '\r?\n'
    $normalized = [string]::Join($lf, $arr)
    $normalized = $normalized -replace '\n', ([string][char]13 + $lf)
    [System.IO.File]::WriteAllText($f.FullName, $normalized, $utf8Bom)
    $fixed++

    $errs2 = $null
    [System.Management.Automation.Language.Parser]::ParseFile($f.FullName, [ref]$null, [ref]$errs2) | Out-Null
    if ($errs2 -and $errs2.Count -gt 0) {
        Write-Host ('      仍解析失败: ' + $errs2[0].Message) -ForegroundColor Red
    } else {
        Write-Host '      已重写为 UTF-8 BOM + CRLF' -ForegroundColor DarkGray
    }
}

Write-Host ''
if ($bad -eq 0) {
    Write-Host ('all {0} .ps1 files clean' -f $files.Count) -ForegroundColor Green
} elseif ($Check) {
    Write-Host ('{0} file(s) need fixing (re-run without -Check)' -f $bad) -ForegroundColor Yellow
} else {
    Write-Host ('fixed {0} / {1} file(s)' -f $fixed, $files.Count) -ForegroundColor Green
}
