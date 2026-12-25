# Commodore Amiga

The Amiga target uses amiga-gcc for 68k builds and WinUAE for runs. Choose the machine and display profile
together. The profile supplies the CPU, chipset, Kickstart family and screen settings for the run.

## Install the toolchain and emulator

Start with [Installing tools](../installing-tools.md) for the shared installer and tool-directory lookup.
See [ROMs, system disks and licensed media](../roms-and-media.md#amiga) for the media this target uses.

- Build [amiga-gcc](https://github.com/erique/amiga-gcc) inside WSL. Set `AMIGA_GCC_PREFIX` to its Linux install prefix
  (default `~/amiga/opt`) and use the WSL distribution selected in Options.
- Install [WinUAE](https://www.winuae.net/download/) and set `WINUAE` to `WinUAE64.exe` or `WinUAE.exe`. The IDE
  also checks `C:\Program Files\WinUAE` and the standard Amiga Forever WinUAE location.
- For a licensed Amiga Forever installation, set `AMIGA_FOREVER_FILES` to the `Amiga Files` folder containing
  `Shared\rom` and `Shared\adf`. The standard location is `C:\Users\Public\Documents\Amiga Files`. Use the
  Kickstart ROM and Workbench media supplied by your own copy.

If you install the compiler manually from the checkout, run the repository's [amiga-gcc build script](../../scripts/wsl/build-amiga-gcc.sh)
in the WSL distribution configured in the IDE. WinUAE runs on Windows. The installer can build the compiler with
`-Components amiga-gcc`.

## Desktop templates

Choose an LVGL form for an editable application. The Designer shares the widget catalog and form generator
with the PC and Macintosh LVGL templates. WinUAE runs the generated form on an Intuition screen. Widgets use
keyboard focus and pointer input. Choose **Spreadsheet** for a 26 × 100 grid, toolbar and charts or
**Word processor** for styled text, find and replace, word count and file I/O.

Use Ctrl+S or F4 to save, Ctrl+O or F3 to open, Ctrl+N for a new file, and Esc to quit in the spreadsheet.
The word processor offers a toolbar and Ctrl+B, Ctrl+E and Ctrl+U for styles. The compact document holds
24,000 characters, and the high-resolution version holds 32,000. Enter a path such as `RAM:Sheet.txt` or
`DH0:Work/Sales.txt`. A plain filename uses the program's directory.

## Workbench window editions

Pick the hardware **Amiga 500, Workbench window** or **Amiga 1200, Workbench window** (platform version *Workbench window*)
in the New Project wizard. Every game, the word processor and the spreadsheet then open as a window on the Workbench screen;
the other Amiga profiles keep the full-screen editions. The templates that take the whole machine over (Game loop, LVGL form,
MOD tracker) and RetroBASIC are not offered there.

* The window has the usual title bar with close, drag and depth gadgets and a menu strip (right mouse button, or the
  right Amiga key with the letter shown in the menu). It uses the pens of your Workbench without changing its palette:
  four colours on a standard A500 or A1200 Workbench (the games mix two pens to get more shades), shared pens on an AGA
  screen with 16 or more colours.
* **Games** are drawn twice as wide on a high-resolution Workbench (and twice as high on an interlaced one). *Project >
  About, Pause, Sound on/off, Quit*. A game pauses, and is silent, while its window is not the active one; click the
  window to go on. Keys are those of the full-screen edition, the left mouse button in the window acts as `e`, and a
  joystick in port 2 works while the window is active. In Mars Conquest the right button gives orders while the pointer is
  in the play area and opens the menus elsewhere. On an NTSC screen without interlace (200 lines) a few lines of the
  picture are left out so the window fits.
* **Word processor**: a resizable window with *Project* (New, Open, Save, Save as, About, Quit), *Edit* (Cut, Copy,
  Paste, Select all, Delete), *Search* (Find, Find next, Replace all, Word count), *Style* and *Format* (alignment) menus,
  file requesters and a warning before unsaved changes are lost. Click to set the cursor and drag to select; Shift with
  the cursor keys selects, Alt moves by words and to the ends of a line. It holds 30,000 characters; the clipboard is its
  own (4 KB), not the Amiga clipboard device.
* **Spreadsheet**: a resizable window with the formula bar, grid and bar chart, and *Project*, *Edit* (edit, cut, copy,
  paste, clear, fill, sum, go to), *Format* and *View* menus. Numbers are fixed point with two decimals on both machines,
  so the boot floppy needs no math library from a Workbench disk.

**Running it.** *Build & Run* starts the program in WinUAE as usual. An exported ADF boots on its own: Kickstart opens the
Workbench screen for the program, so no Workbench disk is needed (the screen then has the ROM's default colours and no
Workbench desktop behind the window). To use it from your own Workbench, copy the program to a disk or drawer and start it
from a Shell, or give it an icon and double-click it. ClassicStudio never includes Workbench files.

![Word processor on the Amiga 500 Workbench screen](../images/apps/word-processor-amiga-500-workbench.png)
![Spreadsheet on the Amiga 1200 Workbench screen](../images/apps/spreadsheet-amiga-1200-workbench.png)
![Depot Shift in a Workbench window, Amiga 500](../images/games/depot-amiga-500-workbench.png)

## High-resolution Workbench editions (Kickstart 3.1)

Choose the version **Workbench window** and the hardware **Amiga 1200, Workbench window, high resolution**. The programs
run in a window on a 640 x 512 interlaced PAL screen:

* When the Workbench screen is lower than 640 x 400, the program opens its own screen of that size (title
  *ClassicStudio high resolution*) with the Workbench look and puts its window there. On an interlaced Workbench the
  window opens on the Workbench. This needs Kickstart 2.0 or newer; the edition is tested with 3.1.
* **Games** draw each 8 x 8 cell of the game as 16 x 16 screen pixels with colour art made for that size (not doubled
  pixels), a smoothed 16 x 16 font and, in Vector Arena, lines at the screen's own pixels. The window is 512 x 384.
* **Word processor and spreadsheet** use the whole screen height (the spreadsheet shows 43 rows).
* Offered: Depot Shift, Cellar Chase, Starfall Guard, Ember Ledges, Canyon Strike, Torchlight Crypt, Comet Courier,
  Sunset Circuit, Orbit Pinball, Metro Planner, Harbor, Watershed, Touchline, Vector Arena, Crypt Delve, Pong Duel,
  Bellroot, Floodplain, Kiln Circuit, Glass Archive, Flip Fields, Twenty-One Table, Lucky Reels, the text games and both
  applications. Mars Conquest, HCM, Lantern Reach, Thistle Raid and the LVGL form have no high-resolution edition yet.
* **Edit the art** in **Window > Editors > Sprites**: `<game>_hires.cmsprites` (16 colours plus transparent); the build
  rewrites `hires_art.h` from it.

The interlaced screen flickers on a real monitor without a flicker fixer. See the
[high-resolution matrix](../high-resolution-matrix.md) for all platforms.

![Depot Shift, Amiga 1200 high resolution](../images/games/depot-amiga-1200-workbench-hires.png)
![Metro Planner, Amiga 1200 high resolution](../images/games/metro-amiga-1200-workbench-hires.png)
![Spreadsheet, Amiga 1200 high resolution](../images/apps/spreadsheet-amiga-1200-workbench-hires.png)

## High-resolution applications

The Amiga spreadsheet and word processor come in two sizes, chosen from the profile when the project is created:

* **Compact** (Amiga 500, 500 Plus, 600, 2000, the plain "Amiga 1200 - 320 x 256" profile and every Kickstart 1.3
  machine): a 640 x 256 spreadsheet screen with 16 colours, the 320 x 256 LVGL word processor.
* **High resolution** (profiles whose screen is 640 wide and at least 480 high, for example
  *Amiga 1200 (AGA) - 640 x 512, Hires interlaced 256 colors*, the A4000 and the interlaced and productivity profiles of
  the ECS machines): a 640 x 512 interlaced screen. The spreadsheet has taller cells and a taller toolbar and shows
  28 rows at a time instead of 18; the word processor uses Montserrat 16 / 18, a single-row toolbar, 64 columns by 17
  rows and, on an AGA machine, a true 256-colour screen. The low end never limits the high end: the choice is a
  compile-time define (`SS_HIRES_LACE` in `ss_config.h`, `WP_HIRES` in `wp_config.h` and `GUI_WIDTH/GUI_HEIGHT` in
  `gui_config.h`) written by the New Project wizard for the profile.

![Spreadsheet on an Amiga 1200, 640 x 512 interlaced](../images/apps/spreadsheet-amiga-1200-hires.png)
![Word processor on an Amiga 1200, 640 x 512 interlaced, after a restart](../images/apps/word-processor-amiga-1200-hires.png)

## Build and run

1. Set the Linux compiler prefix, WinUAE executable folder and Amiga files folder in **Tools > Options**.
2. Select the profile and use **Build & Run**. The build log shows compiler and emulator startup errors.
3. The generated WinUAE configuration mounts the project build folder as `DH1:Project` and starts the program
   using a generated startup sequence. Kickstart 1.3 machines boot a generated OFS floppy, then run the
   program from the project drive. Kickstart 2.0 and later can boot the project drive directly.

The spreadsheet needs the IEEE math library. For Kickstart 2.0 and later the runner can mount the Workbench system directory at
`DH2:` read-only and add its `Libs` directory at launch. The runner uses `Shared\dir\System` beneath
the Amiga files folder when it contains both `C` and `Libs`.
See the recorded save/open results below for the Kickstart 1.3 gap.

### Run configuration

**Amiga runs (`WinUaeRunner`).** `CreateLaunch` writes `build/winuae-run.uae`, `s/Startup-Sequence` (`DH1:<program>`,
`AmigaBootMedia.StartupSequence`) and `<program>.info` (`AmigaBootMedia.CreateToolIcon`, an original WBTOOL DiskObject)
next to the program, which is mounted as `DH1:Project`. Kickstart 2.0+ machines (A500+, A600, A1200, A3000, A4000) autoboot
that folder (bootpri 0). `AmigaMachine.BootsFromFolder` is false for Kickstart 1.3 (A500): `AmigaBootMedia.CreateBootDisk`
generates an original 880 KB OFS floppy (boot block that only starts dos.library, root/bitmap blocks, `s/Startup-Sequence`)
attached as `floppy0`, and `SourceBuildPlan` links those builds with `-mcrt=nix13` because the default libnix startup
needs utility.library (not in 1.3). Config keys: `cpu_24bit_addressing` (false from the 68020 up) and
`chipset_compatible=A3000` for the A3000 ROM. No Cloanto disk is referenced or copied. Tests: `AmigaBootMediaTests`.

## Graphics, sound and games

OCS/ECS profiles and AGA profiles use different colour depths. The wizard includes a 320 × 256 compact
A500 profile and a 320 × 256 A1200 profile. The A1200 also has a 640 × 512 interlaced profile. The selected
profile and application determine the actual screen. WinUAE's A500 profile configures 512 KB of chip
RAM and the A1200 configures 2 MB. Frame buffers and sampled audio use chip memory, so budget those
assets against the low-end profile if you intend to support it. Use the high-resolution profile before creating a
high-resolution spreadsheet or word processor, since the template writes the display defines at creation.

Games use the Amiga graphics backend and Paula audio. HCM uses 32 pens and has an Amiga theme.
Sunset Circuit uses the tile-based road renderer. Other graphical examples include Depot Shift, Cellar Chase,
Starfall Guard, Comet Courier, Vector Arena, Orbit Pinball and Metro Planner. Check each game manual for
its controls. Start with the keyboard, then check configured game controllers in WinUAE.

See the [captured game runs](../overview-parts/amiga.md) and the [game manuals and screenshots](../games-overview.md).

![Spreadsheet on the Amiga 1200](../images/apps/spreadsheet-amiga-1200.png)
![Word processor on an Amiga 1200](../images/apps/word-processor-amiga-1200.png)

## Debugging and compatibility gaps

Use **Output** for build failures, the host game **Tests** pane for ending logic and the WinUAE debugger for
guest CPU and memory inspection. Match the Kickstart generation and chipset of the machine you plan to use.
A successful A1200 build and run exercises the chosen AGA configuration. Record a separate result for OCS or ECS.

The compact A500+ spreadsheet and the high-resolution A1200 spreadsheet and word processor passed the
recorded live and restart checks. The compact A1200 word processor passed its live check. The Kickstart 1.3
spreadsheet still needs a guest test with suitable IEEE math libraries. See the
[save and open procedure](../platforms-and-examples.md#save-and-open-are-tested).

### High-resolution runtime details

*Amiga high resolution and the self-test.* On a profile 640 pixels wide and at least 480 high
(`SpreadsheetApp.IsAmigaHighResolution`) the Amiga template writes `WP_HIRES` into `wp_config.h` and a `gui_config.h`
(`GUI_WIDTH 640`, `GUI_HEIGHT`, `GUI_INTERLACE`); `platforms/amiga/runtime/amiga_gui.c` includes `gui_config.h` when the project
has one and opens a `HIRESLACE` PAL screen (`0x00029004`), and `wp_amiga.c` then uses Montserrat 16 / 18 with 64 x 17 rows
and a one-row 30 pixel toolbar. `amiga_gui.c` now calls `SetChipRev(SETCHIPREV_BEST)` before opening the screen: on an AGA
machine graphics.library starts in ECS compatible mode and refuses 8 bitplanes (and 5 bitplanes in hires) with
`OSERR_TOODEEP`, which made every LVGL program on the A1200 silently fall back to 32 colours. The runtime also returns
21, 22 or 23 when the screen, window or frame buffer cannot be created. `WP_SELFTEST` (`wp_config.h`) runs
`wp_selftest.h` (all platforms) or the equivalent code in `wp_amiga.c`; both save, clear, load and compare, and load the
file of an earlier run when it exists.

## LVGL forms in a Workbench window

On the **Workbench window** hardware the LVGL form opens in a window instead of its own screen, with the pens of your
Workbench (Kickstart 1.3 and newer). The full-screen form needs Kickstart 2.0 or newer.

![LVGL form in a Workbench window](../images/lvgl-amiga-workbench.png)
