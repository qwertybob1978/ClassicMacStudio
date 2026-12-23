# Specification: Unit editor (`unit`, `.cmunit`)

A WYSIWYG editor that assembles a **functional unit** from layered art and data. The tank used in the examples below is only one case. A unit is any object that moves, fights or works, of any size and structure: a **single vehicle** (tracks, hull and turret), a **squad of one to three or more soldiers** (as in Dune II, where an infantry unit shows up to three men), a **ship** with several cannons, a harvester with a dust cloud, an aircraft, a walker, a building with a rotating turret. Each part is drawn for every facing, and smoke, fire, firing and explosion animations are attached to points of the unit and triggered by its state. The editor adds the functional data (footprint, movement class, hit points, weapons, tile properties) to the art, so the same unit document drives the picture, the game rules and the Level editor's object palette. Read first: [editor-specs.md](../editor-specs.md) section 1 (the contract) and 1.7, [mars-conquest.md](../game-specs/mars-conquest.md) (the first user). Related: [Level editor](level-editor.md), [Tech editor](tech-editor.md), [Terrain editor](terrain-editor.md).

## 1. Purpose

* Make a unit from **stacked layers**: base (tracks, wheels, wake), body, one or more turrets, effects (smoke, fire, muzzle flash, explosion), each with its own facings and animation, drawn from the project's sprites and tiles.
* Make a unit from **several members**: a squad of 1 to N soldiers, each member a small unit of its own with a formation position, its own walk animation phase and its own hit points, so a squad shrinks from three men to two to one as it takes damage and the picture changes with it.
* Support **any size**: from a single 8 x 8 soldier to a ship of 8 x 3 tiles or more; the footprint, the pivot and the sprite sheet of every part are independent.
* Let each **mount** (a turret, a cannon, a gun) rotate **independently** of the hull inside its own firing arc (a tank has one; a ship has several, some fixed to the broadside and some in rotating turrets), and let effects be attached to **anchor points** that move with the facing (muzzle, exhaust, bow wave).
* Recolour by team with a palette remap, so one set of art serves every side.
* Carry the functional data the engine needs: footprint, movement class, speed, hit points, weapons, vision, cost links to the Tech editor, and per-tile properties (passable, cost, buildable) for the tiles this unit uses or occupies.
* Preview and test: spin the unit and the turret, play every state, see it on the terrain tiles, and report the memory it costs per platform.

## 2. Files and registration (editor-specs.md 1.1)

| What | Where |
|---|---|
| Document model, JSON, validation | `src/ClassicMacIde.Core/Assets/UnitDocument.cs` (`UnitDocument`, `UnitDef`, `UnitLayer`, `UnitAnchor`, `UnitClip`, `UnitState`, `UnitEmitter`), `UnitValidator.cs` |
| Compositor (shared by the preview, the exporter and the tests) | `src/ClassicMacIde.Core/Assets/UnitCompositor.cs`; the C reference in `Platforms/Source/Games/retro_unit.h/.c` |
| Exporter | `src/ClassicMacIde.Core/Assets/UnitExporters.cs` (`units.h`, and the baked frame set `units_art.h`) |
| Editor id and capability | `EditorIds.Unit` in `EditorLayout.cs`; shown for `GameProfile.Rts`, tactics, party RPG, top-down shooters and any profile that opts in; hidden elsewhere |
| WPF tab, preview and layer panels | `src/ClassicMacIde.App/MainWindow.Unit.cs`, `UnitPreviewControl.cs`, `UnitLayerListControl.cs` |
| Open by extension, tab id, placement | `MainWindow.GameAssets.cs` (`.cmunit`), `DockWorkspace.cs`, `PanelPlacement.cs` |
| Tests | `tests/ClassicMacIde.Core.Tests/UnitEditorTests.cs`, `EditorLayoutTests.cs`, `DockLayoutTests.cs` |

## 3. File format `.cmunit` (version 1)

