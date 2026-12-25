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
DOSBox-X, PCem, openMSX (MSX, with the free C-BIOS), Mesen (Nintendo NES, Sega Master System and Game Gear), RetroArch with the Handy core (Atari Lynx), SGDK and BlastEm (Sega Mega Drive), Open Watcom, WinUAE, Mini vMac (stock Mac II build), Altirra (Atari 8-bit, with its own replacement
OS), Caprice32 (Amstrad CPC), MAME (Exidy Sorcerer and Osborne 1; about 90 MB, no ROMs: see the [Sorcerer guide](platforms/exidy-sorcerer.md)), Hatari and the Atari ST MiNT GCC (about 1 GB unpacked), ArcEm and RPCEmu (Acorn; no ROM or RISC OS disc,
see the [Acorn guide](platforms/archimedes.md)), GBDK-2020 and SameBoy (Game Boy), and the FreeRTOS kernel. It also installs Fuse (ZX Spectrum), whose official package
includes the Spectrum ROMs under Amstrad's permission; the Caprice32 release likewise carries the Amstrad ROMs, as VICE does the
Commodore ones. B-em (BBC Micro) is optional: its release carries the Acorn ROMs, whose redistribution is not confirmed, so you
decide whether to install it (name `b-em`, or use `-All`). Oricutron (Oric) is not installed: no official download was reachable.
trs80gp (TRS-80) is optional too (`trs80gp`, or `-All`): the program has the TRS-80 ROMs and DOS disks built in. Its download
is checked against the SHA-256 the script pins.
With `-All` or by name it
also installs OpenCBM for XUM1541, installs MinGW through winget and builds Retro68 and amiga-gcc inside WSL (about
an hour each) and the Acorn compiler (`riscos-gcc`). The default set also includes Basilisk II and Greaseweazle. No ROMs or
licensed media are downloaded; the script ends with the list of what you still need and
[ROMs, system disks and licensed media](../docs/roms-and-media.md) explains how to get each legally: Amiga Forever for the Amiga,
C64 Forever for the Commodore 64, a ROM dump from hardware you own for Apple II and Macintosh.
Each platform guide lists manual installation steps.

To install just the Macintosh emulator and floppy tools, run the following in PowerShell.

```powershell
& .\scripts\windows\install-tools.ps1 -Components basilisk,greaseweazle,xum1541
```

