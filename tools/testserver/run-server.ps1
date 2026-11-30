param(
    [string]$ServerRoot = 'D:\Games\steam\steamapps\workshop\content\261550\3770450698\DedicatedServer',
    [string]$DataRoot = '',
    [int]$ServerNum = 1,
    [int]$PortBase = 5000,
    [int]$Port = 0,
    [string]$SaveName = '',
    [string]$SaveSource = '',
    [string[]]$Modules = @('xxFemaleHead', 'MultipleFix', 'CoopFamily'),
    [float]$Speed = 8,
    [string]$RadiusDays = '',
    [int]$RunSeconds = 0,
    [switch]$NoKeepPlaying,
    [switch]$KeepModules,
    [switch]$Clean
)

# 测试服务器：独立 data-dir + 独立端口起 1..N 个 DedicatedServer，只加载我们的模组。
#
# 单开（默认端口 5000）：
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\testserver\run-server.ps1 `
#     -SaveSource "...\saves\嫖娼时代.sav"
#
# 多开交叉验证（端口 5000/5001/5002，各自独立世界，跑完打一张对照表）：
#   ... -ServerNum 3 -SaveSource "...\saves\嫖娼时代.sav" -Speed 16 -RunSeconds 120
#
# 多开 + 每组不同参数（3 个实例分别用半径 0.5 / 2.5 / 4 天）：
#   ... -ServerNum 3 -RadiusDays 0.5,2.5,4
#
# 运行中（每个实例一个目录）：
#   看日志   _build\testserver\run\s1\console.log
#   发命令   Set-Content _build\testserver\run\s1\cmd.txt 'coop.debug.players.list'
#   停服     New-Item _build\testserver\run\s1\stop.txt -ItemType File
#   单开时用 _build\testserver\run\console.log（不带 s1）

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $ServerRoot 'BannerlordCoopServer.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "server exe not found: $exe" }
if ($ServerNum -lt 1) { throw '-ServerNum must be >= 1' }
if ($Port -gt 0 -and $ServerNum -gt 1) { throw '多开时用 -PortBase，不要用 -Port' }

if ([string]::IsNullOrWhiteSpace($DataRoot)) {
    $DataRoot = Join-Path $repo '_build\testserver\data'
}
$runRoot = Join-Path $repo '_build\testserver\run'

if ($Clean) {
    foreach ($p in @($DataRoot, $runRoot)) {
        if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Recurse -Force }
    }
}

# 每个实例的半径（可选）：0.5,2.5,4 -> 依次分配；只给一个值就全部用它
$radiusList = @()
if (-not [string]::IsNullOrWhiteSpace($RadiusDays)) {
    $radiusList = $RadiusDays.Split(',') | ForEach-Object { $_.Trim() } | Where-Object { $_.Length -gt 0 }
    foreach ($r in $radiusList) {
        $parsed = 0.0
        if (-not [float]::TryParse($r, [ref]$parsed)) { throw "bad -RadiusDays value: $r" }
    }
}

# ── 存档来源（先定位好，后面每个实例各拷一份）────────────────────────────
$savePath = $null
$saveBaseName = $SaveName
if (-not [string]::IsNullOrWhiteSpace($SaveSource)) {
    if (-not (Test-Path -LiteralPath $SaveSource)) { throw "save not found: $SaveSource" }
    $savePath = (Get-Item -LiteralPath $SaveSource).FullName
    if ([string]::IsNullOrWhiteSpace($saveBaseName)) { $saveBaseName = [System.IO.Path]::GetFileNameWithoutExtension($savePath) }
}

# ── KeepPlaying（多开只装一份，日志按实例分开）────────────────────────────
$keepPlayingInstalled = $false
$keepPlayingDir = Join-Path $ServerRoot 'engine\Modules\KeepPlaying'
if (-not $NoKeepPlaying) {
    $kpSrc = Join-Path $PSScriptRoot 'KeepPlaying'
    $kpOut = Join-Path $repo '_build\testserver\KeepPlaying\out'
    $dotnet = & (Join-Path $repo 'tools\find-dotnet.ps1')
    & $dotnet build (Join-Path $kpSrc 'KeepPlaying.csproj') -c Release -o $kpOut --nologo | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "KeepPlaying build failed ($LASTEXITCODE)" }

    if (Test-Path -LiteralPath $keepPlayingDir) { Remove-Item -LiteralPath $keepPlayingDir -Recurse -Force }
    New-Item -ItemType Directory -Force -Path (Join-Path $keepPlayingDir 'bin\Win64_Shipping_Server') | Out-Null
    Copy-Item -LiteralPath (Join-Path $kpOut 'KeepPlaying.dll') -Destination (Join-Path $keepPlayingDir 'bin\Win64_Shipping_Server\KeepPlaying.dll') -Force
    $subModuleXml = @'
<?xml version="1.0" encoding="utf-8"?>
<Module>
	<Name value="KeepPlaying"/>
	<Id value="KeepPlaying"/>
	<Version value="v1.0.0"/>
	<DefaultModule value="false"/>
	<ModuleCategory value="Singleplayer"/>
	<Official value="false"/>
	<DependedModules>
		<DependedModule Id="Native"/>
		<DependedModule Id="SandBoxCore"/>
		<DependedModule Id="Sandbox"/>
		<DependedModule Id="Coop"/>
	</DependedModules>
	<SubModules>
		<SubModule>
			<Name value="KeepPlaying"/>
			<DLLName value="KeepPlaying.dll"/>
			<SubModuleClassType value="KeepPlaying.KeepPlayingSubModule"/>
		</SubModule>
	</SubModules>
	<Xmls>
	</Xmls>
</Module>
'@
    [System.IO.File]::WriteAllText((Join-Path $keepPlayingDir 'SubModule.xml'), $subModuleXml.Replace("`r`n", "`n"), (New-Object System.Text.UTF8Encoding($false)))
    $keepPlayingInstalled = $true
}

