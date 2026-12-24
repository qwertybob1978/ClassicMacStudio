# ZX Spectrum

ClassicStudio builds C games and programs for the Sinclair ZX Spectrum with Z88DK into a `.tap` tape file. There are no
desktop applications yet.

The games and programs have been run in Fuse 1.10.2 only; real hardware and replicas have not been tried.

## Profiles

| Profile | Build | Fuse machine |
|---|---|---|
| ZX Spectrum 48K | `zcc +zx`, code from 24576 | `48` |
| ZX Spectrum 128K | the same, with AY sound; the extra memory is not used | `128` |

## Games

Graphical games draw on the whole 256 x 192 screen with one ink and one paper per 8 x 8 cell, so a sprite can recolour
the cell it crosses. Keys are read from the keyboard; CAPS SHIFT with 5 to 8 are the cursor keys and a Kempston joystick
works as W, A, S, D and Space. On the 48K the beeper cannot play in the background: effects pause the game briefly and
there is no tune. The 128K plays the tune and effects on the AY chip.

Offered on both profiles: Switchboard puzzle, Depot Shift, Touchline Cup, Breakwater Ledger, Watershed Councils, Flip
Fields, Twenty-One Table, Lucky Reels, Crypt Delve, Pong Duel, Bellroot Caravan and Floodplain Signals in text (40
columns) and graphics; Cellar Chase, Starfall Guard, Ember Ledges, Canyon Strike, Torchlight Crypt, Comet Courier,
Sunset Circuit, Orbit Pinball, Vector Arena, Metro Planner, Kiln Circuit and Glass Archive in graphics.

Left out: HCM (the picture library overflows the program; the text edition has not been adapted) and Mars Conquest (no
Spectrum backend and it does not build).

Building is checked for every listed game; speed and play have not been tuned. Line drawing (Vector Arena) and large
redraws (Sunset Circuit, Orbit Pinball) are slow.

![Depot Shift on a ZX Spectrum 48K](../images/platforms/zx-depot-shift.png)

Seen running in Fuse: Depot Shift (graphics and text), Breakwater Ledger, Watershed Councils, Torchlight Crypt, the Kiln
Circuit menu (48K) and Cellar Chase (128K). The other games build but have not been played, and sound has not been
checked.

## Edit the game

A game project shows editors for what its program is built from; **Save** rewrites the headers. In the Sprites and Tiles
editors use at most two colours per 8 x 8 screen cell. See the [user manual](../userManual.md).

## Install the toolchain and emulator

- Z88DK: the [tool installer](../installing-tools.md) component `z88dk`, or set `Z88DK_HOME`
  (checkout fallback `.local-tools/z88dk/z88dk`).
- [Fuse](https://fuse-emulator.sourceforge.net/): install it yourself and set `FUSE` to `fuse.exe`, or put it in
  `.local-tools/fuse`. The installer does not download it, because its package includes the Spectrum ROMs
  (see [ROMs and licensed media](../roms-and-media.md#atari-8-bit-zx-spectrum-and-vic-20)).

## Make and run a program

1. **File > New**, choose **ZX Spectrum**, 48K or 128K, and a game or **Text screen program**.
2. Edit the source or the assets.
3. **Build & Run**. The tape is written to `build/<name>.tap`; with Fuse installed it is loaded automatically.
   Without Fuse, load the TAP file in any Spectrum emulator (`LOAD ""`).

## Disk (+3)

After a build, **Home > Disk image** saves a `.dsk` for the Spectrum +3 (180 KB, +3DOS). Start it with the +3 menu item
*Loader*: a BASIC file called `DISK` loads the code from the disk and runs it. **Home > Write to floppy** writes it with a
Greaseweazle to a disk for a +3 drive or its 3.5-inch replacement. The 48K and 128K machines have no disk drive of their
own; use the tape file there. TR-DOS (Beta Disk) images are not made.

The disk has been booted in Fuse as a +3. Writing a physical disk has not been tried.