```json
{
  "version": 1,
  "sprites": "assets/sprites/mars.cmsprites",
  "facings": 8,
  "teamRemap": { "from": [4, 5, 6], "perTeam": [[4,5,6], [12,13,14], [2,10,7]] },
  "units": [
    { "id": "testudo", "name": "Testudo", "class": "vehicle", "footprint": [2, 2], "movement": "tracked",
      "stats": { "hp": 300, "speed": 11, "vision": 5, "armor": 2 },
      "weapons": [ { "id": "cannon", "damage": 14, "range": 4, "reload": 12, "mount": "turret", "projectile": "shell", "muzzle": "muzzle0" } ],
      "layers": [
        { "name": "tracks", "role": "base",   "frames": { "idle": ["tracks_0"], "move": ["tracks_0","tracks_1","tracks_2","tracks_3"] }, "perFacing": true,  "anchorOffset": [0,0] },
        { "name": "hull",   "role": "body",   "frames": { "idle": ["hull"] }, "perFacing": true },
        { "name": "turret", "role": "turret", "frames": { "idle": ["turret"], "fire": ["turret_f0","turret_f1"] }, "perFacing": true, "independentFacing": true, "pivot": [0,-1] }
      ],
      "anchors": [ { "id": "muzzle0", "layer": "turret", "perFacing": [[4,-1],[4,-3],[1,-4],[-2,-4],[-4,-1],[-4,2],[-1,4],[2,3]] },
                   { "id": "exhaust", "layer": "hull",   "perFacing": [[-3,1],[-3,2],[-1,3],[1,3],[3,1],[3,0],[1,-2],[-1,-2]] } ],
      "clips": [ { "id": "smoke_light", "frames": ["sm0","sm1","sm2","sm3"], "fps": 8, "loop": true,  "blend": "over" },
                 { "id": "fire",        "frames": ["fi0","fi1","fi2"],       "fps": 10, "loop": true },
                 { "id": "muzzle",      "frames": ["mf0","mf1"],              "fps": 20, "loop": false },
                 { "id": "explode",     "frames": ["ex0","ex1","ex2","ex3","ex4"], "fps": 12, "loop": false } ],
      "emitters": [ { "clip": "smoke_light", "anchor": "exhaust", "when": "state:move" },
                    { "clip": "smoke_light", "anchor": "hull",    "when": "hp<66" },
                    { "clip": "fire",        "anchor": "hull",    "when": "hp<33" },
                    { "clip": "muzzle",      "anchor": "muzzle0", "when": "event:fire" },
                    { "clip": "explode",     "anchor": "center",  "when": "event:die" } ],
      "states": { "idle": {}, "move": {}, "fire": { "layers": ["turret"] }, "dying": { "duration": 5 } },
      "tileData": { "occupies": ["passable:no", "cost:0"], "drawsOn": ["sand", "rock"] },
      "tech": "testudo" }
  ]
}
```

* **`facings`:** 4, 8 or 16. The art is stored for the facings that are not mirror images: with 8 facings the editor stores N, NE, E, SE and S and mirrors the rest (`mirror: true`), halving the sprite memory; the layer's `perFacing` false means a single frame used for all facings (smoke, fire, explosion).
* **Layers** are drawn bottom to top in list order; each layer has an independent facing flag (the turret), a per-state frame list (so tracks animate in `move` and rest in `idle`), a pivot offset and a draw-order override per facing (a turret that faces away is drawn over the hull, one that faces the camera under the barrel).
* **Anchors** are named points per facing, in pixels relative to the unit's centre; effects are positioned on them, and weapons fire from them.
* **Clips** are animations made of frames from the sprite document, with a rate, loop flag and blend (`over`, `additive` where the platform can, `dither` on 1-bit).
* **Emitters** attach a clip to an anchor when a condition holds: a state (`state:move`), a hit-point threshold (`hp<33`), an event (`event:fire`, `event:die`, `event:hit`), or always. The conditions are a closed registry (no scripting).
* **`footprint`** in tiles and **`movement`** class (`foot`, `wheeled`, `tracked`, `hover`, `air`) which the Level editor's validation and the game's pathfinding read; **`tileData`** records what the unit does to the cells it occupies and which terrain tiles it may be drawn on.
* **`tech`** links the unit to its node in the `.cmtech` document (cost and prerequisites live in the Tech editor and the Data tables, not here; the editor shows them read-only and links to them).
* Limits: 64 units per document, 12 layers per unit, 8 members, 8 mounts, 32 anchors, 24 clips, 8 emitters; the validator reports what the target platform cannot hold.
* The reader rejects unknown references (a frame name not in the sprite document, an anchor or clip not defined), duplicate ids and out-of-range values; the writer is deterministic.

### 3.1 Unit archetypes the format must express (all from the same document)

