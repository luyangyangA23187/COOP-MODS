# LivingCharacters 百科区块离线自检：不启动游戏，只验证「补丁能不能装上」。
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-lcsection.ps1
#
# 做的事：
#   1) 用客户端那套 .NET Framework 4.7.2 运行时加载游戏程序集（含 GauntletUI 那组）
#      + Coop 的 0Harmony + 我们的 LivingCharacters.dll（netstandard2.0 那一份）；
#   2) 反射把 Config.Current 打开 encyclopedia_section；
#   3) 调 EncyclopediaSectionPatch.TryInstall()，再用 Harmony.GetPatchInfo 复核：
#      - TaleWorlds.Engine.GauntletUI.GauntletLayer.LoadMovieAux 上有没有后置
#      - TaleWorlds.CampaignSystem.ViewModelCollection...EncyclopediaHeroPageVM.Refresh 上有没有后置
#   4) 打印 LoadMovieAux 的实际签名，确认「按名注入 dataSource」的前提没变
#      （签名一变，TryInstall 会自己判形状失败并回落纯文本）。
#
# 不会启动战役、不会建控件（建控件需要真的 UIContext），也不会改任何文件（日志写临时目录）。

param(
    [string]$BannerlordRoot = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$ModDll = ''
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrEmpty($ModDll)) {
    $ModDll = Join-Path $repo 'mods\LivingCharacters\stage\LivingCharacters\bin\Win64_Shipping_Client\LivingCharacters.dll'
}
if (-not (Test-Path $ModDll)) {
    throw "LivingCharacters.dll not found: $ModDll (run mods\LivingCharacters\build.ps1 first)"
}

$gameBin = Join-Path $BannerlordRoot 'bin\Win64_Shipping_Client'
$nativeBin = Join-Path $BannerlordRoot 'Modules\Native\bin\Win64_Shipping_Client'
$coopBin = Join-Path $BannerlordRoot 'Modules\Coop\bin\Win64_Shipping_Client'
if (-not (Test-Path (Join-Path $gameBin 'TaleWorlds.Engine.GauntletUI.dll'))) {
    throw "game UI assemblies not found under $gameBin"
}

