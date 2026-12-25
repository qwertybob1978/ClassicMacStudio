# Third-party notices

The ribbon's play, clipboard-check, stop, puzzle, and shape vector paths are
adapted from [Pictogrammers Material Design Icons](https://github.com/Templarian/MaterialDesign).
The icon collection is distributed under Apache License 2.0; a copy is at
[LICENSES/Apache-2.0.txt](LICENSES/Apache-2.0.txt).

The Amiga, Macintosh, Atari ST and Acorn LVGL programs are built from the same copy. The DOS platform runtime (`platforms/dos/runtime`) bundles [LVGL](https://github.com/lvgl/lvgl)
v8.3 under the MIT license (`platforms/dos/runtime/third_party/lvgl-v8.3/LICENCE.txt`). It builds against
[FreeRTOS-Kernel](https://github.com/FreeRTOS/FreeRTOS-Kernel) (MIT, cloned locally, not
redistributed here) with the [Open Watcom](https://github.com/open-watcom/open-watcom-v2) compiler
(Sybase Open Watcom Public License, installed separately) and runs in
[DOSBox-X](https://dosbox-x.com/) (GPL-2.0, installed separately). The designer, generator and
preview code were merged from the owner's x86Studio project (GPLv3).

Icon paths added for the widget toolbars come from Pictogrammers Material Design Icons 7.4.47
(see `LICENSES/PictogrammersFreeLicense.txt`).

## Docking workspace

- [AvalonDock](https://github.com/Dirkster99/AvalonDock) (`Dirkster.AvalonDock` 4.72.1 and `Dirkster.AvalonDock.Themes.VS2013`,
  NuGet) — Microsoft Public License (Ms-PL; permissive, binary redistribution allowed with the license text). Used for the main window's docking
  panels and layout save/load. Restored from NuGet; not copied into this repository.

## Retro toolchains (installed locally, not distributed)

- cc65 — zlib license, https://cc65.github.io
- Z88DK — Clarified Artistic License, https://github.com/z88dk/z88dk
- VICE — GPLv2+, https://vice-emu.sourceforge.io
- Altirra — GPLv2+, https://www.virtualdub.org/altirra.html (its built-in replacement OS is used; no Atari ROMs)
- Hatari — GPLv2+, https://www.hatari-emu.org (its Windows build includes EmuTOS, GPLv2+, https://emutos.sourceforge.io; no Atari TOS ROM)
- m68k-atari-mintelf GCC and binutils (GPLv3+), MiNTLib (LGPL and BSD-style parts), GEMlib and fdlibm, built by Thorsten Otto, https://tho-otto.m68k.eu/crossmint.php
- Fuse — GPLv2+, https://fuse-emulator.sourceforge.net (downloaded by the installer from the project's own SourceForge release, never included here; the package carries the Spectrum ROMs under Amstrad's permission)
- ArcEm — GPLv2+, https://arcem.sourceforge.net
- RPCEmu — GPLv2, https://www.marutan.net/rpcemu/
- GCCSDK APCS-26 compiler and drlink — GPL, https://github.com/acorn-playground/gcc-apcs26 (built and installed by the user; no library of it is linked into programs)
- ArcLibre and RISC OS 5 — Apache 2.0, https://github.com/acorn-playground/arclibre and https://www.riscosopen.org (installed by the user; never bundled)
- openMSX — GPLv2, https://openmsx.org, with C-BIOS (BSD-style licence, https://cbios.sourceforge.net); downloaded by the installer from the official GitHub release, never included here
- GBDK-2020 4.6.0 — a mix of licences listed in its `licenses` folder (GPLv2 with linking exception for the SDCC libraries), https://github.com/gbdk-2020/gbdk-2020; downloaded by the installer from the official GitHub release, never included here
- SameBoy — Expat (MIT) licence, https://github.com/LIJI32/SameBoy (with its own open-source boot ROMs); downloaded by the installer from the official GitHub release, never included here
- AppleCommander — GPLv2, https://applecommander.sourceforge.net
- AppleWin — GPLv2+, https://github.com/AppleWin/AppleWin (ProDOS 2.4.3 disk image shipped with it)
- amiga-gcc (GCC, binutils, vbcc, vasm, vlink, libnix, NDK) — see https://github.com/erique/amiga-gcc for each component's license
- Amiga ROMs, Workbench and WinUAE come from the owner's own Cloanto Amiga Forever licence and are never copied into this repository.
- PCem — GPLv2, https://pcem-emulator.co.uk (used as the authoritative list of x86 graphics adapters: card names and configuration ids in `PcemVideoCards.Data.cs` come from its video card table; ROMs stay in the git-ignored `.local-tools/pcem/roms`).

## petwin (Commodore 64 / 128 windowing toolkit)

`platforms/c64/petwin` is original code for this project; no third-party source was copied. It was designed from published ideas of text-mode toolkits (Contiki CTK, Turbo Vision, newt, cc65 conio) and the concepts described in the C64 OS article on text rendering (http://services.c64os.com/post/textrendering; C64 OS is commercial, closed source: only the published concepts were used, no code, text or assets). The designer's PETSCII-style glyphs are drawn in code (lines, blocks, shades) and use the system monospaced font for letters; no Commodore character ROM or font data is included. The VIC-II colour values in the preview are a commonly published measured palette.
## Music examples

The example MOD and MIDI files under `src/ClassicMacIde.Core/Sound/Examples/` are third-party works with their own terms
(CityXen free-use-with-credit, Public Domain, CC0). Titles, authors, sources and licences: [MUSIC-EXAMPLES-LICENSES.md](MUSIC-EXAMPLES-LICENSES.md).

## Sound tracker references (facts only, no code copied)

GoatTracker (GPL), SID-Wizard (GPL), Furnace (GPL), DefleMask, MilkyTracker/ProTracker/FastTracker format documentation, reSID (GPL),
PCem (GPLv2; sound card names and OPL 4-op/rate facts read from its sources), DOSBox dbopl (GPL) and the PSID file specification were
consulted for documented formats and chip behaviour only. See the sound-chip reference notes (kept out of the repository).

## PicoMEM (interface facts only, no code copied)

The [ISA-PicoMEM](https://github.com/FreddyVRetro/ISA-PicoMEM) firmware and BIOS by Freddy Vetele (GPL-2.0-or-later) were read
for the card's port protocol, command numbers, BIOS functions and shared memory layout. The DOS extended PC package
(`platforms/dos/runtime/extended`) is original code. No PicoMEM firmware, driver or BIOS file is included in this repository.

## HCM · Where in the Museum is my Home Computer?

HCM is an independent game and a homage to the HomeComputerMuseum in Helmond. The English collection
pages supplied exhibit facts and photo references for reduced pixel artwork. The museum's header
mark is the source of the stripe motif on the title screen. The museum's marks and source photos
remain credited to their respective owners. See the [museum website](https://www.homecomputermuseum.nl/en/#intro)
and the [HCM sources note](docs/games/types/adventure/investigation/SOURCES.md).

## Rules, Scene, Track and Charset editors

Original code. Only open concepts and formats were used, no third-party source: Sokoban rules and push-state search, the
sliding-tile (15-puzzle) solvability parity rule, point-and-click adventure hotspot and inventory structure, the widely
published segment-based pseudo-3D road projection idea, and the 8x8 character cell layouts of the Commodore 64 (hires and
multicolour), Apple II hi-res shapes and the Amiga.
The MIDI and MOD importers (`SoundImport.cs`) were written from the published Standard MIDI Files specification (MIDI
Manufacturers Association) and the ProTracker/MOD format descriptions only; no GPL tracker or converter code (for example
MilkyTracker, libmodplug, midi2mod or similar) was copied. The built-in test tune is original to this project.

## gfxwin (Commodore 64 / 128 graphical windowing toolkit)

`platforms/c64/gfxwin` is original code for this project (MIT); no third-party source was copied. The window, widget, focus ring and clip-rectangle repaint design are the common concepts of GUI toolkits and of the GEOS look. VIC-II, CIA, SID POT and VDC register use follows the published hardware documentation. The bitmap font uses the classic public-domain 5 x 7 dot-matrix glyph shapes, keyed in again for this project; the icons are original ASCII art.

## Apple IIe enhanced 128 KB profile

Original code. Written from public documentation only, no third-party source copied: the cc65 documentation (linker configuration, segments, `apple2enh` target, extended memory drivers; zlib licence) and the stock `cfg/apple2enh.cfg` as the structural basis of `apple2enh-128k.cfg`; the ProDOS 8 Technical Reference (MLI call codes and parameter lists, memory map, language card soft switches `$C080-$C08B`); the Apple IIe auxiliary memory soft switches (RAMRD/RAMWRT, `$C002-$C005`); AppleWin (GPL) used only as the emulator to run the result.

## Sega Mega Drive: SGDK and Java

ClassicStudio includes no part of [SGDK](https://github.com/Stephane-D/SGDK) (MIT licence, Copyright (c) Stephane
Dallongeville) or of Java. The tool installer or the user downloads them. A build compiles SGDK's `src/boot` files from
that installation; the ROM of an SGDK program contains code of SGDK's `libmd.a` (MIT: keep SGDK's copyright and licence
notice when you distribute it) and may contain parts of GCC's `libgcc` (GPL with the GCC Runtime Library Exception). The
template program, its figure and its tune are original to this project. The Java runtime (Eclipse Temurin, GPL v2 with
the Classpath Exception) only runs `rescomp`.

## Help viewer

- **Mermaid** (MIT licence, Knut Sveidqvist and contributors), bundled as `src/ClassicMacIde.App/Assets/mermaid.min.js` to draw diagrams in the help; licence text in `src/ClassicMacIde.App/Assets/MERMAID-LICENSE.txt`.
- **Markdig** (BSD 2-Clause, Alexandre Mutel) converts the help Markdown to HTML.
- **Microsoft Edge WebView2** SDK (Microsoft software licence) hosts the help page; the WebView2 runtime ships with Windows 11 and Microsoft Edge.
