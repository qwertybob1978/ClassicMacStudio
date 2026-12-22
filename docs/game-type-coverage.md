# Game type coverage (1980s game types)

Source: `Download 1980s Video Game Types (CSV).csv` (371 game types in 40 genre/subcategory groups).
Machine-readable result of this analysis: `game-type-mapping.csv` (every type with its archetype, required editors and
per-platform feasibility).

## 1. Method

371 types cannot each get their own engine. Almost all of them are the same few mechanics with different rules, art
and data. Every type is therefore mapped to one of **35 game archetypes** (an engine template plus a set of editors);
a type is then a *data pack* (levels, tables, art, rules) on its archetype. Manuals and examples are made per archetype
and per platform, and every type gets its own section and its own example data pack.

Platforms: Mac (m68k/PPC), DOS x86, Amiga, C64/C128, Apple II, CP/M Z80. Feasibility per archetype and platform:
**F** full, **R** reduced (lower resolution, fewer sprites/colours, simpler rules), **T** text or character graphics only,
**N** not feasible or not worthwhile.

## 2. Archetypes, editors and feasibility

Editor ids: SPR sprite, TILE tile/level, PAL palette, CHR charset, SND sound and music, ENT entity/wave/AI/path,
ANM animation with hit boxes, TBL data tables, STORY story/dialogue graph, SCN scene with hotspots, TRK track/road,
MESH wireframe/vector 3D shapes, HEX hex map with terrain/units/scenarios, GEN procedural generator rules,
RULES puzzle/board/card rules with level packs, UI forms/instruments (LVGL designer), CFG input and game settings.