| Archetype | Example | How it is described |
|---|---|---|
| Single vehicle | tank, harvester, scout car | one member; layers `base`, `body`, `turret`; one mount |
| Squad | 1 to 3 (or more) soldiers, a Dune II style infantry unit | `members: N` with a formation table per facing; each member has the same layers (`legs`, `torso`, `weapon`) with its own animation phase offset; hit points per unit are split over the members (`hpPerMember`), and losing a member drops the picture to the next formation (`formations[count]`) |
| Ship | gunboat, cruiser with 4 cannons | one member; layers `hull`, `deck`, `wake` (animated by speed); **several mounts**, each with an anchor per facing, a firing arc and its own facing; some mounts are `fixed` (broadside guns that fire to the side, not independent) |
| Aircraft | helicopter with a rotor | layers with a continuously animated `rotor` clip that does not depend on the facing, a shadow layer drawn on the ground |
| Walker or large boss | a 6 x 4 tile mech | large `footprint`, several mounts, damage states that swap layers (an arm blown off) |
| Static emplacement | turret on a building | no `movement`, one mount, a base layer; shares the format so the Level editor treats it as an object |

### 3.2 Schema additions for these cases

```json
{ "id": "legion_squad", "class": "infantry", "footprint": [1, 1], "movement": "foot",
  "members": { "max": 3, "hpPerMember": 50,
    "formations": { "3": [[-3,-2],[3,-2],[0,3]], "2": [[-3,0],[3,0]], "1": [[0,0]] },
    "formationPerFacing": false, "phaseStep": 2 },
  "layers": [ { "name": "legs",  "role": "base", "frames": { "move": ["leg0","leg1","leg2","leg3"], "idle": ["leg0"] }, "perFacing": true },
              { "name": "torso", "role": "body", "frames": { "idle": ["man"], "fire": ["man_f0","man_f1"] }, "perFacing": true } ],
  "deathClip": "soldier_fall", "perMemberDeath": true }

{ "id": "gunship", "class": "ship", "footprint": [6, 2], "movement": "naval",
  "layers": [ { "name": "wake",  "role": "base", "frames": { "move": ["wk0","wk1","wk2"], "idle": [] }, "perFacing": true, "speedScaled": true },
              { "name": "hull",  "role": "body", "frames": { "idle": ["hull"] }, "perFacing": true },
              { "name": "bridge","role": "body", "frames": { "idle": ["bridge"] }, "perFacing": true } ],
  "mounts": [ { "id": "bow",   "layer": "turret_f", "anchor": "mount_bow",   "independent": true,  "arc": [-120, 120], "turnSpeed": 4, "weapon": "cannon" },
              { "id": "stern", "layer": "turret_a", "anchor": "mount_stern", "independent": true,  "arc": [60, 300],   "turnSpeed": 4, "weapon": "cannon" },
              { "id": "port",  "anchor": "mount_port", "independent": false, "fixedAngle": -90, "weapon": "broadside" },
              { "id": "star",  "anchor": "mount_star", "independent": false, "fixedAngle":  90, "weapon": "broadside" } ] }
```

* **`members`** (optional, default one member): `max` members, `formations[count]` gives each member's pixel offset from the unit's centre, optionally per facing (`formationPerFacing`), `phaseStep` offsets each member's animation frame so they do not march in lockstep, `hpPerMember`, `perMemberDeath` plays the death clip at the lost member's position. Each member draws the same layer stack.
* **`mounts`** replace the single `turret` layer when a unit has several: each has its own anchor per facing, whether it turns independently (`independent`) within an `arc`, a `turnSpeed` (units of facing per tick), a `fixedAngle` for hull-fixed guns, a draw layer, its own muzzle anchor and its weapon. A unit with one mount behaves like the tank of section 3.
* **`footprint`** is any width and height in tiles (1 x 1 up to 16 x 16); sprite parts may be larger than the footprint (a tall ship mast) and draw over neighbouring cells with a `drawOverflow` rectangle that the Level editor uses for selection and layering.
* **Damage states** (`damageStates`: thresholds with layer swaps, extra emitters, and speed or weapon penalties) express a ship listing, a walker losing an arm, a squad man down.
* **Sizes in the memory budget** are computed from the real frame sizes (section 5), so a 48 x 24 pixel ship is costed correctly against a 8 x 8 soldier.

## 4. Editor UI

### 4.1 Layout

