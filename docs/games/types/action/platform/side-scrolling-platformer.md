# Side-scrolling platformer

**Comet Courier** is an original side-scrolling platformer in the spirit of the classic episodic shareware platformers
(the `SCROLLER` profile). The courier runs, jumps and uses springs through a 96 by 24 tile world that scrolls in both
directions, collects gems and a keycard, fires a limited-ammo blaster, outwits three kinds of enemy, opens the locked
door and reaches the exit flag. Template id: `comet-courier` ("Comet Courier (graphics)").

- **A** / **D** run left / right (they stay on until **S** or **X**).
- **W** hops. **W** again while rising adds a boost (a higher jump); **S** while rising cuts the jump short.
- **Space** or **E** fires the blaster. Ammo is limited (pick up ammo crates).
- **P** pauses, **R** restarts, **Q** quits.
- A spring (the coil tile) throws you high when you land on it: it is the way up to the upper platforms.
- Gems score points, the keycard opens the red lock column, a heart restores one hit point.
- Crawlers patrol, drones chase, turrets fire bolts along the ground. Spikes and pits cost a life; enemy contact costs one
  hit point (then a short invulnerable moment).

![Comet Courier on the Commodore 64](../../../../images/games/comet-courier-c64.png)

| Amiga 1200 (WinUAE) | Apple IIe 128K (AppleWin) |
|---|---|
| ![Comet Courier on an Amiga 1200](../../../../images/games/comet-courier-amiga-1200.png) | ![Comet Courier on an Apple IIe](../../../../images/games/comet-courier-apple2-128k.png) |

| Mini vMac (Mac Plus) | DOSBox-X (VGA) |
|---|---|
| ![Comet Courier on a Mac Plus](../../../../images/games/comet-courier-mac-plus.png) | ![Comet Courier on DOS](../../../../images/games/comet-courier-dos-vga.png) |

## Platforms

Graphical template only (`+gfx`, it needs the frame loop of `retro_gfx.h`). Offered on Macintosh, DOS, Amiga and the
Commodore 64. On the Apple II it is offered only for the **Apple IIe (enhanced), 128 KB + Language Card** profile; it
fits there because two small engine functions are placed in the Language Card segment. It is not offered for CP/M.
On the C64 the build reserves fewer tile definitions (`RETRO_C64_MAX_TILES 40`) so program and data end below `$8800`.

## How it is built

`comet_engine.h` is a pure frame stepper (`comet_tick`) over one struct `cm`, so tests and tools can snapshot a whole
game by copying it. The hero position is in pixels with the vertical speed in 1/16 pixel per frame; walking and falling
are resolved against the level cells one pixel at a time, so nothing tunnels through floors. The world is `level[]`
(21 rows of 96 characters; the rows below repeat the last one) and the screen shows a 32 by 20 tile window. The camera
moves one tile per frame once the hero leaves a dead zone (right of tile 19, left of tile 11, below or above a band in
y), and `comet_gfx.h` redraws only the tiles that changed through a screen shadow (`cmt_shown`).

Level legend (the `level` table in the Data editor): `#` stone, `=` ledge, `^` spikes, `S` spring, `L` locked door
column (opens with the keycard), `X` exit, `P` start, `$` gem, `K` keycard, `A` ammo, `+` heart, `F` flag (decor), `c`
crawler, `d` drone, `t` turret. Collected items are remembered in a bit set so they stay gone after a respawn.

## Editors for this game

| Editor | What it holds |
|---|---|
| Sprites | `assets/sprites/comet.cmsprites`: terrain, items, hero frames (right-facing; left frames are mirrored at run time), crawler, drone, turret, shots |
| Data | `assets/data/comet.cmdata`: `tuning` (lives, hp, walk and jump speed, boost, gravity, spring, ammo, shot speed, fire delay, invulnerability), `foes` (hit points and score per kind) and `level` (the world, one string per row) |
| Entities | `assets/entities/comet.cments`: crawler (patrol), drone (chase) and turret enemy types |
| Palette, Tiles, Sound | colours and sound effects |

Raise `spring_speed` or `jump_speed` for higher jumps (check the platforms stay reachable); edit `level` rows to build
your own world (keep the 96 character width).

## Sound

A bouncy major tune, a jump, a gem blip, a blaster shot, a wound, a hit on a foe, a pickup (keycard, ammunition, health), a door opening, and jingles for reaching the exit and for losing the last life. Sound is on in the Mac, Amiga, DOS and Commodore 64 builds; **M** mutes and unmutes it. The Apple II 128 KB edition is silent (it overflowed the program memory by 608 bytes with the sound code). The tune and the effects are the game's sound document `assets/sound/comet.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host. The tempo is counted in screen frames (written for 50 Hz). The sound code costs about 1.1 KB on the Commodore 64, which has about 3.9 KB left. No audio was heard when this was written: the data were checked by rendering tests and the code by compiling, not by listening.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The Commodore 64 edition keeps the classic single-voice tune because the program has too little room left below `$8800` (or the game is silent there). Original tunes only; not measured on hardware.

## Endings and test scripts

The Tests pane generates one control script per ending and runs it headless on the host backend (`comet-courier`).

| Ending | How the generated script reaches it |
|---|---|
| `win` | Hop the pit, spring to the upper platform, take the keycard, spring to the ledge, cross the spikes, open the door and reach the exit. |
| `perfect` | The same route, collecting every one of the 31 gems first. |
| `lose` | Run right into the first pit until every life is used. |

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Nintendo NES

The pad runs, A jumps and B fires. Speed on the NES: about 30 game steps a second. The art and colours are edited as on the other platforms; the four NES palettes are in `assets/data/nes.cmdata`. See the [NES guide](../../../../platforms/nes.md) for what has been tried.

![Comet Courier on the NES](../../../../images/platforms/nes-comet-courier.png)

## Sega Master System and Game Gear

Pad runs, button 1 jumps, button 2 fires. On a Master System, Start is the Pause button. Speed in Mesen: about 18 game steps a second on the Master System, 18 on the Game Gear. The colours are in `assets/palettes/palette.cmspal` (**Palette** editor). See the [Sega guide](../../../../platforms/sega.md).

![Comet Courier on the Master System](../../../../images/platforms/sms-comet-courier.png)

![Comet Courier on the Game Gear](../../../../images/platforms/gamegear-comet-courier.png)

## Atari Lynx

The pad runs, A jumps and B fires. The screen is a window that follows the courier. The action games redraw only a few times a second and play slower than elsewhere. Colours are in `assets/palettes/palette.cmspal`. See the [Lynx guide](../../../../platforms/lynx.md) for what has been tried.

![Comet Courier on the Atari Lynx](../../../../images/platforms/lynx-comet-courier.png)

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

## Hercules and compact Macintosh

On these screens Comet Courier runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **comet_herc.cmsprites** (cells of 22 x 14 pixels) and **comet_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.
