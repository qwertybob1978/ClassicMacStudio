# Atari 8-bit

ClassicStudio builds C games and programs for the Atari 400/800, XL and XE computers with cc65 into an `.xex` binary
load file and runs them in [Altirra](https://www.virtualdub.org/altirra.html). There are no desktop applications or
disk/cartridge export yet.

## Profiles

| Profile | cc65 target | Altirra machine |
|---|---|---|
| Atari 800XL / 130XE (64 KB) | `atarixl` (text), `atari` (graphical games) | 800XL, 64 KB, PAL |
| Atari 800 (48 KB) | `atari` | 800, 48 KB, NTSC |

The 130XE's extra 64 KB is not used.

## Games

Graphical games use ANTIC mode E with the narrow playfield (128 x 192, four colours: black, orange, teal, white), so
pixels are twice as wide as high. Text uses a small built-in font in capitals. Keys are the keyboard or joystick 1.
Sound uses two POKEY channels.

Offered on both profiles: Switchboard puzzle, Depot Shift, Touchline Cup, Breakwater Ledger, Watershed Councils, Flip
Fields, Twenty-One Table, Lucky Reels, Crypt Delve, Pong Duel, Bellroot Caravan and Floodplain Signals in text and
graphics; Cellar Chase, Starfall Guard, Ember Ledges, Canyon Strike, Torchlight Crypt, Comet Courier, Sunset Circuit,
Vector Arena, Kiln Circuit and Glass Archive in graphics.

Left out:

| Game | Reason |
|---|---|
| Orbit Pinball, Metro Planner | about 2.6 and 1.7 KB more than the 32 KB below the graphics screen |
| HCM | its pictures and texts do not fit; the text edition has not been adapted |
| Mars Conquest | the world and its editions do not fit and have no Atari backend |

## Edit the game

A game project shows editors for what its program is built from; **Save** rewrites the headers. In the Sprites and Tiles
editors keep both pixels of each pair the same colour (not needed for art the game shows doubled). See the
[user manual](../userManual.md).

## Install the toolchain and emulator

Run the [tool installer](../installing-tools.md) with `-Components cc65,altirra`, or install them yourself: set
`CC65_HOME` to the folder holding `bin\cl65.exe` (or use `.local-tools/cc65`), and `ALTIRRA` to `Altirra64.exe`
(or use `.local-tools/altirra`). Altirra contains its own replacement OS and BASIC, so no Atari ROMs are needed.

## Make and run a program

1. **File > New**, choose **Atari 8-bit**, a machine, and a game or **Text screen program**.
2. Edit the source or the assets.
3. **Build & Run**. The program is written to `build/<name>.xex` and started in Altirra with BASIC disabled.

The IDE starts Altirra with `/portable`, so the emulator keeps its settings in its own folder.

![The text screen program on an Atari 800XL](../images/platforms/atari-800xl.png)

## Real hardware and replicas

The `.xex` file is the standard Atari binary load format. Loading it on a real machine or on a Retro Games replica
(THE400 Mini, THE800XL) has not been tried; check the device's manual for the formats it accepts.
