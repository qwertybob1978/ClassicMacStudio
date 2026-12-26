#requires -version 5.1
<#
  Builds the DOS desktop (FreeRTOS + LVGL) of a project into <project>\build\DWM.EXE with Open Watcom (16 bit).

  The project lists its programs in apps.cfg (or src\apps.cfg), one per line:

      id|Title|kind|folder|stack words|flags

  kind  builtin  a program of the desktop (platforms\dos\desktop\apps\app_<id>.c). "tracker" and "deck" bring the
                 music engine: music\dwm_music.c with the DOS tracker's sequencer and sound card drivers, taken from
                 the project's music folder (beside apps.cfg) when it has one
        gfx      a graphics game (main.c with retro_gfx_dos.c) in <folder>
        lvgl     an LVGL form (gui_task.c, user_events.c) in <folder>: the src of a DOS LVGL form project
        text     a character game (main.c with retro_game.h) in <folder>
  grid     the graphical spreadsheet on the engine (sheet.c, sheet.h) in <folder>
  flags 1: started with the desktop.

  Every program's global names get the prefix of its id, so games written as stand-alone programs link into one.
#>
param(
    [Parameter(Mandatory = $true)][string] $ProjectDirectory,
    [ValidateSet('hercules', 'cga640')][string] $Display = 'hercules',
    [ValidateSet('', '8086', 'v20')][string] $Cpu = '',
    [string] $OutputDirectory
)
$ErrorActionPreference = 'Stop'

$desktop = $PSScriptRoot
$runtime = Join-Path $desktop '..\runtime'
$runtime = (Resolve-Path -LiteralPath $runtime).Path
$repository = (Resolve-Path -LiteralPath (Join-Path $desktop '..\..\..')).Path
$lvgl = Join-Path $runtime 'third_party\lvgl-v8.3'
$kernel = $env:FREERTOS_KERNEL
if (-not $kernel) { $kernel = Join-Path $repository '.local-tools\FreeRTOS-LTS\FreeRTOS\FreeRTOS-Kernel' }
if (-not (Test-Path -LiteralPath (Join-Path $kernel 'tasks.c'))) { throw "FreeRTOS kernel not found at '$kernel' (set FREERTOS_KERNEL)." }
$watcom = $env:WATCOM
if (-not $watcom) { $watcom = 'C:\WATCOM' }
$bin = Join-Path $watcom 'binnt64'
if (-not (Test-Path -LiteralPath (Join-Path $bin 'wcc.exe'))) { throw "Open Watcom not found at '$watcom' (set WATCOM)." }
$env:WATCOM = $watcom
$env:PATH = "$bin;$(Join-Path $watcom 'binnt');$env:PATH"
$env:INCLUDE = Join-Path $watcom 'h'

$project = (Resolve-Path -LiteralPath $ProjectDirectory).Path
$appsFile = Join-Path $project 'apps.cfg'
$appsRoot = $project
if (-not (Test-Path -LiteralPath $appsFile)) { $appsFile = Join-Path $project 'src\apps.cfg'; $appsRoot = Join-Path $project 'src' }
if (-not (Test-Path -LiteralPath $appsFile)) { throw "The project has no apps.cfg ($project)." }
if (-not $Cpu) {
    $Cpu = 'v20'
    $compilerFile = Join-Path $project 'dos-compiler.cfg'
    if (Test-Path -LiteralPath $compilerFile) {
        $line = Get-Content -LiteralPath $compilerFile | Where-Object { $_ -match '^cpu=' } | Select-Object -Last 1
        if ($line -and $line.Substring(4).Trim() -eq '8086') { $Cpu = '8086' }
    }
}

if (-not $OutputDirectory) { $OutputDirectory = Join-Path $project 'build' }
$out = $OutputDirectory
$objects = Join-Path $out "obj-$Display-$Cpu"
New-Item -ItemType Directory -Force -Path $objects | Out-Null

