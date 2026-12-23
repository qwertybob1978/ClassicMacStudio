# WYSIWYG editing at every level: investigation and plan

The goal: the IDE is a what-you-see-is-what-you-get editor at every level of a project: the **application** (screens, forms, HUD), the **level** (the whole map, with tiles, objects and triggers), the **tile** and the **sprite**. This page records what exists today, which games do not yet have a visual editor for their levels, and a concrete plan. Sections 3 and 5 record the design and planned work. The [user manual](userManual.md#editing-a-level) gives the implemented workflow. Back to the [developer manual](developerManual.md), the [game progress list](game-progress.md) and the [editor specifications](editor-specs.md) (the contract a new editor must follow).

## 1. What exists today

| Level | Editor | What it does | Gaps |
|---|---|---|---|
| Application | **Designer** (widget designer) | WYSIWYG form and toolbar layout on targets with a form backend. | Games can enable the Designer via Window > Editors on supported platforms. Game HUDs and title screens drawn by the game engine remain in code. |
| Application | **Flow** (node editor) | Events and actions for desktop applications. | Desktop applications only. |
| Level | **Level** | Imports C maps, edits tile, foreground, collision and object layers, validates and exports C. | Games must read the exported data to use it at runtime. |
| Level | **Tiles** | Tile set editor plus a painted tile map (pencil, right click erases, flood fill, optional 3 screens wide). | Fixed small map sizes (12 x 8 for the expedition games), no zoom or pan, no layers, no objects, no selection, copy or paste, no undo for the map, the palette is a strip beside the pixel editor rather than a toolbar. |
| Level | **Entities** | Places entities on a level sized from a tile map (it can load a saved tile map as a background). | Only for the games that read `.cments`; the map and the entities are separate documents. |
| Level | **Hex**, **Track**, **Scene**, **Mesh**, **Generator** | Visual editors for the Watershed hex map, the racing road, the HCM rooms, vector meshes and level generator recipes. | Each is specific to one game type. |
| Level | **Data** | Table grid for tuning, terrain, spawns, pinball segments. | Spatial data (a level, a terrain profile, a pinball table) is edited as numbers and text rows, not as a picture. |
| Tile, sprite | **Tiles**, **Sprites**, **Animation**, **Palette**, **Charset** | Pixel editors with palette, formats per platform, animation timelines. | Fine as they are; they need to feed the level editor (see 3.3). |

## 2. Which game levels cannot be edited visually yet

The table describes the runtime asset each example currently reads. The Level editor can import supported C arrays from existing workspaces.

| Game | Where the level lives | Visual editor today | Needs |
|---|---|---|---|
| Cellar Chase | `assets/levels/maze.cmlevel` and generated `maze_level.h` | Level | Check new maps with validation and game ending scripts |
| Ember Ledges | 29 string rows in `ledge_engine.h` | none | Level editor, platform layer |
| Torchlight Crypt | 80 string rows in `crypt_engine.h` | none | Level editor, rooms and doors |
| Comet Courier | `level` table in `comet.cmdata`: 96 x 24 world as text rows | Data grid only | Whole map view, tile palette, object placement (gems, foes, springs, key, door) |
| Canyon Strike | `terrain` (ceiling and ground per column) and `spawns` tables | Data grid only | Side-scroll profile editor plus spawn placement |
| Orbit Pinball | `rows` (tile map), `segs`, `bumpers`, `lanes`, `flippers` tables | Data grid only | Table editor: draw walls and bumpers on the picture |
| Depot Shift | levels packed from `depot.cmdata` | Data grid only | Sokoban level editor with a level list |
| Metro Planner | terrain generated in code, rules in tables | none | Map editor for the start terrain |
| Bellroot Caravan, Floodplain Signals, Kiln Circuit, Glass Archive | expedition maps from the Tiles editor (`*.tiles.json`) | Tiles (small map, fixed size, strict tile ids) | Larger maps, layers for collision, guards and units |
| Watershed, Sunset Circuit, HCM, Vector Arena, Crypt Delve | Hex, Track, Scene, Mesh, Generator | yes | Fine; align the look and the shared tools |
| Starfall Guard, Pong Duel, the table games, Harbor, Touchline | no spatial level | not needed | none |

For a map stored in a C array, use Import C and select the array explicitly. Update the game to read the exported header if it still uses a different asset.

**Pilot case: Cellar Chase.** Before conversion, the maze was a 27 x 17 grid of string rows in `maze_engine.h` (`maze_rows`): `#` wall, `.` dot, `o` power pellet, `P` the keeper's start, `A` and `B` the two ghosts' starts, a space for floor. The shipped level supports painting and reachability validation. The proposed live playtest would start from a selected cell.

## 3. Plan

This section records the original editor design and remaining integration work. See the [Level editor workflow](userManual.md#editing-a-level) for shipped controls.

### 3.1 One Level editor for every tile based game (`.cmlevel`)

A new editor, `EditorIds.Level`, shown for every game profile that has a spatial level (Platform, Scroller, TopDown, Roguelike, Strategy, Puzzle, Pinball, RPG, stealth), hidden elsewhere, with a test in `EditorLayoutTests` as the repository rules require.

* **The whole map visible.** Zoomable canvas (25 to 800 percent, mouse wheel, middle-drag pan, fit-to-window), a minimap for maps larger than the window, a grid with 8 pixel and screen-size guides, a ruler in tiles and a status line with the cell under the cursor.
* **Tile toolbar.** A palette bar docked to the side of the canvas, built from the project tile set (the same `*.tiles.json` the Tiles editor edits), with thumbnails at the real tile size, names, search, the 1 to 9 hotkeys and a recent-tiles row. Left click paints, right click erases, `Alt` picks the tile under the cursor (eyedropper).
* **Tools.** Pencil, line, rectangle (outline and filled), flood fill, select, move, copy, cut, paste, stamp brush from a selection, and mirror and rotate for a selection. Hold `Shift` to constrain, `Ctrl` for the replace-all-of-this-tile mode.
* **Layers.** Background tiles, foreground tiles, collision and attributes (solid, ladder, hazard, door, per platform meaning), objects (the Entities editor documents shown on the same canvas) and triggers. Each layer has show, lock and opacity. The collision layer draws as a translucent overlay so level design stays readable.
* **Objects and starts.** Drag spawn points, items, doors and the player start from an object palette; each object edits its properties in the inspector (the same properties the Entities editor already stores, so the two stay one document).
* **Multiple levels per project.** A level list with add, duplicate, reorder, delete and rename; per-level size, tile set and music.
* **Undo and redo for every edit,** the same `UndoStack` pattern the sprite editor uses, including resize.
* **Resize and crop** with an anchor, and validation against the platform: the map must fit the memory budget in `editor-specs.md` and the engine's maximum size, and the editor shows the byte cost of the level live.
* **Test from here.** A "Play from here" command sets the player start to the selected cell and runs the game on the host renderer in a floating pane (the same host backend the Game Test panel uses), and "Run in emulator" builds and starts the real target.

### 3.2 Importing the level a project already has

User projects keep their maps in C code. The editor must open them, not force a rewrite.

* **Import from C.** The Level editor offers "Import map from source": pick a source file, the editor finds candidate arrays (a `const unsigned char name[]`, a `const char *name[]` of string rows, or a two-dimensional array), shows them as a preview, and the user chooses the array, its width, height and the mapping from characters or numbers to tile ids (for example `#` to the wall tile).
* **Export back.** The level is saved as `assets/levels/<name>.cmlevel` and exported to C (`<name>_level.h`) on build, in the format the project already uses (string rows or a byte array), so existing game code keeps compiling. A marker comment (`/* cms-level: name */`) lets the next import round trip.
* **Examples.** Cellar Chase, Ember Ledges, Torchlight Crypt, Comet Courier and Orbit Pinball move to `.cmlevel` assets and read the generated header, which removes the string rows from the engines and makes them editable in the picture. The Game Test ending scripts must still pass unchanged.

### 3.3 WYSIWYG at every level, with live feedback

* **Tile and sprite edits update the level at once.** Change a tile in the Tiles editor and every open Level editor redraws with the new pixels (a shared `TileSet` change event); the same for the sprite editor and the palette.
* **Live game preview.** A dockable "Game view" pane runs the game on the host backend with the current assets and shows exactly what the target draws, at the target's colours (dithered for 1-bit machines, with the real palette). It reloads on every saved change and can be pinned beside any editor. This is what makes the whole workflow WYSIWYG: the picture in the editor is the picture on the screen.
* **Screen layout editor for game application screens.** Reuse the Designer canvas on the 256 x 192 logical screen so title screens, menus and HUDs are placed visually: text, tile images, sprites and bars, bound to named game variables and exported as a `screen_<name>.h` of draw calls. The existing form designers stay for desktop applications.
* **Platform aware.** Every editor shows only what the target can do: the colour palette limits (C64 cell colours, Apple II colour groups, 1-bit dither on the Mac Plus) are drawn as constraints and violations are marked, as the sprite and tile editors do today.

### 3.4 Order of work

0. Tile matrix, tile test view and workspace persistence (section 4): sprite, tile and palette editors load and save with the workspace.
1. `.cmlevel` document model, C import and export, unit tests (round trip, size limits, byte cost).
2. Level editor canvas: zoom, pan, minimap, tile toolbar, pencil, rectangle, fill, select and paste, undo.
3. Layers (collision and objects), entity integration, level list.
4. Convert Cellar Chase, Ember Ledges, Torchlight Crypt, then Comet Courier, Canyon Strike, Orbit Pinball and Depot Shift to `.cmlevel`.
5. Game view pane and live reload from the other editors.
6. Screen layout editor for game screens.
7. Documentation, user manual steps, screenshots of our own output, `EditorLayoutTests` per profile.

### 3.5 Definition of done

* Each new editor follows the contract in `editor-specs.md`, is registered for the right profiles in `EditorLayouts`, and hidden elsewhere.
* Round trip tests: import then export gives the original array; the converted examples build on every platform they ran on before and pass their ending scripts.
* Documentation per the repository rules: README, user manual (step by step), developer manual (file format and extension points) and the manuals of the converted games, with screenshots of our own output.

## 4. Tile matrix, tile test view and workspace persistence

These requirements apply to the tile, sprite and palette editors and come first, because the Level editor is built on them.

### 4.1 Findings in the current editors

* The Tiles tab shows the tile set as a strip and has **Add tile** but no **Remove tile**, no tile naming, and no way to see how tiles sit next to each other.
* **Two formats for tile art.** The Tiles tab saves `*.tiles.json` (a tile set plus a small map). The example games keep their tile art inside the sprite dataset (`assets/sprites/*.cmsprites`: the Sprites editor already opens it), so a game's tiles are not in the Tiles tab and the Tiles tab files are not what the game builds from, except for the expedition games.
* **Manual save and load.** Tiles have Save and Load buttons; sprites, tiles and palette are not saved and reloaded as part of opening and saving the workspace, so a designer can lose edits or edit a file the game ignores.

### 4.2 Tile matrix (tile browser)

* A grid showing **every tile of the game** at real size with a zoom slider (1x to 8x), the tile index and name under each, a hover tooltip (size, colours used, where it is used), and a selection highlight. The matrix is the tile selector of the Tiles editor and of the Level editor's tile toolbar (one control, shared).
* **Select** a tile to edit it in the pixel editor beside the matrix. Multi-select for copy, paste, move (reorder), delete and "swap with".
* **Add** (blank, duplicate, from image), **remove** (with a usage warning when a level still uses the tile, and an option to remap the level to another tile), **reorder** (drag in the matrix; the editor renumbers the levels that use the tiles), **rename**, and tile properties (solid, hazard, animated, group).
* **Unused tiles** are flagged, and the memory cost of the tile set on the selected platform is shown live (tile count times the native bytes per tile).

### 4.3 Tile test view (alignment matrix)

* A **Test matrix** panel next to the editor: an N x M canvas (default 8 x 6, resizable) that repeats the selected tile, or a chosen pair or group, in a tiling pattern: all the same, checkerboard, horizontal pair, vertical pair, 2 x 2 quad, and a free "paint with tiles" mode with the tile toolbar.
* It shows seams: an optional grid and an edge highlight, and a "wrap" check that compares the edge pixels of neighbouring tiles and flags edges that do not match (colour index or dithered pattern), so a wall tile that does not line up is found at once.
* It uses the platform's real colours and dithering (the same renderer as the live game view) so the alignment test is exactly what the player sees.
* The test matrix is not saved into the game; the layout can be saved as part of the workspace view state.

### 4.4 Load and save with the workspace

* **One document per asset kind, always the one the game builds from.** The Tiles editor, the Sprites editor and the Palette editor all edit the game's `assets/sprites/<game>.cmsprites` (tiles and sprites in one dataset) and its palette; `*.tiles.json` is kept only as an import and export format.
* **Load.** Opening a project or workspace loads every asset the project has into its editor (sprites, tiles, palette, data, entities, levels, sound, scene) before the user opens a tab. A failed file shows a clear message and keeps the rest.
* **Save.** Saving the workspace saves every modified asset (with a dirty marker `*` on its tab) and exports the derived headers (`*_art.h`, `*_data.h`, `*_level.h`) as the build does today; closing with unsaved edits asks. Autosave to a recovery copy every minute.
* **Undo and redo** per editor survive switching tabs; undo is not lost on save.
* **Round trip tests:** create each example game, open it, change a tile, a sprite and a palette colour, save, reopen, and the changes are there; build output differs only where intended. Tests for add, remove, reorder and remap of tiles, and for the alignment check.

## 5. Living preview where true WYSIWYG is impossible

A level or a tile can be shown as a picture, but a game's *look in play* depends on code: movement, spawning, scrolling, scoring screens. For those games the IDE shows an approximation of the real game that is produced by actually running the game's own code, and keeps it running while the user edits. The principle: **no second implementation of the game for the preview; the preview is the game.**

### 5.1 What exists to build on

* The portable layer already has a host backend (`retro_gfx_host.c`) that draws the 256 x 192 logical frame in memory and can write it as a PNG (`RETRO_HOST_OUT`), driven by scripted keys (`RETRO_HOST_KEYS`). The Game Test panel and the test suite compile a game with gcc against it (`HostGameTestDriver`, `GameHost`).
* The live native view for DOS (`MainWindow.NativeLive.cs`) already refreshes a preview a short time after each edit with `RenderDebouncer`, and the petwin, gfxwin and LVGL previews show the same idea for forms.

### 5.2 Game view pane (interactive, live)

* A dockable **Game view** pane (Window menu, relevant to every game profile). It compiles the game's sources and assets with the host backend into a small native process, starts it, and shows its frames. Keys typed into the pane go to the game, so the user can play it inside the IDE.
* **A live backend mode** for the host backend: instead of scripted keys and a final PNG, it reads key events from a pipe and writes each presented frame (RGB or palette indices plus the palette) to another pipe. The pane draws the frames at 2x to 4x, with a pause, step one frame, speed (0.25x to 4x), reset, and a frame counter. This is a new mode of `retro_gfx_host.c` behind an environment variable; the existing scripted mode and its hashes stay unchanged for the tests.
* **Hot reload while editing.** On every saved change (and, for the Level and Tile editors, on every edit, debounced to about 300 ms) the pane regenerates the changed asset headers, recompiles, and restarts the game. To keep the user's place, the pane records the keys of the session with their frame numbers and **replays them** into the new process at high speed up to the same frame (the games are deterministic: seeded random numbers, no wall clock in the rules), so editing a platform tile while standing next to it shows the result in the same spot. A "start here" marker in the Level editor sets the starting position when replay is not wanted.
* **Edit code, see the result.** Saving a `.c` or `.h` file triggers the same cycle. Compile errors appear in the Problems pane as today and the pane keeps showing the last good build with a banner "build failed: showing the previous version".
* **Pick the platform to approximate.** The pane has a target selector (the project's platform and hardware profile). The host frame is post-processed to what that machine would show: its real palette (C64, Apple II, Amiga colours), colour restrictions per cell where it matters, 1-bit dithering on the Mac Plus and Hercules, the screen's pixel aspect and border, and the integer scale. The game logic is the same on every target, so this is an honest approximation of the picture and the pacing (the target's frame rate can be simulated with a speed cap), not of the machine's real speed.
* **Overlays** that help design: tile grid, collision layer, entity positions, the visible window of a scrolling level, and a frame-time graph (the host frame time is not the target's, so the graph counts game steps and drawn tiles and sprites as a cost proxy).

### 5.3 Static approximation when the game cannot run on the host

Some projects will not compile against the host backend (they call the Macintosh Toolbox, LVGL, Amiga libraries or other platform APIs directly). For those:

1. **Assets composed from data.** Build the picture from the project's own assets: the level (tile map plus entities) drawn with the project's tiles and sprites on the platform's screen size, the screens of the Designer, the Scene and the Track, using the same renderers as their editors. It has no behaviour, but it is always available and always current.
2. **Existing native previews.** DOS live native view, LVGL real render, petwin and gfxwin forms stay as the preview for desktop applications.
3. **Emulator frames as a last resort.** A "Run in emulator" pane that captures the emulator window (as the screenshot runs do) and shows it inside the IDE, refreshed after every build. It is slower and not interactive from the pane but covers any code.

The pane shows which tier it is using ("Running the game code on the host", "Composed from assets", "Emulator capture") so the user knows how much to trust it.

### 5.4 Tool requirements and licensing

* The host build needs a C compiler. The IDE uses `gcc` when found (the same lookup as `GameHost`: MSYS2 MinGW or GCC on PATH), and otherwise shows setup help in the pane ("Install MSYS2 MinGW gcc") and falls back to tier 2. Compilers are not bundled; the installer script may offer instructions as it does for other tools.
* The compiled preview runs as a separate process with a timeout and a limited working folder, and is killed when the pane closes or the project changes, so a game with an infinite loop cannot freeze the IDE.

### 5.5 Order of work and tests

1. Live mode in `retro_gfx_host.c` (pipe protocol, palette and frame messages), with a C test harness that checks the frames equal the PNG output.
2. `GameViewSession` in Core: build, start, restart, kill, key log and replay, error mapping to Problems, tests with a recorded script for each example game (replay reaches the same frame hash).
3. The pane in the App: frame display, input, controls, target selector and the platform post-processing, with tests of the palette and dither mapping.
4. Hot reload wiring from the tile, sprite, palette, level, data and code editors, with a debounce and a cancel of a build in progress.
5. Tier 2 and 3 fallbacks, the overlays, documentation and screenshots of our own output.
