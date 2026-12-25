# Horizontal scrolling shooter

**Canyon Strike** is an original horizontal shooter (the `SCROLLER` archetype). Fly a ship through a canyon whose
ceiling and floor scroll past, shoot the sine-wave drones and the gunners that shoot back, avoid the rock, and beat the
boss waiting at the end. There are three canyons: after each boss the ship flies on into the next, which scrolls faster,
is narrower and twistier (the Narrows, then the Teeth) and ends in a tougher boss. From the second canyon on, hunters
steer at the ship.

- **W A S D** set the ship's direction (it keeps going), **X** stops, **Space** fires (two shots at a time), **P** pauses,
  **R** restarts, **Q** quits.
- A drone scores 50, a gunner 100 and a hunter 150 (two hits each), a boss 500. Touching rock, enemies or their shots costs a life (three to
  start); after a hit you are invulnerable for a moment.

![canyon-strike on the host backend](../../../../../tutorial/games/shooter/shoot-em-up/horizontal-scrolling-shooter/host/canyon-strike_2.png)

| Amiga 1200 (WinUAE) | Commodore 64 (VICE) |
|---|---|
| ![canyon-strike on an Amiga 1200](../../../../../docs/images/games/canyon-strike-amiga-1200.png) | ![canyon-strike on a Commodore 64](../../../../../docs/images/games/canyon-strike-c64.png) |


## Platforms

This game exists only as a graphical template (`+gfx`): real-time movement needs the frame loop of `retro_gfx.h`.
The graphical edition is available on these targets: Macintosh, DOS (VGA, CGA, Hercules),
Amiga, Commodore 64. Start it with **File -> New -> Game**, choose the template on the last wizard page,
then **Build and Run**. The wizard copies the complete workspace (`src/`, `assets/`, `docs/`, `build/`) into your project, so every
asset editor listed below edits the game you now own.

The Apple II is offered only for the Apple IIe (enhanced), 128 KB + Language Card profile (cold graphics code moves to the language card as `GAME.LCX`); with the 64 KB profiles the game does not fit the 21 KB left for a program.

## How it is built

The map is a 32x20 tile window that scrolls one cell at a time (a screen shadow means only cells that changed are
drawn, which keeps the 8-bit machines fast). The terrain comes from the `terrain` table in `canyon.cmdata`, one
ceiling and floor height every eight columns with straight interpolation, and the enemies from the `spawns` table
(world column, row, kind 0 drone, 1 gunner, 2 hunter, and stage, the canyon it belongs to). Hunters use the drone picture.
Each canyon is 24 rows of `terrain`; add 24 more rows, with spawns of the next stage, for another canyon. Eight sprites are in use: ship (two tiles), two shots, three enemies, the boss (four tiles)
and two enemy shots.

## Editors for this game

| Editor | What it holds |
|---|---|
| Sprites | `assets/sprites/canyon.cmsprites`: terrain tiles, ship, shots, drones, gunner, boss |
| Tiles | terrain tile art |
| Data | `assets/data/canyon.cmdata`: `tuning` (lives, speeds, scroll rate, boss hit points), `terrain` and `spawns` |
| Entities | `assets/entities/canyon.cments`: enemy types and scroll-triggered waves for the same level (a design aid; the engine plays the `spawns` table) |
| Palette, Sound | colours and sound effects |

Edit `terrain` to reshape the canyon (keep `ground` minus `ceiling` at least 7 rows) and `spawns` to place enemies.

## Endings and test scripts

The Tests pane (Window > Editors > Tests) generates one control script per ending of this game and runs it headless on
the host backend (`canyon-strike`). Each script is a `.cmtest` file in `assets/tests` with the key steps and an assertion that the
game ended with that ending id.

| Ending | How the generated script reaches it |
|---|---|
| `win` | Fly through the canyon shooting drones and gunners, then destroy the boss of all three canyons. |
| `lose` | Fly into the rock until the lives are gone. |

## Sound

A fast D minor drive, a gun shot, a blast for each kill, a hit, a boss warning and boss-down and game-over jingles.

Sound is on in the graphical editions; **M** mutes and unmutes it. The tune and the effects are the game's sound document `assets/sound/canyon.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host and in text editions. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster; adjust the document's tempo to taste.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects; on the Commodore 64 it plays three tune tracks (bass, lead and arpeggio or echo) on the SID, with effects on the shared voice. The Commodore 64 Ultimate may use more SIDs through the song's SID count (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The tunes are original and arranged by the Music designer's arranger; they are not measured on hardware.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Nintendo NES

The pad flies, A fires, Start pauses and Select restarts. Speed on the NES: about 17 game steps a second, so it plays much slower than the other editions. The art and colours are edited as on the other platforms; the four NES palettes are in `assets/data/nes.cmdata`. See the [NES guide](../../../../platforms/nes.md) for what has been tried.

![Canyon Strike on the NES](../../../../images/platforms/nes-canyon-strike.png)

## Sega Master System

Pad flies, button 1 fires, Pause pauses. Speed in Mesen: about 14 game steps a second. The stage is wider than the Game Gear screen, so there is no Game Gear edition. The colours are in `assets/palettes/palette.cmspal` (**Palette** editor). See the [Sega guide](../../../../platforms/sega.md).

![Canyon Strike on the Master System](../../../../images/platforms/sms-canyon-strike.png)

## Atari Lynx

The pad flies, A fires and Option 2 starts again. The action games redraw only a few times a second and play slower than elsewhere. Colours are in `assets/palettes/palette.cmspal`. See the [Lynx guide](../../../../platforms/lynx.md) for what has been tried.

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

![canyon-strike on the Mega Drive](../../../../images/platforms/megadrive-canyon-strike-play.png)

## Hercules and compact Macintosh

On these screens Canyon Strike runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **canyon_herc.cmsprites** (cells of 22 x 14 pixels) and **canyon_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.
