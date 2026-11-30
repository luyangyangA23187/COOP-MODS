# 返回一个**可用**（至少装了一个 SDK）的 dotnet.exe 路径。
# 只输出路径本身，供 build 脚本调用。
#
# 解析顺序：
#   1. $env:COOP_DOTNET
#   2. PATH 里的 dotnet（会真跑一次 --list-sdks 验证；本机的 PATH dotnet 是坏的）
#   3. 工作区里的便携 SDK：
#        <workspace>\tools\dotnet\dotnet.exe   ← 现在放这里
#        <repo>\_build\dotnet\dotnet.exe / <repo 上一级>\_build\dotnet\dotnet.exe
#        <repo 上两级>\coop-zh\_build\dotnet\dotnet.exe（老工作区，已删除，仅兜底）
#   4. C:\Program Files\dotnet\dotnet.exe
#
# 用法：
#   $dotnet = & (Join-Path $PSScriptRoot 'find-dotnet.ps1')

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

    # 能列出 SDK 才算可用：光有 dotnet.exe 但没装 SDK 是没法 build 的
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

# 目录约定（coop-mods-workspace）：
#   <workspace>\coop-mods\         ← 本仓库
#   <workspace>\tools\dotnet\      ← 便携 SDK（随工作区走，换机器整目录拷即可）
#   <workspace>\reference\         ← BannerlordCoop 等参考源码
$repo = Split-Path -Parent $PSScriptRoot
$parent = Split-Path -Parent $repo
$grandparent = Split-Path -Parent $parent

$hit = First-Working @(
    (Join-Path $parent 'tools\dotnet\dotnet.exe'),
    (Join-Path $repo '_build\dotnet\dotnet.exe'),
    (Join-Path $parent '_build\dotnet\dotnet.exe'),
    (Join-Path $grandparent 'coop-zh\_build\dotnet\dotnet.exe'),
    'C:\Program Files\dotnet\dotnet.exe'
)
if ($hit) { Write-Output $hit; return }

throw 'No usable dotnet SDK found. Set COOP_DOTNET to your dotnet.exe path.'
