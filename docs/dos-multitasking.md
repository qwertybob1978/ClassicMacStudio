# DOS Panels: multitasking design

**Panels**, the DOS window system (platform id `dos-desktop`, sources in [`platforms/dos/desktop`](../platforms/dos/desktop)) is a
windowing environment for MS-DOS: FreeRTOS provides the tasks, LVGL 8.3 draws the windows, and every program is one
task with one window. This document holds the lasting architecture and the stages not yet built.

## Status

| Stage | Content | State |
|---|---|---|
| 1 | 8088/V20 desktop: menu bar, Start menu, windows, Task Manager, Control Panel | built, tested in DOSBox |
| 2 | Expanded memory (LIM EMS) for program data | built, tested in DOSBox |
| 3 | PC speaker, AdLib and Sound Blaster | built, tested in DOSBox (audio captured) |
| 4 | 386 protected mode and VESA modes | **not built** (design below) |
| 5 | S3 acceleration | **not built** (design below) |
| 6 | Existing games and applications in windows | 16 graphics games, a text game, word processor, graphical spreadsheet |
| 10 | File Manager, RetroLink window, icons | built, tested in DOSBox |
| 7 | Display drivers for the PC's video cards | built; Hercules, CGA, EGA, VGA, 800 x 600 tested in DOSBox |
| 9 | Colour: dithered 1-bit, 16 and 256 colours, window schemes | built, tested in DOSBox |
| 8 | DOS LVGL forms as programs | built, tested in DOSBox |
| 10 | Tracker and Tune Deck music windows | built, tested in DOSBox (audio captured); not run on real hardware or PCem |
| 11 | Amiga 500 and 1200 | **not built** ([design](amiga-panels.md)) |

## Music: Tracker and Tune Deck

Two windows, `tracker|Tracker|builtin` and `deck|Tune Deck|builtin` in `apps.cfg`, show one **music engine**
(`music/dwm_music.c`), so only one song ever plays. The engine is linked once, and only when one of the two is listed.

| Part | Where |
|---|---|
| Sequencer, song files, card drivers | the DOS tracker's `dosplayer.c`, `dossongs.c`, `dossynth.c`, `dospcm.c`, from `src/music/` of the project (else from `src/ClassicMacIde.Core/Sound/Players`) |
| Engine: card choice, audio task, playlist, position | `music/dwm_music.c` (`dwm_music.h`) |
| Song in memory before one is loaded | `music/song_data.c`, silent: no song is linked into `DWM.EXE` |
| Windows | `apps/app_tracker.c`, `apps/app_deck.c`; self-drawn areas in `music/dwm_music_ui.c` |

**Timing.** The DOS tracker takes the timer for some cards; here the kernel owns it. A task `Music` at priority 3,
above the shell and every program, pumps the DMA ring of a sampling card, or runs the sequencer of a synthesizer card
at the song's 50 or 60 Hz from the 72 Hz tick. Covox, Disney Sound Source and digital PC speaker need timer
interrupts and are compiled out (`RETRO_DWM`). Loading a song suspends the scheduler: the screen stops for that moment.

**Card.** The Control Panel sets **Music card**, port, IRQ and DMA (`music=`, `port=` in hex, `irq=`, `dma=` in
`DWM.CFG`; `rate=` is the mixing rate, 0 for 11025 Hz, and is edited in the file only). The default `blaster` uses the
Sound Blaster that `BLASTER` names, or one that answers a probe, in the way its DSP allows; a processor below a 286
gets the FM chip instead, and without a Blaster OPL3, AdLib and the speaker are tried. A card chosen by name is not
replaced by another: the window says it did not answer.

**Sharing the hardware.** While music uses the FM chip or the speaker, the programs' tones on that device are
dropped; the FM voices are set up again afterwards. **Sound: off** silences the music too.

**Silence.** The card is stopped (DMA, interrupt vector, notes) when the last music window ends, however it ends,
on **Exit to DOS**, from `atexit` and from the stack overflow handler. Ctrl-C and Ctrl-Break are ignored.

**Songs** are the `*.CTS` files beside `DWM.EXE`, at most 32, listed by title. The IDE template
**Multitasking desktop with Tracker and Tune Deck** puts every bundled song into `assets/sound/` as a `.cmsound`
document; each build exports them (`DosPanelsMusic`). The modules keep their own notes; the short MIDI pieces get the
DOS tracker's twelve-track arrangement. Module samples are replaced by synthesized instruments, as in the DOS tracker's
import for FM cards.

