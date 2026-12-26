# Maze chase

**Cellar Chase** is an original real-time maze chase and the first game that
needs the graphics layer: there is no text version. Steer the lantern keeper
through three 27×17 cellars in turn, eat every dot, and avoid two ghosts. On the second and third cellar the
ghosts leave home sooner and a power lantern frightens them for a shorter time. The two power
lanterns in the bottom corners make the ghosts flee for five seconds, and a
caught ghost returns to its start.

Choose **Game → Cellar Chase (graphics)** in New Project (it appears on a
platform as soon as that platform has its `retro_gfx_<platform>.c` backend),
then **Build & Run**.

- **WASD** or the cursor keys steer. The keeper keeps going until a wall
  stops it and takes the next turn you asked for as soon as it is open.
- **P** pauses, **R** starts again, **Q** quits. A dot scores 10, a power
  lantern 50 and a fleeing ghost 200. You have three lives.
- The pink ghost always takes the shortest way to you. The cyan one mostly
  does too, but wanders at one crossing in four, so the two come from different
  sides. Both are slower than you. The cellars have no dead ends.

![Cellar Chase, ghosts fleeing](../../../../../tutorial/games/maze/maze/maze-chase/host/cellar-chase_2.png)

## How it is built

The ghosts follow a table of steps from every floor cell to the keeper. The engine spreads it a few cells each frame,
so a slow processor does not stutter; it uses about 1 KB of memory. A maze of your own needs no more than that the
floor is all connected; without dead ends it also plays better.

`maze_engine.h` is a pure frame stepper: `maze_tick()` advances the world one
frame and the view reads the state, so the same code runs at 50 or 60 frames
a second and is tested on the host backend with a key script. Positions are
pixels, so the keeper and ghosts glide between 8×8 cells while turns are only
taken at cell centres. `maze_gfx.h` draws the map once with `retro_gfx_tile`,
patches a cell when a dot is eaten, moves three sprites every frame and ends
each frame with `retro_gfx_present()`, which waits for the vertical blank or
tick where the platform has one. The art (wall, dot, lantern, keeper with two
frames, two ghosts with two frames, frightened ghost) comes from `assets/sprites/maze.cmsprites`.
Edit its tiles in **Tiles** and animated frames in **Sprites**. The build reads the generated `src/maze_art.h`.

Open **Level** to edit `assets/levels/maze.cmlevel`. Paint the 27 ? 17 maze using the four tiles.
The Objects layer holds **P** for the keeper and **A** and **B** for the ghosts. Select a start in the inspector
and click a new floor cell to move it. **Validate** checks starts and reports dots or lanterns the keeper cannot reach.
Save the project to regenerate `src/maze_level.h`. `assets/levels/maze2.cmlevel` and `maze3.cmlevel` are the second and third cellar, edited the same way (their
tables are `maze2_rows` and `maze3_rows`). Its `maze_rows` table uses the engine's original symbols, including
`#` for walls, `.` for dots and `o` for lanterns.

## Endings and test scripts

The Tests pane (Window > Editors > Tests) generates one control script per ending of this game and runs it headless on
the host backend (`cellar-chase`). Each script is a `.cmtest` file in `assets/tests` with the key steps and an assertion that the
game ended with that ending id.

| Ending | How the generated script reaches it |
|---|---|
| `win` | A route through all three cellars that eats every dot without a ghost touching the keeper (about 4500 frames). |
| `lose` | Walk into the ghosts until all three lives are gone. |

## Sound

A nervous chiptune riff, a blip for each dot (only on machines with a spare voice, so the tune is not chopped up), a rising sweep for the power pill, a bite for a ghost, a falling sweep when you are caught and clear and game-over jingles.

Sound is on in the graphical editions; **M** mutes and unmutes it. The tune and the effects are the game's sound document `assets/sound/maze.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host and in text editions. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster; adjust the document's tempo to taste.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects; on the Commodore 64 it plays three tune tracks (bass, lead and arpeggio or echo) on the SID, with effects on the shared voice. The Commodore 64 Ultimate may use more SIDs through the song's SID count (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The tunes are original and arranged by the Music designer's arranger; they are not measured on hardware.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Nintendo NES

The pad steers, Start pauses and Select starts a new game. Speed on the NES: 30 game steps a second, half the rate of the other editions. The art and colours are edited as on the other platforms; the four NES palettes are in `assets/data/nes.cmdata`. See the [NES guide](../../../../platforms/nes.md) for what has been tried.

![Cellar Chase on the NES](../../../../images/platforms/nes-cellar-chase.png)

## Game Boy and Game Boy Color

The view scrolls sideways across the maze and the score line is the window layer. See the [Game Boy guide](../../../../platforms/gameboy.md).

![Cellar Chase on the Game Boy](../../../../images/platforms/gameboy-cellar-chase-play.png)
![Cellar Chase on the Game Boy Color](../../../../images/platforms/gameboy-color-cellar-chase-play.png)

## Sega Master System

Pad steers, Pause pauses, button 1 with Pause starts again. Speed in Mesen: about 20 game steps a second. The stage is wider than the Game Gear screen, so there is no Game Gear edition. The colours are in `assets/palettes/palette.cmspal` (**Palette** editor). See the [Sega guide](../../../../platforms/sega.md).

![Cellar Chase on the Master System](../../../../images/platforms/sms-cellar-chase.png)

## Atari Lynx

The pad steers, Option 1 or Pause pauses and Option 2 starts a new game. The whole maze is on the screen. The action games redraw only a few times a second and play slower than elsewhere. Colours are in `assets/palettes/palette.cmspal`. See the [Lynx guide](../../../../platforms/lynx.md) for what has been tried.

![Cellar Chase on the Atari Lynx](../../../../images/platforms/lynx-cellar-chase.png)

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

![cellar-chase on the Mega Drive](../../../../images/platforms/megadrive-cellar-chase-play.png)

## Hercules and compact Macintosh

On these screens Cellar Chase runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **maze_herc.cmsprites** (cells of 22 x 14 pixels) and **maze_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.
