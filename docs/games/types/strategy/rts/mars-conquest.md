# Mars Conquest

Elomus Aurelianus has a charter to mine ferrite on Mars. The Ceres Syndicate already has a base there. Build a camp on the Red Plain, secure the ore, then fight across five more battlefields to the gate under Olympus. The campaign has six missions, each with its own map and objective.

![The Amiga tactical display in the ClassicStudio host preview](../../../../images/overview/mars-conquest-amiga-preview.png)

![The start of the Red Plain mission on a stock Commodore 64 in VICE](../../../../images/overview/mars-conquest-c64.png)

![The Hercules edition: a selected Legionary with its health in the status line and the unit order panel](../../../../images/overview/mars-conquest-hercules.png)

![The Macintosh Plus edition: a selected Fornax with its health and the Fossor it trains](../../../../images/overview/mars-conquest-mac-plus.png)

The Hercules and Macintosh Plus, SE and Classic editions run full screen in the native 1-bit graphics mode with art drawn for that resolution (see the editions table below).

## Storyline

Rome did not fall. It moved. Eleven centuries after the last legion left the old Empire, the Aurelian family still keeps its records, its eagles and its ambition. Elomus Aurelianus, last of the line, has spent a fortune on a fleet of ore haulers and a contract with the Mars Authority: the right to prospect the Red Plain. He does not want ore. He wants a planet. He lands with one command pod, three legionaries and a scroll that says *Mars is empty, and what is empty belongs to whoever builds on it*.

| Mission | Objective (you always lose if your Castrum falls) | The battlefield |
|---|---|---|
| 1. Castrum Primum (the Red Plain) | Bring home 3,000 ferrite and destroy the Ceres Castrum | Open ground crossed by a broken ridge with two wide passes |
| 2. The Valley of Winds | Destroy every Ceres structure | Two long walls force a zigzag from one end to the other; a turret watches the valley |
| 3. The Long Night | Keep your Castrum standing for eight minutes | Your camp stands inside a ring of cliffs with three gates |
| 4. Iron Gorge | Bring home 5,000 ferrite | A gorge splits the map; two narrow bridges lead to the rich field on the far side |
| 5. The Relay | Bring any unit to the eagle beacon at the old relay mast | Two ridges turn the way there into a long snake past the Ceres camp |
| 6. Olympus Gate | Destroy the Ceres Castrum | The headquarters sits behind walls with a front gate and a narrow way round the back |

The status line shows the time left in mission 3. The beacon of mission 5 also shows on the survey map. Winning a mission leads to the briefing of the next one.

- **Victory.** The eagle stands on the Red Plain. Elomus names his province Roma Nova and orders the first road to be paved to the sky.
- **Defeat.** The dust takes the camp. The scroll is found years later, still sealed.

The story text lives in the `story` table of `assets/data/mars.cmdata`, so it can be edited and translated in the Data editor.

## Start a campaign

1. Choose **New Project > Game > Mars Conquest** on one of the supported target profiles.
2. Select **Finish** to open the workspace at `src/main.c`. Choose **Build & Run**, then press **Enter** at the introduction and again at the mission briefing.
3. Move a Legionary toward the glowing ferrite to reveal the deposit. Your **Castrum** is the command centre. Keep it intact.
4. Open the build list with **B**, choose **Solar Array**, and confirm. Move the placement cursor to free rock touching your Castrum and place it with **Space**. Wait for construction to finish.
5. Build a **Fornax** on adjacent rock, then train a **Fossor** (a finished Fornax also sends out a free one). A Fossor automatically mines revealed ferrite and returns to a Fornax. Watch both the credits and the campaign's ferrite total rise after unloading.
6. Build a **Castra** to train Legionaries. Select a force and attack the Ceres outpost. Each briefing states what ends the mission (see the table above).

Press **1** to **6** at the opening screen to start at that mission.

## Controls