**Memory** (DOSBox, 640 KB, with EMS): the engine and both windows add 47 KB to `DWM.EXE`'s image (391 to 438 KB
against the desktop with its six own programs); a loaded song with a Sound Blaster's buffer takes about 100 KB more
while a window is open, and gives it back when the last one closes. Six programs and both windows ran with 45 KB free.
The template keeps to the desktop's programs; adding Tracker or Tune Deck to the games suite leaves too little memory
to load a song.

![The Tracker on a Hercules screen](images/dos-panels-tracker-hercules.png)

**Keys.** Tracker: Space play or pause, S stop, N / B next or previous song, + / - order, Left / Right channels,
1-9 and 0 mute, L song list, < / > volume. Tune Deck: Enter or Space play the selected song, P pause, S stop, N / B,
R repeat one, + / - volume, Left / Right order. A song that returns to an earlier order has ended: the next one starts.

## Processor models and memory

### 8088 / V20 (and any PC in real mode)

- One DOS `.EXE`, large memory model, built with Open Watcom's 16-bit compiler and the FreeRTOS `16BitDOS` port.
- DOS, the BIOS and the mouse driver are called directly. DOS is not re-entrant: programs do not call it from their
  tasks, and the shell suspends the scheduler around its own file and memory calls.
- Code, static data, the kernel heap (`heap_3`, the C far heap) and task stacks live in conventional memory. Stacks are
  far blocks, so everything is compiled with `-zu` (SS is not DGROUP).
- The tick is 72 Hz: the PIT stays at the BIOS rate times four, and channel 0 is switched to mode 2 so it can be read as
  the run-time statistics counter.

### EMS paging

With a LIM EMS 3.2+ manager each program gets four 16 KB pages of its own. The kernel's task-switched-in hook
(`traceTASK_SWITCHED_IN`, through thread-local storage pointer 0) maps them into the page frame, so `dwm_alloc()`
returns addresses in the frame that are valid for that program's task. Rules:

- Only the owning task (or the shell after `dwm_memory_map()`) may touch a pointer from `dwm_alloc()`.
- Blocks that do not fit the 64 KB frame, and all blocks without EMS, come from the far heap.
- Stacks, code and static data are never paged.

### 386 protected mode (design, not built)

- Compiler: Open Watcom 32-bit (`wcc386`, flat model). Extender: DOS/32A, which ships with Open Watcom under its own
  permissive licence (CauseWay, also shipped, is the alternative). Neither is committed to this repository.
- FreeRTOS has no port for this environment; one must be written. The difficulty is that a DPMI host runs hardware
  interrupts on its own locked stack, so a tick handler cannot switch tasks by changing ESP as the real-mode port does.
  Two options, to be decided by experiment: (a) the handler only counts and the kernel yields cooperatively at its API
  calls, or (b) an extender that runs the program in ring 0 and leaves the stack alone.
- BIOS and DOS calls go through the DPMI host (`int386` for the common services, the simulate-real-mode-interrupt
  service for EMS, VBE and mouse calls that pass segment:offset pointers).
- The portable parts (window manager, programs, `dwm.h`) use `__far` today; a flat build defines it away.

### VESA and S3 (design, not built)

- VBE 1.2 banked modes first (640 x 480 and 800 x 600, 256 colours), a VBE 2.0 linear framebuffer in protected mode.
  LVGL moves to 8 bits per pixel there; the 1-bit program surfaces are expanded on blit.
- S3 (86C732 / 764 / ViRGE): after chip detection, use the enhanced-mode engine for rectangle fill and screen-to-screen
  copy (window moves, scrolling, menu backgrounds); software paths remain for every other card.

## Displays

Every driver shows 1, 4 or 8 bits per pixel (see **Colour**). `DWM /v:NAME` or `video=NAME` in `DWM.CFG` overrides the detection.

