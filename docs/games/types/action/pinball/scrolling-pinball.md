# Scrolling pinball

**Orbit Pinball** is an original pinball table (the `PINBALL` archetype). The table is three screens tall; the view
follows the ball up and down. You have three balls. Light the three top lanes for a bonus multiplier (up to 5x), knock down
the bank of three drop targets, shoot the left orbit and the right bonus lane, hit the bumpers and slingshots, and keep the
ball away from the drain. When the third ball is lost the game is over: reaching the goal score on the panel wins, a lower
score loses.

- **A** (or the left cursor key, or **Z**) is the left flipper, **D** (right cursor key, **M**) the right flipper. A flipper
  stays up for a few frames after each key event, so key repeat holds it up.
- **Space** (or **E**) pulls the plunger: hold it to charge (the bar on the panel fills), let go to launch. A tap is a
  gentle shot, a full charge a hard one. Each ball starts in the plunger lane.
- **W** or **S** nudges the table. Nudge once or twice to free a ball; nudge four times in a row and the table **tilts**:
  the flippers go dead and the ball drains without a bonus.
- **P** pauses, **R** starts a new game, **Q** quits.

Scoring (all numbers are in the `scores` table and are multiplied by the current multiplier): bumper 100, slingshot 25,
drop target 500, a lane 250, the whole drop-target bank 3000, the left orbit 1000, the right bonus lane 750. Each of them also
moves the **bonus** up one or two steps; the `bonus` table turns the step (0..9) into the bonus paid when the ball drains
(0 to 10000, times the multiplier). Lighting all three top lanes raises the multiplier; so does clearing the drop targets.
**Skill shot:** while the ball waits in the plunger lane one of the three top lanes blinks; shoot the ball into that lane
within a few seconds after the launch for a 1500 point award. **Ball save:** the first ball that drains within 15 seconds of
a launch is given back once, without losing a ball.

![orbit-pinball on an Amiga 1200](../../../../images/games/orbit-pinball-amiga-1200.png)
![orbit-pinball on an Amiga 1200, flippers](../../../../images/games/orbit-pinball-amiga-1200-flippers.png)

| MS-DOS (VGA, DOSBox-X) | Macintosh Plus (Mini vMac) |
|---|---|
| ![orbit-pinball on DOS VGA](../../../../images/games/orbit-pinball-dos-vga.png) | ![orbit-pinball on a Mac Plus](../../../../images/games/orbit-pinball-mac-plus.png) |

## Platforms

Orbit Pinball exists only as a graphical template (`+gfx`): it needs the frame loop of `retro_gfx.h`. It is offered on the
**Macintosh** (all profiles), **MS-DOS** (VGA, CGA, Hercules) and the **Amiga**. It is **not** offered on the Commodore 64,
the Apple II or CP/M: the 32-bit fixed point physics and the 24 x 72 cell table need about 27 KB of code and tables, which
does not fit the C64 (program, BSS and tile tables must end below `$8800`) or the Apple II 128 KB layout (cc65 reports the
code area overflowing by 2 KB), and CP/M has no graphics backend. Start it with **File -> New -> Game**, choose
*Orbit Pinball (graphics)* on the last wizard page, then **Build and Run**.

## The table is data

Everything about the table lives in one data set, `assets/data/pinball.cmdata`, which the **Data** editor opens (it is
exported to `src/pinball_data.h` when you build):

| Table | Rows | What it holds |
|---|---|---|
| `rows` | 72 | the tile map: one 24 character string per cell row (`' '` felt, `.` felt with a star, `#` solid, `W` wall, `\|` rail) |
| `segs` | 44 | line segments the ball bounces off: `x1 y1 x2 y2` in pixels (the table is 192 x 576), `kind` (0 wall, 1 rail, 2 left slingshot, 3 right slingshot, 4 drop target, 5 one-way gate) and `arg` (the drop target number) |
| `bumpers` | 6 | pop bumpers: centre `x y` and radius `r` (they are drawn as 2 x 2 tiles, so keep the centre on a multiple of 8) |
| `lanes` | 5 | rectangles that sense the ball: `kind` 0 top lane (`arg` 0..2), 1 orbit, 2 bonus lane |
| `flippers` | 2 | pivot `x y` and `side` (0 left, 1 right) |
| `tuning` | 1 | balls, gravity, sub-steps, restitution, bumper and slingshot kick, flipper hold and power, plunger, ball save, tilt limit, skill window and the goal score |
| `scores`, `bonus` | 1 and 10 | the points per event and the bonus table |

