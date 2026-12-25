# Lantern Reach: specification

An original first-person wireframe game of trade and combat for ClassicStudio, built on the mesh engine (`retro_mesh.c`)
that Vector Arena uses. Player manual: [Lantern Reach](../games/types/simulation/space/lantern-reach.md).

## Premise and loop

The player owes a debt and owns a small skiff. Six ports of the reach each hang a great lantern that ships steer by.
Buy goods where they are cheap, choose a destination on the chart, fly there, deal with raiders on the way, sell.
The game is won by holding 1600 credits while docked, lost when the hull reaches 0.

## Screens

Title, dock (trade and repair), chart, flight, ending.

## Rules

| Item | Value (editable) |
|---|---|
| Start credits, goal | 200, 1600 |
| Hull, hold | 100, 20 units |
| Laser damage, range, heat | 34, 3500, 18 per shot, no fire above 80 |
| Raider (hull, speed, damage, hit chance, bounty) | 60, 22, 6, 35 %, 60 |
| Lancer | 100, 18, 9, 30 %, 120 |
| Leg length | 3500 + 450 x chart distance, docking within 450 |

The number of raiders on a leg is the destination's danger (0 to 3). A broken raider leaves a drift pod worth one unit
of ore. Two rocks lie near each course. There is no inertia: speed is 1 to 8 steps, pitch is limited to about 56 degrees.

## Content files

| File | Editor | Holds |
|---|---|---|
| `lantern.cmdata` | Data | rules, goods, ports with their prices and danger, raiders, every message |
| `chart.cmlevel` | Level | where the ports lie (digits 1 to 6) |
| `raider`, `lancer`, `lamp`, `pod`, `rock`, `skiff` `.cmmesh` | Mesh | the wireframes; `skiff` also holds the camera |
| `controls.cmcfg` | Config | keys |
| `lantern.cmsound` | Music designer | tune, effects, jingles |

## Platforms and displays

DOS (VGA on the portable 256 x 192 canvas; Hercules natively at 720 x 348), Amiga (portable canvas),
Macintosh (portable canvas on colour machines; Plus and SE natively at 512 x 342). The 8-bit machines are left out:
the perspective maths of the engine is 32 bit and a full flight frame would take well over a second on a 1 MHz 6502.
CGA is left out too: it sits in 8088 machines, and in 640 x 200 the colours dither away until the wireframes and the
instruments are hard to read. The Hercules edition wants at least a 286 or 386.

## Out of scope

Missiles, docking manoeuvres, equipment upgrades, saved games, a wider galaxy.
