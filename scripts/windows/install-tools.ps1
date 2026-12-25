<#
.SYNOPSIS
  Downloads and installs the compilers, emulators and hardware tools ClassicStudio uses.

.DESCRIPTION
  Everything comes from the tools' own download sites. No system disks or licensed media are downloaded, and nothing
  is bundled. Some emulators' own packages carry firmware their authors may distribute (Fuse: the Spectrum ROMs;
  Hatari: EmuTOS); no other ROMs are fetched: after the install the script lists, per platform, how to obtain those legally (see docs/roms-and-media.md).

  Each tool goes to <ToolsRoot>\<tool> (default: the checkout's .local-tools folder, which Git ignores). When a tool is
  installed and verified, its folder is written to the per-user ClassicStudio settings (Tools > Options > Tool
  directories, setting "ToolPaths"), so the IDE finds it without environment variables. Restart the IDE afterwards.

  Components (default set: everything that is a plain download):
    cc65 vice z88dk applewin applecommander dosbox-x pcem watcom winuae minivmac basilisk greaseweazle freertos altirra caprice32
    fuse hatari atari-gcc arcem rpcemu openmsx mesen mame gbdk sameboy retroarch sgdk blastem java ffmpeg
  Optional (named explicitly, or -All):
    dosbox     DOSBox 0.74-3 through winget, for Run > Record Video
    mingw      MSYS2 + MinGW GCC through winget (native preview of the LVGL / FreeRTOS projects)
    retro68    Macintosh 68k/PPC cross compiler, built inside WSL (about an hour)
    amiga-gcc  Amiga 68k cross compiler, built inside WSL (about an hour)
    riscos-gcc GCCSDK APCS-26 compiler for the Acorn platforms, built inside WSL
    xum1541    OpenCBM, its XUM1541 plugin and the USB setup utility
    b-em       BBC Micro emulator; its release carries the Acorn ROMs
    trs80gp    TRS-80 emulator; the program carries TRS-80 ROMs and DOS disks

.PARAMETER Components   Names to install; default is the plain-download set.
.PARAMETER All          Also install the optional components (mingw, retro68, amiga-gcc, riscos-gcc, xum1541, b-em, trs80gp, puae).
.PARAMETER ToolsRoot    Install folder; default <checkout>\.local-tools.
.PARAMETER Force        Download and install again even when the tool is already present.
.PARAMETER List         Show the components and their state, change nothing.
.PARAMETER DryRun       Show what would be downloaded and written, change nothing.
.PARAMETER SkipSettings Install only; do not touch the IDE settings.
.PARAMETER InstallXum1541Driver Apply OpenCBM's WinUSB driver to a connected XUM1541 or ZoomFloppy when that component is selected.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts\windows\install-tools.ps1
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts\windows\install-tools.ps1 -Components cc65,vice -DryRun
#>
[CmdletBinding()]
param(
    [string[]]$Components,
    [switch]$All,
    [string]$ToolsRoot,
    [switch]$Force,
    [switch]$List,
    [switch]$DryRun,
    [switch]$SkipSettings,
    [switch]$InstallXum1541Driver
)

# --- disclaimer: nothing happens before the user types the agreement --------------------------------------------------
function Confirm-Disclaimer {
    Write-Host ''
    Write-Host '==================================== DISCLAIMER ====================================' -ForegroundColor Yellow
    Write-Host ' This script downloads programs from the internet (from the tools'' own sites), installs'
    Write-Host ' them on this computer and changes the ClassicStudio settings of your user account.'
    Write-Host ''
    Write-Host ' You use this script entirely at YOUR OWN PERMISSION AND AT YOUR OWN RISK.'
    Write-Host ' The author and contributors accept NO LIABILITY WHATSOEVER for any damage, data loss,'
    Write-Host ' licence issue, security problem or other consequence of running it or of the software'
    Write-Host ' it downloads. The third-party tools keep their own licences, which you must follow.'
    Write-Host ' Read the script before you run it. No ROMs or licensed media are downloaded.'
    Write-Host '====================================================================================' -ForegroundColor Yellow
    Write-Host ''
    $answer = $null
    try { $answer = Read-Host 'Type I AGREE (in capitals) to continue, anything else cancels' } catch { $answer = $null }
    if ($answer -cne 'I AGREE') {
        Write-Host 'Not agreed: nothing was downloaded, installed or changed.' -ForegroundColor Red
        exit 2
    }
}
Confirm-Disclaimer

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12 -bor [Net.SecurityProtocolType]::Tls13
# In a source checkout the script is scripts\windows\install-tools.ps1; installed with the IDE it sits in <app>\Tools.
$checkout = Join-Path $PSScriptRoot '..\..'
$inCheckout = Test-Path (Join-Path $checkout 'ClassicMacIde.slnx')
$repoRoot = if ($inCheckout) { (Resolve-Path $checkout).Path } else { $PSScriptRoot }
$wslScripts = if ($inCheckout) { Join-Path $repoRoot 'scripts\wsl' } else { Join-Path $PSScriptRoot 'wsl' }
if (-not $ToolsRoot) {
    $ToolsRoot = if ($inCheckout) { Join-Path $repoRoot '.local-tools' } else { Join-Path $env:LOCALAPPDATA 'ClassicStudio\tools' }
}
$downloads = Join-Path $ToolsRoot '_downloads'
$userAgent = 'ClassicStudio-install-tools'

function Write-Step([string]$text) { Write-Host "==> $text" -ForegroundColor Cyan }
function Write-Note([string]$text) { Write-Host "    $text" }

function Get-Json([string]$url) {
    Invoke-RestMethod -Uri $url -Headers @{ 'User-Agent' = $userAgent; Accept = 'application/vnd.github+json' } -TimeoutSec 60
}

function Get-GitHubAsset([string]$repo, [string]$pattern, [bool]$includePrerelease = $false) {
    $releases = Get-Json "https://api.github.com/repos/$repo/releases?per_page=8"
    foreach ($release in $releases) {
        if ($release.prerelease -and -not $includePrerelease) { continue }
        $asset = $release.assets | Where-Object { $_.name -match $pattern } | Select-Object -First 1
        if ($asset) { return [pscustomobject]@{ Url = $asset.browser_download_url; Name = $asset.name; Tag = $release.tag_name } }
    }
    throw "No release asset matching '$pattern' in $repo."
}

function Save-Download([string]$url, [string]$name) {
    New-Item -ItemType Directory -Force -Path $downloads | Out-Null
    $target = Join-Path $downloads $name
    if ((Test-Path $target) -and -not $Force -and (Test-Archive $target)) {
        Write-Note "Using the earlier download $target"
        return $target
    }
    Write-Note "Downloading $url"
    Invoke-WebRequest -Uri $url -OutFile $target -UserAgent $userAgent -TimeoutSec 3600 -MaximumRedirection 10 -UseBasicParsing
    if (-not (Test-Archive $target)) {
        Remove-Item $target -Force
        throw "The download from $url is not the expected archive or program (the site may have returned a web page)."
    }
    return $target
}

# A real download starts with the signature of a zip (PK), a program (MZ), an xz or a 7z archive; a web page does not.
function Test-Archive([string]$path) {
    if (-not (Test-Path $path)) { return $false }
    $stream = [IO.File]::OpenRead($path)
    try {
        $head = New-Object byte[] 6
        $read = $stream.Read($head, 0, 6)
        if ($read -lt 4) { return $false }
        return ($head[0] -eq 0x50 -and $head[1] -eq 0x4B) -or ($head[0] -eq 0x4D -and $head[1] -eq 0x5A) -or ($head[0] -eq 0xFD -and $head[1] -eq 0x37 -and $head[2] -eq 0x7A) -or ($head[0] -eq 0x37 -and $head[1] -eq 0x7A -and $head[2] -eq 0xBC -and $head[3] -eq 0xAF) -or ($head[0] -eq 0x37 -and $head[1] -eq 0x7A -and $head[2] -eq 0xBC)
    }
    finally { $stream.Dispose() }
}

function Expand-Into([string]$archive, [string]$destination, [switch]$FlattenSingleFolder) {
    if (Test-Path $destination) { Remove-Item $destination -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $destination | Out-Null
    $tar = Get-Command tar.exe -ErrorAction SilentlyContinue
    if ($tar) {
        & $tar.Source -xf $archive -C $destination
        if ($LASTEXITCODE -ne 0) { throw "tar could not extract $archive." }
    }
    elseif ($archive -like '*.zip') {
        Expand-Archive -Path $archive -DestinationPath $destination -Force
    }
    else {
        throw "tar.exe is needed to extract $archive (it ships with Windows 10 and later)."
    }

    if ($FlattenSingleFolder) {
        $entries = @(Get-ChildItem $destination)
        if ($entries.Count -eq 1 -and $entries[0].PSIsContainer) {
            $inner = $entries[0].FullName
            Get-ChildItem $inner -Force | Move-Item -Destination $destination
            Remove-Item $inner -Recurse -Force
        }
    }
}

function Find-Folder([string]$root, [scriptblock]$test, [int]$depth = 3) {
    if (-not (Test-Path $root)) { return $null }
    if (& $test $root) { return $root }
    if ($depth -le 0) { return $null }
    foreach ($child in Get-ChildItem $root -Directory -ErrorAction SilentlyContinue) {
        $hit = Find-Folder $child.FullName $test ($depth - 1)
        if ($hit) { return $hit }
    }
    return $null
}

function Has-File([string]$dir, [string[]]$names) {
    foreach ($name in $names) { if (Test-Path (Join-Path $dir $name)) { return $true } }
    return $false
}

function Install-VerifiedZip([string]$url, [string]$name, [string]$sha256, [string]$destination, [string]$prefix = '',
    [string[]]$omit = @()) {
    $archive = Save-Download $url $name
    if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $sha256) {
        throw "The checksum for $name did not match the verified release."
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $toolRoot = [IO.Path]::GetFullPath($ToolsRoot).TrimEnd('\') + '\'
    $target = [IO.Path]::GetFullPath($destination).TrimEnd('\') + '\'
    if (-not $target.StartsWith($toolRoot, [StringComparison]::OrdinalIgnoreCase)) {
        throw "The destination for $name is outside the tools folder."
    }

    $zip = [IO.Compression.ZipFile]::OpenRead($archive)
    try {
        foreach ($entry in $zip.Entries) {
            if (-not $entry.Name -or $entry.Name -in $omit -or -not $entry.FullName.StartsWith($prefix, [StringComparison]::Ordinal)) { continue }
            $relative = $entry.FullName.Substring($prefix.Length).Replace('/', '\')
            $file = [IO.Path]::GetFullPath([IO.Path]::Combine($target, $relative))
            if (-not $file.StartsWith($target, [StringComparison]::OrdinalIgnoreCase)) {
                throw "Unexpected archive entry in $name."
            }
            New-Item -ItemType Directory -Force -Path (Split-Path -LiteralPath $file) | Out-Null
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $file, $true)
        }
    }
    finally { $zip.Dispose() }
}

# The MiNT GCC comes as separate tar.xz archives: the compiler (mingw64\) and the libraries (usr\<target>\sys-root\).
function Install-AtariGcc([string]$base, [string]$destination, [object[]]$parts) {
    $staging = Join-Path $downloads 'atari-gcc-staging'
    if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $staging | Out-Null
    foreach ($part in $parts) {
        $archive = Save-Download ($base + $part.name) $part.name
        if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $part.sha256) {
            throw "The checksum for $($part.name) did not match the verified release."
        }
        # Time zone data and the 16-bit GEM library are symbolic links that Windows cannot create; neither is used.
        # The bsdtar of Windows (a GNU tar earlier on PATH would read "C:" as a remote host).
        $tar = Join-Path $env:SystemRoot 'System32\tar.exe'
        & $tar -xf $archive -C $staging --exclude '*localtime' --exclude '*zoneinfo*' --exclude '*libgem16.a'
        if ($LASTEXITCODE -ne 0) { throw "tar could not extract $($part.name)." }
    }
    if (Test-Path $destination) { Remove-Item $destination -Recurse -Force }
    Move-Item (Join-Path $staging 'mingw64') $destination
    Copy-Item (Join-Path $staging 'usr\m68k-atari-mintelf\sys-root') (Join-Path $destination 'm68k-atari-mintelf') -Recurse -Force
    Remove-Item $staging -Recurse -Force
}

function Test-OpenCbmFiles([string]$folder) {
    foreach ($name in @('cbmctrl.exe', 'd64copy.exe', 'imgcopy.exe', 'cbmformat.exe', 'opencbm.dll', 'opencbm-xum1541.dll', 'libusb-1.0.dll')) {
        if (-not (Test-Path -LiteralPath (Join-Path $folder $name) -PathType Leaf)) { return $false }
    }
    return $true
}

function Test-Xum1541Plugin {
    $config = Join-Path ([Environment]::GetFolderPath('System')) 'opencbm.conf'
    return (Test-Path -LiteralPath $config) -and (Select-String -LiteralPath $config -Pattern '^\s*\[xum1541\]\s*$' -Quiet)
}

function Invoke-OpenCbmSetup([string]$program, [string[]]$arguments) {
    Write-Note "Running OpenCBM setup. Windows may ask for administrator permission."
    $setup = @{
        FilePath = $program; WorkingDirectory = Split-Path -LiteralPath $program
        ArgumentList = $arguments; Verb = 'RunAs'; WindowStyle = 'Hidden'; Wait = $true; PassThru = $true
    }
    $process = Start-Process @setup
    if ($process.ExitCode -ne 0) { throw "$(Split-Path -Leaf $program) exited with code $($process.ExitCode)." }
}

# --- component table -----------------------------------------------------------------------------------------------
# Each component: Setting (the Tools > Options id), Check (finds the installed folder or $null), Install (does the work
# and returns nothing), and an optional Configure step for existing as well as newly installed files.
$core = [ordered]@{}

$core['cc65'] = @{
    Setting = 'cc65'; Label = 'cc65 (C compiler for C64, C128, VIC-20, Atari 8-bit, Apple II and NES)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'cc65') { param($d) Has-File (Join-Path $d 'bin') @('cl65.exe') } 1 }
    Install = {
        $zip = Save-Download 'https://sourceforge.net/projects/cc65/files/cc65-snapshot-win64.zip/download' 'cc65-snapshot-win64.zip'
        Expand-Into $zip (Join-Path $ToolsRoot 'cc65') -FlattenSingleFolder
    }
}
$core['vice'] = @{
    Setting = 'vice'; Label = 'VICE (Commodore 64 / 128 / VIC-20 emulator)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'vice') { param($d) (Has-File $d @('x64sc.exe')) -or (Has-File (Join-Path $d 'bin') @('x64sc.exe')) } 2 }
    Install = {
        $page = Invoke-WebRequest 'https://vice-emu.sourceforge.io/windows.html' -UseBasicParsing -UserAgent $userAgent
        $link = $page.Links.href | Where-Object { $_ -match 'SDL2VICE-[\d.]+-win64\.zip' } | Select-Object -First 1
        if (-not $link) { throw 'Could not find the SDL2 VICE 64-bit download on vice-emu.sourceforge.io.' }
        $name = [IO.Path]::GetFileName(($link -replace '/download$', ''))
        $zip = Save-Download ($link -replace '^http:', 'https:') $name
        Expand-Into $zip (Join-Path $ToolsRoot 'vice') -FlattenSingleFolder
    }
}
$core['z88dk'] = @{
    Setting = 'z88dk'; Label = 'Z88DK (Z80 C compiler for CP/M, ZX Spectrum, TRS-80 and Sega)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'z88dk') { param($d) (Test-Path (Join-Path $d 'lib\config')) -and (Test-Path (Join-Path $d 'bin')) } 2 }
    Install = {
        $asset = Get-GitHubAsset 'z88dk/z88dk' '^z88dk-win32-.*\.zip$'
        $zip = Save-Download $asset.Url $asset.Name
        Expand-Into $zip (Join-Path $ToolsRoot 'z88dk')
    }
}
$core['applewin'] = @{
    Setting = 'applewin'; Label = 'AppleWin (Apple II emulator)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'applewin') { param($d) Has-File $d @('AppleWin.exe') } 1 }
    Install = {
        $asset = Get-GitHubAsset 'AppleWin/AppleWin' '^AppleWin[\d.]+\.zip$'
        $zip = Save-Download $asset.Url $asset.Name
        $target = Join-Path $ToolsRoot 'applewin'
        # Keep a ProDOS template the user already placed there.
        $keep = @(Get-ChildItem $target -Filter '*.po' -ErrorAction SilentlyContinue | ForEach-Object { @{ Name = $_.Name; Bytes = [IO.File]::ReadAllBytes($_.FullName) } })
        Expand-Into $zip $target -FlattenSingleFolder
        foreach ($file in $keep) { [IO.File]::WriteAllBytes((Join-Path $target $file.Name), $file.Bytes) }
    }
}
$core['applecommander'] = @{
    Setting = 'applecommander'; Label = 'AppleCommander (Apple II disk images)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'applecommander') { param($d) Has-File $d @('ac.exe') } 1 }
    Install = {
        $asset = Get-GitHubAsset 'AppleCommander/AppleCommander' '^ac-windows-amd64-[\d.]+\.exe$'
        $exe = Save-Download $asset.Url $asset.Name
        $target = Join-Path $ToolsRoot 'applecommander'
        New-Item -ItemType Directory -Force -Path $target | Out-Null
        Copy-Item $exe (Join-Path $target 'ac.exe') -Force
    }
}
$core['dosbox-x'] = @{
    Setting = 'dosbox-x'; Label = 'DOSBox-X (MS-DOS emulator)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'dosbox-x') { param($d) Has-File $d @('dosbox-x.exe') } 3 }
    Install = {
        $asset = Get-GitHubAsset 'joncampbell123/dosbox-x' '^dosbox-x-vsbuild-win64-.*-portable\.zip$'
        $zip = Save-Download $asset.Url $asset.Name
        Expand-Into $zip (Join-Path $ToolsRoot 'dosbox-x')
    }
}
$core['pcem'] = @{
    Setting = 'pcem'; Label = 'PCem (PC hardware emulator; ROMs are not included)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'pcem') { param($d) Has-File $d @('PCem.exe') } 2 }
    Install = {
        $asset = Get-GitHubAsset 'sarah-walker-pcem/pcem' '^PCem.*Win.*\.zip$'
        $zip = Save-Download $asset.Url $asset.Name
        Expand-Into $zip (Join-Path $ToolsRoot 'pcem')
        $pcemHome = Find-Folder (Join-Path $ToolsRoot 'pcem') { param($d) Has-File $d @('PCem.exe') } 2
        if ($pcemHome) { New-Item -ItemType Directory -Force -Path (Join-Path $pcemHome 'roms') | Out-Null }
    }
    Extra   = { # also register the (empty) roms folder
        $pcem = Find-Folder (Join-Path $ToolsRoot 'pcem') { param($d) Has-File $d @('PCem.exe') } 2
        if ($pcem -and (Test-Path (Join-Path $pcem 'roms'))) { @{ 'pcem-roms' = (Join-Path $pcem 'roms') } } else { @{} }
    }
}
$core['watcom'] = @{
    Setting = 'watcom'; Label = 'Open Watcom 2 (C compiler for MS-DOS)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'watcom') { param($d) Has-File $d @('owsetenv.bat') } 1 }
    Install = {
        $asset = Get-GitHubAsset 'open-watcom/open-watcom-v2' '^ow-snapshot\.tar\.xz$' $true
        $archive = Save-Download $asset.Url $asset.Name
        $target = Join-Path $ToolsRoot 'watcom'
        Expand-Into $archive $target
        # The snapshot is the unpacked tree; the installer would add this environment script.
        $bat = @(
            '@echo off',
            'set WATCOM=%~dp0',
            'if "%WATCOM:~-1%"=="\" set WATCOM=%WATCOM:~0,-1%',
            'set PATH=%WATCOM%\BINNT64;%WATCOM%\BINNT;%PATH%',
            'set EDPATH=%WATCOM%\EDDAT',
            'set INCLUDE=%WATCOM%\H;%WATCOM%\H\NT',
            'set LIB=%WATCOM%\LIB386;%WATCOM%\LIB386\NT'
        ) -join "`r`n"
        [IO.File]::WriteAllText((Join-Path $target 'owsetenv.bat'), $bat + "`r`n", [Text.Encoding]::ASCII)
    }
}
$core['winuae'] = @{
    Setting = 'winuae'; Label = 'WinUAE (Amiga emulator; Kickstart ROMs are not included)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'winuae') { param($d) Has-File $d @('WinUAE64.exe', 'winuae64.exe', 'WinUAE.exe') } 1 }
    Install = {
        $page = Invoke-WebRequest 'https://www.winuae.net/download/' -UseBasicParsing -UserAgent $userAgent
        $link = $page.Links.href | Where-Object { $_ -match 'WinUAE\d+_x64\.zip$' } | Select-Object -First 1
        if (-not $link) { throw 'Could not find the WinUAE 64-bit download on winuae.net.' }
        $zip = Save-Download $link ([IO.Path]::GetFileName($link))
        Expand-Into $zip (Join-Path $ToolsRoot 'winuae')
    }
}
$core['minivmac'] = @{
    Setting = 'minivmac'; Label = 'Mini vMac (68k Macintosh emulator; stock Mac II build, ROM not included)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'emulators') { param($d) Has-File $d @('Mini vMac.exe') } 2 }
    Install = {
        $zip = Save-Download 'https://www.gryphel.com/d/minivmac/minivmac-36.04/minivmac-36.04-wx64.bin.zip' 'minivmac-36.04-wx64.bin.zip'
        Expand-Into $zip (Join-Path $ToolsRoot 'emulators\MiniVmac-II') -FlattenSingleFolder
    }
}
$core['basilisk'] = @{
    Setting = 'basilisk'; Label = 'Basilisk II (Macintosh emulator with its Windows runtime libraries)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'emulators\BasiliskII') { param($d)
        (Has-File $d @('BasiliskII.exe')) -and (Has-File $d @('BasiliskIIGUI.exe')) -and
        (Has-File $d @('libgtk-win32-2.0-0.dll')) -and (Has-File $d @('libgcc_s_dw2-1.dll'))
    } 1 }
    Install = {
        # Published by the Windows build maintainer in the Basilisk II for Windows forum thread.
        $release = @{
            url = 'https://drive.usercontent.google.com/download?id=1192HulI7C3RQSQmXS-ZTF1HrU5XM6Zyi&export=download&confirm=t'
            name = 'BasiliskII-Windows-31-01-2025.zip'
            sha256 = '73FC15BC91853006F43F14F31DAE91AEF4433254EB48D8D59FCB9E2F85BB7C3C'
            destination = Join-Path $ToolsRoot 'emulators\BasiliskII'
            omit = @('startup.wav')
        }
        Install-VerifiedZip @release
    }
}
$core['greaseweazle'] = @{
    Setting = 'greaseweazle'; Label = 'Greaseweazle host tools (Windows USB serial driver)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'greaseweazle') { param($d) Has-File $d @('gw.exe') } 1 }
    Install = {
        $release = @{
            url = 'https://github.com/keirf/greaseweazle/releases/download/v1.23/greaseweazle-1.23-win64.zip'
            name = 'greaseweazle-1.23-win64.zip'
            sha256 = 'F409AE2411506EACECD60915C361C7BFA7293795E3E488FAD4927DDD7D146464'
            destination = Join-Path $ToolsRoot 'greaseweazle'
            prefix = 'greaseweazle-1.23/'
        }
        Install-VerifiedZip @release
    }
}
$core['freertos'] = @{
    Setting = 'freertos'; Label = 'FreeRTOS kernel (for the LVGL / FreeRTOS projects)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'FreeRTOS-Kernel') { param($d) Has-File $d @('tasks.c') } 1 }
    Install = {
        $release = Get-Json 'https://api.github.com/repos/FreeRTOS/FreeRTOS-Kernel/releases/latest'
        $zip = Save-Download "https://github.com/FreeRTOS/FreeRTOS-Kernel/archive/refs/tags/$($release.tag_name).zip" "FreeRTOS-Kernel-$($release.tag_name).zip"
        Expand-Into $zip (Join-Path $ToolsRoot 'FreeRTOS-Kernel') -FlattenSingleFolder
    }
}

$core['altirra'] = @{
    Setting = 'altirra'; Label = 'Altirra (Atari 8-bit emulator, with its own replacement OS; no Atari ROMs)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'altirra') { param($d) Has-File $d @('Altirra64.exe', 'Altirra.exe') } 1 }
    Install = {
        $release = @{
            url = 'https://www.virtualdub.org/downloads/Altirra-4.40.zip'
            name = 'Altirra-4.40.zip'
            sha256 = '8B0BE7D81211A97D4633D6C8FDB85F446AA874EBD1E2D82F3AA6B7E41EB42C87'
            destination = Join-Path $ToolsRoot 'altirra'
        }
        Install-VerifiedZip @release
    }
}

$core['fuse'] = @{
    Setting = 'fuse'; Label = 'Fuse (ZX Spectrum emulator; its official download includes the Spectrum ROMs, under Amstrad''s permission)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'fuse') { param($d) Has-File $d @('fuse.exe') } 1 }
    Install = {
        $release = @{
            url = 'https://sourceforge.net/projects/fuse-emulator/files/fuse/1.10.2/fuse-1.10.2-win32.zip/download'
            name = 'fuse-1.10.2-win32.zip'
            sha256 = '16026AC7994FEB12DA20E8B7C9E0EDF55DC5167766E0F47A51A79AD9EAFCC926'
            destination = Join-Path $ToolsRoot 'fuse'
        }
        Install-VerifiedZip @release
    }
}

$core['hatari'] = @{
    Setting = 'hatari'; Label = 'Hatari (Atari ST / STE emulator; its download includes EmuTOS, so no Atari ROM is needed)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'hatari') { param($d) Has-File $d @('hatari.exe') } 1 }
    Install = {
        $release = @{
            url = 'https://framagit.org/hatari/releases/-/raw/main/v2.6.1/hatari-2.6.1_windows64.zip'
            name = 'hatari-2.6.1_windows64.zip'
            sha256 = '996FF8DF1FD6BD909DED90D5460D5639F3D8DEE2C74921F3983A4CD10FF02812'
            destination = Join-Path $ToolsRoot 'hatari'
            prefix = 'hatari-2.6.1_windows64/'
        }
        Install-VerifiedZip @release
    }
}
$core['atari-gcc'] = @{
    Setting = 'atari-gcc'; Label = 'Atari ST cross compiler (m68k-atari-mintelf GCC, MiNTLib, GEMlib; native Windows build)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'atari-gcc') { param($d) Has-File (Join-Path $d 'bin') @('m68k-atari-mintelf-gcc.exe') } 1 }
    Install = {
        # Thorsten Otto's MiNT builds. The site publishes no checksums: these are the SHA-256 of the files the
        # project was built and tested with.
        Install-AtariGcc 'https://tho-otto.m68k.eu/download/mint/' (Join-Path $ToolsRoot 'atari-gcc') @(
        @{ name = 'binutils-2.45-mintelf-20250812-bin-mingw64.tar.xz'; sha256 = '57384A7BAB966A8845965CA8FA090D283BC9FCCFC476F1F7C1A75A37832870F4' }
        @{ name = 'gcc-15.2.0-mintelf-20250810-bin-mingw64.tar.xz'; sha256 = '74C4B7DED9C1FB14639D7EDE8CA6F5C06032BCFF383DA6E978E616FBCD93C865' }
        @{ name = 'mintlib-0.60.1-mintelf-20240718-dev.tar.xz'; sha256 = '0A9F4F61C976AF26B3B4C2FDFBFCAAA19C671174A6A1C874496375F775FF33EC' }
        @{ name = 'gemlib-0.44.0-mintelf-20240425-dev.tar.xz'; sha256 = '5118CE86936C156DBB11386A3F9F9B29CBACFA5D6FE5A0F4B8E55A2D225DA794' }
        @{ name = 'fdlibm-20240425-mintelf-dev.tar.xz'; sha256 = '24C684E25E8E9E3C5ECF19AB1B7BA4A8AE538C2722CCFBF4447C478A513665E7' }
        )
    }
}

$core['arcem'] = @{
    Setting = 'arcem'; Label = 'ArcEm (Acorn Archimedes emulator; no ROM: install ArcLibre or your RISC OS 3 yourself)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'arcem') { param($d) Has-File $d @('ArcEm.exe') } 2 }
    Install = {
        $release = @{
            url = 'https://sourceforge.net/projects/arcem/files/arcem/1.50/arcem-1.50-windows.zip/download'
            name = 'arcem-1.50-windows.zip'
            sha256 = 'B541254593AB87C28BB7016EA7D0590EFD1FE0995C182CCFC5BA4447F5A10CAE'
            destination = Join-Path $ToolsRoot 'arcem'
        }
        Install-VerifiedZip @release
    }
}

$core['rpcemu'] = @{
    Setting = 'rpcemu'; Label = 'RPCEmu (Acorn Risc PC emulator; no ROM and no RISC OS disc: install RISC OS 5 yourself)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'rpcemu') { param($d) Has-File $d @('RPCEmu-Interpreter.exe', 'RPCEmu-Recompiler.exe') } 2 }
    Install = {
        $release = @{
            url = 'https://www.marutan.net/rpcemu/cgi/download.php?sFName=0.9.5/rpcemu-win32-archive-0.9.5.zip'
            name = 'rpcemu-0.9.5.zip'
            sha256 = 'BC57D19713B90BAF9D9F8BE51DEC2B9AB158EC74EEDC3FC0A84B6D3FD8510329'
            destination = Join-Path $ToolsRoot 'rpcemu'
        }
        Install-VerifiedZip @release
    }
}

$core['openmsx'] = @{
    Setting = 'openmsx'; Label = 'openMSX (MSX1 and MSX2 emulator; its C-BIOS machines need no ROMs)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'openmsx') { param($d) Has-File $d @('openmsx.exe') } 1 }
    Install = {
        $release = @{
            url = 'https://github.com/openMSX/openMSX/releases/download/RELEASE_22_0/openmsx-22.0-windows-vc-x64-bin.zip'
            name = 'openmsx-22.0-windows-vc-x64-bin.zip'
            sha256 = '7168FE87D868915E49CCA006A9E6132198CEDF393BE973B58D53FE0DF286F7C9'
            destination = Join-Path $ToolsRoot 'openmsx'
        }
        Install-VerifiedZip @release
    }
}

$core['mesen'] = @{
    Setting = 'mesen'; Label = 'Mesen (NES, Master System and Game Gear emulator; cartridges need no ROMs)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'mesen') { param($d) Has-File $d @('Mesen.exe') } 1 }
    Install = {
        $release = @{
            url = 'https://github.com/SourMesen/Mesen2/releases/download/2.1.1/Mesen_2.1.1_Windows.zip'
            name = 'Mesen_2.1.1_Windows.zip'
            sha256 = '23CCC2BC060B663C68DAD3A8C5D6DA7D23A50F872D04F135BAFA2B04FF7D5CBE'
            destination = Join-Path $ToolsRoot 'mesen'
        }
        Install-VerifiedZip @release
    }
}

$core['retroarch'] = @{
    Setting = 'retroarch'; Label = 'RetroArch with the Handy core (Atari Lynx emulator; needs no boot ROM; about 430 MB to download)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'retroarch') { param($d) (Has-File $d @('retroarch.exe')) -and (Has-File $d @('cores\handy_libretro.dll')) } 1 }
    Install = {
        # libretro's stable release: the program, and the archive of all cores, of which only Handy is unpacked.
        $base = 'https://buildbot.libretro.com/stable/1.22.2/windows/x86_64'
        $program = Save-Download "$base/RetroArch.7z" 'RetroArch-1.22.2-win64.7z'
        $cores = Save-Download "$base/RetroArch_cores.7z" 'RetroArch_cores-1.22.2-win64.7z'
        if ((Get-FileHash -LiteralPath $program -Algorithm SHA256).Hash -ne 'B2139B1D0F9D4526DC6B5CE23CBB3EFDC766096FA6F2C3DF016818B486AC6372' -or
            (Get-FileHash -LiteralPath $cores -Algorithm SHA256).Hash -ne '86B871E11B9B4772AC644B40A38F2C8E9449DA1F355EAE7DA08AA061148547B0') {
            throw 'The checksum of the RetroArch download did not match the verified release.'
        }

        $destination = Join-Path $ToolsRoot 'retroarch'
        Expand-Into $program $destination -FlattenSingleFolder
        $unpacked = Join-Path $downloads 'retroarch-core'
        if (Test-Path $unpacked) { Remove-Item $unpacked -Recurse -Force }
        New-Item -ItemType Directory -Force -Path $unpacked, (Join-Path $destination 'cores') | Out-Null
        & (Get-Command tar.exe).Source -xf $cores -C $unpacked 'RetroArch-Win64/cores/handy_libretro.dll'
        if ($LASTEXITCODE -ne 0) { throw "tar could not extract the Handy core from $cores." }
        Copy-Item (Join-Path $unpacked 'RetroArch-Win64\cores\handy_libretro.dll') (Join-Path $destination 'cores')
        Remove-Item $unpacked -Recurse -Force
    }
}

$core['caprice32'] = @{
    Setting = 'caprice32'; Label = 'Caprice32 (Amstrad CPC emulator, with the CPC ROMs)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'caprice32') { param($d) Has-File $d @('cap32.exe') } 1 }
    Install = {
        $release = @{
            url = 'https://github.com/ColinPitrat/caprice32/releases/download/v4.6.0/cap32-win64.zip'
            name = 'cap32-4.6.0-win64.zip'
            sha256 = 'EAB70906671A06BEE9834376BB787F2CC4F48B6AA014135F41BDD298E02B40DC'
            destination = Join-Path $ToolsRoot 'caprice32'
            prefix = 'release/cap32-win64/'
        }
        Install-VerifiedZip @release
    }
}

$core['mame'] = @{
    Setting = 'mame'; Label = 'MAME (Exidy Sorcerer and Osborne 1 emulator; no ROMs, about 90 MB)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'mame') { param($d) Has-File $d @('mame.exe') } 1 }
    Install = {
        # The official Windows package is a self-extracting 7-Zip archive: tar unpacks it, so it is never run.
        $name = 'mame0289b_x64.exe'
        $archive = Save-Download "https://github.com/mamedev/mame/releases/download/mame0289/$name" $name
        if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne 'A1AA7912168C9D1B05E611906BC21B8B9BE3935822AEAD36D12A1DA363150B7D') {
            throw "The checksum for $name did not match the verified release."
        }
        Expand-Into $archive (Join-Path $ToolsRoot 'mame')
    }
}