$cpuArgs = if ($Cpu -eq 'v20') { @('-1', '-dRETRO_CPU_V20=1') } else { @('-0') }
$displayArgs = if ($Display -eq 'cga640') { @('-dFREERTOSX86_CGA640=1') } else { @() }
# -zu: task stacks are far blocks, so SS is not DGROUP. -zt: large data leaves DGROUP. -zc: constants with the code.
$common = @('-q', '-dFREERTOSX86_RUNTIME_VIDEO=1', '-za99', '-bt=dos', '-ml', '-zu', '-os', '-s', '-zc', '-zt512', '-fpc', '-wcd=111', '-wcd=136', '-wcd=135', '-wcd=202') + $cpuArgs + $displayArgs
$kernelArgs = @("-fi=$desktop\FreeRTOSConfig.h", '-dLV_CONF_INCLUDE_SIMPLE',
    "-i=$desktop", "-i=$runtime", "-i=$lvgl", "-i=$lvgl\src", "-i=$kernel\include",
    "-i=$kernel\portable\oWatcom\16BitDOS\PC", "-i=$kernel\portable\oWatcom\16BitDOS\common")

# Headers that everything depends on: an object older than one of them is rebuilt.
$headerStamp = (Get-ChildItem -LiteralPath $desktop -Filter *.h | Measure-Object -Property LastWriteTimeUtc -Maximum).Maximum
$configStamp = (Get-Item -LiteralPath (Join-Path $desktop 'lv_conf.h')).LastWriteTimeUtc

function Invoke-Compiler([string] $source, [string] $object, [string[]] $extra) {
    $arguments = $common + $extra + @("-fo=$object", $source)
    $ErrorActionPreference = 'Continue'
    $log = & wcc.exe @arguments 2>&1
    $ErrorActionPreference = 'Stop'
    if ($LASTEXITCODE -ne 0) {
        $log | Out-String | Write-Host
        throw "Compilation of '$source' failed."
    }
    $log | Where-Object { "$_" -match 'Warning' -and "$_" -notmatch 'lvgl-v8.3' } | ForEach-Object { Write-Host "$_" }
}

function Get-Object([string] $source, [string] $name, [string[]] $extra, [datetime] $stamp) {
    $object = Join-Path $objects "$name.obj"
    $item = Get-Item -LiteralPath $object -ErrorAction SilentlyContinue
    if (-not $item -or $item.LastWriteTimeUtc -lt (Get-Item -LiteralPath $source).LastWriteTimeUtc -or $item.LastWriteTimeUtc -lt $stamp) {
        Invoke-Compiler $source $object $extra
    }
    return $object
}

$link = New-Object System.Collections.Generic.List[string]

# LVGL and the kernel: rebuilt only when their configuration changes.
$lvglSources = foreach ($folder in 'core', 'hal', 'draw', 'font', 'misc', 'widgets') {
    Get-ChildItem -LiteralPath (Join-Path $lvgl "src\$folder") -Recurse -Filter *.c | Where-Object Name -ne 'lv_tlsf.c'
}
$lvglSources = @($lvglSources) + (Get-Item -LiteralPath (Join-Path $lvgl 'src\extra\lv_extra.c'))
# Only the fonts that are enabled are needed; the others compile to large empty objects.
$lvglSources = $lvglSources | Where-Object { $_.Name -notmatch '^lv_font_(montserrat|dejavu|simsun|unscii_16)' }
$index = 0
$lvglSources = @($lvglSources) + @(Get-ChildItem -LiteralPath (Join-Path $lvgl 'src\extra\widgets'), (Join-Path $lvgl 'src\extra\layouts') -Recurse -Filter *.c) +
    (Get-Item -LiteralPath (Join-Path $lvgl 'src\extra\themes\mono\lv_theme_mono.c'))