| Archetype | Types | Editors | mac dos ami c64 a2 cpm | Typical content |
|---|---|---|---|---|
| `MGMT_SIM` Management, economic and political simulation | 31 | TBL UI STORY PAL | F F F R R T | Data tables, charts, event rules |
| `SPORTS` Sports (team, individual, multi-event) | 28 | SPR TILE ANM TBL SND | F F F R R N | Field/court, rosters, simple AI |
| `PUZZLE_GRID` Grid and falling-block puzzles | 20 | SPR TILE PAL RULES SND | F F F F F T | Level packs with rules and solver tests |
| `STRATEGY_MAP` Map strategy, conquest, 4X, hot seat | 18 | TILE HEX TBL UI STORY SND | F F F R R T | Province/tile map, economy, turn loop |
| `PLATFORM` Platformer | 16 | SPR TILE PAL ANM ENT SND | F F F F R N | Tile map with gravity, scrolling, enemies |
| `VEHICLE_WIRE` Vehicle and cockpit simulators (flight, sub, tank, space) | 14 | MESH UI PAL SND TBL | R F F R R N | Wireframe or filled 3D, instrument panels |
| `RACING_P3D` Pseudo-3D racing and rail shooters | 13 | SPR TRK PAL SND | R F F R R N | Road segments, scaled sprites, AI cars |
| `GFX_ADV` Graphic and point-and-click adventure | 13 | SPR SCN STORY PAL SND | F F F R R N | Scenes, hotspots, inventory, dialogue |
| `NETWORKED` Networked and online (serial, modem, LAN, MIDI) | 13 | TBL STORY CFG | R R R R R R | Transport layer plus a game archetype |
| `RPG_PARTY` Party RPG and story RPG | 12 | SPR TILE TBL STORY PAL SND | F F F F F T | Maps, party, stats, spells, quests |
| `FIXED_ARCADE` Fixed-screen arcade | 11 | SPR TILE PAL ENT SND | F F F F F T | Single screen, sprites, collisions, waves |
| `MAZE` Maze / grid chase | 11 | SPR TILE PAL ENT SND GEN | F F F F F T | Tile maze, pickups, chasing AI |
| `WARGAME_HEX` Hex wargame and operational strategy | 11 | TILE HEX TBL UI PAL | F F F R R T | Hex map, unit counters, scenarios |
| `LIFE_SIM` Life, social, artificial-life, science simulation | 11 | SPR TBL GEN UI | F F F F F T | Rule/cellular simulation with views |
| `SANDBOX` Sandbox and open world | 11 | TILE GEN TBL SPR PAL | F F F R R N | Large chunked map, procedural generation |
| `ACTION_TOPDOWN` Top-down action, action-adventure, action RPG | 10 | SPR TILE PAL ENT TBL STORY SND | F F F F F T | Room/tile map, items, dialogue, combat |
| `RTS` Real-time strategy and tactics | 10 | SPR TILE TBL ENT PAL SND | F F F R N N | Real-time units, resources, fog |
| `TEXT_ADV` Text adventure, interactive fiction, MUD | 10 | STORY TBL CHR | F F F F F T | Rooms, parser vocabulary, state |
| `BOARD` Board games | 10 | SPR TILE RULES PAL | F F F F F T | Board, pieces, rules, AI |
| `SURVIVAL` Survival and horror | 10 | SPR TILE TBL ENT STORY PAL SND | F F F R R T | Resources, hazards, atmosphere |
| `CARD` Card games | 9 | SPR TBL RULES PAL | F F F F F T | Deck art, rules, AI |
| `SCROLLER` Scrolling shooter / scrolling action | 8 | SPR TILE PAL ENT SND | R F F F R N | Scrolling tile map, spawn waves, bosses |
| `TACTICS_GRID` Grid tactics, squad combat, strategy/RPG | 8 | SPR TILE TBL PAL ENT STORY SND | F F F F F T | Turn-based units on a grid |
| `EDU_QUIZ` Educational and quiz | 8 | TBL STORY SPR CHR | F F F F F T | Question/lesson tables, scoring |
| `CASINO` Casino and gambling | 7 | SPR TBL SND | F F F F F T | Reels, pay tables, odds |
| `STEALTH` Stealth | 7 | SPR TILE ENT PAL SND | F F F R R N | Vision cones, patrol paths |
| `FIGHTING` Fighting | 6 | SPR ANM PAL SND | R F F R R N | Move sets, hit/hurt boxes, round logic |
| `FP_GRID` First-person grid dungeon / raycaster | 6 | TILE TBL PAL SND MESH | R F F R R T | Grid map, wall textures, monsters |
| `BEATEMUP` Beat em up | 5 | SPR ANM TILE PAL ENT SND | R F F R R N | Belt scrolling, hit boxes, enemy groups |
| `ISO` Isometric action / racing / shooting | 5 | SPR TILE PAL ENT SND | F F F R R N | Isometric tile map with height |
| `ROGUELIKE` Roguelike and dungeon crawler | 5 | CHR TILE TBL GEN | F F F F F T | Procedural levels, permadeath, ASCII or tiles |
| `MUSIC` Music and rhythm | 5 | SND SPR PAL | R R F F R N | Sound/music data, note charts |
| `MULTI_LOCAL` Local multiplayer modes | 5 | CFG | F F F F F N | Input mapping, split/shared screen |
| `ARENA_VECTOR` Arena and vector space (Asteroids, twin-stick) | 3 | SPR MESH PAL ENT SND | F F F F R N | Wrap-around arena, vector or sprite ships |
| `RACING_TOPDOWN` Top-down racing | 1 | SPR TILE TRK PAL SND | F F F F F N | Tile track with checkpoints |

Totals: **371 types**, **2066 type-by-platform combinations** that are feasible (Mac 371, DOS 371, Amiga 371,
C64 371, Apple II 361, CP/M 221, of which most CP/M combinations are text only). This is the size of the final goal
"a manual and an example for each game type on each feasible platform".

## 3. Editor coverage: what exists and what is missing

