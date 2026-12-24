# Game Boy and Game Boy Color

ClassicStudio builds C programs and games for the Game Boy (DMG) and the Game Boy Color with [GBDK-2020](https://github.com/gbdk-2020/gbdk-2020)
into cartridge ROMs (`.gb`, `.gbc`) and runs them in [SameBoy](https://sameboy.github.io), which brings its own open-source boot
ROMs. No Nintendo ROM, boot ROM or SDK is used or needed.

## Profiles and templates

| Profile | Screen | Memory | Output |
|---|---|---|---|
| `gb` Game Boy | 160 x 144, 4 shades, 8 x 8 tiles, 40 sprites | 8 KB work RAM, 8 KB battery-backed cartridge RAM | `build/<name>.gb` |
| `gbc` Game Boy Color | 160 x 144, palettes of 4 from 32768 colours | The same, CPU in double-speed mode | `build/<name>.gbc` (colour only: it does not start on a DMG) |

**File > New** offers, for both profiles, a text screen program and six games: Depot Shift, Cellar Chase, Ember Ledges, Flip Fields,
Twenty-One Table and Lucky Reels.

## Tutorial: build and run a game

1. Install `gbdk` and `sameboy` with the [tool installer](../installing-tools.md) (`-Components gbdk,sameboy`), or set
   `GBDK_HOME` and `SAMEBOY`, or choose the folders under **Tools > Options > Tool directories** (group Game Boy).
2. **File > New Project...**, choose **Game Boy**, the hardware **Game Boy**, **Game** and **Depot Shift**.
3. **Build** writes `build/<name>.gb` and the EPROM files in `build/eprom`.
4. **Build & Run** starts SameBoy with the cartridge, as the model of the profile. The first time SameBoy itself may ask whether to associate Game
   Boy files with it; that is your choice and ClassicStudio does not answer it.

SameBoy's default keys: arrows for the control pad, `X` for A, `Z` for B, `Enter` for Start, `Backspace` for Select.

## Editors

| Editor | What it edits |
|---|---|
| Sprites | `assets/sprites/<game>.cmsprites`: all pictures of a game. Sprites named `obj_...` become hardware sprites; the others are background tiles |
| Tiles | The same pictures as tile data, with an export to GBDK C |
| Level | Cellar Chase's maze |
| Data | Depot Shift's levels, Ember Ledges' tuning, Lucky Reels' tables |
| Rules | Flip Fields and Twenty-One Table |
| Sound | Effects and music for the Game Boy sound unit |

A Game Boy Color project also has the **Palette** editor. It changes the colours of the open sprite document (15-bit,
five bits per channel); save with **Save art**, then build. **Export native** writes the colours as Game Boy Color
palette words.

The Designer, Flow and Character set editors do not apply and are not shown. The original Game Boy has no editable
palette: its four shades are the display's.

Picture rules, checked by the build:

- a picture is 8 x 8 or 16 x 16 pixels, drawn with up to four shades and, for sprites, a transparent key colour;
- a sprite tile has at most three shades. A one-colour-set game may not use both middle shades in one sprite;
- a game has at most 160 background tiles and 128 sprite tiles;
- on the Color, each tile takes one palette: up to 4 colours in a background tile and 3 plus transparency in a sprite
  tile, with at most 7 background and 8 sprite palettes in a game (the build makes the palettes from the colours used).

## Controls in the games

| Game | Controls |
|---|---|
| Depot Shift | Pad moves, B undoes, Start restarts the level. On the title, B continues from the saved level |
| Cellar Chase | Pad steers |
| Ember Ledges | Pad moves, A or up jumps |
| Flip Fields | Pad moves the cursor, A plays, B shows hints, Start returns to the level choice |
| Twenty-One Table | Left and right change the bet, A deals or hits, B stands, up doubles |
| Lucky Reels | A spins, up and B change the bet, left, down and right hold a reel |

Select mutes and unmutes the sound.

## Memory, banks and saving

Games are MBC5 cartridges with RAM and battery: the pictures live in a switched ROM bank that the build packs
automatically (`-autobank`), and scores, levels and chips are kept in cartridge RAM with a checksum. The text starter is
a plain 32 KB ROM.

## Cartridges and EPROMs

Every build also writes `build/eprom/`: the image padded to a chip size (`<name>.<chip>.bin`),
`programming-manifest.json` (board, chip, size, checksums) and `burn-sheet.txt`. The board profiles are a 32 KB ROM-only
board (27C256) and an MBC5 board with battery RAM (27C010 to 27C080). The wiring of a particular cartridge board and the
programmer's device ID are yours to check: **no file has been burned or run on hardware**.

## Serial link

The Game Boy's link port is a clocked serial port, not a UART, so RetroLink and the serial Agent do not apply.

## Games and programs that are not offered

- **Forms, word processor and spreadsheet:** the machine has no keyboard.
- **Two-player Pong:** it needs a second controller or link-cable play.
- **Mars Conquest, HCM, Lantern Reach, Thistle Raid, Ridgefall, pinball, racing, vector and city games:** their screens,
  data or arithmetic do not fit this machine without being redesigned.
- **The remaining portable games** (Comet Courier, Canyon Strike, Crypt Delve and others): not ported yet; nothing here
  shows that they cannot be.

## Checked and not checked

| Checked | Not checked |
|---|---|
| Every template builds with GBDK-2020 4.6.0. The starter and six games seen in SameBoy 1.0.5 (DMG): title screens and play; Depot Shift level clear and saved level after a restart; Twenty-One Table chips kept after a restart; Ember Ledges game over | Sound by ear, a physical Game Boy, flash cartridges and EPROM burning, finishing every game |

On the Color (SameBoy CGB model) the starter and the six games were also built, run and looked at, with the same
Depot Shift save check. A colour-only cartridge was not tried on a DMG.

Screenshot details are in [gameboy-screenshots.json](../images/platforms/gameboy-screenshots.json) and
[gameboy-color-screenshots.json](../images/platforms/gameboy-color-screenshots.json). They are not used as
automatic golden images.

| ![Depot Shift on the Game Boy](../images/platforms/gameboy-depot-shift-play.png) | ![Cellar Chase on the Game Boy](../images/platforms/gameboy-cellar-chase-play.png) | ![Ember Ledges on the Game Boy](../images/platforms/gameboy-ember-ledges-play.png) |
|---|---|---|
| ![Flip Fields on the Game Boy](../images/platforms/gameboy-flip-fields-play.png) | ![Twenty-One Table on the Game Boy](../images/platforms/gameboy-twentyone-table-play.png) | ![Lucky Reels on the Game Boy](../images/platforms/gameboy-lucky-reels-result.png) |

## Game Boy Color screens

| ![Depot Shift on the Game Boy Color](../images/platforms/gameboy-color-depot-shift-play.png) | ![Cellar Chase on the Game Boy Color](../images/platforms/gameboy-color-cellar-chase-play.png) | ![Ember Ledges on the Game Boy Color](../images/platforms/gameboy-color-ember-ledges-play.png) |
|---|---|---|
| ![Flip Fields on the Game Boy Color](../images/platforms/gameboy-color-flip-fields-play.png) | ![Twenty-One Table on the Game Boy Color](../images/platforms/gameboy-color-twentyone-table-play.png) | ![Lucky Reels on the Game Boy Color](../images/platforms/gameboy-color-lucky-reels-result.png) |
