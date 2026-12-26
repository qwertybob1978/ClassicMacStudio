# Atari ST and STE

ClassicStudio builds C programs for the Atari ST and STE with the `m68k-atari-mintelf` GCC into a `.PRG` and runs them
in Hatari with EmuTOS. No Atari TOS ROM is needed.

## Profiles

| Profile | Screen | Hatari |
|---|---|---|
| Atari ST, colour monitor | 320 x 200, 16 of 512 colours | `--machine st --monitor rgb` |
| Atari ST, monochrome monitor | 640 x 400, black and white | `--machine st --monitor mono` |
| Atari STE, colour monitor | 320 x 200, 16 of 4096 colours, DMA sound | `--machine ste --monitor rgb` |
| Atari STE, monochrome monitor | 640 x 400, DMA sound | `--machine ste --monitor mono` |

All profiles run in 1 MB of RAM.

## Install the toolchain and emulator

Run the [tool installer](../installing-tools.md) with the components `atari-gcc` and `hatari`. It installs:

- Thorsten Otto's [MiNT builds](https://tho-otto.m68k.eu/crossmint.php) for Windows: GCC 15.2, binutils, MiNTLib,
  GEMlib and fdlibm, about 1 GB unpacked. The site publishes no checksums; the installer checks each file against the
  SHA-256 of the version ClassicStudio was built and tested with.
