# Metro Planner

Zone, build and run a small city on a 32 x 18 tile map. Roads, power, taxes, services and disasters follow a
monthly, integer-only simulation driven by a seeded generator, so every run with the same seed and the same
inputs plays out identically. The names, art and rules are original.

Targets: Mac, DOS and Amiga. Commodore 64/128 and Apple II are not offered because the code and tables do not fit
the C64 graphics memory limit ($8800) or the 128 KB Apple IIe layout; CP/M has no graphics.

| Mac Plus | DOS | Amiga 1200 |
|---|---|---|
| ![Mac](../../../../images/games/metro-planner-mac.png) | ![DOS](../../../../images/games/metro-planner-dos.png) | ![Amiga](../../../../images/games/metro-planner-amiga.png) |

## Create and play

1. Choose **New > Game > Metro Planner (graphics)** and a Mac, DOS or Amiga graphics profile, then **Build & Run**.
2. Move the cursor with W A S D. Space uses the selected tool, E bulldozes, keys 1 to 9 and 0 pick a tool
   (house, shop, factory, road, power line, power plant, park, police, fire station, bulldozer).
3. N advances one month, P runs or pauses the clock, + and - change the tax rate, V cycles the overlays
   (power, pollution, crime, land value), M mutes the sound, Q quits. After an ending, R restarts and C loads the next city.
4. On DOS the mouse works too: hover moves the cursor, the left button uses the tool, the right button clears, and the
   toolbar and the help row are clickable.

## Cities

Each city has land of its own: **Green Valley** (a winding river, goal 400), **Harbor Bay** (a wide bay to the east,
700), **Dry Plains** (open ground and two water holes, 1000, more disasters) and **Twin Rivers** (two rivers that meet,
little room, 1200, the most disasters). The `terrain` table of `metro.cmdata` holds 18 rows per city, in the order of the
`scenarios` table.

## Rules

Each month: power and road connection are recomputed (flood fill from plants, limited by plant capacity), pollution, crime
and land-value maps are updated, R/C/I demand is computed from jobs, housing and tax, zones grow or burn, a disaster may
strike (fire 70 %, flood 30 %), then taxes come in and upkeep is paid. Zones need power and a road within one tile;
higher levels need land value (`need2`, `need3`), low pollution and low crime.

Approval is `100 - tax * 4 - (pollution + crime) / 8 - traffic jam - unemployment / 4`.

| Ending | Condition |
|---|---|
| Win | Population reaches the scenario goal with positive funds |
| Bankrupt | Funds fall below minus `debt_limit` |
| Dismissed | Approval stays below `approval_floor` for `dismiss_months` months |
| Quit | Q or Esc |

## Edit the rules

Open `assets/data/metro.cmdata` in the Data editor. Tables: `tools` (cost, upkeep, radius), `tuning` (one row of
26 values: power capacity, zone sizes, tax model, land-value gates, debt limit, approval floor, month length),
`scenarios` (name, start funds, goal, disaster rate, seed, growth) and `terrain` (18 text rows of 32 characters:
`.` grass, `~` water, `T` forest). Export C to regenerate `metro_data.h`. Art is `assets/sprites/metro.cmsprites`
(33 tiles) and sound is `assets/sound/metro.cmsound` (click, build, alarm, error, two jingles and a looping tune).

## Sound

A calm city tune, a click, a build chime, an alarm and an error buzz, plus a jingle when the city thrives and one when it falls. The shared
sound layer plays them on the PC speaker (DOS), Paula (Amiga) and the Sound Manager (Mac). Sound is on in the graphical editions; **M** mutes and unmutes it. The tune and the effects are the game's sound document `assets/sound/metro.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host and in text editions. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster. No audio was heard when this was written: the data were checked by rendering tests and the code by compiling, not by listening. (The old `metro_sound.h` and `metro_snd.h` are gone; the game uses the shared layer.)

**Music edition.** Unchanged (single tune): it is not offered on the Commodore 64 and has no Amiga edition with spare time. See the [voice budget](../../../../developerManual.md#music-and-voice-budget).

## Tests

In **Window > Tests** run the generated scripts: win (45 months of a built-up city, population 400), bankrupt (13 power
plants), dismissed (tax raised to 20 %) and quit. The engine exposes `test_endings[]`, `test_ending()` and `test_dump()`
under `RETRO_TEST_HOOKS`.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K. Not on the Atari: it overflows the 32 KB below the graphics screen. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Hercules and compact Macintosh

On these screens Metro Planner runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **metro_herc.cmsprites** (cells of 22 x 14 pixels) and **metro_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.
