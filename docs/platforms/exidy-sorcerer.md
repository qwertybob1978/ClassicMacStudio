# Exidy Sorcerer

ClassicStudio builds C programs for the Exidy Sorcerer (Z80, 1978) with Z88DK and runs them in MAME. The screen is
64 x 30 characters of 8 x 8 dots in black and white. There is no bitmap mode: pictures are made from characters, and
the codes 192-255 are free for your own shapes, which the **Charset** editor draws.

This is the character stage: text programs, the character editions of the portable games and the spreadsheet. There are
no graphics editions, no sound (the machine has no sound hardware of its own) and no form designer or word processor.

![Depot Shift on a 48 KB Sorcerer in MAME](../images/platforms/sorcerer-depot-shift.png)

## What you need

| Part | Where it comes from |
|---|---|
| Z88DK | [tool installer](../installing-tools.md) (`-Components z88dk`) or `Z88DK_HOME` |
| MAME | tool installer (`-Components mame`), `MAME` (path of `mame.exe`), or **Tools > Options > Tool directories** |
| Sorcerer ROMs | your own: see [ROMs and media](../roms-and-media.md#exidy-sorcerer). ClassicStudio never downloads or ships them |

Put the ROMs in the folder set as **MAME ROMs** (`MAME_ROMS`), or in MAME's `roms` folder, as `roms/sorcerer.zip` or a `roms/sorcerer/` folder holding `exmo1-1.1e`,
`exmo1-2.2e` (the Power-on Monitor 1.0), `exchr-1.20d` (character generator) and `bruce.15b`. `mame -verifyroms
sorcerer` run in that folder reports whether they are complete.

## Machines

| Profile | Memory the program may use | Notes |
|---|---|---|
| Exidy Sorcerer (48 KB) | 0100h to BDFFh | every template |
| Exidy Sorcerer (32 KB) | 0100h to 7DFFh | every game and the starter program; the spreadsheet does not fit |

The top 512 bytes of RAM are left to the monitor's work area and the stack. The build fails with a message when a
program needs more, because the linker does not.

## Tutorial: your first program

A ready-made copy of this project is [tutorial/samples/sorcerer-hello](../../tutorial/samples/sorcerer-hello/SorcererHello.cmideproj).

1. Install `z88dk` and `mame` with the tool installer and add your ROMs (above).
2. **File > New**, choose **Exidy Sorcerer**, **Exidy Sorcerer (48 KB)**, **Desktop application** and
   **Text screen program**.
3. Open **Charset** (`assets/charsets/sorcerer_glyphs.cmchars`). The first six characters are the frame, then the
   wall, goal, crate, crate on its goal and worker of Depot Shift, a blank, and a few spare shapes. Change one and
   save: `src/sorcerer_glyphs.h` is rewritten.
4. `src/main.c` loads the shapes with `sorc_load` and writes characters with `sorc_put` and `sorc_print`, all from
   `src/sorcerer_screen.h`:

   ```c
   sorc_load(SORC_FIRST, SORC_COUNT, sorc_glyphs);   /* codes 192-255 */
   sorc_clear();
   sorc_print(16, 11, "HELLO FROM");                 /* column, row */
   sorc_put(16, 15, SORC_FIRST + 6);                 /* one of your shapes */
   ```

5. **Build** writes into `build/`:

   | File | Use |
   |---|---|
   | `<name>.srr` | the Sorcerer cassette file |
   | `<name>.wav` | the same as audio, for a real cassette input or MAME's cassette |
   | `<name>-quick.bin` | MAME "quickload" copy, which loads at once |

6. **Build & Run** starts MAME in a 640 x 480 window with the quickload file.

### Load from cassette, as on the real machine

Quickload skips the tape. To load the cassette file the way the machine does, start MAME with the WAV and type `LOG`
at the monitor's `>` prompt:

```
mame sorcerer -window -cass1 build\<name>.wav
```

The monitor shows `FOUND - <name>`, loads (about 1200 baud, so roughly a minute for a game) and starts the program. On
a real Sorcerer, play the WAV into cassette input 1 and type `LOG`. Set the level so the monitor finds the name.
No real machine has been tried.

## Screen, keys and sound

- `sorcerer_screen.h`: the screen is at F080h, one byte per character. Codes 32-127 are ASCII, 128-191 are the
  monitor's standard graphics and 192-255 are yours; a program may also overwrite 128-191.
- `sorc_key()` asks the monitor for a key and returns 0 when there is none; RETURN is 13. There is no keyboard
  buffer or timer interrupt, so **a key pressed while a program is busy redrawing can be lost**. Type the spreadsheet's
  `/` commands after the screen has settled.
- The Sorcerer has no built-in sound chip or speaker. Add-on boards on the parallel port are not supported.

## Games

Every character game of the portable set is offered: Switchboard puzzle, Depot Shift, Breakwater Ledger, Watershed
Councils, Touchline Cup, HCM, Flip Fields, Twenty-One Table, Lucky Reels, Crypt Delve, Pong Duel, Bellroot Caravan and
Floodplain Signals. They use the middle 40 x 16 cells of the screen inside a frame. Depot Shift draws its board with
the character set; the others draw with ASCII characters. Crypt Delve takes about half a minute to generate a floor
on this processor. Options are not kept after a game ends (no file system).

![The character games in MAME](../images/platforms/sorcerer-games.png)

The graphics-only games (Cellar Chase, Starfall Guard, Ember Ledges, Canyon Strike, Torchlight Crypt, Comet Courier,
Sunset Circuit, Orbit Pinball, Vector Arena, Metro Planner, Kiln Circuit, Glass Archive, Mars Conquest, Lantern Reach
and Thistle Raid) are **not** offered. The machine has no bitmap mode: moving sprites would have to be composed into at
most 128 redefinable characters, and as a one-bit screen it would need its own hand-drawn art for each game rather
than converted colour art. Kiln Circuit and Glass Archive have no character edition at all.

## Spreadsheet

8 columns by 20 rows on the full 64 x 30 screen. Move with CTRL and E, X, S or D. `/S` saves and `/L` loads through
the monitor's `SA` and `LO` commands; a tape name has at most five characters and the sheet at most 2 KB. It needs the
48 KB profile. The tape commands use addresses of **Power-on Monitor 1.0**.

![The spreadsheet on a 48 KB Sorcerer](../images/platforms/sorcerer-spreadsheet.png)

## Disks and physical media

Only cassette output is provided. There is **no disk image**: Sorcerer disk systems (Exidy's own, Micropolis,
Dreamdisk, Digitrio) each need their own format and a system disk, and none is supported. **Write to floppy** does not
apply. No cartridge (ROM PAC) image is built.

## Serial port

The Sorcerer has an RS-232 port (25-pin, shared with the cassette interface, 300 or 1200 baud). ClassicStudio has no
Agent, RetroLink transport or cable drawing for it yet.

## Checked and not checked

| Checked | Not checked |
|---|---|
| Every offered template builds for both profiles with Z88DK; every 48 KB build starts and draws in MAME 0.289 by quickload; moves in Depot Shift (48 and 32 KB) and Pong Duel running; Depot Shift loaded from its cassette WAV with `LOG`; spreadsheet saved to cassette and loaded in a new session | Playing each game to its endings; the other 32 KB builds in the emulator; the `.srr` file on real hardware |
