# Single-screen platformer

**Ember Ledges** is an original single-screen platformer (the `PLATFORM` archetype). Collect every gem on the screen,
then step through the door. Spikes and walking cinders cost a life; jump on a cinder to stomp it. There are six levels
and three lives: from level 4 on some cinders hop as they walk, the screens have two towers split by a wall, islands over
a floor of spikes, and a keep climbed in zigzags.

- **A** / **D** walk (until **S**), **W** or **Space** jumps, **P** pauses, **R** restarts, **Q** quits.
- A gem scores 10, a stomped cinder 50 and a finished level 100. The door shows as open when no gem is left.

![ember-ledges on the host backend](../../../../../tutorial/games/action/platform/single-screen-platformer/host/ember-ledges_2.png)

| Amiga 1200 (WinUAE) | Commodore 64 (VICE) |
|---|---|
| ![ember-ledges on an Amiga 1200](../../../../../docs/images/games/ember-ledges-amiga-1200.png) | ![ember-ledges on a Commodore 64](../../../../../docs/images/games/ember-ledges-c64.png) |


## Platforms

This game exists only as a graphical template (`+gfx`): real-time movement needs the frame loop of `retro_gfx.h`.
It is offered on every platform whose `retro_gfx_<platform>.c` backend exists: Macintosh, DOS (VGA, CGA, Hercules),
Amiga, Commodore 64, Apple II. Start it with **File -> New -> Game**, choose the template on the last wizard page,
then **Build and Run**. The wizard copies the complete workspace (`src/`, `assets/`, `docs/`, `build/`) into your project, so every
asset editor listed below edits the game you now own.

## How it is built

`ledge_engine.h` keeps the hero as a pixel position plus a vertical speed in 1/8 pixel per frame, so jumps have a smooth
arc. Walking and falling are resolved one pixel at a time against the level cells, so a fast fall can never tunnel
through a ledge. Levels are 32x21 cell maps in the `screens` table of `ledge.cmdata`, 21 rows each (`#` wall, `=` ledge, `^` spikes,
`$` gem, `D` door, `P` start, `E` cinder, `J` hopping cinder; at most three cinders a level); platforms are three rows apart and gaps are at most two cells, which the jump
(about 30 pixels high) clears with room to spare. Cinders patrol until they meet a wall or the end of their ledge.

## Editors for this game

| Editor | What it holds |
|---|---|
| Sprites | `assets/sprites/ledge.cmsprites`: bricks, ledges, spikes, gem, doors, hero frames and cinders |
| Tiles | level tile art |
| Data | `assets/data/ledge.cmdata`: `tuning` (lives, walk speed, jump speed, gravity, cinder pace) and `screens` (the level maps, one row of 32 cells per table row; add 21 rows for another level), exported to `ledge_data.h`. A test walks the hero over every screen to prove that each gem and the door can be reached |
| Palette, Sound | colours and sound effects |

Increase `jump_speed` or decrease `gravity` for floatier jumps; keep platform rows at most 3 cells apart then.

## Endings and test scripts

The Tests pane (Window > Editors > Tests) generates one control script per ending of this game and runs it headless on
the host backend (`ember-ledges`). Each script is a `.cmtest` file in `assets/tests` with the key steps and an assertion that the
game ended with that ending id.

| Ending | How the generated script reaches it |
|---|---|
| `win` | Jump along the ledges, collect every gem on each screen and walk through the doors. |
| `lose` | Stand still: the cinders and spikes use up the lives. |

## Sound

A bouncy C major tune, a jump sweep, a gem chime, a stomp, a hurt sweep and door and game-over jingles. The 64 KB Apple II edition is silent (no room).

Sound is on in the graphical editions; **M** mutes and unmutes it. The tune and the effects are the game's sound document `assets/sound/ledge.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host and in text editions. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster; adjust the document's tempo to taste.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The Commodore 64 edition keeps the classic single-voice tune because the program has too little room left below `$8800` (or the game is silent there). Original tunes only; not measured on hardware.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Nintendo NES

The pad walks, A jumps, Start pauses and Select restarts. Speed on the NES: 30 game steps a second, half the rate of the other editions. The art and colours are edited as on the other platforms; the four NES palettes are in `assets/data/nes.cmdata`. See the [NES guide](../../../../platforms/nes.md) for what has been tried.

![Ember Ledges on the NES](../../../../images/platforms/nes-ember-ledges.png)

## Game Boy and Game Boy Color

The view follows the climber; A or up jumps. See the [Game Boy guide](../../../../platforms/gameboy.md).

![Ember Ledges on the Game Boy](../../../../images/platforms/gameboy-ember-ledges-play.png)
![Ember Ledges on the Game Boy Color](../../../../images/platforms/gameboy-color-ember-ledges-play.png)

## Sega Master System

Pad walks, button 1 jumps, Pause pauses. Speed in Mesen: about 19 game steps a second. The stage is wider than the Game Gear screen, so there is no Game Gear edition. The colours are in `assets/palettes/palette.cmspal` (**Palette** editor). See the [Sega guide](../../../../platforms/sega.md).

![Ember Ledges on the Master System](../../../../images/platforms/sms-ember-ledges.png)

## Atari Lynx

The pad walks, A jumps and Option 2 starts again. The action games redraw only a few times a second and play slower than elsewhere. Colours are in `assets/palettes/palette.cmspal`. See the [Lynx guide](../../../../platforms/lynx.md) for what has been tried.

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

## Hercules and compact Macintosh

On these screens Ember Ledges runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **ledge_herc.cmsprites** (cells of 22 x 14 pixels) and **ledge_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.
