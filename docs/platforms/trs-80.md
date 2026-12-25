# TRS-80 Model 4 and 4P

ClassicStudio builds C programs for the TRS-80 Model 4 and Model 4P with Z88DK. A program runs in the machine's own
Model 4 mode (80 x 24, 4 MHz), starts from a disk that holds nothing but the program and a boot sector, and needs no
TRSDOS or LS-DOS. The Model 4D runs the same hardware modes but has not been tried. The Model I and III are not
supported: they have no 80 x 24 mode and a different memory map.

## What you get

- Text programs on 80 x 24, or 40 x 24 with wide characters, with 160 x 72 block graphics.
- The text editions of the portable games, centred on the 40-column screen.
- The spreadsheet, 16 columns by 50 rows, which saves sheets to the boot disk.
- Clicks and beeps on the built-in speaker, and the 60 Hz clock for timing.

The machine is monochrome. There are no hardware sprites and no bitmap screen without the optional hi-res board, which
is not supported. So there are no graphical game editions, no sprite, palette, tile-art, character set, level or sound
editors, no form designer, no word processor, no music and no mouse.

![Text and block graphics of the starter program on a Model 4](../images/platforms/trs80-text-program.png)
![The spreadsheet on a Model 4P](../images/platforms/trs80-spreadsheet.png)
![Breakwater Ledger on a Model 4](../images/platforms/trs80-breakwater-ledger.png)

## The build

**Build** writes into `build/`:

| File | What it is |
|---|---|
| `<name>.jv3` | The bootable disk: 40 tracks, one side, 18 double-density sectors of 256 bytes. Use it in an emulator or a floppy emulator that reads JV3. |
| `<name>.cmd` | The same program as a /CMD file, to start from your own TRSDOS or LS-DOS. It takes over the machine; press reset to return to the DOS. |
| `<name>.bin`, `<name>.map` | The raw program (loaded at $3000) and the linker map. |

About 48 KB is free for the program and its data. The build fails with a message when a program needs more.

The disk layout: track 0 sectors 0 and 1 hold the boot code (the Model 4P reads sector 0, the Model 4 sector 1), the
program follows from sector 2, and tracks 19 to 35 are the sheet area of the spreadsheet. Sheets that the emulator
saved onto `build/<name>.jv3` are kept when you build again.

## Tutorial

The step-by-step walkthrough is [Your first TRS-80 Model 4 program](../../tutorial/guides/trs-80-first-program.md).

## Programming

Include `trs80m4.h`; its sources are copied into every project. `putchar`, `puts` and `printf` write to the screen.

| Function | Use |
|---|---|
| `m4_init(80)`, `m4_init(40)` | Start the screen and clear it. Call it first. |
| `m4_text(x, y, text, inverse)`, `m4_put(x, y, code)` | Draw at a position |
| `m4_clear()`, `m4_putc(c)` | Clear; print with scrolling |
| `m4_inverse_mode(1)` | Make codes 128 to 255 inverse characters; block graphics are unavailable meanwhile |
| `m4_plot(x, y, on)` | One block-graphics pixel, x 0 to 159, y 0 to 71 |
| `m4_key()`, `m4_wait_key()` | The keyboard. Letters are capitals; with Shift they are small. Up to 63 keys typed while the program is busy are kept |
| `m4_wait_tick()` | Wait for the next 1/60 s |
| `m4_sound(half_period, cycles)` | A tone on the speaker |
| `m4_disk_read(track, sector, buffer)`, `m4_disk_write(...)` | 256-byte sectors of drive 0, sectors 0 to 17 |

The only interrupt is the 60 Hz clock, which reads the keyboard. The ROM and DOS are not available, so the Z88DK file functions (`fopen`) do not work: use the
sector functions. A sector write can destroy a disk; the spreadsheet writes only to a disk that carries its own mark.

## Emulator

[trs80gp](http://48k.ca/trs80gp.html) has the TRS-80 ROMs and DOS disks built in. **Build & Run** starts
`trs80gp -m4 <disk>` (or `-m4p` for the Model 4P profile). Install it with the [tool installer](../installing-tools.md)
(`-Components trs80gp`; it is optional because of the ROMs inside), or set its folder under **Tools > Options > Tool
directories**, or set `TRS80GP` to `trs80gp.exe`.

## Physical disks

**Write floppy** passes the sectors of the disk to Greaseweazle with the `zx.opus.ss40` definition, which has this
layout (40 cylinders, one head, 18 x 256 bytes, sectors 0 to 17). Use a 5.25-inch double-density disk in a 40-track
drive, or double-stepping. Writing on a physical drive and booting a real TRS-80 have **not** been tried.

## Keys in the spreadsheet

Arrows move, **Shift + left arrow** deletes, **CLEAR** goes home, **BREAK** is Escape, **/** opens the commands, and
`/FS` saves under a name. The disk holds eight sheets of at most 4 KB each. A recalculation and redraw takes a moment;
what you type meanwhile is kept and appears afterwards.

## Checked and not checked

| Checked in trs80gp 2.5.9 | Not checked |
|---|---|
| Every offered template builds and fits; boot on Model 4 and Model 4P; the starter program; the first screen of all 13 games; typing (with Shift) and formulas in the spreadsheet on a Model 4P; arrows in the spreadsheet and Pong Duel; the spreadsheet save and load self-test on both models; the /CMD file started under LS-DOS 6; a Greaseweazle `convert` of the disk to HFE, which boots on both models | Playing the games through, sound by ear, real hardware, physical disk writing, a Model 4D |
