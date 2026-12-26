# Reversi-style board game

**Flip Fields** is an original disc-flipping board game on an 8 x 8 board (the public-domain Reversi family). Place a disc so
that it brackets a line of enemy discs; every bracketed disc flips to your colour. The side with more discs when neither
side can move wins. You play dark (`X`); the computer plays light (`O`), or a friend plays light in two-player mode.

Choose **Game > Flip Fields** (or **Flip Fields (graphics)**) in New Project, then **Build & Run**.

- Menu: **1 / 2 / 3** start a game against the computer at easy, medium or hard; **P** starts a two-player game; **N** cycles the
  start position (Standard, Cross, Wide); **H** toggles move hints; **Q** quits.
- In a game: **W A S D** moves the cursor, **space**, **E** or **Enter** plays a disc, **H** shows legal moves, **M** returns to
  the menu, **Q** quits. A side with no legal move passes automatically.
- Text targets draw the board as three characters per cell (`[X]` dark, `O` light, `.` empty, `+` hint). The graphics
  targets use 16 x 16 cells built from 8 x 8 tiles with a checkerboard and a cursor tile.

## The computer player

The computer uses integer arithmetic only, so it plays the same on every machine. Easy picks the move that flips the most
discs. Medium and hard run a negamax search with alpha-beta pruning (depth `normal_depth` and `hard_depth` from the rules pack)
over a positional weight table: corners are valuable, the squares next to a corner are dangerous, edges are mildly good.
On the 8-bit targets (C64, C128, Apple II, CP/M) the depth is capped at 2 to keep thinking time short.

## Edit the rules

The project opens `flip.cmrules` in the **Rules** tab (a Board rules pack). The pack defines the board size, the two pieces,
the start positions (`Standard`, `Cross`, `Wide`) and the tuning values `hints`, `corner`, `x_square`, `c_square`, `edge`,
`normal_depth` and `hard_depth`. Click **Validate** (the start positions must give both sides a legal move), **Save**, and
**Export C** to update `flip_rules.h` before rebuilding. The art is `flip.cmsprites` in the **Sprites** tab; the colours are
in the **Palette** tab.

## Sound

A calm thoughtful tune in G, a click for a placed disc, a rising blip for the computer's reply, a low tone for a pass, a buzz for an illegal move, and a jingle each for a win, a loss and a draw. Sound is on in the graphical editions of the Mac, Amiga, DOS and Commodore 64 builds; **M** mutes and unmutes it. The Apple II editions are silent (the program has no room for the sound code), and so are the text editions. The tune and the effects are the game's sound document `assets/sound/flip.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster. No audio was heard when this was written: the data were checked by rendering tests and the code by compiling, not by listening.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The Commodore 64 edition keeps the classic single-voice tune because the program has too little room left below `$8800` (or the game is silent there). Original tunes only; not measured on hardware.

## Screenshots

| | |
|---|---|
| ![Flip Fields on a Commodore 64](../../../../images/games/flip-fields-c64.png)<br>Commodore 64 (VICE) | ![Flip Fields on an Amiga 1200](../../../../images/games/flip-fields-amiga.png)<br>Amiga 1200 (WinUAE) |
| ![Flip Fields on an Apple IIe](../../../../images/games/flip-fields-apple2.png)<br>Apple IIe (AppleWin) | ![Flip Fields on a Macintosh Plus](../../../../images/games/flip-fields-mac-plus.png)<br>Macintosh Plus (Mini vMac) |
| ![Flip Fields on DOS VGA](../../../../images/games/flip-fields-dos-vga.png)<br>MS-DOS, VGA (DOSBox-X) | |

## Endings and test scripts

The Tests pane generates one script per ending and runs it headless on the host backend (`flip-fields`). Each is a `.cmtest`
file in `assets/tests`.

| Ending | How the generated script reaches it |
|---|---|
| `win` | A recorded key sequence on easy that finishes the board with more dark discs. |
| `lose` | A recorded sequence that lets the computer finish with more discs. |
| `draw` | A recorded two-player sequence that ends with equal discs. |
| `quit` | `1`, a move, then `Q`. |

The scripts are recorded for the default rules pack; if you change the weights or start positions they may need to be
re-recorded.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Nintendo NES

Start begins a game against the medium computer player (the other levels and two players need number keys and are not offered), the pad moves, A places a disc, B switches hints and Select returns to the menu. Speed on the NES: full speed. The art and colours are edited as on the other platforms; the four NES palettes are in `assets/data/nes.cmdata`. See the [NES guide](../../../../platforms/nes.md) for what has been tried.

![Flip Fields on the NES](../../../../images/platforms/nes-flip-fields.png)

## Game Boy and Game Boy Color

Choose the level on the title; B shows the hints. See the [Game Boy guide](../../../../platforms/gameboy.md).

![Flip Fields on the Game Boy](../../../../images/platforms/gameboy-flip-fields-play.png)
![Flip Fields on the Game Boy Color](../../../../images/platforms/gameboy-color-flip-fields-play.png)

## Sega Master System and Game Gear

Start begins a game against the computer (the other levels and two players need number keys and are not offered), the pad moves, button 1 places a disc, button 2 switches hints and button 1 with Start returns to the menu. On a Master System, Start is the Pause button. Speed in Mesen: about 30 game steps a second on the Master System, 33 on the Game Gear. The colours are in `assets/palettes/palette.cmspal` (**Palette** editor). See the [Sega guide](../../../../platforms/sega.md).

![Flip Fields on the Master System](../../../../images/platforms/sms-flip-fields.png)

![Flip Fields on the Game Gear](../../../../images/platforms/gamegear-flip-fields.png)

## Atari Lynx

Option 1 plays the medium computer and Pause starts a two-player game; the pad moves, A places, B switches hints and Option 2 returns to the menu. Colours are in `assets/palettes/palette.cmspal`. See the [Lynx guide](../../../../platforms/lynx.md) for what has been tried.

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

## Hercules and compact Macintosh

On these screens Flip Fields runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **flip_herc.cmsprites** (cells of 22 x 14 pixels) and **flip_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.

## Commodore 128D and 128DCR, two screens

The dual screen edition shows the game on the 40-column screen and this game's instructions on the 80-column screen; F5 and
F7 turn the pages. It needs a 16 MB REU and runs from its cartridge image. See the
[user manual](../../../../userManual.md#dual-screen-c128d-and-c128dcr); edit the pages in `assets/manual/manual.cmmanual`. On the
C128DCR the pages are 640 x 200 bitmaps with the pictures of `assets/sprites/manual_art.cmsprites`.
