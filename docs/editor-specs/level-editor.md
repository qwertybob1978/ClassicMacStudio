# Specification: Level editor (`level`, `.cmlevel`)

A WYSIWYG editor for the maps of tile based games: mazes, platform levels, dungeons, RTS maps, pinball tables, strategy boards. This is the editor of [wysiwyg-editing.md](../wysiwyg-editing.md) section 3 specified to the level of detail an implementer needs. Read first: [editor-specs.md](../editor-specs.md) section 1 (the contract every editor follows) and 1.7 (game content lives in editable assets), [developerManual.md](../developerManual.md). Related: [tile matrix and test view](../wysiwyg-editing.md), [Unit editor](unit-editor.md), [Tech editor](tech-editor.md), [Terrain editor](terrain-editor.md).

Cellar Chase ships a `.cmlevel` document using the implemented editor. See
[Editing a level](../userManual.md#editing-a-level) for current controls. The sections below document
the design, including planned conversions and live playtesting.

## 1. Purpose

* Show **the whole map** and let the designer place and remove tiles with a tile toolbar, see objects and triggers on the same canvas, and test the level.
* One document model and one editor for every grid game, so Cellar Chase, Ember Ledges, Torchlight Crypt, Comet Courier, Canyon Strike, Orbit Pinball, Depot Shift, the expedition games and Mars Conquest share it. Games with a special geometry keep their own editor (Hex, Track, Terrain, Scene).
* Import the map a project already has in C source, and export back, so user projects are not forced to change shape.

## 2. Files and registration (checklist of editor-specs.md 1.1)

| What | Where |
|---|---|
| Document model, JSON, validation | `src/ClassicMacIde.Core/Assets/LevelDocument.cs` (`LevelDocument`, `LevelLayer`, `LevelObject`, `LevelTrigger`), `LevelValidator.cs`, `LevelAutotile.cs` |
| C import and export | `src/ClassicMacIde.Core/Assets/LevelExporters.cs`, `LevelImporter.cs` |
| Editor id, capability, profile visibility | `EditorIds.Level` and `EditorLayouts` in `EditorLayout.cs`; shown for the profiles Puzzle, Maze (new `GameProfile.Maze` if needed), Platform, Scroller, TopDown, Roguelike, Pinball, Board, Strategy, Rts, party RPG, tactics, stealth; hidden for Sports, Racing, Vector, Management, TextGame |
| WPF tab and canvas | `src/ClassicMacIde.App/MainWindow.Level.cs`, `LevelCanvasControl.cs`, the shared `TileMatrixControl` (tile matrix) from `TileEditorControls.cs` |
| Open by extension, tab id | `MainWindow.GameAssets.cs` (`.cmlevel`), `DockWorkspace.cs` (`TabIds`), `PanelPlacement.cs` relevance |
| Tests | `tests/ClassicMacIde.Core.Tests/LevelEditorTests.cs`, `EditorLayoutTests.cs`, `DockLayoutTests.cs` |

## 3. File format `.cmlevel` (version 1)

```json
{
  "version": 1,
  "tileset": "assets/sprites/maze.cmsprites",
  "levels": [
    { "name": "cellar", "width": 27, "height": 17, "tileWidth": 8, "tileHeight": 8,
      "layers": [
        { "name": "tiles",     "kind": "tiles",     "data": "<RLE+base64, width*height tile ids>" },
        { "name": "collision", "kind": "attribute", "bits": 8, "data": "<RLE+base64>", "legend": ["solid","ladder","hazard","door","water","fog","","slow"] },
        { "name": "ore",       "kind": "value",     "bits": 8, "data": "<RLE+base64>" }
      ],
      "objects": [ { "id": 1, "type": "start", "x": 13, "y": 15, "props": { "who": "player" } },
                   { "id": 2, "type": "unit",  "x": 10, "y": 8,  "props": { "unit": "ghost_a", "team": 1 } } ],
      "triggers": [ { "id": 1, "when": "enter", "rect": [20,8,3,3], "do": "reveal", "args": { "radius": 8 } } ],
      "autotile": [ { "name": "wall", "tiles": ["wall_0","wall_1", "..."], "mode": "mask4" } ],
      "settings": { "scrollX": false, "scrollY": false, "wrap": false, "music": "level1" } }
  ]
}
```

* **Layer kinds:** `tiles` (index into the tile set; 255 = empty), `attribute` (bit field per cell; the legend names are per game profile), `value` (an 8-bit number per cell, for ore amount, height, cost), `object` layers are the `objects` list (not cell data).
* **Objects:** `type` is from a registry per profile (start, goal, pickup, enemy, unit, spawn, door, switch, bumper...); `props` are validated against the type's declared schema (names, ranges, enumerations). Objects reference units by id from the Unit editor's document.
* **Triggers:** a small event table (`enter`, `leave`, `timer`, `count`, `destroyed`) with an action from a registry (`reveal`, `spawn`, `message`, `set_flag`, `end_level`). No scripting language.
* **Compression:** run-length encoding of tile and attribute rows in base64, so large maps stay small and diffs stay readable (an `ascii` field with one string row per map row is also accepted on read, and written when `settings.ascii` is true for small maps like the maze).
* **Limits:** each dimension 1 to 255 (the engine limit comes from the game profile), at most 8 layers, 1,024 objects, 128 triggers, 32 levels per file. The reader rejects, never repairs, a size mismatch, an unknown layer kind or a tile id past the tile set.
* The writer is deterministic (stable ordering), so version control diffs show only real changes.

## 4. Editor UI

### 4.1 Layout

* **Canvas** (centre): the map at an adjustable zoom (25 to 800 percent, wheel, `Ctrl`+wheel pans horizontally), middle-drag pan, fit-to-window, pixel-exact rendering with the project's real tiles and palette in the target platform's colour set (the platform selector switches between the colour rendering and the 1-bit dithered rendering). Grid at tile size, optional guides at the screen size of the target (24 x 21 tiles for the RTS view, 32 x 24 for the portable layer) so the designer sees what fits on one screen. Rulers in tiles and a status line with cell, tile id and attribute under the cursor.
* **Tile toolbar** (docked left): the shared tile matrix (all tiles at real size, zoom 1x to 4x, names, search, hotkeys `1` to `9` for the first nine favourites, a recent row), with the **Add**, **Remove**, **Duplicate** buttons forwarding to the Tiles editor's commands. `Alt`+click on the canvas picks the tile under the cursor.
* **Layers panel** (right): show, lock, opacity, rename, reorder, add, delete; attribute layers draw as a translucent colour overlay; value layers as a heat overlay with a legend.
* **Objects palette and inspector** (right, below): the object types the profile allows, drag onto the map, property editor generated from the type's schema.
* **Level list** (top of the left column): add, duplicate, rename, reorder, delete, with a thumbnail of each level.
* **Minimap** (bottom right) when the map is larger than the canvas; click to jump.
* **Toolbar and shortcuts:** pencil `B`, line `L`, rectangle `R` (hold `Shift` for filled), flood fill `G` (contiguous), replace-all `Ctrl`+`G`, select `M` (rectangle, with move, copy `Ctrl+C`, cut, paste, delete), stamp brush from the clipboard, eyedropper `I`, mirror horizontal and vertical, rotate selection 90 degrees, erase `E` (or right click), autotile brush `T`, undo `Ctrl+Z`, redo `Ctrl+Y`, zoom `+` `-`, toggle grid `#`.

### 4.2 Editing semantics

* Every stroke, fill, paste, resize and object move is **one undo step**, on the shared `UndoStack` (as the sprite editor), surviving tab switches and saves.
* **Autotile:** an autotile group is a set of tiles chosen by the 4-neighbour or 8-neighbour mask (`mask4`: 16 tiles, `mask8`: 47 or 256 tiles); painting with the autotile brush places the right tile and updates the neighbours. Group definitions are edited in a dialog with the tile matrix (drag tiles onto the 16 mask slots, shown as small neighbour diagrams) and checked by the tile test view.
* **Resize and crop** with an anchor (nine positions) and a preview; shrinking asks when objects or non-empty cells would be lost.
* **Playtest markers:** `start` objects; the command "Play from here" sets the start to the selected cell for the test only.
* **Paste from image** (optional, later): map an image to tiles by nearest tile.

## 5. Validation and the byte cost

The validator runs after each edit (debounced) and lists problems in the Problems pane with a click-to-select on the canvas.

* **Generic:** tile ids exist, objects in bounds, trigger rectangles in bounds, object props valid, exactly one `start` per side where required.
* **Per profile** (a registry of rule sets so a new game adds one without touching the editor):
  * *Maze (Cellar Chase):* every dot reachable from the keeper start, ghost starts not inside walls, the maze closed by walls.
  * *Platform (Ember Ledges, Comet Courier):* start and goal connected under the profile's jump height and distance (a conservative reachability check on the collision layer), no pickup inside solid cells, no hazard-only route.
  * *RTS (Mars Conquest):* one start per side, ore reachable from each start by the ground movement class, buildable area around each start, every pre-placed unit and structure id exists in the unit document.
  * *Dungeon and stealth:* doors connect rooms, keys before locks, guard routes closed and walkable.
  * *Pinball:* the table is closed, flippers placed, the ball can drain.
* **Byte cost per platform:** a live read-out of the exported size of the current level and of all levels against the budget in editor-specs.md section 5 (map bytes, attribute bytes, object table bytes), for each platform the game is offered on. A level over budget is an error for that platform and the Fits check in `PortableGameTemplate` reads the same numbers.

## 6. Import and export

* **Export to C** (`<name>_level.h`, produced by the build): per level `static const unsigned char <name>_tiles[]` (row major), the attribute and value layers, the object table (`{type, x, y, prop...}` as small structs), the trigger table, and the constants `<NAME>_W`, `<NAME>_H`. Output formats: `bytes` (default), `rows` (strings, for the Cellar Chase style `const char *rows[]` with a character map from the tile legend), and `packed4` (two 4-bit tiles per byte for the 8-bit editions). The exporter picks the format from the game profile so existing engines keep compiling.
* **Import from C:** "Import map from source" scans a source file for `const unsigned char name[]`, `const char *name[]` string rows and two-dimensional arrays, previews each candidate as a grid, and asks for the width and height (if not implied) and the mapping from characters or numbers to tile ids. The result is a new `.cmlevel` plus a marker comment (`/* cms-level: name */`) written at the array, so the next import round trips to the same file. The importer never modifies the source until the user confirms, and it keeps a `.bak`.
* **Runtime:** the exported header is the only coupling; engines index the arrays. The first conversion is Cellar Chase (`maze_rows` to a generated `maze_level.h` in `rows` format, the same 27 x 17 map and characters, ending scripts unchanged), then Ember Ledges and Torchlight Crypt, then the games that keep their level in a `.cmdata` table (Comet Courier, Canyon Strike, Orbit Pinball, Depot Shift).

## 7. Performance of the editor itself

* Render only the visible tiles; cache the converted tile bitmaps once per tile edit; chunk the canvas into 32 x 32 cell blocks that redraw independently, so a 256 x 256 RTS map stays interactive.
* Strokes apply to the model immediately and invalidate only the touched chunks.
* The validator runs on a background thread with cancellation; a reachability search is limited to 100,000 cells per pass and reports "too large to check" beyond that.

## 8. Tests (all mandatory)

* Model: round trip of every layer kind, the ASCII and RLE forms, deterministic output, rejection of every malformed case in section 3, upgrade rule for an unknown future `version`.
* Import and export: the Cellar Chase rows round trip exactly; byte arrays and 2D arrays import; the marker comment is found; the exported header compiles with `gcc -std=c89 -pedantic` in a test (skipped without gcc, as the other game tests).
* Validation: each profile rule set on a good and a bad level (unreachable dot, start inside a wall, ore unreachable, pinball table open).
* Autotile: mask4 and mask8 placement against a golden table; painting updates neighbours.
* Editing: undo and redo of every command; resize with each anchor.
* Layout: `EditorLayoutTests` entry per profile and platform (shown where specified, hidden elsewhere), `DockLayoutTests` for the tab.
* Workspace: create Cellar Chase, open, change a cell, save, reopen, build; the output differs only by that cell (editor-specs.md 1.7).

## 9. Definition of done

All of editor-specs.md section 6, plus: Cellar Chase uses `maze.cmlevel`; the user manual has "Editing a level" step by step with screenshots of our own output; the developer manual documents the format and the object and trigger registries; `docs/game-progress.md` and the manuals of the converted games are updated.