The side panel is context sensitive. Select the Castrum (the construction yard) and it lists the structures you can build; select a building that trains units (Fornax, Castra, Fabrica, Collegium) and it lists that building's own units; the Fornax is the harvesting building, it sends out one Fossor (harvester) when it is finished and trains more. With a single unit or building selected, the status line shows its name and its health (current of maximum); select one or more units and it lists their orders: **Move**, **Attack**, **Harvest** and **Stop**. Click Move or Attack and then click the target on the map (the armed order shows a `>` mark); Harvest and Stop act at once. With nothing selected the panel shows the key hints. **P** saves the battle and **O** loads it (file `mars.sav` next to the game, or on drive 8 on the Commodore 128 and 64 Ultimate); the stock Commodore 64 and the Apple IIe have no room for it. The keys still work: **A** attack, **Enter** move, **S** stop, **H** harvest and **B** the build list.

| Input | Action |
|---|---|
| Cursor keys | Move the command cursor and scroll at the edge |
| Space | Select the unit under the cursor or place the chosen building |
| F | Select all combat units |
| A / Enter | Attack-move / move |
| S / H | Stop / resume harvesting for selected Fossors |
| B / Up and Down / Enter | Open the build list, choose an entry and confirm |
| X | Cancel the build list or placement |
| G, then 1-4 | Store the current selection in a group |
| 1-4 | Recall the group |
| V | Open the survey map or return to the battle |
| R | Buy the Collegium upgrade after the Collegium is complete |
| M / Q | Toggle sound / leave the campaign |

On Macintosh, DOS, Amiga and Atari ST, click a unit or drag across a force. A right click issues a move or attack order, and a click on the radar centres the view. With a one-button Macintosh mouse, Option-click or use **A** or **Enter** after selecting. DOS mouse input needs an INT 33h driver. On the Commodore 64, 128 and 64 Ultimate a 1351 mouse in port 1 shows an arrow pointer and works the same way (left button selects, builds and drags a force, right button orders). Joystick users on Commodore can use port 2 for the cursor and fire for selection. **M** mutes the music only; sound effects keep playing. On the IIe, a connected joystick can move the cursor and select. The keyboard supplies the remaining orders.

## Orders and movement

Units find their own way round cliffs, buildings and walls, through narrow passes and past each other. A move order to rock or a building sends them to the nearest open ground, and a group ordered to one spot gathers around it. On the 8-bit editions a long detour can take a moment to work out before the unit sets off, and only one route is searched at a time. A unit that has no way to its destination (walled in, or an island) stops and waits for a new order.

## The Ceres Syndicate

Ceres pays the same costs and build times as you. It rebuilds lost buildings, adds a Solar Array when short of power, keeps its harvesters working, gathers soldiers and sends them in waves that grow over the mission, turns out to answer attacks on its own property, pulls badly damaged units back to its Castrum and picks a new target once one is destroyed.

## Production

- A **Solar Array** supports a **Fornax** and a **Castra**. The Fornax trains Fossors, and the Castra trains infantry and unlocks the Turris.
- A **Murus** is a quick way to steer approaching infantry around a corner. A **Turris** protects refinery access while your mobile force is away.
- The full tree adds the **Fabrica** for Cursors and Testudos and the **Specula** for reconnaissance. Missions 2 to 6 unlock the **Collegium**, which enables repairs and upgrades and produces Ballistae and Aquilae.
- Bring more than one Fossor into service early. Credits spent on construction do not reduce the mission's ferrite tally. Low power slows both construction and weapons.

## Editions

