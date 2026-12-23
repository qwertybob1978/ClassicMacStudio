# Specification: the missing editors (Mesh, Generator, Config)

This page is a work order for an implementer, human or LLM. It describes three editors that the
[game archetype progress](game-progress.md) page lists as blocking archetypes: the **Mesh** editor (wireframe and
vector 3D shapes), the **Generator** editor (procedural level rules) and the **Config** editor (input mapping and game
settings). Read section 1 first: it is the contract every editor in this IDE follows. Do not invent a new pattern; copy the
way the existing **Track** editor (`.cmtrack`) and **Charset** editor (`.cmcharset`) are built, then adapt.

Read before you start: `AGENTS.md`, `docs/developerManual.md`, and these reference implementations:

| What | Where |
|---|---|
| Document model, JSON, validation | `src/ClassicMacIde.Core/Assets/TrackDocument.cs`, `CharsetDocument.cs`, `GameAssetJson.cs` |
| C exporters | `src/ClassicMacIde.Core/Assets/AssetExporters.cs`, `HexMapExporters.cs`, `EntityExporters.cs` |
| Editor registration and per-platform capability | `src/ClassicMacIde.Core/Platforms/EditorLayout.cs` (`EditorIds`, `EditorLayouts`, `GameProfile`) |
| Panel placement and relevance | `src/ClassicMacIde.Core/Platforms/DockLayout.cs`, `PanelPlacement.cs`, `IdeWindows.cs` |
| WPF tab, canvas control, toolbar | `src/ClassicMacIde.App/MainWindow.Track.cs`, `MainWindow.Charset.cs`, `GameEditorControls.cs` |
| Opening files by extension, tab-to-editor map | `MainWindow.GameAssets.cs`, `DockWorkspace.cs` (`TabIds`) |
| Game runtime C API | `src/ClassicMacIde.Core/Platforms/Source/Games/retro_gfx.h` and the per-platform `retro_gfx_*.c` backends |
| Tests for an editor | `tests/ClassicMacIde.Core.Tests/GameEditorsTests.cs`, `EditorLayoutTests.cs`, `DockLayoutTests.cs` |

## 1. The contract every editor follows

### 1.1 Files you add or change (checklist)

1. **Core document** `src/ClassicMacIde.Core/Assets/<Name>Document.cs`: `public sealed class`, `CurrentVersion`,
   `FileExtension`, `ToJson()`, `static FromJson(string)` through `GameAssetJson.Read<T>(json, "<name>", d => d.Version, CurrentVersion)`,
   `Load(path)`, `Save(path)`, `Validate()` returning a list of plain-English errors, a `Sample(...)` factory used by new
   projects, and pure logic methods (no WPF types in Core).
2. **Core exporter** `<Name>Exporters.cs`: C source and header text from a document, per platform (section 1.4).
3. **Editor id**: add the const to `EditorIds`, to `EditorIds.All`, to the `EditorCapabilities` record, to its
   `switch` mapping, to `FromSet`, to `EditorLayouts.Capabilities` (per platform, section 1.3) and to
   `EditorLayouts.Defaults` per `GameProfile` (section 1.3). Add `GameProfile` values only when a new kind of game needs one,
   and extend `GameProfile.Detect` (it detects by asset file extension, like `.cmtrack` gives `Racing`).
4. **Docking**: add the editor to `EditorPanels`/`PanelGroup` in `DockLayout.cs` (World group for level and world editors,
   Art for drawing editors), add side panes (inspector, palette of parts) to `PanelPlacement` (zone, preferred size,
   relevance: shown only while this editor is in front, reachable from the Window menu through `IdeWindows`).
5. **WPF**: `src/ClassicMacIde.App/MainWindow.<Name>.cs` (a `partial class MainWindow`, a `TabItem`, an
   `Initialize<Name>Editor()` called where the other editors are initialised), a canvas control in `GameEditorControls.cs`
   style, toolbar buttons via `GameButton(...)`, a status line via `GameStatus()`; map the tab header in
   `DockWorkspace.TabIds`; open by extension in `MainWindow.GameAssets.cs`; add the Editors menu entry
   (`MainWindow.EditorsMenu.cs`).
6. **Project tree and Help**: show the asset folder `assets/<kind>/` (see `GameWorkspace`), and list the new topic in
   `HelpIndex`/`HelpLibrary` and the embedded docs in `ClassicMacIde.App.csproj` if you add a document file.