The **tile map** is what is drawn; the **segments** are what bounces the ball. The map was made from the segments (solid
cells are the cells outside the table), so when you move a wall edit both: a segment in `segs` and the cells of `rows` around
it. Slingshots, drop targets, bumpers and lane lights are drawn from their own tables, so those need no map change. Save,
then **Build and Run**.

Tuning hints: `gravity` is in 1/256 pixel per frame squared (12 is a slow, floaty table, 16 a fast one); `wall_rest` is the
bounce of walls out of 256; raise `flip_power` for stronger shots; `target_score` is the goal for the win ending.

## How it is built

`pinball_engine.h` is a pure frame stepper like the other real-time games. Positions and speeds are 32-bit values in 8.8
fixed point (1/256 pixel), so there is no floating point anywhere and a game is **deterministic**: the same keys on the same
frames always give the same game (that is what makes the test scripts possible). Each frame is cut into `substeps` steps
(4 by default). In a step the ball moves by its speed divided by the sub-steps and is pushed out of every segment and circle
it overlaps (the closest point on the segment, ball radius 3); its speed is reflected about the contact normal with the
restitution of the surface, and bumpers, slingshots and a flipper swinging up add a kick. A step never moves the ball
further than its radius, which is why a thin wall cannot be tunnelled through even at the top speed of 11 pixels per frame.
A flipper is a segment whose angle moves in quarter steps from rest to up; while it swings up the speed of its surface at the
contact point (growing with the distance from the pivot) is added to the bounce. The camera moves in whole cell rows to keep
the ball in the middle of the view; the tile map is drawn from a shadow of the screen, so only changed cells are redrawn.

## Editors for this game

| Editor | What it holds |
|---|---|
| Data | `assets/data/pinball.cmdata`: the table, tuning, scores and bonus table (see above) |
| Sprites | `assets/sprites/pinball.cmsprites`: felt, walls, rails, bumpers (lit and unlit), targets, lane lights, ball, plunger and the flipper poses (3 poses, left and right, 4 x 3 tiles each) |
| Sound | `assets/sound/pinball.cmsound`: one effect per table event and the looping tune (see below) |
| Tiles, Palette | tile art and colours |

## Sound

`pinball.cmsound` holds ten effects named after the table events: `flipper`, `bumper`, `sling`, `target`, `lane`, `launch`,
`drain`, `bonus`, `tilt` and `skill`, and a looping chip tune: a staccato pulse lead, a triangle bass and a noise hi-hat over
two bars in C major and an answer in A minor. Open it in the Sound editor to hear and change it. The engine reports the
current event in `pin_sfx` (`PIN_SFX_*` in `pinball_engine.h`) and `pinball_main.c` plays the matching effect through the
shared sound layer (the flippers play `flipper` on every press). Sound is on in the graphical editions; **X** mutes (M is a flipper key) and unmutes it. The tune and the effects are the game's sound document `assets/sound/pinball.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host and in text editions. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster. No audio was heard when this was written: the data were checked by rendering tests and the code by compiling, not by listening.
Only the first lead channel is played; the bass and hi-hat channels are in the document for other tools.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The Commodore 64 edition keeps the classic single-voice tune because the program has too little room left below `$8800` (or the game is silent there). Original tunes only; not measured on hardware.

## Endings and test scripts

The Tests pane (Window > Editors > Tests) generates one control script per ending of this game and runs it headless on the
host backend (`orbit-pinball`). Each script is a `.cmtest` file in `assets/tests` with the key steps and an assertion that
the game ended with that ending id.

| Ending | How the generated script reaches it |
|---|---|
| `win` | A flipper bot plays all three balls and the final score is at or above the goal (`tuning.target_score`). |
| `lose` | Plunge the three balls and never touch a flipper: the game is over below the goal. |
| `quit` | Launch the first ball, play a few seconds and press **Q** during the ball. |

The scripts follow the data: if you change the table or the tuning a script can stop reaching its ending, which is what
the Tests pane is there to show.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K. Not on the Atari: it overflows the 32 KB below the graphics screen. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

## Hercules and compact Macintosh

On these screens Orbit Pinball runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **pinball_herc.cmsprites** (cells of 22 x 14 pixels) and **pinball_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.
