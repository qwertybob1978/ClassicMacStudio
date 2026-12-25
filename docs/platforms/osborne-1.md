# Osborne 1

ClassicStudio builds C programs for the Osborne 1 under CP/M 2.2 with Z88DK into a `.com` file and an Osborne floppy
image (`.imd`): text programs, the text editions of the portable games, the spreadsheet and the word processor.

**State: not yet run on an Osborne 1, emulated or real.** The programs have run in a ROM-free CP/M 2.2 emulator
(see [Checked and not checked](#checked-and-not-checked)); booting one needs your own Osborne ROMs and system disk.

| Profile | Disk | Capacity |
|---|---|---|
| `osborne1-sd`, Osborne 1 (stock) | single density: 40 tracks x 10 x 256 bytes, 2:1 sector skew, 2 KB blocks | 90 KB for files |
| `osborne1-dd`, double-density upgrade | 40 tracks x 5 x 1024 bytes, 1 KB blocks | 183 KB for files |

Both reserve three system tracks and have 64 directory entries. The program itself is the same in both.

## The screen and the keyboard

The screen is 52 x 24 characters, black and white, with no bitmap graphics that CP/M programs can rely on and no sound
but the bell. Games use their 40-column grid, centred. Highlights are underlines: the console has no reverse video.

- Games: `W` `A` `S` `D` and the letters each game shows. The arrow keys are not mapped.
- Spreadsheet: the arrow keys (they send `^K` `^J` `^H` `^L`) or `^E` `^X` `^S` `^D`. The left arrow also deletes while
  you type.
- Word processor: WordStar keys. Move with `^S` `^D` `^E` `^X`; the left arrow is backspace. The other three arrows send
  WordStar command keys (`^K`, `^J`, `^L`), so they do not move the cursor unless you redefine them to `^E` `^X` `^D`
  with the SETUP program of your system disk.

## RetroBASIC

[RetroBASIC](../retrobasic-reference.md) programs build for the Osborne 1 too (52 x 24, one colour, the bell as sound, no
clock). `PLATFORM("osborne")` and `PLATFORM("cpm")` are both true. The program, text adventure and C console templates have run in the ROM-free CP/M emulator; scrolling at the bottom
of the screen depends on the Osborne BIOS.

## What is left out

- **Graphical games and demos** (the bitmap, sprite and tile editions, the 3D and flight examples): there is no bitmap
  screen.
- **Music, sound and trackers**: the only sound is the bell, which games use as their beep.
- **Sprite, tile-art, palette, charset, level and sound editors**: nothing they make reaches this screen. The Data,
  Rules, Scene, Hex map, Generator, Options, character Tiles and Tests editors apply, as on the other text machines.
- **Game timing**: CP/M has no frame timer; a frame is a delay loop of about 1/60 s at 4 MHz.
- **Serial (RetroLink and Agent)**: the Osborne 1 has an RS-232 port, but no agent or wiring schematic exists yet.
- **Kaypro**: the plan lists it with the Osborne. It has another screen and disk format and is not supported.

## Tutorial: build and run the spreadsheet

1. Install `z88dk` with the [tool installer](../installing-tools.md), or set `Z88DK_HOME`.
2. Install MAME with the tool installer (`-Components mame`), or choose the folder of `mame.exe` under
   **Tools > Options > Tool directories > MAME**. MAME comes without ROMs.
3. Put your own `osborne1.zip` ROM set in a folder and choose it under **MAME ROMs** (or set `MAME_ROMS`). See
   [ROMs and media](../roms-and-media.md#osborne-1).
4. Choose your own Osborne CP/M 2.2 system disk under **Osborne 1 system disk** (or set `OSBORNE_SYSTEM_DISK`): an
   `.imd` or raw sector image of the same density as your profile. Greaseweazle's `gw convert --format=occ1.sd` turns
   other image formats into one.
5. **File > New**, choose **Osborne 1**, a profile and **Spreadsheet**.
6. **Build** writes `build/<name>.com` and `build/<name>.imd`.
7. **Build & Run** starts MAME in a small window with the disk.

What the disk holds depends on step 4:

- **With a system disk** the build copies its three system tracks onto the new disk and stores the program as
  `AUTOST.COM`, which Osborne CP/M runs after a cold boot. The disk boots by itself. The image then contains CP/M from
  your disk: do not pass it on.
- **Without one** the program is stored under its own name. Boot your own CP/M disk in drive A, put the built disk in
  drive B and type `B:` and the program name.

## The spreadsheet's opening screen

This is the program's console output, captured in the ROM-free CP/M emulator and laid out on a 52 x 24 grid. It is not a
screenshot of an Osborne.

```
 SHEET - OSBORNE 1 - NEW
 /S SAVE /L LOAD /F FMT /V CHART /?
A1: ITEM
         A         B        C        D        E
1  ITEM        QTY      PRICE    TOTAL
2  PENS               12      1.5    18.00
3  PAPER               5     4.25    21.25
4  INK                 3     9.99    29.97
5  TOTAL                             69.22
6  AVERAGE                           23.07
7  LARGEST                           29.97
8  BIG ORDER?                        69.22
9
10
11
12
13
14
15
16
17
18
WELCOME - TYPE, OR / FOR MENU
 TYPE=ENTER  /=MENU  ESC=CANCEL
```

## Real disks

**File > Write to floppy** writes the program's disk with Greaseweazle (`occ1.sd` or `occ1.dd`) to a 40-track
5.25-inch drive. No disk written this way has been read by an Osborne yet.

## Checked and not checked

| Checked | Not checked |
|---|---|
| Every offered template builds with Z88DK and stays below `0xD000` | Booting on an emulated or real Osborne 1, `AUTOST.COM`, the MAME launch |
| The programs' screens in [iz-cpm](https://github.com/ivanizag/iz-cpm) 1.4.0, with keys typed into a console and the Osborne codes interpreted by a test script | The console codes against the Osborne BIOS (underline, erase to end of line, cursor position), real key codes, speed |
| Disk layout: the same directory and blocks as Z88DK's `appmake`; Greaseweazle 1.23 and MAME 0.289's `floptool` read the images | Physical disk writing |
| The free memory assumed (a 60 KB CP/M with BDOS near `0xDC00`) | is an assumption, not measured |