7. **Runtime C module** under `src/ClassicMacIde.Core/Platforms/Source/Games/` (sections 2.5, 3.5, 4.4), embedded like
   the other `retro_*.c/.h` files, shipped into projects that use the editor.
8. **Example game** that uses the editor end to end (the `docs/game-progress.md` page says which), with a `.cmtest`
   script per ending (`assets/tests`, see the Game Test panel) and a manual under `docs/games/types/`.
9. **Docs** (AGENTS.md rule 1, mandatory): `README.md` feature list, `docs/userManual.md` (step by step: create, edit,
   save, export, run), `docs/developerManual.md` (format, exporter, runtime API), the manual of the example game,
   `docs/game-progress.md` status, screenshots in `docs/images/` (own output only, never ROM or vendor content; the
   folder is git-ignored, so `git add -f` the images).
10. **Licence header**: generated C files get the GPLv3 header through the existing `LicenseHeader` helper; do not hand-write it.

### 1.2 Document rules

* JSON only, UTF-8, camelCase through `GameAssetJson.Options`, `version` integer first, unknown newer versions are an error
  message, never a crash (`GameAssetJson.Read` already does this).
* Names are C identifiers (`GameAssetJson.IsIdentifier`). Every numeric field has a documented range and `Validate()`
  reports each violation with the element index ("Segment 3: ..."), exactly like `TrackDocument.Validate`.
* No floating point in files or exported C. Use integers; 3D uses signed 16-bit coordinates and 8.8 fixed point (section 2.3).
  The target machines (6502, 68000 without FPU, 8088) have no FPU and Amiga Kickstart 1.3 has no math library.
* Deterministic: the same document and the same seed produce byte-identical exports on every machine.

### 1.3 Platform capability and default visibility (rule 2 of AGENTS.md)

The IDE must show an editor only where it applies. Register, with tests in `EditorLayoutTests`:

* **Capability** per platform id (`mac`, `dos-x86`, `amiga`, `c64`, `apple2`, `cpm-z80`) in `EditorLayouts.Capabilities`.
  A platform that cannot run the runtime module (see each editor) must report the editor as not capable.
* **Default visibility** per `GameProfile` in `EditorLayouts.Defaults`, and `GameProfile.Detect` from the asset
  extension. The editor must NOT appear for unrelated profiles (a Sokoban project never shows a Mesh editor; this was a
  real bug before). Tests: capable platforms, default sets for every profile, and "no unrelated editors" for each profile.

### 1.4 Exporters

* One function per output: `<Name>Exporters.ToC(document, platformId)` returns a `(header, source)` pair; identifiers are
  prefixed with the document name; tables are `static const` (or `const` with `PROGMEM`-free plain C), C89
  (`-std=c89 -pedantic` must compile: no `//` comments, no declarations after statements, no designated initialisers).
* Every exporter has: a golden-text test, a compile test using the host `gcc -std=c89 -pedantic -Wall` (see how
  `SpreadsheetAppTests` compiles C), and a bounds test (largest legal document fits the target's memory budget; budgets in
  section 5).
* Binary exports (`.bin`) only where a platform loads data from disk; also covered by a round-trip test.

### 1.5 Tests (all mandatory)

`<Name>DocumentTests` (round trip, validation of every rule, sample validity, future version refused),
`<Name>ExporterTests`, `EditorLayoutTests` additions, `DockLayoutTests` additions (the pane is placed, relevant to the
editor only, and reachable in `IdeWindows`), a smoke-test hook (`SmokeTest.cs`: open the tab, load the sample, take the
screenshot, `ClassicStudio.exe --smoke-test` must still exit 0) and the example game's ending scripts through
`HostGameTestDriver`/`GameTestRunner`. The quick suite:

```
dotnet test tests/ClassicMacIde.Core.Tests --filter "FullyQualifiedName!~EmulatorGuest&FullyQualifiedName!~MameDebug&FullyQualifiedName!~MacGuestScenario"
```

(`RenderDebouncerTests` is a known timing flake; do not run two `dotnet test` runs at once in one checkout, they collide on
temp folders.)

### 1.6 Repository rules that bite

* Never write the name of the reference IDE project anywhere. Never commit ROMs, disk images, vendor system files,
  `.local-tools/`, `images/` (root) or scraped data.
