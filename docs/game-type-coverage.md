# Game type coverage (1980s game types)

Source: `Download 1980s Video Game Types (CSV).csv` (371 game types in 40 genre/subcategory groups).
Machine-readable result of this analysis: `game-type-mapping.csv` (every type with its archetype, required editors and
per-platform feasibility).

## 1. Method

371 types cannot each get their own engine. Almost all of them are the same few mechanics with different rules, art
and data. Every type is therefore mapped to one of **36 game archetypes** (an engine template plus a set of editors);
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
| CHR charset editor | planned (G4) | roguelike, text adventure, C64/EGA text games, education |
| **SND sound and music editor** | **missing, not in the plan** | music (5 types) and every action game; SID, Paula, AdLib/OPL, PC speaker, Apple II speaker, Mac sound |
| **ENT entity, wave, path and AI editor** | **missing** (tile editor only places entities) | arcade, shooters, stealth, RTS, beat em up, survival |
| **ANM animation and hit-box editor** | **missing** (dataset has frames and timing, no hit boxes or states) | fighting, beat em up, platform, sports |
| **TBL data table editor** (schema, export to C structs) | **missing** | RPG, strategy, management, sports, education, casino, card (about 60% of the types) |
| **SCN scene and hotspot editor** | **missing** | graphic adventures (13 types) |
| **TRK track and road editor** | **missing** | pseudo-3D racing, top-down racing, rail shooters |
| **MESH wireframe/vector editor** | **missing** | vehicle simulators, Asteroids-style, first-person space/tank, experimental 3D |
| **HEX hex and grid map editor** (terrain, unit counters, scenarios, fog) | **missing** (tile editor has no hex mode or scenario layer) | wargames (11), strategy map (18), grid tactics |
| **GEN procedural generator rules** (seeded maze/dungeon/world) | **missing** | roguelike, maze, sandbox, life simulation |
| **RULES level-pack and rule editor with solver test** | **missing** | puzzle (20), board (10), card (9) |
| CFG input and game settings | missing (small) | every game; local and networked multiplayer |

Conclusion: the current editors (sprites, tiles/levels, palette, text-game flow, LVGL forms) cover the **visual
asset** side of about a third of the archetypes. To reach every game type we need ten more editors; the three with the
biggest reach come first: **TBL data tables, SND sound and music, ENT entities/waves/paths**. Next in value: HEX,
ANM, RULES, SCN, then TRK, MESH, GEN, CFG, CHR.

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

Scale strategy: write **36 archetype engines** once in portable C over a small retro game HAL (input, sprites, tiles,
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