$lvglObjects = foreach ($source in $lvglSources) { Get-Object $source.FullName "lv_$($source.BaseName)" $kernelArgs $configStamp }
# A library: the linker takes only the widgets the programs use.
$lvglLibrary = Join-Path $objects 'lvgl.lib'
$newest = ($lvglObjects | ForEach-Object { (Get-Item -LiteralPath $_).LastWriteTimeUtc } | Measure-Object -Maximum).Maximum
if (-not (Test-Path -LiteralPath $lvglLibrary) -or (Get-Item -LiteralPath $lvglLibrary).LastWriteTimeUtc -lt $newest) {
    Remove-Item -LiteralPath $lvglLibrary -ErrorAction SilentlyContinue
    $members = Join-Path $objects 'lvgl.cmd'
    Set-Content -LiteralPath $members -Value ($lvglObjects | ForEach-Object { "+$_" }) -Encoding ASCII
    & wlib.exe -q -n -b -p=512 $lvglLibrary "@$members"
    if ($LASTEXITCODE -ne 0) { throw 'wlib failed for LVGL.' }
}
foreach ($source in "$kernel\tasks.c", "$kernel\queue.c", "$kernel\list.c", "$kernel\portable\MemMang\heap_3.c",
    "$kernel\portable\oWatcom\16BitDOS\PC\port.c", "$kernel\portable\oWatcom\16BitDOS\common\portcomn.c") {
    $link.Add((Get-Object $source "rtos_$([IO.Path]::GetFileNameWithoutExtension($source))" $kernelArgs $headerStamp))
}

# The shell and the display.
foreach ($source in Get-ChildItem -LiteralPath $desktop -Filter dwm_*.c) {
    $link.Add((Get-Object $source.FullName $source.BaseName $kernelArgs $headerStamp))
}
$link.Add((Get-Object "$runtime\gui.c" 'gui' $kernelArgs $headerStamp))
# Both routine sets are linked: the Hercules assembler and the C driver for every other card (dwm_video.c).
$hgc = Join-Path $objects 'hgc.obj'
& wasm.exe -q -0 "-fo=$hgc" "$runtime\hgc.asm"
if ($LASTEXITCODE -ne 0) { throw 'hgc.asm did not assemble.' }
$link.Add($hgc)

