# Game archetype progress

The IDE does not build 371 separate engines. Every classic game type is a **data pack on one of 35 archetypes** (an engine
template plus the editors it needs). This page shows which archetypes already have a playable example and a manual, which
are open, and what blocks them. Which example runs on which machine is in
[Platforms, examples and tests](platforms-and-examples.md); each finished example has a manual under `docs/games/types/`.

Status: **Done** (example workspace, manual, ending tests), **Partly** (an example exists for one flavour of the archetype;
more types are data packs still to add), **Open** (nothing yet), **Blocked** (needs an editor that does not exist yet).

## Done or partly done

| Archetype | Status | Example | Manual |
|---|---|---|---|
| Grid and falling-block puzzles | Done | Depot Shift (Sokoban), portable puzzle | [Sokoban puzzle](games/types/puzzle/logic-and-spatial/sokoban-puzzle.md) |
| Sports | Partly | Touchline (football) | [Association football](games/types/sports/team/association-football.md) |
| Management and economic simulation | Partly | Harbor Ledger | [Logistics strategy](games/types/strategy/other/logistics-strategy.md) |
| Pinball (scrolling table) | Done | Orbit Pinball (Mac, DOS, Amiga) | [Scrolling pinball](games/types/action/pinball/scrolling-pinball.md) |
| Pseudo-3D racing | Done | Sunset Circuit (Mac, DOS, Amiga, C64; not Apple II) | [Pseudo-3D racing](games/types/racing/pseudo-3d/pseudo-3d-racing.md) |
| City-building simulation | Partly | Metro Planner (Mac, DOS, Amiga) | [Metro Planner](games/types/simulation/city-builder/metro-planner.md) |
| Map strategy | Partly | Watershed Councils | [4X strategy precursor](games/types/strategy/other/4x-strategy-precursor.md) |
| Maze and grid chase | Done | Cellar Chase (Level editor) | [Maze chase](games/types/maze/maze/maze-chase.md) |
| Fixed-screen arcade | Done | Starfall Guard | [Fixed shooter](games/types/shooter/shoot-em-up/fixed-shooter.md) |
| Platformer | Done | Ember Ledges (single screen); Comet Courier (side-scrolling, Mac, DOS, Amiga, C64, Apple IIe 128K) | [Single-screen platformer](games/types/action/platform/single-screen-platformer.md), [Side-scrolling platformer](games/types/action/platform/side-scrolling-platformer.md) |
| Scrolling shooter | Done | Canyon Strike | [Horizontal scrolling shooter](games/types/shooter/shoot-em-up/horizontal-scrolling-shooter.md) |
| Top-down action-adventure | Done | Torchlight Crypt | [Top-down action-adventure](games/types/adventure/action-adventure/top-down-action-adventure.md) |
| Arena and vector space | Partly | Vector Arena | [Vector Arena](games/types/action/arena/vector-arena.md) |
| Roguelike and dungeon crawler | Partly | Crypt Delve | [Crypt Delve](games/types/role-playing/dungeon/crypt-delve.md) |
| Local multiplayer modes | Partly | Pong Duel | [Pong Duel](games/types/sports/local-multiplayer/pong-duel.md) |
| Graphic adventure / investigation | Partly | HCM | [HCM](games/types/adventure/investigation/hcm.md) |
| Board games | Partly | Flip Fields (Reversi-style, computer player) | [Flip Fields](games/types/board/reversi/flip-fields.md) |
| Card games | Partly | Twenty-One Table (blackjack-style) | [Twenty-One Table](games/types/cards/blackjack/twentyone-table.md) |
| Casino and gambling | Partly | Lucky Reels (slot machine) | [Lucky Reels](games/types/casino/slot-machine/lucky-reels.md) |
| Educational and quiz | Partly | Logic games | [Logic games](games/types/educational/educational/logic-games.md) |
| Text adventure | Partly | Text adventure sample | tutorials |
| Party RPG (`RPG_PARTY`) | Done | Bellroot Caravan | [Bellroot Caravan](games/types/role-playing/party/bellroot-caravan.md) |
| Grid tactics (`TACTICS_GRID`) | Done | Floodplain Signals | [Floodplain Signals](games/types/strategy/tactics/floodplain-signals.md) |
| Fighting (`FIGHTING`) | Done | Kiln Circuit | [Kiln Circuit](games/types/action/fighting/kiln-circuit.md) |
| Stealth (`STEALTH`) | Done | Glass Archive | [Glass Archive](games/types/action/stealth/glass-archive.md) |

Bellroot Caravan, Floodplain Signals, Kiln Circuit and Glass Archive use the shared sound layer, with editable
Music designer scores, gameplay cues and ending jingles. The Apple II graphical editions play effects through the speaker.