$core['gbdk'] = @{
    Setting = 'gbdk'; Label = 'GBDK-2020 (C compiler for the Game Boy)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'gbdk') { param($d) Has-File (Join-Path $d 'bin') @('lcc.exe') } 1 }
    Install = {
        $release = @{
            url = 'https://github.com/gbdk-2020/gbdk-2020/releases/download/4.6.0/gbdk-win64.zip'
            name = 'gbdk-4.6.0-win64.zip'
            sha256 = 'BE247B674B81D990FDF50D1017C86C691833D80F539493B44C6B61AF1AD21383'
            destination = Join-Path $ToolsRoot 'gbdk'
            prefix = 'gbdk/'
        }
        Install-VerifiedZip @release
    }
}

$core['sameboy'] = @{
    Setting = 'sameboy'; Label = 'SameBoy (Game Boy emulator, with its own open-source boot ROMs)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'sameboy') { param($d) Has-File $d @('sameboy.exe') } 1 }
    Install = {
        $release = @{
            url = 'https://github.com/LIJI32/SameBoy/releases/download/v1.0.5/sameboy_winsdl_v1.0.5.zip'
            name = 'sameboy_winsdl_v1.0.5.zip'
            sha256 = '5AA92FB376B53B57361B15C29A6FF5A4494F7AE6F4BA7CBDFA6EF8375765B655'
            destination = Join-Path $ToolsRoot 'sameboy'
        }
        Install-VerifiedZip @release
    }
}

