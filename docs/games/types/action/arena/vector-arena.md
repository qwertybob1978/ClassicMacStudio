
# Vector Arena

Clear six asteroid waves with a rotating wireframe ship. A hit scores 100 points. You have three lives and a
short recovery period after each collision. The ship, shots and asteroids wrap at the edges.

![Vector Arena running with the host graphics backend](../../../../images/games/vector-arena.png)

## Create and play

1. Choose **New > Game > Vector Arena (graphics)**. The template is available for Mac, DOS, Amiga, C64/C128
   and the enhanced 128 KB Apple IIe. Select the corresponding graphics profile.
2. Use **Build & Run** to start a sortie. A and D rotate, W thrusts, S reverses thrust, and Space fires.
   The arrow keys follow the same directions. P pauses and Q or Esc quits where the backend provides Esc.
3. Clear all six waves to win. Collisions use up lives. In **Window > Tests**, run the win, lose and quit scripts.

## Waves

`assets/data/arena.cmdata` (table `waves`, Data editor) sets each wave: the number of rocks (up to 6), how fast they fall
and drift sideways, and whether a rock that is hit splits into two fragments. The first wave falls straight; drift starts
in the second, splitting in the fourth, and the sixth sends six fast rocks. Add or edit rows and rebuild.

## Sound

A driving minor tune, a laser shot, an explosion when a rock breaks, a hit when the ship is struck and short jingles for a cleared wave, the cleared arena and the lost ship. Sound is on in the graphical editions; **M** mutes and unmutes it. The tune and the effects are the game's sound document `assets/sound/vector_arena.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host and in text editions. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster. No audio was heard when this was written: the data were checked by rendering tests and the code by compiling, not by listening.

**Music edition.** Unchanged (single tune): it is drawing-bound, a fuller score would only slow the game. See the [voice budget](../../../../developerManual.md#music-and-voice-budget).

## Edit the models

Open ship.cmmesh or asteroid.cmmesh under assets/meshes in the Project tree. Change the outline in Mesh, then
save the document and choose **Export C**. The game uses mesh_ship, mesh_asteroid and mesh_ship_camera from
the generated headers. Rebuild to use your changes.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Commodore 128D and 128DCR, two screens

The dual screen edition shows the game on the 40-column screen and its instructions on the 80-column screen; F5 and F7
turn the pages. It needs a 16 MB REU and runs from its cartridge image. Edit the pages in `assets/manual/manual.cmmanual`
and, for the C128DCR bitmap pages, the pictures in `assets/sprites/manual_art.cmsprites` (see the
[user manual](../../../../userManual.md#dual-screen-c128d-and-c128dcr)).
