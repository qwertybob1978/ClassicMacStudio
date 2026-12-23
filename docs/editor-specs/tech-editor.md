# Specification: Tech editor (`tech`, `.cmtech`)

A visual editor for dependency trees: the build prerequisites of a real-time strategy game (Mars Conquest), the research tree of a turn-based empire game (the Civilization type), skill trees of role-playing games and upgrade paths of management games. One document model, one editor, two modes of use. Read first: [editor-specs.md](../editor-specs.md) section 1 (the contract) and 1.7 (content in editable assets), [mars-conquest.md](../game-specs/mars-conquest.md) (the first user). Related: [Level editor](level-editor.md), [Unit editor](unit-editor.md), [Terrain editor](terrain-editor.md).

## 1. Purpose

* Author a **directed acyclic graph** of technologies, buildings, units or abilities with prerequisites, costs, effects and availability, see it as a diagram, and check it (cycles, unreachable nodes, dead ends, balance).
* Be general: a node is a *thing that can be unlocked*. Two styles are supported by the same data:
  * **Build mode (RTS):** a node is unlocked by owning certain structures ("requires Fornax and Specula"); costs are credits and build time.
  * **Research mode (Civ type, skill trees):** a node is unlocked by spending research points over turns; eras group the nodes; effects change the rules (unlock a unit, +10 percent food, new government).

## 2. Files and registration (editor-specs.md 1.1)

| What | Where |
|---|---|
| Document model, JSON, validation | `src/ClassicMacIde.Core/Assets/TechDocument.cs` (`TechDocument`, `TechNode`, `TechEdge`, `TechEffect`), `TechValidator.cs`, `TechBalance.cs` |
| C exporter | `src/ClassicMacIde.Core/Assets/TechExporters.cs` (`tech_table.h`) |
| Editor id and capability | `EditorIds.Tech` in `EditorLayout.cs`, shown for `GameProfile.Rts` and a new `GameProfile.Empire` (Civ type, turn-based strategy) and, optionally, role-playing and management profiles that opt in; hidden elsewhere |
| WPF tab | `src/ClassicMacIde.App/MainWindow.Tech.cs`, `TechGraphCanvas.cs` (builds on `NodeEditorControl`) |
| Open by extension and tab id | `MainWindow.GameAssets.cs` (`.cmtech`), `DockWorkspace.cs`, `PanelPlacement.cs` |
| Tests | `tests/ClassicMacIde.Core.Tests/TechEditorTests.cs`, `EditorLayoutTests.cs`, `DockLayoutTests.cs` |

## 3. File format `.cmtech` (version 1)

```json
{
  "version": 1,
  "mode": "build",
  "resources": ["credits", "power"],
  "eras": [ { "id": "era1", "name": "Landing", "order": 0 } ],
  "groups": [ { "id": "defence", "name": "Defence", "color": 3 } ],
  "nodes": [
    { "id": "fornax", "name": "Fornax", "kind": "structure", "dataRef": "structures.fornax",
      "era": "era1", "group": "economy", "x": 3, "y": 1,
      "cost": { "credits": 400 }, "time": 20, "repeat": false,
      "requires": { "all": ["solar"], "any": [] }, "excludes": [],
      "availableIn": [1, 2],
      "effects": [ { "type": "unlock", "target": "fossor" } ] },
    { "id": "ballistics", "name": "Ballistics", "kind": "tech", "cost": { "research": 120 }, "time": 0,
      "requires": { "all": ["mathematics"], "any": ["bronze", "iron"] },
      "effects": [ { "type": "unlock", "target": "ballista" },
                   { "type": "modifier", "stat": "range", "scope": "unit:ballista", "op": "add", "value": 1 } ] }
  ]
}
```

