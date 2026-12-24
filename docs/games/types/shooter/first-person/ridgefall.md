# First person shooter in a landscape

**Ridgefall** is an original first person shooter on height-field landscapes: water, soil, hills and mountains, with the
light on every ground cell worked out from its slope (bump mapping) and baked into a table, so it costs nothing while
playing. You are a survey pilot on foot: destroy the turrets, then reach the beacon.

| Ridgeline | Summit (night) |
|---|---|
| ![Ridgefall, second mission, MS-DOS VGA in DOSBox](../../../../images/ridgefall-dos-vga.png) | ![Ridgefall, night mission, MS-DOS VGA in DOSBox](../../../../images/ridgefall-dos-summit.png) |

## Play

| Key | Action |
|---|---|
| W / S or Up / Down | walk forward / back |
| A / D or Left / Right | turn |
| Q / E | step sideways |
| R / F | look up / down |
| Space | fire |
| 1, 2, 3 | rifle, grenade launcher, mine |
| Tab | map |
| Esc | quit |

* **Missions.** Lakeshore (3 turrets), Ridgeline (6 turrets and drones), Summit (night, snow, 8 turrets). A mission is
  won when every turret is down and you stand on the beacon; it is lost when health reaches zero or time runs out.
* Water halves your speed; deep water and cliffs cannot be passed. Ammunition, health and a boost jar lie on the map.

## Platforms

| Platform | State |
|---|---|
| MS-DOS, VGA profile (386 or better) | offered: mode 13h, 160 x 200 view doubled to 320 x 200 |
| MS-DOS, Hercules and CGA | not offered. The 1-bit front end in `ridge_dos.c` (`-dGFX_HERC`, `-dGFX_CGA2`) runs in DOSBox at 14 and 18 frames a second (`cycles=25000`), but it dithers the colour sprites; 1-bit editions need art drawn for those screens first |
| Amiga 1200 | not offered: too slow. See below |
| Atari ST/STE, Archimedes, Macintosh, C64 Ultimate | not offered: no edition built yet |
| C64, C128, Apple II, CP/M | not planned as real time (memory and speed) |

**Amiga measurement.** A trial front end (160 x 100 doubled to 320 x 200, 256 colours, `WriteChunkyPixels`) was run in
WinUAE and not kept. On an A1200 with chip memory only it reached 0.7 frames a second: about 0.3 s a frame for drawing
and 1 s for the chunky to planar conversion. An A4000 profile (68040) reached 3.4 frames a second, on a busy host. A
playable edition needs its own chunky to planar routine, assembler in the ray loop and fast memory. (A program started
by the IDE's start-up script must call `SetChipRev` itself to get AGA modes.)

Frame rates of the VGA edition in DOSBox 0.74 with the self-running mode, mission 1: 5 frames a second at
`cycles=8000`, 16 at `cycles=25000`, 18.5 at `cycles=max` on the test computer. These are emulator figures; nothing has
been timed on real hardware or in PCem.

## Start it

**File > New > Game**, platform MS-DOS, profile **386 VGA**, template **Ridgefall**, then **Build and Run**.
To run from DOS: `RIDGE` (`/M:2` starts at mission 2, `/T:10` plays by itself for ten seconds and writes `RIDGE.LOG`).
The program needs `MAP1.DAT` to `MAP4.DAT` beside it; a floppy image made by the IDE contains them.

## What you can change

Everything the game shows is in `assets/`; the build turns it into `src/ridge_data.h` and `build/MAPn.DAT`.

| File | Content | Editor |
|---|---|---|
| `assets/terrain/*.cmterrain` | heights, materials, light, water level, objects | Terrain ([how](../../../../userManual.md#editing-a-landscape)) |
| `assets/sprites/ridge.cmsprites` | turret, drone, pickups, weapons (colour 15 is transparent) | Sprites |
| `assets/palettes/ridge.cmspal` | the colours of water, sand, soil, grass, rock, snow and the sky | Palette |
| `assets/data/ridge.cmdata` | health, eye height, speed, weapons, enemies, mission times and light, billboard heights | Data |
| `assets/charsets/ridge.cmchars` | the letters of the head-up display | Charset |

`range.cmterrain` is the fourth, small map used by the tests; it is not part of the three missions.

## How it is built

* `src/retro_terrain.c`: the column renderer. For each of 160 columns it walks a ray from near to far and draws only
  what rises above the highest point drawn so far. Integer arithmetic only.
* `src/ridge_engine.h`: movement, weapons, turrets, drones, billboards and the head-up display, without platform code.
* `src/main.c`: the DOS front end (screen, palette, keyboard, map loading).

The Tests pane does not run Ridgefall; its four endings (win, dead, out of time, quit) are played by the Core tests
with the engine compiled on the host.
