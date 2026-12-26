# MS-DOS and PC

The MS-DOS target builds 16-bit programs with Open Watcom. DOSBox-X is the direct run path. PCem is useful
when you need a specific PC, graphics adapter or guest installation.

## Install the toolchain and emulator

Start with [Installing tools](../installing-tools.md) for the shared installer and tool-directory lookup.
See [ROMs, system disks and licensed media](../roms-and-media.md#ms-dos-and-pc-hardware-profiles) for the media this target uses.

- Install [Open Watcom 2](https://github.com/open-watcom/open-watcom-v2/releases) and set `WATCOM` to the directory
  containing `owsetenv.bat`. The IDE also checks `C:\WATCOM`.
- Install [DOSBox-X](https://github.com/joncampbell123/dosbox-x/releases) and set `DOSBOX_X` to `dosbox-x.exe`, or
  use `.local-tools/dosbox-x` or the standard Program Files location.
- For PC hardware profiles, install [PCem](https://pcem-emulator.github.io/downloads.html) v17. See
  [Run in PCem](#run-in-pcem) for the ROMs and the DOS boot disk it needs.
- Projects that use the FreeRTOS/LVGL runtime also need the [FreeRTOS kernel](https://github.com/FreeRTOS/FreeRTOS-Kernel).
  Set `FREERTOS_KERNEL` to the source directory that contains `tasks.c`. For native preview, install MinGW GCC
  through [MSYS2](https://www.msys2.org/) and set `CMS_GCC` to its `gcc.exe`.

## Hardware profiles and templates

Choose the PC and display adapter in the wizard. The profile controls the designer canvas and which
templates have a buildable display backend. The 8088 profiles describe a 640 KB machine. Budget
conventional memory for the program, its assets and the guest drivers. Hercules builds are standard for a NEC V20 with
an 8087; see [processor and math coprocessor](../userManual.md#processor-and-math-coprocessor-dos) to build for a plain 8088. The 386 VGA profile can run the
VGA games and spreadsheet with the implemented DOS build path. A general protected-mode form runtime
is listed as planned.

| Display | Resolution used by the target | Project use |
|---|---|---|
| Hercules | 720 × 348 monochrome | LVGL forms and graphical games |
| CGA high resolution | 640 × 200, two colours | LVGL forms and graphical games |
| CGA low resolution | 320 × 200, four colours in the selected palette | Graphical games |
| VGA | 320 × 200, 256 colours for graphical games | Graphical games |
| VGA spreadsheet | 640 × 480, 16 colours | Spreadsheet |
| PC text | 80 columns | Text-mode word processor |

The **Blank screen** and **Hello, DOS** templates start an LVGL form. The **Word processor** template uses
the same runtime on Hercules and high-resolution CGA. For a build on other adapters, choose **Word processor
(text mode)**. It uses display attributes to show styles, holds 20,000 characters and supports the mouse and F10 menus.
The LVGL document capacity defaults to 6,000 characters. The VGA spreadsheet has 26 × 100 cells and a clickable
toolbar. F2 edits, F5 goes to a cell and F9 opens the chart. The target's generated config controls the application limits.
The wizard opens the spreadsheet in Code at `src/ss_dos.c`. Projects from older releases can open and build from
`generated/`. Build & Run writes `build/FRTOSGUI.EXE` and uses DOSBox-X when available.

Graphical games include Depot Shift, HCM, Vector Arena, Sunset Circuit, Orbit Pinball and Metro Planner.
The HCM art uses the VGA palette. Text and Switchboard editions follow the wizard's profile filter.
The games use the PC speaker for the portable sound layer. The Music designer also exposes DOS audio profiles
such as OPL. Game input uses the keyboard and can use the mouse through INT 33h.

See the [captured game runs](../overview-parts/dos-vga.md) and the [game manuals and screenshots](../games-overview.md).

## VGA 640 x 480 games

Choose the hardware **DOS — 80386 / VGA 640 × 480, 16 colours, high-resolution games**. The graphical games use VGA
mode 12h: a 512 x 384 field of 16 x 16 pixel cells in the middle of the screen, with colour art drawn at that size
(`<game>_hires.cmsprites`, edited in **Window > Editors > Sprites**). Offered are the games that have this art, the
line and text games (Vector Arena, Crypt Delve, Pong Duel), the VGA spreadsheet and the 80 column word processor.
Mars Conquest, HCM, Lantern Reach, Thistle Raid and Ridgefall have no edition for it. The program needs about 350 KB
of free memory. The keyboard, the mouse and the PC speaker sound work as in the 320 x 200 edition. All games were
built with Open Watcom and started in DOSBox 0.74 for one screenshot each; they were not played there or on PCem.

![Metro Planner at 640 x 480](../images/games/metro-dos-vga-hires.png)

## Build and run

1. Open a DOS project, select a profile and use **Tools > Options** to check Open Watcom and your emulator paths.
2. Select **Build & Run**. The DOS build script compiles the chosen runtime or game backend and puts the output
   in the workspace's build area. Check **Output** for the selected mode and build command.
3. Choose the emulator in the **Run** menu: **DOSBox-X** (the default) or **PCem**. The choice is remembered.

Use the guest's keyboard even on a machine without a mouse. The VGA spreadsheet passed its restart self-test
in DOSBox-X. Both text and Hercules word processors passed the live self-test. See the
[shared save and open procedure](../platforms-and-examples.md#save-and-open-are-tested).

![Spreadsheet on MS-DOS VGA](../images/apps/spreadsheet-dos-vga.png)
![Word processor on MS-DOS (Hercules)](../images/apps/word-processor-dos-hercules.png)

## Run in PCem

PCem emulates the machine, BIOS and graphics card, so it needs files that ClassicStudio does not ship:

1. **PCem.** Set **Tools > Options > PCem** to the folder with `PCem.exe`, or set `PCEM` to the executable. Without a
   setting the IDE looks in `.local-tools/pcem`, `Program Files\PCem` and a `PCem` folder in the root of each fixed drive.
2. **ROMs you are licensed to use**, in PCem's `roms` folder (or set **PCem ROMs** / `PCEM_ROMS`).
3. **A bootable DOS floppy image you own**: MS-DOS or PC DOS 3.3 to 6.x, FreeDOS or SvarDOS. Set **Tools > Options >
   DOS boot disk (PCem)** to its folder, or `CLASSICSTUDIO_DOS_BOOT` to the folder or image. `BOOT.IMG` is taken
   first, otherwise MS-DOS 6 is preferred over FreeDOS and PC DOS. Without a setting the IDE looks in
   `.local-tools/dos-boot` and in the `images` folder of the PCem install (one level of subfolders).

Then select **Run > PCem** and **Build & Run**. The IDE builds the program, writes a boot floppy with the DOS system
files of your disk, the program and an `AUTOEXEC.BAT` that starts it (`build/pcem/boot.img`), writes a machine
configuration next to it and starts PCem. An XT takes about a minute to test its memory and boot from floppy.

| Profile | Machine (first one with ROMs) | RAM | Floppy |
|---|---|---|---|
| Hercules (V20 build, the standard) | AMI 286 clone, 8 MHz, with a 287 | 2 MB | 1.44 MB |
| 8088 CGA and other 8-bit ISA cards, and 8088 Hercules builds | IBM XT, generic XT, DTK XT | 640 KB | 720 KB, two drives |
| 80386 VGA, ISA VGA and SVGA cards | AMI 386DX, AMI 486, then a PCI board | 8 MB or more | 1.44 MB |
| VLB and PCI cards | Shuttle HOT-557 (430VX), SiS 496 | 64 MB | 1.44 MB |

The graphics card is the one of the profile; its video BIOS must be among your ROMs. A missing ROM or boot disk is
named in **Output**. The sound card of the project's Sound tab is put in the machine. A `pcem.cfg` in the project folder
replaces the generated machine; PCem then uses the disks listed in that file.

**Your PCem install is not changed.** PCem writes its settings, CMOS contents and BIOS flash files next to itself and
into its ROM folder, so the IDE runs a copy of the program from `%LOCALAPPDATA%\ClassicStudio\pcem-home` that reads the
ROMs from your install. Your PCem configurations are not listed there. Close PCem before the next run: it keeps the
boot floppy open.

## Portable LVGL and FreeRTOS workflow

The DOS form runtime lives in [platforms/dos/runtime](../../platforms/dos/runtime/). It uses the FreeRTOS
kernel and the vendored LVGL 8.3 tree. Create the screen, place widgets in Designer and bind their
events in the Inspector. Keep callbacks in the user event source. Regeneration writes the form source from the
designer model. **Native preview** uses MinGW on Windows for faster iteration, then Build & Run exercises the
Open Watcom executable. Timing, driver behaviour and display memory should be checked in the selected DOS environment.

The [Amiga](amiga.md#desktop-templates) and [Macintosh](macintosh.md#lvgl-on-the-classic-macintosh)
LVGL templates share the widget and form generation code with different runtimes.

## Extended PC support

**Run > Extended PC support (PicoMEM, EMS)** adds the `xpc.h` API to a DOS project; the
[user manual](../userManual.md#extended-pc-support-picomem-and-ems) has the steps and the function groups.

For a PicoMEM machine: enable EMS in the card's BIOS setup, copy `PMEMM.EXE` from the card project's `drivers` folder and
add `DEVICE=PMEMM.EXE /n` to `CONFIG.SYS`. Load `PMMOUSE.EXE` for a USB mouse, `PM2000.COM 0x60` for networking and
`PMDFS.EXE` for the microSD and USB drives. Those drivers are not shipped with the IDE.

Test status:

| Part | Checked | Not checked |
|---|---|---|
| EMS | DOSBox 0.74-3 with its EMS driver: 256 pages (4 MB) allocated, written and verified, and a 100,000-byte buffer round trip | PMEMM on a real PicoMEM, EMM386, PCem |
| Card absent | DOSBox: the card calls report no card | Other PC BIOSes |
| Card present | A host simulation of the port protocol and BIOS functions taken from the firmware sources | Everything on real hardware: detection, commands, status text, Wi-Fi, clock, floppy swapping |

To check a machine, build `tests/dos-extended/xpc_dos_check.c` with the library (the command is at the top of the file),
run it and read `XPC.TXT`.

## Mouse in DOS programs

DOS programs built with the IDE (the FreeRTOS/LVGL form applications and the portable games) read the mouse through the
standard **INT 33h** interface exposed by the guest driver. A pointer arrow is drawn while a mouse is present, and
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

**PCem** runs a real machine, so the guest needs a driver. Supply one and the generated boot floppy holds it and loads it
before your program, with a serial mouse in the machine. For a guest of your own (a `pcem.cfg` in the project), Run also
prepares `build/pcem-mouse/`: the driver file, `mouse.img` (a 1.44 MB floppy with the driver) and `AUTOEXEC.ADD` (the
line `B:\MOUSE.EXE` to add to the guest's `AUTOEXEC.BAT`; change the drive letter if you mount the floppy elsewhere).

**Supplying a driver.** Put `MOUSE.COM` or `MOUSE.EXE` (or `MOUSE.SYS`, PCem only, loaded with a `DEVICE=` line in
`CONFIG.SYS`) in a folder and set it in **Tools > Options > DOS mouse driver**, or set `CLASSICSTUDIO_DOS_MOUSE`. The
folder `.local-tools/dos-mouse` is also checked. The driver is **never shipped, committed or put in an installer**.
CuteMouse/CTMouse is one compatible GPL driver.

## DOS mouse implementation

`platforms/dos/runtime/dos_mouse.h` is one header, original code written from the public INT 33h documentation, with two
parts. The **pure logic** (compiled with `-DDOSMOUSE_NO_HW` it has no DOS calls) holds the `DosMouse` state,
`dosmouse_native_x` (the driver doubles x in 320-pixel modes), `dosmouse_text_cell` (80/40 columns: 8/16 virtual pixels
per cell), `dosmouse_logical` with a `DosMouseMap` (origin and num/den scale from native pixels to the 256 x 192 game
frame, per display mode), `dosmouse_hit`, `dosmouse_edges`, hotspots (`dosmouse_find_hotspot`), the per-mode table
`dosmouse_modes` (virtual versus native size for text, CGA, EGA, VGA, Hercules) with `dosmouse_to_native`,
`dosmouse_scale`, `dosmouse_integrate`/`dosmouse_follow` (motion counters, with the absolute position as the fallback) and
`dosmouse_cal_map` (two-corner calibration). The **hardware part** wraps the calls: `dosmouse_reset` (vector check, AX=0),
show/hide (1, 2), `dosmouse_poll` (3, with press and release edges), set position (4), range (7, 8), motion counters (0Bh),
mickey ratio (0Fh), text cursor (0Ah). Without a driver `dosmouse_reset` returns 0 and `present` stays 0; every call is then
a no-op.

Users of the module: `retro_gfx_dos.c` (pointer arrow with save-under drawn in the frame, `retro_gfx_mouse()`,
`retro_gfx_mouse_hotspots()` with `RETRO_GFX_HOT`, click to key mapping in `retro_gfx_poll_key()`, emulator-only F9 Hercules
calibration stored in `MOUSE.CAL`), `retro_game_dos.c` (XOR pointer on the Hercules page, `retro_mouse_click()`), and
`platforms/dos/runtime/gui.c` (LVGL pointer input device and a cursor object). The header is embedded in the Core assembly
(`ClassicMacIde.Games.dos_mouse.h`) and `PortableGameTemplate.ReadSourceFiles` adds it to DOS game projects.

Hercules graphics is programmed directly, so the BIOS (and therefore the driver) still sees text mode: AX=3 returns the
640 x 200 text space in whole cells, and DOSBox-X in integration mode reports no mickeys. The programs map it with the fixed table
(`dosmouse_modes`, "text80x25" to "herc720x348"), which real hardware needs too. Workarounds are **emulator-only**,
selected by `dosmouse_emulator()` (DOS variable `CSEMU=1`, which `DosboxXRunner` sets in the AUTOEXEC, or a `MOUSE.CAL`
file; PCem is treated like real hardware): `dosmouse_follow` (motion counters with scaled absolute fallback),
`dosmouse_set_ratio`, `MOUSE.CAL` loading and the F9 calibration. Real hardware never calls `AX=7/8` or calibrates.

The **user-supplied driver** is `DosMouseDriver` (`ClassicMacIde.Core/Platforms/Dos/DosMouseDriver.cs`): found through the
`dos-mouse` tool directory (setting, `CLASSICSTUDIO_DOS_MOUSE`, `.local-tools/dos-mouse[/driver]`). `DosboxXRunner.CreateConfig`
adds `mount d`, `int33 = false`, `serial1 = serialmouse` and the start line when a driver is given and adds nothing without
one. `PcemRunner.CreateLaunch` calls `PrepareForPcem`, which writes `build/pcem-mouse/` (driver copy, `mouse.img` as a
FAT12 floppy built by `Fat12Floppy`, `AUTOEXEC.ADD`). Nothing is written to the sources, so the driver cannot end up in git
(`build/` and `.local-tools/` are ignored).

The DOS desktop apps (`Platforms/Source/Apps/ss_dos.c`, `wp_dos_text.c`) use the same module: hit testing goes through
`dosmouse_span_index` (toolbar buttons), `dosmouse_col_at`/`dosmouse_row_at` (spreadsheet cells) and `wp_pos_at` in the
portable `wp_core.c` (click to caret, tested in `wp_core_test.c`). Their `build.bat` lines add the runtime folder to the
include path (`-i="%~dp0."`) for `dos_mouse.h`. `scripts/windows/dos-app-mouse-live-test.ps1 -App sheet|wp` builds and
clicks them in DOSBox-X.

Tests: `tests/dos-mouse/dosmouse_logic_test.c` (table of scaling per video mode including Hercules, hit testing, hotspots,
calibration) is compiled with Open Watcom for the host and run by `DosMouseTests`; the same file checks the driver
configuration (present and absent), the PCem floppy image and that the mouse-enabled games build with Open Watcom in each
mode. `scripts/windows/dos-mouse-live-test.ps1 -Mode GFX_HERC [-Calibrate] [-Relative] [-UserDriver <folder>]` runs the
graphics test program in DOSBox-X, moves the host pointer, clicks and saves screenshots.

## Debugging and limits

Use the build log to diagnose compiler and linker errors. Use the host game **Tests** pane to reproduce ending
logic, and the DOSBox-X debugger or PCem guest tools for display and device issues. The IDE's native System 7
mailbox tests do not apply here. On a segmented 16-bit build, check map sizes and the selected memory model
when adding large assets. Treat a DOSBox-X run and a PCem ROM-specific run as separate compatibility evidence.
See the [DOS runtime README](../../platforms/dos/README.md) for display switches and further build details.
