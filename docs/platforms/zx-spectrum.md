# ZX Spectrum

ClassicStudio builds C games and programs for the Sinclair ZX Spectrum with Z88DK into a `.tap` tape file. Besides the
games it offers a text screen program, a spreadsheet, a word processor and a text-mode form built in the designer.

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

## Applications

48K and 128K offer the same three; the programs do not use the extra memory of the 128K.

| Application | Size |
|---|---|
| Spreadsheet | 10 columns x 30 rows |
| Word processor | 6000 characters, 32 columns |
| Text-mode form (petwin) | 32 x 24 cells |

**File > New**, choose **ZX Spectrum** and **Spreadsheet**, **Word processor** or **Text-mode form (petwin)**, then
**Build & Run**. These programs load at 24576.

- Keys: **BREAK** (CAPS SHIFT + SPACE) is Escape, CAPS SHIFT + 5/6/7/8 are the cursor keys, CAPS SHIFT + 0 deletes.
- Word processor: BREAK opens the menu (S save, A save as, L load, N new, F find, R replace, M mark, C copy, X cut,
  V paste, B/I/U styles, 1/2/3 alignment, W word count, Q quit). The spreadsheet uses **/** for its menu.
- Files are saved to and loaded from **tape** with the ROM routines. The program asks you to start the tape and confirm
  with Y; loading skips blocks on the tape that are not the file asked for, and BREAK stops it. There is no disk support
  in the applications, also not on a +3.
- The graphical form (`gfxwin`) has no Spectrum backend yet, and LVGL forms need a 32-bit machine.

![The spreadsheet on a ZX Spectrum 48K](../images/apps/spreadsheet-zx-spectrum.png)

![The word processor on a ZX Spectrum 128K](../images/apps/word-processor-zx-spectrum.png)

### The form designer

The **Designer** places the text-cell widgets of the Commodore 64 on a 32 x 24 grid, previewed in the Spectrum's colours.
Build writes `src/petwin_form.c`; your handlers go in `src/user_events.c`. Cursor keys move the focus, ENTER operates a
widget and BREAK opens the menu bar.

![A form on a ZX Spectrum 48K](../images/apps/petwin-form-zx-spectrum.png)

The applications have been run in Fuse with scripted key input, including saving to tape and loading it back; the form
has been seen on screen. Typing by hand, the +3 disk with these applications and real hardware have not been tried.

## Install the toolchain and emulator

- Z88DK: the [tool installer](../installing-tools.md) component `z88dk`, or set `Z88DK_HOME`
  (checkout fallback `.local-tools/z88dk/z88dk`).
- [Fuse](https://fuse-emulator.sourceforge.net/): the [tool installer](../installing-tools.md) component `fuse`, or install it yourself and set it under
  Tools > Options (or `FUSE`), or put it in `.local-tools/fuse`. Its package includes the Spectrum ROMs
  (see [ROMs and licensed media](../roms-and-media.md#atari-8-bit-zx-spectrum-and-vic-20)); they are never part of
  ClassicStudio.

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
