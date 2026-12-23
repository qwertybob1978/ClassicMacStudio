# Specification: Ridgefall (bump-mapped first-person shooter in a landscape)

A specification for an LLM or a developer to build the example game **Ridgefall**: a first-person shooter set in an open landscape of water, soil, hills and mountains, rendered with a height-field ("voxel") column renderer whose surface shading is **bump mapped**: the lighting of each ground point comes from the slope of the terrain, so ridges, banks and ripples catch the light. It is aimed at low-resolution VGA first (the style of the 320 x 200 height-field games of the mid 1990s), with reduced editions elsewhere. Read first: [editor-specs.md](../editor-specs.md) (section 1, the editor contract, and 1.7, game content lives in editable assets), [developerManual.md](../developerManual.md), [improvement-manual.md](../improvement-manual.md), [wysiwyg-editing.md](../wysiwyg-editing.md) and [game-progress.md](../game-progress.md). Back to the [game progress list](../game-progress.md).

All art and rules are original. The technique (height-field ray casting, slope shading) is a published, unpatented method; implement it from the description below.

## 1. Game design

* **Setting.** A survey pilot on foot crosses a river valley and a mountain range to reach an extraction point, destroying hostile turrets and drones on the way. The landscape is the star: a lake, a river with banks, soil flats, grassy hills, rocky mountains with snow lines.
* **Controls (keyboard, mouse and joystick through the Config editor):** `W`/`S` or up/down move, `A`/`D` or left/right turn, `Q`/`E` strafe, mouse or `R`/`F` look up and down (horizon shift), Space fire, `1` to `3` weapons, `Tab` map. Movement follows the ground (the camera height is the terrain height plus eye height; water slows the player and drains nothing).
* **Missions.** Three maps: *Lakeshore* (tutorial, 3 targets), *Ridgeline* (hills and mountains, 6 targets, drones), *Summit* (night, snow and fog, 8 targets, boss turret). A mission is won by destroying all targets and reaching the extraction marker; it is lost when health reaches zero or the time runs out.
* **Enemies and pickups:** stationary turrets and wandering drones (billboard sprites, 5 pre-scaled sizes), ammunition, health, a boost jar. Weapons: rifle (hitscan), grenade launcher (ballistic arc over the terrain), mine.
* **Endings:** `win` (all targets destroyed and extraction reached), `dead` (health 0), `timeup`, `quit`. Each has a key script for the Game Test panel (the `GameScriptCatalog` format), run on a small test map (64 x 64 cells, two targets) so a script ends in a few thousand frames.

## 2. Rendering technique (the part that must be exact and cheap)

### 2.1 Data

Per map two tables, both square, power-of-two sized and wrapping:

* `height[y][x]`: 8 bits, 0 to 255 (water level is a map constant, usually 60).
* `surface[y][x]`: 8 bits, `material (3 bits) | shade (5 bits)`. **The shade is the bump map**, baked by the exporter (section 2.3), so the runtime does no lighting at all.

Map sizes per platform: 256 x 256 (VGA), 128 x 128 (Amiga, Mac), 64 x 64 (reduced editions). The wrap is `& (size - 1)`.

Materials (a palette ramp each, 32 shades per ramp is more than needed; use 8 on small screens): water, wet sand, soil, grass, rock, snow. On a 256 colour palette a ramp is 8 to 16 entries and the material picks the ramp base; on 16 colours there are 3 shades per material (dither fills the rest).

### 2.2 The column renderer (front to back with a y-buffer)

For each screen column (`x` from 0 to `W-1`, one column = 2 screen pixels on 320-wide screens when speed demands):

1. Take the ray angle `a = view_angle + angle_offset[x]` from a precomputed table; the ray step `(dx, dy)` comes from `cos_tab[a]`, `sin_tab[a]` in 8.8 fixed point (one multiply per column, no per-step multiply).
2. March `z` from near to far in steps that **grow with distance** (level of detail: `dz = 1 + (z >> 5)`), up to the draw distance (96 to 128 cells on VGA, 64 on small screens).
3. At each step sample `h = height[(py>>8)&mask][(px>>8)&mask]` (nearest neighbour; no interpolation).
4. Project: `sy = horizon + ((camera_height - h) * proj[z] >> 8)`, with `proj[z]` a reciprocal table (`proj[z] = scale / z`, 16-bit), so the inner loop has no division.
5. If `sy` is above the current `ytop` of this column (nothing drawn higher yet), draw a vertical span from `sy` to `ytop` with the colour from `surface` via a palette lookup, then set `ytop = sy`. Stop the ray when `ytop <= 0`.
6. Fill the sky above the last `ytop` with a gradient (palette cycled, a single `memset`-style fill per column) and apply **distance fog** by shifting the shade index down by `z >> 4`.