$node = (Get-Command node -ErrorAction SilentlyContinue)
if (-not $node) { throw 'node not found in PATH' }
$harness = Join-Path $PSScriptRoot 'lib\harness.js'

$userCoopData = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Mount and Blade II Bannerlord\CoopData'
$userModConfig = Join-Path $userCoopData 'mod-config.json'
$eulaSource = Join-Path $userCoopData 'DedicatedServer\eula.txt'

$instances = @()

try {
    for ($i = 1; $i -le $ServerNum; $i++) {
        $instDataRoot = if ($ServerNum -eq 1) { $DataRoot } else { Join-Path $DataRoot ('s' + $i) }
        $instRunDir = if ($ServerNum -eq 1) { $runRoot } else { Join-Path $runRoot ('s' + $i) }
        $instDataDir = Join-Path $instDataRoot 'DedicatedServer'
        $instPort = if ($Port -gt 0) { $Port } elseif ($ServerNum -eq 1) { $PortBase } else { $PortBase + $i - 1 }

        New-Item -ItemType Directory -Force -Path $instDataDir | Out-Null
        New-Item -ItemType Directory -Force -Path $instRunDir | Out-Null
        $savesDir = Join-Path $instDataDir 'Game Saves'
        New-Item -ItemType Directory -Force -Path $savesDir | Out-Null

        $instSaveName = $saveBaseName
        if ($savePath) {
            Copy-Item -LiteralPath $savePath -Destination $savesDir -Force
            $json = [System.IO.Path]::ChangeExtension($savePath, '.json')
            if (Test-Path -LiteralPath $json) { Copy-Item -LiteralPath $json -Destination $savesDir -Force }
        }
        if ([string]::IsNullOrWhiteSpace($instSaveName)) {
            $existing = Get-ChildItem -LiteralPath $savesDir -Filter '*.sav' -File | Select-Object -First 1
            if (-not $existing) { throw 'no save: pass -SaveSource <x.sav> or -SaveName <name>' }
            $instSaveName = $existing.BaseName
        }

        # 模块列表（KeepPlaying 只在装了的时候加）
        $moduleList = New-Object System.Collections.Generic.List[string]
        foreach ($m in $Modules) {
            if (-not [string]::IsNullOrWhiteSpace($m) -and -not $moduleList.Contains($m)) { $moduleList.Add($m) }
        }
        if ($keepPlayingInstalled -and -not $moduleList.Contains('KeepPlaying')) { $moduleList.Add('KeepPlaying') }

        $modulesJson = ($moduleList | ForEach-Object { '"' + $_ + '"' }) -join ', '
        $serverConfig = @"
{
  "saveName": "$instSaveName",
  "modules": [$modulesJson],
  "autosaveMinutes": 0,
  "password": "",
  "port": $instPort,
  "logFile": true,
  "steam": false,
  "traceTick": false,
  "tracePublish": false,
  "traceBandits": false
}
"@
        [System.IO.File]::WriteAllText((Join-Path $instDataDir 'server-config.json'), $serverConfig, (New-Object System.Text.UTF8Encoding($false)))

        # mod-config：从真实配置复制，debug_log=true；可选按实例覆盖半径
        $instModConfig = Join-Path $instDataRoot 'mod-config.json'
        if (Test-Path -LiteralPath $userModConfig) {
            $text = [System.IO.File]::ReadAllText($userModConfig)
            $text = $text.Replace('"debug_log": false', '"debug_log": true')
            if ($radiusList.Count -gt 0) {
                $radius = if ($radiusList.Count -ge $i) { $radiusList[$i - 1] } else { $radiusList[$radiusList.Count - 1] }
                $text = $text -replace '"clan_recruit_radius_days":\s*[0-9.]+', ('"clan_recruit_radius_days": ' + $radius)
            }
            [System.IO.File]::WriteAllText($instModConfig, $text, (New-Object System.Text.UTF8Encoding($false)))
        }

        # EULA
        $eulaTarget = Join-Path $instDataDir 'eula.txt'
        if (-not (Test-Path -LiteralPath $eulaTarget) -and (Test-Path -LiteralPath $eulaSource)) {
            Copy-Item -LiteralPath $eulaSource -Destination $eulaTarget -Force
        }

        # 每个实例独立的日志目录（MultipleFix / KeepPlaying 都认这个变量）
        $env:TEST_SERVER_EXE = $exe
        $env:TEST_SERVER_CWD = $ServerRoot
        $env:TEST_DATA_DIR = $instDataDir
        $env:TEST_OUT_FILE = Join-Path $instRunDir 'console.log'
        $env:TEST_CMD_FILE = Join-Path $instRunDir 'cmd.txt'
        $env:TEST_STOP_FILE = Join-Path $instRunDir 'stop.txt'
        $env:KEEPPLAYING_SPEED = [string]$Speed
        $env:KEEPPLAYING_LOG_DIR = $instRunDir
        $env:MULTIPLEFIX_LOG_DIR = $instRunDir

        $proc = Start-Process -FilePath $node.Source -ArgumentList ('"{0}"' -f $harness) -PassThru -WindowStyle Hidden

        $instances += [pscustomobject]@{
            Index = $i
            Port = $instPort
            DataDir = $instDataDir
            RunDir = $instRunDir
            Proc = $proc
            Save = $instSaveName
        }
    }

    Write-Host ''
    Write-Host ('== 测试服务器 x' + $ServerNum + ' ==') -ForegroundColor Cyan
    foreach ($inst in $instances) {
        Write-Host ("  [s{0}] port={1}  data={2}" -f $inst.Index, $inst.Port, $inst.DataDir)
        Write-Host ("        console={0}" -f (Join-Path $inst.RunDir 'console.log')) -ForegroundColor DarkGray
    }
    Write-Host ''

    if ($RunSeconds -gt 0) {
        Write-Host ("跑 {0} 秒后自动停服……" -f $RunSeconds) -ForegroundColor DarkGray
        Start-Sleep -Seconds $RunSeconds
        foreach ($inst in $instances) {
            New-Item -ItemType File -Force -Path (Join-Path $inst.RunDir 'stop.txt') | Out-Null
        }
    }
    else {
        Write-Host '手动停服：给每个实例的 run 目录建 stop.txt（见上）' -ForegroundColor DarkGray
    }

    foreach ($inst in $instances) {
        try { Wait-Process -Id $inst.Proc.Id -Timeout 120 -ErrorAction SilentlyContinue } catch { }
    }
}
finally {
    foreach ($inst in $instances) {
        try { if (-not $inst.Proc.HasExited) { Stop-Process -Id $inst.Proc.Id -Force } } catch { }
    }
    if ($keepPlayingInstalled -and -not $KeepModules) {
        if (Test-Path -LiteralPath $keepPlayingDir) { Remove-Item -LiteralPath $keepPlayingDir -Recurse -Force }
        Write-Host 'KeepPlaying 模块已卸载（-KeepModules 可保留）' -ForegroundColor DarkGray
    }
}

