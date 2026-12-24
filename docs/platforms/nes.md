# Nintendo NES

ClassicStudio builds games in C for the Nintendo Entertainment System and Famicom with cc65 and its own start-up code,
makes an iNES (NES 2.0) cartridge image and runs it in Mesen. No ROMs or firmware are needed: the console has no
operating system.

## Profiles and cartridge

| Profile | Console | CPU |
|---|---|---|
| `nes-ntsc` | NES / Famicom (NTSC, 60 Hz) | 2A03, 1.79 MHz |
| `nes-pal` | NES (PAL, 50 Hz) | 2A07, 1.66 MHz |

Every program is one board: **mapper 1 (MMC1, SNROM)** with 32 KB PRG-ROM, 8 KB CHR-RAM and 8 KB PRG-RAM. The PRG-ROM
is a single fixed 32 KB bank; **there is no bank switching**, so a program that does not fit is rejected by the linker.
The art is copied into CHR-RAM when the program starts.

## Install the toolchain and emulator

- cc65: the [tool installer](../installing-tools.md) component `cc65`, or set `CC65_HOME`. The builds were checked with
  cc65 2.19; the installer downloads the current snapshot, which may behave differently.
- Mesen 2: the tool installer component `mesen`, set `MESEN` to `Mesen.exe`, or set it under
  **Tool options > Nintendo NES**. On its first start Mesen asks its own setup questions; answer them yourself once, and
  map the keyboard or a gamepad to controller 1 there.

## Make and run a game

1. **File > New**, choose **Nintendo NES**, NTSC or PAL, and a template.
2. Edit the sources and assets.
3. **Build & Run**. The build writes `build/<name>.nes`, a map file and `build/eprom/`, and starts Mesen.

## Templates

A text screen program and the graphics editions of 14 games:

| Game | Controller | Measured speed |
|---|---|---|
| Cellar Chase | Pad steers, Start pauses, Select restarts | 30 pictures a second |
| Starfall Guard | Pad moves, A fires | about 23 |
| Ember Ledges | Pad walks, A jumps | 30 |
| Canyon Strike | Pad flies, A fires | about 17 |
| Torchlight Crypt | Pad walks, A swings the sword | 30 |
| Comet Courier | Pad runs, A jumps, B fires | about 30 |
| Depot Shift | Pad moves, B undoes, Select resets, Start next level | 60 |
| Flip Fields | Start plays, pad moves, A places, B hints, Select menu | 60 |
| Twenty-One Table | Left/Right bet, A deals, B hits, Down stands, Right doubles | 60 |
| Lucky Reels | Up or B bet, A spins, Left/Down/Right hold, Start pay table | 60 |
| Bellroot Caravan | Pad walks, A acts, B skill, Start tonic, Select+A back or flee, Select+B next hero | turn based |
| Floodplain Signals | Pad moves, A selects, moves and attacks, B ends the turn | turn based |
| Kiln Circuit | Pad moves, A hits, B kicks, Down blocks, Up special, Select mode, Start difficulty | real time |
| Glass Archive | Pad moves, A waits | turn based |

The speed is the number of game steps a second, counted in Mesen. The action games advance once per picture drawn, so
where the figure is below 60 they **play slower than on the other platforms**. Turn-based and fighting games were not
timed. Flip Fields offers only the game against the medium computer player, because the controller has no number keys.

Not offered, with the reason:

- Harbor, Watershed, Touchline, HCM, Metro Planner, Mars Conquest: they are played with letter commands, a mouse or a
  large amount of memory.
- Vector Arena and Lantern Reach draw wireframes; Thistle Raid scrolls diagonally and fills by the pixel; Sunset Circuit
  fills the road by the pixel; Orbit Pinball needs a tall scrolling table and 32-bit physics. The tile hardware and the
  CPU do not carry these as they are written.
- Crypt Delve, Pong Duel and the Switchboard puzzle have no tile and sprite art; they would need a NES presentation that
  has not been made.
- Spreadsheet, word processor and trackers need a keyboard.

## Graphics

The games use 32 x 24 cells of the 32 x 30 picture, centred. Background tiles and hardware sprites are 8 x 8 and live in
CHR-RAM. The colours are in `assets/data/nes.cmdata`, edited in the **Data** editor:

- table `colours`: which of the console's 64 colour numbers each of the 16 logical colours of the art is;
- table `palettes`: four rows of three logical colours. Black is the fourth colour of every palette.

Each tile takes all its colours from one palette. The build writes `src/nes_palette.h`, and saving a picture that needs
colours from two palettes in one tile is reported. The same four palettes serve background and sprites. The console
shows at most eight sprites on a line; the runtime rotates their order so that they flicker instead of vanishing.

## Editors

| Editor | NES use |
|---|---|
| Sprites | 8 x 8 and 16 x 16 pictures in three colours and clear; the export is CHR data (two bit planes) and the logical colour of each value. |
| Tiles | 8 x 8 pattern tiles, exported the same way, with the map. |
| Data | The colours and palettes (`nes.cmdata`) and the games' data tables. |
| Sound | The game tunes and effects. The tune plays on pulse 1, effects on pulse 2, hits on the noise channel. |

Level, rules, tests and the other game editors work as on the other platforms. There is no Palette tab (the colours are
in the Data editor), no form designer and no flow diagram.

## EPROM export

`build/eprom/` holds `prg.bin` (32768 bytes, without the iNES header) for a 27C256-type EPROM,
`programming-manifest.json` with checksum and SHA-256, and `burn-sheet.txt`. CHR is RAM, so there is no CHR chip.
Cartridge boards do not use the 27C256 pinout for PRG-ROM: an adapter or rewiring is needed, and ClassicStudio gives no
pin numbers. **This export has not been programmed or tried on hardware.** ClassicStudio does not program chips.

## Writing your own program

`retro_gfx.h` is the portable graphics and input library; the controller arrives as the key characters listed above
(A sends a space, B `e`, Start `p`, Select `r`, the pad `w a s d`). Define `RETRO_NES_KEY_A`, `_B`, `_START`,
`_SELECT`, `_UP`, `_DOWN`, `_LEFT`, `_RIGHT` or `_STOP` at the top of `retro_gfx_nes.c` to change them.
`retro_nes.h` declares the hardware registers and `nes_pad()`.

The C stack is 768 bytes and static data lives in the 8 KB cartridge RAM. The games are compiled with
`#pragma static-locals (on)`, which is much faster but does not allow recursion; Flip Fields keeps its locals on the
stack for that reason.

## Serial link

The NES has no serial port, so the RetroTerm agent and serial debugging do not apply.

## What has been tried

The 14 games and the text program were built with cc65 2.19 for NTSC and run in Mesen 2.1.1. Their screens were looked
at and scripted controller input reached them; tune and effect writes to the sound chip were observed. The PAL text
program was built, not run.

Not tried: playing the games through, sound by ear, a physical gamepad, PAL on screen, and real NES or Famicom
hardware.

![Cellar Chase on the NES](../images/platforms/nes-cellar-chase.png)

![Kiln Circuit on the NES](../images/platforms/nes-kiln-circuit.png)

See also the [first cartridge tutorial](../../tutorial/guides/nes-first-cartridge.md).