$core['sgdk'] = @{
    Setting = 'sgdk'; Label = 'SGDK (m68k GCC for the Sega Mega Drive)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'sgdk') { param($d) Has-File (Join-Path $d 'bin') @('gcc.exe') } 1 }
    Install = {
        $archive = Save-Download 'https://github.com/Stephane-D/SGDK/releases/download/v2.11/sgdk211.7z' 'sgdk211.7z'
        if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne '5CC704B7E3A15183C33E721A1D7F84C067CF78808754556D03BB14764DF51437') {
            throw 'The checksum for sgdk211.7z did not match the verified release.'
        }
        Expand-Into $archive (Join-Path $ToolsRoot 'sgdk')
    }
}

$core['java'] = @{
    Setting = 'java'; Label = 'Eclipse Temurin JRE 21 (for the resource compiler of SGDK)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'java') { param($d) Has-File $d @('bin\java.exe') } 1 }
    Install = {
        $release = @{
            url = 'https://github.com/adoptium/temurin21-binaries/releases/download/jdk-21.0.13.1%2B2/OpenJDK21U-jre_x64_windows_hotspot_21.0.13.1_2.zip'
            name = 'temurin-jre-21.0.13.1_2.zip'
            sha256 = 'E15EE1E54A5A3B38027A09CEDFA87BC3348D7DD3CE50866DD3D9671D7FFFC6C1'
            destination = Join-Path $ToolsRoot 'java'
            prefix = 'jdk-21.0.13.1+2-jre/'
        }
        Install-VerifiedZip @release
    }
}