$logDir = Join-Path ([System.IO.Path]::GetTempPath()) ('lcsection-selftest-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$env:LC_LOG_DIR = $logDir

$resolver = [System.ResolveEventHandler] {
    param($sender, $eventArgs)
    $simple = (New-Object System.Reflection.AssemblyName($eventArgs.Name)).Name
    foreach ($dir in @($gameBin, $nativeBin, $coopBin)) {
        $candidate = Join-Path $dir ($simple + '.dll')
        if (Test-Path $candidate) {
            return [System.Reflection.Assembly]::LoadFrom($candidate)
        }
    }
    return $null
}
[System.AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)

$loadOrder = @(
    'TaleWorlds.Library', 'TaleWorlds.Core', 'TaleWorlds.ObjectSystem', 'TaleWorlds.Localization',
    'TaleWorlds.MountAndBlade', 'TaleWorlds.InputSystem', 'TaleWorlds.TwoDimension',
    'TaleWorlds.ScreenSystem', 'TaleWorlds.GauntletUI', 'TaleWorlds.GauntletUI.Data',
    'TaleWorlds.Engine.GauntletUI', 'TaleWorlds.MountAndBlade.GauntletUI',
    'TaleWorlds.MountAndBlade.GauntletUI.Widgets',
    'TaleWorlds.CampaignSystem',
    'TaleWorlds.CampaignSystem.ViewModelCollection', 'TaleWorlds.Core.ViewModelCollection'
)
foreach ($name in $loadOrder) {
    $path = Join-Path $gameBin ($name + '.dll')
    if (Test-Path $path) {
        try { [void][System.Reflection.Assembly]::LoadFrom($path) }
        catch { Write-Host ("skip " + $name + ": " + $_.Exception.Message) -ForegroundColor DarkYellow }
    }
}

$harmonyPath = Join-Path $coopBin '0Harmony.dll'
if (-not (Test-Path $harmonyPath)) { throw "0Harmony.dll not found: $harmonyPath" }
$harmonyAsm = [System.Reflection.Assembly]::LoadFrom($harmonyPath)
Write-Host ("0Harmony: " + $harmonyPath) -ForegroundColor DarkGray

$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
Write-Host ("assembly: " + $asm.GetName().Name + " " + $asm.GetName().Version) -ForegroundColor DarkGray

$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'

# 日志/路径已收口到 CoopBridge（2026-11-29 重构）：Log.Init("LC", Paths.LogFile("LivingCharacters.log", "LC"), debug)。
# Paths.LogFile 认 LC_LOG_DIR（MultiOpen 测试分流），自检就是靠它把日志写进临时目录。
$bridgeLog = $asm.GetType('CoopBridge.Log', $true)
$bridgePaths = $asm.GetType('CoopBridge.Paths', $true)
$logPath = [string]$bridgePaths.GetMethod('LogFile', $flags).Invoke($null, [object[]]@([string]'LivingCharacters.log', [string]'LC'))
$bridgeLog.GetMethod('Init', $flags).Invoke($null, [object[]]@([string]'LC', $logPath, [bool]$false)) | Out-Null

$cfgType = $asm.GetType('LivingCharacters.Config', $true)
$cfg = $cfgType.GetField('Current', $flags).GetValue($null)
if ($null -eq $cfg) {
    $cfg = [Activator]::CreateInstance($cfgType, $true)
    $cfgType.GetField('Current', $flags).SetValue($null, $cfg)
}
$cfgType.GetField('Enable', $flags).SetValue($cfg, $true)
$cfgType.GetField('EncyclopediaSection', $flags).SetValue($cfg, $true)
# 事件走原版右侧列表（EncyclopediaEvents）；自建分区（encyclopedia_events_section）已在 2026-11-28 删除。
$cfgType.GetField('EncyclopediaEvents', $flags).SetValue($cfg, $true)

$sectionType = $asm.GetType('LivingCharacters.EncyclopediaSectionPatch', $true)
$ok = [bool]$sectionType.GetMethod('TryInstall', $flags).Invoke($null, @())
$installed = [bool]$sectionType.GetProperty('Installed', $flags).GetValue($null, $null)
$lastError = [string]$sectionType.GetField('LastError', $flags).GetValue($null)

$harmonyType = $harmonyAsm.GetType('HarmonyLib.Harmony', $true)
$getAll = $harmonyType.GetMethod('GetAllPatchedMethods', [System.Reflection.BindingFlags]'Static,Public')
$patched = @($getAll.Invoke($null, @()))

$engineAsm = [System.AppDomain]::CurrentDomain.GetAssemblies() |
    Where-Object { $_.GetName().Name -eq 'TaleWorlds.Engine.GauntletUI' } | Select-Object -First 1
$layerType = $engineAsm.GetType('TaleWorlds.Engine.GauntletUI.GauntletLayer', $true)
$loadMovieAux = $layerType.GetMethod('LoadMovieAux', [System.Reflection.BindingFlags]'Instance,NonPublic')

$vmAsm = [System.AppDomain]::CurrentDomain.GetAssemblies() |
    Where-Object { $_.GetName().Name -eq 'TaleWorlds.CampaignSystem.ViewModelCollection' } | Select-Object -First 1
$heroPageType = $vmAsm.GetType('TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Pages.EncyclopediaHeroPageVM', $true)
$refresh = $heroPageType.GetMethod('Refresh', [System.Reflection.BindingFlags]'Instance,Public')

$getInfo = $harmonyType.GetMethod('GetPatchInfo', [System.Reflection.BindingFlags]'Static,Public')
function Get-PatchCounts($method) {
    if ($null -eq $method) { return @(0, 0, @()) }
    $hit = $patched | Where-Object { $_ -ne $null -and $_.DeclaringType -eq $method.DeclaringType -and $_.Name -eq $method.Name } |
        Select-Object -First 1
    if ($null -eq $hit) { return @(0, 0, @()) }
    $info = $getInfo.Invoke($null, [object[]]@([System.Reflection.MethodBase]$hit))
    if ($null -eq $info) { return @(0, 0, @()) }
    return @(@($info.Prefixes).Count, @($info.Postfixes).Count, @($info.Owners))
}

$loadCounts = Get-PatchCounts $loadMovieAux
$refreshCounts = Get-PatchCounts $refresh

# 公共 UI 扩展层（libs\CoopUiExtender）自检：
#   1) 原版「可折叠分区控件」能不能解析到（反射创建的前提）
#   2) 业务有没有把两个分区登记进去
$rendererType = $asm.GetType('CoopUiExtender.SectionRenderer', $false)
$extenderType = $asm.GetType('CoopUiExtender.CoopUiExtender', $false)
$themeOk = $false
$themeError = '<no SectionRenderer>'
$sectionCount = -1
if ($null -ne $rendererType) {
    $themeOk = [bool]$rendererType.GetMethod('ValidateTheme', $flags).Invoke($null, @())
    $themeError = [string]$rendererType.GetField('LastError', $flags).GetValue($null)
}
if ($null -ne $extenderType) {
    $specsField = $extenderType.GetField('Specs', $flags)
    if ($null -ne $specsField) { $sectionCount = @($specsField.GetValue($null)).Count }
}

$sig = '<not found>'
if ($null -ne $loadMovieAux) {
    $ps = @($loadMovieAux.GetParameters() | ForEach-Object { $_.ParameterType.Name + ' ' + $_.Name })
    $sig = $loadMovieAux.ReturnType.Name + ' LoadMovieAux(' + ($ps -join ', ') + ')'
}

Write-Host ""
Write-Host ("TryInstall() -> " + $ok)
Write-Host ("Installed    -> " + $installed + "   LastError='" + $lastError + "'")
Write-Host ("LoadMovieAux -> " + $sig)
Write-Host ("  prefixes=" + $loadCounts[0] + " postfixes=" + $loadCounts[1] + " owners=" + ($loadCounts[2] -join ', '))
Write-Host ("HeroPageVM.Refresh prefixes=" + $refreshCounts[0] + " postfixes=" + $refreshCounts[1] + " owners=" + ($refreshCounts[2] -join ', ') + "  (新架构不再挂这里，仅观察)")
Write-Host ("原版分区控件可解析 -> " + $themeOk + "   LastError='" + $themeError + "'")
Write-Host ("已登记分区数 -> " + $sectionCount + "（期望 >= 1：人格倾向；「近期事件」走原版列表，不登记分区）")

# 事件文本：结构化行（服务端发 id，客户端拼句子）的解析与兜底。
# 没有战役 -> Hero.Find 拿不到人 -> 必须退回服务端那句话，不能抛、不能显示乱码。
$eventTextOk = $false
$eventTextDetail = '<no HeroEventText>'
$textType = $asm.GetType('LivingCharacters.HeroEventText', $false)
if ($null -ne $textType) {
    $format = $textType.GetMethod('Format', $flags)
    $plainLine = [string]$format.Invoke($null, [object[]]@('· 暂无相关事件'))
    $fallbackLine = [string]$format.Invoke($null, [object[]]@('@1|released|npc_a|npc_b|||Wusur of the Jawwal 释放了 Hashan。'))
    $eventTextOk = ($plainLine -eq '· 暂无相关事件') -and ($fallbackLine -eq '· Wusur of the Jawwal 释放了 Hashan。')
    $eventTextDetail = "plain='" + $plainLine + "'  fallback='" + $fallbackLine + "'"
}
Write-Host ("事件文本解析 -> " + $eventTextOk + "   " + $eventTextDetail)

# 「近期事件」进原版右侧 History 列表：验证 Refresh 后置真的挂上了。
$historyInstalled = $false
$historyError = '<no EncyclopediaHistoryPatch>'
try {
    $histType = $asm.GetType('LivingCharacters.EncyclopediaHistoryPatch', $false)
    if ($null -ne $histType) {
        $historyInstalled = [bool]$histType.GetMethod('TryInstall', $flags).Invoke($null, @())
        $historyError = [string]$histType.GetField('LastError', $flags).GetValue($null)
        if ($historyInstalled -and $null -ne $refresh) {
            # 重新取一次已打补丁清单（之前那份快照在挂这条补丁之前取的）
            $patched = @($getAll.Invoke($null, @()))
            if ((Get-PatchCounts $refresh)[1] -lt 1) { $historyInstalled = $false }
        }
    }
} catch {
    $historyError = $_.Exception.Message
}
$refreshPostfixes = (Get-PatchCounts $refresh)[1]
Write-Host ("原版 History 注入 -> " + $historyInstalled + "   LastError='" + $historyError + "'   (HeroPageVM.Refresh postfixes=" + $refreshPostfixes + ")")

# 恩怨对话：原版 LordConversationsCampaignBehavior.GetReasonForEnmity 只有「被杀 / 被侮辱」两类来源，
# 我们用记忆层的积怨补第三条。这里只验补丁能不能挂上那个方法。
$enmityOk = $false
$enmityDetail = '<no EnmityDialoguePatch>'
try {
    $enmityType = $asm.GetType('LivingCharacters.EnmityDialoguePatch', $false)
    if ($null -ne $enmityType) {
        $enmityOk = [bool]$enmityType.GetMethod('TryInstall', $flags).Invoke($null, @())
        $enmityDetail = [string]$enmityType.GetField('LastError', $flags).GetValue($null)
        $csAsm = [System.AppDomain]::CurrentDomain.GetAssemblies() |
            Where-Object { $_.GetName().Name -eq 'TaleWorlds.CampaignSystem' } | Select-Object -First 1
        if ($null -ne $csAsm) {
            $talkType = $csAsm.GetType('TaleWorlds.CampaignSystem.CampaignBehaviors.LordConversationsCampaignBehavior', $false)
            if ($null -ne $talkType) {
                $enmityMethod = $talkType.GetMethod('GetReasonForEnmity',
                    [System.Reflection.BindingFlags]'Instance,Public')
                if ($null -ne $enmityMethod) {
                    $patched = @($getAll.Invoke($null, @()))
                    $enmityOk = $enmityOk -and ((Get-PatchCounts $enmityMethod)[1] -ge 1)
                    $enmityDetail = $enmityDetail + "  postfixes=" + (Get-PatchCounts $enmityMethod)[1]
                }
            }
        }
    }
} catch {
    $enmityDetail = $_.Exception.Message
}
Write-Host ("恩怨对话注入 -> " + $enmityOk + "   " + $enmityDetail)

# 家族界面「改外观」：入口挂在同一个 LoadMovieAux 上（自己的 Harmony id），
# 认到 ClanManagementVM 之后运行时插按钮。这里只验钩子真挂上、owner 对得上。
$appearanceOk = $false
$appearanceDetail = '<no ClanAppearanceButton>'
try {
    $appType = $asm.GetType('LivingCharacters.ClanAppearanceButton', $false)
    if ($null -ne $appType) {
        $cfgType.GetField('AppearanceEnable', $flags).SetValue($cfg, $true)
        $appearanceOk = [bool]$appType.GetMethod('TryInstall', $flags).Invoke($null, @())
        $appearanceDetail = "TryInstall=" + $appearanceOk
        if ($null -ne $loadMovieAux) {
            $patched = @($getAll.Invoke($null, @()))
            $counts = Get-PatchCounts $loadMovieAux
            $owners = @($counts[2])
            $appearanceOk = ($counts[1] -ge 2) -and ($owners -contains 'LivingCharacters.ClanAppearance')
            $appearanceDetail = $appearanceDetail + "  postfixes=" + $counts[1] + " owners=" + ($owners -join ',')
        }
    }
} catch {
    $appearanceOk = $false
    $appearanceDetail = $_.Exception.Message
}
Write-Host ("家族界面改外观接线 -> " + $appearanceOk + "   " + $appearanceDetail)

# 捏脸编辑器：走原版 BarberState，靠两条补丁（BodyGeneratorView 构造函数 / SaveCurrentCharacter）。
$barberOk = $false
$barberDetail = '<no AppearanceEditor>'
try {
    $editorType = $asm.GetType('LivingCharacters.AppearanceEditor', $false)
    if ($null -ne $editorType) {
        $cfgType.GetField('AppearanceEnable', $flags).SetValue($cfg, $true)
        $barberOk = [bool]$editorType.GetMethod('TryInstall', $flags).Invoke($null, @())
        $barberDetail = "TryInstall=" + $barberOk
        $gAsm = [System.AppDomain]::CurrentDomain.GetAssemblies() |
            Where-Object { $_.GetName().Name -eq 'TaleWorlds.MountAndBlade.GauntletUI' } | Select-Object -First 1
        $mAsm = [System.AppDomain]::CurrentDomain.GetAssemblies() |
            Where-Object { $_.GetName().Name -eq 'TaleWorlds.MountAndBlade' } | Select-Object -First 1
        if ($null -ne $gAsm -and $null -ne $mAsm) {
            $viewType = $gAsm.GetType('TaleWorlds.MountAndBlade.GauntletUI.BodyGenerator.BodyGeneratorView', $false)
            $genType = $mAsm.GetType('TaleWorlds.MountAndBlade.BodyGenerator', $false)
            $ctor = $null
            if ($null -ne $viewType) {
                foreach ($c in $viewType.GetConstructors()) {
                    $ps = @($c.GetParameters())
                    if ($ps.Count -ge 7 -and $ps[4].ParameterType.Name -eq 'BasicCharacterObject') { $ctor = $c; break }
                }
            }
            $save = if ($null -ne $genType) { $genType.GetMethod('SaveCurrentCharacter', [System.Reflection.BindingFlags]'Instance,Public') } else { $null }
            $patched = @($getAll.Invoke($null, @()))
            $owners = @()
            foreach ($target in @($ctor, $save)) {
                if ($null -ne $target) {
                    $hit = $patched | Where-Object { $_ -ne $null -and $_.DeclaringType -eq $target.DeclaringType -and $_.Name -eq $target.Name } | Select-Object -First 1
                    if ($null -ne $hit) {
                        $info = $getInfo.Invoke($null, [object[]]@([System.Reflection.MethodBase]$hit))
                        if ($null -ne $info) { $owners += @($info.Owners) }
                    }
                }
            }
            $barberOk = $barberOk -and (@($owners) -contains 'LivingCharacters.AppearanceBarber')
            $barberDetail = $barberDetail + "  owners=" + (@($owners) -join ',')
        }
    }
} catch {
    $barberOk = $false
    $barberDetail = $_.Exception.Message
}
Write-Host ("捏脸编辑器补丁 -> " + $barberOk + "   " + $barberDetail)
Write-Host ""

$pass = $installed -and ($loadCounts[1] -ge 1) -and $themeOk -and ($sectionCount -ge 1) -and $eventTextOk -and $historyInstalled -and $enmityOk -and $appearanceOk -and $barberOk
if ($pass) {
    Write-Host "PASS: UI 扩展层已装到 LoadMovieAux，原版分区控件可解析，人格倾向分区已登记，事件文本解析/兜底正常，原版 History 注入已挂，恩怨对话已挂，家族界面改外观已接线，捏脸补丁已挂" -ForegroundColor Green
} else {
    Write-Host "FAIL: UI 扩展层没装好（看下面的日志）" -ForegroundColor Red
}

$logFile = Join-Path $logDir 'LivingCharacters.log'
if (Test-Path $logFile) {
    Write-Host ""
    Write-Host "== LivingCharacters.log ==" -ForegroundColor Cyan
    Get-Content $logFile -Encoding UTF8
}

if (-not $pass) { exit 1 }
exit 0