- [Hatari](https://www.hatari-emu.org/) 2.6.1, which includes [EmuTOS](https://emutos.sourceforge.io/).

To use your own copies, set **Tools > Options > Atari ST GCC (MiNT)** and **Hatari** (or `ATARI_GCC_HOME` and `HATARI`).
**Atari ST TOS image** (`ATARI_TOS`) is optional: another EmuTOS image, or a TOS ROM you dumped from your own machine.
ClassicStudio never downloads or ships one.

## Tutorial: your first program

1. **File > New**, choose **Atari ST / STE**, a profile, and **TOS program**.
2. Open `src/main.c`. It prints with `printf` and waits for a key.
3. Choose **Build & Run**. The program is written to `build/<name>.prg` (at most eight characters, as TOS requires).
   Hatari opens in a window, uses the build folder as drive `C:` and starts the program.
4. Press a key to return to the desktop, and close Hatari.

For a game, follow [Depot Shift on the Atari ST](../../tutorial/guides/atari-st-depot-shift.md).

## Templates

| Template | What it shows |
|---|---|
| TOS program | `printf`, keyboard input |
| GEM window | A GEM desktop application with a window (AES and VDI through GEMlib) |
| Sound demo (YM2149 and STE DMA) | The three tone channels of the YM2149; on an STE also a sample through DMA sound |
| Word processor, Spreadsheet | The portable applications on an 80 column screen |
| Games | The portable games |

### Games

- **Colour monitor:** the graphical editions use low resolution. The portable 256 x 192 picture is centred on the
  screen; drawing is double-buffered in software, sprites included. The text editions draw with the system font.
- **Monochrome monitor:** the text editions, in 16 x 16 pixel cells, and the graphical editions, which use the whole
  640 x 400 screen with native 1-bit art. **Mars Conquest** has its own art. The other games use the 1-bit pictures of
  the Macintosh editions (16 x 14 pixel cells, a 512 x 336 playfield centred on the screen), stored as
  `assets/sprites/<game>_mac.cmsprites`; edit them in the Sprites editor and build again. **Lantern Reach** and **Thistle Raid** use the whole 640 x 400 screen with their
  1-bit drawing and, for Thistle Raid, the 1-bit art of `assets/sprites/thistle_mono.cmsprites` at its real size; they
  are played with the keyboard and show no pointer, and they are not offered for the colour monitor. HCM has no
  monochrome graphical edition. Colour art is never dithered for this screen.

![Depot Shift on the monochrome monitor](../images/games/depot-atari-st-mono-hires.png)

![Thistle Raid on the monochrome monitor](../images/games/thistle-raid-atari-st-mono.png)

![Lantern Reach on the monochrome monitor](../images/games/lantern-reach-atari-st-mono.png)

![Mars Conquest on the monochrome monitor](../images/platforms/atari-st-mars-mono.png)

![Mars Conquest on the colour monitor](../images/overview/mars-conquest-atari-st.png)

### Controls

The games use the cursor keys or `W` `A` `S` `D`, Space, `E`, Return and the letters shown on screen. `Esc` leaves.
A joystick in port 1 moves and fires. Mars Conquest uses the mouse instead: the left button selects and places, the
right button gives orders.

### Applications

The word processor and spreadsheet use 80 columns. On a colour monitor they switch to medium resolution with black
text and restore the old resolution on exit. See the on-screen menu lines for the commands.

![Spreadsheet on the colour monitor](../images/apps/spreadsheet-atari-st.png)

![Word processor on the monochrome monitor](../images/apps/word-processor-atari-st-mono.png)

## GEM desktop editions

Every game, the word processor and the spreadsheet also come as GEM applications: in the New Project wizard pick the
entry ending in **(GEM window)** or **(GEM desktop)**. They run from the desktop with a menu bar, a window with title,
close box and mover, and share the screen with desk accessories. Build and run is as usual.

- **Games:** the *Game* menu sends Action (Space), Use (E), Confirm (Return) and Quit; a click in the window is Space,
  Shift-click is E, `Esc` or the close box quits. There is no joystick in the window.
- **Colour:** low resolution is used as it is. The desktop's menu and title bars take 22 of the 200 lines, so the
  picture is 178 lines high: the last line of some text rows is left out.
- **Monochrome:** the graphical games are offered here too, drawn 512 pixels wide with an ordered dither of the colour
  art (the full-screen editions use native 1-bit art instead). Mars Conquest's 640 x 400 edition fills
  the whole screen and has no window edition.
- **Word processor:** File (New, Open and Save with the file selector), Edit (cut, copy, paste, select all, find,
  replace) and Style (bold, italic, underline, alignment, word count); click and drag to select, scroll with the slider,
  resize with the size box. Files keep the styles.
- **Spreadsheet:** click or drag to select, type to enter, Return to edit; File, Edit and Format menus and a bar chart
  of the selection (`Control-D`).

![The word processor as a GEM application, monochrome](../images/apps/word-processor-atari-st-gem.png)
![Its GEM file selector](../images/apps/word-processor-atari-st-gem-save.png)
![The spreadsheet as a GEM application](../images/apps/spreadsheet-atari-st-gem.png)
![Mars Conquest in a GEM window, low resolution](../images/games/mars-conquest-atari-st-gem-window.png)

Checked in Hatari 2.6.1 with EmuTOS 1.4 (ST, 1 MB): every `(GEM ...)` template builds for all four profiles; on screen
were the word processor and the spreadsheet (colour and monochrome), the text and graphical editions of Pong Duel
(colour and monochrome) and Mars Conquest's title screen (colour). The file selector and the chart were reached by a
scratch build that played key and menu events into the program. Opening the menus with a real mouse, dragging, resizing,
desk accessories and sound have **not** been tried, nor has an original TOS or a real machine.

## Editors

Game projects show the editors of their game type (Sprites, Tiles, Palette, Level, Data, Sound and so on) and the
Tests pane. Applications show the code editor.

- **Palette:** ST profiles edit 3 bits per gun; STE profiles also offer 4 bits. A monochrome profile has no Palette tab.
  Mars Conquest loads the palette you edit; the other portable games draw with their 16 fixed logical colours.
- **Sprites:** **Atari ST sprite 16x16 (16 colors)** exports one byte per pixel, the format `retro_gfx_define_tile`
  takes (as four 8 x 8 tiles of data). **Atari ST monochrome 16x16 (1-bit)** exports rows with the leftmost pixel in
  bit 7 and 1 for black.
- **Sound:** game sound exports to the notes of the three YM2149 channels. On an STE, noise effects also play through
  DMA sound.

## Disk images and floppy disks

**Home > Disk image** saves a 720 KB `.st` image (or a compressed `.msa`) with the program. TOS programs and games go
into the `AUTO` folder, so the disk starts them at boot; GEM programs go into the root folder, to be started from the
desktop. **Home > Write to floppy** writes the disk with a Greaseweazle (`atarist.720`, 3.5-inch drive). Writing to a
physical disk has not been tried.

## What has been checked

Every template was built with the toolchain for all four profiles. In Hatari 2.6.1 with EmuTOS the following were seen
on screen: TOS program, GEM window, sound demo (STE), Depot Shift (colour and monochrome text), Sunset Circuit (STE),
HCM (colour), Mars Conquest (colour and monochrome), the spreadsheet and the word processor, and booting from `.st` and
`.msa` images. The monochrome graphical editions with native art were also run in Hatari, one screenshot each, without
playing them. Keys, the joystick and the mouse were exercised by a test program that feeds TOS's keyboard buffer and
vectors, not by a physical keyboard. Sound was not listened to. The other games have been built but not run.

## Not included yet

Serial transfer and the Agent for the RS-232 port, debugging, a GEM form designer, MOD playback through DMA sound, hard
disk images, and testing on real hardware, replicas or an original TOS.

## LVGL forms

Templates **LVGL form** (whole screen) and its GEM window edition, on the colour, monochrome and STE profiles. The
Widget designer is shown for these projects. A program is about 380 KB and runs on a 1 MB machine. Full screen ends with
Esc, the window with File > Quit or the close gadget. Both editions were run in Hatari with EmuTOS; mouse and keyboard
input have not been tried there.

![LVGL form on the monochrome monitor](../images/lvgl-atari-st-mono.png)
