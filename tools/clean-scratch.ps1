# 清理 _scratch 里越攒越大的部署备份（2026-12-08 新增）。
# 不加 -Apply 只打印，不动任何文件。
#
# 背景：install-dist-bundle.ps1 每次装模组前会把目标模块目录整份备份到 _scratch\deploy-backup-<时间>。
# 12-05~12-06 那会儿模块里还带着 RYB 的 65 个 RuntimeDataCache（每个 21 MB）+ 88 个 TPAC + 37 MB 日志，
# 一个备份就 1 GB，104 次部署攒出 38 GB。现在模块只有 9 个文件 / 377 KB，新备份只有几百 KB。
param(
  [int]$KeepBackups = 1,
  [switch]$Apply,
  [switch]$Build
)
$ErrorActionPreference = 'Stop'
$scratch = 'D:\File\WorkSpace\dsh-im\coop-mods-workspace\coop-mods\_scratch'
$buildRoot = 'D:\File\WorkSpace\dsh-im\coop-mods-workspace\coop-mods\_build'

function Get-Size($p) {
  if (-not (Test-Path -LiteralPath $p)) { return 0 }
  $s = (Get-ChildItem -LiteralPath $p -Recurse -File -Force -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum
  if ($null -eq $s) { return 0 }
  return [double]$s
}

$total = 0
$plan = @()

# 1) 部署备份：只留最近 $KeepBackups 个
# 按修改时间排，不能按名字：备份目录名前缀五花八门（banner-slot-fix-… / hook-ref-… / deploy-backup-…），字典序 ≠ 时间序。
$all = @(Get-ChildItem -LiteralPath $scratch -Directory -Force | Where-Object { $_.Name -like '*deploy-backup-*' } | Sort-Object LastWriteTime)
$drop = @($all | Select-Object -First ([Math]::Max(0, $all.Count - $KeepBackups)))
'部署备份：共 {0} 个，保留 {1} 个（{2}），待删 {3} 个' -f $all.Count, $KeepBackups, (($all | Select-Object -Last $KeepBackups | ForEach-Object { $_.Name }) -join ', '), $drop.Count
foreach ($d in $drop) { $plan += [pscustomobject]@{ Name = $d.Name; Path = $d.FullName; MB = [math]::Round((Get-Size $d.FullName)/1MB, 1) } }

# 2) 测试服 / 诊断产物（只删明确列出的目录，saves 与 testserver\data 不动）
if ($Build) {
  $targets = @(
    (Join-Path $buildRoot 'testserver\server-mastery'),
    (Join-Path $buildRoot 'perkreset-fixed-server'),
    (Join-Path $buildRoot 'diag'),
    (Join-Path $buildRoot 'dlldump'),
    (Join-Path $buildRoot 'perkreset-fixed-save-smoke'),
    (Join-Path $buildRoot 'perkreset-fixed-smoke'),
    (Join-Path $buildRoot 'perkreset-audit')
  )
  foreach ($t in $targets) {
    if (Test-Path -LiteralPath $t) { $plan += [pscustomobject]@{ Name = (Split-Path $t -Leaf); Path = $t; MB = [math]::Round((Get-Size $t)/1MB, 1) } }
  }
}

$plan | Sort-Object MB -Descending | Select-Object -First 10 Name, MB | Format-Table -AutoSize | Out-String
$total = ($plan | Measure-Object -Property MB -Sum).Sum
if ($null -eq $total) { $total = 0 }

'合计可释放：{0} GB（{1} 项）' -f [math]::Round($total/1024, 2), $plan.Count
if (-not $Apply) {
  'DRY RUN：什么都没删。确认后加 -Apply 执行。'
  exit 0
}

$freed = 0
foreach ($item in $plan) {
  try { Remove-Item -LiteralPath $item.Path -Recurse -Force; $freed += $item.MB }
  catch { '删除失败（先关掉游戏/服务器再试）：' + $item.Path }
}
'已删除 {0} 项，释放 {1} GB' -f $plan.Count, [math]::Round($freed/1024, 2)