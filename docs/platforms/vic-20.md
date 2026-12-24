# Commodore VIC-20

ClassicStudio builds C programs for the VIC-20 with cc65 into a `.prg` file and runs them in VICE (`xvic`). Every memory
configuration offers a text screen program (22 x 23); it also has two puzzle games and, with the 32 KB cartridge, a word
processor and a text-mode form built in the designer. There is no VIC sound model yet.

## Games

| Game | Memory | Notes |
|---|---|---|
| Switchboard puzzle | every configuration | 2.2 KB program |
| Depot Shift | +8 KB or +32 KB | levels are edited in the **Data** tab |

Both are character-mode editions laid out for the 22-column screen. The other games are left out: their boards, maps and
text are laid out for 40 x 16 characters or 256 x 192 pixels, and the VIC-20 shows 22 x 23 characters (176 x 184 pixels).

![Depot Shift on a VIC-20 with 8 KB of expansion](../images/platforms/vic20-depot-shift.png)

Both games have been seen running in VICE; real hardware has not been tried.

## Memory configurations

A VIC-20 program loads at a different address depending on the expansion, so pick the machine you will run it on.

| Profile | Load address | Program memory ends at | `xvic -memory` |
|---|---|---|---|
| Unexpanded (5 KB) | `$1001` | `$1E00` (about 3.3 KB) | `none` |
| + 3 KB | `$0401` | `$1E00` | `3k` |
| + 8 KB (also runs with 16 KB or more) | `$1201` | `$4000` | `8k` |
| + 32 KB cartridge | `$1201` | `$8000` | `all` |

The 3 KB and 8 KB builds use a linker configuration that the build writes to `build/`. On the unexpanded machine avoid
`printf` and other `<stdio.h>` functions; `<conio.h>` is small.

## Applications (32 KB cartridge)

| Application | VIC-20 + 32 KB | Smaller configurations |
|---|---|---|
| Word processor, 22 columns, 4000 characters | yes | no: the program alone is about 15 KB |
| Text-mode form (petwin) | yes | no: the window library is about 15 KB |
| Spreadsheet | no: its code alone is larger than the 27 KB available | no |

The graphical form (`gfxwin`) is not offered: the VIC has no bitmap mode that can hold it.

- Word processor: **RUN/STOP** opens the menu: S save, A save as, L load, N new, F find, R replace, M mark,
  C copy, X cut, V paste, B/I/U styles, 1/2/3 alignment, W word count, Q quit. Documents are saved to drive 8.
- Form: the **Designer** places the text-cell widgets on a 22 x 23 grid, previewed in the VIC-20's eight colours. Build
  writes `src/petwin_form.c`; your handlers go in `src/user_events.c`. **F1** opens the menu bar. Text that does not fit
  a widget or a message box is cut off.

![The word processor on a VIC-20 with 32 KB](../images/apps/word-processor-vic20.png)

![A form on a VIC-20 with 32 KB](../images/apps/petwin-form-vic20.png)

Both have been run in `xvic`: the word processor with scripted key input, including saving to a D64 and loading it back;
the form was seen on screen. Typing by hand and real hardware have not been tried.

## Install the toolchain and emulator

The [tool installer](../installing-tools.md) components `cc65` and `vice` provide both. `CC65_HOME` and `VICE_HOME`
override the `.local-tools` folders. VICE ships the VIC-20 ROMs it needs.

## Make and run a program

1. **File > New**, choose **Commodore VIC-20**, a memory configuration, and a game or **Text screen program**.
2. Edit `src/main.c`.
3. **Build & Run**. The program is written to `build/<name>.prg` and autostarted in `xvic`.

**Home > Disk image** saves a `.d64` with the program, and **Home > Write to floppy** writes it to a 1541 disk with a
XUM1541 or a Greaseweazle (see the [floppy hardware guide](../floppy-hardware.md)). Writing for the VIC-20 has not been
tried on real hardware.

![The text screen program on an unexpanded VIC-20](../images/platforms/vic20-unexpanded.png)

## Real hardware and replicas

Loading the file on a real VIC-20 or in the VIC-20 mode of THEVIC20 has not been tried.
