<#
.SYNOPSIS
  Live mouse test of the DOS desktop applications in DOSBox-X (built-in INT 33h driver, host-mouse integration):
  builds the spreadsheet (VGA 640x480) or the text-mode word processor with Open Watcom, starts it, clicks known
  positions and saves screenshots next to the build.
.PARAMETER App
  sheet (click a cell, click the Chart toolbar button) or wp (click a toolbar button, click in the text, type a letter).
#>
[CmdletBinding()]
param(
    [ValidateSet('sheet', 'wp')][string]$App = 'sheet',
    [string]$Watcom = 'C:\WATCOM'
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$probe = $repo
while ($probe -and -not (Test-Path (Join-Path $probe '.local-tools\dosbox-x\dosbox-x.exe'))) {
    $parent = Split-Path $probe -Parent
    if ($parent -eq $probe) { $probe = $null } else { $probe = $parent }
}
if (-not $probe) { throw 'DOSBox-X not found under .local-tools.' }
$dosbox = Join-Path $probe '.local-tools\dosbox-x\dosbox-x.exe'
$work = Join-Path $probe ".local-tools\dos-mouse-test\app-$App"
Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $work | Out-Null
$apps = Join-Path $repo 'src\ClassicMacIde.Core\Platforms\Source\Apps'
$runtime = Join-Path $repo 'platforms\dos\runtime'
if ($App -eq 'sheet') {
    foreach ($f in 'sheet.c', 'sheet.h', 'ss_dos.c') { Copy-Item (Join-Path $apps $f) $work }
    $sources = @('sheet.c', 'ss_dos.c'); $machine = 'vgaonly'
} else {
    foreach ($f in 'wp_core.c', 'wp_core.h', 'wp_dos_text.c') { Copy-Item (Join-Path $apps $f) $work }
    Set-Content (Join-Path $work 'wp_config.h') '#define WP_CAPACITY 20000' -Encoding ASCII
    $sources = @('wp_dos_text.c', 'wp_core.c'); $machine = 'svga_s3'
}
$env:WATCOM = $Watcom; $env:INCLUDE = Join-Path $Watcom 'h'
$bin = if (Test-Path (Join-Path $Watcom 'binnt64')) { 'binnt64' } else { 'binnt' }
$env:PATH = (Join-Path $Watcom $bin) + ';' + $env:PATH
Push-Location $work
try {
    & wcl '-q' '-za99' '-bt=dos' '-0' '-ml' '-os' "-i=$runtime" '-fe=APP.EXE' @sources
    if ($LASTEXITCODE -ne 0) { throw 'Open Watcom build failed.' }
}
finally { Pop-Location }
@('[sdl]', 'windowposition = 40,40', 'mouse_emulation = always', '[dosbox]', "machine = $machine", 'startbanner = false',
  '[cpu]', 'core = normal', 'cycles = max', '[autoexec]', "mount c `"$work`"", 'set CSEMU=1', 'c:', 'APP.EXE') |
    Set-Content (Join-Path $work 'run.conf') -Encoding ASCII
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices; using System.Drawing; using System.Drawing.Imaging;
public static class A {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int dx, int dy, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  public static void Click() { mouse_event(2, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(200); mouse_event(4, 0, 0, 0, UIntPtr.Zero); }
  public static void Key(byte vk) { keybd_event(vk, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(100); keybd_event(vk, 0, 2, UIntPtr.Zero); }
  public static Rectangle Client(IntPtr h) { RECT r; GetClientRect(h, out r); POINT p = new POINT(); ClientToScreen(h, ref p); return new Rectangle(p.X, p.Y, r.R - r.L, r.B - r.T); }
  public static void Shot(Rectangle c, string path) { using (var b = new Bitmap(c.Width, c.Height)) { using (var g = Graphics.FromImage(b)) g.CopyFromScreen(c.Location, Point.Empty, c.Size); b.Save(path, ImageFormat.Png); } }
}
'@ -ReferencedAssemblies System.Drawing
[void][A]::SetProcessDPIAware()
$p = Start-Process $dosbox -ArgumentList @('-nopromptfolder', '-conf', (Join-Path $work 'run.conf'), '-fastlaunch') -PassThru
try {
    $deadline = (Get-Date).AddSeconds(30)
    while ($p.MainWindowHandle -eq 0 -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 300; $p.Refresh() }
    Start-Sleep -Seconds 4
    [void][A]::SetForegroundWindow($p.MainWindowHandle); Start-Sleep -Milliseconds 500
    $c = [A]::Client($p.MainWindowHandle)
    Write-Host "client $($c.Width) x $($c.Height)"
    function Go($x, $y, $name, $click) {
        [A]::SetCursorPos($c.X + $x - 6, $c.Y + $y - 4); Start-Sleep -Milliseconds 200
        [A]::SetCursorPos($c.X + $x, $c.Y + $y); Start-Sleep -Milliseconds 600
        if ($click) { [A]::Click(); Start-Sleep -Milliseconds 800 }
        [A]::Shot($c, (Join-Path $work "$name.png"))
    }
    [A]::Shot($c, (Join-Path $work '0-start.png'))
    if ($App -eq 'sheet') {
        # Cell C4 (column C starts at x 136 + 72, row 4 at y 80 + 3 * 16), then the Chart button (x 536..584, y 16..48).
        Go 250 136 '1-click-cell' $true
        Go 560 32 '2-click-chart-button' $true
    } else {
        # Text mode, 9 x 16 pixel cells on the 720 x 400 client: the B button (columns 15-17, row 1), then the text at column 12, row 6.
        Go (16 * 9 + 4) 24 '1-click-bold' $true
        Go (12 * 9 + 4) (6 * 16 + 8) '2-click-text' $true
        [A]::Key(0x5A); Start-Sleep -Milliseconds 600   # Z
        [A]::Shot($c, (Join-Path $work '3-typed-z.png'))
    }
    Write-Host "screenshots in $work"
}
finally { if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force } }
