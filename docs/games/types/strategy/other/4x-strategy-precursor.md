# 4X strategy precursor

**Watershed Councils** is an original two-faction strategy game. The River
Assembly and the Highland League share a basin. Explore beyond your capital,
found towns, grow their economies, and decide whether to win through
development or capture the League's capital.

## Play

Select **Game** and **Watershed Councils** in New Project. Use Build & Run.
On a C128 CP/M disk, name the project `Water` and run `WATER` from the disk.

- **WASD** moves your selected unit. **G** cycles through your units. The
  selected unit is marked `@`, other friendly scouts and guards are `S` and
  `G`, and enemy units in sight are `!`.
- **F** spends four gold and consumes the selected scout to found a town.
  The scout needs movement left, land that can support a town, and space
  away from other towns. **N** recruits a scout for four gold. **B**
  recruits a guard for seven. The capital must have an empty tile.
- **R** changes your first research choice. Agriculture increases food
  production, and metalworking strengthens combat. **E** collects food,
  gold, and science, gives the rival a turn, and restores your movement.
- Towns are `C` and `X`. Unexplored tiles are `?`. Water `~` is impassable,
  woods `*` and ridges `^` cost extra movement, and meadow `+` grows food
  faster. Guards fight by moving into enemy units or settlements. Scouts
  cannot attack. Combat accounts for terrain and research.
- Capture the rival capital, or control three towns and complete both
  advances. Protect your capital and win within 30 turns. **1** restarts
  and **Q** quits.

For an opening based on development, move the first scout east twice and
found a town. End the turn, recruit a scout, and end the turn again to give
it movement. Move the new scout north and east, then found your third town.
Continue ending turns to complete research while your guard protects the
capital.

## Edit the map

Opening the project loads `watershed.cmhex` in the **Map** tab. To reopen it, double-click the map under **Project Explorer → Resources → Other assets**.
Change terrain, roads, starting counters, capital positions, fog, or the
turn limit. Click **Save** to update the scenario file and **Export C** to update `watershed_map.h`. Then rebuild.
Use the C identifier `watershed`, a square grid up to 16×9, the existing
terrain and unit ordering, and the first scenario with one capital objective
per faction. Put each faction's starting counters and capital on passable
land. The game uses its own settlement, combat, and development rules. Place
starting counters directly in the first scenario with arrival turn zero.

## Graphical version

**Watershed Councils (graphics)** draws the basin from terrain tiles (plain,
forest, ridge, water, meadow), a dithered fog tile for unexplored land, 16×16
town tiles and 16×16 unit sprites; the selected unit gets a yellow frame. The
map still comes from `watershed.cmhex`, so Map-tab edits carry over. The art is
in `retro_art.h` and `watershed.cmsprites`.

![Watershed Councils, opening turn](../../../../../tutorial/games/strategy/other/4x-strategy-precursor/host/watershed-strategy_1.png)
![Watershed Councils, scouting](../../../../../tutorial/games/strategy/other/4x-strategy-precursor/host/watershed-strategy_2.png)

## Endings and test scripts

The Tests pane (Window > Editors > Tests) generates one control script per ending of this game and runs it headless on
the host backend (`watershed-strategy`). Each script is a `.cmtest` file in `assets/tests` with the key steps and an assertion that the
game ended with that ending id.

| Ending | How the generated script reaches it |
|---|---|
| `conquest` | Select the guard (`g`) and march it along the shortest road to the rival capital, ending the turn every second step. |
| `prosperity` | Found towns, research with `r` and train units until three towns and both advances are held. |
| `capital-lost` | End turns without defending: the rival guard takes your capital in year 8. |
| `year-limit` | Recruit guards, fend off every rival wave and survive until year 31 (the turn limit). |

## Sound

A slow tune in D dorian, soft select clicks, a build rise for towns, units and the end of a turn, an alert, a clash for lost units, and a fanfare or defeat jingle at the end. The Apple II and Commodore 64 editions have no room for the sound code and stay silent.

Sound is on in the graphical editions; **M** mutes and unmutes it. The tune and the effects are the game's sound document `assets/sound/watershed.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host and in text editions. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster; adjust the document's tempo to taste.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The Commodore 64 edition keeps the classic single-voice tune because the program has too little room left below `$8800` (or the game is silent there). Original tunes only; not measured on hardware.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Hercules and compact Macintosh

On these screens Watershed Councils runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **watershed_herc.cmsprites** (cells of 22 x 14 pixels) and **watershed_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.