## Open, by number of game types

| Archetype | Types | Needs |
|---|---|---|
| Management and economic simulation (more types) | 31 | data tables, event rules: new data packs only |
| Sports (more types) | 28 | rosters, field/court data: new data packs only |
| Vehicle and cockpit simulators | 14 | Open: Mesh supplies models. Needs vehicle dynamics and cockpit UI. |
| Rail shooters | 13 | scaled sprites |
| Networked and online | 13 | serial/modem transport plus a base archetype |
| Life and artificial-life simulation | 11 | Open: Generator supplies cellular rules. Needs a simulation game. |
| Sandbox and open world | 11 | Open: Generator supplies terrain. Needs streaming and chunk persistence. |
| Hex wargames | 11 | hex-map editor with units and scenarios |
| Real-time strategy | 10 | [Mars Conquest](games/types/strategy/rts/mars-conquest.md) includes two missions, target-specific maps and displays, and Level, Tech tree and Units editors. |
| Survival and horror | 10 | resources and hazards on tile maps |
| Board games | 10 | rules editor with level packs and AI |
| Card games | 9 | deck art, rules, AI |
| Casino and gambling | 7 | reels, pay tables, odds |
| Grid tactics and squad combat | 8 | turn-based units on a grid |
| Stealth | 7 | vision cones, patrol paths |
| Fighting | 6 | move sets, hit and hurt boxes |
| First-person grid dungeon / raycaster | 6 | Open: Mesh supplies wall geometry. Needs a first-person engine. |
| First-person shooter in a landscape (bump-mapped height field) | new | [Ridgefall](games/types/shooter/first-person/ridgefall.md) on MS-DOS VGA (16 frames a second at 25000 DOSBox cycles). Maps are edited in the [Terrain editor](editor-specs/terrain-editor.md). Open: the other editions of the [specification](game-specs/bump-mapped-fps.md). |
| Beat-em-up | 5 | belt scrolling, hit boxes, enemy groups |
| Isometric action | 5 | isometric tile map with height |
| Music and rhythm | 5 | note charts on top of the Music designer |

## Editors the open archetypes still need

| Editor | Unblocks |
|---|---|
| Track editor extensions, hex-map editor | racing, hex wargames |

Graphical editions use the shared sound layer where it fits ([developer manual](developerManual.md)), authored in the Music designer; the 6502 editions that have no room (Watershed Councils on the C64 and Apple II 128K, Breakwater Ledger, Ember Ledges and the three table games and Comet Courier on the Apple II, HCM on the C64) are silent, and the Apple II plays effects only.

### Full music edition (voice budget)

On the Amiga every example except Sunset Circuit, Vector Arena and Metro plays three tune channels plus one effect channel. On the C64 the following games gained three tune tracks (free bytes below `$8800` measured with cc65 after the change; the smallest are about 0x3EE): Depot, Touchline, Maze, Starfall Guard, Comet Courier, Crypt Delve, Pong Duel, Bellroot, Floodplain, Kiln and Glass. Left classic because the remaining room is under about 768 bytes: Harbor (0xE7 free), Ember Ledges (0x106), Canyon Strike, Torchlight Crypt, Sunset Circuit, Flip Fields, Twenty-One Table, Lucky Reels; Watershed and HCM stay silent; Vector Arena is drawing-bound; Metro is not on the C64. Frame time was not measured on hardware.

The implementation contract for Mesh, Generator and Config is in the [editor specifications](editor-specs.md).

The Commodore 64 Ultimate (`c64u`) now exists as a platform: every example that is offered for the C64 is offered there and builds to the same program (tier A of the [advanced editions plan](platform-specs/c64-ultimate.md) is not started: the held-back games, sound for the silent editions, and the enhanced editions come in later phases). It is tested in VICE and against a fake server; the [hardware checklist](./hardware-checklist-c64u.md) is open.

Existing editors (sprites, tiles, palette, charset, data tables, entities, animation, sound and the Music designer, rules,
scenes, tracks) are listed with their platforms in the [user manual](userManual.md).

## How to read feasibility per platform

Each archetype is full (F), reduced (R: lower resolution, fewer sprites or colours), text or character graphics only (T), or
not worthwhile (N) on each machine. The Apple II and CP/M reach text or reduced editions for most archetypes; the Amiga,
MS-DOS PCs and the Mac reach full editions for most. The per-example result (which machines it was built and run on) is in
[Platforms, examples and tests](platforms-and-examples.md).

Performance measurements for the current rendering pass are pending. The [improvement manual](improvement-manual.md#7-suggested-order-of-work)
records the implemented paths and the first games to measure. Game availability and sound entries above still describe
the current editions.