* **Unit list** (left): add, duplicate, rename, delete; a thumbnail of each unit at the current facing; templates to start from (single vehicle, squad, ship, aircraft, emplacement).
* **Preview** (centre): the composed unit on a selectable ground tile (or a checker of terrain tiles from the tile matrix) at zoom 1x to 8x, in the target platform's colours and dither. Controls: **hull facing** dial (click or drag, or `Left`/`Right`), **mount facing** dial for the selected mount (separate, `Q`/`E`, with the arc drawn as a wedge and mounts listed beside it, so a ship's four cannons are rotated one by one or together), team colour selector, state buttons (idle, move, fire, damaged 66, damaged 33, dying), play and pause, speed, step frame, onion skin of the previous facing, anchor markers and footprint overlay toggles. A **rotation test** button spins the hull through all facings and every mount independently, to check that every facing aligns, and a **size check** overlay shows the footprint cells and the sprite overflow.
* **Members panel** (squads): the member count slider (1 to max) shows the formation for that count, each member's position is dragged on the preview, "damage a member" plays the member loss.
* **Layer panel** (right): the stack as a list (drag to reorder, visibility, solo, lock), each layer's role, per-state frame lists, pivot offset and per-facing draw order. A frame picker uses the shared tile matrix and the sprite list.
* **Facings grid:** a grid of every facing of the selected layer (8 or 16 cells, mirrored ones greyed with a link icon), click a cell to open that frame in the Sprites editor; a "generate from N, NE, E" helper rotates or mirrors to fill the rest (the artist then cleans up).
* **Anchors tab:** drag the anchor on the preview for each facing; "interpolate from first and last" fills the others along a circle for rotating anchors such as the muzzle; numeric fields for exact values.
* **Clips and emitters tab:** a clip is a list of frames (from the sprite list) with a rate; emitters list condition, anchor and clip, with a live preview that triggers the condition.
* **Data tab:** footprint, movement class, stats, weapons (id, damage, range, reload, mount layer, muzzle anchor, projectile clip), vision, linked tech node, and the **tile data** (passable, movement cost, buildable on, drawn on). Stats here are stored in the unit document and exported to the data tables; if the game already keeps them in `.cmdata`, a `dataRef` links the unit to that row and the editor edits the row in place (one source of truth).

### 4.2 Editing semantics

* Everything is undoable on the shared `UndoStack` (a layer reorder, an anchor drag, a clip edit is one step each).
* The editor never edits pixels itself: it opens frames in the Sprites and Animation editors, and the preview refreshes when the sprite document changes (shared change event).
* A **compositing mode** per platform (section 5) is chosen at export; the preview shows the result of that mode so what is seen is what ships.

## 5. Compositing and memory (the key design decision)

Stacking layers at run time costs a draw call per layer per unit per frame, which is too much for the 6502 and a slow 68000. The editor therefore supports two modes and shows the cost of each per platform:

| Mode | How | Good for | Cost |
|---|---|---|---|
| **Baked** | At export the compositor renders every (facing, turret facing, state frame, team) combination into final frames; the game draws one sprite per unit. | C64, Apple II, Mac Plus, any platform with little CPU | memory: frames = facings x turret facings x animation frames; with 8 x 8 facings and 4 track frames that is 256 frames of 16 x 16 pixels = 32 KB for one tank, so baked mode shows a budget bar and offers to reduce (fewer turret facings, 4 facings plus mirror, two track frames) |
| **Layered** | The game draws the layers each frame from the separate small frames (tracks, hull, turret each 8 facings). | DOS VGA, Amiga 1200, Mac II colour | memory: about 8 + 8 + 8 frames = 24 frames for the same tank (3 KB), CPU: 3 sprite draws per unit |
| **Hybrid** | Tracks and hull baked together (8 facings x track frames), the turret drawn as a separate layer on top. | the middle | about 8 x 4 + 8 = 40 frames (5 KB), 2 draws per unit |

