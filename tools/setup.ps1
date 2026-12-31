[CmdletBinding()]
param([string]$UserDir, [switch]$Apply)

$ErrorActionPreference = 'Stop'
if (-not $UserDir) {
    $UserDir = Get-ItemPropertyValue -LiteralPath 'HKCU:\Software\Rime\Weasel' -Name RimeUserDir -ErrorAction SilentlyContinue
    if (-not $UserDir) { $UserDir = Join-Path $env:APPDATA 'Rime' }
}
$UserDir = (Get-Item -LiteralPath $UserDir).FullName
Write-Host "小狼毫用户目录 $UserDir"
if (-not (Test-Path -LiteralPath (Join-Path $UserDir 'rime_ice.schema.yaml') -PathType Leaf)) {
    throw '未找到 rime_ice.schema.yaml。请安装雾凇拼音 full 或通过 -UserDir 指定正确的用户目录。'
}
$templates = Join-Path $PSScriptRoot 'templates'
$files = @('lua\custom_punct.lua','lua\phrase_pos.lua','opencc\kaomoji.txt','opencc\kaomoji.json',
    'my_phrases.txt','weasel.custom.yaml','default.custom.yaml','rime_ice.custom.yaml')
foreach ($file in $files) {
    if (-not (Test-Path -LiteralPath (Join-Path $templates $file) -PathType Leaf)) { throw "缺少模板 $file" }
}
foreach ($file in $files) {
    $dest = Join-Path $UserDir $file
    if (Test-Path -LiteralPath $dest) {
        Write-Host "保留已有文件，请自行对照模板合并  $file"
    } elseif ($Apply) {
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
        [IO.File]::Copy((Join-Path $templates $file), $dest, $false)
        Write-Host "已添加  $file"
    } else { Write-Host "待添加  $file" }
}
if ($Apply) { Write-Host '核对配置后，请通过小狼毫托盘菜单重新部署。' }
else { Write-Host '仅预览，未写入。确认目录并备份后，加 -Apply 执行。' }
