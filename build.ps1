$ErrorActionPreference = 'Stop'
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$fxDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$assetsDir = Join-Path $root "assets"
$outExe = Join-Path $root "HakimiPet.exe"
$icoPath = Join-Path $root "hakimi.ico"

$spriteNames = @(
    "idle.png","idle_blink.png","thinking.png","coding.png","coding_2.png","searching.png",
    "hissing.png","happy.png","happy_2.png","sleepy.png","sleepy_2.png","dragged.png",
    "shy.png","eating.png","eating_2.png","startled.png","dizzy.png",
    "stretch.png","full.png",
    "walk_r1.png","walk_r2.png","walk_r3.png","walk_r4.png",
    "walk_l1.png","walk_l2.png","walk_l3.png","walk_l4.png",
    "peek_top.png","peek_left.png","peek_right.png","perch.png",
    "music.png","overload.png","gaming.png","note.png",
    "sheet_idle_anim.png","sheet_coding_anim.png","sheet_sleepy_anim.png",
    "sheet_happy_anim.png","sheet_dance_anim.png"
)

$resArgs = @()
foreach ($name in $spriteNames) {
    $p = Join-Path $assetsDir $name
    if (Test-Path $p) {
        $resArgs += "/resource:$p,$name"
    }
}
if (Test-Path $icoPath) {
    $resArgs += "/resource:$icoPath,hakimi.ico"
}

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/utf8output",
    "/win32icon:$icoPath",
    "/out:$outExe",
    "/r:$wpfDir\PresentationFramework.dll",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\WindowsBase.dll",
    "/r:$fxDir\System.Xaml.dll",
    "/r:$fxDir\System.Drawing.dll",
    "/r:$fxDir\System.Windows.Forms.dll",
    "/r:$fxDir\System.Web.Extensions.dll"
) + $resArgs + @(
    (Join-Path $root "SettingsStore.cs"),
    (Join-Path $root "SoundFx.cs"),
    (Join-Path $root "WeatherClient.cs"),
    (Join-Path $root "LlmChatClient.cs"),
    (Join-Path $root "FloatingPanels.cs"),
    (Join-Path $root "DesktopMonitor.cs"),
    (Join-Path $root "SyncEngine.cs"),
    (Join-Path $root "HakimiSpriteControl.cs"),
    (Join-Path $root "MainWindow.cs"),
    (Join-Path $root "Program.cs")
)

& $csc @argsList

if ($LASTEXITCODE -ne 0) {
    throw "csc failed with exit code $LASTEXITCODE"
}
Write-Host "Build succeeded: $outExe"
