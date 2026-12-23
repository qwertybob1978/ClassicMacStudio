# ClassicStudio User Manual

This manual explains how to do things in the IDE. For architecture, file formats and extension points see the
[developer manual](developerManual.md). The [README](../README.md) shows the same game running on every platform.

## Install and start

Run the Windows x64 setup executable and open **ClassicStudio** from the Start menu. To open a `.cmideproj` file from
Explorer, choose **Open with > ClassicStudio**. Windows lets you make that choice the default. To uninstall, select
**ClassicStudio** in **Settings > Apps > Installed apps**.

Press **F1** and open [Installing tools](installing-tools.md) for per-platform tools, the one-step installer script `scripts\windows\install-tools.ps1` (it asks you to type I AGREE first), download links and tool
directories. Bring your own legal copies of any required ROMs or system media.

## Start wizard

When the IDE starts without a project it shows the **start wizard** (the rainbow-stripe icon is the application icon).

![Start wizard](images/start-wizard.png)

- **Recent projects** lists the last 20 projects you opened, newest first, with platform, path and when you last opened
  them. Double-click or press Enter to open one. A project whose file has been moved or deleted is greyed out and
  marked *(missing)*; **Delete** or the right-click menu (*Remove from list*, *Remove all missing projects*) clears it.
- **Browse for a project...** opens any `.cmideproj` file.
- **Create a new project...** runs the New Project wizard (section 1) and returns here if you cancel it.
- Untick **Show this window at startup** to go straight to the empty IDE. File > New, File > Open and File > Recent
  Projects always work. Launching with a project path (`ClassicStudio.exe MyGame.cmideproj`) or `--smoke-test`
  never shows the wizard; set `CLASSICSTUDIO_NO_START_WIZARD=1` to suppress it for automation.

### What the menus show per platform

The IDE only offers choices that make sense for the open project. The **Target profile** list holds only the machines
of the project's platform (Macintosh models for a Mac project, Amiga models for an Amiga project, VGA/CGA/Hercules
display adapters for DOS, and so on). The Mini vMac / Basilisk II choice, *Check Code*, *Deploy to Disk Image*,
*Build & Test* and the *Serial Agent Connection* window are Macintosh-only and are hidden for every other platform;
*Native preview* appears for DOS. With no project open only the neutral items are shown and *Clean Build Output* is
disabled with a tooltip that says why.

## 1. Create a project

1. **File > New** (or **Create a new project** in the start wizard). Pick a **platform** (Macintosh, MS-DOS, Amiga, Commodore 64/128, Apple II, CP/M).
2. Pick the OS **version** and the **hardware** (target profile). For DOS the card decides the graphics mode:
   VGA, CGA 320 or 640, Hercules. Steps with a single choice are skipped.
3. Pick the **software type**: *Desktop* (an application with forms and widgets) or *Game*.
4. Pick a **template**. Games come as a text version and as a graphical version ("(graphics)"). The example games
   (Depot Shift, Touchline Cup, Breakwater Ledger, Watershed Councils, the portable puzzle) come as text and graphics; the
   real-time games (Cellar Chase maze chase, Starfall Guard fixed shooter, Ember Ledges platformer, Comet Courier side-scrolling platformer, Canyon Strike scrolling
   shooter, Torchlight Crypt top-down adventure, Orbit Pinball scrolling pinball, Sunset Circuit pseudo-3D racing) only as graphics, because they need the frame loop. On the Apple II, Watershed Councils, Comet Courier, Canyon Strike and Torchlight Crypt are
   offered only for the **Apple IIe (enhanced), 128 KB + Language Card** hardware profile (pick it in the wizard's hardware step;
   the plain Apple II profiles do not have the program memory). The build then adds a second disk file, `GAME.LCX`, that the
   program loads into the language card at start; keep it on the disk next to the game. All of them are
   templates: the whole example workspace is copied into your project, including its assets, so you can change it.
   On the Macintosh, desktop applications offer two templates families: System 7 controls (native dialogs) and
   **LVGL form**, a window built from LVGL widgets. The **Widgets** ribbon of an LVGL form lists the same groups as on
   DOS and the Amiga (controls, data, media, containers); drag them onto the form like any other widget.
   *Build & Run* compiles LVGL with Retro68 and starts the form in Mini vMac (Plus and SE) or Basilisk II (colour
   Macs); File > Quit (Command-Q) or the close box leaves it. *Build & Test* is only for System 7 forms.
5. The last page asks for the project **name** and the **location**. The IDE creates a folder named after the project
   there, with the workspace folders described below.

Graphical games can show a frame counter in the upper-right corner for performance checks. It is off by default.
Set the `RETRO_FPS` CMake option for Mac builds or the `RETRO_FPS=1` environment variable before building the other
graphical editions. The Apple II counter shows frames presented. Other graphical editions display a sampled frame rate.
See the platform switches and verification status in the [improvement manual](../docs/improvement-manual.md).

### Platforms