- Basilisk II includes its bundled Windows runtime libraries. Supply your own Macintosh ROM and compatible system
  disk for emulation. [Basilisk II for Windows releases](https://www.emaculation.com/forum/viewtopic.php?t=5282)
- Greaseweazle includes its host runtime. Windows 10 and 11 load Microsoft's USB serial driver when you attach the
  board. [Greaseweazle installation guide](https://github.com/keirf/greaseweazle/wiki/Software-Installation)
- OpenCBM includes `cbmctrl`, `d64copy`, `imgcopy`, `cbmformat`, the XUM1541 plugin and libusb. Windows may ask for
  administrator permission to register the plugin. For a connected XUM1541 or ZoomFloppy that needs a USB driver,
  add `-InstallXum1541Driver` when installing the `xum1541` component.
  [OpenCBM Windows setup](https://opencbm.trikaliotis.net/opencbm-12.html)

The installer records the resulting folders. Review them under **Tools > Options > Tool directories** for Basilisk II
and on the two hardware tabs for floppy writers. [Floppy hardware guide](floppy-hardware.md)

## Windows and tool directories

If you installed the framework-dependent build, install the **x64 .NET 10 Desktop Runtime** from
[Microsoft's .NET 10 downloads](https://dotnet.microsoft.com/download/dotnet/10.0). The self-contained build includes
the runtime.

Open **Tools > Options > Tool directories** and select the installed tool's folder. ClassicStudio checks the per-user
setting, then the environment variable, then the known install or source checkout locations. Options takes a folder
for Windows tools. Environment variables listed as executable paths should point to the executable itself. Restart
ClassicStudio after changing Windows environment variables. WSL is required for the integrated Retro68, amiga-gcc and Acorn toolchains.

The **Build & Run** workflows that need platform code, examples or scripts use a separate ClassicStudio source
checkout. Keep the platform assets and tools under the checkout's ignored `.local-tools` and `images` folders as described in the platform guides. Start the installed IDE with the checkout root as its working directory.
Adjust
the executable path if you chose a custom install location or installed for all users under Program Files.

```powershell
Set-Location C:\src\ClassicStudio
& "$env:LOCALAPPDATA\Programs\ClassicStudio\ClassicStudio.exe"
```

## Platforms

| Platform | Toolchain and run target |
|---|---|
| [Macintosh](platforms/macintosh.md) | Retro68, Mini vMac or Basilisk II for 68k, PowerPC candidate |
| [MS-DOS / PC](platforms/dos-pc.md) | Open Watcom, DOSBox-X or PCem, FreeRTOS/LVGL forms |
| [Amiga](platforms/amiga.md) | amiga-gcc, WinUAE |
| [Commodore 64 / 128](platforms/commodore-64.md) | cc65, VICE |
| [Commodore 64 Ultimate](platforms/commodore-64.md#commodore-64-ultimate) | cc65, VICE or Ultimate hardware |
| [Apple II](platforms/apple-ii.md) | cc65, AppleCommander, AppleWin |
| [CP/M on the C128](platforms/commodore-64.md#commodore-128-z80-console) | Z88DK, VICE in C128 Z80 mode |
| [Atari 8-bit](platforms/atari-8bit.md) | cc65, Altirra (games and text programs) |
| [ZX Spectrum](platforms/zx-spectrum.md) | Z88DK, Fuse (games and text programs) |
| [Commodore VIC-20](platforms/vic-20.md) | cc65, VICE xvic (two puzzle games and text programs) |
| [Atari ST and STE](platforms/atari-st.md) | m68k-atari-mintelf GCC, Hatari with EmuTOS |
| [Acorn Archimedes](platforms/archimedes.md) | GCCSDK APCS-26, ArcEm |
| [Acorn Risc PC / A7000](platforms/archimedes.md) | GCCSDK (32-bit), RPCEmu |
| [MSX1 / MSX2](platforms/msx.md) | Z88DK, openMSX |
| [Nintendo NES](platforms/nes.md) | cc65, Mesen |
| [Sega Master System and Game Gear](platforms/sega.md) | Z88DK, Mesen |
| [Atari Lynx](platforms/lynx.md) | cc65, Handy (RetroArch) |
| [Sega Mega Drive](platforms/megadrive.md) | SGDK (m68k GCC), BlastEm |
| [Commodore PET](platforms/commodore-pet.md) | cc65, VICE xpet (text programs and games) |
| [Commodore Plus/4 and C16](platforms/commodore-plus4.md) | cc65, VICE xplus4 (text programs and games) |
| [Oric Atmos and Telestrat](platforms/oric.md) | cc65, Oricutron (text programs and games; not run) |
| [BBC Micro and Master 128](platforms/bbc-micro.md) | cc65, B-em (MODE 7 text programs and games on a bootable DFS disk) |
| [Amstrad CPC](platforms/amstrad-cpc.md) | Z88DK, Caprice32 (mode 1 text programs, games and spreadsheet on an AMSDOS disk) |
| [TRS-80 Model 4 and 4P](platforms/trs-80.md) | Z88DK, trs80gp (80 x 24 text and block graphics, games and spreadsheet on a self-booting disk, /CMD file) |
| [Exidy Sorcerer](platforms/exidy-sorcerer.md) | Z88DK, MAME (64 x 30 character programs, games and spreadsheet on cassette; your own ROMs) |
| [Osborne 1](platforms/osborne-1.md) | Z88DK, MAME (CP/M text programs, games, spreadsheet and word processor on an Osborne floppy image; not yet booted on an Osborne) |
| [Game Boy and Game Boy Color](platforms/gameboy.md) | GBDK-2020, SameBoy (cartridge ROMs; text program and six games) |