| Editor | Status | Needed by (archetypes) |
|---|---|---|
| SPR sprite editor | **exists** (C64, Amiga, Apple II, DOS, Mac formats; dataset file .cmsprites) | almost all |
| TILE tile/level editor | **exists** (tile set, map, scrolling level; per-platform exporters) | platform, shooters, RPG, puzzle, maze, iso |
| PAL palette editor | **exists** (capabilities per GPU, hidden on fixed-palette GPUs) | all with custom colours |
| STORY/Flow text game graph | **exists** for text games; needs dialogue trees, variables, conditions, inventory | text and graphic adventures, RPG, education, survival |
| UI forms/instruments (LVGL designer) | **exists** for Mac and DOS; Amiga LVGL in progress; none for C64/Apple II by decision | management, wargame, simulators, education |
| CHR charset editor | **exists** (Charset editor for C64/C128, Apple II and Amiga: 8x8 glyphs, multicolour on Commodore, native bit order exports; .cmchars) | roguelike, text adventure, C64/EGA text games, education |
| **SND sound and music editor** | **exists** (Sound tracker, chip-specific instruments and native exports) | music (5 types) and every action game; SID, Paula, AdLib/OPL, PC speaker, Apple II speaker, Mac sound |
| **ENT entity, wave, path and AI editor** | **exists** (Entities editor with waves, paths and behaviours) | arcade, shooters, stealth, RTS, beat em up, survival |
| **ANM animation and hit-box editor** | **exists** (Animation editor with states, hit boxes and MUGEN .air import/export) | fighting, beat em up, platform, sports |
| **TBL data table editor** (schema, export to C structs) | **exists** (Data editor with typed tables and C, binary, CSV and Mac resource export) | RPG, strategy, management, sports, education, casino, card (about 60% of the types) |
| **SCN scene and hotspot editor** | **exists** (Scenes editor: rooms, drawn hotspots, inventory, exits, playthrough check, C tables; .cmscene) | graphic adventures (13 types) |
| **TRK track and road editor** | **exists** (Track editor: segments with curve and hill, projected road preview, checkpoints, rival cars, C tables; .cmtrack) | pseudo-3D racing, top-down racing, rail shooters |
| **MESH wireframe/vector editor** | **missing** | vehicle simulators, Asteroids-style, first-person space/tank, experimental 3D |
| **HEX hex and grid map editor** (terrain, unit counters, scenarios, fog) | **exists** (Map editor with hex/grid maps, scenarios and C exports) | wargames (11), strategy map (18), grid tactics |
| **GEN procedural generator rules** (seeded maze/dungeon/world) | **missing** | roguelike, maze, sandbox, life simulation |
| **RULES level-pack and rule editor with solver test** | **exists** (Rules editor: Sokoban and sliding-tile packs proven by search, board and card rule sets validated; .cmrules) | puzzle (20), board (10), card (9) |
| CFG input and game settings | missing (small) | every game; local and networked multiplayer |

The roadmap still calls for the MESH, GEN and CFG editors. RULES, SCN, TRK and CHR now exist.

## 4. Platform feasibility notes

- **C64/Apple II/CP/M** are not LVGL targets. Their UI-heavy archetypes (management, wargame, strategy) use text/native
  forms and the data editors; CP/M archetypes are text only.
- **Real-time strategy** is not feasible on Apple II and CP/M (10 types).
- **Networked** games use the platform transport: serial/modem on every platform, IPX/TCP on DOS, AppleTalk on Mac,
  SLIP/TCP on Amiga. Reduced everywhere; a MUD works on CP/M through a serial terminal.
- **Music** is first-class on C64 (SID) and Amiga (Paula); reduced on DOS (needs AdLib/PC speaker), Mac and Apple II.
- Pseudo-3D racing and first-person archetypes are reduced on 8-bit and 68000-class targets (small view window, fewer
  segments or wireframe).

## 5. Deliverables: manual and example for every type on every feasible platform

Scale strategy: write **35 archetype engines** once in portable C over a small retro game HAL (input, sprites, tiles,
text, sound, timing; one backend per platform), then express each of the 371 types as a **data pack** plus a short
type page. The IDE builds the same data pack for each feasible platform through the platform exporters.

