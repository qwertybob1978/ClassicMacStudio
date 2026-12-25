<#
.SYNOPSIS
  Live test of DOS mouse support: builds the graphics-layer test program for one display mode, starts it in
  DOSBox-X (built-in INT 33h driver, or a user-supplied driver when -UserDriver is given), moves the host pointer
  over the window, clicks, and saves screenshots. Nothing from the user-supplied driver is copied anywhere
  except into the git-ignored .local-tools folder.

.PARAMETER Mode
  GFX_VGA, GFX_CGA4, GFX_CGA2 or GFX_HERC (the retro_gfx_dos.c display mode).
.PARAMETER UserDriver
  Folder with a mouse driver (MOUSE.COM or MOUSE.EXE). It is mounted as drive D: and started before the program,
  and DOSBox-X's own driver is switched off (int33 = false) so the real driver is what is tested.
.PARAMETER Relative
  Capture the pointer the way a user does (autolock, relative motion) instead of DOSBox-X host-mouse integration.
.PARAMETER Calibrate
  GFX_HERC only: press F9 and click the two calibration marks before the click steps.
#>
[CmdletBinding()]
param(
    [ValidateSet('GFX_VGA', 'GFX_CGA4', 'GFX_CGA2', 'GFX_HERC')][string]$Mode = 'GFX_VGA',
    [string]$UserDriver,
    [switch]$Relative,
    [switch]$Calibrate,
    [string]$DosboxX,
    [string]$Watcom = 'C:\WATCOM',
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$mainRepo = $repo
# A worktree has no .local-tools of its own: look for the shared checkout above .claude\worktrees.
$probe = $repo
while ($probe -and -not (Test-Path (Join-Path $probe '.local-tools\dosbox-x\dosbox-x.exe'))) {
    $parent = Split-Path $probe -Parent
    if ($parent -eq $probe) { $probe = $null } else { $probe = $parent }
}
if ($probe) { $mainRepo = $probe }
if (-not $DosboxX) { $DosboxX = Join-Path $mainRepo '.local-tools\dosbox-x\dosbox-x.exe' }
if (-not (Test-Path $DosboxX)) { throw "DOSBox-X not found at $DosboxX (set -DosboxX or DOSBOX_X)." }
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $mainRepo '.local-tools\dos-mouse-test' }
$work = Join-Path $OutputDirectory $Mode
Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $work | Out-Null

# 1. Build the test program.
$games = Join-Path $repo 'src\ClassicMacIde.Core\Platforms\Source\Games'
foreach ($file in @("$games\retro_gfx.h", "$games\retro_game.h", "$games\retro_gfx_dos.c",
        "$games\retro_gfx_dirty.h", "$games\retro_gfx_fps.h", "$games\retro_mono_canvas.h",
        (Join-Path $repo 'tests\gfx\retro_gfx_test.c'), (Join-Path $repo 'platforms\dos\runtime\dos_mouse.h'))) {
    Copy-Item $file $work
}
$env:WATCOM = $Watcom
$env:INCLUDE = Join-Path $Watcom 'h'
$bin = if (Test-Path (Join-Path $Watcom 'binnt64')) { 'binnt64' } else { 'binnt' }
$env:PATH = (Join-Path $Watcom $bin) + ';' + $env:PATH
Push-Location $work
try {
    & wcl '-q' '-ml' '-bt=dos' '-ox' '-we' "-d$Mode" '-fe=MTEST.EXE' retro_gfx_test.c retro_gfx_dos.c
    if ($LASTEXITCODE -ne 0) { throw 'Open Watcom build failed.' }
}
finally { Pop-Location }

