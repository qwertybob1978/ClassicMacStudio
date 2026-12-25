# ROMs, system disks and licensed media

ClassicStudio and its installer script never download or ship ROMs, system software or boot disks. Emulators and
compilers install with `scripts\windows\install-tools.ps1` (see [Installing tools](installing-tools.md)); this page
says how to obtain the rest legally. Keep these files outside the repository (the folders `images/` and
`.local-tools/` are ignored by Git) and point the IDE at them in **Tools > Options > Tool directories**.

## Commodore 64 and 128

VICE ships free replacement ROMs, enough to run most programs. For the original Kernal, BASIC and character ROMs, the
1541 drive ROMs and a legal library of software, buy
[C64 Forever from Cloanto](https://www.c64forever.com/). Point VICE at the ROMs in its own settings if you want the
originals.

## Amiga

Buy [Amiga Forever from Cloanto](https://www.amigaforever.com/). It includes the Kickstart ROMs (and their keys),
Workbench disks and a licensed WinUAE setup. Then set **Amiga files (ROMs, Workbench)** to its `Amiga Files` folder
(normally `C:\Users\Public\Documents\Amiga Files`, holding `Shared\rom` and `Shared\adf`). ClassicStudio reads the
files in place and never copies them.

## Acorn Archimedes, Risc PC and A7000

ArcEm and RPCEmu contain no ROMs, and ClassicStudio downloads none.

- Archimedes: the free [ArcLibre](https://github.com/acorn-playground/arclibre) ROM (Apache 2.0, compatible with RISC OS
  3.11, built from the Apache-licensed RISC OS sources), or an image of a RISC OS 3 ROM from a machine or licence you own.
  Do not use ROM dumps of unknown origin.
- Risc PC and A7000: RISC OS 5 (Apache 2.0) from [RISC OS Open](https://www.riscosopen.org/content/downloads/riscpc):
  the IOMD ROM image and the HardDisc4 disc. Check the published MD5 sums.

## Atari 8-bit, ZX Spectrum and VIC-20

- Atari: Altirra contains replacement OS and BASIC firmware, so no Atari ROMs are needed. Use original ROMs only if you
  own them.
- ZX Spectrum: emulators such as Fuse include the Sinclair ROMs, which Amstrad allows to be redistributed with
  emulators. The tool installer downloads Fuse from the project's own release, ROMs included;
  ClassicStudio never ships or copies them.
- VIC-20: VICE includes the ROMs `xvic` uses.
- PET, Plus/4 and C16: VICE includes the ROMs `xpet` and `xplus4` use.
- Oric: you install Oricutron (with the ROMs its distribution carries) yourself.
- BBC Micro: the B-em release carries the Acorn ROMs, so the tool installer downloads it only when you ask (`-Components b-em` or `-All`).
- Amstrad CPC: the Caprice32 release the tool installer downloads carries the Amstrad CPC ROMs.
- TRS-80 Model 4 / 4P: trs80gp has the ROMs and DOS disks built in, so the tool installer downloads it only when you ask
  (`-Components trs80gp` or `-All`). The disks ClassicStudio builds contain no ROM or DOS code.

## Osborne 1

The tool installer downloads MAME, which carries no ROMs. You need, from a machine or licence of your own:

- `osborne1.zip` with the boot ROM and character ROM that your MAME version names (`mame -listroms osborne1`), in the
  folder set as **MAME ROMs** (`MAME_ROMS`), or in MAME's `roms` folder;
- an Osborne CP/M 2.2 system disk image (`.imd` or raw sectors), set as **Osborne 1 system disk**
  (`OSBORNE_SYSTEM_DISK`). Its three system tracks are copied onto the disks you build so that they boot; such an image
  contains CP/M from your disk, so keep it to yourself.

ClassicStudio downloads and ships neither.

## Atari ST and STE

Hatari's Windows build includes [EmuTOS](https://emutos.sourceforge.io/), a free replacement for TOS, so no Atari ROM is
needed. To test on original TOS, dump the ROM of a machine you own and set **Atari ST TOS image** to it. ClassicStudio
never downloads or ships a TOS ROM.

## MSX

openMSX includes C-BIOS, a free replacement for the MSX BIOS, which runs the cartridge builds; no ROMs are needed. C-BIOS
has no disk ROM or BASIC. Disk programs need an openMSX machine with firmware you own (`OPENMSX_MACHINE`) and your own
`MSXDOS.SYS` and `COMMAND.COM` (`MSXDOS_FILES`). ClassicStudio downloads and ships none of these.

## Exidy Sorcerer

MAME needs the Sorcerer's ROMs, which ClassicStudio and its installer neither ship nor download: dump them from a
Sorcerer you own, or use copies you are otherwise entitled to use. MAME's `sorcerer` set is `exmo1-1.1e` and
`exmo1-2.2e` (Power-on Monitor 1.0), `exchr-1.20d` (character generator) and `bruce.15b` (a video PROM). Put them in
the `roms` folder of MAME as `sorcerer.zip` or a `sorcerer` folder.

## Apple II and Macintosh

Dump the ROM from hardware you own. A real Apple II, IIe or Macintosh holds its ROM in chips or SIMMs that a ROM
reader or a dump utility running on the machine can copy to a file. Use media you are licensed or otherwise
entitled to use. Store the dump in your own folder.

- Apple II: AppleWin uses the ROM it was built with; to run your own dump, replace the matching ROM through AppleWin's
  configuration. ProDOS 2.4.x disk images (the free system software the build workflow uses as a template) are
  published at [prodos8.com](https://prodos8.com/); place the `ProDOS_2_4_3.po` image in the AppleWin folder.
- Macintosh: set **Mac ROMs and disk images** to the folder with your ROM dump and System disk images, and choose the
  ROM that matches the emulator profile (Mini vMac for 68k compact Macs, Basilisk II for colour profiles).
  Mini vMac variations for a Mac SE or Plus come from the
  [Mini vMac variation service](https://www.gryphel.com/c/minivmac/var_serv.html); the installer script installs
  the stock Mac II build only. Basilisk II Windows builds are listed on the
  [E-Maculation downloads page](https://www.emaculation.com/doku.php/downloads).

## MS-DOS and PC hardware profiles

DOSBox-X needs no ROM. PCem also needs a bootable DOS floppy image you own; see
[Run in PCem](platforms/dos-pc.md#run-in-pcem). PCem emulates real PC hardware and needs the ROM set of the machine you pick, in its `roms`
folder (the installer creates it and registers it as **PCem ROMs**). Obtain those ROMs from hardware you own or from a
source you are licensed to use. Boot media (MS-DOS, drivers such as a mouse driver) must also be your own.

## CP/M 3 on the Commodore 128

Use a CP/M 3 `.d71` system disk you own and select its folder under **CP/M 3 system disk folder**.

## Nintendo NES

The console has no firmware, so Mesen needs no ROM files and ClassicStudio downloads none. The programs you build are
your own cartridge images. Do not add commercial cartridge images to a project or to the repository.

## Sega Master System and Game Gear

Mesen runs the cartridge images without a BIOS, so ClassicStudio needs and downloads no ROM files. The programs you
build are your own cartridge images. Do not add commercial cartridge images to a project or to the repository.

## Atari Lynx

The Handy core starts the cartridges ClassicStudio builds without the console's boot ROM, so no ROM file is needed and
none is downloaded. The log then says that `lynxboot.img` is missing; that is expected. The boot ROM is copyrighted: if
you own a dump of your own console's, you may put it into RetroArch's `system` folder yourself. Do not add it, or
commercial cartridge images, to a project or to the repository.

## Sega Mega Drive

The programs run without console firmware, so BlastEm needs no ROM files and ClassicStudio downloads none. The builds
are your own cartridge images. Do not add commercial cartridge images to a project or to the repository.
