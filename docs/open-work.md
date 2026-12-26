# Open work

The open items collected from the project's documents on 2026-12-25, with their progress. Tick an item when it is done, and
update the document it came from in the same change.

Marks: `[x]` done, `[~]` in progress, `[ ]` open, `[!]` blocked (needs hardware, a ROM or a decision).

## Defects

- [x] The 8-SID "In the Hall of the Mountain King" tutorial (C64 Ultimate) did not build (it now plays 15 of its 18 tracks).
- [x] The two native C128 spreadsheet builds overflowed by 217 bytes (their cell-text pool is now 2,560 bytes).
- [x] Apple IIe 128K Torchlight Crypt did not link after its second floor was added (it now has one floor).
- [x] NES, Master System, Game Gear and Lynx did not offer their games in the New Project wizard.

## Videos and recording

- [x] Song videos for the C64, C128, C64 Ultimate, Amiga 500 and 1200, DOS VGA and Hercules (outside the repository).
- [x] The Mountain King video for the C64 Ultimate 8-SID edition.
- [x] Run > Record Video covered DOS only: the tracker projects for the C64, C128 and Amiga are now offered too
  ([developer manual](developerManual.md)).

## RetroBASIC and LVGL

- [~] Extend RetroBASIC to full usability, with desktop windows and LVGL statements (plan: `retrobasic-plan.md`, local).
  Done: windows, controls, menus and events (GEM, Wimp, Workbench, text; LVGL widgets on the Amiga), `SELECT CASE`,
  text files, Atari ST / Archimedes / Risc PC targets, completion, outline and renumbering.
  Open: `FORM LOAD` of designer forms, graphics and sound for games, `TYPE`, `ON ERROR`, `LONG`, floating point,
  array parameters, `IMPORT`, Macintosh target, LVGL from BASIC beyond the Amiga, run check of the RISC OS windows.
- [x] LVGL on every platform that can carry it: Macintosh, Amiga, Atari ST, Archimedes A440, Risc PC and DOS.
- [x] Five LVGL example applications on every LVGL platform (all compiled; run in Hatari, not yet clicked).
- [ ] LVGL follow-ups: send input to the programs in the emulators; run the STE, A7000 and colour Mac full-screen
  profiles; hide or port the Amiga 500 full-screen form (fails on Kickstart 1.3); New Project preview images.

## Serial link

- [x] Plan and start RetroLink: debug and control of machines with a UART ([plan](retrolink-plan.md)): protocol, IDE
  window, C agent core, and C64 and MS-DOS agents tested in emulators only.