$core['ffmpeg'] = @{
    Setting = 'ffmpeg'; Label = 'FFmpeg (turns recordings of Run > Record Video into MP4, about 115 MB)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'ffmpeg') { param($d) Has-File (Join-Path $d 'bin') @('ffmpeg.exe') } 1 }
    Install = {
        $release = @{
            url = 'https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.zip'
            name = 'ffmpeg-9.1-essentials_build.zip'
            sha256 = 'B9BBBB3ACECE000CBEEC994F856649354E52C773807841E78908374B24D658FD'
            destination = Join-Path $ToolsRoot 'ffmpeg'
            prefix = 'ffmpeg-9.1-essentials_build/'
        }
        Install-VerifiedZip @release
    }
}
$core['blastem'] = @{
    Setting = 'blastem'; Label = 'BlastEm (Sega Mega Drive emulator; cartridges need no ROMs)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'blastem') { param($d) Has-File $d @('blastem.exe') } 1 }
    Install = {
        $release = @{
            url = 'https://www.retrodev.com/blastem/blastem-win64-1.0.0.zip'
            name = 'blastem-win64-1.0.0.zip'
            sha256 = 'FA9D988E2C7D0EB7FA2CCDA8337918C46B9DCD3106222FBCDB0020505F121908'
            destination = Join-Path $ToolsRoot 'blastem'
            prefix = 'blastem-win64-1.0.0/'
        }
        Install-VerifiedZip @release
    }
}

