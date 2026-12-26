# ClassicStudio User Manual

This manual explains how to do things in the IDE. For architecture, file formats and extension points see the
[developer manual](developerManual.md). The [example gallery](platforms-and-examples.md) shows the same game across several targets.

## Learn to program

If you are new to programming, or to this kind of work, start with the [courses](courses/README.md). They use MS-DOS
projects made with this IDE and DOSBox.

## Install and start

Run the Windows x64 setup executable and open **ClassicStudio** from the Start menu. To open a `.cmideproj` file from
Explorer, choose **Open with > ClassicStudio**. Windows lets you make that choice the default. To uninstall, select
**ClassicStudio** in **Settings > Apps > Installed apps**.

Press **F1** and open [Installing tools](installing-tools.md) for per-platform tools, the one-step installer script `scripts\windows\install-tools.ps1` (also available as **Help > Install tools**; it asks you to type I AGREE first), download links and tool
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

The **Target profile** list holds the machines of the open project's platform. The IDE uses platform
and project capabilities to show commands, enable them and explain unavailable actions in tooltips.
See [Platforms](#platforms) for the controls and run options of each target.

The help (**F1**) renders the manuals as web pages, including Mermaid diagrams, tables and images (images need the `docs` folder of a source checkout); without the Edge WebView2 runtime it falls back to a plain text view.

## 1. Create a project

1. Open **File > New** or choose **Create a new project** in the start wizard.
2. Pick the **platform**, OS **version** and **hardware**. The wizard skips steps with a single choice.
3. Pick the **software type** and a **template**. The profile filters the available templates. The template page shows a screenshot of the selected game or desktop application below its description (our own captures; templates without a capture show only the description).
4. Enter a project name and location, then select **Finish**. The IDE creates and opens the workspace. A form template
   opens in **Designer**. A source-based example opens its C entry file in **Code**, with its files under **Project > Source Files**.
5. Select **Build & Run** in the Home ribbon. Once the target compiler is configured, the IDE builds the sample using
   the profile you chose and starts the configured emulator when available. Macintosh and DOS can also build when their
   emulator or boot media are unavailable. Check **Output** for the build result.

For Macintosh projects, build a second time to reuse the compiled objects in the project's `build/` folder.
Choose **Run > Clean Build Output** when you want the next build to compile from scratch.
The Macintosh build also leaves the disk image and deployable MacBinary in `build/`.

### Platforms

| Platform | Toolchain and run target |
|---|---|
| [Macintosh](platforms/macintosh.md) | Retro68, Mini vMac or Basilisk II for 68k, PowerPC candidate |
| [MS-DOS / PC](platforms/dos-pc.md) | Open Watcom, DOSBox-X or PCem, FreeRTOS/LVGL forms |
| [Amiga](platforms/amiga.md) | amiga-gcc, WinUAE |
| [Commodore 64 / 128](platforms/commodore-64.md) | cc65, VICE |
| [Commodore 64 Ultimate](platforms/commodore-64.md#commodore-64-ultimate) | cc65, VICE or Ultimate hardware |
| [Apple II](platforms/apple-ii.md) | cc65, AppleCommander, AppleWin |
| [CP/M on the C128](platforms/commodore-64.md#commodore-128-z80-console) | Z88DK, VICE in C128 Z80 mode |
| [Atari 8-bit](platforms/atari-8bit.md) | cc65, Altirra (games, text programs, spreadsheet, word processor, form designer) |
| [ZX Spectrum](platforms/zx-spectrum.md) | Z88DK, Fuse (games, text programs, spreadsheet, word processor, form designer) |
| [Commodore VIC-20](platforms/vic-20.md) | cc65, VICE xvic (two puzzle games and text programs; word processor and form designer with 32 KB) |
| [Atari ST and STE](platforms/atari-st.md) | m68k-atari-mintelf GCC, Hatari with EmuTOS |
| [Acorn Archimedes](platforms/archimedes.md) | GCCSDK APCS-26, ArcEm |
| [Acorn Risc PC / A7000](platforms/archimedes.md) | GCCSDK (32-bit), RPCEmu |
| [MSX1 / MSX2](platforms/msx.md) | Z88DK, openMSX |
| [Nintendo NES](platforms/nes.md) | cc65, Mesen |
| [Sega Master System and Game Gear](platforms/sega.md) | Z88DK, Mesen |
| [Atari Lynx](platforms/lynx.md) | cc65, Handy (RetroArch) |
| [Sega Mega Drive](platforms/megadrive.md) | SGDK (m68k GCC), BlastEm |
| [Commodore PET](platforms/commodore-pet.md) | cc65, VICE xpet (text programs and games) |
| [Commodore Plus/4 and C16](platforms/commodore-plus4.md) | cc65, VICE xplus4 (text programs and games) |
| [Oric Atmos and Telestrat](platforms/oric.md) | cc65, Oricutron (text programs and games; not run) |
| [BBC Micro and Master 128](platforms/bbc-micro.md) | cc65, B-em (MODE 7 text programs and games on a bootable DFS disk) |
| [Amstrad CPC](platforms/amstrad-cpc.md) | Z88DK, Caprice32 (mode 1 text programs, games and spreadsheet on an AMSDOS disk) |
| [TRS-80 Model 4 and 4P](platforms/trs-80.md) | Z88DK, trs80gp (80 x 24 text and block graphics, games and spreadsheet on a self-booting disk, /CMD file) |
| [Exidy Sorcerer](platforms/exidy-sorcerer.md) | Z88DK, MAME (64 x 30 character programs, games and spreadsheet on cassette; your own ROMs) |
| [Osborne 1](platforms/osborne-1.md) | Z88DK, MAME (CP/M text programs, games, spreadsheet and word processor on an Osborne floppy image; not yet booted on an Osborne) |
| [Game Boy and Game Boy Color](platforms/gameboy.md) | GBDK-2020, SameBoy (cartridge ROMs; text program and six games) |

For the Acorn machines see the [Acorn guide](platforms/archimedes.md): choose the platform, the machine and a template,
then **Build & Run**; the build also writes the application folder and a bootable `.adf` disc for **Home > Disk image** and
**Write to floppy**.

![Spreadsheet on RISC OS 5](images/platforms/riscpc-spreadsheet.png)

Atari 8-bit, ZX Spectrum and VIC-20: choose the machine (for the VIC-20, its memory expansion), then **Game** and a
game, or **Desktop application** and a template (below), and use **Build & Run**. Only games that work on the chosen
machine are listed. A game project shows the editors of the documents its program is built from (Sprites, Tiles, Data,
Level, Rules, Map strategy, Sound, Track, Scene, Entities, Animation, Input & Config, Mesh, Generator and Tests, as far as
the game has them). **Save** rewrites the matching headers in `src`; then **Build & Run**.

The Sprites and Tiles editors of these machines show the art as the screen does, and saving refuses art the screen
cannot show (the status bar names the tile):

- **ZX Spectrum:** each 8 x 8 screen cell has one ink and one paper, so use at most two colours per cell. Art that the
  game shows doubled (Depot Shift, Flip Fields, Lucky Reels, the large pieces of Touchline Cup, Breakwater Ledger and
  Watershed Councils) has that limit per 4 x 4 quarter.
- **Atari 8-bit:** pixels are two wide, so give both pixels of each pair (columns 0-1, 2-3, ...) the same colour. Doubled
  art has no such limit.


The desktop application templates:

| Template | Atari 800XL/800 | Spectrum 48K/128K | VIC-20 + 32 KB | Smaller VIC-20 | Editors shown |
|---|---|---|---|---|---|
| Text screen program | yes | yes | yes | yes | code |
| Spreadsheet | yes | yes | no | no | code |
| Word processor | yes | yes | yes | no | code |
| Text-mode form (petwin) | yes | yes | yes | no | Designer and code |

To make a form, create a **Text-mode form (petwin)** project, drag widgets onto the grid in the **Designer** (40 x 24 on
the Atari, 32 x 24 on the Spectrum, 22 x 23 on the VIC-20), set their text and properties, double-click a widget to write
its handler in `src/user_events.c`, and use **Build & Run**. The platform guides list the keys, the sizes of each
application and where its files are saved. The applications have no asset editors, Tests pane or sound.

Atari ST and STE projects offer TOS, GEM and sound programs, the portable games with their editors and Tests pane, the
word processor and the spreadsheet. Choose the machine and the monitor in the wizard: a monochrome monitor runs the text
editions of the games and Mars Conquest's own 640 x 400 edition, and has no Palette tab. Follow the
[Atari ST guide](platforms/atari-st.md) or the [Depot Shift tutorial](../tutorial/guides/atari-st-depot-shift.md).

**High-resolution games.** To get games with art drawn for a larger screen, choose one of these machines in the wizard:
**Amiga 1200, Workbench 3.1 high resolution** (640 x 512 window), **DOS 80386 / VGA 640 x 480, 16 colours,
high-resolution games** (full screen), **Risc PC, high resolution (640 x 480)** (full screen),
**Archimedes A440/1 with VGA monitor (640 x 480)** (full screen)
**Macintosh II** or **LC III** (640 x 480, window; the LC III runs in Basilisk II),
or an **Atari ST/STE with a monochrome monitor** (640 x 400, 1-bit). Edit the art in the Sprites editor
(`<game>_hires.cmsprites`, or `<game>_mac.cmsprites` on the ST) and build again. See the
[matrix](high-resolution-matrix.md) for what each machine offers.

**Desktop editions.** On the Atari ST/STE, the Archimedes and the Risc PC, each game and the two applications are
listed a second time with **(GEM window)** / **(GEM desktop)** or **(Wimp window)** / **(Wimp desktop)**. Choose that
entry to get a program that runs in a window of the machine's own desktop, with menus. Editors, assets and Build & Run
work as for the full-screen edition. Macintosh programs already run in a window with menus, except the native 1-bit
editions, which are full screen by design.

For MSX1 / MSX2 choose a cartridge profile (runs in openMSX with no ROMs of your own) or an MSX-DOS disk profile, then
a template; see the [MSX guide](platforms/msx.md). **Sprites** and **Tiles** offer the MSX1 and MSX2 VDP formats and
report a picture that breaks the colour limits (one colour per sprite or sprite line, two per tile row on MSX1).

For Sega Mega Drive / Genesis choose NTSC or PAL, then the text program or one of the games. Set the colours in
**Data** (`md.cmdata`: red, green and blue from 0 to 7), draw in **Sprites** and **Tiles**, edit the tune in **Sound**,
then **Build & Run**: the ROM is `build/<name>.bin` and BlastEm opens it (arrows, A, S, D and Enter are the pad). See the
[Mega Drive guide](platforms/megadrive.md) and the
[first cartridge tutorial](../tutorial/guides/megadrive-first-cartridge.md).

To write against SGDK's library (`genesis.h`), choose the template **SGDK program**. It needs Java for SGDK's resource
compiler (tool installer component `java`). Draw the figure in **Sprites**, set its colours in **Data**, edit tune and
effect in **Sound**, list further pictures and sounds in `res/resources.res`, then **Build & Run**. See
[SGDK programs](platforms/megadrive.md#sgdk-programs).

For Nintendo NES choose NTSC or PAL, then the text program or one of the games. Set the colours in **Data**
(`nes.cmdata`: the console colour behind each art colour and four palettes of three), draw in **Sprites** and **Tiles**
(8 x 8 tiles of one palette each), then **Build & Run**. The controller takes the place of the keyboard, and
`build/eprom/` holds the chip image for an EPROM programmer. See the [NES guide](platforms/nes.md) and the
[first cartridge tutorial](../tutorial/guides/nes-first-cartridge.md).

For the Game Boy choose the hardware **Game Boy** or **Game Boy Color** and a template (a text screen program or one of six games); see the
[Game Boy guide](platforms/gameboy.md). Edit the pictures in **Sprites** or **Tiles** and the game's levels, rules and
sounds in their editors, then **Build & Run**. A Color game also has the **Palette** editor for the colours of its
sprite document. A build also writes EPROM files to `build/eprom`.

For Sega Master System choose NTSC or PAL, and for Sega Game Gear its one profile, then the text program or one of the
games. Set the 16 colours in the **Palette** editor, draw in **Sprites** and **Tiles**, then **Build & Run**. The pad
takes the place of the keyboard, and `build/eprom/` holds the chip image for an EPROM programmer. See the
[Sega guide](platforms/sega.md) and the [first Sega cartridge tutorial](../tutorial/guides/sega-first-cartridge.md).

For Atari Lynx choose the text program or one of the ten games. Set the colours in **Palette** (`palette.cmspal`, the
16 logical colours of the art), draw in **Sprites** and **Tiles**, then **Build & Run**. The pad and the A, B, Option 1,
Option 2 and Pause buttons take the place of the keyboard, and `build/eprom/` holds the cartridge image without its
header. See the [Lynx guide](platforms/lynx.md) and the [first cartridge tutorial](../tutorial/guides/lynx-first-cartridge.md).

The platform sets the available editors and asset formats. The hardware profile determines the
display, memory constraints and run options. See [Installing tools](installing-tools.md) for setup.

### Other 8-bit machines (text stage)

PET, Plus/4 and C16, Oric, BBC Micro, Amstrad CPC, TRS-80 Model 4 / 4P, Exidy Sorcerer and Osborne 1 are built from one machine table. **File > New** offers a text screen program, the text
editions of the portable games that fit the machine, and the spreadsheet where it fits. There is no form designer,
graphics or music.

A game shows only the editors whose documents it compiles. Edit, save, then **Build**: the headers in `src/` are
regenerated from the documents.

| Game kind | Editors |
|---|---|
| Harbor, reels, Depot Shift | Data |
| HCM | Scene, Data |
| Watershed Councils | Hex map, Data |
| Flip Fields, Twenty-One | Rules |
| Touchline Cup, Pong Duel | Data, Options |
| Bellroot Caravan, Floodplain Signals | Tiles (maps), Data, Options, Scene (Bellroot) |
| Crypt Delve | Generator |

The **Tests** pane is available for every game.

On the TRS-80 Model 4 and 4P:

1. **File > New**, choose **TRS-80 Model 4 and 4P**, the Model 4 or 4P profile, then a text program, a game or the
   spreadsheet.
2. **Build** writes a bootable disk `build/<name>.jv3` and `build/<name>.cmd`.
3. **Build & Run** boots the disk in trs80gp (see [installing tools](installing-tools.md), component `trs80gp`).
4. To put the disk on a floppy, use **Write floppy** with Greaseweazle. See the [TRS-80 guide](platforms/trs-80.md),
   which also lists the keys and what has not been tried on hardware.

The Exidy Sorcerer also has the **Charset** editor, in every game and in the text screen program. It edits
`assets/charsets/sorcerer_glyphs.cmchars`, the shapes of the character codes 192-255; **Build** writes
`src/sorcerer_glyphs.h` from it. To draw your own tile: open **Charset**, pick a character, set its dots, save and
**Build & Run**. MAME needs your own Sorcerer ROMs; see the [Sorcerer guide](platforms/exidy-sorcerer.md).

### Application or game

A **Desktop application** can start as a form, a console program or a complete example app.
A portable **Game** gets the editors for its game type and a Tests pane. Applications and games use the same workspace format.

### Example projects

Use [Platforms, examples and tests](platforms-and-examples.md) to find editable examples and
learn how to run a game test. The platform guides describe which templates the wizard offers.
Game manuals are available in the **Game manuals** group in Help.

### Reuse a project as a template

1. Open a saved project and choose **File > Save Project as Template**. Choose a name for the `.cmspkg` package.
   The save dialog opens the local ClassicStudio **Templates** folder by default.
2. Choose **File > New from Template** and select that package.
3. Enter a new project name in the location picker. ClassicStudio creates a folder with that name and opens the project
   with the template's target profile. Select **Build & Run** to build it with your configured tools.

The package carries the project, editable source, assets and documentation. Build output, ROMs and disk images stay out
of the template.

### RetroBASIC projects

RetroBASIC is a BASIC that ClassicStudio compiles for the machine you choose. You write BASIC only; there is no
interpreter on the target. It does text programs, text files, applications with windows and, on the Commodore 64
and 128, bitmap graphics; sprites and sound for games are not there yet. The [RetroBASIC reference](retrobasic-reference.md) describes every statement and function, with an example
for each.

1. **File > New**: pick the platform and hardware, the software type **Desktop application**, then **RetroBASIC
   program**, **RetroBASIC text adventure** or **RetroBASIC window application**, a name and a location. The templates
   are offered for MS-DOS, Amiga, Atari ST, Archimedes, Risc PC, the Commodore machines, Apple II, Atari 8-bit, ZX
   Spectrum, CP/M, MSX, Oric, BBC Micro, Amstrad CPC and Osborne 1. A VIC-20 needs at least 8 KB of extra memory. There
   is no BASIC for Macintosh yet.
2. Edit `src/main.bas` in **Code**. Other files are added with `#INCLUDE "file.bas"`. Errors are underlined while you
   type and listed in the output; **F1** on a keyword opens its reference entry.
   The editor completes keywords, functions, your names and, after a control name and a dot, its properties
   (**Ctrl+Space**). **Edit > BASIC: Go to Procedure or Label** lists the `SUB`s, `FUNCTION`s, windows and labels;
   **Edit > BASIC: Renumber Lines** renumbers numbered lines and the jumps to them.
3. **Build & Run**. The IDE checks the program, builds it with the machine's compiler and starts the emulator, as for a
   C project of that machine. The built program is in `build/`. When a program is too large for the machine, the output
   says what to reduce.
4. To build without the IDE: `cms-test basic check MyProgram.cmideproj` or `cms-test basic build MyProgram.cmideproj`.

#### Graphics and a split screen (C64, C64 Ultimate, C128 in 40 columns)

1. **File > New** with the C64 (PAL), a C64 Ultimate or the C128 in 40 columns, then **RetroBASIC graphics and split
   screen**.
2. `SCREEN 1` shows a 320 x 200 picture (`SCREEN 2` a 160 x 200 multicolour one). Draw with `PSET`, `LINE` (add `B` or
   `BF` for rectangles), `CIRCLE` and `DRAWTEXT`.
3. `SPLIT 17` keeps rows 1 to 17 for the picture; `PRINT` and `INPUT` use the panel below. `SPLIT 0` gives the picture
   the whole screen again, `SCREEN 0` returns to the text screen. End with `SLEEP`, or the picture is gone at once.
4. **Build & Run**. The statements are described in the [reference](retrobasic-reference.md#graphics).

![A RetroBASIC picture with a text panel on the C64](images/commodore/basic-graphics.png)

The same functions are in C: add `retro_graphics.c` (or only the `c64gfx` library) to a C program, see the developer
manual.

#### A window application

1. Create a **RetroBASIC window application** and open `src/main.bas`.
2. Between `WINDOW` and `END WINDOW`, list the controls with their position and size in character cells: `MENU`,
   `MENUITEM`, `LABEL`, `BUTTON`, `CHECKBOX`, `RADIO`, `TEXTBOX`, `LISTBOX`, `SLIDER`, `PROGRESS`, `PANEL`.
3. Say what happens: `ON CLICK addBtn CALL AddUp`. In the handler, read and change controls with
   `amount.VALUE`, `heading.TEXT`, `list.ADD "tea"`.
4. `SHOW main` and `WAIT EVENTS`. `QUIT` or closing the window ends the waiting.
5. **Build & Run**. On the Amiga, Atari ST and RISC OS the window belongs to the desktop, with its menus and alerts.
   Elsewhere it is drawn with characters: Tab moves, Enter or Space uses a control, Esc closes.
6. `OPTION WINDOWS GRAPHICAL` draws widgets on a screen of its own (Amiga; needs the LVGL sources of the repository;
   the first build compiles the library and takes some minutes; a stock A1200 redraws slowly). `OPTION WINDOWS TEXT`
   draws with characters everywhere.

On the Atari ST and RISC OS a program without windows shows its text in a desktop window that stays until you press a
key. In a window program, show text with a `LABEL` or `MSGBOX`: `PRINT` is not visible on those desktops.

The designer's forms cannot be loaded from BASIC yet, and there is no property sheet for `WINDOW` blocks: the layout is
written in the code.

To write the same kind of program in C, choose **C program on retro_console** (not offered for MS-DOS): it comes with the
console and random number libraries that RetroBASIC uses.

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

The IDE filters editors by platform capabilities and the project's type. The table shows common defaults
for profiles that support the listed editors.

| Project | Editors shown by default |
|---|---|
| Application | Widget designer, Flow |
| Source-based application | Code |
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
| Text or character game with charset graphics | Charset, Tiles, Palette, Data, Sound |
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
error markers on targets with **Run > Check Code**. **File > Save File** writes it. [Code assistance](#code-assistance)
below lists the completion, parameter help and AI helpers of this editor.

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

Choose a hardware profile available to the project. Set up its compiler and emulator or hardware as
described under [Platforms](#platforms), then use **Build & Run**. Watch **Output** for compiler
diagnostics and launch information. Follow the platform guide for guest startup when an extra step
is required. **Stop Emulator** ends an IDE-managed run.

**MS-DOS in PCem.** To test on an emulated XT, 386 or Pentium with a particular graphics card:

1. In **Tools > Options** set **PCem** (the folder with `PCem.exe`) and, if your disk images are elsewhere,
   **DOS boot disk (PCem)**. You supply the ROMs and a bootable DOS floppy image.
2. Pick the target profile (processor and graphics card).
3. Choose **Run > PCem**, then **Build & Run**. The program starts from a boot floppy the IDE builds; your PCem install
   and disk images are only read.
4. Close PCem before the next run. Choose **Run > DOSBox-X** to switch back.

See [Run in PCem](platforms/dos-pc.md#run-in-pcem) for the machines, ROMs and limits.

The **Run** menu shows additional operations according to the project's capabilities.
Use **Window > Editors > Tests** for the shared host game tests.

### Record a video (DOS)

Music tracker projects for the C64, C64 Ultimate, C128, Amiga 500 and Amiga 1200 have *Run > Record Video* too. Build the
project, choose the menu item, check the length and the file, and press **Record**. The C64 and C128 programs run in VICE
(no window); the Amiga ones in the PUAE libretro core, which needs your Amiga Forever Kickstart ROMs. Set the folder with
`puae_libretro.dll` under *Tools > Options*, or install it with `install-tools.ps1 puae`.

*Run > Record Video* plays the built program of a PC project in DOSBox 0.74-3 and saves what DOSBox shows and plays as
an MP4, ready for a video site. The window frame and the other sounds of your computer are not recorded.

1. Build the project (*Run > Build and Run*), then close the emulator.
2. Choose *Run > Record Video*.
3. Check the **Program**, the **Length** (a tracker project proposes one pass of its song), the **Start delay** (time the
   program needs to set its screen), the **Video height** and the file under **Save as** (default
   `Videos\ClassicStudio\<project>.mp4`).
4. Press **Record**. It takes as long as the video, plus the conversion. You can go on working; leave the DOSBox window
   open. **Cancel** stops it.

The DOS tracker is held at its first row until the recorder runs, so the song is recorded whole, on a Sound Blaster 16.
Every recording is checked for sound: a video without an audio stream, or with only silence, is reported as failed.
Set the DOSBox and FFmpeg folders under *Tools > Options*, or install them with *Tools > Install tools* (`ffmpeg` is in
the default set; name `dosbox` to install it through winget). Recording of other machines is not available yet.

### Processor and math coprocessor (DOS)

For a DOS project, **Run > Processor (compile for)** and **Run > Math coprocessor** set what Open Watcom compiles for.
The choice is kept in `dos-compiler.cfg` in the project folder and used by the next build, also from the command line.

| Processor | Compiles | Runs on |
|---|---|---|
| Intel 8088 / 8086 (default, except Hercules) | `-0` | every PC |
| NEC V20 / V30 (default for Hercules) | `-1`, and `#include "nec_v20.h"` works | V20, V30, 80186 and later (not an 8088) |
| Intel 80286 | `-2` | 80286 and later |

| Math coprocessor | Compiles | Without a coprocessor in the machine |
|---|---|---|
| Automatic (default, except Hercules) | `-fpi` | emulated |
| None | `-fpc` | runs; a coprocessor is never used |
| Require 8087 (default for Hercules), 80287 or 80387 | `-fpi87` (`-fp2`, `-fp3`) | does not work |

Depot Shift, Cellar Chase, Flip Fields, Twenty-One Table, Lucky Reels, Watershed Councils, Breakwater Ledger, Metro
Planner, Bellroot Caravan, Floodplain Signals, Glass Archive, Kiln Circuit, Ember Ledges, Starfall Guard, Canyon
Strike, Torchlight Crypt, Comet Courier, Orbit Pinball, Touchline Cup and Sunset Circuit fill the Hercules screen (and
a compact Macintosh screen) with 1-bit pictures of their own; edit them in the game's `_herc.cmsprites` and
`_mac.cmsprites` datasets in the Sprites editor.
Vector Arena, Pong Duel and Crypt Delve also use these whole screens, drawn with lines, bars and text at native
pixels.

**Hercules builds are standard for a NEC V20 with an 8087.** A Hercules program does not run on a PC or XT with a plain
8088. For such a machine choose **Intel 8088 / 8086** (and **Automatic** if it has no 8087) before you build. Ridgefall
and the VGA spreadsheet are not Hercules builds and keep their own settings. PCem has no V20, so **Run** starts a
Hercules program on its 8 MHz 286 with a 287 (the ROM `ami286/amic206.bin` is needed); DOSBox-X runs it as an 80186.

`nec_v20.h` gives the NEC-only instructions (bit set, clear, test and invert; packed BCD add and subtract). An 8088
crashes on them, so test `nec_v20_present()` first. Profiles for the 80386 keep their 386 code and take only the
coprocessor choice. The FreeRTOS programs do not save coprocessor registers when they switch tasks: use floating point
in one task only.

### Extended PC support (PicoMEM and EMS)

A DOS project can use expanded memory and the [PicoMEM](https://github.com/FreddyVRetro/ISA-PicoMEM) ISA card from your
own C code. The package is optional and works with every DOS project kind (forms, games, text programs).

1. Open the DOS project and choose **Run > Extended PC support (PicoMEM, EMS)**. A tick shows it is on. The library
   appears in the project's `extended` folder.
2. Include it in your code (`src/user_events.c`, `main.c` or your own source) and test for the hardware:

   ```c
   #include "xpc.h"

   void OnGoClick(void)
   {
       unsigned short handle;
       static char note[] = "kept in expanded memory";

       if (xpc_ems_available() && xpc_ems_alloc(64, &handle) == XPC_OK) {   /* 64 pages = 1 MB */
           xpc_ems_write(handle, 0, note, sizeof(note));
           xpc_ems_free(handle);
       }
       if (xpc_init() == XPC_OK)          /* a PicoMEM is in the machine */
           xpc_mouse_enable(1);           /* USB mouse, read through INT 33h */
   }
   ```

3. **Build & Run** as usual. The package is compiled and linked automatically; your code can test `XPC_ENABLED`.

| You want | Functions | Needs |
|---|---|---|
| Memory beyond 640 KB | `xpc_ems_get_info`, `xpc_ems_alloc`, `xpc_ems_write`, `xpc_ems_read`, `xpc_ems_map`, `xpc_ems_page`, `xpc_ems_free` | Any LIM EMS driver. On a PicoMEM: enable EMS in its setup and add `DEVICE=PMEMM.EXE /n` to `CONFIG.SYS` (up to 4 MB) |
| Card information | `xpc_init`, `xpc_card`, `xpc_disk_status`, `xpc_usb_status`, `xpc_memory_type` | PicoMEM with its BIOS |
| USB mouse, keyboard, game pad | `xpc_usb_enable`, `xpc_mouse_enable`, `xpc_keyboard_enable`, `xpc_joystick_enable`, `xpc_joystick_read` | PicoMEM; `xpc_joystick_read` works with any gameport |
| Wi-Fi status | `xpc_wifi` | A Wi-Fi PicoMEM. For network traffic load `PM2000.COM` or `NE2000.COM` and use a packet driver TCP/IP library |
| Battery clock | `xpc_rtc_get`, `xpc_rtc_set` | A board with a clock |
| Swap floppy images | `xpc_floppy_list`, `xpc_floppy_select`, `xpc_floppy_mount` | PicoMEM with images in its `FLOPPY` folder |
| Anything else | `xpc_command`, `xpc_status`, `xpc_shared_read`, `xpc_shared_write` | PicoMEM; know the command before you send it |

The USB sticks and microSD card appear as drive letters through the card's `PMDFS.EXE` driver and are used with ordinary
file functions. Every card call returns an error code (`xpc_error_text` names it) instead of failing when there is no card,
so the same program runs on any PC. Free every EMS handle before your program ends. Use the functions from one task, and
not while another task reads or writes files.

Choosing the menu item again removes the library (the IDE asks first if you edited it). The card functions have been tested
against a simulation only, and the EMS functions in DOSBox: see the [MS-DOS guide](platforms/dos-pc.md#extended-pc-support).

### LVGL forms

An **LVGL form** is an application with windows-style widgets (buttons, check boxes, sliders, switches, bars, lists
and more) that you design visually. It is offered for the Macintosh, Amiga, Atari ST/STE, Archimedes A440, Risc PC and
MS-DOS. The 8-bit machines, the consoles and the 1 MB A3000 cannot hold LVGL.

1. **File > New**, choose the machine, then **LVGL form** (own screen) or the window edition
   (**LVGL form** in a GEM, Wimp, Workbench or Macintosh window).
2. Design the form in the **Widget designer**. Give a button an `OnClick` handler name.
3. Write the handler in your own C file in `src/`, for example `void OnGoClick(void) { ... }`. `form.c` is generated:
   do not edit it. `void form_ready(void)` runs once the widgets exist.
4. Press **Build & Run**.

On 1-bit screens (Macintosh Plus and SE, Atari monochrome monitor) the form is black on white with the mono theme, at
the screen's own resolution. Full-screen forms end with Esc (Cmd-Q on the Macintosh). The first build compiles LVGL
and takes several minutes; later builds reuse it. On an Amiga 500 with Kickstart 1.3 use the **Workbench window**
hardware: the full-screen form needs Kickstart 2.0.

#### Example applications

**File > New** also offers five ready-made applications on every LVGL platform, each named **LVGL example: ...**:

| Example | What it shows |
|---|---|
| Calculator | a button matrix and a display, whole numbers |
| Stopwatch | an LVGL timer, start/stop, three laps |
| Colour mixer | three sliders and a colour swatch |
| Task list | check boxes, a progress bar, a Clear button |
| Temperature converter | a slider and preset buttons |

![The five examples in GEM windows on an Atari ST](images/lvgl-examples.png)

The form opens in the designer; the logic is in `src/app.c` (on MS-DOS in `src/user_events.c`). The logic finds the
widgets by their **order in the form**: if you add or remove a control, keep the existing ones in the same order or
update the numbers in `form_ready`. They run in a window on the Macintosh, Amiga Workbench, GEM and Wimp, and full
screen on the Amiga 1200 and MS-DOS.

### MS-DOS Panels (multitasking window system)

A desktop for 8088 and NEC V20 PCs in which every program is a task with its own window.

**You need** Open Watcom (16-bit, `C:\WATCOM` or `WATCOM`) and the FreeRTOS kernel (`FREERTOS_KERNEL`, see
[platforms/dos](../platforms/dos/README.md)), and DOSBox-X or PCem to run it.

1. **File > New**, platform **MS-DOS Panels (FreeRTOS multitasking)**, hardware Hercules, CGA or **386 protected mode,
   VGA**. The Hercules build picks its display when it starts (see **Displays** below); the CGA build lays its games out
   for 200 lines. The 386 build is a 32-bit program: `DOS32A.EXE` from the build folder must stay beside `DWM.EXE`, it
   has all the PC's memory, and it has no Tracker or Tune Deck.

   For the 8088 profiles **Run > Processor** chooses 8088, V20 or 286 code. On an S3 card in 256 colours moved windows
   are copied by the card (`DWM /noaccel` turns that off).
2. Choose **Multitasking desktop** (Task Manager, Control Panel, Clock, Calculator, File Manager, RetroLink) or
   **Multitasking desktop with graphical games** (see below) or **Multitasking desktop with games
   and applications** (also Depot Shift, Cellar Chase, Twenty-One, Switchboard, a word processor and a spreadsheet) or **Multitasking desktop with LVGL applications** (Calculator,
   Stopwatch, Colour mixer, Task list, Temperature converter) or **Multitasking desktop with Tracker and Tune Deck**
   (see **Music** below).
3. Press **Build & Run**. The first build compiles LVGL and takes several minutes. The result is `build/DWM.EXE`.

**Use the desktop**

| To | Do |
|---|---|
| Open the Start menu | F10, or click **Start**; arrows and Enter choose |
| Switch windows | F6, or click the program's name in the menu bar |
| Minimise / close | F9 / Alt+F4, or the `_` and `x` buttons (the menu bar `x` for a full-screen window) |
| Move a window | drag its title bar |
| Resize a window | drag its left, right or bottom border or a lower corner; the pointer shows a double arrow there |
| Answer a prompt | click **OK**, **Cancel** or a button, or press Enter or Esc |
| End a program that hangs | Task Manager > select it > **End task** |
| Change clock, background, sound device | Control Panel; **Test sound** plays three notes |
| Use an application's menus | F2, or click the menu name (word processor, spreadsheet) |
| Return to DOS | Start > **Exit to DOS** |

**Music.** The template **Multitasking desktop with Tracker and Tune Deck** adds two windows.

1. The project's `assets/sound/` holds every bundled song. Open one in the **Sound** editor to change it, delete those
   you do not want, or add your own (32 at most). Press **Build & Run**: each song is written beside `DWM.EXE` as a
   `.CTS` file.
2. In Panels open **Control Panel** and check **Music card**. **BLASTER** (the default) uses the Sound Blaster of the
   `BLASTER` variable; otherwise choose the card and, if needed, its port, IRQ and DMA. The choice is saved in
   `DWM.CFG`.
3. Open **Tune Deck** from the Start menu. Click a song to select it and click again (or press Enter) to play. The
   buttons are previous, play, pause, stop, next and repeat; click the long bar to move in the song and the steps to
   set the volume.
4. Open **Tracker** to watch the pattern that plays: click a channel's name to mute it, `<` `>` buttons show more
   channels, the list button (or L) chooses a song.

The music goes on while you use other programs, and stops when both windows are closed.

![The Tracker window](images/dos-panels-tracker.png)
![The Tune Deck window](images/dos-panels-tune-deck.png)

At most seven programs run at once, fewer when memory is short (an expanded memory manager helps). On a 4.77 MHz 8088
the screen is redrawn slowly: the Task Manager's list takes several seconds to appear.

**Displays.** The desktop detects Hercules, CGA, EGA or VGA. To choose yourself, start `DWM /v:NAME` or put
`video=NAME` in `DWM.CFG`: `hercules`, `cga`, `olivetti` (M24/6300, 640 x 400), `t3100` (Toshiba T3100e), `ega`,
`vga`, `svga800` (800 x 600 on an SVGA card; falls back to VGA), `genius` (728 x 1008) or `wyse700` (1280 x 800).
Hercules, CGA, Olivetti, T3100e, Genius and Wyse are black and white (dithered); EGA, VGA and `svga800` show 16
colours; SVGA cards show 256 colours with `svga256` (detected) or `svga256-800`.

**Colours.** The desktop starts in a Windows 95 style on dark blue. In the Control Panel, **Colours** changes the scheme
and **Desktop** the background colour; [the design document](dos-multitasking.md#colour) lists the `DWM.CFG` keys and
the `PANELS.PAL` palette file.

A monochrome display adapter (MDA) has no graphics mode and cannot run the desktop.

**File Manager.** Lists the drives and folders of the PC. Double-click or Enter opens a folder, Backspace goes up.
**Copy** (Ctrl+C) remembers the selected file or folder, **Paste** (Ctrl+V) copies it into the folder shown, and
**Delete** (Del) removes it. Replacing and deleting ask first; Esc stops a long copy. F5 reads the folder again.

**Spreadsheet.** A grid you click in: type to fill a cell and press Enter, drag to select a range, drag a column border
to change its width. The buttons make a new sheet, open, save, copy, paste, clear and add up the selection. Files are the
same as those of the text spreadsheet (`SHEET.SHT` unless you name another).

**RetroLink.** Lets this IDE send files to the running PC over a serial (null modem) cable. Choose **COM1** or **COM2**
and the speed, press **Play**, and connect from the IDE's RetroLink window. Files arrive in the current folder; they are
not started automatically.

**Graphical games.** On an 8088 profile the games template puts 24 games in the project and lists six in `src/apps.cfg`:
Depot Shift, Cellar Chase, Twenty-One, Flip Fields, Lucky Reels and Starfall Guard. The other lines start with `#`. To
swap one in, remove its `#` and add one to another line: DOS memory holds about six games at once. A 386 protected mode
project lists all of them, and HCM as well (at most seven programs run at a time). Lantern Reach, Thistle Raid and
Ridgefall draw on the hardware themselves and cannot run in a window.

**Use a form as a program.** Make a DOS project with an LVGL form, then list its `src` folder in `apps.cfg` with the
kind `lvgl` (copy it under the desktop project's `src`, or give its full path). The window takes the size of the
widgets. Tab moves between widgets; the arrows and Enter work them.

**Add your own program.** The programs are listed in `src/apps.cfg`, one per line:
`id|Title|kind|folder|stack words|flags|icon` (flags `1` starts it with the desktop; the icon is optional and is a name from
`platforms/dos/desktop/icons/icons.txt`). A `gfx` or `text` folder is the source
folder of a DOS game project, so you edit the game's content there. Programs that write video memory or ports
themselves cannot run in a window; see [design and limits](dos-multitasking.md).

### Amiga Panels

The Panels desktop on an Amiga: Task Manager, Control Panel, Clock and Calculator. Games, File Manager, Tracker and
Tune Deck are not part of the Amiga edition yet.

**You need** WSL with [amiga-gcc](https://github.com/erique/amiga-gcc) in `~/amiga/opt`, and for running it WinUAE with
the Kickstart ROMs of your own Amiga Forever installation.

1. **File > New**, platform **Amiga Panels**, hardware **A500** (Kickstart 1.3, 1 MB) or **A1200** (Kickstart 3.1).
2. Choose **Desktop that boots from floppy**.
3. Optionally edit `assets/config/panels.cfg`, the settings the machine starts with: `clock12=1` for a 12 hour clock,
   `sound=0` for silence, `pattern=0`, `1` or `2` for the desktop background, `scheme=` for the colour scheme, and
   `video=lace` for twice the lines (it flickers on a monitor without a flicker fixer).
4. **Build & Run**. The build writes a bootable floppy to `build/` and WinUAE starts from it. The same `.adf` file can
   be written to a real floppy.

A stock A500 is slow: the desktop takes about a minute to appear from floppy, and windows redraw visibly.

### Split screen (C64 and C128)

A split screen cuts the VIC-II picture at a text row: for example a bitmap playfield on top and a text panel below. It is
offered for the C64 (PAL), the C64 Ultimate and the C128 in 40 columns.

1. *File > New Project*, choose the platform and hardware, then the template **Split screen (raster split)**. The project
   holds a sample picture, `assets/split/screen.cmsplit`, and the `splitscreen` C library in `src/`.
2. The **Split screen** editor opens the asset as the machine shows it. Drag the dashed line (or move **Split row**) to set
   the first text row of the lower part (1 to 24).
3. For each part choose the mode (**Text**, **Hires** or **Multicolor**), the border and the paper colour.
4. In a picture part draw with **Pen** or **Fill**; a right click picks the colour. A hi-res cell of 8 x 8 pixels holds two
   colours and a multicolour cell the paper and three more: a colour beyond that replaces the least used one, as on the
   machine. In a text part choose **Text**, click a cell and type; each character keeps the ink it was typed with. Both
   parts keep their pixels and text when you change the mode. Ctrl+Z and Ctrl+Y undo and redo.
5. **Save**, then build. The build writes `src/split_screen.h` from the asset. The preview of the text uses a PC font; the
   machine uses its own character set.

![The Split screen editor](images/commodore/split-screen-editor.png)

![The split screen program on a C64](images/commodore/split-screen.png)

In your own C program call `split_start(row, &top, &bottom)` once, change the line with `split_set_row` and end with
`split_stop` (see `splitscreen.h`). For drawing in the picture part from C there is the `c64gfx` library
(`platforms/c64/c64gfx`); RetroBASIC uses both through `SCREEN` and `SPLIT`, see
[RetroBASIC projects](#retrobasic-projects).

### Dual screen (C128D and C128DCR)

The C128D and C128DCR have two video chips: the VIC-II (40 columns, the composite or modulator output) and the VDC (80
columns, the RGBI output). The dual screen editions put the program on one screen and its manual on the other.

| Profile | Video memory | Templates |
|---|---|---|
| Commodore 128D, dual screen | 16 KB VDC | Spreadsheet, Word processor, and the graphics editions of Flip Fields, Twenty-one Table, Depot Shift, Breakwater Ledger, Touchline Cup, Vector Arena, Pong Duel, Kiln Circuit and Lucky Reels |
| Commodore 128DCR, dual screen | 64 KB VDC | the same |

* The spreadsheet and word processor run on the 80-column screen and the manual is on the 40-column screen.
* The games run on the 40-column screen and the manual is on the 80-column screen. The real-time games (Pong Duel,
  Kiln Circuit, Vector Arena) redraw the whole picture every step, as in their C64 editions, and flicker.

**Set up the two screens.** Connect the RGBI (TTL) output to an 80-column monitor and the composite or S-Video output to a
second monitor or TV (or use a monitor with both inputs and switch between them). Each program selects its own screen,
whatever the position of the **40/80 DISPLAY** key. In VICE, x128 has a window for each of the two video chips.

**REU and cartridge.** These editions need a RAM expansion (REU) of 16 MB, which holds the manual pages, the game tiles and
the spreadsheet or text copies; the cartridge image (`build/<name>.crt`, Magic Desk 128) fills it and starts the program.
*Build and run* starts VICE with the cartridge and the REU. Without a REU the program says so on both screens. On real
hardware, write the `.crt` to a cartridge or run it from an Ultimate II+ with the REU enabled.

**Keys.** F5 and F7 turn the manual pages. In the applications F1 saves the document to the current REU slot, F3 loads it
and F2 selects the next slot (up to 99 slots; the REU keeps them only while it has power). The dual screen spreadsheet has
a smaller sheet (12 columns by 18 rows) because the manual and REU code take memory.

![Spreadsheet on the 80-column screen and its manual on the 40-column screen](images/commodore/dual-spreadsheet.png)

![Depot Shift on the 40-column screen, its manual on the 80-column screen](images/commodore/dual-depot-shift.png)

**Edit the manual.** The pages are `assets/manual/manual.cmmanual`. The **Manual** editor lists the pages; the first line
of a page is its heading and a text longer than a screen continues on the next one. Choose 40 or 80 **Columns** to see each
screen exactly as the program lays it out, set the key line in **Footer**, then **Save** and build.

![The Manual editor](images/commodore/manual-editor.png)

**Bitmap manual pages (C128DCR).** A game made with the **C128DCR** profile draws its manual on the 80-column screen as
640 x 200 bitmap pages, using the DCR's 64 KB of video memory: the heading is twice as large and pages can carry
pictures. Three pages stay in video memory, so turning back to them is instant; a new page takes about a second. A line
`@picture name` in the manual shows the sprite `name` of `assets/sprites/manual_art.cmsprites` (its first frame, centred;
at most 640 x 160 pixels; palette index 0 is transparent and each 8 x 8 cell takes one colour), drawn in the **Sprites**
editor. Tick **Bitmap pages (C128DCR)** in the Manual editor to see the pages as they will look. The D profile, and a
machine with 16 KB, shows the text pages, without the pictures.

![A bitmap manual page on the 80-column screen](images/commodore/dual-bitmap-manual.png)

![The Touchline Cup manual](images/commodore/dual-manual-touchline.png)


## 5. Editing assets

### Widget designer

For applications and games with a supported form backend. Choose the target profile in the ribbon, then add widgets from the **Widgets** ribbon (buttons, labels,
text fields, lists, checkboxes and, on the platforms that have them, data and media controls) and drag them on the form.
Move, resize and align them (**Design** ribbon, grid and snap, rulers, Ctrl+D duplicates, Ctrl+Z undoes). The Inspector
sets properties and binds events to C handlers. The generator updates the platform's form sources and preserves editable handlers.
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
   Pick a tile from **Level tiles**, search by ID or name, or press **1–9** with the map focused. Click with **Alt**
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
### SID tracker player (sound project)

The template **SID tracker player** (Commodore 64, Commodore 128 native in 40 or 80 columns, Commodore 64 Ultimate) makes a music
project: a program that plays `assets/sound/song.cmsound` and shows it as a tracker while it plays. There is no game and no form,
so only the Code and Sound tabs appear.

1. *File > New Project*, pick the machine, software type *Desktop*, template **Music tutorial: SID tracker (sound project)**. A new
   project starts with *Neon Horizon*; under **Song the program plays** on the same page you can pick Grieg, Bach or one of the
   [original synthesizer songs](#original-synthesizer-songs) instead.
2. Open the Sound tab, edit or import a song, and save.
3. *Build and Run*. SPACE pauses, R restarts, + and - step through the order list, cursor left and right page through the voices,
   1 to 7 mute a voice and Q quits.

A C64 and a C128 play three voices on one SID; the Ultimate plays up to 24 on eight SIDs. The player has priority over the
screen, which may lag behind the sound. See the [sound tutorial](sound-tutorial.md).

![The tracker on a Commodore 128 in 80 columns](images/sid-tracker-c128-80.png)

### MOD tracker player (Amiga sound project)

The template **MOD tracker player** (Amiga 500 and Amiga 1200) makes a music project: a program that plays
`assets/sound/song.cmsound` as a ProTracker module through the four Paula channels and shows it on a 640 x 256 hires screen
(640 x 200 on NTSC), with the waveform and level of every channel. Only the Code and Sound tabs appear.

1. *File > New Project*, pick the Amiga 500 or 1200, software type *Desktop*, template **Music tutorial: MOD tracker (sound project)**.
   A new project starts with *Neon Horizon*; under **Song the program plays** you can pick Grieg, Bach or one of the
   [original synthesizer songs](#original-synthesizer-songs) instead.
   *Help > Amiga MOD tracker tutorial* walks through running and editing it
   ([guide](../tutorial/guides/amiga-mod-tracker.md), [sample project](../tutorial/samples/amiga-mod-tracker/)).
2. In the Sound tab edit notes, instruments (Paula samples: import WAV or raw data, loop, volume, finetune) and effects, and
   save. *Import* reads a `.mod` with its order, patterns, samples and effect commands unchanged (four channels at most).
3. *Build and Run* (amiga-gcc in WSL, WinUAE). SPACE pauses, R restarts, + and - step through the order list, 1 to 4 mute a
   channel, Q or ESC quits.

**Choosing a song on the Amiga.** Every build also writes the songs as ProTracker modules (`NEONHRZN.MOD`, `CHROMTID.MOD`
and so on, their samples made by ClassicStudio) into `build/songs/`. Press **S** in the tracker for the list and type the
letter or digit in front of a song. The tracker reads them from the drawer `songs` next to it or `DH1:songs`; a written
floppy takes as many as fit. They are ordinary four-channel modules, so other Amiga MOD players can open them too.

The player implements the ProTracker effects 0 to 7, 9 to D, F, and E0, E1, E2, E6, E9, EA to EE, timed by a CIA timer. The
editor's preview does not sound the E commands or tremolo; listen to those on the Amiga or in WinUAE. The music runs from the
interrupt, so the screen may lag behind it but never delays it.

![The MOD tracker on an Amiga 500](images/mod-tracker-amiga.png)

### DOS tracker player (MS-DOS sound project)

The template **DOS tracker player** (every DOS machine of the wizard) makes a music project: a program, `TRACKER.EXE`, that
plays `assets/sound/song.cmsound` on the PC's sound card and shows the pattern, the order position and the tracks as they
play. Only the Code, Sound and Charset tabs appear.

On a **Hercules** card the tracker uses the full 720 x 348 graphics page: eight tracks of pattern and, for every track of the
song, a level bar and the wave of the instrument it is playing (taller when louder, more cycles for a higher note; it is a
picture of the instrument, not a recording of the output).

On **VGA** it uses the 640 x 480 graphics mode in sixteen colours: eight tracks of pattern, with the note, instrument and
effect in their own colours, and the same level and wave panel for every track. On other adapters it uses an 80 x 25 text
screen (colour, or monochrome on MDA) with six tracks and a level meter per track. `/V:text` gives the text screen on a
Hercules or VGA card; `/V:herc` or `/V:vga` forces that graphics screen when the card is not recognised.

![The DOS tracker on a Hercules card](images/dos-tracker-hercules.png)

![The DOS tracker on VGA](images/dos-tracker-vga.png)

The letters and icons of both graphics screens are `assets/charsets/tracker.cmchars`: edit them in the Charset tab, save and
build again.

1. *File > New Project*, pick a DOS machine, software type *Desktop*, template **Music tutorial: DOS tracker (sound project)**. A new
   project starts with *Neon Horizon* over 12 tracks; under **Song the program plays** you can pick Grieg, Bach or one of the
   [original synthesizer songs](#original-synthesizer-songs) instead.
2. In the Sound tab edit or import a song and pick the sound card if you want to fix it; save.
3. *Build and Run* (Open Watcom; DOSBox-X to run it from the IDE). Without DOSBox-X the program is still built: copy
   `build/TRACKER.EXE` to the PC or emulator you use.

**How fast a PC it needs.** No math coprocessor: the player uses no floating point. A card that makes its own sound
(AdLib, OPL3) is cheap for the processor. A card that plays samples (Sound Blaster, GUS drivers that mix) makes the
processor mix every track, which needs far more. Measured in DOSBox with the 12 track *Neon Horizon* and the VGA screen:
OPL3 played at full speed at 3,500 cycles; a Sound Blaster 16 at 22 kHz stereo was slow and dropped out at 3,500 and
8,000 cycles and played cleanly at 12,000. DOSBox cycles only approximate a real processor.

Keys: SPACE pauses, R restarts, + and - step through the order list, 1 to 9, 0, [ and ] mute
tracks 1 to 12, cursor left and right show more tracks, C chooses the sound card, S chooses the song, Q or ESC quits.

**Choosing a song in DOS.** Every build writes the songs as `.CTS` files (`NEONHRZN.CTS`, `CHROMTID.CTS` and so on) into
`build/`, next to `TRACKER.EXE`. Press **S** for the list (arrows, Enter, Esc); the first entry is the project's own song.
`TRACKER /S:CHROMTID` starts with one. Copy the files you want along with the program; a written floppy or a PCem boot
floppy takes as many as fit.

![The DOS tracker playing Voltage Runner](images/apps/dos-tracker-songs.png)

Command line: `TRACKER [/C:card] [/A:port] [/I:irq] [/D:dma] [/R:rate] [/T:seconds] [/V:herc|vga|text] [/S:song]`; `TRACKER /?` lists the card names.
`/T` plays that long, writes `TRACKER.LOG` and quits. Without `/C` the program takes the card set in the song, else looks for
a Gravis UltraSound (only when `ULTRASND` is set), a Sound Blaster (`BLASTER`, else a probe), ES1371, Windows Sound System,
Game Blaster, OPL3, AdLib, Tandy, and last the PC speaker (digital on a 386 or better, else one voice of tones).

A card with fewer voices than the song plays the first tracks; `-` next to a track name marks one that is silent.

| `/C:` | Hardware | How it was checked |
|---|---|---|
| `sb16`, `sbprov2`, `sb2.0`, `sb` | Sound Blaster 16 / AWE, Pro, 2.0, 1.x | run and recorded in DOSBox 0.74 |
| `gus` | Gravis UltraSound | run and recorded in DOSBox 0.74 |
| `adlib`, `opl3` | AdLib (OPL2), OPL3 | run and recorded in DOSBox 0.74 |
| `cms` | Game Blaster / CMS | run and recorded in DOSBox 0.74 |
| `pssj` | Tandy / PCjr sound | run and recorded in DOSBox 0.74 |
| `dss` | Disney Sound Source | run and recorded in DOSBox 0.74 |
| `speaker`, `speaker-tone` | PC speaker, digital and tones | run and recorded in DOSBox 0.74 |
| `covox`, `covox-stereo` | LPT DAC (port of LPT1, or `/A:`) | **not run** |
| `wss`, `es1371` | Windows Sound System, Ensoniq ES1371 (PCI) | **not run** |
| `ps1`, `mmb`, `ssi2001` | IBM PS/1 PSG, Mindscape Music Board, SSI-2001 (SID) | **not run** |
| `mpu401` | General MIDI through an MPU-401 | **not run** |

No card has been checked on real hardware yet. A PicoMEM presents most of these cards after the matching `PMINIT` option;
give `/A:` when you choose a port the program does not expect (for example `/C:pssj /A:2C0` for `PMINIT /tdy`).

Drawing gives way to the music: when the machine only just keeps up, the wave panels stop updating.

Digital playback (Sound Blaster and the DACs) mixes on the CPU. A fast 386 or better is advisable; on a slow machine the song
drags, so lower the rate with `/R:11025` or use a card that makes the sound itself.

### Ridgefall (first person landscape shooter)

1. **File > New > Game**, choose **MS-DOS** and the profile **386 VGA**, then the template **Ridgefall**.
2. **Build and Run** compiles `RIDGE.EXE` and writes `build/MAP1.DAT` to `MAP4.DAT` from `assets/terrain/`.
3. Change the game in `assets/`: the Terrain editor opens its maps; the Sprites, Palette, Data and Charset editors its
   art, colours, rules and letters.

Controls, missions and measured frame rates are in the [game manual](games/types/shooter/first-person/ridgefall.md).

### Lantern Reach and Thistle Raid

1. **File > New > Game**, choose **MS-DOS** (profile **386 VGA** or **Hercules**), **Macintosh**, **Amiga** or **Atari ST** with a monochrome monitor, then the
   template **Lantern Reach** (wireframe space trading and combat) or **Thistle Raid** (diagonal bomber). The Hercules and
   Macintosh Plus/SE and Atari ST monochrome profiles give a native 1-bit edition.
2. **Build and Run**. Press Space on the title screen.
3. Change the game in `assets/`: the Data, Level, Mesh, Sprites, Config and Music editors open its files. The build
   exports them to C headers. Keep the table columns, row names and the action list.

Keys and rules: [Lantern Reach](games/types/simulation/space/lantern-reach.md),
[Thistle Raid](games/types/shooter/shoot-em-up/thistle-raid.md).

### Editing a landscape

The **Terrain** tab edits `.cmterrain` maps. It is shown for Ridgefall projects (MS-DOS).

![The Terrain editor with the Ridgeline map](images/terrain-editor.png)

1. Open a map from the Project pane (`assets/terrain/`), or type a name, choose a size and press **New**.
2. Shape it: pick **Raise**, **Lower**, **Flatten**, **Smooth** or **Roughen**, set radius and strength and drag on the
   map. The right mouse button picks up the height and material under the pointer and moves the camera there.
3. Water and rivers: move **Water level**, or choose **River** and drag from the source to the mouth.
4. Materials follow height and slope. To override them choose **Paint** and a material; **Auto materials** undoes all
   painting.
5. **Fractal** makes a new landscape (a new seed each press), **Erode**, **Terraces** and **Island** reshape it.
6. Set the light with **Light angle**, **Light height**, **Ambient** and **Ground noise**: the shading you see is what
   the game draws. The **View** box switches between materials, shaded relief and height.
7. Objects: choose **Place**, an object type and click (**Remove** takes objects away). A map needs one `start` and one
   `extraction`. The text below the tools lists what a player could not reach.
8. Look around: click the 3D view; `W`/`S` walk, `A`/`D` turn, `Q`/`E` step aside, `R`/`F` look up and down, `G`
   switches between walking and flying (`Space`/`C` rise and sink). It shows the terrain without the objects.
9. **Save** (or File > Save), then **Build and Run**. `Ctrl+Z` / `Ctrl+Y` undo and redo. `Ctrl` and the mouse wheel
   zoom. **Export C** writes `terrain_<name>.h` for your own programs.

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
count gives the song a track for every voice, the tooltip of the Voices text lists the SID addresses (`$D400`, `$D420`, ... up to `$D5A0` for eight)
and every mixer strip has a **SID** box to put a track on a chosen SID (Auto follows the budget). The preview plays all voices; the
SidPlayer export builds a `.prg` that drives all SIDs. On the device the SIDs must be mapped in the Ultimate menu (UltiSID address
editor: for 8 SIDs split the range on A7 and A8; see the [platform specification](platform-specs/c64-ultimate.md)); in VICE start with `-sidextra 7`
and `-sid2address 0xd420` and so on. A `.sid` file is written for up to two SIDs only. Game sound: when the song reserves effect voices
and has several tracks, **Game sound** export writes the multi-voice data and the SID count into the game; re-export and rebuild.

**Worked example: an 8-SID song (Commodore 64 Ultimate).** The full walk-through, with a ready project from *File > New Project* (template **Music tutorial: SID tracker**, for the Ultimate, a C128 in 80 columns or a C64; *Help > The Tuneful Eight* opens the CSDb page of a third-party 8-SID demo, which is not bundled), is the [sound tutorial](sound-tutorial.md). In short, to see all 24 voices at work without writing a song:
1. *File > New Project*, platform **Commodore 64 Ultimate**, template **Music tutorial: SID tracker (sound project)**. Double-click
   `assets/sound/song.cmsound` to open the Music designer.
2. In the *Voices* group set **SIDs** to **8** and tick **Reserve effect voices**. The tooltip of the Voices text now lists the eight
   addresses `$D400, $D420, $D480, $D4A0, $D500, $D520, $D580, $D5A0` and a budget of 18 music voices plus 6 effect voices.
3. In the *Preview* group choose *Example > Prelude No. 1 in C (BWV 846)* by J. S. Bach. The import arranges the MIDI tracks over the
   voices of the SID budget (up to 18 channels; the mixer shows one strip per channel and the **SID** box of each strip says
   which chip plays it). Press **Play** for the preview of all voices.
4. Save and *Build and Run*: the tracker plays the song. Run it on a
   Commodore 64 Ultimate with the eight SIDs mapped (see [the platform specification](platform-specs/c64-ultimate.md)), or in VICE
   with `-sidextra 7`. The mixer layout can be inspected without hardware; the sound itself needs the device or VICE.

Any other MIDI file or ProTracker module can be imported the same way (*Import* in the *File* group, or the bundled files in
`src/ClassicMacIde.Core/Sound/Examples/`). No eight-SID `.cmsound` is shipped as a binary: the song is built from the public-domain MIDI file, so it stays editable.

**Previewing a song.** While the whole song plays, the pattern grid follows the order list and shows the pattern that is playing; playing only the selected pattern stays on it.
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

**Examples.** *Example* in the *Preview* group lists the bundled songs: the nine
[original synthesizer songs](#original-synthesizer-songs), three ProTracker modules (CityXen) and five MIDI
files (Bach's C major prelude and Grieg's Hall of the Mountain King from the Mutopia Project, two CC0 pieces from OpenGameArt and *Neon Horizon*, an original CC0 piece written for ClassicStudio). A pick is imported onto the
voices of the selected chip exactly like **Import**; the licence is shown in the status line and recorded in
`MUSIC-EXAMPLES-LICENSES.md`.

##### Original synthesizer songs

Nine songs written for ClassicStudio in the style of 1980s and 1990s synthesizer music, and an arrangement of the
traditional *O Come, O Come, Emmanuel*. Each runs between two and three
and a half minutes, with an intro, a build-up, themes, a counter melody, a break, a climax and an ending that loops back
into the song.

| Song | Character | Short name |
|---|---|---|
| Chrome Tide | D minor, 100 BPM: slow and majestic, pads and a long-breathed theme | CHROMTID |
| Glass Orbit | E dorian, 125 BPM: a bright running sequencer with a skipping melody | GLASSORB |
| Arcade Nightline | G minor, 112 BPM: bouncy synth funk with a talking lead | ARCNIGHT |
| Solar Harbor | F major, 90 BPM: a warm anthem ballad that opens into a wide finale | SOLHARBR |
| Voltage Runner | F sharp minor, 150 BPM: a fast chip chase with blips and octave jumps | VOLTRUN |
| Midnight Circuit | C minor, 129 BPM: a night drive over a pumping bass | MIDCIRC |
| Aurora Gate | A major, 107 BPM: an optimistic call and answer | AURGATE |
| Copper Skyline | B minor, 94 BPM: a cinematic half-time march | COPSKY |
| Last Satellite | C sharp minor, 83 BPM: a weightless drift to a slow, big ending | LASTSAT |
| O Come, O Come, Emmanuel | D minor, 100 BPM: the traditional melody, from one lone voice to the full synth orchestra | EMMANUEL |

**Where to choose them.**
* A new project: *File > New Project*, pick a tracker template, then the song under **Song the program plays**.
* An existing sound project: open `assets/sound/song.cmsound`, pick the song under *Example*, save, *Build and Run*.
* On the running machine: key **S** in the Amiga and DOS trackers. The C64, C128 and Ultimate programs hold one song,
  the one in `assets/sound/song.cmsound` when they were built.

**Voices.** Each song is arranged separately for the machine; the smaller versions combine parts so that melody, bass and
rhythm stay.

| Machine | What plays |
|---|---|
| C64 Ultimate, 8 SIDs | up to 18 music voices, filter sweeps; six voices stay free for effects |
| 2 or 4 SIDs | 5 or 9 music voices; set **SIDs** in the *Voices* group first, then pick the song under *Example* |
| C64, C128 (one SID) | three voices: melody with counter melody in its rests, bass with drums, arpeggios and chords |
| Amiga | four Paula channels with samples made by ClassicStudio |
| MS-DOS | 12 tracks; a card with fewer voices plays the first ones (lead, bass, drums, arpeggio first) |

The songs are ordinary editable sound documents once opened or created; change any note, instrument or pattern.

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

![The Music designer for a DOS project (PC speaker, OPL cards)](images/music-designer-dos.png)

![The piano roll view of an Amiga project in the dark theme](images/music-designer-dark-piano-roll.png)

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

Set the compiler, run tools and any required media folders for your project. See
[Installing tools](installing-tools.md) for path precedence and [Platforms](#platforms)
for the settings used by each target.

- Type a folder or press **...** to browse. An empty row uses the environment variable or an auto-detected location.
- Green means the tool was found, red means the typed path is invalid, and grey means no tool was found.
  Blue indicates a Linux path that Windows cannot check.
- **Greaseweazle** and **XUM1541** each have a tab for the tool folder, drive and verification settings, and device
  detection. **Code assistance** and **Feedback** have their own tabs. Set an address on **Feedback** if you use
  [Feedback and crash reports](#feedback-and-crash-reports).
- **Help > Install tools** can install Basilisk II and Greaseweazle. Use the installer script's `xum1541` component
  for OpenCBM. [Installing tools](installing-tools.md)
- **PCem**, **PCem ROMs** and **DOS boot disk (PCem)** serve [PCem runs](platforms/dos-pc.md#run-in-pcem).
- Settings live in `%LOCALAPPDATA%\ClassicStudio\settings.json` per user.

![Tools > Options > Greaseweazle](images/apps/floppy-options.png)

Connect a serial adapter or create a virtual COM pair, then select **Refresh ports** in the Serial Terminal or
Serial Agent connection window. The Serial Terminal refreshes both the IDE and Basilisk dropdowns and keeps any
manually entered port. Greaseweazle has its own **Refresh ports** button in Options.

![COM port selection in ClassicStudio's Serial Terminal](images/apps/serial-port-selection.png)

### Save or write a compiled floppy

1. Build the project. Open **Home > Disk image** with the floppy icon and save the image for your target. Atari 8-bit gives a bootable 90 KB
   `.atr`, the ZX Spectrum a +3 `.dsk`, an MSX disk build a 720 KB or 360 KB `.dsk`, the VIC-20 a `.d64` and the Atari ST a 720 KB `.st` or `.msa` (see their [platform guides](platforms/)). For
   Macintosh or DOS, select a capacity that matches your drive. For Commodore, select D64, D71 or D81 and review
   the disk name and two-character ID.
2. To write a physical disk, set it up once with **Tools > Floppy Setup Wizard**: choose the interface, find its
   tool, detect the hardware, test the drive and choose **Finish**. The wizard also opens on your first write when no
   floppy tool is found. Change individual settings later in **Tools > Floppy Hardware**. Use **Detect** to
   check the connection. For Greaseweazle, use **Refresh ports** to list COM ports and set the drive type for the
   selected slot. Insert a disk and use **Check speed** to test the selected drive.
3. Open **Home > Write to floppy**. Check the image format, destination and verification setting. On a Commodore
   target, choose XUM1541 / ZoomFloppy or Greaseweazle. Enable **Format the 1541 disk first** when using XUM1541
   with a blank 1541 disk and OpenCBM's formatter.
4. Choose **Prepare only…** to save an image and display the commands without running them. To use the drive,
   insert a suitable disk and choose **Write floppy**. The XUM1541 check identifies the drive and reads the directory
   of a formatted Commodore disk before asking you to confirm the overwrite. Watch the track progress and output,
   then choose **Open log** for the saved result.

See the [floppy hardware guide](floppy-hardware.md) for disk formats and drive requirements.

### RetroLink: send, run and debug over serial

**Window > RetroLink** (Commodore 64 and MS-DOS projects) talks to a RetroLink agent running on the target or in its
emulator. It has only been tried with emulators; see the [RetroLink plan](retrolink-plan.md) for cables, and read its
warning about RS-232 and TTL levels before wiring a real machine.

![The RetroLink window](images/apps/retrolink-window.png)

1. Build the agent with `platforms/retrolink/build.ps1` and start it on the target ([how](../platforms/retrolink/README.md)).
2. Choose the link: **Wait for an emulator** (enter a port number, then point the emulator's serial port to
   `127.0.0.1` and that port), **Connect to host:port**, or **Serial (COM) port** with the speed the agent uses
   (C64: 2400; MS-DOS: 9600 unless you started it differently).
3. Press **Connect**. The window shows the machine and what its agent offers; other controls stay off.
4. **Send file...** copies a file to the target (C64: drive 8; MS-DOS: current directory, 8.3 name) and checks it.
   **Run** starts it where the agent can (MS-DOS).
5. Enter an address (`$C000`, or `B800:0000` on a PC) to **Read** or **Write** memory. On the C64, **Execute** calls
   code that ends in `RTS`; **Set breakpoint** stops it once and shows the registers; **Resume** continues.
6. Lines logged by the target appear in the large box; type at the bottom and press Enter to send console input.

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

## Amiga programs in a Workbench window

1. **File > New Project**, choose **Amiga**, the version **Workbench window** and the hardware **Amiga 500, Workbench
   window** or **Amiga 1200, Workbench window**.
2. Choose a game, or **Desktop > Word processor** or **Spreadsheet**, and finish the wizard.
3. **Build & Run**. The program opens as a window on the Workbench screen; use its menus (right mouse button) and close
   gadget. Controls, menus and what an ADF needs are in the
   [Amiga platform guide](platforms/amiga.md#workbench-window-editions).

### High resolution (640 x 512)

Choose the hardware **Amiga 1200, Workbench window, high resolution** in the same version for a window on an interlaced
640 x 512 screen with art drawn for it. To change the art of a game, open **Window > Editors > Sprites**, pick
`<game>_hires.cmsprites`, edit the 16 x 16 cells and **Build & Run**. See the
[Amiga guide](platforms/amiga.md#high-resolution-workbench-editions).

## Spreadsheet example

1. In **File > New Project**, choose a supported platform and hardware profile, then choose
   **Desktop > Spreadsheet** and finish the wizard.
2. The **Code** tab opens the platform frontend, for example `src/ss_mac.c` on Macintosh or `src/ss_dos.c` on DOS.
   Open `sheet.c` or `sheet.h` from **Project > Source Files** to browse the shared engine.
3. Select **Build & Run**. In the running spreadsheet, select a cell and enter text, a number or a formula.

See the [formula and file format reference](spreadsheet-formulas.md),
the [save and open procedure](platforms-and-examples.md#save-and-open-are-tested) and the [platform guides](#platforms)
for display limits and controls.

### Spreadsheet and word processor on the Commodore 128 in 80 columns

1. In **File > New Project** choose **C64 / C128**, then **Commodore 128 (native) - VDC 80-column text**, then
   **Desktop > Spreadsheet** or **Desktop > Word processor**. A dual screen D or DCR is not needed.
2. Connect the monitor to the RGBI (80 column) output and choose **Build & Run**. The program switches to the
   80 column screen by itself and runs at 2 MHz; the 40 column screen stays blank until you quit.
3. The word processor holds 2,600 characters here (6,000 on the C64). **F7** saves, **C=+O** opens; documents are
   sequential files on the current drive, and saving under an existing name replaces the file. In the spreadsheet,
   **/S** saves and **/L** loads.

![Word processor on a C128 in 80 columns](images/commodore/c128-wordprocessor-80.png)
![Spreadsheet on a C128 in 80 columns](images/commodore/c128-spreadsheet-80.png)

## Real-time game templates and their editors

### Play Mars Conquest

1. Choose **New Project → Game → Mars Conquest** and pick a supported hardware profile.
2. Save the workspace and click **Build & Run**. Press **Enter** to read the first briefing, then **Enter** to deploy. At the opening screen **1** to **6** pick one of the six missions; winning one leads to the next. Each briefing states its objective: defeat the outpost, destroy everything, hold out, gather ferrite, reach the eagle beacon or take the headquarters.
3. Use **B** to open construction, select an item and press **Enter**. Place buildings with **Space** on free rock next to the Castrum. Build a Solar Array, then a Fornax, and train a Fossor to start gathering ferrite.
4. Click or select units: the side panel changes with the selection. The Castrum lists the structures to build, a Fornax, Castra, Fabrica or Collegium lists its own units (a finished Fornax sends out a free Fossor), and units show **Move**, **Attack**, **Harvest** and **Stop**. With one unit selected the status line shows its health. The mouse works on the Macintosh, DOS, Amiga and Commodore editions (a 1351 mouse in port 1 on the Commodore).
5. Press **P** to save the battle and **O** to load it. The Hercules and Macintosh Plus, SE and Classic editions run full screen in the native 1-bit mode.
6. To change the campaign, paint the mission maps in **Level** (one `.cmlevel` per mission) and set objectives, goals and enemy behaviour in the `economy` and `ai` tables of **mars.cmdata**, then build again.
7. Open **Tests** and choose **Generate Tests** to replay the campaign endings on the host. [Mars Conquest manual](games/types/strategy/rts/mars-conquest.md)

### Editing a tech tree

1. Open **Tech tree** or double-click the project's **mars.cmtech** file. Select a node to see its cost, build time and mission availability.
2. Drag **Unlocks** from a prerequisite to the receiving node's **AND** or **OR** port. Use **Produces** to connect a unit to its factory or barracks.
3. Drag nodes to rearrange the diagram or choose **Auto-layout**. Use **Validate** to check for cycles, missing producers and unreachable entries, then **Save** and build.

### Assembling a unit

1. Open **Units** or double-click **mars.cmunit**. Select a blueprint and set its tile footprint and squad size.
2. Choose **Add layer**, pick a sprite from the artwork, and enter its X and Y offset. Use the preview frame slider to check how the layers line up.
3. Choose **Validate** and **Save**. Open a mission in **Level** and choose the unit in the object dialog. Set **side** to **0** for the Aurelian force or **1** for the Syndicate.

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

Choose **Desktop application > Word processor** on a supported profile. The workspace contains the
portable C core, a platform frontend, `wp_config.h` and an editable welcome document.
The app supports editing, selection, find and replace, word count, alignment and character styles.
A `.wps` document is text with style markers. The [platform guides](#platforms) list shortcuts,
capacity and the available UI. See the [save and open procedure](platforms-and-examples.md#save-and-open-are-tested)
for the template's self-test.

## The assistant

**Window > Assistant** opens a chat at the bottom of the window.

![The assistant pane with Codifractic](images/assistant.png)

1. Choose a **connection** in the drop-down and press **Settings...** to enter the model, the base URL and your API key once.
   * **Claude**: Anthropic API key; the model is `claude-sonnet-5-5` unless you type another.
   * **OpenAI (Codex)**: OpenAI API key; the model is `gpt-5.5` unless you type another.
   * **OpenAI-compatible**: any chat-completions service. For a model on your own PC (Ollama, LM Studio) use an address such as `http://127.0.0.1:11434/v1`, type the model name and leave the key empty. Online services need HTTPS and a key.
   Each connection remembers its own model and address. Keys are stored in the Windows Credential Manager, never in the settings file; **Forget the stored key** removes one.
2. Pick the **personality**: Helpful, Descriptive, Strict, Cooperative, Retro first (thinks in the limits of the target machine) and Concise. You can combine several; changing them starts a new chat.
3. Tick **Enable project tools** to let the assistant read the open project and propose edits. Every edit asks you first (Yes/No with the tool and its arguments), and the IDE reloads the project afterwards. Without it the assistant only gives text.
4. Type your question and press **Enter** (Shift+Enter adds a line). The answer streams in and is shown with headings, lists, tables, links and code blocks. **Stop** cancels; **New chat** clears the conversation.

Tick **Show Codifractic** to see the assistant's pet: a small robot that thinks while it waits, types while the answer streams, reads while a tool runs, cheers when it is done and looks worried when something fails. Its resting pose follows your first personality.

What you type, and what the tools read from the project, is sent to the connection you chose: use the local connection when the project must not leave the PC.

## Code assistance

The C editor (`.c` and `.h` files of your project) helps you write code. Completion, parameter help and IntelliCode run on
your PC; the AI helpers use the connection of the [assistant](#the-assistant). Everything is under
**Tools > Options > Code assistance**, where each part can be switched off.

### Completion and parameter help

* Start typing a name, or press **Ctrl+Space**, and a list opens. Press **Enter** or **Tab** to accept, **Esc** to close.
  The list mixes: the functions, macros, types, enum constants and globals of your project (read from `src/`, refreshed
  in the background when you save; build folders are skipped), the libraries that belong to your platform (for example
  `gw_*` window calls and `retro_gfx_*` on a Commodore 64 project, `WaitNextEvent` on a Macintosh one, `OpenLibrary` on an
  Amiga one), the names the Designer generated for your form, snippets (`for`, `gameloop`, `gwmain`, `eventloop` ...) and
  C keywords.
* After `.` or `->` the list shows the members of the struct the variable has, including your own structs.
* After `#include <` or `#include "` it lists the headers of your platform and of your project. Entries that need a header
  you have not included say so.
* Type the opening parenthesis (or press **Ctrl+Shift+Space**) to see the **parameter tooltip**; the parameter you are on
  is bold. Hold the mouse over a name for its signature and description. **F1** shows the same in the status bar.
* A snippet expands in place; the first placeholder is selected so you can type over it.

### IntelliCode ranking

When **IntelliCode** is on, the editor remembers which suggestion you accepted in which situation (for example as the second
argument of a call, or after `return`) and lists those first next time. Suggestions of the platform you build for rank above
unrelated ones, and libraries you already include rank above those you do not. The statistics are one small file per
project in the `code-assist` folder next to your settings; they contain names and counters, never source text, and are
never sent anywhere. **Reset statistics** in the options dialog deletes them.

### AI code helpers

Select some code (or just put the caret in a function) and open the editor's right-click menu, **AI code helpers**, or press
**Ctrl+.** for the same menu at the caret:

| Action | What you get |
| --- | --- |
| **Explain** | A short explanation, including what is specific to your platform. Advice only. |
| **Fix** | A proposed fix for a bug in the selection. |
| **Fix build error here** | A fix for the build error listed for this line (also: right-click an entry in the Problems list and choose **Fix with AI...**). |
| **Refactor / improve** | A clearer, smaller version with the same behaviour. |
| **Generate code from comment** | Select a `//` or `/* */` comment; the code that implements it is proposed. |
| **Add documentation comments** | The function with comments added. |
| **Review** | Findings about correctness, overruns, integer width, memory and speed on your target. |
| **Optimize for this platform** | A version tuned to the machine's limits, with a comment on what each change buys. |

The result opens in a window. Changes are shown as a **diff**; each change has a check box, and **Apply selected changes**
puts them into the editor as one step that **Ctrl+Z** undoes. **Reject** (or closing the window) changes nothing. The window
also shows exactly what was sent. The editor never changes your file without that approval, and refuses to apply a result
if the code changed while the model was working.

**Inline suggestions** are off by default. Tick **AI inline suggestions** in the options (or press **Alt+\** for one
suggestion) and, after a pause in typing, grey ghost text may appear at the end of the line: **Tab** accepts it, **Esc** or any
typing dismisses it. **Esc** also cancels a running request; the status bar says when the AI is busy.

What may leave your PC: nothing, until you start an action or turn inline suggestions on. Then the request holds the code
you chose plus, depending on **What the AI helpers may send**, the code around it and the signatures of the functions it
uses, never more than **Largest request** characters. Keys, tokens, passwords, private-key blocks and your profile folder are
removed first, and files such as `.env` or `*.pem` are never read. With a local connection (Ollama, LM Studio) it stays on
your network. **AI code helpers** unticked turns every one of these off.

| Key | Action |
| --- | --- |
| Ctrl+Space | Completion list |
| Ctrl+Shift+Space | Parameter tooltip |
| Ctrl+. | Code actions menu at the caret |
| Alt+\ | Ask for an inline AI suggestion |
| Tab / Esc | Accept / dismiss a suggestion; Esc also cancels a running request |
| F1 | Reference of the name at the caret |

## Feedback and crash reports

**Help > Send feedback...** opens a form: category (Tip, Suggestion, RFC, Bug, Question), urgency with 1 to 5 stars, a title, a description and an optional name. Two boxes add facts only when you tick them: **system information** (version, Windows, runtime, platform of the open project) and the **last lines of the build output**. The **preview** shows exactly what would be sent and you can edit it. Keys, your user name, your computer name and your profile folder are removed from the report automatically.

Nothing is sent by ClassicStudio itself. The buttons are:

* **Open in mail program**: opens a mail to the feedback address in your mail program; you press Send there. Available only when an address is set.
* **Copy report** and **Save to file...**: always available.

The address is set in **Tools > Options > Feedback** (or `FeedbackEmail` in `settings.json`). It is empty by default; the window then says that no feedback address is configured and offers copying and saving only.

If ClassicStudio hits an unexpected error it opens a **crash dialog** instead of failing silently: it names the error, lets you describe what you were doing, shows the scrubbed report in an editable box and offers the same three buttons. After an error in the window you can keep working, but save your project first; after an error that cannot be recovered the IDE closes when you close the dialog.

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
