# Installing tools

Install the tools for the platform you want to build and run. ClassicStudio setup ships the IDE and its application
dependencies. Retro compilers, emulators, ROMs and disk images come from separate installations or your own media.
Supply any ROMs, system software and boot disks from your own legal copies. ClassicStudio never supplies these files.

## One-step install

`scripts\windows\install-tools.ps1` downloads the emulators and compilers from their own sites, installs them under the
checkout's `.local-tools` folder and writes the folders to the IDE settings (Tools > Options > Tool directories), so
no environment variables are needed. Restart ClassicStudio afterwards. In the IDE use **Help > Install tools** to run the same script in a console window (an installed IDE keeps its own copy in the `Tools` folder and installs into `%LOCALAPPDATA%\ClassicStudio\tools`).

```powershell
powershell -ExecutionPolicy Bypass -File scripts\windows\install-tools.ps1            # the plain downloads
powershell -ExecutionPolicy Bypass -File scripts\windows\install-tools.ps1 -List      # what is installed
powershell -ExecutionPolicy Bypass -File scripts\windows\install-tools.ps1 -All       # also MinGW (winget) and the WSL toolchains
powershell -ExecutionPolicy Bypass -File scripts\windows\install-tools.ps1 -Components cc65,vice -DryRun
```

The script starts with a disclaimer: you use it at your own permission and risk, the author accepts no liability, and
nothing happens until you type `I AGREE` in capitals. It installs cc65, VICE, Z88DK, AppleWin, AppleCommander,
DOSBox-X, PCem, Open Watcom, WinUAE, Mini vMac (stock Mac II build), and the FreeRTOS kernel. With `-All` or by name it
also installs MinGW through winget and builds Retro68 and amiga-gcc inside WSL (about an hour each). No ROMs or
licensed media are downloaded; the script ends with the list of what you still need and
[ROMs, system disks and licensed media](../docs/roms-and-media.md) explains how to get each legally: Amiga Forever for the Amiga,
C64 Forever for the Commodore 64, a ROM dump from hardware you own for Apple II and Macintosh. The manual steps
below remain valid for installing each tool by hand.

## Windows and tool directories

