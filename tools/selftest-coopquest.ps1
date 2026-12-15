param(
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

$fail = 0
function Check($name, $cond, $detail) {
    if ($cond) {
        Write-Host ("  OK   " + $name) -ForegroundColor Green
    } else {
        Write-Host ("  FAIL " + $name + "  " + $detail) -ForegroundColor Red
        $script:fail++
    }
}

Write-Host '== 1. CoopQuest 源码与 LC 接线 ==' -ForegroundColor Cyan
$questDir = Join-Path $repo 'libs\CoopQuest'
foreach ($f in @('QuestDefinition.cs', 'QuestRecord.cs', 'QuestStore.cs', 'QuestRuntime.cs',
                 'QuestCampaignBehavior.cs', 'QuestMirror.cs', 'CoopQuestDisplay.cs', 'README.md')) {
    Check ("存在 libs\CoopQuest\" + $f) (Test-Path (Join-Path $questDir $f)) '缺失'
}

function ReadSrc($rel) { [System.IO.File]::ReadAllText((Join-Path $repo $rel), [System.Text.Encoding]::UTF8) }
$csproj = ReadSrc 'mods\LivingCharacters\LivingCharacters.csproj'
$sub = ReadSrc 'mods\LivingCharacters\SubModule.cs'
$lcq = ReadSrc 'mods\LivingCharacters\Quest\LcQuests.cs'
$lcqcmd = ReadSrc 'mods\LivingCharacters\Quest\LcQuestCommands.cs'
Check 'LC csproj 纳入 CoopQuest' ($csproj.Contains('..\..\libs\CoopQuest\**\*.cs')) '未纳入'
Check 'SubModule 安装任务层' ($sub.Contains('LcQuests.Install(starter);')) '未调用 Install'
Check 'SubModule Tick 任务层' ($sub.Contains('LcQuests.Tick();')) '未调用 Tick'
Check 'LcQuests 注册演示任务' ($lcq.Contains('试作任务：旧友的来信') -and $lcq.Contains('QuestApi.Install(starter, "livingCharacters")')) '缺失'
Check 'LcQuests 收集控制台命令' ($lcq.Contains('LcQuestCommands.Collect();')) '未调用 Collect'
Check '控制台命令组' ($lcqcmd.Contains('coop.debug.quest') -and $lcqcmd.Contains('[CommandLineFunctionality.CommandLineArgumentFunction("give", Group)]') -and $lcqcmd.Contains('[CommandLineFunctionality.CommandLineArgumentFunction("progress", Group)]') -and $lcqcmd.Contains('[CommandLineFunctionality.CommandLineArgumentFunction("complete", Group)]') -and $lcqcmd.Contains('[CommandLineFunctionality.CommandLineArgumentFunction("reload", Group)]')) '命令缺失'

Write-Host ''
Write-Host '== 2. 编译产物类型与入口 ==' -ForegroundColor Cyan
$asm = [System.Reflection.Assembly]::LoadFrom($ModDll)
$flags = [System.Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$api = $asm.GetType('CoopQuest.QuestApi', $false)
Check 'QuestApi 类型' ($null -ne $api) '缺失'
if ($null -ne $api) {
    foreach ($m in @('Install', 'Tick', 'Register', 'Assign', 'SetProgress', 'Complete', 'Has', 'Progress',
                     'SetLocalHeroProvider', 'GetDefinitions', 'TryGetDefinition', 'GetRecords', 'Reload')) {
        Check ("QuestApi." + $m) ($null -ne $api.GetMethod($m, $flags)) '方法缺失'
    }
}

Check 'QuestStore 类型' ($null -ne $asm.GetType('CoopQuest.QuestStore', $false)) '缺失'
Check 'QuestMirror 类型' ($null -ne $asm.GetType('CoopQuest.QuestMirror', $false)) '缺失'
Check 'LcQuests 类型' ($null -ne $asm.GetType('LivingCharacters.LcQuests', $false)) '缺失'
$cmdType = $asm.GetType('LivingCharacters.LcQuestCommands', $false)
Check 'LcQuestCommands 类型' ($null -ne $cmdType) '缺失'
if ($null -ne $cmdType) {
    foreach ($m in @('Help', 'Defs', 'ListQuests', 'ListHeroes', 'Give', 'SetProgress', 'Complete', 'Cancel', 'Reload')) {
        $mi = $cmdType.GetMethod($m, $flags)
        $ok = $null -ne $mi -and $mi.IsStatic -and $mi.ReturnType.FullName -eq 'System.String'
        Check ("LcQuestCommands." + $m) $ok '方法缺失或签名不符'
    }
}

$store = $asm.GetType('CoopQuest.QuestStore', $false)
if ($null -ne $store) {
    $slug = $store.GetMethod('Slug', $flags).Invoke($null, [object[]]@('G942ayoJVw6z'))
    Check 'QuestStore.Slug 格式' ($slug -match '^G942ayoJVw6z-[0-9a-f]{8}$') ("实际: " + $slug)
}

Write-Host ''
if ($fail -eq 0) {
    Write-Host 'PASS: CoopQuest 任务中间层已接入 LC' -ForegroundColor Green
    exit 0
}
Write-Host ('FAIL: ' + $fail + ' 项失败') -ForegroundColor Red
exit 1