# Optional components
$optional = [ordered]@{}

$optional['dosbox'] = @{
    Setting = 'dosbox'; Label = 'DOSBox 0.74-3 (records DOS programs for Run > Record Video), through winget'
    Check   = { Find-Folder "${env:ProgramFiles(x86)}\DOSBox-0.74-3" { param($d) Has-File $d @('DOSBox.exe') } 0 }
    Install = {
        if (-not (Get-Command winget -ErrorAction SilentlyContinue)) { throw 'winget is not available; install DOSBox 0.74-3 from https://www.dosbox.com/' }
        winget install --id DOSBox.DOSBox -e --accept-package-agreements --accept-source-agreements
    }
}
# Optional: the B-em release carries the Acorn ROMs, so it is installed only when named or with -All.
$optional['puae'] = @{
    Setting = 'puae'; Label = 'PUAE libretro core (records Amiga programs for Run > Record Video; needs your own Kickstart ROMs; about 430 MB to download)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'puae') { param($d) Has-File $d @('puae_libretro.dll') } 1 }
    Install = {
        # The archive of all cores of libretro's stable release, of which only PUAE is unpacked.
        $cores = Save-Download 'https://buildbot.libretro.com/stable/1.22.2/windows/x86_64/RetroArch_cores.7z' 'RetroArch_cores-1.22.2-win64.7z'
        if ((Get-FileHash -LiteralPath $cores -Algorithm SHA256).Hash -ne '86B871E11B9B4772AC644B40A38F2C8E9449DA1F355EAE7DA08AA061148547B0') {
            throw 'The checksum of the RetroArch cores did not match the verified release.'
        }

        $unpacked = Join-Path $downloads 'puae-core'
        if (Test-Path $unpacked) { Remove-Item $unpacked -Recurse -Force }
        New-Item -ItemType Directory -Force -Path $unpacked, (Join-Path $ToolsRoot 'puae') | Out-Null
        & (Get-Command tar.exe).Source -xf $cores -C $unpacked 'RetroArch-Win64/cores/puae_libretro.dll'
        if ($LASTEXITCODE -ne 0) { throw "tar could not extract the PUAE core from $cores." }
        Copy-Item (Join-Path $unpacked 'RetroArch-Win64\cores\puae_libretro.dll') (Join-Path $ToolsRoot 'puae')
        Remove-Item $unpacked -Recurse -Force
    }
}