* Files in git use LF; the Windows working copies use CRLF; XAML/CS edits must preserve BOM and line endings; never name a
  file `*.Designer.cs`.
* New projects use the `GameWorkspace` layout (`src/`, `assets/<kind>/`, `docs/`, `build/`); `GameWorkspace.EnsureAssetPath`
  creates the asset folder.
* The product is **ClassicStudio** (namespaces stay `ClassicMacIde.*`). Environment variables start with `CLASSICSTUDIO_`.
* Commit logical stages with the trailer `Co-Authored-By: ...` required by the session; never push.

### 1.7 Standing rule: a game keeps its content in editable assets (all future games)

Every game, example or user project, follows this rule from the first commit:

1. **No content only in C source.** Maps, levels, terrain, tiles, sprites, palettes, rules, unit and item statistics, text, music and key bindings are files under `assets/` (`.cmlevel`, `.cmterrain`, `.cmsprites`, `.cmspal`, `.cmdata`, `.cments`, `.cmsound`, `.cmcfg`, ...). The build exports them to C headers; the game code only reads the headers.
2. **Every asset has a WYSIWYG editor.** Use an existing editor when it fits (Tiles with the tile matrix, Sprites, Palette, Level, Entities, Data, Sound, Config). When none fits, add a new editor under this contract (section 1.1 to 1.5) in the same change as the game, with its profile visibility and tests, instead of leaving the content as numbers in a table.
3. **Workspace round trip.** Opening a workspace loads every asset into its editor; saving writes every modified asset; the exported headers are produced by the build. A test creates the game, edits an asset through the document model, saves, reopens and checks the change.
4. **Preview.** A game declares how the user sees it while editing: the editor's own canvas, the Game view pane running the game on the host backend, or both. A game that can run on the host backend must work there (the Game Test panel and the Game view pane depend on it).
5. **Specification first for large games.** A game that needs a new editor or a new engine technique gets a specification in `docs/game-specs/` (see the existing ones) before the implementation: story and rules, content assets and editors, engine design with the optimization rules of [improvement-manual.md](improvement-manual.md), per-platform editions, tests and the definition of done.

Specifications of the editors the planned games need: [Level editor](editor-specs/level-editor.md), [Tech editor](editor-specs/tech-editor.md) (also for turn-based empire games), [Terrain editor](editor-specs/terrain-editor.md) and [Unit editor](editor-specs/unit-editor.md) (layered units with turrets, smoke, fire and explosions).

## 2. Mesh editor (`mesh`, `.cmmesh`)

**Unblocks:** vehicle and cockpit simulators, first-person grid dungeons and raycaster walls, arena and vector space games.

### 2.1 Purpose

Create wireframe and flat-shaded polygon models (a ship, a tank, a cube room, an asteroid) and small scenes of several
instances, preview them rotating, and export compact tables a 6502/68000/8088 game can transform and draw with
`retro_gfx_line()` (and `retro_gfx_fill` for filled faces on platforms that support it).

### 2.2 File format `.cmmesh` (version 1)

```json
{
  "version": 1,
  "name": "ship",
  "vertices": [ { "x": 0, "y": 0, "z": 24 }, ... ],
  "edges":    [ { "a": 0, "b": 1, "color": 1 }, ... ],
  "faces":    [ { "v": [0,1,2], "color": 3, "visible": true }, ... ],
  "scene":    [ { "mesh": "ship", "x": 0, "y": 0, "z": 400, "ax": 0, "ay": 64, "az": 0 } ],
  "camera":   { "fov": 90, "near": 16, "far": 4000 }
}
```

Ranges (validate each; the message names the element index):

* `name` C identifier. Vertices: 3..256, each `x,y,z` in -2048..2047 (model units; 1 unit is the grid step).
* Edges: 0..512, `a != b`, both indices valid, no duplicate edge (unordered pair), `color` 0..15 (palette index; the
  palette editor owns the real colours).
* Faces: 0..256, 3..8 vertices each, all indices valid, coplanar within tolerance (warn, not error), winding
  counter-clockwise seen from outside; `color` 0..15.
* Scene instances: 0..32; `ax, ay, az` are angles in 256ths of a turn (0..255); `mesh` must name a mesh in the file.
* Camera: `fov` 30..150 degrees, `near` 1..255, `far` 256..32000, `near < far`.
* A file may hold several meshes: `{"meshes":[...]}` is NOT used; use one file per mesh plus `scene` entries naming files
  by `name` through the project, so each file stays small and diffable.

