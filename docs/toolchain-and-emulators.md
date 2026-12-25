# Toolchains and emulators

The compiler and run environment follow the project's platform and hardware profile. Use
[Installing tools](installing-tools.md) for path configuration and choose the matching guide below
for the artifacts, run commands, media and profile-specific caveats.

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

## Build and launch

A completed build produces an application or disk artifact in the project workspace. The runner
configures the selected emulator for that artifact. Some guest environments require you to
start the program from their command prompt. Follow the platform guide before comparing display,
sound or input behaviour with a different emulator or a physical machine.

If a run fails, check **Output** for compiler diagnostics and the launch command. Check
the profile, tool directory and any [required guest media](./roms-and-media.md).
See [Development and validation](development.md) for test scopes and
the [compatibility matrix](compatibility-matrix.md) for recorded evidence.