$optional['b-em'] = @{
    Setting = 'b-em'; Label = 'B-em (BBC Micro emulator; its release carries the Acorn ROMs)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'b-em') { param($d) (Has-File $d @('b-em.exe')) -and (Has-File $d @('libssp-0.dll')) } 1 }
    Install = {
        # A release that ships all its DLLs: the 64-bit archive of release issue219c lacks libssp-0.dll.
        $release = @{
            url = 'https://github.com/stardot/b-em/releases/download/issue216%231/b-em-0ad2b1a-w64.zip'
            name = 'b-em-0ad2b1a-w64.zip'
            sha256 = 'EED6789C42A7F0D301D1CF9426222654005A4A916382D0D365511557A292302D'
            destination = Join-Path $ToolsRoot 'b-em'
        }
        Install-VerifiedZip @release
    }
}
# Optional: trs80gp has the TRS-80 ROMs and DOS disks built in, so it too is installed only when named or with -All.
$optional['trs80gp'] = @{
    Setting = 'trs80gp'; Label = 'trs80gp (TRS-80 emulator; it carries TRS-80 ROMs and DOS disks)'
    Check   = { Find-Folder (Join-Path $ToolsRoot 'trs80gp') { param($d) Has-File $d @('windows\trs80gp.exe', 'trs80gp.exe') } 1 }
    Install = {
        $release = @{
            url = 'http://48k.ca/trs80gp-2.5.9.zip'
            name = 'trs80gp-2.5.9.zip'
            sha256 = '050C8C8BF29BDA941CE50F119D908E1774E64B2D6BB3659CF4DB39E511C14D15'
            destination = Join-Path $ToolsRoot 'trs80gp'
            prefix = 'windows/'
        }
        Install-VerifiedZip @release
    }
}
$optional['xum1541'] = @{
    Setting = 'opencbm'; Label = 'OpenCBM (XUM1541 / ZoomFloppy plugin, libusb and WinUSB setup)'
    Check   = {
        $local = Join-Path $ToolsRoot 'opencbm\amd64'
        if (Test-OpenCbmFiles $local) { return $local }
        $system = Join-Path $env:ProgramFiles 'opencbm'
        if ((Test-OpenCbmFiles $system) -and (Test-Xum1541Plugin)) { return $system }
        return $null
    }
    Install = {
        $release = @{
            url = 'https://spiro.trikaliotis.net/download/opencbm-0.4.99.104/opencbm-0.4.99.104.zip'
            name = 'opencbm-0.4.99.104.zip'
            sha256 = '2AE80FF68F2DE79DB2288B9EA26C88E06FC7D88094E07D2A6D40358E16247684'
            destination = Join-Path $ToolsRoot 'opencbm'
            prefix = 'opencbm-0.4.99.104/'
        }
        Install-VerifiedZip @release
    }
    Configure = {
        param($folder)
        if (-not (Test-Xum1541Plugin)) {
            Invoke-OpenCbmSetup (Join-Path $folder 'instcbm.exe') @('xum1541')
            if (-not (Test-Xum1541Plugin)) { throw 'OpenCBM did not register the XUM1541 plugin.' }
        }
        if ($InstallXum1541Driver) {
            $devices = Get-PnpDevice -PresentOnly | Where-Object { $_.InstanceId -match '^USB\\VID_16D0&PID_0504(?:&|\\)' }
            if (-not $devices) {
                Write-Note 'Connect the XUM1541 or ZoomFloppy and rerun with -InstallXum1541Driver to install its WinUSB driver.'
                return
            }
            $bundled = Join-Path (Split-Path -LiteralPath $folder) 'tools'
            $installed = Join-Path $folder 'tools'
            $driverFolder = @($installed, $bundled) | Where-Object { Test-Path -LiteralPath (Join-Path $_ 'INFer.exe') } | Select-Object -First 1
            if (-not $driverFolder) { throw 'OpenCBM driver utility not found. Use -Force to extract the verified package.' }
            Invoke-OpenCbmSetup (Join-Path $driverFolder 'INFer.exe') @('-f', 'opencbm.inf')
        }
    }
}
$optional['mingw'] = @{
    Setting = 'mingw'; Label = 'MinGW GCC through MSYS2 (native preview)'
    Check   = { Find-Folder 'C:\msys64\mingw64\bin' { param($d) Has-File $d @('gcc.exe') } 0 }
    Install = {
        if (-not (Get-Command winget -ErrorAction SilentlyContinue)) { throw 'winget is not available; install MSYS2 from https://www.msys2.org/ and run: pacman -S mingw-w64-x86_64-gcc' }
        winget install --id MSYS2.MSYS2 -e --accept-package-agreements --accept-source-agreements
        $bash = 'C:\msys64\usr\bin\bash.exe'
        if (-not (Test-Path $bash)) { throw 'MSYS2 did not install to C:\msys64; install the MinGW gcc package by hand.' }
        & $bash -lc 'pacman -Sy --noconfirm mingw-w64-x86_64-gcc'
    }
}
$optional['retro68'] = @{
    Setting = 'retro68'; Label = 'Retro68 (Macintosh cross compiler, built inside WSL)'; Wsl = $true
    Check   = { if (Test-WslFile '$HOME/retro68-build/toolchain/bin/m68k-apple-macos-gcc') { 'wsl' } else { $null } }
    Install = {
        Assert-Wsl
        Invoke-Wsl 'apt-get update && apt-get install -y --no-install-recommends cmake libgmp-dev libmpfr-dev libmpc-dev libboost-all-dev bison flex texinfo ruby git build-essential' -Root
        Invoke-Wsl "bash '$(ConvertTo-WslPath $wslScripts)/build-retro68.sh'"
    }
    SettingValue = '$HOME/retro68-build/toolchain'
}
$optional['amiga-gcc'] = @{
    Setting = 'amiga-gcc'; Label = 'amiga-gcc (Amiga cross compiler, built inside WSL)'; Wsl = $true
    Check   = { if (Test-WslFile '$HOME/amiga/opt/bin/m68k-amigaos-gcc') { 'wsl' } else { $null } }
    Install = {
        Assert-Wsl
        Invoke-Wsl "bash '$(ConvertTo-WslPath $wslScripts)/build-amiga-gcc.sh'"
    }
    SettingValue = '~/amiga/opt'
}

