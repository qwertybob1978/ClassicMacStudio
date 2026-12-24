# Atari 8-bit

ClassicStudio builds C games and programs for the Atari 400/800, XL and XE computers with cc65 into an `.xex` binary
load file and runs them in [Altirra](https://www.virtualdub.org/altirra.html). There are no desktop applications or
cartridge export yet; programs can be put on a bootable disk (below).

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

![Depot Shift on an Atari 800XL](../images/platforms/atari-depot-shift.png)

Seen running in Altirra: Depot Shift (graphics and text), Cellar Chase, Torchlight Crypt, Breakwater Ledger (graphics and
text) on the 800XL and the Kiln Circuit menu on the 800. The other games build but have not been played, and sound has
not been checked.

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

## Disk

After a build, **Home > Disk image** saves a bootable single-density `.atr` (90 KB) and **Home > Write to floppy** writes it
with a Greaseweazle and a 5.25-inch drive. The disk has ClassicStudio's own boot loader and the program; no Atari DOS is
on it, so a DOS does not list its files. On an XL or XE, hold OPTION while booting to switch BASIC off. Programs that
load over `$0700`-`$097F`, where the loader works, are refused.

The disk has been booted in Altirra (800XL). Writing a physical disk and booting it on a real Atari have not been tried.

## Real hardware and replicas

The `.xex` file is the standard Atari binary load format. Loading it on a real machine or on a Retro Games replica
(THE400 Mini, THE800XL) has not been tried; check the device's manual for the formats it accepts.
