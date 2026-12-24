# Atari 8-bit

ClassicStudio builds C programs for the Atari 400/800, XL and XE computers with cc65 into an `.xex` binary load file and
runs them in [Altirra](https://www.virtualdub.org/altirra.html). It offers a text screen program, a spreadsheet, a word
processor and a text-mode form built in the designer. There are no asset editors, sound model (POKEY) or cartridge
export yet.

## Profiles

| Profile | cc65 target | Altirra machine |
|---|---|---|
| Atari 800XL / 130XE (64 KB) | `atarixl` | 800XL, 64 KB, PAL |
| Atari 800 (48 KB) | `atari` | 800, 48 KB, NTSC |

## Applications

| Application | 800XL / 130XE | 800 (48 KB) |
|---|---|---|
| Spreadsheet | 12 columns x 40 rows | 10 columns x 30 rows |
| Word processor | 12000 characters | 8000 characters |
| Text-mode form (petwin) | yes | yes |

The desktop applications of the other platforms that need a graphics window system are not ported: the graphical form
(`gfxwin`) has no Atari backend yet, and LVGL forms need a 32-bit machine.

**File > New**, choose **Atari 8-bit**, a machine and **Spreadsheet**, **Word processor** or **Text-mode form (petwin)**,
then **Build & Run**. The screen is 40 x 24.

- Word processor: **ESC** opens the menu (S save, A save as, L load, N new, F find, R replace, M mark, C copy, X cut,
  V paste, B/I/U bold, italic, underline, 1/2/3 alignment, W word count, Q quit). Bold and the other styles show in
  inverse video.
- Spreadsheet: type into a cell and press RETURN; **/** opens the menu, **ESC** cancels.
- Files use the normal device names (`D:LETTER`, `H:LETTER`). A program started by the IDE runs without a DOS, so the
  IDE gives Altirra the project's `build` folder as `H:`; save as `H:NAME`. On a real machine, load the `.xex` from a
  DOS and save to `D:`. The bootable `.atr` below has no DOS, so nothing can be saved to it.
- Redrawing takes a moment: a key press in the word processor is handled in about a quarter of a second.

![The word processor on the Atari 800XL](../images/apps/word-processor-atari8.png)

### The form designer

The **Designer** places the same text-cell widgets as on the Commodore 64 on a 40 x 24 grid: windows, labels, buttons,
check boxes, radio buttons, inputs, lists, spin boxes, progress bars, menu bar and status line. Build writes
`src/petwin_form.c`; your handlers go in `src/user_events.c`. Cursor keys (CONTROL with - = + * on the machine)
and TAB move the focus, RETURN operates a widget and **ESC** opens the menu bar. The Atari text screen has one ink and
one paper, so the designer preview and the program are two shades of blue and a focused button is marked `>OK<`.

![A form on the Atari 800XL](../images/apps/petwin-form-atari8.png)

The applications have been run in Altirra (800XL) with scripted key input, including saving to `H:` and loading again;
the form has been seen on screen. Typing by hand, the 48 KB Atari 800 and real hardware have not been tried.

## Install the toolchain and emulator

Run the [tool installer](../installing-tools.md) with `-Components cc65,altirra`, or install them yourself: set
`CC65_HOME` to the folder holding `bin\cl65.exe` (or use `.local-tools/cc65`), and `ALTIRRA` to `Altirra64.exe`
(or use `.local-tools/altirra`). Altirra contains its own replacement OS and BASIC, so no Atari ROMs are needed.

## Make and run a program

1. **File > New**, choose **Atari 8-bit**, a machine, and **Text screen program**.
2. Edit `src/main.c`. The screen is 40 x 24; `<conio.h>` provides `clrscr`, `cputsxy` and `cgetc`.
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
