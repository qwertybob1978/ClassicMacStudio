# Atari Lynx

ClassicStudio builds games in C for the Atari Lynx with cc65 into an `.lnx` cartridge image and runs it in Handy, the
libretro core inside RetroArch. No boot ROM is needed.

## Profile and cartridge

One profile, `lynx`: 65SC02 at 4 MHz, 64 KB RAM, a 160 x 102 LCD showing 16 of 4096 colours, the Suzy sprite engine and
four Mikey sound channels. A program loads from the cartridge into RAM. The `.lnx` header cc65 writes describes a
256 KB cartridge (blocks of 1024 bytes); there is no bank switching and no save memory is used.

## Install the toolchain and emulator

- cc65: the [tool installer](../installing-tools.md) component `cc65`, or set `CC65_HOME`. The builds were checked with
  cc65 2.19; the installer downloads the current snapshot, which may behave differently.
- RetroArch 1.22.2 with the Handy core: the tool installer component `retroarch` (two archives, about 430 MB, of which
  the program and one core are kept), or set `RETROARCH` to `retroarch.exe`, or set the folder under
  **Tool options > Atari Lynx**. The core is expected at `cores\handy_libretro.dll` beside the program.

## Make and run a game

1. **File > New**, choose **Atari Lynx** and a template.
2. Edit the sources and assets.
3. **Build & Run**. The build writes `build/<name>.lnx`, a map file and `build/eprom/<name>.lyx`, and starts RetroArch.

RetroArch maps the keyboard to its virtual pad; by default X is A, Z is B, Q is Option 1, W is Option 2, Enter is Pause
and the arrow keys are the pad. Change this under RetroArch's **Settings > Input**.

## Templates

A text screen program and the graphics editions of 10 games:

| Game | Buttons | On the screen |
|---|---|---|
| Cellar Chase | Pad steers, Option 1 or Pause pauses, Option 2 restarts | The whole maze |
| Starfall Guard | Pad moves, A fires, Option 1 or Pause pauses | The whole field |
| Ember Ledges | Pad walks, A jumps | The whole level |
| Canyon Strike | Pad flies, A fires | The whole field |
| Torchlight Crypt | Pad walks, A swings the sword | The whole room |
| Comet Courier | Pad runs, A jumps, B fires | A window that follows the courier |
| Depot Shift | Pad moves, B undoes, Option 2 resets, Option 1 next level | The whole level |
| Flip Fields | Option 1 plays the computer, Pause two players, pad moves, A places, B hints, Option 2 menu | The whole board |
| Twenty-One Table | Left/Right bet, A deals, B hits, Down stands, Right doubles, Option 2 new game | Cards with rank and suit |
| Lucky Reels | Up or B bet, A spins, Left/Down/Right hold, Pause pay table | The three reels |

**Speed.** The action games advance once per picture drawn. In Handy they redraw roughly 4 to 10 times a second while
things move, so they **play much slower than on the other platforms**. A spin of Lucky Reels takes about 6 seconds.

Not offered, with the reason:

- Harbor, Watershed, Touchline, HCM, Metro Planner, Mars Conquest, the workshop games (Bellroot Caravan, Floodplain
  Signals, Kiln Circuit, Glass Archive): they need more text and map than 160 x 102 pixels hold, letter commands or more
  memory.
- Vector Arena, Lantern Reach, Thistle Raid, Sunset Circuit and Orbit Pinball draw by the line or pixel or need a tall
  scrolling table; the backend draws tiles, rectangles and sprites.
- Crypt Delve, Pong Duel and the Switchboard puzzle have no tile and sprite art; no Lynx presentation has been made.
- Applications, spreadsheet, word processor and trackers need a keyboard or a larger screen.

## Graphics

The games draw on a logical 256 x 192 screen of 8 x 8 tiles. The backend scales it onto the LCD: whole fields at 5
pixels per tile, Depot Shift at 4, Lucky Reels at 6, Comet Courier at 8 in a scrolling window. Text uses a 3 x 5 font,
and a page of text shows up to 17 lines of 32 characters.

The colours are in `assets/palettes/palette.cmspal`, edited in the **Palette** editor: 16 colours in the order of
`retro_gfx.h`, each rounded to 4 bits per channel. The build writes `src/lynx_palette.h`. Pen 4 is kept black so that
black is opaque inside sprites; as a result the purple slot is drawn in the pink colour.

## Editors

| Editor | Lynx use |
|---|---|
| Sprites | 8 x 8 and 16 x 16 pictures in 15 colours and clear; the export is literal four-bit Suzy sprite data. |
| Tiles | 8 x 8 tiles exported the same way, with the map. |
| Palette | The 16 colours of the games. |
| Sound | The game tunes and effects. The tune plays on channel A, effects on channel B. |

Level, rules, tests and the other game editors work as on the other platforms. There is no form designer and no flow
diagram.

## Cartridge image for hardware

`build/eprom/<name>.lyx` is the ROM without the 64-byte header, padded with 0xFF to 262144 bytes, for a flash cartridge
or EPROM board. **It has not been tried on hardware.** ClassicStudio does not program chips and gives no pin numbers.

## Writing your own program

`retro_gfx.h` is the portable graphics and input library; the buttons arrive as key characters (A sends a space, B `e`,
Option 1 and Pause `p`, Option 2 `r`, the pad `w a s d`). Define `RETRO_LYNX_KEY_A`, `_B`, `_OPTION1`, `_OPTION2`,
`_PAUSE`, `_UP`, `_DOWN`, `_LEFT`, `_RIGHT` or `_STOP` at the top of `retro_gfx_lynx.c` to change them. `lynx_view.h`
sets the scale and camera. For direct hardware access include cc65's `lynx.h`.

The games are compiled with `#pragma static-locals (on)`, which is much faster but does not allow recursion; Flip Fields
keeps its locals on the stack for that reason.

## Serial link

The RetroTerm agent and serial debugging over ComLynx have not been made.

## What has been tried

The 10 games and the text program were built with cc65 2.19 and run in the Handy core of RetroArch 1.22.2 on Windows,
without a boot ROM. Their screens were looked at, scripted button presses reached them and the core put out non-silent
audio. Screenshot details are in [lynx-screenshots.json](../images/platforms/lynx-screenshots.json).

Not tried: playing the games through to an ending, sound by ear, a physical gamepad, and a real Lynx.

![Cellar Chase on the Atari Lynx](../images/platforms/lynx-cellar-chase.png)

![Comet Courier on the Atari Lynx](../images/platforms/lynx-comet-courier.png)

See also the [first cartridge tutorial](../../tutorial/guides/lynx-first-cartridge.md).
