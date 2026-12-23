# Apple II

ClassicStudio uses cc65 for the Apple II and runs disk images in AppleWin. The wizard includes Apple II family
display profiles and the enhanced Apple IIe 128 KB + Language Card profile for larger graphical games.

## Install the toolchain and emulator

Start with [Installing tools](../installing-tools.md) for the shared installer and tool-directory lookup.
See [ROMs, system disks and licensed media](../roms-and-media.md#apple-ii-and-macintosh) for the media this target uses.

- Install [cc65](https://cc65.github.io/) and [AppleWin](https://github.com/AppleWin/AppleWin/releases)
  and set `APPLEWIN` to `AppleWin.exe`, or use `.local-tools/applewin`.
- Install the [AppleCommander](https://github.com/AppleCommander/AppleCommander/releases) command-line tool. Set
  `APPLECOMMANDER` to the path to `ac.exe`, or put that executable in `.local-tools/applecommander`.
- For the integrated Build & Run workflow, place your `ProDOS_2_4_3.po` template (available separately with AppleWin)
  in the configured AppleWin folder or the checkout's `.local-tools/applewin` folder.

`CC65_HOME` points to the folder containing `bin\cl65.exe`. The checkout fallback is `.local-tools/cc65`.

## Project kinds and templates

Choose **Text application** for a console starter or **Hi-Res game** for a small graphical example.
The latter draws a moving box and shows how to address Hi-Res memory from C.
The Apple II applications use text interfaces and the IDE has no Apple II form designer.
The **Spreadsheet** uses cursor keys and VisiCalc-style `/` commands. Enter `=` for a formula,
`/S` to save and `/L` to load. The grid holds 8 × 16 cells, with a 512-byte text pool.

The **Word processor** uses 80-column MouseText on the enhanced IIe, IIc or IIgs. Esc opens its menu
bar. Use the arrow keys to select a menu item and Return to run it. Open-Apple+S saves, Open-Apple+O
opens, Open-Apple+N creates a document, and Open-Apple+B/I/U change styles. The document capacity is
6,000 characters. Larger grids or documents leave too little heap for the 1 KB buffer required by
ProDOS file opens.

## Build and run

1. Choose the hardware profile and template. Use the enhanced 128 KB profile for the larger graphical editions.
2. Check cc65, AppleCommander and AppleWin in **Tools > Options**, and place the bootable ProDOS template
   alongside the configured AppleWin executable.
3. Use **Build & Run**. The IDE compiles a binary, copies the bootable template, populates the project's
   `.po` image and starts AppleWin. Use the image from the project build directory for the run.
4. Keep `GAME.LCX` on the disk beside a game that uses the enhanced profile's Language Card build.
   The game loads that file when it starts.

The generated disk carries the program and its companion files. ProDOS runs the generated BASIC
startup file to start the application. The build makes a fresh disk from the template, so keep a copy
of a modified disk before rebuilding if it contains files that you want to retain. Follow the
[save and open procedure](../platforms-and-examples.md#save-and-open-are-tested) to test its file I/O.
Recorded AppleWin checks passed for the IIe spreadsheet and word processor, including a restart check.

## Graphics, sound and input

Hi-Res uses a 280 × 192 display with artifact colours. The game backend draws software sprites. The
six-colour Hi-Res palette and pixel grouping affect how art looks, so check the output in the profile you plan to use.
Game input defaults to the keyboard. Use the Config editor where a game exposes additional device bindings.
The portable sound backend uses the Apple II speaker for effects.

## Game availability

| Profile | Example templates and limits |
|---|---|
| Standard Hi-Res build layout | Depot Shift, Breakwater Ledger, Touchline Cup, Cellar Chase, Starfall Guard and Ember Ledges |
| Enhanced 128 KB + Language Card | Adds graphical Watershed Councils, Canyon Strike, Torchlight Crypt, Comet Courier, Vector Arena, Crypt Delve, Pong Duel and the graphical RPG, tactics, fighting and stealth examples |
| Text variants | HCM is text-only. Bellroot Caravan and Floodplain Signals have text templates on the smaller profiles |
| Excluded graphical templates | Sunset Circuit, Orbit Pinball and Metro Planner exceed the implemented memory layouts |

Most 64 KB graphical builds have roughly 21 KB for the program above the Hi-Res page. The enhanced
build moves selected code and tables to the Language Card. The larger preview and runtime profile
still has a limited main-memory program area. Choose the exact hardware profile before using a
screenshot or another game's build size as a guide.

See the [captured game runs](../overview-parts/apple2.md) and the [game manuals and screenshots](../games-overview.md).

![Spreadsheet on the Apple IIe after a restart](../images/apps/selftest/spreadsheet-apple2-restart.png)

## Debugging and known gaps

Check the build output for cc65 segment overflow, then use AppleWin's debugger to inspect load addresses
and screen writes. Check the generated disk in AppleCommander if the program fails at launch.
An absent `GAME.LCX` is a packaging problem on builds that require it. Use the IDE's host game Tests
pane for reproducible logic checks. Recorded Hi-Res runs show sprite flicker in some examples,
especially on the 64 KB profiles. See the [rendering improvement notes](../improvement-manual.md).

## Enhanced 128 KB linker and runtime

The 64 KB link (`--start-addr 0x4000`, HIMEM `$9600`) leaves about 21 KB. The profile builds with the cc65 `apple2enh` target
(65C02 library, smaller) and a custom linker config `apple2enh-128k.cfg` (derived from the cc65 `apple2enh.cfg`) that adds a
segment `LCX` in its own output file `%O.lcx` at `$D400`, size `$0C00`. `SourceBuildPlan` writes the config, compiles with
`-DRETRO_A2_LCX=1` and puts the file on the disk as `GAME.LCX` (`AppleCommanderTool.CreateBinaryStep`, `-p ... bin 0x4000`).
`retro_gfx_apple2.c` places the cold graphics code (`cls7` to `define_tile`) and tables (recipe, rank, c0tab, font) in `LCX`
with `#pragma code-name/rodata-name`. At start `retro_gfx_open` reads `GAME.LCX` with raw ProDOS MLI calls (a 7-byte stub at
`$0300`; OPEN, READ, CLOSE, plus GET_PREFIX/ON_LINE/SET_PREFIX when no prefix is set; MLI buffers reuse Hi-Res page 1 before
it is shown) and copies it to Language Card bank 2 (`$C083` twice to write, `$C080` to read RAM). Only `$D400-$DFFF` of bank 2
is free under ProDOS 8, hence the 3072-byte limit (image is about 2.6 KB). cc65 stdio was not used: it costs about 2 KB.
ProDOS file names are at most 15 characters and start with a letter (`SourceBuildPlan` truncates). Code cannot run from
auxiliary memory, so `retro_aux.h` (shipped into 128K graphical projects) only offers a data API for the 64 KB auxiliary
bank: `retro_aux_present()` (atomic RAMWRT probe, the cc65 `a2e_auxmem_emd` driver does not probe), `retro_aux_open()`,
`retro_aux_write/read` (190 pages of 256 bytes) for large spreadsheet grids or word-processor buffers. Games may define
`RETRO_GFX_LINE_CACHE` (Crypt and Canyon do) so unchanged HUD lines are not redrawn, which removes sprite flicker caused by
`retro_gfx_text` lifting software sprites. Tests: `Apple128kTests` (profile, Fits, launch args, linker config, link tests
that skip without cc65). See the [third-party notices](../../THIRD-PARTY-NOTICES.md). Tests: the host harness plays each engine (`GameHostTests`), `LiveGameBuildTests`
(env `CMS_LIVE_GAMES`) builds a workspace through `SourceBuildPlan` and writes the runner's launch command, and
`CMS_EXPORT_GAME_SOURCES` writes the sources for manual cross-compiler checks.
