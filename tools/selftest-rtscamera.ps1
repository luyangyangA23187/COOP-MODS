param(
    [string]$BannerlordRoot = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$ModDll = ''
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$modDir = Join-Path $repo 'mods\CoopRtsCamera'
if ([string]::IsNullOrEmpty($ModDll)) {
    $ModDll = Join-Path $modDir 'stage\CoopRtsCamera\bin\Win64_Shipping_Client\CoopRtsCamera.dll'
}
if (-not (Test-Path $ModDll)) {
    throw "CoopRtsCamera.dll not found: $ModDll (run tools\build-all.ps1 -Only CoopRtsCamera first)"
}

$gameBin = Join-Path $BannerlordRoot 'bin\Win64_Shipping_Client'
$nativeBin = Join-Path $BannerlordRoot 'Modules\Native\bin\Win64_Shipping_Client'
if (-not (Test-Path (Join-Path $gameBin 'TaleWorlds.MountAndBlade.dll'))) {
    throw "game assemblies not found under $gameBin"
}

$resolver = [System.ResolveEventHandler] {
    param($sender, $eventArgs)
    $simple = (New-Object System.Reflection.AssemblyName($eventArgs.Name)).Name
    $candidate = Join-Path $gameBin ($simple + '.dll')
    if (-not (Test-Path $candidate)) {
        $candidate = Join-Path $nativeBin ($simple + '.dll')
    }
    if (Test-Path $candidate) {
        return [System.Reflection.Assembly]::LoadFrom($candidate)
    }
    return $null
}
[System.AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)

foreach ($name in @('TaleWorlds.Library', 'TaleWorlds.Core', 'TaleWorlds.ObjectSystem',
                    'TaleWorlds.Localization', 'TaleWorlds.DotNet', 'TaleWorlds.Engine',
                    'TaleWorlds.InputSystem', 'TaleWorlds.ScreenSystem', 'TaleWorlds.TwoDimension',
                    'TaleWorlds.MountAndBlade', 'TaleWorlds.CampaignSystem', 'TaleWorlds.SaveSystem')) {
    [void][System.Reflection.Assembly]::LoadFrom((Join-Path $gameBin ($name + '.dll')))
}
foreach ($name in @('TaleWorlds.MountAndBlade.View', 'TaleWorlds.MountAndBlade.GauntletUI',
                    'TaleWorlds.MountAndBlade.ViewModelCollection', 'TaleWorlds.GauntletUI',
                    'TaleWorlds.GauntletUI.Data', 'TaleWorlds.GauntletUI.BaseTypes')) {
    $candidate = Join-Path $nativeBin ($name + '.dll')
    if (Test-Path $candidate) { [void][System.Reflection.Assembly]::LoadFrom($candidate) }
}

$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
Write-Host ("assembly: " + $asm.GetName().Name + " " + $asm.GetName().Version) -ForegroundColor DarkGray

$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$script:failures = 0
$script:checks = 0

function Check([string]$name, [bool]$condition, [string]$detail = '') {
    $script:checks++
    if ($condition) {
        Write-Host ("  PASS  " + $name + $(if ($detail) { "  [" + $detail + "]" } else { "" })) -ForegroundColor Green
    } else {
        $script:failures++
        Write-Host ("  FAIL  " + $name + $(if ($detail) { "  [" + $detail + "]" } else { "" })) -ForegroundColor Red
    }
}

Write-Host "`n依赖面" -ForegroundColor Cyan
$refs = @($asm.GetReferencedAssemblies() | ForEach-Object { $_.Name })
$banned = @($refs | Where-Object { $_ -match '^(HarmonyLib|0Harmony|MonoMod|Common|protobuf-net|Coop\.Core|Coop)$' })
Check '不引用 HarmonyLib/0Harmony/Common/Coop' ($banned.Count -eq 0) ($banned -join ',')
Check '引用 TaleWorlds.MountAndBlade.View' ($refs -contains 'TaleWorlds.MountAndBlade.View')

Write-Host "`n挂载契约" -ForegroundColor Cyan
$viewType = $asm.GetType('CoopRtsCamera.CoopCameraView')
Check 'CoopCameraView 存在且 public' ($null -ne $viewType -and $viewType.IsPublic)
if ($null -ne $viewType) {
    $viewBase = $viewType.BaseType
    Check 'CoopCameraView 继承 MissionView' ($null -ne $viewBase -and $viewBase.Name -eq 'MissionView') $viewBase.FullName
    $defaultView = @($viewType.GetCustomAttributes($false) | Where-Object { $_.GetType().Name -eq 'DefaultView' })
    Check 'CoopCameraView 带 [DefaultView]（否则 ViewCreatorManager 收不到）' ($defaultView.Count -eq 1)
    $override = $viewType.GetMethod('UpdateOverridenCamera', $flags)
    Check 'CoopCameraView 覆写 UpdateOverridenCamera' ($null -ne $override -and $override.DeclaringType -eq $viewType)
}

$subType = $asm.GetType('CoopRtsCamera.CoopRtsCameraSubModule')
Check 'CoopRtsCameraSubModule 存在且 public' ($null -ne $subType -and $subType.IsPublic)
if ($null -ne $subType) {
    Check 'SubModule 继承 MBSubModuleBase' ($null -ne $subType.BaseType -and $subType.BaseType.Name -eq 'MBSubModuleBase')
    $hook = $subType.GetMethod('OnMissionBehaviorInitialize', $flags)
    Check 'SubModule 覆写 OnMissionBehaviorInitialize' ($null -ne $hook -and $hook.DeclaringType -eq $subType)
}

Write-Host "`n配置键与模板一致" -ForegroundColor Cyan
$cameraSrc = Join-Path $modDir 'Camera\CameraConfig.cs'
$commandSrc = Join-Path $modDir 'Command\CommandConfig.cs'
$orderUiSrc = Join-Path $modDir 'Ui\OrderPanelUi.cs'
$keys = @()
foreach ($path in @($cameraSrc, $commandSrc, $orderUiSrc)) {
    if (-not (Test-Path $path)) { throw "source not found: $path" }
    $keys += [regex]::Matches((Get-Content $path -Raw), '"(camera_[a-z0-9_]+|command_[a-z0-9_]+|orderui_[a-z0-9_]+)"') |
        ForEach-Object { $_.Groups[1].Value }
}
$keys = @($keys | Sort-Object -Unique)
$cameraCfg = $asm.GetType('CoopRtsCamera.CameraConfig')
$commandCfg = $asm.GetType('CoopRtsCamera.CommandConfig')
$orderPanelCfg = $asm.GetType('CoopRtsCamera.OrderPanelConfig')
$template = [string]$cameraCfg.GetProperty('DefaultText', $flags).GetValue($null, $null)
$template += [string]$commandCfg.GetProperty('DefaultText', $flags).GetValue($null, $null)
$template += [string]$orderPanelCfg.GetProperty('DefaultText', $flags).GetValue($null, $null)
$missing = @($keys | Where-Object { $template -notmatch ("(?m)^\s*" + [regex]::Escape($_) + "\s*=") })
Check ('源码里的 ' + $keys.Count + ' 个键都出现在默认模板') ($missing.Count -eq 0) ($missing -join ',')
$rangeKeys = @($keys | Where-Object { $template -match ("(?m)^\s*" + [regex]::Escape($_) + "\s*=\s*-?[0-9.]+\s*(\(|$)") })
Check '数值键在模板里带取值范围' ($rangeKeys.Count -ge 10) ($rangeKeys.Count.ToString() + ' 个')

Write-Host "`n默认值契约" -ForegroundColor Cyan
$configType = $asm.GetType('CoopRtsCamera.Config')
$parse = $configType.GetMethod('ParseText', $flags)
$cfg = $parse.Invoke($null, [object[]]@('', $null))
$enabledField = $configType.GetField('Enabled', $flags)
$cameraField = $configType.GetField('Camera', $flags)
$commandField = $configType.GetField('Command', $flags)
Check '总开关默认 true' ([bool]$enabledField.GetValue($cfg))
Check '相机默认开启' ([bool]$cameraField.GetValue($cfg).GetType().GetField('Enabled', $flags).GetValue($cameraField.GetValue($cfg)))
Check '指挥默认关闭（未实测前不接管左键）' (-not [bool]$commandField.GetValue($cfg).GetType().GetField('Enabled', $flags).GetValue($commandField.GetValue($cfg)))
$cfgOverride = $parse.Invoke($null, [object[]]@("camera_give_hero_to_ai = true`ncamera_hero_control = none", $null))
$camOverride = $cameraField.GetValue($cfgOverride)
$heroCtrl = $camOverride.GetType().GetField('HeroControl', $flags).GetValue($camOverride).ToString()
Check 'camera_hero_control=none 优先于 camera_give_hero_to_ai=true' ($heroCtrl -eq 'None') $heroCtrl

Write-Host "`n模块身份与双端一致" -ForegroundColor Cyan
$templateXml = Join-Path $modDir 'ModuleTemplate\SubModule.xml'
Check 'ModuleTemplate\SubModule.xml 存在' (Test-Path $templateXml)
if (Test-Path $templateXml) {
    [xml]$xml = Get-Content $templateXml -Raw
    $id = $xml.Module.Id.GetAttribute('value')
    $ver = $xml.Module.Version.value
    Check 'Id 为 CoopRtsCamera' ($id -eq 'CoopRtsCamera') $id
    $expected = 'v' + $asm.GetName().Version.Major + '.' + $asm.GetName().Version.Minor + '.' + $asm.GetName().Version.Build
    Check '版本与程序集一致' ($ver -eq $expected) ($ver + ' vs ' + $expected)
}
$srvXml = Join-Path $modDir 'ModuleTemplate\SubModule.Server.xml'
Check 'ModuleTemplate\SubModule.Server.xml 存在' (Test-Path $srvXml)
if (Test-Path $srvXml) {
    [xml]$sxml = Get-Content $srvXml -Raw
    Check '服务端变体 Id/版本与客户端一致' ($sxml.Module.Id.GetAttribute('value') -eq 'CoopRtsCamera' -and $sxml.Module.Version.value -eq 'v' + $asm.GetName().Version.Major + '.' + $asm.GetName().Version.Minor + '.' + $asm.GetName().Version.Build) $sxml.Module.Version.value
    Check '服务端变体不带 <SubModule>（引擎不加载 DLL）' (-not $sxml.Module.SubModules.HasChildNodes)
}

$stageClient = Join-Path $modDir 'stage\CoopRtsCamera\bin\Win64_Shipping_Client\CoopRtsCamera.dll'
$stageServer = Join-Path $modDir 'stage\CoopRtsCamera\bin\Win64_Shipping_Server\CoopRtsCamera.dll'
if ((Test-Path $stageClient) -and (Test-Path $stageServer)) {
    $h1 = (Get-FileHash $stageClient -Algorithm SHA256).Hash
    $h2 = (Get-FileHash $stageServer -Algorithm SHA256).Hash
    Check '双端 DLL 同哈希' ($h1 -eq $h2)
} else {
    Check 'stage 下双端 DLL 都在' $false
}

# 源码守卫：none 模式只停输入不改控制器、退出要恢复 HUD、摇杆分支不被鼠标分支吞掉
$viewSrc = [System.IO.File]::ReadAllText((Join-Path $modDir 'Camera\CameraView.cs'))
$rigSrc = [System.IO.File]::ReadAllText((Join-Path $modDir 'Camera\CameraRig.cs'))
Check 'none 模式不改 Agent.Controller' (-not $viewSrc.Contains('AgentControllerType.None'))
Check '退出自由视角恢复 HUD' ($viewSrc.Contains('CameraHud.SetHidden(false)'))
Check '摇杆旋转独立成方法' ($rigSrc.Contains('ApplyGamepadAxis'))

# 命令面板：只在自由视角下生效、由 SubModule 带配置安装、进入/退出都要通知
$uiSrc = [System.IO.File]::ReadAllText((Join-Path $modDir 'Ui\OrderPanelUi.cs'))
$subSrc = [System.IO.File]::ReadAllText((Join-Path $modDir 'SubModule.cs'))
$cfgSrc = [System.IO.File]::ReadAllText((Join-Path $modDir 'Config.cs'))
Check '命令面板只在自由视角内生效' ($uiSrc.Contains('_freeCamera && _config.Enabled'))
Check 'SubModule 用配置安装命令面板' ($subSrc.Contains('OrderPanelUi.Install(Cfg.OrderPanel)'))
Check 'CameraView 进入/退出都通知命令面板' ($viewSrc.Contains('OnFreeCameraChanged(true)') -and $viewSrc.Contains('OnFreeCameraChanged(false)'))
Check 'Config 注册 orderui 键并按段输出模板' ($cfgSrc.Contains('OrderPanel.Apply(key, value)') -and $cfgSrc.Contains('OrderPanelConfig.DefaultText'))
Check '命令面板不吞掉原版判定（找不到目标方法只警告）' ($uiSrc.Contains('1.5.7 里找不到目标方法，跳过补丁'))
Check '退出自由视角还原面板光标可见性' ($uiSrc.Contains('RestoreCursorVisibility'))
Write-Host ''
if ($script:failures -gt 0) {
    Write-Host ("FAILED: " + $script:failures + "/" + $script:checks) -ForegroundColor Red
    exit 1
}
Write-Host ("selftest-rtscamera: " + $script:checks + " checks passed") -ForegroundColor Green
exit 0
