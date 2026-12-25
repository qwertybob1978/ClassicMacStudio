# Specification: Mars Conquest (real-time strategy)

A specification for an LLM or a developer to build the example game **Mars Conquest**: a real-time strategy game in the spirit of the early 1990s classics. The player finds and harvests a resource, builds a base, builds an army and climbs a tech tree over six missions of roughly 10 to 20 minutes each. Read first: [editor-specs.md](../editor-specs.md) (section 1, the editor contract, and section 1.7, the rule that a game keeps its content in editable assets), [developerManual.md](../developerManual.md), [game-progress.md](../game-progress.md), [improvement-manual.md](../improvement-manual.md) (keep drawing and arithmetic cheap) and [wysiwyg-editing.md](../wysiwyg-editing.md) (the Level editor and tile matrix this game is built on). Back to the [game progress list](../game-progress.md).

All names, art and rules are original. No assets, names or text from existing games are used; the genre mechanics (harvest, build, tech, fight) are not protected, the content must be our own.

## 1. Story

The text below is the game's intro and briefing text. Store it in a data asset (`mars.cmdata`, table `story`), not in C source, so it can be edited and translated.

**Intro.** *Rome did not fall. It moved.* Eleven centuries after the last legion left the old Empire, the Aurelian family still keeps its records, its eagles and its ambition. **Elomus Aurelianus**, last of the line, has spent a fortune on a fleet of ore haulers and a contract with the Mars Authority: the right to prospect the Red Plain. He does not want ore. He wants a planet. He lands with one command pod, three legionaries and a scroll that says *Mars is empty, and what is empty belongs to whoever builds on it*.

**Mission 1: Castrum Primum (the first camp).** The Red Plain holds a field of ferrite, a red mineral that powers everything. Build a camp, set the harvesters to work, raise a small guard and destroy the scouts of the Ceres Syndicate, the mining company that thinks the plain is theirs. *Win:* collect 3,000 units of ferrite and destroy the Syndicate outpost. *Lose:* the Castrum falls.

**Mission 2: The Valley of Winds.** The Syndicate answers with its main force from the Valley of Winds. Elomus must climb the tech tree: heavy armour, long-range ballistae and a college that can repair and upgrade. The valley has two ferrite fields, one of them in the enemy's reach. *Win:* destroy every Syndicate structure. *Lose:* the Castrum falls.

**Victory text.** *The eagle stands on the Red Plain. Elomus names his province Roma Nova and orders the first road to be paved to the sky.* **Defeat text.** *The dust takes the camp. The scroll is found years later, still sealed.*

## 2. Game design

### 2.0 Campaign

