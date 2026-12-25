# Sega Master System and Game Gear

ClassicStudio builds games in C for the Sega Master System and the Game Gear with Z88DK (its zsdcc compiler and the
SMSlib library), makes a cartridge image and runs it in Mesen. No ROMs or firmware are needed.

## Profiles and cartridge

| Platform | Profile | Screen used by the games | Output |
|---|---|---|---|
| Sega Master System | `sms-ntsc` (60 Hz), `sms-pal` (50 Hz) | 32 x 24 tiles (256 x 192) | `build/<name>.sms` |
| Sega Game Gear | `gamegear` | 20 x 18 tiles (160 x 144) | `build/<name>.gg` |

A program has 32 KB of fixed ROM (banks 0 and 1) and may put constant data in further 16 KB banks. It has 8 KB of RAM,
of which 768 bytes are kept for the stack. The build stops if the program or its variables do not fit. The region byte
of the header is set to Master System export or Game Gear export.

### Bank switching

Put constant data in a bank by naming it at the top of a source file, and map the bank before reading:

```c
#pragma constseg BANK_02
const char bank2_message[] = "HELLO FROM BANK 2";
```

```c
SMS_mapROMBank(2);
retro_gfx_text(0, 3, RETRO_WHITE, bank2_message);
```

The ROM grows to hold the highest bank used. Code is not banked. The text program template shows this; the games fit in
32 KB and do not use banks.

## Install the toolchain and emulator

- Z88DK: the [tool installer](../installing-tools.md) component `z88dk`, or set `Z88DK_HOME`.
- Mesen 2: the tool installer component `mesen`, set `MESEN` to `Mesen.exe`, or set it under
  **Tool options > Nintendo NES, Sega**. On its first start Mesen asks its own setup questions; answer them yourself
  once, and map the keyboard or a gamepad there.

## Make and run a game

1. **File > New**, choose **Sega Master System** or **Sega Game Gear**, and a template.
2. Edit the sources and assets.
3. **Build & Run**. A game takes about half a minute to a minute to compile. The build writes the cartridge image, a map
   file and `build/eprom/`, and starts Mesen.

A game shows a black screen for a few seconds while it copies its art to video memory.

## Templates

A text screen program for both consoles, and graphics editions of these games. "Start" is the Pause button on a Master
System.

| Game | Controls | Master System speed | Game Gear speed |
|---|---|---|---|
| Cellar Chase | Pad steers, Pause pauses, 1+Pause starts again | about 20 | - |
| Starfall Guard | Pad moves, 1 fires, Pause pauses | about 16 | - |
| Ember Ledges | Pad walks, 1 jumps, Pause pauses | about 19 | - |
| Canyon Strike | Pad flies, 1 fires, Pause pauses | about 14 | - |
| Torchlight Crypt | Pad walks, 1 swings the sword, Pause pauses | about 20 | - |
| Comet Courier | Pad runs, 1 jumps, 2 fires | about 18 | about 18 |
| Depot Shift | Pad moves, 2 undoes, 1+Start resets the level, Start goes to the next one | about 37 | about 40 |
| Flip Fields | Start begins, pad moves, 1 places, 2 hints, 1+Start menu | about 30 | about 33 |
| Twenty-One Table | Left and Right set the bet, 1 deals, 2 hits, Down stands, Right doubles | about 43 | about 43 |
| Lucky Reels | Up or 2 raises the bet, 1 spins, Left, Down and Right hold reels, Start shows the pay table | about 35 | about 38 |
| Bellroot Caravan | Pad walks, 1 acts, 2 uses a skill, Start a tonic, 1+Start goes back or flees, 2+Start picks the next hero | turn based | turn based |
| Floodplain Signals | Pad moves, 1 selects, moves and attacks, 2 ends the turn | turn based | turn based |
| Kiln Circuit | Pad moves, 1 hits, 2 kicks, Down blocks, Up is the special, 1+Pause changes the mode and Pause the difficulty | about 11 | - |
| Glass Archive | Pad moves, 1 waits | turn based | turn based |

