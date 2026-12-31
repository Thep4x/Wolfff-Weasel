param(
    [switch]$Restart,
    [switch]$StopRunning,
    [switch]$Test
)

$ErrorActionPreference = 'Stop'

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir = Join-Path $scriptDir 'src'
$manifest = Join-Path $scriptDir 'RimeBar.manifest'
$icon = Join-Path $scriptDir 'RimeBar.ico'
$out = Join-Path $scriptDir 'RimeBar.exe'

$srcFiles = Get-ChildItem -Path $srcDir -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName }
if (-not $srcFiles -or $srcFiles.Count -eq 0) {
    throw "未在 $srcDir 中找到任何 .cs 源码文件。"
}

$cscCandidates = @(
    'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe',
    'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
)
$csc = $cscCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) {
    throw '未找到系统 .NET Framework 4.x csc.exe 编译器。'
}

$fxDir = Split-Path -Parent $csc
$wpfDir = Join-Path $fxDir 'WPF'

function Get-RunningRimeBar {
    Get-Process -Name 'RimeBar' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -eq $out }
}

if (-not ($Restart -or $StopRunning -or $Test) -and (Get-RunningRimeBar)) {
    throw '检测到 RimeBar.exe 正在运行，请先退出或加 -Restart 参数自动重启编译。'
}

# Keep the assembly name stable while staging on the same volume.
$stageDir = Join-Path $scriptDir (".b-" + [IO.Path]::GetRandomFileName())
$staged = Join-Path $stageDir 'RimeBar.exe'
$iconArgs = @()
if (Test-Path -LiteralPath $icon -PathType Leaf) {
    $iconArgs = @("/win32icon:$icon")
}
$argsList = @(
    '/nologo',
    '/utf8output',
    '/codepage:65001',
    '/target:winexe',
    '/optimize+',
    '/platform:anycpu',
    "/win32manifest:$manifest"
    "/resource:$(Join-Path $srcDir 'PageControls.xaml'),RimeBar.PageControls.xaml"
    "/resource:$(Join-Path $scriptDir 'templates\lua\phrase_pos.lua'),RimeBar.phrase_pos.lua"
) + $iconArgs + @(
    "/reference:$(Join-Path $wpfDir 'WindowsBase.dll')",
    "/reference:$(Join-Path $wpfDir 'PresentationCore.dll')",
    "/reference:$(Join-Path $wpfDir 'PresentationFramework.dll')",
    "/reference:$(Join-Path $fxDir 'System.Xaml.dll')",
    "/reference:$(Join-Path $fxDir 'System.Drawing.dll')",
    "/reference:$(Join-Path $fxDir 'System.Windows.Forms.dll')",
    "/reference:$(Join-Path $fxDir 'System.IO.Compression.dll')",
    "/reference:$(Join-Path $fxDir 'System.IO.Compression.FileSystem.dll')",
    "/out:$staged"
) + $srcFiles

Write-Host "Using compiler: $csc ($($srcFiles.Count) source files)"
if ($Test) {
    if ($Restart -or $StopRunning) { throw 'Test cannot be combined with Restart or StopRunning.' }
    $argsList = @('/target:exe', '/main:RimeBar.ManagerWindow') +
        @($argsList | Where-Object { $_ -ne '/target:winexe' }) + (Join-Path $scriptDir 'tests\PhraseTests.cs')
}
[void][IO.Directory]::CreateDirectory($stageDir)
try {
    & $csc @argsList
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $staged -PathType Leaf)) {
        throw "编译失败，退出代码：$LASTEXITCODE"
    }

    if ($Test) {
        & $staged
        if ($LASTEXITCODE -ne 0) { throw "Tests failed: $LASTEXITCODE" }
        return
    }

    foreach ($running in (Get-RunningRimeBar)) {
        if (-not ($Restart -or $StopRunning)) { throw 'RimeBar 已启动，请退出后再编译。' }
        if ($running.SessionId -ne [Diagnostics.Process]::GetCurrentProcess().SessionId) {
            throw '另一个 Windows 会话正在使用此 RimeBar.exe。'
        }
        # Let the UI thread refuse a restart during editing or deployment.
        $signal = $null
        if ([Threading.EventWaitHandle]::TryOpenExisting("Local\Wolfff_RimeBar_Stop_$($running.Id)", [ref]$signal)) {
            try { [void]$signal.Set() } finally { $signal.Dispose() }
        } elseif (-not $running.HasExited) {
            # Older builds have no shutdown event. Never force-close an open editor.
            if ($running.MainWindowTitle -and $running.MainWindowTitle -ne '小狼毫状态栏' -and $running.MainWindowTitle -ne 'Wolfff 状态栏') {
                throw '请先保存并关闭旧版 Wolfff 设置窗口。'
            }
            $running | Stop-Process -Force
        }
        if (-not $running.WaitForExit(5000)) {
            throw 'RimeBar 尚未退出，请先保存修改并等待部署完成。'
        }
    }

    if (Test-Path -LiteralPath $out) {
        [IO.File]::Replace($staged, $out, [System.Management.Automation.Language.NullString]::Value)
    } else {
        [IO.File]::Move($staged, $out)
    }
    Get-ChildItem -Path $scriptDir -Filter 'RimeBar.exe~RF*.TMP' -ErrorAction SilentlyContinue |
        Remove-Item -Force -ErrorAction SilentlyContinue
} finally {
    if (Test-Path -LiteralPath $stageDir) { Remove-Item -LiteralPath $stageDir -Recurse -Force }
}

Write-Host "Build succeeded: $out"

if ($Restart) {
    Write-Host 'Starting RimeBar.exe...'
    Start-Process -FilePath $out -WorkingDirectory $scriptDir
}