The first two missions are told above. Every mission has its own map (`MarsLayouts`, then the project's `.cmlevel` files) and an objective from the `economy` table.

| Mission | Map | Objective |
|---|---|---|
| 1 Castrum Primum | `red_plain` | `outpost`: 3,000 ferrite and the enemy Castrum |
| 2 The Valley of Winds | `valley_of_winds` | `annihilate`: every enemy structure |
| 3 The Long Night | `glass_dunes` | `survive`: 480 seconds |
| 4 Iron Gorge | `iron_gorge` | `harvest`: 5,000 ferrite |
| 5 The Relay | `relay_ridge` | `reach`: a unit at the beacon |
| 6 Olympus Gate | `olympus_gate` | `headquarters`: the enemy Castrum |

### 2.1 The loop

1. **Find.** The map starts dark (fog of war). Ferrite fields (red deposits) are found by scouting; each field holds a finite amount.
2. **Harvest.** Harvesters ("Fossor") drive to a field, fill 100 units (about 8 s), return to a Fornax (refinery) and unload. Credits are the resource counter.
3. **Build a base.** Structures are placed next to existing ones on buildable terrain (rock), powered by a Solar Array; an underpowered base builds and fires at half speed.
4. **Build an army.** Barracks train infantry, the Fabrica trains vehicles.
5. **Tech tree.** Higher buildings need lower ones (section 2.4). Each mission unlocks more of the tree.
6. **Fight.** Units auto-attack in range, can be ordered to attack, move, or stop. The enemy AI harvests, builds, and sends waves.

### 2.2 Controls and interface

* **Mouse** (DOS INT 33h through the existing mouse layer, Mac mouse, Amiga mouse): left click selects or places, drag draws a selection box, right click orders move or attack, a click on the minimap moves the view.
* **Keyboard and joystick** (C64, Apple II, and every platform as a fallback): cursor keys move a map cursor, Space selects, `A` attack-move, `S` stop, `B` opens the build menu, `1` to `4` control groups. Everything must be playable with the keyboard alone (the Game Test panel plays it with keys).
* **Screen layout** on the 256 x 192 logical screen: map view 24 x 21 tiles (192 x 168 px), a 64 px sidebar (minimap 32 x 32, credits, power, the build buttons) and a 24 px status line. The tile size is 8 x 8; vehicles and structures are 2 x 2 to 3 x 3 tiles.

### 2.3 Units and structures (default numbers; all of them live in `mars.cmdata`)

| Id | Name | Role | Cost | Build s | HP | Dmg/s | Range | Speed | Needs |
|---|---|---|---|---|---|---|---|---|---|
| castrum | Castrum | headquarters, builds structures | n/a | n/a | 800 | 0 | 0 | 0 | start |
| solar | Solar Array | +power | 150 | 10 | 150 | 0 | 0 | 0 | Castrum |
| fornax | Fornax | refinery, unloads ferrite | 400 | 20 | 300 | 0 | 0 | 0 | Solar |
| castra | Castra | barracks | 250 | 15 | 250 | 0 | 0 | 0 | Solar |
| fabrica | Fabrica | vehicle factory | 500 | 25 | 400 | 0 | 0 | 0 | Fornax |
| specula | Specula | radar and minimap | 300 | 15 | 200 | 0 | 0 | 0 | Fornax |
| collegium | Collegium | tech college, repair, upgrades | 700 | 30 | 350 | 0 | 0 | 0 | Specula, Fabrica |
| turris | Turris | defence turret | 250 | 12 | 250 | 12 | 6 | 0 | Castra |
| murus | Murus | wall | 20 | 2 | 100 | 0 | 0 | 0 | Castrum |
| legionary | Legionary | infantry | 60 | 5 | 50 | 6 | 3 | 1.0 | Castra |
| sagittarius | Sagittarius | ranged infantry | 90 | 6 | 40 | 8 | 5 | 1.0 | Castra |
| fossor | Fossor | harvester | 300 | 12 | 150 | 0 | 0 | 0.9 | Fornax |
| cursor | Cursor | fast scout | 120 | 8 | 70 | 4 | 4 | 2.0 | Fabrica |
| testudo | Testudo | tank | 350 | 15 | 300 | 14 | 4 | 1.1 | Fabrica |
| ballista | Ballista | long-range artillery | 450 | 20 | 140 | 22 | 8 | 0.8 | Collegium |
| aquila | Aquila | heavy tank (mission 2 only) | 800 | 30 | 600 | 26 | 5 | 0.9 | Collegium |

Infantry units are **squads** (a Legionary or Sagittarius unit shows 1 to 3 soldiers; one hit point pool split over the members, the picture shrinks as men fall), defined in the Unit editor with its `members` and formation tables. Vehicles are layered units (tracks, hull, turret); a later naval or airborne mission can reuse the same format.

The Ceres Syndicate uses reskinned equivalents (same stats table, a second palette) plus two own units: **Drill Rig** (harvester) and **Raider** (fast vehicle). Pacing numbers (income about 40 credits per minute per harvester, 3,000 credits for mission 1, 9,000 for mission 2 including the Syndicate's share) give about 15 minutes of play if the player harvests with 2 to 3 Fossors by minute 4. Tune in the data tables, not in code.

### 2.4 Tech tree (editable in the Tech editor)

```
Castrum
 ├─ Solar Array ─┬─ Fornax ──┬─ Fabrica ──┬─ Cursor
 │               │           │            ├─ Testudo ──┐
 │               │           └─ Specula ──┴────────────┴─ Collegium ─┬─ Ballista
 │               └─ Castra ──┬─ Legionary                              └─ Aquila (mission 2)
 │                           ├─ Sagittarius
 │                           └─ Turris
 └─ Murus
```

Mission 1 unlocks everything through the Fabrica and the Testudo. Mission 2 unlocks the Collegium line. The tree is a data document (section 4.3), and the game builds its prerequisite table from it.

### 2.5 The enemy

A scripted AI, not a cheating AI: the same costs, the same build times, and the same fog of war for decisions it can see. Behaviour is data (`mars.cmdata`, table `ai`): a build order (list of ids with minimum credits), a harvester target, a wave schedule (first attack at minute N, size growth, army composition), a retreat threshold and a difficulty scale. Mission 1 attacks first at minute 5 with 3 units; mission 2 at minute 4 with 6, then every 3 minutes with growth.

### 2.6 Missions and endings

| Ending id | Meaning | Condition |
|---|---|---|
| `win1` | mission 1 won | 3,000 credits collected and the outpost destroyed |
| `lose1` | mission 1 lost | the player's Castrum is destroyed |
| `win2` | mission 2 won | all enemy structures destroyed |
| `lose2` | mission 2 lost | the player's Castrum is destroyed |
| `win3` to `win6`, `lose3` to `lose6` | missions 3 to 6 won or lost | the objective of section 2.0, or the Castrum falls |
| `quit` | quit | the quit key |

Each ending has a key script (the `GameScriptCatalog` format; see the other games) that the Game Test panel runs on the host backend. Use the small "test map" (16 x 16, one field, one enemy outpost) selected by a test hook so a script finishes in a few thousand frames. The test map is an ordinary level asset (`test_map`) and is not shipped in the game's level list.

## 3. Content as editable assets (rule of editor-specs.md 1.7)

Nothing in the game is only in C source. Every item below is a file under `assets/` that an editor edits and that the build exports to a C header.

| Content | File | Editor | Notes |
|---|---|---|---|
| Terrain tiles (sand, rock, dunes, ore field, crater, cliff, edges) | `assets/sprites/mars.cmsprites` (tile section) | **Tiles** with the **tile matrix and tile test view** | edge pieces for auto-tiling are named `rock_n`, `rock_ne`, ... so the test matrix can check alignment |
| Unit and structure art (frames) | `assets/sprites/mars.cmsprites` (sprite section) | **Sprites**, **Animation** | 5 facings drawn (N, NE, E, SE, S), the rest mirrored; harvest, fire, smoke and explosion frames |
| Units as assembled objects: track, hull and turret layers per facing, smoke, fire, muzzle and explosion clips, anchors, footprint and stats | `assets/units/mars.cmunit` | **Unit editor** (new, [unit-editor.md](../editor-specs/unit-editor.md)) | the Level editor's object palette reads it |
| Palette | `assets/sprites/mars.cmspal` | **Palette** | red sand ramp, steel, Syndicate blue; a per-platform remap table |
| Maps for the six missions and the test map | `assets/levels/*.cmlevel` | **Level editor** (see wysiwyg-editing.md) | layers: terrain, ore amount, start positions, pre-placed structures and units, triggers (fog reveal, scripted events); the editor shows the byte cost per platform |
| Unit and structure stats, costs, pacing | `assets/data/mars.cmdata` (`units`, `structures`, `economy`, `ai`) | **Data** | all numbers of section 2.3 |
| Tech tree | `assets/data/mars.cmtech` | **Tech editor** (new, section 4.3) | prerequisites and unlocks per mission |
| Story, briefings, endings | `assets/data/mars.cmdata` table `story` | **Data** | plain text rows |
| Music and effects | `assets/sound/mars.cmsound` | **Music designer** | theme per mission, harvest, build complete, unit ready, under attack, explosion, victory, defeat |
| Input bindings | `assets/config/mars.cmcfg` | **Config** | keyboard and joystick mapping, mouse sensitivity |

The Level editor and the tile matrix are specified in [wysiwyg-editing.md](../wysiwyg-editing.md); until they are built, the interim route is the Tiles editor for terrain, the Entities editor for pre-placed objects and the Data editor for the rest, and the game must read the same files so nothing needs rewriting later.

## 4. Editors this game needs

### 4.1 Existing editors used as they are

Sprites, Animation, Palette, Data, Sound, Config, Charset (for the HUD font if wanted).

### 4.2 The Level editor (specified in [level-editor.md](../editor-specs/level-editor.md))

Whole-map view with zoom and minimap, tile toolbar from the shared tile matrix, layers (terrain, ore amount painted as a heat overlay, objects, triggers), a level list, validation (a start position for each side, ore reachable from each start, the map within the memory budget of the platform), and "play from here".

### 4.3 New editors: Tech editor and Unit editor

The full specifications are [tech-editor.md](../editor-specs/tech-editor.md) and [unit-editor.md](../editor-specs/unit-editor.md); the summary for this game follows.

#### Tech editor (`tech`, `.cmtech`)

Registered as `EditorIds.Tech` per the contract in editor-specs.md section 1 (document model in `Assets/TechDocument.cs`, tab in `MainWindow.Tech.cs`, `EditorLayouts` capability, default visibility for the `Rts` game profile only, tests in `EditorLayoutTests` and `GameEditorsTests`, exporter `tech_table.h`).

* **Model:** nodes (a structure or unit id from `mars.cmdata`, a mission availability mask, a label) and edges (`requires`). Validation: no cycles, every node reachable from the Castrum, every id exists in the units and structures tables, every unit has a producing structure.
* **UI:** a node graph on a canvas (reuse `NodeEditorControl`): drag nodes, connect prerequisites, colour by mission, a side inspector with the node's cost and build time read from the data table, and an "orphans and unreachable" list. Auto-layout in tiers by depth.
* **Export:** `tech_table.h` with a `static const unsigned char tech_requires[N][2]` (up to two prerequisites each, 255 for none) and the per-mission unlock bit masks; the game reads only this table.

### 4.4 Profile and registration

A new `GameProfile.Rts` (id `RTS`, detected by `mars_engine.h` or the `.cmtech` asset) showing Tiles, Sprites, Palette, Data, Level, Tech, Entities (for scripted spawns), Sound, Config, Tests. Add it to `EditorLayouts`, with `EditorLayoutTests` entries per platform.

## 5. Engine design and optimization

The engine is plain C89 in the portable layer (`mars_engine.h` rules, `mars_main.c` loop and input, `mars_gfx.h` drawing, `mars_ai.h`) so the host backend, the Game Test panel and every platform build it. Keep arithmetic integer and 16-bit; see [improvement-manual.md](../improvement-manual.md).

* **Positions** are in 1/8 tile units (a `short`: tile = pos >> 3), so movement needs no multiplication. Speeds are table values in 1/8 tile per tick.
* **Tick rate:** the simulation runs at 10 ticks per second, rendering at the platform's best rate (interpolation is not needed). All timers count ticks. No wall clock in the rules, so the game is deterministic and replayable (seeded RNG, 16-bit LCG as the other games).
* **Time slicing.** Do not update every unit every tick. Use a round-robin: each tick `N` units run their decision logic (`N` per platform: 12 on DOS, Amiga and Mac, 4 on the C64 and Apple II); movement is applied every tick from a cached next step. The AI runs one decision per tick.
* **Pathfinding.** A* is too slow on the 6502. Use (a) straight-line movement as long as every step gets closer to the destination; (b) otherwise a breadth-first search from the destination (2 bits per cell), spread over ticks and serving waiting units in turn, from which each unit copies the next stretch of its own route, so one order never changes another unit's way. Units move one tile at a time, so a unit is never between two cells for the occupancy grid; meeting units swap or make way.
* **Fog of war** is a bitmap, 1 bit per tile, updated incrementally: a unit reveals the tiles in its radius only when it crosses a tile border (a precomputed list of offsets for radius 1 to 6).
* **Collision and selection:** a coarse occupancy grid, one byte per tile (empty, structure id, unit count), so selection and placement checks are index lookups.
* **Drawing.** Draw only changed tiles: keep a `shown[]` map of the last drawn tile id per cell and call `retro_gfx_tile` for differences (an improvement-manual G6 rule), draw units as sprites (`retro_gfx_sprite_ex` handles up to 16 hardware or software sprites; with more units on screen, the 8-bit editions cap the visible selection and draw the rest into the tile layer). Update the minimap one row per tick.
* **Limits per platform edition** (the same game, scaled; `PortableGameTemplate.Fits` must reflect them):

| Platform | Map | Unit cap | Notes |
|---|---|---|---|
| MS-DOS VGA, Amiga 1200, Mac II colour | 64 x 64, mouse | 48 | full tech tree, 16 colour art |
| Mac Plus, DOS CGA/Hercules | 48 x 48, mouse | 32 | 1-bit dither art, same rules |
| C64 and C128 | 32 x 32, joystick or keys | 20 | 4 colours per cell, one ore field per mission, tech tree trimmed to 8 nodes |
| **Commodore 64 Ultimate** (`c64u`) | 48 x 48, joystick or keys | 48 | the full edition: cartridge plus 16 MB REU, 8 to 20 MHz turbo, full tech tree, bigger sidebar; the `c64u-stock` profile builds the compact C64 edition. See [c64-ultimate.md](../platform-specs/c64-ultimate.md) |
| Apple II enhanced 128 KB | 32 x 32, keys or joystick | 20 | same as C64, data in auxiliary memory |
| Apple II 64 KB, CP/M | not offered | | memory |

* **Memory budget** (see the table in editor-specs.md section 5): the 64 x 64 map costs 4 KB terrain plus 4 KB ore plus 0.5 KB fog; unit table 48 x 12 bytes; the compact editions halve every size. Check the C64 link map (program and tables must end below $8800) and use `SilentBecause` for platforms where sound does not fit.
* **Rendering parity:** the host backend renders the same frames as the targets modulo palette, so the Game view pane and the Game Test panel see the real game.

## 6. Art direction ("nice art")

* A cohesive 16-colour palette: sand and rust reds for terrain, cool steel greys for structures, gold for the Aurelian eagle, cold blue for the Syndicate. Contrast first: units must read against sand at 8 x 8 px.
* Terrain tiles with edge variants for rock and ore so the map looks continuous; animated dust (a 4-frame tile cycle on the ore field), flicker on solar arrays, smoke from the Fornax.
* Structures drawn 16 x 16 to 24 x 24 with an Aurelian banner on every player structure; the Syndicate uses the second palette and a different silhouette (rectangular, no banner).
* For 1-bit and 4-colour targets, draw dedicated high-contrast versions in the same dataset (`platformId` specific sprite sets) rather than relying on the dither of the colour art; the Sprites editor already keeps formats per platform.
* A title screen and a mission map (a stylised Red Plain and Valley of Winds) as Scene or tile assets.

## 7. Sound

Per [developerManual.md](../developerManual.md) "Recipe for a new game": register in `GameSoundLibrary`, author two themes (a brass-and-drums march for mission 1, a darker minor tune for mission 2) and effects (harvest, build complete, unit ready, building placed, shot, explosion, "under attack", victory, defeat jingle). The Apple II plays effects only; the C64 uses the SID voice for the tune and the effects voice. Check the C64 memory limit and use `SilentBecause` where it does not fit.

## 8. Tests and acceptance

* **Host tests** (no emulator): a deterministic simulation test that plays each ending script on the test map and checks the ending id and the frame count; unit tests for the tech table (cycles, unreachable nodes), flow-field distances against a reference BFS, fog-of-war reveal, economy (a harvester round trip yields 100 credits), and the AI build order (reaches the first wave on schedule).
* **Asset tests:** `.cmlevel` and `.cmtech` round trips, every id in the maps exists in the data tables, every map is within the platform's byte budget, both missions have a start for each side and reachable ore.
* **Editor tests:** `EditorLayoutTests` for the `Rts` profile (Level and Tech shown, Track and Hex hidden), `GameEditorsTests` for the Tech editor.
* **Emulator checks** (per platform it is offered on): the game builds through the IDE pipeline, starts, the mission 1 first minutes are playable (build a Solar Array, a Fornax, a Fossor starts harvesting, the credits counter rises), screenshots of our own output for the manual and `docs/games-overview.md`.
* **Definition of done:** the manual `docs/games/types/strategy/rts/mars-conquest.md` (controls, tech tree, strategy tips, file formats, platform differences), README, user manual, developer manual updated, `docs/game-progress.md` row, `docs/platforms-and-examples.md` row, third party notices unchanged (all content original).