| Driver | Size | Cards (as PCem names them) | Tested |
|---|---|---|---|
| `hercules` | 720 x 348 | Hercules, InColor | DOSBox |
| `cga` | 640 x 200 | CGA, Compaq CGA, ColorPlus, Sigma 400, PC1512, PC200, Tandy, PCjr, T1000, PGC and Image Manager 1024 in CGA mode | DOSBox (CGA, Tandy, PCjr) |
| `olivetti` | 640 x 400 | Olivetti M24 | not yet |
| `t3100` | 640 x 400 | Toshiba T3100e | not yet |
| `ega` | 640 x 350 | EGA, ATI EGA Wonder 800+, PC1640 | DOSBox (EGA) |
| `vga` | 640 x 480 | VGA, PS/1 and every SVGA card | DOSBox |
| `svga800` | 800 x 600 | SVGA cards: VBE mode 102h, mode 6Ah or the chip's own mode; not detected, ask for it | DOSBox (S3, ET3000, ET4000, Paradise) |
| `svga256` | 640 x 480, 256 colours | SVGA with VBE mode 101h (S3 and others) or a Tseng ET4000; detected | DOSBox (S3, ET4000) |
| `svga256-800` | 800 x 600, 256 colours | the same cards, VBE mode 103h; ask for it | DOSBox (S3, ET4000) |
| `genius` | 728 x 1008 | MDSI Genius | not yet |
| `wyse700` | 1280 x 800 | Wyse 700 | not yet |

MDA is text only. The drivers not tested in DOSBox follow PCem's emulation of the card. A game's 704 x 336 native
1-bit window needs a screen of that size, so on 640-pixel displays it shows its dithered picture; on CGA the Hercules
build's larger game windows are cut off, so use the CGA profile there.

## Colour

| Depth | Drivers | What is shown |
|---|---|---|
| 1 bit | `hercules`, `cga`, `olivetti`, `t3100`, `genius`, `wyse700` | black and white; colours are reduced by ordered dithering |
| 4 bit | `ega`, `vga`, `svga800` | the 16 Windows colours |
| 8 bit | `svga256`, `svga256-800` | 256 colours |

LVGL draws 8 bits per pixel, and a pixel's value is an index into one palette ([`dwm_color.h`](../platforms/dos/desktop/dwm_color.h)):
0-15 the Windows colours, 16-231 a 6 x 6 x 6 colour cube, 232-254 greys, 255 white. Because values are indices,
antialiasing is off and LVGL takes one of two colours where it would mix them. A file `PANELS.PAL` beside `DWM.EXE`
(768 bytes: 256 x red, green, blue, 0-63 as the VGA DAC takes them) replaces the palette.

The default **Windows 95** scheme has silver windows with a raised edge, navy title bars and a dark blue desktop.
**Midnight** and **Contrast** are the others; 1-bit screens always use black and white. The Control Panel changes the
scheme and the desktop colour. `DWM.CFG` takes `scheme=` and, as palette indices, `desktop=`, `face=`, `text=`,
`light=`, `shadow=`, `title=`, `titletext=`, `titleoff=`, `titleofftext=`, `select=` and `selecttext=`.

The surfaces of games and desktop applications are still 1-bit (white on black).

## Window manager

- The **shell task** (priority 2) owns the screen, keyboard, mouse, menu bar, Start menu and windows. Program tasks run
  at priority 1.
- LVGL is not thread-safe: every LVGL call is made under `dwm_lock()` (a recursive mutex).
- The menu bar has **Start**, one button per running program, the clock, and a close box for a full-screen window.
  Keys: F10 Start menu, F6 next window, F9 minimise, Alt+F4 close.
- Windows are placed side by side when they fit, then cascaded. Dragging the title bar moves an outline and moves the
  window on release, which keeps it usable at 8088 speeds.
- The left, right and bottom borders (3 pixels) and the lower corners resize a window, again as an outline. Widths go
  in steps of 8, so a surface can still be copied straight to the screen. The program gets `DWM_EV_RESIZE`: the word
  processor and the spreadsheet reflow; games and LVGL forms keep their size and are clipped or get room around them.
- The pointer (`dwm_cursor.c`) is an arrow, a four-way arrow while a window moves and a double arrow on a border or
  corner. It needs a DOS mouse driver; every action also has a key, except moving and resizing windows.
- Menus follow the pointer, and a click outside closes the Start menu.
- A window as large as the work area has no title bar.
- Closing posts `DWM_EV_CLOSE`; a program that does not return within 3 seconds is ended.

The program interface is [`dwm.h`](../platforms/dos/desktop/dwm.h).

## How a program becomes a task in a window

`apps.cfg` lists the programs; `build-desktop.ps1` links them all into one `DWM.EXE`. The global names of each program
get its id as a prefix (the objects are compiled, their public names listed with `wlib`, and compiled again with a
generated `#pragma aux` header), so programs written as stand-alone ones do not clash. `main` becomes the task function.
Each program file also gets a code segment of its own (`-nt`): every game has a `main.c`, and Watcom would otherwise put
the code of all of them in one segment, which holds 64 KB.

