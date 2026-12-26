# Sokoban puzzle

**Depot Shift** is an original crate-pushing game. Push each crate onto a
marked goal. You can push one crate at a time and cannot pull it. A crate
against a wall or in a corner can leave the puzzle unsolvable.

Choose **Game → Depot Shift** in New Project, then **Build & Run**.

- **WASD** moves the worker. **U** undoes a move or push, up to 64 moves back.
- **R** resets the current level. **N** advances after all crates are on goals.
- **Q** quits. The HUD counts moves and pushes separately.

The pack has twelve original levels in rising difficulty: **Crosswind**, **Side Door**, **Fork Lift**,
**Loading Bay**, **Split Aisle**, **Back Office** (the first with three crates further on), **Cross Docks**, **Tight Shelf**,
**Night Shift**, **Long Haul**, **Cold Store** and **Final Audit** (four crates). The shortest solutions grow from 9 moves
to more than 60; a test solves every level with the editor's own solver. Text-mode targets use `@` for the worker, `$` for a crate,
`.` for a goal, and `*` for a crate on a goal. The native graphics backends
draw the same board with tile and worker sprites.

## Edit and validate levels

The project opens `depot.cmdata` in the **Data** tab. Each level is one row of
the `levels` table. Name the level and enter seven strings of nine characters in
`r0` through `r6`. Use spaces for empty floor, `#` for walls, the glyphs above,
and `+` for a worker on a goal. Each level needs one worker and equal,
nonzero numbers of crates and goals.

Click **Validate** to check the board layout and run the bounded puzzle
solver. If the search limit is reached, the check reports an inconclusive
result. Click **Save** for the editable pack, then **Export C** to update
`depot_data.h` before rebuilding.

## Graphical version

Choose **Depot Shift (graphics)** in the New Project wizard to get the same
rules with tile art instead of characters. The board is drawn with 16×16 cells
made from the 8×8 art in `retro_art.h` (wall, floor, goal ring, crate, crate
on goal, worker), shown here from the host test backend. Controls, levels and
the Data tab are unchanged. The art is also stored as `depot.cmsprites` in the
project, so you can repaint it in the **Sprites** editor and copy the rows back
into `retro_art.h`.

![Depot Shift, level 1](../../../../../tutorial/games/puzzle/logic-and-spatial/sokoban-puzzle/host/depot-shift_1.png)
![Depot Shift, level 1 solved](../../../../../tutorial/games/puzzle/logic-and-spatial/sokoban-puzzle/host/depot-shift_2.png)

The graphical template is offered on Mac, DOS (VGA mode 13h, CGA 320, CGA 640
and Hercules), Amiga, C64 and Apple II once the platform has its
`retro_gfx_<platform>.c` backend; CP/M stays text only.

## Endings and test scripts

The Tests pane (Window > Editors > Tests) generates one control script per ending of this game and runs it headless on
the host backend (`depot-shift`). Each script is a `.cmtest` file in `assets/tests` with the key steps and an assertion that the
game ended with that ending id.

| Ending | How the generated script reaches it |
|---|---|
| `win` (all levels cleared) | The level-pack solver's shortest solution for every level, with `n` between levels. |

The script is rebuilt from `assets/data/depot.cmdata` each time, so it follows your own levels. A level with no
solution makes the generator skip the script, which is also how you notice it.

## Sound

A gentle looping tune in F with a push thud, an undo blip, a reset slide and a short jingle when a level is clear.

Sound is on in the graphical editions; **M** mutes and unmutes it. The tune and the effects are the game's sound document `assets/sound/depot.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host and in text editions. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster; adjust the document's tempo to taste.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects; on the Commodore 64 it plays three tune tracks (bass, lead and arpeggio or echo) on the SID, with effects on the shared voice. The Commodore 64 Ultimate may use more SIDs through the song's SID count (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The tunes are original and arranged by the Music designer's arranger; they are not measured on hardware.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. A 22-column character edition runs on the VIC-20 with +8 KB or +32 KB. On Atari and Spectrum the art tables are written from `depot.cmsprites` when you save. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Nintendo NES

The pad moves, B undoes, Select resets the level and Start goes to the next one. Speed on the NES: full speed. The art and colours are edited as on the other platforms; the four NES palettes are in `assets/data/nes.cmdata`. See the [NES guide](../../../../platforms/nes.md) for what has been tried.

![Depot Shift on the NES](../../../../images/platforms/nes-depot-shift.png)

## Game Boy and Game Boy Color

B undoes, Start restarts the level and the cleared level is kept in cartridge RAM. See the [Game Boy guide](../../../../platforms/gameboy.md).

![Depot Shift on the Game Boy](../../../../images/platforms/gameboy-depot-shift-play.png)
![Depot Shift on the Game Boy Color](../../../../images/platforms/gameboy-color-depot-shift-play.png)

## Sega Master System and Game Gear

Pad moves, button 2 undoes, button 1 with Start resets the level, Start goes to the next one. On a Master System, Start is the Pause button. Speed in Mesen: about 37 game steps a second on the Master System, 40 on the Game Gear. The colours are in `assets/palettes/palette.cmspal` (**Palette** editor). See the [Sega guide](../../../../platforms/sega.md).

![Depot Shift on the Master System](../../../../images/platforms/sms-depot-shift.png)

![Depot Shift on the Game Gear](../../../../images/platforms/gamegear-depot-shift.png)

## Atari Lynx

The pad moves, B undoes, Option 2 resets the level and Option 1 goes to the next one. Colours are in `assets/palettes/palette.cmspal`. See the [Lynx guide](../../../../platforms/lynx.md) for what has been tried.

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

![depot-shift on the Mega Drive](../../../../images/platforms/megadrive-depot-shift-play.png)

## Hercules and compact Macintosh

On a Hercules card and on a Macintosh Plus, SE or Classic the graphical edition uses the whole screen with its own
1-bit pictures. Edit them in **depot_herc.cmsprites** (44 x 28 pixels each) and **depot_mac.cmsprites** (32 x 28),
press **Save dataset** and build; pixel colour 1 is lit. Keep the seven pictures in order.

## Commodore 128D and 128DCR, two screens

The dual screen edition shows the game on the 40-column screen and its instructions on the 80-column screen; F5 and F7
turn the pages. It needs a 16 MB REU and runs from its cartridge image. Edit the pages in `assets/manual/manual.cmmanual`;
on the C128DCR they are 640 x 200 bitmaps with the pictures of `assets/sprites/manual_art.cmsprites` (see the
[user manual](../../../../userManual.md#dual-screen-c128d-and-c128dcr)).