| Target | Campaign and hardware |
|---|---|
| Macintosh Plus, SE and Classic | A full-screen 512 x 342 window drawn natively with QuickDraw CopyBits (no scaling, no dithering) with hand-pixeled 1-bit tiles, 16 x 16 cells, a larger map window and a wider command panel. The menu bar is hidden while the game runs. |
| Atari ST and STE, colour | 64 x 64 maps, 48 actors in low resolution with the mouse; see the [Atari ST guide](../../../../platforms/atari-st.md). |
| Atari ST and STE, monochrome | The full 640 x 400 screen with the 1-bit art, 16 x 16 cells, a 30 x 24 map window and the mouse. |
| Colour Macintosh | 64 x 64 maps, 48 actors, larger rings and approaches, and a 16-colour QuickDraw presentation. |
| DOS CGA | 48 x 48 maps, 32 actors, a compact command post and high-contrast stamps for the 320 x 200 display. |
| DOS Hercules | Runs full screen on the 720 x 348 Hercules graphics page with hand-pixeled 1-bit art, 16 x 16 cells and a larger command panel (mars_herc.c, mars_mono.h). |
| DOS VGA | 64 x 64 maps, 48 actors and a 16-colour command post with the full tech tree. |
| Amiga | 64 x 64 maps, 48 actors, diagonal valleys, planar tiles, mouse selection, a construction progress bar and separate Paula music and effects. |
| Commodore 64 and Ultimate stock | 32 x 32 maps, 20 actors, eight tech entries, multicolour VIC-II terrain, a hires HUD, hardware command cursor and SID audio. |
| Commodore 128, VIC-IIe 40 column | The compact campaign with separate reconnaissance routes and a native C128 executable. |
| Commodore 64 Ultimate, full | 48 x 48 maps (what fits beside the program), 48 actors, wider radar, the full tech tree, a banked cartridge build, REU-backed map caching and turbo when detected. |
| Commodore 64 Ultimate, large tiles | The full campaign on a multicolour bitmap with 16 x 16 pixel tiles (11 x 10 map cells on screen), 48 MHz turbo on a U64, a 16 MB REU and a cartridge image (the program only runs from the `.crt`). Art in `assets/sprites/mars_large.cmsprites`. |
| Enhanced Apple IIe, 128 KB | 32 x 32 maps, 20 actors, eight tech entries, dedicated seven-dot Hi-Res art, an auxiliary-memory map cache and speaker effects. |

### Large tiles on the Ultimate

Choose the template **Mars Conquest (large tiles, U64 turbo)** for a C64 Ultimate profile. Enable a 16 MB REU in the
Ultimate menu and start `build/<name>.crt`; *Build and run* does this in VICE. Edit the tiles in the **Sprites** editor
(one sprite per terrain, structure and unit; the palette index is the C64 colour; light green and green are the player's
colours and become red and brown for the opponent). Each 8 x 8 cell can use three colours besides black.
Open rock has four pictures, the frames of the `rock` sprite; each place on the map keeps the same one. Add or remove
frames to change the variety (one to four).

![Large tiles in VICE](../../../../images/commodore/mars-large-tiles.png)

## Edit a campaign

| Workspace asset | Editing task |
|---|---|
| assets/levels/red_plain, valley_of_winds, glass_dunes, iron_gorge, relay_ridge and olympus_gate (.cmlevel), one for each mission in that order | Paint terrain and place units, structures and ore. Place a ferrite object on a ferrite tile and set its amount. A Castrum for each side must have a route to ferrite, to the other camp and to the beacon. Mission 5's goal is the **beacon** object. |
| assets/units/mars.cmunit | Set the unit footprint, squad size and ordered sprite layers. |
| assets/sprites/mars.cmsprites | Draw terrain and the individual layers used by the unit blueprints. |
| assets/palettes/mars.cmspal | Adjust artwork colours for the edition. |
| assets/data/mars.cmdata and mars.cmtech | Tune costs, combat, harvest pacing, story text, unlocks and prerequisites. The `economy` table has one row per mission: `objective` (`outpost`, `annihilate`, `survive`, `harvest`, `reach` or `headquarters`), starting credits `start` and the `goal` (ferrite for `outpost` and `harvest`, seconds for `survive`). The `ai` table has a row per mission too, including the number of `harvesters` Ceres keeps. The last row of each belongs to the test map. |
| assets/sound/mars.cmsound and assets/config/mars.cmcfg | Edit mission themes, effects and controls. |
| assets/tests and assets/levels/test_map.cmlevel | Replay the thirteen endings (a win and a loss for each mission, and quit) in Tests with a compact deterministic battle. |

Battles saved with an earlier version of the game cannot be loaded. A project made with the earlier two-mission game does not have the new maps and table columns and no longer builds with this version of the IDE; create a new project and copy your artwork across.

Save the assets and build again to regenerate the C tables. File and object IDs used in the campaign are stable. Keep the existing IDs when changing stats or sprite layers so that references in the maps, tech tree and AI still resolve.