- [ ] RetroLink agents for Amiga and Atari ST; move the Mac Serial Agent onto the shared core.
- [ ] RetroLink debugger in the editor (symbols, breakpoints, step, watch); build and deploy agents from the IDE.
- [ ] KiCad serial schematics per platform, reviewed (the plan holds text drafts).
- [!] Testing on real serial hardware (needs the owner's equipment).

## Games

- [x] Mars Conquest: six missions with their own maps; units no longer get stuck.
- [x] More levels in 18 games.
- [ ] Levels and variety for Comet Courier, Sunset Circuit, Orbit Pinball, Watershed Councils, Touchline and HCM.
- [x] Native 1-bit art for the portable games on Hercules and the compact Macintosh.
- [ ] Native 1-bit art for HCM.
- [ ] Wider colour layouts for VGA, Atari ST and Amiga.
- [ ] Atari ST: Mars build list names are cut off; the Mac Plus preview is clipped.
- [!] The Atari ST mono window editions show dithered colour art. Keep them, or remove them until they have native art?

## Desktop editions

- [x] Amiga Workbench window editions of the games, word processor and spreadsheet.
- [x] Atari ST GEM and RISC OS Wimp desktop editions; Mac menus.
- [ ] Amiga Workbench window editions of the text games.
- [ ] Check mouse, window resizing and sound of the new window editions in emulators.

## Screenshots and downloads

- [ ] Retake stale screenshots (Depot Shift on Mac Plus and Hercules, the enlarged games, Mars previews).
- [ ] Real screenshots for the `output/` thumbnails that only have title cards.
- [ ] Rebuild `output/` from the current templates.

## MS-DOS multitasking desktop

Design and limits: [dos-multitasking.md](dos-multitasking.md).

- [x] 8088/V20 desktop with LVGL windows, menu bar, Start menu, Task Manager and Control Panel (DOSBox; PCem IBM XT).
- [x] Program memory in expanded memory (DOSBox; not run in PCem).
- [x] PC speaker, AdLib and Sound Blaster (audio checked in DOSBox only).
- [x] Depot Shift, Cellar Chase, Twenty-One, Switchboard, word processor and spreadsheet in windows.
- [x] The LVGL examples in windows.
- [x] 386 protected mode (DOS/32A) and S3 window moves (DOSBox, DOSBox-X; protected mode also PCem).
- [x] Faster 1-bit drawing on the 4.77 MHz 8088.
- [ ] The XT is still slow to lay out windows (LVGL style and layout work, not pixels).
- [ ] Static variables are not reset when a program is started again.

## Examples that do not exist yet

See the list per target in the local file `todo-examples.md` (regenerate it from `output/`).

- [ ] Too big to build: Atari 8-bit `lantern-reach` and `thistle-raid`, ZX Spectrum `lantern-reach`.
- [ ] Larger games on the 8-bit machines.

## Game types without an example

From [game progress](game-progress.md): vehicle and cockpit simulators, life simulation, sandbox, first-person dungeon,
rail shooters, networked games, hex wargames, beat-em-up, isometric action, music and rhythm.

- [ ] One example for each of these.
- [ ] More data packs for the types that have one example (sports, management, board, card and others).

## New platforms

From the platform master plan (`classicstudio-platform-master-plan.md`, local). None is started.

- [ ] ColecoVision, Cambridge Z88, SAM Coupé, Amstrad PCW, Enterprise 64/128.
- [ ] PC Engine, ZX81, Sharp MZ, NEC PC-8801, Philips P2000T.
- [ ] Memotech MTX, Tatung Einstein, Sord M5, Mattel Aquarius, VTech Laser.
- [ ] Ohio Scientific, KIM-1 / SYM-1, Altair 8800 / Sol-20.
- [ ] A named gamepad profile for the retrogames.biz controllers.

## High-resolution editions

The matrix is in [high-resolution editions](high-resolution-matrix.md).

- [x] Amiga Workbench 3.1, 640 x 512: 23 games with native art, the word processor and the spreadsheet.
- [ ] Amiga: Mars Conquest, HCM, the flight games and the LVGL form; use the spare width; Workbench 1.3 native art.
- [x] Atari ST monochrome, 640 x 400 full screen: the games with 1-bit art, the applications and text games.
- [x] Risc PC 640 x 480: the games with native art, run in RPCEmu (the earlier black screens were a screenshot fault).
- [x] RPCEmu: Touchline Football and Crypt Delve hung (the vertical blank wait did not return); fixed for all RISC OS
  programs.
- [x] DOS VGA 640 x 480: the games with native art (22 programs), run in DOSBox.
- [x] Colour Macintosh 640 x 480: 22 programs, run on the LC III profile in Basilisk II.
- [x] Archimedes 640 x 480 (A440 with VGA monitor): 23 games, run in ArcEm.
- [x] Atari ST monochrome: Lantern Reach and Thistle Raid at 640 x 400, run in Hatari.
- [ ] Atari ST: HCM (its pictures exist only as colour art).
- [ ] DOS, Risc PC, Archimedes, colour Macintosh: Mars Conquest, HCM, Lantern Reach and Thistle Raid at high resolution
  (and Ridgefall on DOS). Mars Conquest and Thistle Raid need colour art drawn at the new size; HCM needs larger source
  pictures; Lantern Reach needs native-pixel line drawing in the high-resolution backends.
- [ ] Other platforms: MSX2, Apple II, Atari 8-bit, C128 80 column.

## Speed

- [ ] Performance measurements and the remaining steps of the [improvement manual](improvement-manual.md).
- Paused by the owner: the Open Watcom NEC V20 code generator (the notes are in the local file NEC_V20.md).

## Real hardware (needs the owner's equipment)

- [!] Floppy writing on physical drives ([floppy hardware](floppy-hardware.md)).
- [!] C64 Ultimate turbo, REU, cartridge and several SIDs ([checklist](hardware-checklist-c64u.md)).
- [!] Serial Agent delivery end to end ([deployment](serial-agent-deployment.md)).
- [!] Osborne 1 has never been booted; the retrogames.biz machines are untested.

## Documentation

- [ ] The RetroBASIC plan still says nothing is implemented.
- [ ] [Documentation review](documentation-review.md): seven verification gaps.
- [ ] Tidy the old feature port plan (`feature-port-plan.md`, local) and toolchain inventory (`toolchain-inventory.md`, local).

## Commodore dual screen, split screen and large tiles (2026-12-25)

- [x] C128D / C128DCR dual screen editions (spreadsheet, word processor, Flip Fields, Twenty-one Table, Depot Shift) with
  cartridge and 16 MB REU, run in VICE.
- [x] Split screen C library, template and editor for the C64 and C128, run in VICE.
- [x] Mars Conquest large tile edition for the C64 Ultimate, run in VICE (x64sc with REU).
- [!] Run all of these on real hardware (two monitors, REU, U64 turbo; VICE has no U64 turbo).
- [x] RetroBASIC statements for the split screen: the `c64gfx` C library (bitmap drawing and text panel), the
  `retro_graphics` mapping and `SCREEN`, `SPLIT`, `PSET`, `PRESET`, `LINE`, `CIRCLE`, `DRAWTEXT`, `POINT` on the C64,
  C64 Ultimate and C128 (40 columns), with a template; run in VICE (x64sc, x128). Not run on real hardware or a U64.
- [x] Use the DCR's 64 KB VDC memory (bitmap manual pages): the games of the C128DCR profile show 640 x 200 pages with
  a large heading and pictures (`@picture`, drawn in the Sprites editor), three cached in VDC memory; run in VICE x128
  with 64 KB and, for the text fallback, 16 KB. The applications keep text manuals (their manual is on the VIC). The
  Manual editor's bitmap preview is built but not clicked through. Not run on real hardware.
- [x] More games for the dual screen editions: Breakwater Ledger, Touchline Cup, Vector Arena, Pong Duel, Kiln Circuit
  and Lucky Reels, each with a manual and a picture (all six started in VICE x128; not played through).
- [ ] The real-time games flicker on the C64 and C128 (full redraw each step, also outside the dual screen editions).
- [ ] Dual screen editions of the other games: their variables do not fit below `$8500`.
- [x] Variety in the large Mars rock tiles: four open rock tiles (frames of the `rock` sprite), picked by map position;
  run in VICE x64sc with a 16 MB REU. The edge tiles still have one picture each.
- [x] Spreadsheet and word processor on the plain C128 in 80 columns (templates existed): run in VICE x128 and fixed
  there. The word processor redrew too slowly and saved files named `@0:NAME` that it could not open (also on the
  C64); the spreadsheet did not switch to 80 columns by itself. Save and open checked on a disk image. Its document
  now holds 2,600 characters. The start-up self-tests do not fit in the C128 builds. Not run on real hardware.
- [ ] More room for the C128 word processor document (2,600 characters; the dual screen edition has 6,000).

## DOS Panels (the MS-DOS window system)

- [x] LVGL widgets and DOS LVGL forms as programs; 1-bit display drivers (Hercules, CGA, EGA, VGA, 800 x 600, more),
  tested in DOSBox.
- [ ] Test the drivers in PCem (Genius, Wyse 700, Olivetti, T3100e and the SVGA cards are not run yet).
- [x] Name the window system Panels; colour: dithering on 1-bit, 16 colours on EGA/VGA, 256 on SVGA.
- [x] Windows 95 style by default with a dark blue background; colour settings for decorators and background.
- [x] File Manager, run-length encoded icons, graphical spreadsheet, RetroLink window.
- [x] 25 graphics games in windows, with a template (HCM on the 386 only).
- [ ] Lantern Reach, Thistle Raid and Ridgefall in windows (they need a window backend of their own).
- [ ] Graphical tracker and music player in windows.
- [ ] Load programs from disk, so that more than about six games can be installed.
- [ ] Colour surfaces for games and desktop applications in windows (still white on black).
- [x] Resize windows, mouse cursor shapes, mouse support in the menus, prompts and built-in programs.
- [ ] Keyboard way to move and resize a window.
- [ ] Custom palette editor in the IDE.
- [x] 2D acceleration on S3: moved windows are copied by the card.
- [ ] S3 fills; other chips (Voodoo and others). 3Dlabs: PCem has no such card to test.
- [x] 286 build; 386 protected mode with a FreeRTOS port of its own.
- [ ] Protected mode: Tracker and Tune Deck, VBE 2.0 linear framebuffer, higher resolutions.
- [ ] Sound recorded and checked in PCem; a third-party mouse driver (CuteMouse) checked with real movement.
- [x] Graphical Tracker and the Tune Deck player on the Control Panel's sound card (tested in DOSBox only).
- [ ] Tracker and Tune Deck on real hardware and PCem; SB16, GUS, WSS, MIDI and the other cards have not been run there.
- [ ] Keep module samples in Panels songs (they are replaced by synthesized instruments); smaller song patterns in
  memory, so the games suite can also play music.
- [ ] Port Panels to the Amiga 500 and 1200 ([design](amiga-panels.md)).

## Amiga Panels (MS-DOS Panels on the Amiga 500 and 1200)

- [x] Port the window system so an Amiga 500 or 1200 can boot straight into it (IDE platform Amiga Panels).
- [ ] Speed it up on an A500, and add the File Manager, games and applications.
- [ ] Drivers for all Amiga hardware, a Control Panel to configure them, and the same settings in the IDE so that there is
      a preconfigured, known-good setup.
- [ ] Afterwards: the windowed tracker and music player (a written plan comes with their DOS versions).

## Last in the queue: coding standard for the C code the IDE shows

Start when the other work above is done.

- [ ] Adopt a practical C coding standard for the templates, examples and tutorials, and apply it to their code.
- [ ] Explain the standard in the manual, and why to use it.
- [ ] Apply good practice such as design patterns, and explain each pattern in the tutorial of the code that uses it.
- [ ] Test the games again after the conversion.
- [ ] Put an index at the top of the user manual for reading it on the web.

## Programming courses (after the coding standard)

- [ ] Five courses: C from the beginning, RetroBASIC, FreeRTOS in depth, game design, and requirements to testing (the outline is kept locally).

## Progress log

- 2026-12-25: list created. Six agent branches merged into main (not pushed).
- 2026-12-25: C128D/DCR dual screen editions, split screen library and editor, Mars large tile edition added.
- 2026-12-25: full core test run after merging main: 2855 tests, 2841 passed, 10 skipped, 4 failed. The failures are three Amiga word processor compile tests (the cold LVGL build runs past the test's two minute step limit) and the documentation link test in a worktree (the linked toolchain-inventory.md is not tracked).