### 2.3 Maths the preview and the runtime must share (exactly)

Both the WPF preview (C#) and the C runtime implement the same integer pipeline; a test compares them point for point.

* Angles: 0..255 per turn. Sine/cosine from a 256-entry signed table in 8.8 fixed point (`sin(a) = round(256 * sin(2*pi*a/256))`,
  range -256..256); the table is generated by the exporter, never computed at run time with floats.
* Rotation order: Y (yaw), then X (pitch), then Z (roll); each is a 2x2 rotation with `(a*c - b*s) >> 8` using 32-bit
  intermediates; results truncate toward negative infinity (arithmetic shift), documented and tested.
* Projection: perspective with `sx = cx + (x * D) / z`, `sy = cy - (y * D) / z`, where `D` derives from `fov`
  (`D = (width/2) / tan(fov/2)` precomputed to an integer by the exporter). Reject vertices with `z < near`. Use 32-bit
  division only; on 6502 the runtime offers a table-driven reciprocal option (`RETRO_MESH_RECIP_TABLE`).
* Clipping: lines with one end behind `near` are clipped in 3D to the near plane (integer interpolation); both ends
  outside the screen rectangle are rejected with Cohen-Sutherland in 16-bit.
* Back-face culling for faces from the winding order; painter's algorithm sorts faces by average z (stable, integer).
* Frame budget: the preview shows a counter for lines per frame; the exporter reports vertex/edge counts per mesh and
  the target's recommended maximum (section 5).

### 2.4 Editor UI

Tab "Mesh" in the central area; panes: **Mesh inspector** on the right (name, vertex/edge/face tables with numeric
editing, scene instances, camera), **Parts** on the left (library of primitives: cube, pyramid, prism, cylinder with N sides,
ship, tank, asteroid). Canvas shows three orthographic views (front, top, side) and one perspective preview that
auto-rotates; tools: Select vertex, Add vertex (click in an orthographic view), Connect (click two vertices to add an edge),
Face (click vertices in order), Move (drag, with grid snap 1/2/4/8), Delete, Mirror X/Y/Z, Scale, Rotate selection,
Undo/Redo (reuse `DesignerHistory` patterns), Import OBJ (vertices `v`, edges `l`, faces `f` only; ignore the rest; scale and
round to the integer range; report what was dropped). Toolbar: render mode (wireframe, hidden-line, flat), palette colour
pick (from the project's palette), status line with counts and the budget warning. Dark theme and light theme must both be
readable (use the theme brushes, not literals).

### 2.5 Exporter and runtime

* `mesh_<name>.h/.c`: `static const signed short <name>_v[][3]`, `static const unsigned char <name>_e[][3]` (a, b, color),
  `static const unsigned char <name>_f[]` (count, color, indices), counts as `#define`s, and the sine table once in
  `retro_mesh_tables.c`.
* `retro_mesh.h/.c` (portable C89, no floats): `void retro_mesh_set_camera(const RetroMeshCamera *c)`;
  `int retro_mesh_draw(const RetroMesh *m, short x, short y, short z, unsigned char ax, unsigned char ay, unsigned char az, unsigned char mode)`
  returns the number of lines drawn; `void retro_mesh_project(...)` exposes one vertex for hit testing; draws with
  `retro_gfx_line` and (mode flat) `retro_gfx_fill`-based scanline polygon on platforms where the backend offers it, otherwise
  falls back to wireframe. A `RETRO_MESH_MAX_VERTS` define (default 64 on 6502 platforms, 256 elsewhere) sizes the static
  work arrays; no `malloc`.
* Platform support: mac, dos-x86, amiga full (wireframe and flat); c64 reduced (wireframe, 16-bit maths, <= 64 verts);
  apple2 reduced only on the enhanced IIe 128 KB profile; cpm-z80 not capable.

### 2.6 Example game and acceptance

Ship the **Vector Arena** example (arena-vector archetype: rotating wireframe ship, asteroids, wrap-around, shots, score)
built on this editor, with endings (win by clearing waves, lose by lives, quit) and `.cmtest` scripts. Done when: the
editor creates, saves, reloads and exports a mesh; the C# preview and the C runtime agree on projected points for 200
random poses (test); the example builds for mac, dos-x86 (Hercules and VGA), amiga (A500 Kickstart 1.3 and A1200) and
c64, runs in the emulators with the screenshot in the manual; layout tests show the editor only for the Vector profile.

## 3. Generator editor (`gen`, `.cmgen`)

**Unblocks:** roguelike and dungeon crawlers, sandbox and open world, life and artificial-life simulations, generated mazes.

### 3.1 Purpose

Define, without code, how levels or worlds are generated from a seed: dungeon rooms and corridors, caves, mazes, terrain
height and biomes, scattered objects, and cellular-automaton rules. Preview with a seed and a "next seed" button, validate
solvability, and export either the rules (runtime generation on the machine) or a few pre-generated levels as data.

### 3.2 File format `.cmgen` (version 1)

```json
{
  "version": 1,
  "name": "crypt",
  "kind": "dungeon",
  "width": 40, "height": 25,
  "seed": 12345,
  "tiles": { "wall": 1, "floor": 0, "door": 2, "stairs": 3, "water": 4 },
  "steps": [
    { "op": "rooms",    "count": 8, "minSize": 3, "maxSize": 8, "attempts": 60 },
    { "op": "corridors","style": "lshape", "doors": true },
    { "op": "scatter",  "tile": 3, "count": 1, "where": "floor", "farFromStart": true },
    { "op": "objects",  "type": "enemy", "count": 6, "where": "floor", "minDistance": 4 }
  ],
  "checks": [ { "op": "connected" }, { "op": "reachable", "from": "start", "to": "stairs" } ]
}
```

* `kind`: `dungeon`, `cave`, `maze`, `terrain`, `life`. The kind restricts which `op`s are legal (table in the doc comment
  and in the validation).
* `width` 8..128, `height` 8..128, and `width*height <= 4096` on the 8-bit profiles (validated per target, see section 5).
* `seed` 0..65535 (a 16-bit LCG: `s = s * 25173 + 13849` mod 65536 for the stream, identical in C# and C; documented and tested).
* `steps`: 1..32, applied in order. Ops and parameters (all integers):
  `rooms` (count 1..64, minSize 2..16, maxSize 2..32, attempts 1..255), `corridors` (style `lshape` or `straight`, doors bool),
  `bsp` (depth 1..6, minLeaf 4..20), `cellular` (fill 20..80 percent, iterations 1..10, birth 1..8, survive 1..8),
  `maze` (algorithm `dfs` or `prim`, braid 0..100), `heightmap` (octaves 1..4, scale 2..64, thresholds list for water/land/hill),
  `scatter` (tile, count, where, farFromStart), `objects` (type name, count, where, minDistance), `life` (rule string such as
  `B3/S23`, generations 1..255, initial fill percent).
* `checks`: `connected` (all floor tiles form one region; the generator repairs by carving a corridor, or fails the seed),
  `reachable`, `minFloor` (percent), `maxAttempts` (reseed up to N times, 1..100).
* Tile ids 0..31; the names map to the project's tile palette (the tile editor owns the art).

### 3.3 Generator semantics (the part that must be exact)

A pure function `Generate(document, seed) -> Level` (`Level` = width, height, `byte[] tiles`, object list). The C# and C
implementations must agree byte for byte for every legal document and seed; a test generates 100 seeds for each sample and
compares the C#, the host-compiled C runtime, and a stored FNV-1a hash per seed (golden file).
Random numbers come only from the 16-bit LCG above; never `System.Random`, never `rand()`. Iteration order is row-major
(y outer, x inner) everywhere; ties break by lowest index. Integer division truncates toward zero. When a check fails,
re-seed with `seed + attempt` up to `maxAttempts`, then return the last attempt flagged `failed`.

### 3.4 Editor UI

Tab "Generator"; panes: **Steps** on the left (ordered list with add, remove, drag to reorder, duplicate; each step shows
its parameters as numeric fields with the legal range as a tooltip), **Generator inspector** on the right (kind, size,
tiles, checks, seed). Canvas: the generated level using the project's tile art (fall back to coloured cells), with buttons
Generate, Next seed, Previous seed, Random seed, "Run 100 seeds" (shows how many passed the checks, the shortest/longest
solution path, fill percent histogram), "Step through" (shows the grid after each step to debug), Export level N to a `.cmmap`
for the tile editor, and a legend. A warning bar appears when the document exceeds the memory budget of the selected target
platform.

### 3.5 Exporter and runtime

* `gen_<name>.h/.c`: the document as `static const` step tables (op code, up to 6 parameter bytes), tile ids, check list.
* `retro_gen.h/.c` (portable C89, no floats, no malloc): `void retro_gen_seed(unsigned int seed)`;
  `int retro_gen_run(const RetroGenDoc *doc, unsigned char *tiles, RetroGenObject *objects, unsigned char max_objects)` returns
  the object count or a negative error; the caller owns the `tiles` buffer (size `width*height`). Memory use is the output
  buffer plus at most 512 bytes of scratch (BSP stack, flood-fill queue as a bitmap), documented per op.
* A second exporter writes N pre-generated levels as `.cmmap` data for machines where runtime generation is too slow
  (Apple II, CP/M, 6502 caves with many iterations); the editor chooses automatically from the budget table and says so.
* Capability: mac, dos-x86, amiga, c64 full; apple2 reduced (<= 40x24, ops `rooms`, `corridors`, `maze`, `scatter`,
  `objects`); cpm-z80 reduced (the same op set).

### 3.6 Example game and acceptance

Ship **Crypt Delve** (roguelike archetype, ASCII or tiles through the charset/tile editors): generated floors, stairs down,
enemies, items, permadeath, a win after floor 5, with endings (win, death, quit, starve if the example adds food) and
`.cmtest` scripts. Done when: the editor round-trips and validates; the golden hash test passes for C# and C; the
solvability check never lets an unreachable `stairs` through on 1,000 seeds; the example builds and runs for dos-x86, amiga,
c64, apple2 (reduced) and mac; layout tests show the editor for the Roguelike profile and for projects that contain `.cmgen`.

## 4. Config editor (`cfg`, `.cmcfg`)

**Unblocks:** local multiplayer (shared screen, split screen, input mapping), networked game setup (serial/modem/MIDI),
and game settings (difficulty, sound, controls) for every archetype.

### 4.1 Purpose

Describe, in one document, which input devices a game supports (keyboard, joystick ports, mouse, paddles), how physical
inputs map to game actions per player, and which player-facing settings exist (difficulty, lives, volume, speed, serial
port and baud rate). The IDE generates the input layer and a settings screen/options file.

### 4.2 File format `.cmcfg` (version 1)

```json
{
  "version": 1,
  "name": "options",
  "players": { "min": 1, "max": 2, "mode": "shared" },
  "actions": [ { "id": "up" }, { "id": "down" }, { "id": "left" }, { "id": "right" }, { "id": "fire" }, { "id": "pause" } ],
  "bindings": [
    { "player": 1, "device": "keyboard", "action": "up",   "key": "w" },
    { "player": 1, "device": "joystick1","action": "fire", "button": 1 },
    { "player": 2, "device": "keyboard", "action": "up",   "key": "UP" }
  ],
  "settings": [
    { "id": "difficulty", "label": "Difficulty", "type": "choice", "values": ["Easy","Normal","Hard"], "default": 1 },
    { "id": "lives", "label": "Lives", "type": "number", "min": 1, "max": 9, "default": 3 },
    { "id": "music", "label": "Music", "type": "bool", "default": true }
  ],
  "serial": { "enabled": false, "port": 1, "baud": 9600 }
}
```

* `players.min` 1..4, `max` 1..4, `max >= min`; `mode`: `shared` (one screen), `split` (screen divided; only for
  platforms with enough resolution), `turns` (hot seat), `link` (serial/modem; requires `serial.enabled`).
* Actions: 1..16, ids C identifiers, unique. Every action must be bound for every player 1..`max` on at least one device (error
  names the player and the action).
* Devices by platform (validated against the target; an unsupported device is an error for that target and a warning for
  others): `keyboard`, `joystick1`, `joystick2` (Atari-style stick for C64/Amiga/Apple II paddles/DOS gameport), `mouse`,
  `paddle`. A key is a name from a fixed list (letters, digits, `UP DOWN LEFT RIGHT SPACE ENTER ESC F1..F10`); the same
  physical key must not be bound twice for different actions of the same player, and two players may not share a key
  (conflict list shown in the UI).
* Settings: 0..32; `type` `choice` (2..8 values), `number` (min, max, default within range, 0..65535), `bool`; ids unique C
  identifiers; labels <= 24 characters (they must fit the 40-column screens).
* `serial.baud` one of 300, 1200, 2400, 9600, 19200, 38400 (per-platform maximum enforced).

### 4.3 Editor UI

Tab "Config"; panes: **Config inspector** on the right (players, serial), main area two tables: an **action x player x
device matrix** (click a cell, press the key or move the stick to capture; conflicts highlighted red with a tooltip) and a
**settings list** with a live preview of the generated options screen drawn with the character/tile font. A "Test input"
button on Windows maps the host keyboard and any connected game controller (XInput) to show which actions fire, so the
mapping is checked before running an emulator. Import/export a binding set as a preset (WASD+arrows, joystick-only).

### 4.4 Exporter and runtime

* `cfg_<name>.h/.c`: action enum, `RetroCfgBinding` table, settings table with defaults, and a `unsigned short` settings array.
* `retro_input.h/.c` (portable C89): `void retro_input_init(const RetroCfg *cfg)`, `unsigned int retro_input_actions(unsigned char player)`
  returns a bit mask of active actions, polling the platform: keyboard through `retro_gfx_poll_key`, joystick ports through
  the platform backends (cc65 `joystick.h`, Amiga `ciaa`/`potgo` read, DOS gameport INT 15h/port 201h, Mac keyboard only),
  mouse through `retro_gfx_mouse` (DOS INT 33h module already exists). Pause and quit are always available as `ESC`/`P`.
* `retro_options.c`: draws and runs a settings screen from the table with the existing text and tile calls (works in
  text-only builds), loads/saves the settings array to the platform's file facility (`fopen` where present; cc65 file
  routines; a tiny binary record `CFG1` + length + bytes + 8-bit sum, so corruption is detected and defaults are used).
* Capability: all six platforms (devices vary; `split` mode only on mac/dos-x86/amiga; `link` mode requires a serial port
  and is hidden for platforms without one in this IDE: see the serial components in `docs/serial-and-transfer.md`).

### 4.5 Example game and acceptance

Ship **Pong Duel** (local-multiplayer archetype: two bats, shared screen, 1P versus computer or 2P) using the Config editor
for keys/joysticks and an options screen (speed, points to win), endings (player 1 wins, player 2 wins, quit) with
`.cmtest` scripts that drive the generated input layer through the host test driver. Done when: conflicts are detected in
the UI and in `Validate()`; the settings file round-trips on the host (corrupt-sum test falls back to defaults); the example
builds for all six platforms; joystick input is verified live on at least C64 (VICE with a joystick mapped) and
Amiga (WinUAE), mouse on DOS, keyboard on the rest; the editor shows only for projects that contain `.cmcfg` and for the
Arcade, Sports and Board profiles by default (list the final set in `EditorLayoutTests`).

## 5. Memory budgets and per-platform limits (used by all three exporters)

| Platform | Static data per asset set | Work RAM for runtime modules | Notes |
|---|---|---|---|
| mac (System 7) | 256 KB | 64 KB | proportional fonts; use the QuickDraw backend |
| dos-x86 | 128 KB (small model, far data allowed) | 32 KB | VGA, CGA, Hercules backends differ in colours only |
| amiga (Kickstart 1.3 and up) | 128 KB | 32 KB | no floating point library on 1.3; use integers only |
| c64 / c128 | 16 KB for all tables together | 2 KB | cc65; keep tables `static const`, avoid `malloc` |
| apple2 (64 KB) | 6 KB | 1 KB | the 128 KB enhanced IIe profile may use the Language Card and auxiliary memory (`retro_aux.h`) |
| cpm-z80 | 12 KB | 2 KB | text only |

The exporters must print a per-asset size line and the Validate step must raise an error (not a warning) when the total for
the selected target exceeds the "Static data" column.

## 6. Definition of done (all editors)

1. `dotnet build -c Release` has zero errors; the quick suite is green apart from the known `RenderDebouncerTests` flake;
   `ClassicStudio.exe --smoke-test` exits 0.
2. `git grep -il` for the reference IDE's name is empty (see section 1.6); no ROMs, disk images or tool folders are staged.
3. The example game builds and runs through the IDE pipeline on every platform the editor claims in
   `EditorLayouts.Capabilities`, with screenshots from that run in its manual, and every ending is covered by a `.cmtest`.
4. All documents in section 1.1 item 9 are updated and `DocumentationLinkTests` passes.
5. `docs/game-progress.md` is updated: the archetypes the editor unblocks change from Blocked to Open (or Partly/Done when the
   example ships).
6. A short report lists what was verified live, what only on the host, and what was not verified.