Cost target: about 120 columns by 50 to 80 steps; on a 386 at VGA this gives 15 to 25 frames per second, on a 68020 Amiga with chunky-to-planar 8 to 12 frames per second at 160 x 100, and on the 68000 Mac Plus 2 to 4 frames per second at 128 x 80 in 1-bit dither.

### 2.3 Bump mapping (baked, free at run time)

The exporter (and the editor preview, with the same integer maths in C# and C) computes for each cell:

```
gx = height[y][x+1] - height[y][x-1]
gy = height[y+1][x] - height[y-1][x]
n  = clamp(((lx * gx + ly * gy) >> k) + ambient, 0, 31)    // light vector (lx, ly) from the map's light direction
shade = n                                                  // 5 bits
```

* `(lx, ly)` is the map's light direction (an angle chosen in the Terrain editor; for a day map low and from the side so slopes show relief). A second term adds a small noise bump (`bump_noise[(x*7+y*13)&255]`) for **fine detail on flat soil**, and for **water** the shade is `ripple_tab[(x + y + frame) & 15]` updated by **palette cycling the water ramp** (no per-cell work at run time) plus, optionally, a 2-frame animation of the height offset on water cells only.
* Material comes from the **material layer** painted in the Terrain editor (or derived by rules from height and slope: water below the water level, wet sand in a band above it, soil, grass on gentle slopes, rock on steep slopes, snow above the snow line).
* Result: lighting is a table lookup into `surface`. The mountains show lit and shadowed faces, the river banks show relief, and no multiplication is done per pixel at run time.

### 2.4 Billboard sprites and the weapon

Enemies, pickups and the extraction marker are billboards: 5 pre-scaled sizes per sprite (drawn in the Sprites editor as size 1 to 5, or scaled once at load), selected by distance, clipped against the column `ytop` buffer so they hide behind hills (depth test per column with the sprite's `z` against the ray's last `z`). The weapon sprite is a 2D overlay.

## 3. Content as editable assets (rule of editor-specs.md 1.7)

| Content | File | Editor |
|---|---|---|
| Terrain height and material per map | `assets/terrain/<map>.cmterrain` | **Terrain editor** (new, section 4) |
| Enemy, pickup and weapon art, scaled sizes | `assets/sprites/ridge.cmsprites` | **Sprites**, **Animation**, with the **tile matrix** for any tile-based HUD art |
| Palette ramps per material, sky and fog | `assets/sprites/ridge.cmspal` | **Palette** |
| Object placement (targets, enemies, pickups, start, extraction) | `assets/entities/<map>.cments` | **Entities** (placed on the terrain view) or the **Level editor** objects layer |
| Weapon and enemy stats, mission list, time limits, map light and water level | `assets/data/ridge.cmdata` | **Data** |
| Music and effects | `assets/sound/ridge.cmsound` | **Music designer** |
| Controls | `assets/config/ridge.cmcfg` | **Config** |

## 4. New editor: Terrain editor (`terrain`, `.cmterrain`)

The full specification is [terrain-editor.md](../editor-specs/terrain-editor.md); the summary for this game follows.

Registered as `EditorIds.Terrain` per the contract in editor-specs.md section 1: document model `Assets/TerrainDocument.cs`, tab `MainWindow.Terrain.cs` with a canvas control in `GameEditorControls.cs`, capability and default visibility in `EditorLayouts` for the new `GameProfile.Terrain3D` (detected by `ridge_engine.h` or the asset), exporter `terrain_<map>.h`, tests in `EditorLayoutTests` and `GameEditorsTests`, file open in `MainWindow.GameAssets.cs`.

### 4.1 Document `.cmterrain` (version 1)

```json
{ "version": 1, "size": 128, "waterLevel": 60, "snowLine": 200, "lightAngle": 45, "ambient": 12,
  "height": "<base64 of size*size bytes>", "material": "<base64 of size*size bytes, 0 = derive by rules>",
  "palette": "ridge", "seed": 1234 }
```

Validation: `size` is 64, 128 or 256; arrays have exactly `size*size` bytes; `waterLevel` and `snowLine` in range; the file is rejected, not repaired, on a mismatch. Documents are written with the shared `GameAssetJson` helpers.

### 4.2 UI

* **Top view** (height as grey or as the baked shaded relief, material colours as an overlay), zoom and pan, minimap for 256 x 256 maps, a cursor read-out of height, material and shade.
* **Brushes:** raise, lower, flatten to a value, smooth, noise, ramp (drag a line, make a slope), plateau; radius, strength and falloff; stroke is one undo step. **Material paint** (water, sand, soil, grass, rock, snow) with a "derive from height and slope" switch.
* **Generators:** fractal noise (diamond-square with a seed), erosion pass (a few iterations of thermal erosion in integers), river carving between two points, island mask. The generators must be integer and deterministic (the same seed gives the same terrain in the editor and in a test), and they reuse the Generator editor's LCG so recipes can also live in `.cmgen`.
* **Light and water controls:** light angle, ambient, water level and snow line sliders; the relief view updates live.
* **3D preview pane:** the same column renderer as the game (a C# port of the integer algorithm of section 2, tested to equal the C version on sample frames), with a camera you move with the keyboard, so the designer sees the landscape from the ground as the player will, including water palette cycling. This is the WYSIWYG view: what the preview shows is what the game draws.
* **Objects:** drop markers (start, extraction, targets, enemies, pickups) from the Entities document onto the map.
* **Validation panel:** start and extraction connected by walkable ground (slope below a limit, not water deeper than the wading depth), every target reachable, map size within the platform memory budget.

### 4.3 Exporter

`terrain_<map>.h` contains `static const unsigned char terrain_height[]`, `terrain_surface[]` (the baked material and bump shade), the constants `TERRAIN_SIZE`, `TERRAIN_WATER`, `TERRAIN_SNOW`, and the object lists. The shading integers are produced by the same function the editor preview uses (unit tests assert equality, section 6).

## 5. Platform editions and optimization

| Platform | Edition | Resolution and map | Notes |
|---|---|---|---|
| MS-DOS VGA (386+) | full | 320 x 200 (columns doubled to 160 when needed), 256 x 256 map, 256 colours | back buffer in system memory, one `rep movsd` per frame, palette ramps per material, `-5r` build |
| Amiga 1200 | full | 160 x 100 chunky to planar (c2p) or 5 bitplane 320 x 128, 128 x 128 map | blitter for the sky and weapon overlay, copper for the sky gradient |
| Mac II colour | reduced | 256 x 160 8-bit, 128 x 128 map | draw straight into the pixel map; no `CopyBits` per column |
| Mac Plus and compact Macs | reduced | 128 x 80 in 1-bit, ordered dither shade, 64 x 64 map | the frame is small, 2 to 4 fps; columns doubled horizontally |
| DOS CGA/Hercules | reduced | as Mac Plus | dither patterns pre-expanded to bytes |
| **Commodore 64 Ultimate** (`c64u`) | full, real time | multicolour 80 x 50 or 160 x 100 columns, adaptive by measured speed, 128 x 128 terrain in the REU or cartridge | turbo 8 to 16 MHz (frame rate to be measured on hardware); not offered on the `c64u-stock` profile. See [c64-ultimate.md](../platform-specs/c64-ultimate.md) |
| C64, C128 | **not offered** as real time | optional "step edition": one frame per move, 80 x 50 coarse blocks in 4 colours | decision recorded in `PortableGameTemplate.Fits` |
| Apple II, CP/M | **not offered** | | memory and speed |

Optimization rules (all are required, with reference to the [improvement manual](../improvement-manual.md)):

* No `long` and no division in the ray loop; every multiply is 16 x 8 into 16 bits or a table lookup (`proj[]`, `cos_tab[]`, `sin_tab[]`, quarter-square multiply where a product is needed).
* Distance-dependent step size and a draw distance cap; columns drawn at half horizontal resolution when the frame time exceeds the budget (an adaptive `RETRO_FRAME_BUDGET`, the same in the host and targets for tests: a fixed resolution in test builds so results are deterministic).
* Vertical spans are written with the platform's fastest fill (`rep stosb`/`stosd`, `move.l`, blitter) in the native format directly: no per-pixel `plot`.
* The baked `surface` table removes lighting at run time; water motion is palette cycling.
* Billboards are drawn after the terrain, nearest last, with per-column clipping against the `ytop` buffer; at most 8 on screen.
* Keep `static const` tables in the data segment; check the link map of every platform it is offered on (the budgets in editor-specs.md section 5).

## 6. Tests and acceptance

* **Host tests:** the C renderer on the host backend renders a fixed camera on a fixed map and equals a golden frame hash; the C# port used by the editor preview equals the C frame (a few sample poses); the bump shade function equals between the C# exporter and a C test; Terrain generators are deterministic for a seed; `.cmterrain` round trip and validation; each ending script reaches its ending on the test map.
* **Editor tests:** `EditorLayoutTests` for `GameProfile.Terrain3D` (Terrain, Sprites, Palette, Data, Entities, Sound, Config, Tests shown; Tiles, Track, Hex hidden), `GameEditorsTests` for the Terrain editor, workspace save and load round trip (editor-specs.md 1.7).
* **Emulator checks:** build and start on each platform it is offered on, move through water, over a hill and up a mountain, take screenshots of our own output (a ridge in light, a lake with palette-cycled water, the night map with fog), and record the measured frame rates in `docs/game-progress.md`.
* **Definition of done:** manual `docs/games/types/shooter/first-person/ridgefall.md`, README, user manual, developer manual, `game-progress.md`, `platforms-and-examples.md`, `games-overview.md` updated; the new editor documented in the user manual (step by step) and the developer manual (file format and renderer maths); all content original.
