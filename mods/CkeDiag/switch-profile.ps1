param(
    [ValidateSet('full', 'rhodok', 'amazon')][string]$Profile = 'full',
    [ValidateSet('client', 'server', 'both')][string]$Target = 'client',
    [ValidateSet('troops', 'items', 'world')][string[]]$Drop = @(),
    [string]$ClientRoot = $env:BANNERLORD_ROOT,
    [string]$ServerRoot = $env:COOP_SERVER_ROOT
)

# 合并模块的侧别开关：改写已部署模块目录里的 SubModule.xml，并按 profile 过滤 XML 条目与子模块。
#   rhodok = 只留罗多克（关掉亚马逊）；amazon = 只留亚马逊（关掉罗多克）；full = 全部恢复
# 代码侧同时读模块根目录的 profile.txt（CoopBridge.CkeProfile），两侧逻辑一起关。
# 换 profile 后要重启客户端；服务端也要同样换并重启，否则双端模块内容不一致。
# -Drop 在 profile 之上再裁内容，用于二分：troops=人物/兵种/领主/英雄，items=物品/装备/锻造，world=王国/家族/定居点/文化。

$ErrorActionPreference = 'Stop'

$src = $PSScriptRoot
$coop = Split-Path (Split-Path (Split-Path $src -Parent) -Parent) -Parent

if (-not $ClientRoot) { $ClientRoot = 'D:\Games\steam\steamapps\common\Mount & Blade II Bannerlord' }
if (-not $ServerRoot) { $ServerRoot = Join-Path $coop 'DedicatedServer-v019' }

$baseXml = Join-Path $src 'ModuleTemplate\SubModule.xml'
$rhoMd = Join-Path (Join-Path $src '..\RhodokDLC') 'ModuleTemplate\ModuleData'
$amzMd = Join-Path (Join-Path $src '..\AmazonKingdom') 'ModuleTemplate\ModuleData'

if (-not (Test-Path -LiteralPath $baseXml)) { throw "找不到 $baseXml" }

$targets = @()
if ($Target -eq 'client' -or $Target -eq 'both') { $targets += @{ Name = 'client'; Root = $ClientRoot; Modules = 'Modules' } }
if ($Target -eq 'server' -or $Target -eq 'both') { $targets += @{ Name = 'server'; Root = $ServerRoot; Modules = 'engine\Modules' } }

function Get-Owner([string]$path)
{
    if ([string]::IsNullOrWhiteSpace($path)) { return 'both' }
    if (Test-Path -LiteralPath (Join-Path $rhoMd ($path + '.xml'))) { return 'rhodok' }
    if (Test-Path -LiteralPath (Join-Path $amzMd ($path + '.xml'))) { return 'amazon' }
    return 'both'
}

$keepRhodok = $Profile -ne 'amazon'
$keepAmazon = $Profile -ne 'rhodok'

$dropMap = @{
    # 兵种拓展靠这几个 XmlNode 挂 <同名>.xslt 到原版 XML 上；关掉它们就只留模组自带的角色定义
    'troops' = '^(t6_noble|commoner_troops|noble_troops|new_spear_troops|battania_noble_troops)$'
    'items'  = 'Items|Weapons|Equipment|Crafting|^rho_sling_modifiers$|^rho_weapon_descriptions$'
    'world'  = 'Kingdom|Clans|Settlements|Culture|^spcultures$|^spclans$|^kingdoms$|^settlements$'
}
$dropRx = $null
if ($Drop.Count -gt 0)
{
    $dropRx = ($Drop | ForEach-Object { $dropMap[$_] }) -join '|'
}

$written = 0
foreach ($t in $targets)
{
    $modDir = Join-Path (Join-Path $t.Root $t.Modules) 'CalradiaKingdomExpansion'
    if (-not (Test-Path -LiteralPath $modDir)) { Write-Warning "跳过（没有模块）: $modDir"; continue }

    [xml]$doc = Get-Content -LiteralPath $baseXml -Raw -Encoding UTF8

    $xmls = $doc.Module.SelectSingleNode('Xmls')
    if ($xmls -ne $null)
    {
        foreach ($node in @($xmls.ChildNodes))
        {
            if ($node.NodeType -ne 'Element') { continue }
            $owner = Get-Owner $node.XmlName.path
            if (($owner -eq 'rhodok' -and -not $keepRhodok) -or ($owner -eq 'amazon' -and -not $keepAmazon))
            {
                [void]$xmls.RemoveChild($node)
                continue
            }
            if ($dropRx -and $node.XmlName.path -match $dropRx)
            {
                [void]$xmls.RemoveChild($node)
                continue
            }
        }
    }

    $subs = $doc.Module.SelectSingleNode('SubModules')
    if ($subs -ne $null)
    {
        foreach ($sm in @($subs.ChildNodes))
        {
            if ($sm.NodeType -ne 'Element') { continue }
            $dll = [string]$sm.DLLName.value
            if (($dll -eq 'RhodokDLC.dll' -and -not $keepRhodok) -or ($dll -eq 'AmazonKingdom.dll' -and -not $keepAmazon))
            {
                [void]$subs.RemoveChild($sm)
            }
        }
    }

    $settings = New-Object System.Xml.XmlWriterSettings
    $settings.Indent = $true
    $settings.Encoding = New-Object System.Text.UTF8Encoding($true)
    $writer = [System.Xml.XmlWriter]::Create((Join-Path $modDir 'SubModule.xml'), $settings)
    try { $doc.Save($writer) } finally { $writer.Close() }

    Set-Content -LiteralPath (Join-Path $modDir 'profile.txt') -Value $Profile -Encoding ASCII

    $subCount = @($doc.Module.SelectSingleNode('SubModules').ChildNodes | Where-Object { $_.NodeType -eq 'Element' }).Count
    $xmlCount = @($doc.Module.SelectSingleNode('Xmls').ChildNodes | Where-Object { $_.NodeType -eq 'Element' }).Count
    Write-Host ("[{0}] profile={1} SubModules={2} XmlNodes={3} -> {4}" -f $t.Name, $Profile, $subCount, $xmlCount, $modDir)
    $written++
}

Write-Host ("完成：写入 {0} 个模块目录。换回全量用 -Profile full。" -f $written)
