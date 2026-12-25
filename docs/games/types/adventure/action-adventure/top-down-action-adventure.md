# Top-down action adventure

**Torchlight Crypt** is an original top-down action adventure (the `ACTION_TOPDOWN` archetype). Two floors of four
connected rooms hold slimes, bats, hearts, a key and a locked vault each. Walk, swing your sword, take the key to the gate
and fetch the treasure; under the first treasure lie stairs to the second floor (a colonnade, a split hall, a winding
passage and the inner vault), where ghosts drift through the pillars straight at you. The second treasure wins. The Apple IIe
128 KB edition has the first floor only: the second does not fit its memory.

- **W A S D** walk (until **X**), **Space** swings the sword in the direction you face, **P** pauses, **R** restarts, **Q** quits.
- Monsters cost a heart on contact (three to start, up to five with hearts), then you are safe for a second. Slimes
  take two hits, bats one, ghosts three (they look like bats). A new floor gives one heart back. A slain monster, a taken item and an opened gate stay that way when you come back.
- Rooms are laid out 2x2; leave through a gap in the wall to enter the next one. The key lies in the lower left room
  and the vault in the lower right.

![torchlight-crypt on the host backend](../../../../../tutorial/games/adventure/action-adventure/top-down-action-adventure/host/torchlight-crypt_2.png)

| Amiga 1200 (WinUAE) | Commodore 64 (VICE) |
|---|---|
| ![torchlight-crypt on an Amiga 1200](../../../../../docs/images/games/torchlight-crypt-amiga-1200.png) | ![torchlight-crypt on a Commodore 64](../../../../../docs/images/games/torchlight-crypt-c64.png) |


## Platforms

This game exists only as a graphical template (`+gfx`): real-time movement needs the frame loop of `retro_gfx.h`.
The graphical edition is available on these targets: Macintosh, DOS (VGA, CGA, Hercules),
Amiga, Commodore 64. Start it with **File -> New -> Game**, choose the template on the last wizard page,
then **Build and Run**. The wizard copies the complete workspace (`src/`, `assets/`, `docs/`, `build/`) into your project, so every
asset editor listed below edits the game you now own.

The Apple II is offered only for the Apple IIe (enhanced), 128 KB + Language Card profile (cold graphics code moves to the language card as `GAME.LCX`); the 64 KB profiles do not have the program memory.

## How it is built

Only one room is in memory: `td_load_room()` copies it from the `rooms` table of `crypt.cmdata`, 20 rows per room (`#` wall, `o` torch, `G` gate, `k` key,
`h` heart, `T` treasure, `e` slime, `b` bat, `g` ghost, `P` start; at most six monsters in a room) and applies the few bits per room that remember what you took or
slew. Movement is pixel based against the 8x8 cells with a smaller collision box than the sprite. Bats chase with jitter,
slimes wander; the sword is a sprite in front of the adventurer for a few frames.

## Editors for this game

| Editor | What it holds |
|---|---|
| Sprites | `assets/sprites/crypt.cmsprites`: room tiles, adventurer (four directions), sword, slime, bat |
| Tiles | room tile art |
| Data | `assets/data/crypt.cmdata`: `tuning` (hearts, sword time, monster hit points, hurt pause) and `rooms` (the floors, four rooms of 20 rows each; add 80 rows for another floor), exported to `crypt_data.h`. A test checks that the key and the treasure of every floor can be reached |
| Entities | `assets/entities/crypt.cments`: monster types and a patrol route (a design aid for new rooms and variants) |
| Palette, Sound | colours and sound effects |

## Endings and test scripts

The Tests pane (Window > Editors > Tests) generates one control script per ending of this game and runs it headless on
the host backend (`torchlight-crypt`). Each script is a `.cmtest` file in `assets/tests` with the key steps and an assertion that the
game ended with that ending id.

| Ending | How the generated script reaches it |
|---|---|
| `win` | Down to the key room, take the key, carry it through the east door to the vault gate and fetch the treasure. |
| `lose` | Wait in the first rooms until the bats wear down all hit points. |

## Sound

A slow, dark C minor tune, a sword swing, a hit on a foe, a hurt sound, a key jingle, a door rumble and vault and death jingles.

Sound is on in the graphical editions; **M** mutes and unmutes it. The tune and the effects are the game's sound document `assets/sound/crypt.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host and in text editions. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster; adjust the document's tempo to taste.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The Commodore 64 edition keeps the classic single-voice tune because the program has too little room left below `$8800` (or the game is silent there). Original tunes only; not measured on hardware.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Nintendo NES

The pad walks, A swings the sword, Start pauses and Select restarts. Speed on the NES: 30 game steps a second, half the rate of the other editions. The art and colours are edited as on the other platforms; the four NES palettes are in `assets/data/nes.cmdata`. See the [NES guide](../../../../platforms/nes.md) for what has been tried.

![Torchlight Crypt on the NES](../../../../images/platforms/nes-torchlight-crypt.png)

## Sega Master System

Pad walks, button 1 swings the sword, Pause pauses. Speed in Mesen: about 20 game steps a second. The stage is wider than the Game Gear screen, so there is no Game Gear edition. The colours are in `assets/palettes/palette.cmspal` (**Palette** editor). See the [Sega guide](../../../../platforms/sega.md).

![Torchlight Crypt on the Master System](../../../../images/platforms/sms-torchlight-crypt.png)

## Atari Lynx

The pad walks, A swings the sword and Option 2 starts again. The action games redraw only a few times a second and play slower than elsewhere. Colours are in `assets/palettes/palette.cmspal`. See the [Lynx guide](../../../../platforms/lynx.md) for what has been tried.

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

## Hercules and compact Macintosh

On these screens Torchlight Crypt runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **crypt_herc.cmsprites** (cells of 22 x 14 pixels) and **crypt_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.