| Stage | Content |
|---|---|
| GM0 | Retro game HAL (portable C API) with backends for Mac, DOS, Amiga, C64, Apple II, CP/M; game project template and the data-pack format |
| GM1 | Coverage tooling: `game-type-mapping.csv` is the source of truth; a test checks that every type has an archetype, a manual section and an example data pack for each feasible platform, and a report lists the gaps |
| GM2 | Engines and editors in order of reach: MGMT_SIM, SPORTS, PUZZLE_GRID, STRATEGY_MAP, PLATFORM, VEHICLE_WIRE, RACING_P3D, NETWORKED, GFX_ADV, RPG_PARTY, then the rest; each engine ships with its missing editor |
| GM3 | Manual generation: one manual per archetype (concepts, editors, per-platform notes, step-by-step example) plus a page per type from the CSV (what makes the type different, parameters, example data pack, platform feasibility) |
| GM4 | Examples run and are verified in the authoritative emulator for each feasible platform (screenshot per example, stored as reference) |

Order of work: GM0 and GM1 first (small, unlock everything), then editors and engines by reach (TBL, SND, ENT first).

## 6. Decisions (owner, 2026-12-21)

- An example for a game type may be the archetype engine with a type-specific data pack; 371 distinct engines are not
  planned. Each type still gets its own manual section and its own example data pack with a distinct look and rules.
- Reduced (R) and text-only (T) combinations count as feasible for the final goal.

## Checking coverage

Run `deno task game:coverage` for the list of missing manuals and example
packs, or add `--summary` for totals across the project and by platform.
Use `--json` for a report with totals and each gap's game ID, path, reason,
and platform where applicable. Add `--check` to require complete coverage.
The regular unit tests validate the mapping and exercise the coverage checker
while the manuals and example packs are being developed.

Each game has a path made from the main genre, subcategory and game type in the
CSV. Convert each part to lowercase and replace runs of characters outside
`a-z` and `0-9` with a single hyphen. Remove leading and trailing hyphens.
For example, Fixed-screen action uses `action/arcade-action/fixed-screen-action`.
The genre and subcategory distinguish types that share a name.

- Put the type manual at `docs/games/types/<game-path>.md`. Start with a level-one heading that matches the game type in the CSV, followed by manual text.
- Put an example manifest at `tutorial/games/<game-path>/<platform>/pack.json`
  for each F, R or T entry. Platform directories follow the CSV order:
  `mac`, `dos`, `amiga`, `c64`, `apple2`, `cpm`.

A version 1 manifest records the CSV identity and the files consumed by the
archetype engine. Each file path is relative to the manifest. Each listed file
must exist and contain data. The engine defines the payload format.

```json
{
  "version": 1,
  "gameType": "action/arcade-action/fixed-screen-action",
  "archetype": "FIXED_ARCADE",
  "platform": "c64",
  "files": ["levels/intro.bin"]
}
```

Coverage checks file presence and manifest consistency. Emulator verification
still requires the GM4 launch and screenshot evidence.

## Switchboard template and game HAL

Choose **Switchboard puzzle** under **Game** in the New Project wizard.
Use WASD to move, Space to toggle a cell and its orthogonal neighbours, R to
reset, and Q to quit. The [Logic games manual](games/types/educational/educational/logic-games.md)
covers the CP/M build and its example pack. Edit `puzzle_level.h` to try a
different puzzle.

`retro_game.h` defines input and window events, text, frame pacing, one-bit
tiles and sprites, and a short audio cue. Tiles replace an 8×8 cell. Sprite
rows use the same format, with unset bits leaving the underlying tile
visible. Each backend uses a 40×16 logical grid with an origin at the top
left. Frame pacing follows the backend's native refresh or timer rate.

| Target | Display | Pacing | Sound |
|---|---|---|---|
| Classic Macintosh | QuickDraw window | System tick | System beep |
| DOS Hercules / CGA 640×200 | Native monochrome graphics | Vertical retrace | PC speaker |
| Amiga | Intuition window | `WaitTOF` | `audio.device` |
| C64 | Text with tile and sprite fallback glyphs | Vertical sync | SID |
| Apple II | Text with tile and sprite fallback glyphs | Vertical sync | Monitor bell |
| C128 CP/M | ADM-31 text with fallback glyphs | Turn-based polling | Console bell |