$optional['riscos-gcc'] = @{
    Setting = 'riscos-gcc'; Label = 'GCCSDK APCS-26 compiler (Acorn cross compiler, built inside WSL)'; Wsl = $true
    Check   = { if (Test-WslFile '$HOME/riscos-apcs26/bin/drlink') { 'wsl' } else { $null } }
    Install = {
        Assert-Wsl
        Invoke-Wsl "bash '$(ConvertTo-WslPath $wslScripts)/build-riscos-gcc.sh'"
    }
    SettingValue = '~/riscos-apcs26'
}

function Get-WslDistro {
    $name = $env:WSL_DISTRO
    if (-not $name) { $name = 'Ubuntu' }
    return $name
}
function Assert-Wsl {
    if (-not (Get-Command wsl.exe -ErrorAction SilentlyContinue)) { throw 'WSL is not installed. Run  wsl --install -d Ubuntu  in an elevated PowerShell, restart, and run this again.' }
    $distros = (wsl.exe -l -q) -replace "`0", '' | Where-Object { $_.Trim() }
    if (-not ($distros -contains (Get-WslDistro))) { throw "The WSL distribution '$(Get-WslDistro)' is not installed. Run  wsl --install -d $(Get-WslDistro)." }
}
function Invoke-Wsl([string]$command, [switch]$Root) {
    $arguments = @('-d', (Get-WslDistro))
    if ($Root) { $arguments += @('-u', 'root') }
    $arguments += @('--', 'bash', '-lc', $command)
    & wsl.exe @arguments
    if ($LASTEXITCODE -ne 0) { throw "The WSL command failed (exit $LASTEXITCODE): $command" }
}
function Test-WslFile([string]$linuxPath) {
    if (-not (Get-Command wsl.exe -ErrorAction SilentlyContinue)) { return $false }
    try {
        & wsl.exe -d (Get-WslDistro) -- bash -lc "test -x $linuxPath" 2>$null
        return ($LASTEXITCODE -eq 0)
    }
    catch { return $false }
}
function ConvertTo-WslPath([string]$windowsPath) {
    $drive = $windowsPath.Substring(0, 1).ToLowerInvariant()
    return '/mnt/' + $drive + ($windowsPath.Substring(2) -replace '\\', '/')
}