# 2. DOSBox-X configuration.
$machine = switch ($Mode) { 'GFX_HERC' { 'hercules' } 'GFX_VGA' { 'vgaonly' } default { 'cga' } }
$conf = @(
    '[sdl]', 'fullscreen = false', ('autolock = ' + $(if ($Relative) { 'true' } else { 'false' })),
    ('mouse_emulation = ' + $(if ($Relative) { 'locked' } else { 'always' })), 'windowposition = 40,40', '',
    '[dosbox]', "machine = $machine", 'startbanner = false', 'working directory option = noprompt', '',
    '[cpu]', 'core = normal', 'cputype = auto', 'cycles = max', '',
    '[dos]', ('int33 = ' + $(if ($UserDriver) { 'false' } else { 'true' })), '',
    '[serial]', ('serial1 = ' + $(if ($UserDriver) { 'serialmouse' } else { 'dummy' })), '',
    '[autoexec]', "mount c `"$work`"")
if ($UserDriver) { $conf += "mount d `"$UserDriver`"" }
$conf += 'set CSEMU=1'
$conf += 'c:'
if ($UserDriver) { $conf += 'd:\mouse.exe' }
$conf += 'c:\MTEST.EXE'
Set-Content -Path (Join-Path $work 'run.conf') -Value $conf -Encoding ASCII

Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices; using System.Drawing; using System.Drawing.Imaging;
public static class W {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int dx, int dy, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  public static void Click() { mouse_event(2, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(120); mouse_event(4, 0, 0, 0, UIntPtr.Zero); }
  public static void RightClick() { mouse_event(8, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(120); mouse_event(16, 0, 0, 0, UIntPtr.Zero); }
  public static void Rel(int dx, int dy) { mouse_event(1, dx, dy, 0, UIntPtr.Zero); }
  public static void Key(byte vk) { keybd_event(vk, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(100); keybd_event(vk, 0, 2, UIntPtr.Zero); }
  public static Rectangle Client(IntPtr h) { RECT r; GetClientRect(h, out r); POINT p = new POINT(); ClientToScreen(h, ref p); return new Rectangle(p.X, p.Y, r.R - r.L, r.B - r.T); }
  public static void Shot(Rectangle c, string path) {
    using (var b = new Bitmap(c.Width, c.Height)) { using (var g = Graphics.FromImage(b)) g.CopyFromScreen(c.Location, Point.Empty, c.Size); b.Save(path, ImageFormat.Png); }
  }
}
'@ -ReferencedAssemblies System.Drawing
[void][W]::SetProcessDPIAware()

# 3. Start, wait for the window, move/click, capture.
$process = Start-Process -FilePath $DosboxX -ArgumentList @('-nopromptfolder', '-conf', (Join-Path $work 'run.conf'), '-fastlaunch') -PassThru
try {
    $deadline = (Get-Date).AddSeconds(30)
    while ($process.MainWindowHandle -eq 0 -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 300; $process.Refresh() }
    if ($process.MainWindowHandle -eq 0) { throw 'DOSBox-X window did not appear.' }
    $handle = $process.MainWindowHandle
    Start-Sleep -Seconds 4
    [void][W]::SetForegroundWindow($handle)
    Start-Sleep -Milliseconds 500
    $client = [W]::Client($handle)
    Write-Host "client area $($client.Width) x $($client.Height) at $($client.X),$($client.Y)"
    [W]::Shot($client, (Join-Path $work '1-start.png'))
    if ($Calibrate) {
        # F9 starts the corner calibration; the marks sit at client (116,39) and (602,307) on the 720 x 348 screen.
        [W]::Key(0x78); Start-Sleep -Seconds 1
        foreach ($mark in @(@(116, 39), @(602, 307))) {
            [W]::SetCursorPos($client.X + $mark[0] - 5, $client.Y + $mark[1] - 3); Start-Sleep -Milliseconds 200
            [W]::SetCursorPos($client.X + $mark[0], $client.Y + $mark[1]); Start-Sleep -Milliseconds 500
            [W]::Shot($client, (Join-Path $work ('cal-' + $mark[0] + '.png')))
            [W]::Click(); Start-Sleep -Milliseconds 800
        }
    }
    # Pointer to the centre, then a quarter in; click; right click.
    $steps = @(
        @{ Name = '2-centre'; X = 0.5; Y = 0.5; Click = $false },
        @{ Name = '3-click-upper-left'; X = 0.35; Y = 0.30; Click = $true },
        @{ Name = '4-click-lower-right'; X = 0.65; Y = 0.70; Click = $true },
        @{ Name = '5-click-again'; X = 0.50; Y = 0.55; Click = $true },
        @{ Name = '6-click-again'; X = 0.40; Y = 0.60; Click = $true })
    $here = $null
    foreach ($step in $steps) {
        $x = [int]($client.X + $client.Width * $step.X); $y = [int]($client.Y + $client.Height * $step.Y)
        if ($Relative) {
            # Captured pointer: the first click locks it, then move by the difference in small hops.
            if ($null -eq $here) { [W]::SetCursorPos([int]($client.X + $client.Width / 2), [int]($client.Y + $client.Height / 2)); [W]::Click(); Start-Sleep -Milliseconds 500; $here = @{ X = $client.X + $client.Width / 2; Y = $client.Y + $client.Height / 2 } }
            $dx = [int]($x - $here.X); $dy = [int]($y - $here.Y)
            for ($i = 1; $i -le 10; $i++) { [W]::Rel([int]($dx / 10), [int]($dy / 10)); Start-Sleep -Milliseconds 40 }
            $here = @{ X = $x; Y = $y }; Start-Sleep -Milliseconds 600
        } else {
            # Move in small steps so the guest sees motion, not a jump.
            [W]::SetCursorPos($x - 6, $y - 4); Start-Sleep -Milliseconds 150
            [W]::SetCursorPos($x, $y); Start-Sleep -Milliseconds 600
        }
        if ($step.Click) { [W]::Click(); Start-Sleep -Milliseconds 700 }
        [W]::Shot($client, (Join-Path $work ($step.Name + '.png')))
    }
    Write-Host "screenshots in $work"
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
}
