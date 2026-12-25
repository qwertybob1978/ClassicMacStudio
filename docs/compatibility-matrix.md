# Compatibility matrix

The entries summarize the scope of the repository's recorded evidence. See each platform guide
for profile requirements, build and launch steps and limitations.

| Platform | Recorded evidence | Open checks |
|---|---|---|
| [Macintosh](platforms/macintosh.md#compatibility-evidence) | Mini vMac 68k runs, generic Basilisk II colour smoke apps | Exact-model colour hardware, additional candidate models and PowerPC |
| [MS-DOS / PC](platforms/dos-pc.md) | DOSBox-X VGA and Hercules examples, VGA spreadsheet restart | PCem hardware and per-adapter coverage varies by profile |
| [Amiga](platforms/amiga.md#debugging-and-compatibility-gaps) | WinUAE A1200 graphical games and app restart checks, A500+ spreadsheet | Kickstart 1.3 spreadsheet and wider physical hardware coverage |
| [Commodore 64 / 128](platforms/commodore-64.md) | VICE C64 games and app self-tests, native C128 form captures | C128 application self-tests under the native bank limit |
| [Commodore 64 Ultimate](platforms/commodore-64.md#commodore-64-ultimate) | VICE REU and cartridge checks and REST test-server checks | Physical Ultimate deployment, turbo timing and memory limits |
| [Apple II](platforms/apple-ii.md) | AppleWin graphical runs and Apple IIe application restart checks | Rendering and input across additional physical configurations |
| [CP/M on the C128](platforms/commodore-64.md#commodore-128-z80-console) | Z88DK builds and host game and application checks | Guest application save and restart results |
| [Atari 8-bit](platforms/atari-8bit.md) | Text program built with cc65 and seen on screen in Altirra 4.40 (800XL PAL and 800 NTSC, replacement OS) | Real hardware and replicas, original Atari OS, key input |
| [ZX Spectrum](platforms/zx-spectrum.md) | TAP file built with Z88DK and seen on screen in Fuse 1.10.2 (48K and 128K machines) | Real hardware and replicas, key input |
| [Commodore VIC-20](platforms/vic-20.md) | Text program built with cc65 and seen on screen in VICE xvic unexpanded, +3 KB, +8 KB and +32 KB | Real hardware and replicas, NTSC, key input, D64 loading |
| [Atari ST and STE](platforms/atari-st.md) | All templates built for four profiles; a selection seen in Hatari 2.6.1 with EmuTOS (both monitors, ST and STE), ST and MSA images booted | Original TOS, real hardware and replicas, physical keyboard and mouse, sound by ear, floppy writing |
| [Acorn Archimedes](platforms/archimedes.md) | Text, Wimp and several games built with GCCSDK APCS-26 and seen on screen in ArcEm with the ArcLibre ROM (ARM2) | Acorn RISC OS 3, ARM3, 1 MB, mouse, sound, file save, real hardware and disks |
| [Acorn Risc PC / A7000](platforms/archimedes.md) | Text, Wimp, spreadsheet, word processor and Depot Shift seen on screen in RPCEmu with RISC OS 5.30 (Risc PC 610) | StrongARM, A7000, keyboard input, sound, file save, real hardware |
| [MSX1 / MSX2](platforms/msx.md) | Cartridge ROMs built with Z88DK and seen on screen in openMSX 22.0 with C-BIOS; MSX2 disk programs run by loading the .com with the debugger | Booting the disk under MSX-DOS, file saving, sound by ear, real hardware |
| [Nintendo NES](platforms/nes.md) | 14 games and the text program built with cc65 2.19 (NTSC) and seen in Mesen 2.1.1 with scripted input; PAL text program built | PAL on screen, physical gamepad, playing through, sound by ear, EPROM and real hardware; action games run below 60 steps a second |
| [Sega Master System and Game Gear](platforms/sega.md) | 14 (Master System) and 8 (Game Gear) games and the text program built with Z88DK and seen in Mesen 2.1.1 with scripted input | PAL on screen, physical gamepad, playing through, sound by ear, EPROM and real hardware; action games run slowly |
| [Atari Lynx](platforms/lynx.md) | 10 games and the text program built with cc65 2.19 and seen in the Handy core (RetroArch 1.22.2) without a boot ROM, with scripted button input; audio output non-silent | Playing through, sound by ear, a physical gamepad, the .lyx file on a flash cartridge and real hardware; action games redraw only a few times a second |
| [Sega Mega Drive](platforms/megadrive.md) | 17 games and the text program built with SGDK 2.11 (NTSC) and seen in BlastEm 1.0.0 with scripted input; PAL text program seen | PAL games on screen, physical gamepad, playing through, sound by ear, speed, flash cartridges and real hardware |
| [Commodore PET](platforms/commodore-pet.md) | Builds of every offered template; text program and Depot Shift seen in VICE xpet (4032) | Keyboard play, 8032 on screen, D64 loading, hardware |
| [Commodore Plus/4 and C16](platforms/commodore-plus4.md) | Builds of every offered template; Breakwater Ledger and spreadsheet (Plus/4) and Flip Fields (C16) seen in VICE xplus4 | Keyboard play, file save, D64 loading, hardware |
| [Oric Atmos and Telestrat](platforms/oric.md) | TAP builds of every offered template | Nothing has been run; hardware |
| [BBC Micro and Master 128](platforms/bbc-micro.md) | SSD builds of every offered template; Breakwater Ledger and Depot Shift seen in B-em (Model B) | Master 128, keyboard play, file save, hardware, physical disks |
| [Amstrad CPC](platforms/amstrad-cpc.md) | DSK builds of every offered template; games on CPC464 and 6128 and the spreadsheet with save/load self-test seen in Caprice32 | Keyboard play, hardware |
| [TRS-80 Model 4 and 4P](platforms/trs-80.md) | Self-booting disk and /CMD builds of every offered template; in trs80gp 2.5.9 boot on 4 and 4P, the first screen of all 13 games, typing and formulas in the spreadsheet, its save/load self-test | Playing the games through, sound by ear, hardware, physical disk writing |
| [Exidy Sorcerer](platforms/exidy-sorcerer.md) | Every offered template built for 48 and 32 KB; all 48 KB builds seen in MAME 0.289; cassette WAV load with `LOG`; spreadsheet cassette save and load | Playing to the endings, real hardware, disk systems, serial Agent |
| [Osborne 1](platforms/osborne-1.md) | Builds of every offered template; their screens seen in the CP/M emulator iz-cpm, not an Osborne; disk images read by Greaseweazle and MAME floptool | Boot in MAME or on hardware, console codes on the Osborne BIOS, keyboard, physical disks |
| [Game Boy and Game Boy Color](platforms/gameboy.md) | Starter and six games built with GBDK-2020 and for both models and seen on screen in SameBoy 1.0.5 (DMG and CGB), with save RAM kept across restarts | Sound by ear, real hardware, flash cartridges, EPROM burning |

## Evidence required per profile

For each retained profile, record:

1. Exact compiler, linker, resource compiler, versions, and reproducible Windows-triggered build command.
2. The resulting application/package or emulator-readable disk artifact and its checksum.
3. Emulator version, host OS, selected machine model, configuration, and legally sourced system software used.
4. A confirmed guest boot and visible application launch, with date and human-observed or otherwise trustworthy evidence.
5. Display dimensions/mode, any warnings or exclusions, and steps to reproduce.

Record build completion, process start, guest boot and application launch separately. See the
[game screenshot overview](./games-overview.md) for captured runs and the
[documentation review](./documentation-review.md) for unresolved evidence.