# The programs.
$table = New-Object System.Collections.Generic.List[string]
# The icon of a program: the 7th field of its line, else the icon with the program's id, else one for its kind.
$icons = @(Get-Content -LiteralPath (Join-Path $desktop 'icons\icons.txt') | Where-Object { $_ -match '^[a-z]' } | ForEach-Object { ($_ -split '\s+')[0] })
$prototypes = New-Object System.Collections.Generic.List[string]
$count = 0
# The music engine, linked once for the windows that use it.
$musicLinked = $false
function Add-MusicEngine {
    $players = Join-Path $appsRoot 'music'
    if (-not (Test-Path -LiteralPath (Join-Path $players 'dosplayer.c'))) { $players = Join-Path $repository 'src\ClassicMacIde.Core\Sound\Players' }
    $engine = Join-Path $desktop 'music'
    $stamp = (@(Get-ChildItem -LiteralPath $engine -Filter *.h) + @(Get-ChildItem -LiteralPath $players -Filter dos*.h) |
        Measure-Object -Property LastWriteTimeUtc -Maximum).Maximum
    if ($headerStamp -gt $stamp) { $stamp = $headerStamp }
    # -fi is already in $kernelArgs; song_data.h is the desktop's (no song is linked).
    $arguments = $kernelArgs + @('-dRETRO_DWM=1', "-i=$engine", "-i=$players")
    foreach ($source in (Join-Path $engine 'dwm_music.c'), (Join-Path $engine 'dwm_music_ui.c'), (Join-Path $engine 'song_data.c'), (Join-Path $players 'dosplayer.c'),
        (Join-Path $players 'dossongs.c'), (Join-Path $players 'dossynth.c'), (Join-Path $players 'dospcm.c')) {
        # An object made from the other copy of the players is as stale as an old one.
        $name = "music_$([IO.Path]::GetFileNameWithoutExtension($source))"
        $origin = Join-Path $objects "$name.from"
        $object = Join-Path $objects "$name.obj"
        if (-not (Test-Path -LiteralPath $origin) -or (Get-Content -LiteralPath $origin) -ne $source) {
            Remove-Item -LiteralPath $object -ErrorAction SilentlyContinue
            Set-Content -LiteralPath $origin -Value $source -Encoding ASCII
        }
        $link.Add((Get-Object $source $name $arguments $stamp))
    }
}
foreach ($line in Get-Content -LiteralPath $appsFile) {
    if (-not $line.Trim() -or $line.TrimStart().StartsWith('#')) { continue }
    $fields = $line.Split('|')
    if ($fields.Count -lt 3) { throw "apps.cfg: bad line '$line'." }
    $id = $fields[0].Trim(); $title = $fields[1].Trim(); $kind = $fields[2].Trim()
    $folder = if ($fields.Count -gt 3) { $fields[3].Trim() } else { '' }
    $stack = if ($fields.Count -gt 4 -and $fields[4].Trim()) { [int]$fields[4] } else { 1536 }
    $flags = if ($fields.Count -gt 5 -and $fields[5].Trim()) { [int]$fields[5] } else { 0 }
    if ($id -notmatch '^[a-z][a-z0-9_]{0,10}$') { throw "apps.cfg: '$id' is not a program id (a-z, 0-9, up to 11 characters)." }
    $count++
    $icon = if ($fields.Count -gt 6 -and $fields[6].Trim()) { $fields[6].Trim() }
            elseif ($icons -contains $id) { $id }
            elseif ($kind -in 'gfx', 'text') { 'game' }
            elseif ($kind -eq 'lvgl') { 'widgets' }
            else { 'app' }
    if ($icons -notcontains $icon) { throw "apps.cfg: there is no icon '$icon' (see icons\icons.txt)." }

    if ($kind -eq 'builtin') {
        $own = $kernelArgs
        if ($id -eq 'retrolink') {
            # The RetroLink window is the desktop's face of the agent core in platforms\retrolink.
            $core = Join-Path $repository 'platforms\retrolink'
            $own = $kernelArgs + @("-i=$core\include")
            $link.Add((Get-Object "$core\src\retrolink.c" 'retrolink_core' $own $headerStamp))
        }
        if ($id -in 'tracker', 'deck') {
            if (-not $musicLinked) { Add-MusicEngine; $musicLinked = $true }
            $players = Join-Path $appsRoot 'music'
            if (-not (Test-Path -LiteralPath (Join-Path $players 'dosplayer.c'))) { $players = Join-Path $repository 'src\ClassicMacIde.Core\Sound\Players' }
            $own = $kernelArgs + @("-i=$(Join-Path $desktop 'music')", "-i=$players")
        }
        $link.Add((Get-Object "$desktop\apps\app_$id.c" "app_$id" $own $headerStamp))
        $prototypes.Add("extern void app_$id(void);")
        $entry = "app_$id"
    } else {
        $directory = if ([IO.Path]::IsPathRooted($folder)) { $folder } else { Join-Path $appsRoot $folder }
        $first = if ($kind -eq 'lvgl') { 'gui_task.c' } elseif ($kind -eq 'grid') { 'sheet.c' } else { 'main.c' }
        if (-not (Test-Path -LiteralPath (Join-Path $directory $first))) { throw "apps.cfg: '$directory' has no $first." }
        $sources = @(if ($kind -eq 'grid') { Join-Path $desktop 'apps\grid_sheet.c' } else { Join-Path $directory $first })
        $extra = @("-dmain=app_${id}_main", '-dRETRO_DWM=1', "-i=$desktop", "-i=$runtime", "-i=$directory")
        if ($kind -eq 'gfx') {
            $gfx = if ($Display -eq 'cga640') { '-dGFX_CGA2' } else { '-dGFX_HERC' }
            $extra += @($gfx, '-dRETRO_GRAPHICS=1', '-dRETRO_GFX_CELL_DIFF=1', '-dRETRO_DOS_PACKED=1')
            $sources += Join-Path $directory 'retro_gfx_dos.c'
        } elseif ($kind -eq 'desk') {
            # A desktop application written for desk.h (the word processor, the spreadsheet).
            # Numbers in fixed point: an 8088 has no coprocessor and the tasks do not save one.
            $extra += @('-dSS_FIXED=1')
            $sources += Join-Path $desktop 'desk_dwm.c'
            $sources += Get-ChildItem -LiteralPath $directory -Filter *.c |
                Where-Object { $_.Name -in 'wp_core.c', 'sheet.c' } | ForEach-Object FullName
        } elseif ($kind -eq 'lvgl') {
            # A DOS LVGL form project: the designer's code, with dwm_lvgl_app.h in front.
            $extra = @("-dvFreeRTOSx86GuiTask=app_${id}_main") + @($extra | Where-Object { $_ -notlike '-dmain=*' }) + @($kernelArgs | Select-Object -Skip 1)     # no -fi: the compiler takes only one
            $sources += Join-Path $directory 'user_events.c'
        } elseif ($kind -eq 'grid') {
            # The graphical spreadsheet on the engine in the folder. It uses LVGL and the kernel like an lvgl program.
            $extra = @($extra) + @('-dSS_FIXED=1') + @($kernelArgs | Select-Object -Skip 1)
            $sources += Join-Path $directory 'sheet.c'
        } elseif ($kind -eq 'text') {
            $sources += Join-Path $desktop 'retro_game_dwm.c'
        } else {
            throw "apps.cfg: unknown kind '$kind'."
        }
        $sources = @($sources)
        $sources += Get-ChildItem -LiteralPath $directory -Filter *.c |
            Where-Object { $_.Name -match '^(retro_mesh|retro_mesh_tables|retro_gen|retro_input|retro_options|flight_mono|mesh_.*|gen_.*|cfg_.*)\.c$' } |
            ForEach-Object FullName
        $stamp = (Get-ChildItem -LiteralPath $directory | Measure-Object -Property LastWriteTimeUtc -Maximum).Maximum
        if ($headerStamp -gt $stamp) { $stamp = $headerStamp }
        # Sources from outside the program's folder (the desktop's part of a program) count too.
        foreach ($source in $sources) {
            $written = (Get-Item -LiteralPath $source).LastWriteTimeUtc
            if ($written -gt $stamp) { $stamp = $written }
        }
        $done = Join-Path $objects "$id.done"
        $appObjects = @($sources | ForEach-Object { Join-Path $objects "${id}_$([IO.Path]::GetFileNameWithoutExtension($_)).obj" })
        $doneItem = Get-Item -LiteralPath $done -ErrorAction SilentlyContinue
        if (-not $doneItem -or $doneItem.LastWriteTimeUtc -lt $stamp) {
            $renames = Join-Path $objects "${id}_names.h"
            $prologue = if ($kind -eq 'lvgl') { "#include `"FreeRTOSConfig.h`"`r`n#include `"dwm_lvgl_app.h`"" }
                        elseif ($kind -eq 'grid') { '#include "FreeRTOSConfig.h"' }
                        else { '/* first pass */' }
            Set-Content -LiteralPath $renames -Value $prologue -Encoding ASCII
            # A code segment of its own for each file: every game has a main.c, and files of one name would share a
            # segment, which holds 64 KB.
            $segments = @(for ($i = 0; $i -lt $sources.Count; $i++) { "-nt=${id}${i}_TEXT" })
            $forced = if ($kind -in 'lvgl', 'grid') { @("-fi=$renames") } else { @() }
            for ($i = 0; $i -lt $sources.Count; $i++) { Invoke-Compiler $sources[$i] $appObjects[$i] ($extra + $forced + $segments[$i]) }
            # The program's global names, renamed with its id in a second pass.
            $library = Join-Path $objects "${id}_names.lib"
            $listing = Join-Path $objects "${id}_names.lst"
            Remove-Item -LiteralPath $library -ErrorAction SilentlyContinue
            & wlib.exe -q -n -b $library ($appObjects | ForEach-Object { "+$_" })
            if ($LASTEXITCODE -ne 0) { throw "wlib failed for '$id'." }
            & wlib.exe -q "-l=$listing" $library
            # Only the linker names change (#pragma aux), so macros that wrap a library call (retro_sound.h) keep working.
            $names = New-Object 'System.Collections.Generic.SortedDictionary[string,string]'
            foreach ($symbol in Get-Content -LiteralPath $listing) {
                if ($symbol -cmatch '^\s+_([A-Za-z]\w*)\s*$') { $names[$Matches[1]] = "_${id}__*" }
                elseif ($symbol -cmatch '^\s+([A-Za-z]\w*?)_\s*$') { $names[$Matches[1]] = "${id}__*_" }
            }
            [void]$names.Remove("app_${id}_main")
            $pragmas = @($names.Keys | ForEach-Object { "#pragma aux $_ `"$($names[$_])`";" })
            if ($kind -in 'lvgl', 'grid') { $pragmas = @($prologue) + $pragmas }
            Set-Content -LiteralPath $renames -Value $pragmas -Encoding ASCII
            for ($i = 0; $i -lt $sources.Count; $i++) { Invoke-Compiler $sources[$i] $appObjects[$i] ($extra + "-fi=$renames" + $segments[$i]) }
            Set-Content -LiteralPath $done -Value 'ok' -Encoding ASCII
        }
        foreach ($object in $appObjects) { $link.Add($object) }
        if ($kind -eq 'lvgl') {
            $prototypes.Add("extern void app_${id}_main(void *);")
            $prototypes.Add("static void entry_$id(void) { app_${id}_main(0); }")
        } else {
            $prototypes.Add("extern int app_${id}_main(void);")
            $prototypes.Add("static void entry_$id(void) { (void)app_${id}_main(); }")
        }
        $entry = "entry_$id"
    }
    $table.Add("    { `"$id`", `"$($title.Replace('"', "'"))`", $entry, $stack, $flags, DWM_ICON_$($icon.ToUpperInvariant()) },")
}
if ($count -eq 0) { throw 'apps.cfg lists no program.' }

$generated = Join-Path $objects 'dwm_apps.c'
$text = @('/* Generated from apps.cfg. */', '#include "dwm.h"') + $prototypes +
    @('', 'const DwmApp dwm_apps[] = {') + $table + @('    { 0, 0, 0, 0, 0, 0 }', '};')
if (-not (Test-Path -LiteralPath $generated) -or ((Get-Content -LiteralPath $generated) -join "`n") -ne ($text -join "`n")) {
    Set-Content -LiteralPath $generated -Value $text -Encoding ASCII
}
$link.Add((Get-Object $generated 'dwm_apps_table' @("-i=$desktop") $headerStamp))

$response = Join-Path $objects 'link.lnk'
$executable = Join-Path $out 'DWM.EXE'
$directives = @('system dos', "name '$executable'", 'option stack=4096', 'option quiet', "option map='$(Join-Path $out 'DWM.MAP')'") +
    ($link | ForEach-Object { "file '$_'" }) + "library '$lvglLibrary'"
Set-Content -LiteralPath $response -Value $directives -Encoding ASCII
$ErrorActionPreference = 'Continue'
$log = & wlink.exe "@$response" 2>&1
$ErrorActionPreference = 'Stop'
if ($LASTEXITCODE -ne 0) {
    $log | Out-String | Write-Host
    throw 'Linking failed.'
}
$log | ForEach-Object { Write-Host "$_" }
Write-Output ("Built '{0}' ({1} KB, cpu={2}, display={3}, {4} programs)." -f $executable, [int]((Get-Item -LiteralPath $executable).Length / 1024), $Cpu, $Display, $count)
