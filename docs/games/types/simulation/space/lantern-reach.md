# Space trading and combat

**Lantern Reach** is an original wireframe game of a small skiff that carries goods between eight lantern ports and
fights off the raiders on the way. The ships are meshes of the shared 3D engine.

| Flight, Hercules 720 x 348 | Chart, Hercules |
|---|---|
| ![Lantern Reach in flight, MS-DOS Hercules in DOSBox](../../../../images/lantern-reach-hercules.png) | ![Lantern Reach chart, MS-DOS Hercules in DOSBox](../../../../images/lantern-reach-hercules-chart.png) |

![Lantern Reach in flight, MS-DOS VGA in DOSBox](../../../../images/overview/lantern-reach-dos-vga.png)

## Play

| Where | Keys |
|---|---|
| Docked | W / S choose goods, D buy, A sell, R repair, Space open the chart, Q quit |
| Chart | A / D choose a port, Space launch, S back to the dock |
| Flight | A / D turn, W / S pitch, R / F speed, Space fire, Q quit |

Cursor keys work like W, A, S and D. You start with 200 credits at Ember Quay. **Win** by having 1600 credits while
docked; **lose** when the hull reaches 0.

The compass strip in the instrument panel shows the bearing to the lantern of the destination port (the tall mark) and to
raiders and cargo pods; the ends of the strip are behind you, and the narrow gauge beside it shows above and below. Fly
towards the lantern to dock. The two far ports, Rime Anchor and Ashen Gate, pay best and are as dangerous as Lastlamp. Raiders shoot straighter
with every one you break (up to twenty).

A destroyed raider pays a bounty and leaves a pod of ore that you can fly into.

## Editions

| Platform | Display |
|---|---|
| MS-DOS, VGA (386) | 256 x 192 canvas in mode 13h |
| MS-DOS, Hercules | native 720 x 348, full screen, 1-bit; use a 286 or, better, a 386 |
| Macintosh Plus and SE | native 512 x 342, 1-bit |
| Atari ST and STE, monochrome monitor | native 640 x 400, 1-bit |
| Other Macintosh, Amiga | 256 x 192 canvas |

CGA is not offered (8088 machines, and the colours dither to an unreadable picture in 640 x 200). The 8-bit machines are
left out because the perspective maths is too slow for them.

Frame rates in flight, DOSBox 0.74 (emulator figures, not timed on hardware): Hercules about 4.5 frames a second at
3000 cycles and 13 at 8000; VGA about 14 at 8000 cycles.

## What you can change

| File | Content | Editor |
|---|---|---|
| `assets/data/lantern.cmdata` | rules, ports, goods, raiders, messages | Data |
| `assets/levels/chart.cmlevel` | where the ports are; each port digit appears once | Level |
| `assets/meshes/*.cmmesh` | the ships, the lantern, pod and rock; `skiff` holds the camera | Mesh |
| `assets/config/controls.cmcfg` | key bindings | Config |
| `assets/sound/lantern.cmsound` | tune and effects | Music designer |

The design is in the [specification](../../../../game-specs/lantern-reach.md). How to create the project is in the
[user manual](../../../../userManual.md#lantern-reach-and-thistle-raid).