| Kind | What it needs | Source changes |
|---|---|---|
| `builtin` | written for `dwm.h` (LVGL widgets or a 1-bit surface) | the program is the window program |
| `gfx` | a graphics game drawing through `retro_gfx.h` | none in the game: `retro_gfx_dos.c` built with `-DRETRO_DWM` uses `dwm_gfx_part.h` instead of the hardware code |
| `text` | a game drawing through `retro_game.h` (40 x 16) | none: `retro_game_dwm.c` implements the header |
| `lvgl` | a DOS LVGL form (`gui_task.c`, `user_events.c`) | none: `dwm_lvgl_app.h` redirects the screen and the `gui_*` calls; the window is sized to the widgets |
| `desk` | a desktop application drawing through `desk.h` (word processor) | none: `desk_dwm.c` implements the header, with its menus and dialogs inside the window; numbers are fixed point (`SS_FIXED`) |
| `grid` | the spreadsheet engine (`sheet.c`) with the graphical face in `apps/grid_sheet.c` | none in the engine |
| any program writing video memory, ports or interrupt vectors itself | a shim | **not supported**: it must be moved to one of the interfaces above |

A graphics game keeps its own pace: each present or key poll yields to the scheduler. On Hercules a game with native
1-bit art gets a 704 x 336 window with that art; a game without it is dithered into 512 x 288. On CGA 640x200 the window
is 512 x 188 (the empty bottom line of every sixth text row is dropped).

## Built-in programs and icons

- **File Manager** (`apps/app_files.c`): DOS file calls run with the scheduler suspended, because DOS is not re-entrant.
  Copy and delete take whole folders; a folder cannot be copied into itself, and replacing and deleting ask first.
- **Spreadsheet** (`apps/grid_sheet.c`): LVGL widgets on the same engine as the text spreadsheet (`sheet.c`), with the
  same file format.
- **RetroLink** (`apps/app_retrolink.c`): a window on the agent core in [`platforms/retrolink`](../platforms/retrolink).
  It serves the port only while **Play** is on, receives files under 8.3 names through a temporary file, and does not run
  what it receives. A test in DOSBox with a null modem sends it a file (`RetroLinkEmulatorTests`).
- **Icons** (`dwm_icon.c`): each icon is a 1-bit mask stored as run lengths, drawn with `memset` in any colour, in 12 and
  16 pixel sizes. `icons/icons.txt` names them; `python scripts/generate-panels-icons.py <folder with the Material Icons
  font and its codepoints file>` regenerates `dwm_icon_data.c` and `dwm_icon_names.h`. The shapes come from Google's
  Material Icons, under the [Apache License 2.0](../platforms/dos/desktop/icons/LICENSE).

## Limits

- Every listed program is linked into the one `DWM.EXE`, about 18 KB for a graphics game, and it all has to fit in DOS
  memory with room left to run. That holds the desktop and about six games.

- Static variables are not reset when a program is closed and started again in the same session. A program that relies
  on initialisers for its start state must set them at run time.
- A program's heap use (about 107 KB for a graphics game without EMS, 63 KB with it) limits how many run at once.
- Drawing is done by the shell at a higher priority than the programs; a busy screen slows games on slow processors.
- Seven program tasks at most.
- DOS is not re-entrant: two programs must not be saving or loading files at the same moment.
- **Exit to DOS** ends an application with unsaved changes after ten seconds if its question is not answered.

## Testing

DOSBox 0.74 runs everything above. PCem (IBM XT, 8088 at 4.77 MHz, Hercules, AdLib) boots the 8086 build from a boot
floppy, shows the desktop, the Task Manager and Depot Shift, and returns to DOS; expanded memory and the sound were not
checked there.

**Speed.** At 4.77 MHz the desktop is very slow: menus and windows take many seconds to draw and a graphics game needs
more than a minute before its first screen. LVGL draws this 1-bit screen pixel by pixel; a faster rasteriser for the
monochrome display is the first thing to do before the XT is a practical target. Use a faster V20 or 286 machine.

`DWM.EXE /s FILE` runs a script: `wait N` (ticks), `key NAME`, `click X Y`, `move X Y`, `drag X1 Y1 X2 Y2`, `dump FILE` (the screen
as a PBM), `stats FILE` (tasks, stacks, memory, EMS, sound device) and `quit`.