Use Build & Run for the native Macintosh and DOS game templates. They run
as standalone programs without the IDE's designer telemetry.

## Breakwater Ledger template

Choose **Breakwater Ledger** under **Game** to create a coastal shipping
simulation. It ships with two charters and a Data editor pack for markets,
routes and scenario objectives. See the [Logistics strategy manual](games/types/strategy/other/logistics-strategy.md)
for controls, a walkthrough, and the data export workflow.

## Watershed Councils template

Choose **Watershed Councils** under **Game** to play a two-faction strategy
game. Explore a basin, found settlements, research advances, and win by
developing three towns or capturing the rival capital. Edit the included
`watershed.cmhex` in the Map tab. See the [4X strategy manual](games/types/strategy/other/4x-strategy-precursor.md)
for controls and the export workflow.

## Touchline Cup template

Choose **Touchline Cup** under **Game** to play an original three-a-side
football match against the CPU. Team ratings and match length are available
in the Data tab. See the [Association football manual](games/types/sports/team/association-football.md)
for controls and the export workflow.

## Graphical variants (retro_gfx.h)

The character layer (`retro_game.h`, 40×16 cells with 8×8 tiles and sprites that fall back to glyphs) stays the
portable baseline: it is the only layer on CP/M and the reference for every archetype. Where the hardware allows it,
an archetype also gets a **graphical variant** on `retro_gfx.h`: a 256×192 logical screen of 32×24 tiles, 16 logical
colours (mapped to the nearest hardware colour and dithered or hatched on mono and few-colour screens), 8×8 indexed
tiles, sprites of 1 to 4 tiles, the 8×8 text font, `retro_gfx_present()` for frame pacing and `retro_gfx_poll_key()`.

### Choosing Graphics or Text

The New Project wizard keeps its pages. After **Game** it offers each portable game twice: the text template and the
same title with ` (graphics)` in its name (template id suffix `+gfx`, for example `depot-shift+gfx`). The graphical
template copies the engine, the game's `<game>_gfx.h` presentation, the shared art `retro_art.h`, the sprite
dataset `<game>.cmsprites` and the platform backend `retro_gfx_<platform>.c` instead of `retro_game_<platform>.c` and
the bitmap header; the build adds `-DRETRO_GRAPHICS=1` (Retro68 CMake, cc65, amiga-gcc, Open Watcom). The same
`main.c` serves both: it selects the text or graphics drawing at compile time.

| Platform | Backend file | Notes |
|---|---|---|
| Mac | `retro_gfx_mac.c` | QuickDraw window, integer scale |
| DOS | `retro_gfx_vga13h.c`, `retro_gfx_cga320.c`, `retro_gfx_cga640.c`, `retro_gfx_hercules.c` | chosen from the selected display profile |
| Amiga | `retro_gfx_amiga.c` | |
| C64 | `retro_gfx_c64.c` | |
| Apple II | `retro_gfx_apple2.c` | |
| CP/M | none | text only: no graphics hardware in the target |

A graphical template is listed for a platform only when its backend file exists in the IDE, so a missing backend
never breaks the text builds; `deno task game:coverage` reports per platform how many feasible types have a text
version and how many have a graphical variant, and whether the backend is ready or pending.

### Art that survives dithering

The original 8×8 art of all games is defined once in `retro_art.h` and shipped as `<game>.cmsprites` (17 colours: the
16 logical colours and a magenta transparent key), so the **Sprites** editor opens it; a test keeps header and
dataset identical. Rules used for the colours: every shape has a black or white outline or a light and dark
fill side by side, text is always light on black, and two mid tones that dither to the same grey are never adjacent
(brown walls against light grey floors, dark blue water against light green land, pale shirts against dark ones).

### Host backend and tests