If you installed the framework-dependent build, install the **x64 .NET 10 Desktop Runtime** from
[Microsoft's .NET 10 downloads](https://dotnet.microsoft.com/download/dotnet/10.0). The self-contained build includes
the runtime.

Open **Tools > Options > Tool directories** and select the installed tool's folder. ClassicStudio checks the per-user
setting, then the environment variable, then the known install or source checkout locations. Options takes a folder
for Windows tools. Environment variables listed as executable paths should point to the executable itself. Restart
ClassicStudio after changing Windows environment variables.

The **Build & Run** workflows that need platform code, examples or scripts use a separate ClassicStudio source
checkout. Keep the platform assets and tools under the checkout's ignored `.local-tools` and `images` folders where
indicated below. Launch the installed IDE from PowerShell with the checkout root as its working directory. Adjust
the executable path if you chose a custom install location or installed for all users under Program Files.

```powershell
Set-Location C:\src\ClassicStudio
& "$env:LOCALAPPDATA\Programs\ClassicStudio\ClassicStudio.exe"
```

## Macintosh

- Build [Retro68](https://github.com/autc04/Retro68) inside [WSL](https://learn.microsoft.com/windows/wsl/install)
  following [Getting started](getting-started.md#1-install-wsl-ubuntu-and-build-retro68). Set
  `RETRO68_TOOLCHAIN` to the Linux install path (the default is `$HOME/retro68-build/toolchain`) and `WSL_DISTRO` to
  the name of the WSL distribution (default `Ubuntu`) if using different locations.
- Install [Mini vMac](https://www.gryphel.com/c/minivmac/download.html) in a variation matching your target Mac or
  [Basilisk II](https://basilisk.cebix.net/) for supported color profiles. Set `MINIVMAC_DIR` to the emulator folder or
  use `.local-tools/emulators`. Set `BASILISK_DIR` to the folder containing `BasiliskII.exe` or use
  `.local-tools/emulators/BasiliskII`.
- Put the Macintosh ROMs and System disks you supply in your own folder and set `MAC_IMAGES_DIR`, or use the
  checkout's `images` folder. Choose a ROM and boot disk that match the emulator profile.

## Commodore 64 and 128

- Install [cc65](https://cc65.github.io/) and set `CC65_HOME` to the folder containing `bin\cl65.exe`, or use
  `.local-tools/cc65`.
- Install [VICE](https://vice-emu.sourceforge.io/) and set `VICE_HOME` to its install folder, or use
  `.local-tools/vice`. The IDE uses `x64sc.exe` for the C64 and `x128.exe` for the C128.

## Apple II

- Use the same [cc65](https://cc65.github.io/) installation. Install [AppleWin](https://github.com/AppleWin/AppleWin/releases)
  and set `APPLEWIN` to `AppleWin.exe`, or use `.local-tools/applewin`.
- Install the [AppleCommander](https://github.com/AppleCommander/AppleCommander/releases) command-line tool. Set
  `APPLECOMMANDER` to the path to `ac.exe`, or put that executable in `.local-tools/applecommander`.
- For the integrated Build & Run workflow, place your `ProDOS_2_4_3.po` template (available separately with AppleWin)
  in the checkout's `.local-tools/applewin` folder.

## CP/M on the Commodore 128

- Install [Z88DK](https://github.com/z88dk/z88dk/releases) and set `Z88DK_HOME` to the folder containing `bin` and
  `lib\config`, or use `.local-tools/z88dk/z88dk`.
- Use [VICE](https://vice-emu.sourceforge.io/) with `x128.exe`. Select the folder containing your CP/M 3 `.d71`
  system disk in Options, set `CPM128_SYSTEM_DISK` to the image itself, or keep it in `.local-tools/cpm128`.

## Amiga

- Build [amiga-gcc](https://github.com/erique/amiga-gcc) inside WSL. Set `AMIGA_GCC_PREFIX` to its Linux install prefix
  (default `~/amiga/opt`) and use the WSL distribution selected in Options.
- Install [WinUAE](https://www.winuae.net/download/) and set `WINUAE` to `WinUAE64.exe` or `WinUAE.exe`. The IDE
  also checks `C:\Program Files\WinUAE` and the standard Amiga Forever WinUAE location.
- For a licensed Amiga Forever installation, set `AMIGA_FOREVER_FILES` to the `Amiga Files` folder containing
  `Shared\rom` and `Shared\adf`. The standard location is `C:\Users\Public\Documents\Amiga Files`. Use the
  Kickstart ROM and Workbench media supplied by your own copy.

## MS-DOS

- Install [Open Watcom 2](https://github.com/open-watcom/open-watcom-v2/releases) and set `WATCOM` to the directory
  containing `owsetenv.bat`. The IDE also checks `C:\WATCOM`.
- Install [DOSBox-X](https://github.com/joncampbell123/dosbox-x/releases) and set `DOSBOX_X` to `dosbox-x.exe`, or
  use `.local-tools/dosbox-x` or the standard Program Files location.
- For PC hardware profiles, install [PCem](https://pcem-emulator.github.io/downloads.html). Set `PCEM` to `PCem.exe`
  or use `.local-tools/pcem`. Supply the ROMs for your chosen hardware profile in PCem's `roms` folder beside the
  executable and select that folder in Options or set `PCEM_ROMS`. Supply your own boot media if needed.
- Projects that use the FreeRTOS/LVGL runtime also need the [FreeRTOS kernel](https://github.com/FreeRTOS/FreeRTOS-Kernel).
  Set `FREERTOS_KERNEL` to the source directory that contains `tasks.c`. For native preview, install MinGW GCC
  through [MSYS2](https://www.msys2.org/) and set `CMS_GCC` to its `gcc.exe`.
