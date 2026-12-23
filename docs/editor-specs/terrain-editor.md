# Specification: Terrain editor (`terrain`, `.cmterrain`)

A WYSIWYG editor for height-field landscapes: the ground of the bump-mapped first-person game [Ridgefall](../game-specs/bump-mapped-fps.md), flight and driving games, and a generator of tile maps for the [Level editor](level-editor.md). Read first: [editor-specs.md](../editor-specs.md) section 1 (the contract) and 1.7, and the rendering technique in [bump-mapped-fps.md](../game-specs/bump-mapped-fps.md) section 2, which this editor must reproduce exactly. Related: [Tech editor](tech-editor.md), [Unit editor](unit-editor.md).

## 1. Purpose

* Sculpt and paint a square height map with a material map, bake its bump-mapped shading, and walk through it in a 3D preview that uses the game's own integer renderer.
* Place the objects of the mission (start, extraction, targets, enemies, pickups) on the terrain.
* Export compact tables the game compiles in, with sizes that fit each platform.

## 2. Files and registration (editor-specs.md 1.1)

| What | Where |
|---|---|
| Document model, JSON, validation | `src/ClassicMacIde.Core/Assets/TerrainDocument.cs`, `TerrainValidator.cs` |
| Integer algorithms shared with the game (bake, generators, brushes) | `src/ClassicMacIde.Core/Assets/TerrainMath.cs` (a C# port with an identical C reference in `Platforms/Source/Games/retro_terrain.c/.h`) |
| 3D preview renderer (the column renderer) | `src/ClassicMacIde.Core/Assets/TerrainRenderer.cs` (C#), `retro_terrain.c` (C) |
| Exporter | `src/ClassicMacIde.Core/Assets/TerrainExporters.cs` (`terrain_<map>.h`) |
| Editor id and capability | `EditorIds.Terrain`, `GameProfile.Terrain3D` in `EditorLayout.cs`; shown for Terrain3D and flight and driving profiles that opt in; hidden elsewhere |
| WPF tab and canvases | `src/ClassicMacIde.App/MainWindow.Terrain.cs`, `TerrainMapCanvas.cs`, `TerrainViewControl.cs` |
| Open by extension, tab id, placement | `MainWindow.GameAssets.cs`, `DockWorkspace.cs`, `PanelPlacement.cs` |
| Tests | `tests/ClassicMacIde.Core.Tests/TerrainEditorTests.cs`, `EditorLayoutTests.cs`, `DockLayoutTests.cs` |

## 3. File format `.cmterrain` (version 1)

```json
{ "version": 1, "size": 128, "waterLevel": 60, "snowLine": 200, "wadeDepth": 6,
  "light": { "angle": 45, "elevation": 40, "ambient": 12, "bumpNoise": 3 },
  "heights": "<base64, size*size bytes>",
  "materials": "<base64, size*size bytes; 0 = derive by rules>",
  "rules": { "sandBand": 4, "grassMaxSlope": 6, "rockMinSlope": 14 },
  "palette": "ridge.cmspal",
  "materialRamps": [ { "id": 1, "name": "water", "base": 16, "count": 8, "cycle": true },
                     { "id": 2, "name": "sand", "base": 32, "count": 8 } ],
  "objects": [ { "type": "start", "x": 12, "y": 100 } ],
  "seed": 1234 }
```

* **Sizes:** 64, 128 or 256, a power of two, wrap-around addressing. Arrays are exactly `size*size` bytes.
* **Materials:** 1 water, 2 sand, 3 soil, 4 grass, 5 rock, 6 snow (the registry is extensible by the game profile); 0 means "derive from height and slope with `rules`".
* **Objects** are placed by cell; their properties follow the schemas of the Entities editor; a map may instead reference a `.cments` file.
* Rejection, not repair, on size mismatch, bad base64, out-of-range levels or an unknown material in the ramps. Deterministic writer.

## 4. The bake (must be exact and shared)

For each cell, using integers only:

```
gx = h[y][x+1] - h[y][x-1]         (with wrap)
gy = h[y+1][x] - h[y-1][x]
dot = (lx * gx + ly * gy) >> 6     (lx, ly = round(64 * cos/sin of the light angle) * the elevation factor)
n   = clamp(16 + dot + ambient + noise(x, y), 0, 31)       noise: bump_noise_tab[(x*7 + y*13) & 255] scaled by bumpNoise
water cells: n = ripple_tab[(x + y) & 15]   (the frame offset is applied at run time by palette cycling)
surface[y][x] = (material << 5) | n
```

`TerrainMath.Bake` in C# and `terrain_bake` in C must produce identical bytes for the same document (a test compares them on several maps). The tables (`bump_noise_tab`, `ripple_tab`, `cos`/`sin` at 256 steps, the reciprocal table `proj[]`) are defined once in `retro_terrain.h` and generated into the C# class by a unit test that fails when they differ.

## 5. Editor UI

### 5.1 Panes

* **Map view (2D):** the height as a grey ramp, or the baked relief (shaded), or the material colours with relief, switchable. Zoom and pan, minimap for 256 x 256, a grid, a contour line overlay every N height steps, and a read-out of height, material, slope and shade under the cursor. Objects drawn as markers.
* **3D view:** the column renderer of the game rendering the current document at the selected platform's resolution and palette (with dithering for the 1-bit editions), with a free camera (`W` `A` `S` `D`, arrows to turn, `R` `F` to look up and down, `Shift` to run) and a "walk" mode that follows the ground and wades through water exactly as the game does. Water palette cycling runs live. Frame time and step count are shown. It is the WYSIWYG pane: the picture matches the game frame for the same camera pose (tested).
* **Tools panel:** brushes, materials, generators, light and water controls, validation.

### 5.2 Brushes and tools

Raise, lower, flatten to a value (or to the height under the cursor), smooth, roughen (integer noise), ramp (drag a line, interpolate heights along it), plateau, level a rectangle, copy and paste a region (with blend), mirror the map. Controls: radius (1 to 64 cells), strength, falloff (linear, smooth, constant), a stroke is one undo step on the shared `UndoStack`. **Material paint** with the six materials and a "derive from height and slope" button that clears the manual materials. An eyedropper for height and material.

### 5.3 Generators (integer, deterministic, seeded)

* **Fractal noise:** diamond-square with a seed and a roughness.
* **Erosion:** thermal erosion (a few iterations moving height from steep to lower neighbours), and a simple hydraulic pass that deepens valleys.
* **River:** carve a channel between two points with a width and depth profile, bending by noise.
* **Island and lake masks:** a radial falloff or a drawn mask.
* **Terraces:** quantise heights to N steps (for plateaus).
* Generators use the same 16-bit LCG as `.cmgen` (`s = s * 25173 + 13849`), so a terrain can also be produced by a Generator recipe and so results are the same in the editor, in tests and in a game that regenerates at start.

### 5.4 Light, water and ramps

Sliders: light angle, elevation, ambient, bump noise, water level, snow line, wade depth. A ramp editor maps each material to a run of palette indices (using the project's palette from the Palette editor, with the cycle flag for water). Changing any value re-bakes the visible region quickly (the bake is O(cells); 256 x 256 is 65,536 cells and finishes in a few milliseconds).

### 5.5 Objects

Place `start`, `extraction`, `target`, `enemy`, `pickup` and custom types from the Entities palette; drag to move; the inspector edits properties; objects snap to the ground height and show the height they sit at. Objects can reference sprites from the Sprites editor for the 2D view.

### 5.6 Validation panel

* Start and extraction connected by walkable ground (slope below a limit, water no deeper than `wadeDepth`) using a flood fill over the map with the game's movement rules; every target reachable; no object under water deeper than the wade depth or inside a rock face.
* The map size fits the platform budget (editor-specs.md section 5): the export bytes (`size*size*2`, 32 KB at 128 x 128, 128 KB at 256 x 256) per platform the game is offered on; an error for a platform where it is too large, with a button "Resample to 128" or "to 64" (box filter on heights, majority on materials).
* Water level between the lowest and highest height, snow line above it, ramps cover every material used.

## 6. Exporter and runtime

`terrain_<map>.h`:

```c
#define TERRAIN_SIZE 128
#define TERRAIN_MASK 127
#define TERRAIN_WATER 60
#define TERRAIN_SNOW 200
static const unsigned char terrain_height[TERRAIN_SIZE * TERRAIN_SIZE] = { ... };
static const unsigned char terrain_surface[TERRAIN_SIZE * TERRAIN_SIZE] = { ... };   /* material<<5 | baked shade */
static const unsigned char terrain_ramp[8][8] = { ... };                             /* material ramps (palette indices) */
/* object tables: terrain_objects[] = { type, x, y, props... } */
```

The runtime (`retro_terrain.c`, shared with the C# preview) provides `terrain_render(camera, buffer)` (the column renderer of the game spec), `terrain_height_at(x, y)` and `terrain_walkable(x, y)`. Tables are `static const` so they stay in ROM or the data segment. Optional **tile export** produces a `.cmlevel` for a top-down tile game by mapping height bands and materials to tile ids (a dialog with the mapping table), so a landscape can also feed the Level editor and Mars Conquest maps.

## 7. Performance of the editor

* The 2D view caches the shaded relief bitmap and invalidates only the dirty rectangle of a stroke; the 3D view renders at the target resolution (for example 160 x 100) and scales up, on a background task that is cancelled by the next camera or edit event, so dragging a brush never blocks.
* Brush strokes work on a copy-on-write array; undo stores the changed rectangle only (before and after bytes), not the whole map.

## 8. Tests (all mandatory)

* Model: round trip, deterministic writer, each rejection case, size and base64 validation.
* Bake: C# equals C (a compiled harness with gcc, skipped without it) on at least four maps (flat, ramp, noise, crater); shade stays in 0 to 31; wrap-around neighbours at the borders.
* Renderer: a fixed camera on a fixed map gives a golden frame hash in C#, the same hash in the C build on the host backend, and a golden PNG kept in the test data (our own output).
* Generators: the same seed gives the same bytes; known seeds give golden hashes (as `Fixtures/generator-fnv.txt` does for `.cmgen`); erosion keeps heights in 0 to 255.
* Brushes: strokes, undo and redo restore the exact bytes; flatten, ramp and smooth against small hand-computed cases.
* Validation: reachable and unreachable examples; the resample command.
* Layout: `EditorLayoutTests` entries for `Terrain3D` (shown) and other profiles (hidden); `DockLayoutTests` for the tab.
* Workspace round trip (editor-specs.md 1.7).

## 9. Definition of done

editor-specs.md section 6, plus: Ridgefall's three maps are `.cmterrain` assets and the game contains no terrain data in C source; the user manual has "Editing a landscape" with screenshots of our own output (relief view, 3D view, water); the developer manual documents the format, the bake formula and the renderer; `game-progress.md` and `platforms-and-examples.md` updated.