* **Baking is exact:** `UnitCompositor` produces the frame set; its output is what the preview shows and what `units_art.h` contains; a test compares the C# compositor with the C reference `retro_unit.c` (draw layered versus baked equals).
* **Effects** (smoke, fire, muzzle, explosion) are always drawn as separate overlay sprites on anchors (they are few, short and shared), and are dropped on the weakest platforms by a `quality` level (`full`, `reduced` keeps explosion and muzzle only, `none`), exposed in the Data table so the Config editor can offer it.
* **Squads** multiply the draw cost by the member count: baked mode stores the **whole formation** per member count (3, 2, 1) so a squad is still one sprite draw; layered mode draws each member (3 to 6 draws). Ships are costed by frame size: a 48 x 24 pixel hull with 8 facings is 8 x 144 bytes per pixel-byte layout, and several mounts add one small frame set each, not a combinatorial product, because mounts are always drawn as separate layers in `layered` and `hybrid` modes (baked mode multiplies mount facings and is usually refused for ships on the 8-bit machines).
* The memory read-out lists per platform: frames, bytes for baked, layered and hybrid, the chosen mode, and what the unit cap becomes (for example 48 units at 16 x 16 in the 128 KB edition). Over-budget is an error for that platform.
* The **team recolour** is done by palette remap at draw time where the hardware allows (VGA palette, Amiga colour registers) or baked per team where it does not.

## 6. Exporter and runtime

`units.h` (stats and structure) and `units_art.h` (frames):

```c
typedef struct { unsigned char w, h, facings, layers; short hp; unsigned char speed, vision, move_class, flags;
                 unsigned char first_layer, first_anchor, first_emitter; } UnitDef;
static const UnitDef units[UNIT_COUNT] = { ... };
static const UnitLayer unit_layers[] = { ... };         /* role, flags, frame index base per state */
static const signed char unit_anchor[][UNIT_FACINGS][2] = { ... };
static const UnitEmitter unit_emitters[] = { ... };      /* clip, anchor, condition code, argument */
static const UnitClip unit_clips[] = { ... };            /* first frame, count, rate, loop */
```

* The runtime module `retro_unit.c` offers `unit_draw(unit_instance*, x, y)` (composes per the chosen mode, picks the facing frames, runs the emitters), `unit_update(unit_instance*)` (advances clips, evaluates conditions), `unit_fire(...)` and `unit_hit(...)` events. An instance is small (facing, turret facing, state, frame counter, hp, 4 active emitter slots: about 12 bytes).
* The units' functional data is also exported to the data tables (`.cmdata` rows or `units.h`) that the engine's rules read; the **Level editor** reads the `.cmunit` for its object palette (name, thumbnail, footprint, movement class) and its validation (a unit may not be placed on a cell its movement class cannot enter).
* Facing mathematics are table based: the angle to facing conversion is `facing_of(dx, dy)` via an 8-entry compare or a small quadrant table, no trigonometry.

## 7. Validation (panel)

Errors: a frame, anchor or clip name that does not exist; a layer with fewer facings than the unit; an emitter without anchor or clip; a weapon whose muzzle anchor is missing; a duplicate id; sizes that exceed the platform budget in every mode. Warnings: facings that look the same (a hash compare of frames across a rotation), an unused clip, an unused frame, a turret layer without an independent facing flag, a footprint that does not match the base frame size, anchors outside the frame bounds.

## 8. Tests (all mandatory)

* Model: round trip, deterministic writer, every rejection case of section 3, mirror expansion (8 facings from 5 stored).
* Compositor: golden frames (hand-checked small units) for baked, layered and hybrid; layered equals baked; per-facing draw order; team remap; the C reference equals the C# output through a compiled harness (skipped without gcc).
* Squads: formation per member count, member loss changes the picture and the hit points, per-member death clip at the right position; ships: each mount rotates within its arc and fires from its own muzzle anchor, fixed broadside guns do not rotate.
* Emitters and clips: a state sequence produces the expected emitter activations frame by frame (move, hp thresholds, fire event, die event).
* Memory: the budget calculator against hand-computed numbers; the reduction suggestions.
* Exporter: golden `units.h` for the Mars units; a `gcc -std=c89 -pedantic` compile of the headers plus a driver that draws a unit into the host backend and compares the frame hash with the preview.
* Editor: layer reorder, anchor drag, undo and redo; the preview refreshes when the sprite document changes.
* Layout: `EditorLayoutTests` entries per profile; `DockLayoutTests`.
* Workspace round trip (editor-specs.md 1.7).

## 9. Definition of done

editor-specs.md section 6, plus: Mars Conquest's units are `.cmunit` assets (tank with tracks, hull, turret in all directions; a squad of up to three soldiers; smoke, fire, muzzle flash and explosion clips) and no unit art composition or unit data is left in C source; the Level editor lists the units in its object palette; the user manual has "Building a unit" step by step with screenshots of our own output; the developer manual documents the format, the compositing modes and the memory formulas; `game-progress.md` updated.