| Platform | Language and toolchain | Emulator | Forms and graphics |
|---|---|---|---|
| Macintosh (68k System 7) | C with Retro68 | Mini vMac (Plus, SE), Basilisk II (colour) | widget designer on System 7 controls, or an LVGL form; QuickDraw graphics |
| MS-DOS (8088 to 386) | C with Open Watcom | DOSBox-X, PCem | widget designer; VGA, CGA 320 or 640, Hercules |
| Commodore Amiga | C with amiga-gcc | WinUAE | widget designer on Intuition; Amiga graphics |
| Commodore 64 and 128 | C with cc65 | VICE | **petwin** text-mode forms (40 columns, 80 on the C128 VDC); sprite and charset graphics. The graphical form runtime **gfxwin** is the hi-res counterpart of petwin; choose the template **Graphical form (gfxwin)** (see the gfxwin section below) |
| Commodore 64 Ultimate | C with cc65 (the C64 builders) | VICE with a 16 MB REU, or the device itself | the same forms, graphics and editors as the C64, plus turbo, REU and cartridge modules (see [Commodore 64 Ultimate](#commodore-64-ultimate)) |
| Apple II | C with cc65 | AppleWin | text and Hi-Res graphics |
| CP/M | C with Z88DK | the C128 in Z80 mode | 80-column console programs |

The platform decides which editors can exist (see below), which sprite, tile and sound formats the editors offer and
which emulator **Build & Run** starts. Tools and ROMs are never included; see **Tools > Options**.

### Application or game

A **Desktop** project is an application: a form with widgets, handlers in C and the designer. A **Game** project gets
the editors of its game type (graphic adventure, racing game, real-time action game and so on) and the Tests pane.
Both kinds use the same workspace folders, and **Window > Editors** adds an editor of the other kind when you need it.

### Example projects

The wizard offers working examples, copied whole into your project so you can change them.

- **Example games**: Depot Shift (Sokoban puzzle), Touchline Cup (turn-based football), Breakwater Ledger (trade
  management), Watershed Councils (turn-based strategy), the Switchboard puzzle, and the real-time games Cellar Chase,
  Starfall Guard, Ember Ledges, Comet Courier, Canyon Strike, Torchlight Crypt, Orbit Pinball and Sunset Circuit (pseudo-3D racing). Each has a manual under *Game manuals* in this help.
- **Example applications**: Blank window, Click counter, Alert demo, Stopwatch (timer demo), Launch counter
  (preferences demo), the serial terminal and, on the C64, a petwin text-mode form; the other platforms offer a hello
  program. Larger example applications are the **Word processor** (every platform; see *Word processor examples* below), the
  **Spreadsheet** (every platform; see *Spreadsheet example* below) and, on the C64 and C128, the **Graphical form
  (gfxwin)** (see *Graphical form (gfxwin)* below).

## 2. The workspace

```
MyGame/
  MyGame.cmideproj     project file
  src/                 your code and generated headers (main.c, engine, backend)
  assets/data/         tables (.cmdata) and strategy maps (.cmhex)
  assets/sprites/      sprite datasets (.cmsprites)
  assets/tiles/ charsets/ palettes/ animations/ entities/ sound/ maps/   (only the kinds the game can use)
  assets/rules/ scenes/ tracks/                                           (puzzle/board/card rules, adventure scenes, racing tracks)
  assets/tests/        game control scripts (.cmtest) made by the Tests pane
  docs/  build/  README.md  .gitignore
```

Editors save into their own `assets/` folder. Projects made by older versions keep their flat `assets/` folder and
still open.

## 3. Which editors you see

The IDE only shows editors that make sense. Two things decide it: what the platform can do (a CP/M text game has no
sprite editor; only C64, Amiga and Apple II have a charset editor) and what the project is.

| Project | Editors shown by default |
|---|---|
| Application | Widget designer, Flow |
| Grid puzzle game | Rules, Sprites, Tiles, Palette, Data, Sound |
| Board or card game | Rules, Sprites, Palette, Data, Sound |
| Graphic adventure | Scenes, Sprites, Palette, Data, Sound |
| Racing game | Track, Sprites, Palette, Data, Sound |
| Vector arena | Mesh, Palette, Sound |
| City simulation (Metro Planner) | Sprites, Palette, Data, Sound |
| Party RPG | Tiles, Sprites, Palette, Data, Scenes, Sound, Config |
| Grid tactics | Tiles, Sprites, Palette, Data, Sound, Config |
| Fighting | Sprites, Palette, Data, Animation, Sound, Config |
| Stealth | Tiles, Sprites, Palette, Data, Entities, Sound, Config |
| Roguelike | Generator, Tiles, Charset, Palette, Sound |
| Text or character game (C64, Apple II, Amiga) | Charset, Tiles, Palette, Data, Sound |
| Turn-based sports, management game | Sprites, Palette, Data, Sound |
| Map strategy game | Sprites, Palette, Data, Sound, Map strategy |
| Real-time action game | Sprites, Tiles, Palette, Data, Animation, Entities, Sound |

Every game also shows the **Tests** pane (below the editors, see section 7); applications do not.

Palette appears only on machines with programmable colours. **Window > Editors** turns any editor the platform supports
on or off for the open project; your choice is saved in `editors.cmprefs` next to the project file. Use it to
- add the **Widget designer** to a game that has menus, a title screen or dialogs, and
- add **Sprites**, **Data** or **Sound** to an application that wants icons, tables or sound effects.

### The docking workspace

The main window is a docking workspace (AvalonDock) with one big **central area** and tool panes around it:

| Area | Contents |
|---|---|
| Centre | every editor as a tab: Code, Widget designer, Flow, Sprites, Tiles, Palette, Entities, Animation, Sound, Data, Map strategy |
| Left | **Project** (target profile, project files), **Components** (the form's component tree) and, with Sound, **Instruments**, tabbed together |
| Right | **Inspector** (properties of the selected component) or, with Sound, the **Music inspector** |
| Bottom | **Output** (build output, memory, problems, assistant, game Tests; it opens by itself on a build) and, with Sound, the **Mixer** |

Panes are placed by the shape of their content: tall narrow trees and lists go left, property grids go right, wide
short logs and the mixer go along the bottom; the centre keeps more than half of the window width. Only the editors
that fit the platform and project (see the table above) appear.

The side panes follow the editor in front: with the widget designer you see Components and Inspector and no music
panes; with Sound you see Instruments, Music inspector and Mixer and no form panes; with Code or Sprites only Project
and Output. A pane you close while its editor is in front stays closed; a pane you open from the **Window**
drop-down or menu stays open until you close it, whichever editor is in front. A hidden pane keeps its size and place
for when its editor returns, and a floating pane is never hidden automatically. Every pane and every editor is listed
under **Window**, so nothing is reachable only through one editor.

![The Music designer in the central area with Instruments (left), Music inspector (right) and Mixer (bottom) tabs](images/dock-music.png)

Drag a tab or a pane header to rearrange, drop it on another pane to tab it, drag it out (or choose Float) to put it on
another monitor, or use the pin icon to auto-hide a tool pane to the edge bar. **Window > Project / Components /
Inspector / Output** and **Window > Editors** show and hide panes.

**Window drop-down (Home ribbon).** The **Window** button next to **New / Open / Save** lists every window of the IDE:
the editors (Code, Designer, Flow, Sprites, Tiles, Palette, Charset, Data, Animation, Entities, Rules, Scenes, Track,
Map strategy, Sound) and the panes (Project, Components, Inspector, Output, Tests). A check mark shows what is open.
Choose an entry to bring it to the front; if your project's default layout had hidden it, it is switched on for the
project first. Entries the platform cannot do are greyed out; hover one to read why. **Show all windows** opens every
editor and pane the platform supports; **Reset layout** does the same as **Window > Layout > Reset to default**.

![The Window drop-down of the Home ribbon](images/window-dropdown.png)

**Window > Layout**

- **Reset to default** rebuilds the arrangement for the project's kind (an application opens the designer with
  Components and Inspector; a game opens Code with Project on the left and Output below) and forgets the remembered layout of the project.
- **Save layout as...** stores the current arrangement under a name in your settings folder
  (`%LOCALAPPDATA%\ClassicStudio\layouts\<name>.cmlayout`).
- **Load layout** applies a saved arrangement; **Delete saved layout** removes one.

Each project also remembers the layout you left it with (`docking.cmlayout` next to `editors.cmprefs`) and comes back
to it; a project you never rearranged writes no file. Editors your project does not use stay hidden whatever a loaded
layout says. A layout saved by an older version of the IDE is ignored and the default is used.

### Licence header and notice

Every project the IDE creates (wizard templates, example games, form projects, the tutorial samples) starts each C,
header, Rez, assembler and CMake file with a short comment: "Built using ClassicStudio ... Licensed under the GNU General
Public License v3 (GPLv3)". The project root also gets a `LICENSE-NOTICE.md` that points to the main project and the
GPLv3; it covers the data files (`.cmdata`, `.cmsprites` and similar), which carry no header of their own. Generated
files get the header again after every regeneration, and a file that already has it is never changed. Leave the header
in place when you share your game under the same terms; it is plain comment text and does not affect the build.
### Tool panes

The code editor and the four tool panes of the docking workspace:

### Code editor

The **Code** document edits the source file you opened from the Project pane, with C syntax colours, completion and
error markers (**Run > Check Code**). **File > Save File** writes it.

### Project pane

The **Project** pane shows the target profile (screen size, colour mode, CPU), the component tree of the open form and
the files of the project. Double-click a source file to open it in the Code editor.

### Components pane

The **Components** pane (only with the widget designer) lists the non-visual components you can drop on a form: timers,
alerts, preferences, serial ports and so on.

### Inspector

The **Inspector** (only with the widget designer) shows the **Properties** and the **Events** of the selected widget or
of the form. Double-click an event to create its C handler.

### Output pane

The **Output** pane shows the build output, the memory report, the Problems list and the assistant. It opens by itself
on a build.

### Themes

**Window > Theme** switches between Light, Dark and any custom theme from `%APPDATA%\ClassicStudio\themes`
(`*.theme.json`: id, name, dark flag and colour tokens). Everything follows the choice at once: the docking panes and
tabs, ribbon, menus, every editor, all dialogs and this help. The choice is saved and applied before the first window
opens.

![Light theme](images/theme-light.png)
![Dark theme](images/theme-dark.png)

## 4. Build and run

**Run** selects the emulator for the platform (WinUAE, VICE, AppleWin, DOSBox-X or PCem, Mini vMac or Basilisk II).
**Build & Run** compiles with the platform's toolchain and starts the emulator: Retro68 and Mini vMac or Basilisk II
for the Macintosh, Open Watcom and DOSBox-X or PCem for DOS, amiga-gcc and WinUAE for the Amiga, cc65 and VICE for the
Commodore 64 and 128, cc65 with AppleCommander and AppleWin for the Apple II, Z88DK and a CP/M machine for CP/M.
For a Commodore 64 Ultimate project **Run > Run on Hardware** builds and sends the program to the device (see below). **Build & Test** (Macintosh forms) runs a scenario. **Stop Emulator** ends the run. **Run > Deploy to Disk Image**
writes the program to a disk image and **Run > Clean Build Output** deletes the project's `.build` folder (the compiled forms and disk images of the Macintosh targets). The toolchains and emulators are not
included; see [toolchain and emulator setup](toolchain-and-emulators.md). Game manuals are under `docs/games/`.

**Macintosh System disk.** Before it starts Mini vMac or Basilisk II, Build & Run picks a System disk that works for the
selected target from the Mac images folder (**Tools > Options > Mac ROMs and disk images**, otherwise `images/` in the
workspace). It prefers `OS_755_2GB.dsk` (System 7.5.5, all four Mac targets); the minimal `System7_0_1.img` is used only
for the Mac Plus, because a "Minimal" System install does not start on other models and would show *"This startup disk
was created with 'Minimal' software and will not work on this Macintosh model"*. When no compatible disk (or ROM) is
found, the build stops before the emulator starts and the output names the missing file and the folder to put it in.
**Amiga.** Build & Run starts the program by itself on every Amiga profile: you land in the running program, not in
Workbench. The `build` folder is mounted in WinUAE as the volume `Project` (DH1:) and contains the program, a generated
Workbench icon (`<program>.info`) and `s/Startup-Sequence`. Machines with Kickstart 2.0 or newer boot from that folder;
the Amiga 500/2000 class with Kickstart 1.3 boot a small floppy the IDE generates (`amiga-run-boot.adf`) that runs
`DH1:<program>`, and the program is linked for Kickstart 1.3. Your own Amiga Forever ROMs are read in place; nothing from
them is copied into the project.

## Commodore 64 Ultimate

The Commodore 64 Ultimate (the Ultimate 64 family) is a C64 in an FPGA with a CPU clock of up to 48 MHz (64 MHz on the Elite-II), a RAM expansion of up to 16 MB and cartridge images that run from the device. In ClassicStudio it is its own platform, **Commodore 64 Ultimate**, because programs that use these features are not original C64 programs. Its graphics are the VIC-II graphics and its sound is the SID, so the editors, the fixed 16-colour palette, the sprite and tile formats and the sound chips are exactly those of the C64. Nothing is bundled: install cc65 and VICE as for the C64 (see [toolchain and emulator setup](toolchain-and-emulators.md)).

**Create a project.** File > New > Platform **Commodore 64 Ultimate**, then one of the three hardware profiles:

| Profile | Meaning |
|---|---|
| Commodore 64 Ultimate / Ultimate 64 (`c64u-u64`) | speed table of the U64 (1 to 48 MHz), REU up to 16 MB |
| Ultimate 64 Elite-II (`c64u-elite2`) | speed table of the Elite-II (1 to 64 MHz); the build adds `-DU64_BOARD_ELITE2=1` |
| Commodore 64 Ultimate at 1 MHz, no REU (`c64u-stock`) | behaves as a PAL C64 with the Ultimate's deployment: the compatible build of a game |

The wizard offers everything it offers for the C64: the same desktop applications (text screen, petwin and gfxwin forms, word processor, spreadsheet) and the same games, graphical or text. They build for the Ultimate exactly as for the C64 (the build only adds `-DC64U=1`); the advanced editions that use the extra clock and memory come later ([platform specification](platform-specs/c64-ultimate.md)).

**Runtime modules.** Every Commodore 64 Ultimate project gets the headers and sources `u64_detect`, `u64_turbo`, `u64_reu`, `u64_bank`, `u64_overlay` and `u64_frame` in its `src` folder. Only the modules your sources include (`#include "u64_turbo.h"`) are compiled and linked, so a program that does not use them does not grow.

* `u64_present()` finds out whether the turbo registers are writable (the firmware's turbo mode must be "U64 Turbo Registers" or "TurboEnable Bit" in the Ultimate menu).
* `u64_turbo_set(index)`, `u64_turbo_for_mhz(board, mhz)`, `u64_turbo_restore()`: set the CPU speed; the same index means a different clock on the two boards, so use `U64_DEFAULT_BOARD` (set by the profile) and call restore before leaving the program. `u64_measure_mhz()` measures the real clock over one video frame.
* `reu_present()`, `reu_banks()`, `reu_stash()`, `reu_fetch()`, `reu_swap()`, `reu_verify()`: the REU by DMA.
* `bank_select(n)` (EasyFlash) and `bank_select_md(n)` (Magic Desk), `overlay_load(id)` and the `U64_OVERLAY_CALL` macros: the interface of the large-program models; the tooling that builds overlays and asset directories follows in phase 2.
* `wait_frame()`, `work_budget(mhz)`, `work_units(...)`: pace the game from the VIC raster, never from counted CPU cycles, and scale the work per frame to the measured clock.

**Emulator.** Build & Run starts VICE (x64sc) with a 16 MB REU (`-reu -reusize 16384`; the 1 MHz profile has none) so logic, memory use and the REU can be tested on the PC. When the project has a cartridge, VICE starts it with `-cartcrt` (put a prebuilt `cartridge.bin` in `src` and the build writes an EasyFlash image `build/<name>.crt` with sub type 1). **VICE does not emulate the Ultimate's turbo registers**: the turbo calls are accepted and ignored and the program runs at 1 MHz. Test speed on the device (or in VICE warp mode).

**Run on hardware.** *Run > Commodore 64 Ultimate Settings...* asks for the device address (name or IP), the board model (`u64` or `elite2`), the requested speed index (shown in MHz for the chosen board; it is only sent to the device when you tick "Send the speed to the device before running") and the network password. The password is stored in the Windows Credential Manager, never in the project, the settings file or the Output pane. **Test connection** calls `GET /v1/info` and shows the product and firmware version (firmware older than 3.12 cannot use a network password). Then:

* **Run on Hardware** builds, then sends the program (`POST /v1/runners:run_prg`) and starts it. If the device does not accept an upload, the IDE uses the file route (`PUT /v1/runners:run_prg?file=...`) with the optional "file on the device" path from the settings (a copy on the device's USB stick or in `/flash`).
* **Run Cartridge on Hardware** sends the project's `.crt` (`POST /v1/runners:run_crt`).
* **Reset Hardware** calls `PUT /v1/machine:reset`.

Messages are explicit: a 403 means the password is missing or wrong, a timeout or refused connection names the address, and an error reported by the device is shown as it comes. These commands are only shown for Commodore 64 Ultimate projects. **The deployment was written from the vendor documentation and tested against a fake server; no real device was available.** The first run on a device should follow the [hardware checklist](./hardware-checklist-c64u.md), which also lists what could not be verified (the upload form of the POST body, the cartridge size limit, the behaviour of the raster under turbo).

**Cartridges.** The IDE contains a cartridge writer for the VICE `.crt` format (EasyFlash, Magic Desk, normal 8 KB) used by the build above; large programs that run from a cartridge are part of phase 2.

## 5. Editing assets

### Widget designer

For applications. Choose the target profile in the ribbon, then add widgets from the **Widgets** ribbon (buttons, labels,
text fields, lists, checkboxes and, on the platforms that have them, data and media controls) and drag them on the form.
Move, resize and align them (**Design** ribbon, grid and snap, rulers, Ctrl+D duplicates, Ctrl+Z undoes). The Inspector
sets properties and binds events to C handlers; the IDE generates `designer_form.h/.c` and keeps your `user_events.c`.
The preview draws the form like the target machine does.

### Flow editor

A node graph for text games: **Start**, **Room**, **Choice** and **Ending** nodes joined by links. Pick a node type in
the Flow ribbon, click on the canvas, drag from a node's output to another node. The graph is saved in
`flow.graph.json` beside the project file on every edit, and **Generate** turns it into the C code of the text game.

### Sprites

Choose a sprite and frame from the dataset at the top of the editor. Draw with the left button or erase with the
right button. **Add frame** copies the current frame. The workspace loads game art from `assets/sprites`, and
**Save Project** saves edits from the Sprites, Tiles and Palette tabs. **Export C** writes a native sprite representation.

### Data

Edit tables (levels, teams, goods) in a grid; *Validate* checks them (the Depot Shift level pack is solved
  by a search). The game's headers are generated from the table.

### Sound

A tracker for the platform's sound chip (SID, Paula, OPL, speaker, Mac snd). Two buttons fill the song quickly:

  - **Test tune** replaces the song with the built-in original eight-bar tune, reduced to the voices of the selected
    chip (SID 3, AY 3, Paula 4, PC speaker 1, Apple II speaker 1, Mac 1, OPL 8). Use it to check that the chip, the
    sound card and the player work on a machine before you compose.
  - **Import MIDI/MOD** reads a Standard MIDI File (type 0 or 1) or a ProTracker module (4, 6 or 8 channels). Notes are
    rounded to rows (4 rows per beat), placed on the chip's voices and moved by whole octaves into its range. When more
    notes sound at once than the chip has voices, the note with the lower priority is dropped (priority = loudness,
    plus a bonus for high notes and long notes, so the melody survives). MIDI percussion (channel 10) is skipped and
    tempo changes only change the row timing. For a MOD the sample names, loops and volumes become instruments (Paula
    plays the real samples); slides, vibrato and Bxx jumps are not imported. The status line lists what was dropped.

Both replace the current patterns and instruments (Undo restores them) and keep your sound effects. Use
  **Save** to keep the result as a `.cmsound` file.

The preview controls (transport, output device, warning) and the bundled examples are described under
[The Music designer](#the-music-designer-sound-editor).

### Tiles

Tiles shows the tiles from the workspace's sprite dataset. **Game tiles** returns to the dataset after editing a
legacy map. **Legacy map** opens the working map from an imported `*.tiles.json` file. Expedition games still
read those legacy maps. Use **Import .tiles.json** or **Export .tiles.json** to exchange them.

### Tile matrix and test view

1. Open a game with sprite art and select **Tiles**. Use the zoom slider to browse the matrix from 1? to 8?.
   Hover over a tile for its dimensions, colour count and map usage. Click a tile to edit its pixels.
2. Use **Add tile**, **Duplicate tile** or **Import PNG** to add artwork. PNGs must match the tile dimensions.
   Use **Tile properties** to change its name, group or flags. Drag a tile to reorder it. Ctrl-click to select
   several tiles for copying, swapping or removal. **Remove tile** shows usage and asks which tile should take
   the place of the selected tiles in levels.
3. In **Tile test matrix**, choose **Repeat**, a pair, **Checkerboard**, **2 x 2 quad**, or **Paint**. Pair patterns use
   the current and previously selected tiles. Set the number of columns and rows, then click **Resize**.
4. Turn on **Highlight seams** to compare neighbouring edges and **Wrap edges** to compare opposite edges of the test
   area. The grid is optional. The test matrix is a scratch view.
5. Save the project. An asterisk on an art tab indicates unsaved changes in the shared dataset. **Undo art** and
   **Redo art** remain available after saving. Recovery copies of modified assets are written to `build/asset-recovery`.

### Editing a level

1. Open **Level** or double-click a `.cmlevel` file under `assets/levels` in the project tree. For a new map choose
   **New**. To bring in an existing C map, choose **Import C**, select the array, and enter the width if it is a
   flat byte array. Select a tile and open **Tile mapping** to connect imported values to project artwork.
2. Use **Fit**, the mouse wheel and middle-button drag to navigate. Click the minimap to centre the view there.
   Pick a tile from **Level tiles**, search by ID or name, or press **1?9** with the map focused. Click with **Alt**
   to pick the tile from the map.
3. Paint with Pencil, Line, Rectangle, FilledRectangle, or Fill. Right-click erases. Hold **Shift** to constrain a
   shape or **Ctrl** with Pencil or Fill to replace matching cells across the layer. With Select, drag a rectangle
   to copy, cut, paste, mirror, rotate or move it. **Stamp** places the copied cells at the cursor. Use **Ctrl+Z**
   and **Ctrl+Y** to undo and redo.
4. Choose Tiles, Foreground, Collision or Objects to edit that layer. The **Level inspector** sets visibility, locking
   and opacity. Pick a collision brush there. In Objects, select an object and click to move it, or use **Object
   properties** to edit its kind, start flags and properties. Matching Entities files show their wave spawns and paths
   on the map. **Open matching Entities** opens the source document for editing.
5. Use **Level properties** to rename or resize a level. The resize anchor determines which cells a crop keeps.
   **Validate** shows target memory limits and, when reachability checking is enabled, reports starts inside walls
   and collectibles that the player cannot reach.
6. Save the workspace to keep the level and export its C header to `src/`. **Export C** regenerates the current level
   header on demand. Build and run the game using its usual target.

### Palette

On machines with programmable colours, select an entry and edit its RGB channels. Sprites and Tiles preview the
same palette immediately. Save the project to store it in the sprite dataset. Use palette import and export commands
to exchange `.cmspal` and native palette files.

### Animation

Action games: character states, frame sequences with hit, hurt and push boxes, transitions and a move list, with a
preview that plays them and an onion-skin view. Stored as `.cmanim` beside the sprite dataset it uses; *Export C* writes
the tables for the machine's tick rate (50 Hz PAL or 60 Hz NTSC).

### Entities

Monster and enemy types, paths, spawn waves, boss phases and patrols for a level. Click on the canvas to add path
points, scrub or play the simulation on the timeline, and export the tables (`assets/entities/*.cments`).

### Map strategy

Hex or province maps for the strategy game.

### Rules

A pack of puzzle levels, board set-ups or a card deal. Pick the kind (Sokoban, Sliding tiles, Board, Cards),
### The Music designer (Sound editor)

![The Music designer for a C64 project: pattern grid, Music ribbon tab, Instruments, Music Inspector and Mixer](images/music-designer-c64.png)

The Sound editor is a designer like the Form and Flow designers. While its document is the active one, the **Music** ribbon
tab appears and three panes open around the tracker; when you switch to another editor they close again.

- **Document.** A large pattern grid (channels are columns, rows are lines: note, instrument, volume, effect letter and
  parameter) with the pattern selector, the row count and the **order list** (pattern numbers in play order) above it.
  The tabs *Piano roll* and *Waveform* show the selected pattern as coloured notes (one colour per channel) and as the
  rendered waveform of the chip model.
- **Music ribbon tab.**
  - *Transport*: **Rewind**, **Play**, **Pause**, Pattern (plays only the selected pattern), **Stop**, **Loop**, **Entry**
    (piano keys write notes; off = they only play), **Step** (rows the cursor advances after an entry, 0-8), BPM +5 / -5 and
    a `position / length` clock. See *Previewing a song* below.
  - *Preview*: the **Output device** drop-down and **Example** (opens a bundled song).
  - *Edit*: Undo, Redo, Cut, Copy, Paste, transpose +1 / -1 / +12 / -12, **Fade** (linear volume between the first and last
    note of the selection) and Clear.
  - *Pattern*: Add, Duplicate, Clear, Insert row, Delete row and Rows +4 (any length 1-64 in the Rows box).
  - *Song*: Import (MIDI or MOD), Test tune, Load, Save, export format and Export, SID (builds the C64 `.prg`/`.sid`).
  - *Voices*: Reserve effect voices, SIDs (1, 2, 4, 8 on the Commodore 64 Ultimate), All voices, Arrange, Balance and the headroom meter; see *Voices, balance and sound effects* below.
  - *Instruments*: New, Clone, Preview and Chip preset (rebuilds every instrument for the chosen chip).
  - *MIDI keyboard*: see below.
- **Music Inspector** (right): song properties (name, sound chip, sound card, tempo, speed, generic synth), the selected
  instrument with the editor of the chip (SID registers and filter, OPL operators, Paula sample, AY, speaker, Mac snd), the
  effects the chip implements, the MIDI settings and the sound-effect editor.
- **Instruments** (left, next to Project): the list of instruments with New / Clone / Delete / Play, and a preview of the
  envelope (or the Paula sample).
- **Mixer and keyboard** (bottom): per channel Mute, Solo and a 0-15 fader, and an on-screen piano. Clicking a key plays it
  and, with Entry on, writes it at the cursor. The mixer state is saved in the `.cmsound` file.
- **Window menu**: Music Inspector, Instruments and Music Mixer and keyboard can be shown or hidden by hand; Window >
  Layout resets, saves and loads the arrangement as for every other editor.

#### Voices, balance and sound effects

Every sound chip has a fixed number of voices. A game needs some of them for sound effects, so the Music designer shows the voice budget of the
chip and keeps room for the effects. Tick **Reserve effect voices** in the *Voices* group of the Music tab to follow it: each voice becomes a
track (**All voices** adds tracks for every voice), tracks on voices reserved for effects are marked **FX** in the grid header and the
mixer and are left out of the tune when you export, and the balance model sets a default level per track so that all voices at full
volume together never clip, with 25 percent of full scale kept for the effects. The meter in the group shows the level of the tune with your
faders and warns when it comes close to the limit. **Arrange** adds a bass, a broken chord, an echo and percussion (and further layers for
more voices) around track 1 in the key of your melody; **Balance** resets faders and SID assignment.

| Platform | Voices (music / stealable / effects) |
|---|---|
| Commodore 64 (one SID) | 3 (2 / 1 / 0): the third voice is stolen by effects |
| Commodore 64 Ultimate, 1 / 2 / 4 / 8 SIDs | 3 / 6 / 12 / 24 voices (2+1 / 4+1+1 / 9+3 / 18+6) |
| Amiga | 4 (3 / 0 / 1) |
| MS-DOS: PC speaker / AdLib / Sound Blaster Pro and 16 | 1 / 9 (7+2) / 18 (15+3) |
| Apple II: speaker / Mockingboard | 1 / 6 (4+1+1) |
| Macintosh | 4 mixed channels (3 + 1) |

**Several SIDs (Commodore 64 Ultimate).** On a Commodore 64 Ultimate project the group has an **SIDs** box: 1, 2, 4 or 8. Choosing a
count gives the song a track for every voice, the Voices text lists the SID addresses (`$D400`, `$D420`, ... up to `$D5A0` for eight)
and every mixer strip has a **SID** box to put a track on a chosen SID (Auto follows the budget). The preview plays all voices; the
SidPlayer export builds a `.prg` that drives all SIDs. On the device the SIDs must be mapped in the Ultimate menu (UltiSID address
editor: for 8 SIDs split the range on A7 and A8; see the [platform specification](platform-specs/c64-ultimate.md)); in VICE start with `-sidextra 7`
and `-sid2address 0xd420` and so on. A `.sid` file is written for up to two SIDs only. Game sound: when the song reserves effect voices
and has several tracks, **Game sound** export writes the multi-voice data and the SID count into the game; re-export and rebuild.

**Previewing a song.**
1. **Play** renders the song and plays it; **Pause** stops at the current position and **Play** resumes from there.
   **Space** does the same from the pattern grid (Shift+Space plays only the current pattern).
2. **Rewind** (or Ctrl+Home) jumps back to the start; while the song plays it simply starts again. **Stop** stops and
   returns to the start. Tick **Loop** to start over at the end. The clock shows `position / length` and the highlighted
   pattern row follows the playback.
3. **Output device** (Music ribbon tab, *Preview* group) lists the audio outputs of the computer; the first entry is the
   system default. The choice is saved in the IDE settings and used the next time. Changing it during playback moves the
   sound to the new device.
4. **Warning banner.** The preview tries to be the device the game is made for: the song's chip on the sound card chosen in
   the Music Inspector (for example Amiga Paula, SID 6581, AdLib OPL2). When it is not, an orange banner above the pattern
   grid names the intended device and the reason: *Generic synth* is ticked, the chip has no emulation model, the song's
   chip is not provided by the selected card, or the saved output device is no longer present. The banner never blocks
   playback. The preview is a behaviour-accurate model, not a bit-exact emulation and not real hardware; only audio outputs
   are listed (no MIDI output to external synthesisers).

![Music designer with the transport, output device and the intended-device warning (generic synth ticked on a SID project)](images/music-designer-transport.png)

**Examples.** *Example* in the *Preview* group lists six bundled songs: three ProTracker modules (CityXen) and three MIDI
files (Bach's C major prelude from the Mutopia Project, and two CC0 pieces from OpenGameArt). A pick is imported onto the
voices of the selected chip exactly like **Import**; the licence is shown in the status line and recorded in
`MUSIC-EXAMPLES-LICENSES.md`.


**Sound in the example games.** The graphical editions of the example games (Depot Shift, Touchline Cup, Breakwater Ledger,
Watershed Councils, Cellar Chase, Starfall Guard, Ember Ledges, Canyon Strike, Torchlight Crypt and HCM) play an original
tune and sound effects chosen for their genre: a gentle loop for the puzzle, a march for the football, a calm loop for the
trading and strategy games, chiptune riffs for the maze, shooter and platformer, a slow dark theme for the crypt and a bell
nocturne for the museum mystery. **M** mutes and unmutes the sound (Breakwater Ledger uses **X**, because **M** repairs the
hull there). The Apple II plays the effects only (its speaker cannot play in the background). A few programs end too close
to the top of the machine's graphics memory to hold the sound code and stay silent: Watershed Councils on the Apple II and the
Commodore 64, Breakwater Ledger and Ember Ledges on the 64 KB Apple II, and HCM on the Commodore 64. Text editions stay as they
were. The sound documents are in
`assets/sound/<game>.cmsound` of the project: open one in the Music designer and edit it like any song - the tune is
**channel 1 of the order list**, the effects are the entries of the effect list and every pattern named *Jingle ...* that is
not in the order list. To use your changes in the game, choose **Game sound** in the export drop-down and press **Export**:
the Music designer writes `src/game_sound.h`, the next build plays it. The tempo is counted in screen frames (the documents
are written for 50 Hz), so a 60 Hz screen plays it about 20 % faster. Keep tunes small: a few hundred bytes of note data per
song fit even the 8-bit machines (the export is a list of note and frame-count pairs; 255 ends a list).

Keyboard entry: Z-M and Q-P are piano keys, F1-F8 set the octave, arrows move, Tab changes channel, hex digits fill the
instrument, volume and parameter columns, letters fill the effect column, Del clears, Ins inserts and Ctrl+Del deletes a
row, Ctrl+C/X/V copy, cut and paste, Ctrl+Up/Down transpose, Ctrl+I fades the volume, Shift+arrows select, Space plays.

![The Music designer for an Amiga project (Paula samples)](images/music-designer-amiga.png)

![The Music designer for a DOS project (PC speaker, OPL cards); the dark theme with the piano roll](images/music-designer-dos.png)

![Dark theme, piano roll view](images/music-designer-dark-piano-roll.png)

#### Recording from a MIDI keyboard

The MIDI input uses the Windows multimedia API; any class-compliant keyboard or a virtual MIDI port works. Choose the
device in the *MIDI keyboard* group of the Music ribbon tab or in the Music Inspector (Rescan looks again; a keyboard that
is plugged in or removed while the editor is open is noticed within two seconds). With no device the controls are disabled
and the tooltip says so. The settings are kept per user.

- **Live play and step entry.** Notes you play sound through the chip model of the preview. With *Step entry* on they are
  written at the cursor and the cursor advances by the Step value; the notes of a chord go to the next channels of the same
  row; key velocity sets the volume column; releasing the keys writes OFF in the next empty cell. Program change n selects
  instrument n. Optionally CC 7 sets the volume of the cursor channel and CC 20-27 mute channels 1-8.
- **Recording.** *Record* plays a count-in (none, 1, 2, 4 or 8 beats, with a click), then the selected pattern or the whole
  song (Record into) with an optional metronome while you play. Notes are quantised to 1, 2 or 4 rows; polyphony is spread
  over the chip's voices with the same priority rules as the MIDI import (the highest and longest notes survive, extra
  voices are dropped and the status line says how many); the sustain pedal holds releases; the mod wheel writes a vibrato
  effect where the chip has one. *Overdub* keeps the existing notes, *Replace* clears the recorded range first. The
  take is one Undo step. Latency (ms) shifts the played times. While recording you hear the song and the click, not
  your own keys; pitch bend is not recorded.
- The activity light next to the device blinks with every message.

- **Map strategy**: hex or province maps for the strategy game.
- **Rules**: a pack of puzzle levels, board set-ups or a card deal. Pick the kind (Sokoban, Sliding tiles, Board, Cards),
  draw the levels as text and press *Check with solver*: every Sokoban and sliding-tile level is searched, an
  impossible level is reported and the shortest solution becomes the level's par. *Export C* writes the tables
  (`name.rules.h`); *Save* writes `assets/rules/name.cmrules`.

### Scenes

The rooms of a graphic adventure. Drag on the screen to draw a hotspot; set what Look and Use say, which
  item it Takes, which item it Needs and which scene it leads to (Goto). *Playthrough check* plays every room with every
  item you can get and lists rooms never reached, items never obtainable and hotspots that can never be used. Items and
  the screen size are in the JSON panel. Saves `assets/scenes/name.cmscene`; *Export C* writes `name.scene.h`.

### Track

A pseudo-3D racing circuit as a list of segments (length, curve, hill). The view shows the road ahead of
  the position slider and a plan of the lap. Roadside objects, checkpoints, rival cars, laps and road width are in the
  JSON panel. Saves `assets/tracks/name.cmtrack`; *Export C* writes `name.track.h` (in a Sunset Circuit project it also
  writes `src/race_track.h`, the file the game reads, so export again after every change and then **Build and Run**).

### Charset

For the C64, C128, Apple II and Amiga: the sheet of characters on the left, the selected character as a pixel grid
  on the right. Left click paints, right click erases; Commodore machines also have multicolour characters (choose the
  ink). The Apple II character is 7 pixels wide. *Export C* writes `name.charset.h` and a raw `name.chr` in the
  platform's bit order; *Save* writes `assets/charsets/name.cmchars`.

![Rules editor](images/editors/rules.png)
![Scenes editor](images/editors/scenes.png)
![Track editor](images/editors/track.png)
![Charset editor](images/editors/charset.png)

### Metro Planner (city simulation)

1. Create **New > Game > Metro Planner (graphics)** for Mac, DOS or Amiga and use **Build & Run**.
2. Pick tools with 1 to 0, move with W A S D, press Space to build, N for a month, P to run, V for overlays. On DOS the mouse also places tiles.
3. Build a road, a power plant and power lines first, then zone houses, shops and factories next to the road. Watch the demand bars and the approval figure; keep tax near 7 %.
4. To change the rules open `assets/data/metro.cmdata` in **Data** (tools, tuning, scenarios, terrain), then **Export C** and rebuild.
5. In **Window > Tests** run the win, bankrupt, dismissed and quit scripts.

### Mesh

1. Create a **Vector Arena** project, or enable **Window > Editors > Mesh** in a compatible game project.
2. Click **New** for a ship or **Import OBJ** to bring in vertices, lines and faces. The **Parts** pane adds primitives.
3. Use **Add vertex**, **Connect** and **Face** in the front, top or side view. Select face vertices in order, then click
   **Finish face**. Ctrl-click adds to the selection. **Move** drags a vertex on the selected snap grid.
4. Edit coordinates, edges, faces, scene instances and camera planes in **Mesh inspector**. Use **Scale**, **Rotate Y**
   and **Mirror** to transform selected vertices. Choose a palette index for new geometry and check the perspective view
   and lines-per-frame counter. Reduced targets draw wireframes.
5. Click **Save** for `assets/meshes/name.cmmesh`. Double-click the file in Project to reopen it. **Export C** writes
   `mesh_name.c/.h` and the renderer to `src/`. A graphical game can include the header and draw the mesh. Use **Build & Run**
   to see the result in the target emulator.

![Mesh editor](images/editors/mesh.png)

### Generator

1. Create **Crypt Delve**, or enable **Window > Editors > Generator**. Choose a kind, dimensions, tile roles and seed
   in **Generator inspector**. The preview uses the active tile set where a matching tile exists.
2. Add ordered operations in **Steps**. Drag a step to change its order, or use **Up** and **Down**. Select a step to edit
   its parameters. Add **connected**, **reachable**, **minFloor** or **maxAttempts** checks in the inspector.
3. Try **Next seed**, **Previous seed** or **Random seed**. **Step through** shows each intermediate grid. **Run 100 seeds**
   reports the pass count, shortest and longest stair paths, and floor-fill distribution.
4. **Save** keeps the recipe in `assets/generators/name.cmgen`. **Export levels** writes seeded `.cmmap` files to
   `assets/tiles/`. Double-click a map to open it in Tiles. **Export C** writes a runtime recipe to `src/`, or prompts
   for pre-generated maps when recommended for the target.
5. **Build & Run** Crypt Delve to play levels produced by the exported rules. A game built around pre-generated maps
   loads the map data in its own level-loading code.

![Generator editor](images/editors/gen.png)

### Config

1. Create **Pong Duel**, or open **Config** in an Arcade, Sports or Board game. **Window > Editors** also lets you enable
   Config in another game. Set the player limits and mode in **Config inspector**. On Mac the inspector also exposes serial
   setup for games that supply a link protocol.
2. Add an action by ID. Click its player and device cell, then press a key or move an XInput stick. Right-click a
   controller cell to choose a direction or button directly. **Test input** displays the actions received from the Windows
   keyboard or controller. Red borders mark duplicate key assignments. **Validate** lists conflicts and missing actions.
3. Add choice, number and Boolean settings, and watch the options preview. Choice labels in the settings grid are
   separated by `|`. Choice defaults are zero-based, and Boolean defaults use 0 or 1. Presets can be exchanged as JSON.
4. **Save** writes `assets/config/name.cmcfg`. **Export C** writes the input map, defaults and options runtime to `src/`.
   **Build & Run** Pong Duel, then press **O** to open its guest options. Change values with A/D, move with W/S, and press
   Enter to apply and save. Esc cancels the options dialog.

![Config editor](images/editors/cfg.png)

An editor that is not in your game's list (for example Scenes in a puzzle) can be added with **Window > Editors**; its
folder is created in the workspace the first time you save.

## 6. Tool directories (Tools > Options)

The IDE does not ship compilers, emulators, ROMs or disk images. **Tools > Options** lists one folder per third-party
tool or asset root: Retro68 and the WSL distribution, Open Watcom, FreeRTOS, MinGW, DOSBox-X, PCem and its ROMs, cc65,
VICE, Z88DK, AppleWin, AppleCommander, the CP/M system disk, WinUAE, the Amiga files, Mini vMac, Basilisk II and the Mac
ROM and disk image folder.

- Type a folder or press **...** to browse. Leave a row empty to use the tool's environment variable (for example
  `CC65_HOME`, `WATCOM`, `DOSBOX_X`) or the auto-detected default (`.local-tools` next to the IDE, the usual install
  folders).
- The order is always **setting, then environment variable, then default**.
- The dot shows the result: green = the folder holds the tool, red = the folder you typed is not valid (a red setting is
  skipped so a working environment variable still applies), grey = nothing found, blue = a path inside WSL that Windows
  cannot check.
- The folders are saved per user in `%LOCALAPPDATA%\ClassicStudio\settings.json`, never in a project, so a project
  can be shared without your machine paths.

![Tools > Options](images/tool-options.png)

The **DOS mouse driver** row (environment variable `CLASSICSTUDIO_DOS_MOUSE`) is optional: it points at a folder with a
mouse driver you supply, see "Mouse in DOS programs" below.

### Mouse in DOS programs

DOS programs built with the IDE (the FreeRTOS/LVGL form applications and the portable games) read the mouse through the
standard **INT 33h** driver interface, so any mouse driver works. A pointer arrow is drawn while a mouse is present, and
**the keyboard keeps working when there is none** (the program simply sees "no mouse").

- **LVGL forms** (Hercules 720 x 348, CGA 640 x 200): buttons, check boxes and the other widgets are clicked; the
  pointer is a small block that follows the mouse.
- **Graphics games** (VGA, CGA, Hercules): the pointer is drawn into the 256 x 192 game frame. A left click gives the
  Space key (fire/confirm), a right click gives `E`. In **Breakwater Ledger** and **Depot Shift** the command lines at
  the bottom are clickable (click `B BUY`, `U UNDO`, ...). Games that read the pointer directly use `retro_gfx_mouse()`.
- **Character games** (`retro_game`): a pointer arrow is drawn on the Hercules page; in **Switchboard** a click on a
  lamp moves the cursor there and toggles it.
- **Spreadsheet** (VGA 640 x 480): click a cell or drag to select a range, click a toolbar button (New, Open, Save,
  Sum, Clear, number formats, Down/Right fill, column width, Chart, Quit).
- **Word processor** (80-column text mode, any PC display): click a menu title and then an item, click a toolbar
  button (Open, Save, B, I, U, alignment, Find, Repl, Count), or click in the text to put the caret there.
- **Hercules and calibration.** On real hardware nothing needs calibrating: the programs trust the driver and only apply
  the fixed mapping INT 33h defines (the driver sees Hercules graphics as text mode and reports a 640 x 200 space, which
  is mapped onto 720 x 348). Calibration exists for **emulators only**, where host mouse integration can report positions
  the real driver never would. Runs started from the IDE in DOSBox-X set `CSEMU=1` for the program; then **F9** in a
  Hercules graphics program starts a two-click calibration (click the two `+` marks), stored in `MOUSE.CAL` beside the
  program. Without `CSEMU=1` or a `MOUSE.CAL` file, F9 does nothing and is not shown.

**DOSBox-X** has a built-in driver, so the mouse works without any setup (click in the window to capture the pointer, or
use `mouse_emulation = integration` in DOSBox-X's own settings). If you supply a driver (below), the IDE mounts its folder
as drive D:, turns the built-in driver off, gives the guest a serial mouse on COM1 and starts the driver before your
program.

**PCem** runs a real machine, so the guest needs a driver. Supply one and Run prepares `build/pcem-mouse/` in your
project: the driver file, `mouse.img` (a 1.44 MB floppy with the driver, to attach in PCem as a floppy disk) and
`AUTOEXEC.ADD` (the line `B:\MOUSE.EXE` to add to the guest's `AUTOEXEC.BAT`; change the drive letter if you mount the
floppy elsewhere). In PCem's machine settings choose a serial or PS/2 mouse. The IDE never changes your PCem disks.

**Supplying a driver.** Put `MOUSE.COM` or `MOUSE.EXE` (or `MOUSE.SYS`, PCem only, loaded with a `DEVICE=` line in
`CONFIG.SYS`) in a folder and set it in **Tools > Options > DOS mouse driver**, or set `CLASSICSTUDIO_DOS_MOUSE`. The
folder `.local-tools/dos-mouse` is also checked. The driver is **never shipped, committed or put in an installer**.
Free choice: CuteMouse/CTMouse (GPL, from its project site). The Microsoft Mouse driver 11.0 (`MOUSE.EXE`, on the
"Microsoft Mouse 11.0 (3.5)" disk image on the WinWorld abandonware archive) also works: it was tested here in DOSBox-X
with a serial mouse. You download and install it yourself; check that its licence allows your use.

## 7. Game tests (Tests pane)

The Tests pane plays your game by script and tells you whether each ending can still be reached. Use it after you change
art, data tables, levels or code.

1. Open a game project and choose **Window > Editors > Tests** (it is on by default for games). The bottom pane opens on
   the **Tests** tab.
2. Click **Generate all**. The list fills with one script per ending of the game: for example `cellar-chase-win` and
   `cellar-chase-lose`, `touchline-football-win`, `-draw` and `-lose`, or the four `watershed-strategy-` endings
   (`conquest`, `prosperity`, `capital-lost`, `year-limit`). A Depot Shift script solves every level with the shortest
   solution the level solver finds. Projects with a rules pack (Sokoban or sliding tiles) get a win script from the same
   solver, and a scene adventure gets one script per room that has no exit.
3. Click **Run all** (or select rows and **Run selected**). Each script is played headless: the IDE builds the game with
   gcc for the host (MinGW-w64 or any gcc on the path), feeds the keys frame by frame and checks the assertions. A row
   shows PASS, FAIL (with the failing assertion and the step it was checked after), SKIP (the host cannot play the
   script, for instance a mouse script or a scene adventure) or ERROR (the game did not build). Select a row to read its
   steps and assertion results on the right.
4. **Export to project** saves the scripts as `.cmtest` files in `assets/tests`; **Open script** opens a script's JSON in the
   code editor so you can edit steps and assertions. Saved scripts are listed again the next time you open the project,
   and **Run all** checks them without generating.

A script has steps (`Key` with the keys to press, one frame each; `Wait` idle frames; `Joystick`; `Mouse`; `Repeat`) and
assertions: a state value (`score >= 100`), the ending (`ending is win`) or text on the screen. Edit tuning data and the
scripts may fail on purpose: a win script for Canyon Strike stops winning when you make the boss tougher. That is the
signal to adjust the script, or the game.

Game tests need gcc. Without it the pane still generates and exports scripts; running them is skipped with a message.
The text variants of a game are tested through the graphical build of the same engine.

## Graphical form (gfxwin) on the C64 and C128

The **Graphical form (gfxwin)** template (New project > Commodore 64 > any hardware profile > Desktop application) creates a
GEOS-like pixel-graphics form. It is available on every C64 and C128 profile; the generated programme always uses the
VIC-II hires bitmap (320 x 200, one colour pair per 8 x 8 cell) except on **Commodore 128 (native) VDC 80 columns**, where
it draws into the VDC 640 x 200 monochrome bitmap. The text-mode template (petwin) stays available on the text profiles.

1. Create the project. It contains a working sample: menu bar, status line, two desktop icons and a *Settings* window with
   a text field, panel, check box, radio buttons, drop-down, list box, slider, progress bar and two buttons.
2. Open the **Designer**. The *Widgets* ribbon shows the graphical widgets; positions snap to the 8-pixel cell grid.
   Widgets inside a window belong to that window. The Inspector edits text, items and values; the Events tab binds
   handlers such as `OnClick`, `OnChange`, `OnSelect`.
3. **Text always fits.** Labels are measured with the real bitmap font. A widget that is narrower than its text is widened
   to fit when the sources are generated (a button needs the text width plus 12 pixels, a check box 14 pixels, and so on).
4. **Build and run** compiles with cc65 and starts VICE (x64sc for the C64 profiles, x128 for the C128 profiles). The
   handlers live in `src/user_events.c`; the generated `src/gfxwin_form.c` is rewritten on every build.

Using the form: cursor keys move the focus, RETURN or SPACE operates a widget, **F1** opens the menu bar (cursor keys and
RETURN choose, STOP closes). A joystick in port 2 or a 1351 mouse in port 1 moves the pointer; the fire or left button
clicks. In a text field type to append, DEL deletes. On the C128 VDC profile *Quit* returns to the start-up screen
(the bitmap replaces the VDC character set, so the machine re-initialises its screens).

| Menu bar | Dialog | C128 VIC-II 40 columns |
|---|---|---|
| ![Menu](images/gfxwin-c64-menu.png) | ![Dialog](images/gfxwin-c64-dialog.png) | ![C128 VIC](images/gfxwin-c128-vic.png) |

Limits: the C64 colour attributes are per 8 x 8 cell, so widgets are cell aligned; the VDC bitmap has one ink and one paper
colour. Multicolour and text *profiles* still run the form in hires mode. The form designer for the CP/M (Z80) C128
profiles and for Apple II text applications is not available yet.
## HCM museum mystery

1. Choose **File → New Project**, select your platform and machine, then pick **Game** and **HCM**
   (text) or **HCM (graphics)**. Choose the 80-column native profile for a two-column C128 screen.
   Apple II always plays the text edition.
2. Select **Build & Run**. On the title press **1**–**5** for one of the five cases, or **Space** for a
   random one. You have 80 minutes of museum time, charged per action.
3. Visit the seven rooms (**G**, then the room number): the three era galleries, the shop, the library, the
   repair area and the café. In a room, press the number of a topic to examine an exhibit or ask a person.
   Some topics unlock after you spoke to someone. **C** lists the computers on show, where you can look at the
   specs, the media and the ports of each. **N** opens the notebook, which is free.
4. Press **A** to open the attach bench. Choose a medium by number, then a computer by number, check the pair
   and press **Y**. **B** backs out. **R** returns to the title for a fresh case.
5. Edit the tables in **Window → Editors → Data** (`hcm.cmdata`: media, machines, clue rows, clock) and the rooms in
   the **Scenes** editor. In **Window → Editors → Tests**, run the `.cmtest` script for each ending and case
   (win, wrong pair, wrong medium, wrong computer, closed). Only the editors that apply to an investigation
   game are shown: Scenes, Data, Sprites, Palette, Sound and Tests.

[HCM manual, clue map and controls](games/types/adventure/investigation/hcm.md)

## Spreadsheet example (all platforms)

1. File > New Project, pick the platform and hardware, choose the software type **Desktop application** and the
   template **Spreadsheet**. Spreadsheets are offered on the Mac, MS-DOS (VGA display), Amiga, Commodore 64 and 128,
   Apple II and CP/M.
2. The workspace holds `src/` with the shared engine (`sheet.c`, `sheet.h`) and the user interface of the platform
   (Mac `ss_mac.c`, DOS `ss_dos.c`, Amiga `main.c`, 8-bit and CP/M `ss_text.c` with `main.c` and a terminal layer).
3. Build & Run compiles it with the platform toolchain and starts the emulator. Mac: menus File/Edit/Format/Chart and
   a toolbar; click cells or drag to select, type to edit, the formula bar shows the active cell. DOS and Amiga: the
   same with a clickable toolbar, F2 edit, F5 go to, F9 chart. C64, C128, Apple II, CP/M: cursor keys move, typing
   edits, `=` starts a formula, `/` opens the command menu (`/S` save, `/L` load, `/B` blank, `/C` clear, `/F`
   format, `/R` replicate, `/W` width, `/G` go to, `/V` chart, `/Q` quit).
4. The CP/M version asks for the terminal type at start (ANSI/VT100 or ADM-31 for the C128 CP/M screen).
5. On the Amiga the program uses the IEEE math library; the IDE mounts your Workbench folder read-only for the run
   (from the Amiga Forever files folder) so the library is found. Nothing is copied.

6. **Amiga high resolution.** Pick a hardware profile whose screen is 640 pixels wide and at least 480 high (for example
   *Amiga 1200 (AGA) - 640 x 512, Hires interlaced 256 colors*; the A4000 and the interlaced / productivity profiles of
   the ECS machines also qualify). The spreadsheet then opens a 640 x 512 interlaced screen with taller cells and
   toolbar (28 rows at a time instead of 18), the word processor a 640 x 512 page with larger type and a one-row
   toolbar. The 320 x 256 "Amiga 1200" profile, the Amiga 500, 500 Plus, 600 and 2000 profiles keep the compact
   versions. Shortcuts: Ctrl-S or F4 save, Ctrl-O or F3 open, Ctrl-N new, Esc quit; type a path such as `RAM:Sheet.txt`
   or `DH0:Work/Sales.txt` (a plain name is saved next to the program).
7. **Check Save and Open.** Open `src/ss_config.h` (spreadsheet) or `src/wp_config.h` (word processor) and remove the
   comment marks around `#define SS_SELFTEST` / `#define WP_SELFTEST`, then Build & Run: at start-up the program
   saves a test file, clears the sheet or document, loads the file again and shows SELFTEST PASS or SELFTEST FAIL on
   the status line. Run it twice to see "loaded old file": the data survived the restart. Put the comment marks back
   for normal use.

What fits on each machine differs (for example 26 x 100 cells on the Mac, DOS and Amiga, 8 x 16 on the Apple II).
See [Spreadsheet formulas and file format](spreadsheet-formulas.md) for the formula language, error values and the
save format. Numbers always show completely or as `###`, and toolbar labels fit their buttons (both are tested).

## Real-time game templates and their editors

Each real-time game opens the editors that fit it (Window > Editors changes that):

| Template | Sprites | Tiles | Data | Entities | What you can change |
|---|---|---|---|---|---|
| Cellar Chase (maze) | yes | yes | yes | yes | art and the cellar in `assets/levels/maze.cmlevel` |
| Starfall Guard (fixed shooter) | yes | no | yes | yes | art; tuning table (lives, speeds, bombs) in Data |
| Ember Ledges (platformer) | yes | yes | yes | no | art; tuning table (jump, gravity, speed) in Data; levels in `src/ledge_engine.h` |
| Comet Courier (side-scrolling platformer) | yes | yes | yes | yes | art; `tuning`, `foes` and the 96-column `level` table in Data; enemy types in Entities |
| Canyon Strike (scrolling shooter) | yes | yes | yes | yes | art; tuning, `terrain` and `spawns` tables in Data |
| Torchlight Crypt (top-down adventure) | yes | yes | yes | yes | art; tuning table in Data; rooms in `src/crypt_engine.h` |
| Sunset Circuit (pseudo-3D racing) | yes | no | yes | no | the road in Track (plus Sound); art; tuning table in Data |
| Orbit Pinball (scrolling pinball) | yes | yes | yes | no | art; the whole table (`rows` tile map, `segs`, `bumpers`, `lanes`, `flippers`, tuning, scores, bonus) in Data; sound effects and tune in Sound |

Edit a table in the Data editor, save, and **Build and Run**: the table is exported to `<game>_data.h` and the game reads
it. The Entities editor opens a starter file (`assets/entities/*.cments`) with the game's monster or enemy types and
waves, which you can extend as a design aid. Each game has a manual under `docs/games/types/` with its controls.

### Comet Courier step by step

1. **File > New > Game**, pick a platform (not CP/M; Apple II needs the 128 KB profile), template **Comet Courier (graphics)**.
2. **Build and Run**: A / D run, W hops (W again while rising boosts, S cuts), Space fires, land on a spring to reach the high platforms.
3. Edit the level: open `assets/data/comet.cmdata` in the Data editor, table `level` (96 characters per row; `#` stone, `=` ledge,
   `S` spring, `$` gem, `K` keycard, `L` door, `X` exit, `P` start, `c`/`d`/`t` crawler, drone, turret). Tune jumps in `tuning`.
4. Edit art in the Sprite editor (`assets/sprites/comet.cmsprites`), enemy types in the Entity editor, then Build and Run again.
5. Open **Window > Editors > Tests**, generate the scripts and run them: `win`, `perfect` (all 31 gems) and `lose` each play the game headless.
   After you change the level the stored routes may no longer fit: regenerate or edit the `.cmtest` files.

 
## Party RPG, tactics, fighting and stealth examples

### Bellroot Caravan

1. In **File > New**, choose your hardware and **Game > Bellroot Caravan**. Choose **(graphics)** when offered.
2. Open **village**, **moor** and **cistern** in Tiles. Paint and save the maps. Edit and save **game.cmdata** for combat, levelling and the shop, and **bell_story.cmscene** for dialogue.
3. Open **bellroot.cmsound** in the Music designer. Edit and preview the loop or effects, then save as **bellroot**. Open **controls.cmcfg** to change bindings or mute guest sound.
4. Choose **Build & Run**. Walk to the keeper and press **E**. Open **Window > Editors > Tests** to run **win**, **lose** and **quit**. [Bellroot Caravan manual](games/types/role-playing/party/bellroot-caravan.md)

### Floodplain Signals

1. In **File > New**, choose your hardware and **Game > Floodplain Signals**. Choose **(graphics)** when offered.
2. Edit and save **station**, **causeway** and **weir** in Tiles. In Data, change a class, deployment or objective in **game.cmdata** and save.
3. Edit **floodplain.cmsound** in the Music designer and save as **floodplain**. Edit and save **controls.cmcfg** for bindings and sound.
4. Choose **Build & Run**. Press **E** on a friendly unit to issue orders and **N** to end a turn. In **Tests**, run **win**, **lose** and **quit**. [Floodplain Signals manual](games/types/strategy/tactics/floodplain-signals.md)

### Kiln Circuit

1. In **File > New**, choose supported graphical hardware and **Game > Kiln Circuit (graphics)**.
2. Edit the stage or poses in **cast.cmsprites** and choose **Save dataset**. Edit health, moves and difficulty in **game.cmdata**. Change hit and hurt boxes in **rig.cmanim**. Save the Data and Animation documents.
3. Open **kiln_circuit.cmsound**, edit the furnace loop or cues, then save as **kiln_circuit**. Save input mapping and default match options in **controls.cmcfg**.
4. Choose **Build & Run**. Press **M** for two-player mode or **H** for CPU difficulty, then **E** to start. In **Tests**, run **win**, **lose** and **quit**. [Kiln Circuit manual](games/types/action/fighting/kiln-circuit.md)

### Glass Archive

1. In **File > New**, choose supported graphical hardware and **Game > Glass Archive (graphics)**.
2. Edit and save **intake**, **stacks** and **gallery** in Tiles. Edit guard waypoints and vision in **guards.cments**. Save the entity file and adjust the floor settings in **game.cmdata**.
3. Edit **glass_archive.cmsound** in the Music designer. Save as **glass_archive**, then save binding or sound changes in **controls.cmcfg**.
4. Choose **Build & Run**. Use **WASD** to move and **E** to wait. In **Tests**, run **win**, **lose** and **quit**. [Glass Archive manual](games/types/action/stealth/glass-archive.md)

The IDE regenerates the runtime tables from saved asset documents for Build & Run and host tests. Keep the asset names, columns, state names and tile IDs that the engines reference. For text targets the maps still open in Tiles. The sound documents include original loops, effects and ending jingles. Graphical editions use the shared sound layer, with effects only on Apple II. Text editions keep their scores editable and playable in the Music designer.
## Table games: board, cards and casino

Three examples use the Rules and Data editors instead of a level map. Pick the template in New Project (each also has a
graphics variant), then **Build and Run**.

1. **Flip Fields** (board). Press 1, 2 or 3 for easy, medium or hard against the computer, or P for two players. Move the cursor
   with W A S D and play with space; H shows legal moves. Open the **Rules** tab (`flip.cmrules`) to change the board
   start positions and the AI weights and search depth, **Validate**, **Save**, **Export C**, rebuild.
2. **Twenty-One Table** (cards). Set the bet with A and D, deal with space, then H (hit), S (stand) or D (double down). Reach the
   goal bankroll to win, run out of chips to lose. Change chips, bets, the natural payout and the dealer rule in the **Rules**
   tab (`twentyone.cmrules`).
3. **Lucky Reels** (casino). W and S set the bet, space spins, 1 2 3 hold a reel, P shows the pay table. Edit the reel strips,
   pay table and tuning in the **Data** tab (`reels.cmdata`), then **Export C** and rebuild.

Each has a Tests pane entry with a script per ending (win, lose, quit; draw for Flip Fields). Manuals:
[Flip Fields](games/types/board/reversi/flip-fields.md), [Twenty-One Table](games/types/cards/blackjack/twentyone-table.md),
[Lucky Reels](games/types/casino/slot-machine/lucky-reels.md).

### Orbit Pinball: create, edit the table, run and test

1. **File > New > Game**, pick Macintosh, MS-DOS or the Amiga (Orbit Pinball is not offered on the C64, Apple II or CP/M: it does
   not fit their memory), then the template *Orbit Pinball (graphics)*. The workspace has `assets/data/pinball.cmdata`,
   `assets/sprites/pinball.cmsprites`, `assets/sound/pinball.cmsound` and the test scripts in `assets/tests`.
2. **Build and Run.** Hold **Space** to charge the plunger and let go to launch; **A**/**D** (or the left and right cursor keys)
   are the flippers, **W** nudges, **P** pauses, **R** restarts, **Q** quits. The view scrolls with the ball.
3. **Edit the table.** Open `pinball.cmdata` (Window > Editors > Data). Change `tuning` (gravity, kicks, balls, goal score), the
   `scores` and `bonus` tables, move a bumper (`bumpers`: centre and radius), or edit the line segments in `segs`. The picture of
   the table is the `rows` table (one 24 character string per row); when you move a wall change the cells there too. Save and
   Build and Run again. The *Orbit Pinball* manual lists every table and column.
4. **Sound.** Open `pinball.cmsound` in the Sound editor: ten effects (flipper, bumper, sling, target, lane, launch, drain, bonus,
   tilt, skill) and a looping chip tune.
5. **Test.** Open the Tests pane (Window > Editors > Tests): three scripts play the game headless to its endings *win* (a
   score at or above the goal), *lose* (below the goal) and *quit*. If you make the table much harder or change the goal a
   script can stop reaching its ending; the pane shows which step differed.

## Word processor examples

Every platform offers a word processor as a desktop template: **File > New**, choose the platform, version and hardware,
software type **Desktop application**, template **Word processor**. The new workspace holds `src/` (the portable core
`wp_core.c/.h`, the platform program and `wp_config.h` with the document capacity of the target), a `welcome.wps`
sample, `assets/`, `docs/` and `build/`. **Build and run** compiles it with the toolchain of the platform and starts the
emulator. The program opens with a short styled welcome page.

Common to all platforms: type to insert, Backspace and Delete, cursor keys, Home and End, find, find again, replace all,
word count, bold, italic, underline, left / centre / right alignment, open and save. The document format is text with
style markers, so a `.wps` file can be read by any editor. To check open and save on your machine, remove the comment marks
around `#define WP_SELFTEST` in `src/wp_config.h` and Build & Run: the program saves, clears and reloads a test document and
shows SELFTEST PASS or FAIL in its status line (see *Spreadsheet example*, step 7).

| Platform | Use |
|---|---|
| Macintosh | Use the menus or the toolbar (open, save, bold, italic, underline, left, centre, right, smaller, larger, find, count). Edit > Find... opens the find and replace dialog. Fonts and sizes are in the Font and Size menus. Files are saved as TEXT files with the creator code MWPR. |
| MS-DOS (LVGL) | Click the toolbar buttons or use the keys: Ctrl+B, Ctrl+T, Ctrl+U, Ctrl+F find, Ctrl+G find again, Ctrl+R replace, Ctrl+S save, Ctrl+O open, Ctrl+K marks a block. Esc leaves. Hercules (720x348) and CGA 640x200 build; other DOS profiles are design-only. |
| MS-DOS (text mode) | Template "Word processor (text mode)". F10 or a mouse click opens the menu bar, the toolbar line is clickable, styles use the text attributes (bright, cyan, underline). Runs on every PC display. |
| Amiga | On a high-resolution profile (640 x 480 or larger, for example the A1200 640 x 512 interlaced profile) the page is 640 x 512 with a one-row toolbar, 64 columns by 17 rows and 32,000 characters; the other profiles keep the 320 x 256 page. Toolbar buttons or Ctrl+B, Ctrl+E (italic), Ctrl+U, Ctrl+N, Ctrl+F, Ctrl+G, Ctrl+K, Ctrl+O, Ctrl+P, Ctrl+W, Ctrl+A, Ctrl+D. Esc leaves. |
| Commodore 64 / 128 | F1 opens the menu bar, F3 moves into the toolbar row, F2 marks a block, Commodore+B / I / U change the style. The 40-column toolbar omits replace and count (use the Edit and Tools menus). Files are written as sequential files (`@0:name,s,w`). |
| Apple II | Esc opens the MouseText menu bar (left / right menu, up / down item, Return runs it). Open-Apple shortcuts: S save, O open, N new, Q quit, B bold, I italic, U underline, F find, G find again, R replace, W word count, 1 2 3 alignment, A select all. Styled text is shown in inverse video. Needs an enhanced //e, //c or IIgs (80-column card and MouseText). |
| CP/M | WordStar commands: Ctrl+S D E X move the cursor, Ctrl+G delete, Ctrl+Y delete line, Ctrl+Q S / D line start / end, Ctrl+Q F find, Ctrl+Q A replace, Ctrl+L find again, Ctrl+K S save, Ctrl+K D save and exit, Ctrl+K X exit, Ctrl+K R read a file, Ctrl+K B / K mark a block, Ctrl+P B / Y / S bold / italic / underline, Ctrl+O L / C / R align, Ctrl+J help. Needs an ANSI / VT100 terminal (the C128 CP/M console uses its ADM-31 codes). |

The document capacity differs per target (30,000 characters on the Mac, 24,000 on the Amiga, 20,000 in DOS text mode, 10,000
on CP/M, 6,000 on the Apple II (a bigger buffer leaves no heap for ProDOS to save), 6,000 on the C64 and in LVGL DOS, 3,000 on the C128 native build because cc65 limits the
program to one 35 KB bank). Raise or lower `WP_CAPACITY` in `src/wp_config.h`.

## About box and support

**Help > About** shows the version, the author, a summary of the GPLv3 licence and a **Support by buying me a coffee** button that opens the donation page in your browser. The IDE stays free; the button is optional.
## Using the help

**Help > IDE Help** opens the help window; **F1** opens it on the topic of the editor or pane you are working in (the
Sprites editor, the Output pane, the Tests pane and so on).

- The **contents tree** on the left is built from the headings of the manuals: this user manual, the developer manual,
  the language reference (*C for Classic Macintosh with Retro68*), the toolchain and compatibility notes and the manual of
  every example game. Click a heading to read it; use the arrows to open or close a book.
- The **search box** above the tree lists every topic that contains all the words you typed, best match first. Clear it
  to see the tree again.
- A link in a topic opens the topic it points to; **Back** and **Forward** step through the topics you read. Links to
  web pages open in your browser.
- The help follows the IDE theme (**Window > Theme**).

![The help window in the light theme](images/help-window.png)
![The help window in the dark theme](images/help-window-dark.png)