`retro_gfx_host.c` implements `retro_gfx.h` in portable C: a 256×192 frame buffer, the 8×8 font, tiles and sprites,
scripted key input (`RETRO_HOST_KEYS`) and 4-bit indexed PNG output (`RETRO_HOST_OUT`, `RETRO_HOST_SCALE`). The
Core tests compile each graphical game with gcc against it, play a key script (for example the solution of Depot
Shift level 1, a football match, a harbor voyage, 150 frames of Cellar Chase) and check a deterministic, non-blank
frame and the resulting game state. Set `UPDATE_GAME_SCREENSHOTS=1` to regenerate the screenshots in the example
folders (`tutorial/games/**/host/*.png`).

### Which archetypes are graphical

| Archetype (example engine) | Text | Graphics | Reason |
|---|---|---|---|
| `PUZZLE_GRID` (Depot Shift) | yes | yes | grid of tiles, redrawn per move |
| `SPORTS` (Touchline Cup) | yes | yes | pitch, player and ball sprites; turn-based, so no timing demands |
| `STRATEGY_MAP` (Watershed Councils) | yes | yes | terrain tiles, towns, unit sprites, fog |
| `MGMT_SIM` (Breakwater Ledger) | yes | yes | icons, bars and a moving ship over the same panels; the tables stay text |
| `MAZE` (Cellar Chase) | no | **yes only** | real-time sprite movement needs the frame loop; a character version would be a different game |
| `FIXED_ARCADE` (Starfall Guard) | no | **yes only** | formation of tiles stepping one cell, six sprites; needs the frame loop |
| `PLATFORM` (Ember Ledges) | no | **yes only** | gravity and one-pixel collision at frame rate; single screen |
| `SCROLLER` (Canyon Strike) | no | **yes only** | tile map scrolled one cell at a time, spawn tables; not on the Apple II (memory) |
| `ACTION_TOPDOWN` (Torchlight Crypt) | no | **yes only** | room tiles, sword, monsters; not on the Apple II (memory) |
| `WARGAME_HEX`, `TACTICS_GRID`, `BOARD`, `CARD`, `ROGUELIKE`, `RPG_PARTY` | yes | next | tile or card art on the same grid engines |
| `TEXT_ADV`, `EDU_QUIZ`, `NETWORKED` | yes | stay text | the content is text; graphics add only an illustration area |

### Order of the next graphical engines

Real-time archetypes need a fixed frame loop, sprite collision and input held across frames, which Cellar Chase now
proves on the host backend. Proposed order, each reusing `retro_gfx.h`, `retro_art.h` and the key-script test:

1. `FIXED_ARCADE` (**done**: Starfall Guard)
2. `ARENA_VECTOR` (wrap-around arena; needs `retro_gfx_line` and rotated sprite frames)
3. `PLATFORM` (**done**, single screen: Ember Ledges; scrolling and multi-screen levels remain)
4. `SCROLLER` (**done**: Canyon Strike, horizontal; `BEATEMUP` remains)
5. `ACTION_TOPDOWN` (**done**: Torchlight Crypt); `STEALTH`, `SURVIVAL` remain (room maps, vision cones, shared with the TILE and ENT editors)
6. `ISO`, `RACING_TOPDOWN`, then `RACING_P3D`, `FP_GRID` and `VEHICLE_WIRE` (need the planned TRK and MESH editors)

On 8-bit targets the real-time engines are reduced: fewer sprites, whole-tile scrolling, one animation frame.

Verification of the four newest engines: each is played on the host backend in the Core tests; all four were built and run
through the IDE pipeline (`SourceBuildPlan.Create` plus the runner's launch arguments) on the Amiga 1200 in WinUAE and the
Commodore 64 in VICE (screenshots in `docs/images/games/`). They build for DOS, Mac and Amiga by the same sources;
the DOS, Mac and Apple II builds were not run live. On the Apple II Starfall Guard and Ember Ledges link with cc65 (not run
live); Canyon Strike and Torchlight Crypt do not fit and are hidden there.
