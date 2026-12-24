# Diagonal bomber

**Thistle Raid** is an original bomber game: an old aircraft flies up a valley drawn as a diagonal strip that scrolls
down to the left. Take off from the runway, bomb and strafe the targets, avoid the flak, then land again.

| Hercules 720 x 348 | VGA |
|---|---|
| ![Thistle Raid, MS-DOS Hercules in DOSBox](../../../../images/thistle-raid-hercules.png) | ![Thistle Raid, MS-DOS VGA in DOSBox](../../../../images/overview/thistle-raid-dos-vga.png) |

## Play

| Key | Action |
|---|---|
| R / F | open / close the throttle |
| W / S | climb / dive |
| A / D | move left / right across the valley |
| Space | fire the guns (needed to hit what stands level with you) |
| E | drop a bomb |
| Q | quit |

Roll down the runway with R and lift off with W. Each sortie asks for a number of targets (5 in the lower valley, 7 in
the upper) and a landing back on the runway. The valley wraps, so a missed target comes round again. You have three
lives; flak and ground collisions cost armour and lives. The mark under the aircraft is its shadow.

## Editions

| Platform | Display |
|---|---|
| MS-DOS, VGA (386) | 256 x 192 canvas in mode 13h |
| MS-DOS, Hercules | native 720 x 348 with its own 1-bit art; needs a fast machine (see below) |
| Macintosh Plus and SE | native 512 x 342 with the 1-bit art |
| Other Macintosh, Amiga | 256 x 192 canvas |

CGA and the 8-bit machines are not offered: the scrolling picture is too slow there.

Frame rates, DOSBox 0.74 (emulator figures, not timed on hardware): Hercules about 2 frames a second at 3000 cycles,
5.5 at 8000 and 13 at 20000, so it wants a fast 386; VGA about 7 at 8000 cycles and 17 at 20000. The game advances once
per frame, so it runs slowly on a slow machine.

## What you can change

| File | Content | Editor |
|---|---|---|
| `assets/levels/mission1.cmlevel`, `mission2.cmlevel` | the two valleys (bottom row is the start) | Level |
| `assets/sprites/thistle.cmsprites` (colour) or `thistle_mono.cmsprites` (1-bit editions) | every picture | Sprites |
| `assets/data/thistle.cmdata` | rules, terrain kinds, messages | Data |
| `assets/config/controls.cmcfg` | key bindings | Config |
| `assets/sound/thistle.cmsound` | tune and effects | Music designer |

The design is in the [specification](../../../../game-specs/thistle-raid.md). How to create the project is in the
[user manual](../../../../userManual.md#lantern-reach-and-thistle-raid).
