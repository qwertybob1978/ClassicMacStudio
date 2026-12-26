# Acorn Archimedes, Risc PC and A7000

ClassicStudio builds C programs for Acorn's ARM computers running RISC OS: desktop applications that are Wimp tasks,
full-screen text programs and the portable games. Two platforms share one runtime:

| Platform | Profiles | Calling standard | Emulator |
|---|---|---|---|
| Acorn Archimedes | A3000 (ARM2, 1 MB), A440/1 (ARM3, 4 MB) | 26-bit (APCS-26) | ArcEm |
| Acorn Risc PC and A7000 | Risc PC 600 (ARM610), StrongARM, A7000 (ARM7500) | 32-bit (APCS-32) | RPCEmu |

A program built for one platform does not run on the other: create the project for the machine you target.

## What has been seen running

With ArcEm 1.50 and the ArcLibre 0.10.0 ROM (a free RISC OS 3.11 compatible ROM, not Acorn's own RISC OS 3.1), set up
as an ARM2 with 2 or 4 MB: the text program, the Wimp program, and the graphical Depot Shift (keyboard input played),
Cellar Chase, Sunset Circuit, Orbit Pinball, HCM, Vector Arena and the text edition of Watershed Councils.

With RPCEmu 0.9.5 and RISC OS 5.30 (RISC OS Open), set up as a Risc PC 610: the text program, the Wimp program, the
spreadsheet, the word processor and graphical Depot Shift.

Every template builds for both calling standards. The other games, the Wimp menu and mouse clicks, keyboard input in the
desktop applications, loading and saving files, sound, the ARM3, StrongARM and A7000 profiles, a 1 MB machine, Acorn's
RISC OS 3.1, physical disc writing and real hardware have **not** been tried.

## Install the tools

1. **Compiler.** The GCCSDK APCS-26 compiler (gcc 3.4.6 and drlink) inside WSL. The [tool installer](../installing-tools.md)
   component `riscos-gcc` builds it from a pinned commit of
   [gcc-apcs26](https://github.com/acorn-playground/gcc-apcs26) (its `build.sh` checks the source checksums), or build it
   yourself and set **Tools > Options > Tool directories > GCCSDK APCS-26 compiler** (`RISCOS_GCC`) to the install prefix, the folder
   with `bin/gcc` and `bin/drlink`. The default is `~/riscos-apcs26`. The same compiler builds 26-bit and 32-bit
   programs; no Acorn library is linked.
2. **ArcEm** (Archimedes): the [tool installer](../installing-tools.md) component `arcem`, or set `ARCEM` to
   `ArcEm.exe`.
3. **Archimedes ROM**: download the 2 MB ROM of [ArcLibre](https://github.com/acorn-playground/arclibre/releases) and
   check it against its `SHA256SUMS`, or use the image of a RISC OS 3 ROM you own. Set **Archimedes ROM image**
   (`ARCHIMEDES_ROM`) to its folder. ClassicStudio never downloads or copies ROMs into projects.
4. **RPCEmu** (Risc PC): the installer component `rpcemu`, or set `RPCEMU`. Then install RISC OS 5 from
   [RISC OS Open](https://www.riscosopen.org/content/downloads/riscpc):
   - copy the ROM image `riscos` from the IOMD soft-load archive into RPCEmu's `roms` folder;
   - unpack HardDisc4 into RPCEmu's `hostfs` folder so that `hostfs/!Boot` exists. Use a tool that keeps RISC OS
     file types (HostFS names them with a `,xxx` suffix).

## Make, run and export a program

1. **File > New**, choose the Acorn platform, a machine and a template: **Hello, Wimp**, **Text screen program**,
   **Spreadsheet**, **Word processor** or a game (text or graphics).
2. **Build & Run**. The build writes to `build/`:
   - `!Name/` - the application folder (`!Run` and `!RunImage`; the `,xxx` suffix carries the RISC OS file type);
   - `name.adf` - an 800 KB ADFS D disc with that application and a `!Boot` file that starts it;
   - `RunImage` - the linked program.
3. **ArcEm** starts from the disc image; settings for the run are written to `build/arcem`. **RPCEmu** gets the
   application copied into `hostfs`, a boot task `!Boot/Choices/Boot/Tasks/ZCStudio` that starts it, and `cmos.ram`
   is set to start from HostFS.
4. **Home > Disk image** saves the `.adf`. **Home > Write to floppy** writes it with a Greaseweazle
   (`acorn.adfs.800`) to a double-density disc for an Archimedes or Risc PC drive.

## Programming

- The C library is in the project (`riscos_libc.c`, `stdio.h`, ...): files, `printf`, strings and a simple
  allocator. There is no floating point library.
- `riscos.h` has the system calls, `riscos_wimp.h` a small Window Manager toolkit (window, icon bar icon, menu, redraw)
  and `riscos_console.h` an 80 x 25 text window used by the spreadsheet and word processor.
- Games draw on a 320 x 256 screen in 256 colours through `retro_gfx.h`, with 16 logical colours mapped to the nearest
  colours of the VIDC default palette. Keys: cursor keys or WASD, Space, Escape to quit. The mouse buttons act as Space
  and E; there is no pointer control in the games.
- File names in the program written like `name.ext` become `name/ext` on RISC OS; ADFS names have at most ten characters.

## High-resolution games (Risc PC)

The hardware **Risc PC, high resolution (640 x 480)** (a StrongARM profile) offers the games that have native colour art,
and Vector Arena, Crypt Delve and Pong Duel (lines and text). They run full screen in mode 28, 640 x 480 in 256 colours:
a 32 x 24 grid of 16 x 16 cells (512 x 384, centred), with art drawn for that size and a smoothed 16 x 16 font. The art
is in `assets/sprites/<game>_hires.cmsprites`; edit it in the Sprites editor and build again. The programs ask for a
1.5 MB application slot. Under **Desktop** the same profile offers the Wimp editions of the applications, which follow
the desktop's own mode. HCM, Lantern Reach, Thistle Raid and Mars Conquest have no high-resolution edition.

Every game was built and started in RPCEmu with RISC OS 5.30 (emulating a Risc PC 610) with a few key presses; all 23
drew their screen and reacted, and the two Wimp applications and the LVGL form ran. None was played through and sound was
not checked.

![Depot Shift in 640 x 480 on the Risc PC](../images/games/depot-riscpc-hires.png)

## High-resolution games (Archimedes with VGA monitor)

The **Archimedes A440/1 with VGA monitor (640 x 480)** hardware offers the same games in mode 28, built for the ARM3 in
the 26-bit standard, with the same editable art. It needs a VGA or multisync monitor; **Build & Run** tells ArcEm so
(*Configure MonitorType 3*) and starts it with 4 MB. All 23 games were built and started in ArcEm 1.50 with the ArcLibre
ROM with a few key presses; all drew their screen and reacted. None was played through; sound, real hardware and Acorn's
own RISC OS were not tried.

![Cellar Chase at 640 x 480 on the Archimedes](../images/games/cellar-chase-archimedes-hires.png)

## Wimp desktop editions

Every portable game, the word processor and the spreadsheet also come as Wimp applications: in the New Project wizard
pick the entry ending in **(Wimp window)** or **(Wimp desktop)**. Each puts an icon on the icon bar (click: open the
window; Menu button on the icon or the window: the menu, with Quit at the end) and polls the Window Manager politely.

- **Games:** Select in the window is Space, Adjust is E. Closing the window pauses the game on the icon bar.
- **Word processor and spreadsheet:** menus, mouse selection, a scroll bar. Open and Save ask for a file name in a panel
  inside the window; a file dragged from a Filer window onto the program's window is loaded.
- The existing full-screen games and the text-window applications stay as they were.
- On a 16-colour desktop (the Archimedes' usual one) game pictures are reduced to the desktop's colours and came out
  mostly grey; on a desktop with 256 colours or more (Risc PC) they show in colour.

![The word processor as a Wimp application, Risc PC](../images/apps/word-processor-riscos-wimp.png)
![The spreadsheet, Risc PC](../images/apps/spreadsheet-riscos-wimp.png)
![Depot Shift in a Wimp window, Risc PC](../images/games/depot-shift-riscos-wimp.png)
![The word processor on the Archimedes](../images/apps/word-processor-archimedes-wimp.png)

Checked: every `(Wimp ...)` template builds for both calling standards. In RPCEmu (RISC OS 5.30, Risc PC 610): the word
processor (icon bar icon, menu and submenu, Save as, close and reopen), the spreadsheet, Pong Duel (both editions) and
Depot Shift. In ArcEm (ArcLibre 0.10.0, ARM2, 2 MB): the word processor and Depot Shift. Typing in the documents,
mouse selection, drag and drop, scrolling, playing the games with keys or mouse and sound have **not** been tried.

## Editors

A game project offers the editors of its genre: Sprites and Tiles (16 logical colours), Level, Map, Data, Flow, Entities,
Animation, Mesh, Rules, Scene, Track and Tests, and the Music designer for the game sound (two tone voices; its preview
is the generic synth, not a model of the VIDC sound). There is no Palette editor (the game colours are fixed), character
set editor or form designer. Desktop and text programs open in the code editor.

## Per-program status

| Program | Acorn edition |
|---|---|
| Portable games, text and graphics | Yes, on both platforms (the list above says which have been seen running) |
| Mars Conquest | No: it has no Acorn art and map edition yet |
| Spreadsheet | Yes, a Wimp task with a text window; numbers have two decimals (no floating point unit) |
| Word processor | Yes, the WordStar-style editor in a Wimp text window |
| MOD/SID/DOS tracker sound projects, widget forms | No |

## Not done

The serial link (RetroLink, remote debug and transfer) has no RISC OS agent, although these machines have a serial port.
Hard disc images and `!Name` archives for download are not made. Sound is limited to the game tunes and effects.

## LVGL forms

Templates **LVGL form** (320 x 256, whole screen) and its Wimp window edition, on the A440, Risc PC and A7000 profiles.
The A3000's 1 MB is not enough. The application asks for a 1536 KB slot. Full screen ends with Esc. Both editions were run
in ArcEm (A440) and RPCEmu (Risc PC); mouse and keyboard input have not been tried there.

![LVGL form in a window on the Archimedes](../images/lvgl-archimedes-wimp.png)
