# Pseudo-3D racing

**Sunset Circuit** is an original pseudo-3D racing game (the `RACING_P3D` archetype, in the spirit of the arcade
classics of the 1980s). Race three laps of a coastal circuit against four rivals, pass the checkpoints before the
clock runs out and finish on the podium.

- **A** / **D** steer (each press moves the wheel one notch, it eases back to centre by itself), **W** gives gas (it stays
  on), **S** brakes, **X** lets go of the gas and centres the wheel, **P** pauses, **R** restarts, **Q** quits.
- Keep the car on the tarmac: the grass slows you down hard and a roadside palm, sign or billboard is a crash (the car
  is shaken, loses speed and is put back on the road). Four crashes wreck the car.
- The time limit starts at 45 seconds and every checkpoint adds 6 seconds. Time is counted in frames, so a slow machine
  plays the same race, only longer.
- The HUD shows speed (**SPD**), time left (**TIME**), lap (**LAP**) and position (**POS**).

| Amiga 1200 (WinUAE) | Commodore 64 (VICE) |
|---|---|
| ![Sunset Circuit on an Amiga 1200](../../../../images/games/sunset-circuit-amiga-1200.png) | ![Sunset Circuit on a Commodore 64](../../../../images/games/sunset-circuit-c64.png) |

| DOS, VGA (DOSBox-X) | Macintosh Plus (Mini vMac) |
|---|---|
| ![Sunset Circuit in DOS VGA](../../../../images/games/sunset-circuit-dos-vga.png) | ![Sunset Circuit on a Macintosh Plus](../../../../images/games/sunset-circuit-mac-plus.png) |

## Platforms

Sunset Circuit exists only as a graphical template (`+gfx`): it needs the frame loop of `retro_gfx.h`. It is offered on
the Macintosh, DOS (VGA, CGA, Hercules), the Amiga and the Commodore 64. It is not offered on the Apple II (the program
would need about 1.7 KB more than the 128 KB profile leaves for it) or on CP/M. Start it with **File -> New -> Game** and
choose the template on the last wizard page, then **Build and Run**.

There are two renderers, chosen at build time (`RACE_REDUCED`):

| Edition | Machines | Road |
|---|---|---|
| Full | DOS (all cards), the host test build | Scanline road of 2-line bands drawn with fills, hills, rivals and objects in three sizes, six rival cars and up to 16 sprites |
| Reduced | Commodore 64, Amiga, Macintosh | Road drawn from 8 x 8 tiles in 13 bands, no hills, two rivals and five roadside objects visible at a time, two game steps per picture |

The Commodore 64 edition runs at only a few pictures per second (the 6502 spends most of a frame on the projection and
the sprites); the race itself still moves at the right pace because two steps are made per picture, but it looks like a
slide show next to the other machines.

## How it is built

The road is projected scanline by scanline from the track tables, with integer arithmetic only. A line `k` below the horizon
(1 at the horizon, up to 104 at the bottom of the screen) shows the road `RACE_ZK / k` sixteenth slices ahead; its half
width is `hw0 * k / 104`. Walking from the camera outwards the curve of the segment under each band is added to the
heading and the heading to the sideways offset (so curves bend the far road), and the hill is added to the height. A
car or object at distance `d` and lateral position `lat` is placed with the same tables (`race_screen`) and drawn as a
sprite of three sizes by distance. Everything runs in `race_tick` (one frame) with positions in sixteenths of a slice and
sideways positions in 1/1024 of the road half width, so there is no floating point and the game is deterministic.

Rival cars follow a simple pilot: every fourth frame each one chooses a lane, brakes behind a slower car and steers round
it, and they bump when they touch. Checkpoints sit at the end of the segments you list in the Track editor; passing one adds
`bonus_time` seconds. The race ends on the podium when you cross the line of the last lap in the top `podium` places.

## Editors for this game

| Editor | What it holds |
|---|---|
| Track | `assets/tracks/race.cmtrack`: 14 segments (length, curve, hill), roadside objects (palm, sign, billboard), checkpoints, laps, rival cars with speed and lane. Exported to `src/race_track.h` at build time (see the developer manual) |
| Sprites | `assets/sprites/race.cmsprites`: road stripe tiles, the player car, rival cars in two liveries and three sizes, roadside objects, crash spark |
| Data | `assets/data/race.cmdata`: table `tuning` (`start_time`, `bonus_time`, `top_speed`, `accel`, `drift`, `podium`, `crashes`) exported to `race_data.h` |
| Palette, Sound | colours and sound effects (`assets/sound/race.cmsound`: tune, effects and jingles, see Sound) |

Object names that contain `sign` or `board` are drawn as signs and billboards, every other name as a palm. A track can
have up to 4095 slices, 200 objects (12 per segment), and its cars are listed in the order of the starting grid.

## Sound

A driving minor synth tune, an engine rev when you press the throttle, a start sound, a checkpoint chime, a thud for a bump, a crash, a brake screech, and jingles for a finished lap, the finish on the podium and a lost race. Sound is on in the Mac, Amiga, DOS and Commodore 64 builds; **M** mutes and unmutes it. The tune and the effects are the game's sound document `assets/sound/race.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host. The tempo is counted in screen frames (written for 50 Hz). The sound code costs about 1.2 KB on the Commodore 64 (about 1.1 KB of room is left below the graphics memory). No audio was heard when this was written: the data were checked by rendering tests and the code by compiling, not by listening.

**Music edition.** Unchanged (single tune): the racing loop is drawing-bound on both machines. See the [voice budget](../../../../developerManual.md#music-and-voice-budget).

## Endings and test scripts

The Tests pane generates one control script per ending and runs it headless on the host backend (`sunset-circuit`).
Each script is a `.cmtest` file in `assets/tests`.

| Ending | How the generated script reaches it |
|---|---|
| `win` | Hold the gas and steer round the curves for three laps; finish in the first places. |
| `timeup` | Do nothing at the start line until the clock runs out. |
| `place` | Drive the whole race slowly enough to finish, but behind the podium (fifth or fourth place). |
| `wrecked` | Leave the road into the roadside objects until the crash limit is used up. |

Changing `race.cmdata` or the track can move the finishing order, which the Tests pane then shows as a failed script.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

## Hercules and compact Macintosh

On these screens Sunset Circuit runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with cars and roadside
objects of its own, a black sky and road, a shaded verge and striped kerbs. Edit the pictures in
**race_herc.cmsprites** (cells of 22 x 14 pixels) and **race_mac.cmsprites** (16 x 14); 0 is black, 1 is lit and 2 is
transparent.
