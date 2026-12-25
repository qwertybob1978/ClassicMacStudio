# Fixed shooter

**Starfall Guard** is an original fixed-screen shooter (the `FIXED_ARCADE` archetype). A formation of 32 invaders marches
across the screen one cell per step, drops a row at each edge and speeds up as it thins out. Slide your cannon along the
bottom, fire one shot at a time and shelter behind four crumbling shields. A saucer crosses the top now and then.
Clear ten waves to win. Each wave has its own formation (checkerboard, pyramid, twin columns, walls), starts lower,
marches and bombs faster than the one before, and from the fourth wave on some invaders are armoured and take two hits.

- **A** / **D** move the cannon (it keeps moving until you press **S**), **Space** (or **W**) fires, **P** pauses,
  **R** restarts, **Q** quits.
- Squids score 30, crabs 20, grunts 10; the saucer 50 to 200. Bombs that hit a shield wear it down; bombs that hit
  the cannon cost a life (three to start). Invaders that reach the cannon row end the game.

![starfall-guard on the host backend](../../../../../tutorial/games/shooter/shoot-em-up/fixed-shooter/host/starfall-guard_2.png)

| Amiga 1200 (WinUAE) | Commodore 64 (VICE) |
|---|---|
| ![starfall-guard on an Amiga 1200](../../../../../docs/images/games/starfall-guard-amiga-1200.png) | ![starfall-guard on a Commodore 64](../../../../../docs/images/games/starfall-guard-c64.png) |


## Platforms

This game exists only as a graphical template (`+gfx`): real-time movement needs the frame loop of `retro_gfx.h`.
It is offered on every platform whose `retro_gfx_<platform>.c` backend exists: Macintosh, DOS (VGA, CGA, Hercules),
Amiga, Commodore 64, Apple II. Start it with **File -> New -> Game**, choose the template on the last wizard page,
then **Build and Run**. The wizard copies the complete workspace (`src/`, `assets/`, `docs/`, `build/`) into your project, so every
asset editor listed below edits the game you now own.

## How it is built

`arcade_engine.h` is a pure frame stepper: `arc_tick()` advances one frame and `arcade_gfx.h` reads the state. Invaders and
shields are opaque 8x8 tiles on the text grid, redrawn only where the formation moved (a shadow of the screen avoids
unchanged cells); the cannon, shot, three bombs, the saucer (two tiles wide) and a burst are sprites. Only six sprite
slots are used, so the Commodore 64 keeps every sprite in hardware.

## Editors for this game

| Editor | What it holds |
|---|---|
| Sprites | `assets/sprites/arcade.cmsprites`: all tiles and sprites (same art as `retro_art.h`) |
| Data | `assets/data/arcade.cmdata`: the `tuning` table (lives, cannon, shot and bomb speed, bomb limit, step delay) and the `waves` table (one row per wave: four rows of eight places, `#` invader, `2` armoured, `.` empty; extra rows lower, march haste and the shortest wait between bombs), exported to `arcade_data.h` |
| Entities | `assets/entities/arcade.cments`: the invader types and the formation wave, as a design aid for variants |
| Palette, Sound | colours and sound effects |

Change `tuning` or `waves` in the Data editor and rebuild to make the game easier or harder.

## Endings and test scripts

The Tests pane (Window > Editors > Tests) generates one control script per ending of this game and runs it headless on
the host backend (`starfall-guard`). Each script is a `.cmtest` file in `assets/tests` with the key steps and an assertion that the
game ended with that ending id.

| Ending | How the generated script reaches it |
|---|---|
| `win` | Sweep and fire in a pattern that clears all ten waves while dodging bombs. |
| `lose` | Do nothing: the formation lands. |

## Sound

A driving E minor riff, a laser shot, an explosion for each invader, a hit when the cannon is struck, a warble when the saucer appears and wave-clear and game-over jingles.

Sound is on in the graphical editions; **M** mutes and unmutes it. The tune and the effects are the game's sound document `assets/sound/arcade.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host and in text editions. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster; adjust the document's tempo to taste.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects; on the Commodore 64 it plays three tune tracks (bass, lead and arpeggio or echo) on the SID, with effects on the shared voice. The Commodore 64 Ultimate may use more SIDs through the song's SID count (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The tunes are original and arranged by the Music designer's arranger; they are not measured on hardware.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Nintendo NES

The pad moves (letting go stops), A fires, Start pauses and Select restarts. Speed on the NES: about 23 game steps a second, so it plays slower than the other editions. The art and colours are edited as on the other platforms; the four NES palettes are in `assets/data/nes.cmdata`. See the [NES guide](../../../../platforms/nes.md) for what has been tried.

![Starfall Guard on the NES](../../../../images/platforms/nes-starfall-guard.png)

## Sega Master System

Pad moves, button 1 fires, Pause pauses. Speed in Mesen: about 16 game steps a second. The stage is wider than the Game Gear screen, so there is no Game Gear edition. The colours are in `assets/palettes/palette.cmspal` (**Palette** editor). See the [Sega guide](../../../../platforms/sega.md).

![Starfall Guard on the Master System](../../../../images/platforms/sms-starfall-guard.png)

## Atari Lynx

The pad moves, A fires, Option 1 or Pause pauses and Option 2 starts again. The action games redraw only a few times a second and play slower than elsewhere. Colours are in `assets/palettes/palette.cmspal`. See the [Lynx guide](../../../../platforms/lynx.md) for what has been tried.

![Starfall Guard on the Atari Lynx](../../../../images/platforms/lynx-starfall-guard.png)

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

![starfall-guard on the Mega Drive](../../../../images/platforms/megadrive-starfall-guard-play.png)

## Hercules and compact Macintosh

On these screens Starfall Guard runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **arcade_herc.cmsprites** (cells of 22 x 14 pixels) and **arcade_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.