# --- settings --------------------------------------------------------------------------------------------------------
function Get-SettingsPath {
    $directory = $env:CLASSICSTUDIO_DATA_DIR
    if (-not $directory) { $directory = Join-Path $env:LOCALAPPDATA 'ClassicStudio' }
    return Join-Path $directory 'settings.json'
}

function Update-IdeSettings([hashtable]$paths) {
    if ($paths.Count -eq 0) { return }
    $file = Get-SettingsPath
    New-Item -ItemType Directory -Force -Path (Split-Path $file) | Out-Null
    if (Test-Path $file) {
        Copy-Item $file ($file + '.bak-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
        $settings = Get-Content $file -Raw | ConvertFrom-Json
    }
    else {
        $settings = [pscustomobject]@{ Version = 1 }
    }
    $tools = [ordered]@{}
    if ($settings.PSObject.Properties['ToolPaths'] -and $settings.ToolPaths) {
        foreach ($property in $settings.ToolPaths.PSObject.Properties) { $tools[$property.Name] = $property.Value }
    }
    foreach ($key in $paths.Keys) { $tools[$key] = $paths[$key] }
    if ($settings.PSObject.Properties['ToolPaths']) { $settings.ToolPaths = [pscustomobject]$tools }
    else { $settings | Add-Member -NotePropertyName ToolPaths -NotePropertyValue ([pscustomobject]$tools) }
    $json = $settings | ConvertTo-Json -Depth 12
    [IO.File]::WriteAllText($file, $json, (New-Object Text.UTF8Encoding($false)))
    Write-Step "IDE settings updated: $file"
    foreach ($key in $paths.Keys) { Write-Note ("{0,-16} {1}" -f $key, $paths[$key]) }
}

# --- main --------------------------------------------------------------------------------------------------------------
$catalog = [ordered]@{}
foreach ($key in $core.Keys) { $catalog[$key] = $core[$key] }
foreach ($key in $optional.Keys) { $catalog[$key] = $optional[$key] }

if ($List) {
    Write-Host "Tools root: $ToolsRoot"
    foreach ($name in $catalog.Keys) {
        $entry = $catalog[$name]
        $found = & $entry.Check
        $state = if ($found) { 'installed' } else { 'missing' }
        $kind = if ($optional.Contains($name)) { 'optional' } else { 'default ' }
        Write-Host ("{0,-15} {1}  {2,-9} {3}" -f $name, $kind, $state, $entry.Label)
    }
    return
}

$selected = @()
if ($Components -and $Components.Count -gt 0) {
    foreach ($name in ($Components | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim().ToLowerInvariant() } | Where-Object { $_ })) {
        if (-not $catalog.Contains($name)) { throw "Unknown component '$name'. Known: $($catalog.Keys -join ', ')." }
        $selected += $name
    }
}
else {
    $selected = @($core.Keys)
    if ($All) { $selected += @($optional.Keys) }
}
if ($InstallXum1541Driver -and $selected -notcontains 'xum1541') {
    throw 'Select the xum1541 component along with -InstallXum1541Driver.'
}

Write-Host "ClassicStudio tool installer"
Write-Host "Tools root : $ToolsRoot"
Write-Host "Components : $($selected -join ', ')"
if ($DryRun) { Write-Host 'Dry run: nothing is downloaded, installed or written.' -ForegroundColor Yellow }

$newSettings = @{}
$failures = @()
foreach ($name in $selected) {
    $entry = $catalog[$name]
    Write-Step "$name - $($entry.Label)"
    try {
        $existing = & $entry.Check
        if ($existing -and -not $Force) {
            Write-Note 'Already installed; use -Force to install again.'
        }
        elseif ($DryRun) {
            Write-Note 'Would download and install this component.'
            continue
        }
        else {
            & $entry.Install
        }

        if ($DryRun) { continue }
        $folder = & $entry.Check
        if (-not $folder) { throw "The installation finished but the tool was not found afterwards." }
        $value = if ($entry.SettingValue) { $entry.SettingValue } else { $folder }
        $newSettings[$entry.Setting] = $value
        if ($entry.Configure) { & $entry.Configure $folder }
        if ($entry.Extra) { foreach ($pair in (& $entry.Extra).GetEnumerator()) { $newSettings[$pair.Key] = $pair.Value } }
        if ($entry.Wsl) { $newSettings['wsl-distro'] = Get-WslDistro }
        Write-Note "OK: $value"
    }
    catch {
        $failures += "$name : $($_.Exception.Message)"
        Write-Host "    FAILED: $($_.Exception.Message)" -ForegroundColor Red
    }
}

if (-not $DryRun -and -not $SkipSettings) {
    if (Get-Process -Name 'ClassicStudio' -ErrorAction SilentlyContinue) {
        Write-Host 'ClassicStudio is running: restart it so it reads the new tool folders.' -ForegroundColor Yellow
    }
    Update-IdeSettings $newSettings
}

Write-Host ''
Write-Host '== ROMs, system disks and licensed media (not downloaded, never bundled) ==' -ForegroundColor Cyan
@(
    'Commodore 64/128 : VICE brings free replacement ROMs. For the original ROMs and software buy C64 Forever (Cloanto): https://www.c64forever.com/',
    'Amiga            : buy Amiga Forever (Cloanto) for the Kickstart ROMs and Workbench: https://www.amigaforever.com/',
    '                   Then set Tools > Options > "Amiga files" to its Amiga Files folder (usually C:\Users\Public\Documents\Amiga Files).',
    'Apple II / Mac   : dump the ROM from hardware you own (as the project author did) and keep it in a folder outside the repository;',
    '                   for the Mac set Tools > Options > "Mac ROMs and disk images" to that folder. ProDOS 2.4.x disk images: https://prodos8.com/',
    'MS-DOS / PC      : PCem needs ROMs for the machine you choose in PCem''s roms folder, and DOS boot media you own.',
    'CP/M 3 (C128)    : a CP/M 3 .d71 system disk you own; set it under Tools > Options > "CP/M 3 system disk folder".',
    'Osborne 1        : MAME needs the machine''s boot and character ROMs (osborne1.zip) and you need a CP/M 2.2 system disk, both your own;',
    '                   set Tools > Options > "MAME ROMs" and "Osborne 1 system disk".',
    'Details and step-by-step instructions: docs/roms-and-media.md'
) | ForEach-Object { Write-Host $_ }

if ($failures.Count -gt 0) {
    Write-Host ''
    Write-Host 'Some components failed:' -ForegroundColor Red
    $failures | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
    exit 1
}