* **`mode`**: `build` or `research`; it only changes the UI vocabulary and which validations apply (research costs are points per turn, build costs are credits and ticks).
* **Node fields:** `id` (identifier), `name`, `kind` (`structure`, `unit`, `tech`, `ability`, `policy`), `dataRef` (an optional `table.id` reference into the game's `.cmdata` so cost and time are read from one place), `era`, `group`, editor position `x`,`y`, `cost` (a map of resource id to integer), `time`, `repeat` (number of levels, 1 means once), `requires` (**AND list and OR list**: the node unlocks when every `all` entry and at least one `any` entry, if any, is owned), `excludes` (mutually exclusive choices, for policies and branching), `availableIn` (mission numbers or civilisation ids), `effects`.
* **Effects:** `unlock` (a target id from the data tables), `modifier` (`stat`, `scope`, `op` in `add` `mul_percent` `set`, `value`), `grant` (resource or unit), `flag` (a named game flag the code tests). The set is closed and exported as tables; any rule that needs more is game code reading the `flag`.
* **Eras and groups** are only grouping for layout and for exporting a per-era cost scale (`eraScale`).
* **Limits:** 255 nodes per document (ids are 8 bits in the export), 4 prerequisites per node (2 `all` and 2 `any` in the compact 8-bit export; the editor warns when a node exceeds the target platform's form), 8 resources, 16 eras, 16 groups.
* Reader rejects unknown fields' types, duplicate ids, edges to missing nodes; the writer is deterministic.

## 4. Editor UI

* **Graph canvas:** nodes as cards (icon from the sprite set, name, cost, time), edges as arrows (solid for `all`, dashed for `any`, red for `excludes`). Drag nodes, connect by dragging from an output port to an input port, delete edges, select several, align and distribute, snap to a grid. Pan, zoom (10 to 300 percent), minimap, fit.
* **Auto-layout:** "Arrange by era" puts eras in columns (research mode) or "arrange by depth" in tiers from the roots (build mode), minimising crossings with a barycentre pass; manual positions are kept when the user drags.
* **Inspector:** all node fields; the cost, time and name read from the linked data row are shown and edited in place (writing back to the `.cmdata` row), with an "unlink" option. A requires editor listing AND and OR prerequisites as chips, with search by id.
* **Palette of units and structures:** a side list of every id from the data tables (and the unit document), drag one onto the canvas to create a node.
* **Views:** *Tree* (the graph), *Matrix* (a table of all nodes against prerequisites, for fast editing), *Mission filter* (grey out nodes not available in mission N or for civilisation C), *Cost curve* (a plot of total cost by depth or by era).
* **Validation panel and balance panel** (section 5) and an **Unlock simulator**: pick a set of owned nodes and see what becomes available, to check the intended order.
* **Undo and redo** on the shared `UndoStack`; every drag, connect or field edit is one step.
* **Keyboard:** `Del` delete, `Ctrl+D` duplicate with prerequisites, `Ctrl+F` find node, arrows nudge, `Space` toggles the inspector.

## 5. Validation and balance

Errors (block export) and warnings:

* **Errors:** a cycle (the cycle is highlighted), a prerequisite or effect target that does not exist in the data tables or the unit document, duplicate ids, a node that excludes its own ancestor, a node whose `availableIn` makes it unreachable (a prerequisite is not available in that mission), more prerequisites than the target form allows.
* **Warnings:** unreachable from the roots, no effect and nothing depends on it (a dead end), cost zero for a non-root node, an era with no nodes, a unit in the data tables that no node unlocks (so the player can never build it).
* **Balance (`TechBalance`)**: given an income model (resources per minute or per turn, taken from the data `economy` table or entered by hand) it computes the earliest time every node can be owned along the cheapest path, shows the critical path, and flags nodes that are reachable much earlier or later than their era suggests. For research mode it shows turns to complete each era. It is advisory; the numbers are integers and deterministic, so tests can assert them.

## 6. Exporter and runtime

`tech_table.h` produced by the build:

```c
#define TECH_COUNT 23
static const unsigned char tech_all[TECH_COUNT][2]  = { {255,255}, {0,255}, ... };  /* 255 = none */
static const unsigned char tech_any[TECH_COUNT][2]  = { ... };
static const unsigned char tech_excl[TECH_COUNT][2] = { ... };
static const unsigned short tech_cost[TECH_COUNT][TECH_RES] = { ... };
static const unsigned short tech_time[TECH_COUNT] = { ... };
static const unsigned char tech_avail[TECH_COUNT] = { 0x03, ... };    /* bit per mission or civilisation */
static const unsigned char tech_unlocks[]  = { node, target kind, target id, ... , 255 };  /* flat effect list */
```

* The runtime keeps a bitset of owned nodes (`TECH_COUNT` bits) and answers `can_build(id)` with a few table reads; no recursion, no allocation. Effects of `modifier` type are applied by a generic routine over the flat list, or read lazily by the game (`tech_stat(unit, stat)`).
* The 8-bit editions use `unsigned char` ids and the trimmed form (two prerequisites); the exporter fails with a clear message when a node does not fit, rather than truncating.
* Memory: about 14 bytes per node in the full form, 6 in the compact form (23 nodes: 320 bytes or 140 bytes).

## 7. Examples to ship

* `mars.cmtech` for Mars Conquest (the tree in mars-conquest.md section 2.4, with the mission 2 availability masks).
* A sample research-mode document `empire.cmtech` (about 40 nodes in 4 eras) as the starting point for the Civ type game, with a short manual page.

## 8. Tests (all mandatory)

* Model: JSON round trip, deterministic writer, every rejection case of section 3.
* Validator: cycle detection (direct and through `any`), unreachable nodes, missing references, exclusion conflicts, mission availability, limits; unit tests on small hand-built graphs.
* Balance: golden earliest-time results for the Mars tree under a fixed income; the critical path.
* Exporter: golden `tech_table.h` for the Mars tree; the 8-bit form fails on a 3-prerequisite node; a `gcc -std=c89 -pedantic` compile of the generated header with a tiny driver that checks `can_build` for a sequence of unlocks (skipped without gcc).
* Editor: layout (auto arrange is deterministic), undo and redo, linking to a data row writes back the cost.
* Layout: `EditorLayoutTests` entries per profile (`Rts`, `Empire` show Tech; Puzzle, Racing and the others hide it), `DockLayoutTests`.
* Workspace round trip (editor-specs.md 1.7).

## 9. Definition of done

editor-specs.md section 6, plus: Mars Conquest reads `tech_table.h` and no tech tree is left in C source; the user manual has "Editing a tech tree" for both modes with screenshots of our own output; the developer manual documents the format, the effect registry and the exporter; `game-progress.md` updated.