In the controls, 1 and 2 are the two buttons. The speed is the number of game steps a second, counted in Mesen on the NTSC machine. The action games advance once per
picture drawn, so they **play slower than on the faster platforms**. Turn-based games were not timed. Flip Fields offers
only the game against the computer, because the pad has no number keys.

Not on the Game Gear, because the board or stage is wider than 20 tiles: Cellar Chase, Starfall Guard, Ember Ledges,
Canyon Strike, Torchlight Crypt and Kiln Circuit.

Not on either console, with the reason:

- Harbor, Watershed, Touchline, HCM, Metro Planner, Mars Conquest: they are played with letter commands, a mouse or a
  large amount of memory.
- Vector Arena and Lantern Reach draw wireframes; Thistle Raid scrolls diagonally and fills by the pixel; Sunset Circuit
  fills the road by the pixel; Orbit Pinball needs a tall scrolling table and 32-bit physics.
- Crypt Delve, Pong Duel and the Switchboard puzzle have no tile and sprite art; they would need a presentation that has
  not been made.
- Spreadsheet, word processor and trackers need a keyboard.

## Graphics and colours

Tiles and hardware sprites are 8 x 8 with 16 colours each. The console shows at most eight sprites on a line; the
runtime rotates their order so that extra ones flicker instead of vanishing. A project's 16 colours are
`assets/palettes/palette.cmspal`, edited in the **Palette** editor: 16 of 64 colours on the Master System, 16 of 4096 on
the Game Gear. The build writes `src/sega_palette.h`. Colour 0 is clear in a sprite.

## Editors

| Editor | Sega use |
|---|---|
| Sprites | 8 x 8 and 16 x 16 pictures; the export is 32 bytes per tile (four bit planes). |
| Tiles | 8 x 8 tiles, exported the same way, with the map. |
| Palette | The 16 colours, with import and export of colour memory files (`.cram`). |
| Sound | The game tunes and effects on the SN76489: the tune on tone channel 1, effects on channel 2, hits on noise. |

Level, rules, tests and the other game editors work as on the other platforms. There is no form designer and no flow
diagram.

## EPROM export

`build/eprom/` holds `rom.bin` (the cartridge image, padded to the chip size), `programming-manifest.json` with checksum
and SHA-256, and `burn-sheet.txt`. Cartridge boards differ and may need an adapter or rewiring; ClassicStudio gives no
pin numbers. **This export has not been programmed or tried on hardware.** ClassicStudio does not program chips.

## Writing your own program

`retro_gfx.h` is the portable graphics and input library; the pad arrives as key characters (the pad sends `w a s d`,
button 1 a space, button 2 `e`, Start `p`, and Start with button 1 held `r`). Define `RETRO_SEGA_KEY_UP`, `_DOWN`,
`_LEFT`, `_RIGHT`, `_1`, `_2`, `_START`, `_1_START`, `_2_START` or `_STOP` at the top of `retro_gfx_sega.c` to change
them. `retro_sega.h` includes SMSlib and declares the sound port and `sega_pad()`.

zsdcc and the other Z88DK compiler differ in places; if you build the sources by hand, use `-compiler=sdcc` and
`--smslib` as the build does.

## Serial link

The Master System and Game Gear have no standard serial port (the Game Gear's link connector is not used by
ClassicStudio), so the RetroTerm agent and serial debugging do not apply.

## What has been tried

The 14 Master System games, the 8 Game Gear games and both text programs were built with Z88DK and run in Mesen 2.1.1
(NTSC). Their screens were looked at, scripted pad input reached the games, writes that make the sound chip audible were
observed in every game, and each cartridge opened in Mesen with no error dialog. The PAL profile builds the same ROM as
NTSC; it was not run at 50 Hz.

Not tried: playing the games through, sound by ear, a physical gamepad, PAL on screen, the EPROM files and real
hardware.

![Cellar Chase on the Master System](../images/platforms/sms-cellar-chase.png)

![Depot Shift on the Game Gear](../images/platforms/gamegear-depot-shift.png)

See also the [first Sega cartridge tutorial](../../tutorial/guides/sega-first-cartridge.md).