# ── 结果对照表（多开交叉验证用）─────────────────────────────────────────
function Get-TextFile([string]$path) {
    if (-not (Test-Path -LiteralPath $path)) { return '' }
    try {
        $fs = [System.IO.File]::Open($path, 'Open', 'Read', 'ReadWrite')
        $sr = New-Object System.IO.StreamReader($fs, [System.Text.Encoding]::UTF8)
        $text = $sr.ReadToEnd()
        $sr.Close(); $fs.Close()
        return $text
    } catch {
        return ''
    }
}
function Get-LogLines([string]$path) {
    if (-not (Test-Path -LiteralPath $path)) { return @() }
    try {
        $fs = [System.IO.File]::Open($path, 'Open', 'Read', 'ReadWrite')
        $sr = New-Object System.IO.StreamReader($fs, [System.Text.Encoding]::UTF8)
        $text = $sr.ReadToEnd()
        $sr.Close(); $fs.Close()
        return ($text -split "`r?`n")
    } catch {
        return @()
    }
}

Write-Host ''
Write-Host '== 结果对照 ==' -ForegroundColor Cyan
$rows = @()
foreach ($inst in $instances) {
    $mf = Get-LogLines (Join-Path $inst.RunDir 'multiple_fix.log')
    $kp = Get-LogLines (Join-Path $inst.RunDir 'keep_playing.log')
    $cl = Get-LogLines (Join-Path $inst.RunDir 'console.log')

    $scans = @($mf | Where-Object { $_ -match '共追加' }).Count
    $foreign = @($mf | Where-Object { $_ -match 'FOREIGN' }).Count
    $own = @($mf | Where-Object { $_ -match ',own\]' }).Count
    $serving = @($cl | Where-Object { $_ -match 'server reports SERVING|SERVING' }).Count -gt 0
    $lastBeat = @($kp | Where-Object { $_ -match 'heartbeat' }) | Select-Object -Last 1
    $days = ''
    if ($lastBeat -and $lastBeat -match 'time=(.+?) advanced=(\d+)') {
        $days = ($matches[1].Trim()) + ' / ' + $matches[2] + ' ticks'
    }

    $rows += [pscustomobject]@{
        Instance = 's' + $inst.Index
        Port = $inst.Port
        Serving = $serving
        扫描行 = $scans
        '目标FOREIGN' = $foreign
        '目标own' = $own
        最后时间 = $days
    }
}
$rows | Format-Table -AutoSize
